using System.Text.RegularExpressions;

namespace AnalizadorLexico
{
    public partial class GeneradorCodigoEnsamblador
    {
        private sealed class MarcoFuncion
        {
            public string Etiqueta { get; init; } = "";
            public int Parametros { get; init; }
            public Dictionary<string, int> Desplazamientos { get; } = new(StringComparer.Ordinal);
            public int BytesLocales { get; set; }
        }

        private readonly Dictionary<string, MarcoFuncion> _marcos = new(StringComparer.Ordinal);
        private MarcoFuncion? _marcoActual;

        private bool PrepararMarcos(ProgramNode? programa, List<Cuadruplo> codigo, List<Simbolo> simbolos)
        {
            _marcos.Clear();
            _marcoActual = null;
            if (!codigo.Any(c => c.Operador is "FUNC_BEGIN" or "FUNC_END" or "CALL" or "PARAM"))
                return true;
            if (programa == null)
            {
                Advertencias.Add("Se necesita el programa analizado para generar funciones.");
                return false;
            }

            var funciones = programa.Statements.OfType<FunctionNode>().ToList();
            var globales = EnumerarDeclaraciones(programa.Statements.Where(s => s is not FunctionNode)).ToList();
            var nombresGlobales = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (DeclarationNode global in globales)
            {
                if (!nombresGlobales.Add(global.Identificador) || Regex.IsMatch(global.Identificador, @"^t\d+$", RegexOptions.IgnoreCase))
                {
                    Advertencias.Add($"No se puede generar la variable '{global.Identificador}': nombre duplicado o reservado para temporales.");
                    return false;
                }
            }

            foreach (ForNode ciclo in EnumerarNodos(programa.Statements.Where(s => s is not FunctionNode)).OfType<ForNode>())
            {
                string? nombre = ciclo.Inicializacion?.Identificador;
                if (nombre == null) continue;
                if (Regex.IsMatch(nombre, @"^t\d+$", RegexOptions.IgnoreCase))
                {
                    Advertencias.Add($"La variable '{nombre}' usa un nombre reservado para temporales.");
                    return false;
                }
                nombresGlobales.Add(nombre);
            }

            HashSet<string> nombresUsados = codigo.SelectMany(c => new[] { c.Argumento1, c.Argumento2, c.Resultado })
                .Concat(nombresGlobales)
                .ToHashSet(StringComparer.OrdinalIgnoreCase);
            foreach (FunctionNode funcion in funciones)
            {
                if (EnumerarNodos(funcion.Cuerpo.Statements).OfType<ReturnNode>().Any() &&
                    !RetornaSiempre(funcion.Cuerpo.Statements))
                {
                    Advertencias.Add($"La función '{funcion.Nombre}' debe retornar un valor en todas las rutas.");
                    return false;
                }
                var locales = EnumerarDeclaraciones(funcion.Cuerpo.Statements).ToList();
                var nombres = new HashSet<string>(nombresGlobales, StringComparer.OrdinalIgnoreCase);
                var todos = funcion.Parametros.Select(p => (p.Nombre, p.Tipo))
                    .Concat(locales.Select(d => (d.Identificador, d.Tipo))).ToList();
                foreach (var (nombre, tipo) in todos)
                {
                    if (tipo != "ENT")
                    {
                        Advertencias.Add($"La función '{funcion.Nombre}' solo admite parámetros y variables locales ENT; '{nombre}' es {tipo}.");
                        return false;
                    }
                    if (!nombres.Add(nombre) || Regex.IsMatch(nombre, @"^t\d+$", RegexOptions.IgnoreCase))
                    {
                        Advertencias.Add($"La función '{funcion.Nombre}' usa el nombre '{nombre}' más de una vez o un nombre reservado para temporales.");
                        return false;
                    }
                }
                string etiqueta = "__FUNC" + (_marcos.Count + 1);
                while (!nombresUsados.Add(etiqueta)) etiqueta += "_";
                var marco = new MarcoFuncion { Etiqueta = etiqueta, Parametros = funcion.Parametros.Count };
                for (int i = 0; i < funcion.Parametros.Count; i++)
                    marco.Desplazamientos.Add(funcion.Parametros[i].Nombre, 4 + 2 * (funcion.Parametros.Count - i - 1));
                foreach (DeclarationNode local in locales)
                {
                    marco.BytesLocales += 2;
                    marco.Desplazamientos.Add(local.Identificador, -marco.BytesLocales);
                }
                foreach (ForNode ciclo in EnumerarNodos(funcion.Cuerpo.Statements).OfType<ForNode>())
                {
                    string? nombre = ciclo.Inicializacion?.Identificador;
                    if (nombre == null || marco.Desplazamientos.ContainsKey(nombre)) continue;
                    bool esLocal = simbolos.Any(s => s.Funcion == funcion.Nombre && s.Nombre == nombre);
                    if (esLocal && nombresGlobales.Contains(nombre))
                    {
                        Advertencias.Add($"La variable local '{nombre}' de '{funcion.Nombre}' coincide con otra variable del programa principal.");
                        return false;
                    }
                    if (esLocal || !nombres.Contains(nombre))
                    {
                        if (Regex.IsMatch(nombre, @"^t\d+$", RegexOptions.IgnoreCase))
                        {
                            Advertencias.Add($"La variable '{nombre}' usa un nombre reservado para temporales.");
                            return false;
                        }
                        nombres.Add(nombre);
                        marco.BytesLocales += 2;
                        marco.Desplazamientos.Add(nombre, -marco.BytesLocales);
                    }
                }
                if (!_marcos.TryAdd(funcion.Nombre, marco))
                {
                    Advertencias.Add($"La función '{funcion.Nombre}' está duplicada.");
                    return false;
                }
            }

            MarcoFuncion? actual = null;
            foreach (Cuadruplo c in codigo)
            {
                if (c.Operador == "FUNC_BEGIN")
                {
                    if (actual != null || !_marcos.TryGetValue(c.Resultado, out actual))
                    {
                        Advertencias.Add($"Inicio de función inválido: '{c.Resultado}'.");
                        return false;
                    }
                }
                else if (c.Operador == "FUNC_END")
                {
                    if (actual == null || !_marcos.TryGetValue(c.Resultado, out MarcoFuncion? fin) || fin != actual)
                    {
                        Advertencias.Add($"Fin de función inválido: '{c.Resultado}'.");
                        return false;
                    }
                    actual = null;
                }
                else if (actual != null && Regex.IsMatch(c.Resultado, @"^t\d+$", RegexOptions.IgnoreCase) && !actual.Desplazamientos.ContainsKey(c.Resultado))
                {
                    actual.BytesLocales += 2;
                    actual.Desplazamientos.Add(c.Resultado, -actual.BytesLocales);
                }
            }
            if (actual != null || _marcos.Values.Any(m => m.BytesLocales > 32766 || m.Parametros > 16381))
            {
                Advertencias.Add("La función no está cerrada o su marco de pila es demasiado grande.");
                return false;
            }
            return true;
        }

        private static bool RetornaSiempre(IEnumerable<AstNode> nodos) => nodos.Any(nodo => nodo switch
        {
            ReturnNode => true,
            BlockNode bloque => RetornaSiempre(bloque.Statements),
            IfNode condicional when condicional.BloqueFalso != null =>
                RetornaSiempre(condicional.BloqueVerdadero.Statements) && RetornaSiempre(condicional.BloqueFalso.Statements),
            _ => false
        });

        private static IEnumerable<DeclarationNode> EnumerarDeclaraciones(IEnumerable<AstNode> nodos) =>
            EnumerarNodos(nodos).OfType<DeclarationNode>();

        private static IEnumerable<AstNode> EnumerarNodos(IEnumerable<AstNode> nodos)
        {
            foreach (AstNode nodo in nodos)
            {
                yield return nodo;
                IEnumerable<AstNode> hijos = nodo switch
                {
                    BlockNode bloque => bloque.Statements,
                    IfNode condicional => condicional.BloqueVerdadero.Statements.Concat(condicional.BloqueFalso?.Statements ?? Enumerable.Empty<AstNode>()),
                    WhileNode ciclo => ciclo.Cuerpo.Statements,
                    DoWhileNode ciclo => ciclo.Cuerpo.Statements,
                    ForNode ciclo => ciclo.Cuerpo.Statements,
                    SwitchNode seleccion => seleccion.Casos.SelectMany(c => c.Cuerpo.Statements).Concat(seleccion.Predeterminado?.Statements ?? Enumerable.Empty<AstNode>()),
                    _ => Enumerable.Empty<AstNode>()
                };
                foreach (AstNode hijo in EnumerarNodos(hijos)) yield return hijo;
            }
        }

        private void ValidarNombresEnsamblador()
        {
            var nombres = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "MAIN" };
            if (_usaImprimir)
                nombres.UnionWith(new[] { "IMPRIMIR_NUM", "POSITIVO", "DIVIDIR", "MOSTRAR" });
            if (_usaLeer)
                nombres.UnionWith(new[] { "LEER_NUM", "LEER_CAR", "NO_NEGATIVO", "FIN_LEER", "FIN_SIGNO" });
            for (int i = 1; i <= _mensajes.Count; i++) nombres.Add($"MSG{i}");
            foreach (string linea in _codigo.Where(linea => linea.EndsWith(':')))
            {
                string etiqueta = linea[..^1];
                if (!nombres.Add(etiqueta))
                    Advertencias.Add($"La etiqueta '{etiqueta}' coincide con otro nombre del ensamblador.");
            }
            foreach (string variable in _variables)
                if (!nombres.Add(variable))
                    Advertencias.Add($"La variable '{variable}' coincide con otro nombre del ensamblador.");
        }

        private string Operando(string valor)
        {
            if (_marcoActual != null && _marcoActual.Desplazamientos.TryGetValue(valor, out int offset))
                return $"WORD PTR [BP{(offset < 0 ? "-" : "+")}{Math.Abs(offset)}]";
            return valor;
        }
    }
}
