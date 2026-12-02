using System.Text;
using System.Text.RegularExpressions;

namespace AnalizadorLexico
{
    // Traduce cuádruplos optimizados a ensamblador TASM (8086, modelo SMALL, enteros de 16 bits).
    public partial class GeneradorCodigoEnsamblador
    {
        private static readonly Regex EnteroRegex = new(@"^-?\d+$", RegexOptions.Compiled);
        private static readonly Regex IdentificadorRegex = new(@"^[A-Za-z_][A-Za-z0-9_]*$", RegexOptions.Compiled);

        private readonly List<string> _codigo = new();
        private readonly List<string> _variables = new();
        private readonly List<string> _mensajes = new();
        private readonly Dictionary<string, string> _tipos = new(StringComparer.Ordinal);

        // Temporales que representan una concatenación texto + valores; no ocupan memoria, solo se imprimen por partes.
        private readonly Dictionary<string, List<string>> _concatenaciones = new(StringComparer.Ordinal);

        private bool _usaImprimir;
        private bool _usaLeer;
        private int _contadorComparaciones;

        public List<string> Advertencias { get; } = new();

        public string Generar(IEnumerable<Cuadruplo> cuadruplos, IEnumerable<Simbolo> tablaSimbolos, ProgramNode? programa = null)
        {
            ArgumentNullException.ThrowIfNull(cuadruplos);
            ArgumentNullException.ThrowIfNull(tablaSimbolos);

            _codigo.Clear();
            _variables.Clear();
            _mensajes.Clear();
            _tipos.Clear();
            _concatenaciones.Clear();
            Advertencias.Clear();
            _usaImprimir = false;
            _usaLeer = false;
            _contadorComparaciones = 0;

            List<Cuadruplo> instrucciones = cuadruplos.ToList();
            List<Simbolo> simbolos = tablaSimbolos.ToList();
            bool tieneFunciones = instrucciones.Any(c => c.Operador == "FUNC_BEGIN");
            foreach (Simbolo simbolo in simbolos)
                if (!tieneFunciones || simbolo.Funcion == null)
                    _tipos[simbolo.Nombre] = simbolo.Tipo;

            if (!PrepararMarcos(programa, instrucciones, simbolos))
                return string.Empty;

            foreach (Cuadruplo c in instrucciones)
                Traducir(c);

            if (tieneFunciones)
                ValidarNombresEnsamblador();
            return ConstruirPrograma();
        }

        private void Traducir(Cuadruplo c)
        {
            switch (c.Operador)
            {
                case "=":
                    if (!Validar(c, c.Argumento1)) return;
                    Registrar(c.Argumento1, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", $"MOV {Operando(c.Resultado)}, AX");
                    break;

                case "NEG":
                    if (!Validar(c, c.Argumento1)) return;
                    Registrar(c.Argumento1, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", "NEG AX", $"MOV {Operando(c.Resultado)}, AX");
                    break;

                case "NOT":
                    if (!Validar(c, c.Argumento1)) return;
                    Registrar(c.Argumento1, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", "XOR AX, 1", $"MOV {Operando(c.Resultado)}, AX");
                    break;

                case "POS":
                    if (!Validar(c, c.Argumento1)) return;
                    Registrar(c.Argumento1, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", $"MOV {Operando(c.Resultado)}, AX");
                    break;

                case "+" when EsConcatenacion(c):
                    Concatenar(c);
                    break;

                case "+":
                case "-":
                    if (!Validar(c, c.Argumento1, c.Argumento2)) return;
                    Registrar(c.Argumento1, c.Argumento2, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}",
                        $"{(c.Operador == "+" ? "ADD" : "SUB")} AX, {Operando(c.Argumento2)}",
                        $"MOV {Operando(c.Resultado)}, AX");
                    break;

                case "*":
                    if (!Validar(c, c.Argumento1, c.Argumento2)) return;
                    Registrar(c.Argumento1, c.Argumento2, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", $"MOV BX, {Operando(c.Argumento2)}", "IMUL BX", $"MOV {Operando(c.Resultado)}, AX");
                    break;

                case "/":
                case "%":
                    if (!Validar(c, c.Argumento1, c.Argumento2)) return;
                    Registrar(c.Argumento1, c.Argumento2, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", "CWD", $"MOV BX, {Operando(c.Argumento2)}", "IDIV BX",
                        $"MOV {Operando(c.Resultado)}, {(c.Operador == "/" ? "AX" : "DX")}");
                    break;

                case "AND":
                case "OR":
                    if (!Validar(c, c.Argumento1, c.Argumento2)) return;
                    Registrar(c.Argumento1, c.Argumento2, c.Resultado);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", $"{c.Operador} AX, {Operando(c.Argumento2)}", $"MOV {Operando(c.Resultado)}, AX");
                    break;

                case ">":
                case "<":
                case ">=":
                case "<=":
                case "==":
                case "!=":
                    Comparar(c);
                    break;

                case "LABEL":
                    if (string.IsNullOrWhiteSpace(c.Resultado)) { NoSoportada(c, "etiqueta vacía"); return; }
                    _codigo.Add($"{c.Resultado}:");
                    break;

                case "GOTO":
                    Emitir(c, $"JMP {c.Resultado}");
                    break;

                case "IF_TRUE":
                case "IF_FALSE":
                    SaltoCondicional(c);
                    break;

                case "READ":
                    if (!Validar(c, c.Argumento1)) return;
                    if (EnteroRegex.IsMatch(c.Argumento1)) { NoSoportada(c, "no se puede leer sobre una constante"); return; }
                    Registrar(c.Argumento1);
                    _usaLeer = true;
                    Emitir(c, "CALL LEER_NUM", $"MOV {Operando(c.Argumento1)}, AX");
                    break;

                case "FUNC_BEGIN":
                    _marcoActual = _marcos[c.Resultado];
                    _codigo.Add($"{_marcoActual.Etiqueta}:");
                    Emitir(c, "PUSH BP", "MOV BP, SP");
                    if (_marcoActual.BytesLocales > 0) _codigo.Add($"    SUB SP, {_marcoActual.BytesLocales}");
                    break;

                case "FUNC_END":
                    _marcoActual = null;
                    break;

                case "PARAM":
                    if (!Validar(c, c.Argumento1)) return;
                    Registrar(c.Argumento1);
                    Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", "PUSH AX");
                    break;

                case "CALL":
                    if (!_marcos.TryGetValue(c.Argumento1, out MarcoFuncion? funcion) ||
                        !int.TryParse(c.Argumento2, out int cantidad) || cantidad != funcion.Parametros)
                    {
                        NoSoportada(c, "llamada o cantidad de parámetros inválida");
                        return;
                    }
                    Registrar(c.Resultado);
                    Emitir(c, $"CALL {funcion.Etiqueta}");
                    if (cantidad > 0) _codigo.Add($"    ADD SP, {cantidad * 2}");
                    _codigo.Add($"    MOV {Operando(c.Resultado)}, AX");
                    break;

                case "RETURN":
                    if (_marcoActual == null) { NoSoportada(c, "retorno fuera de una función"); return; }
                    if (!string.IsNullOrEmpty(c.Argumento1))
                    {
                        if (!Validar(c, c.Argumento1)) return;
                        Registrar(c.Argumento1);
                        Emitir(c, $"MOV AX, {Operando(c.Argumento1)}", "MOV SP, BP", "POP BP", "RET");
                    }
                    else Emitir(c, "MOV SP, BP", "POP BP", "RET");
                    break;

                case "PRINT":
                    Imprimir(c);
                    break;

                default:
                    NoSoportada(c, $"el operador '{c.Operador}' aún no está soportado");
                    break;
            }
        }

        private static bool EsCadena(string operando) =>
            operando.Length >= 2 && operando[0] == '"' && operando[^1] == '"';

        private bool EsConcatenacion(Cuadruplo c) =>
            EsCadena(c.Argumento1) || EsCadena(c.Argumento2) ||
            _concatenaciones.ContainsKey(c.Argumento1) || _concatenaciones.ContainsKey(c.Argumento2);

        private void Concatenar(Cuadruplo c)
        {
            List<string> partes = new();
            foreach (string operando in new[] { c.Argumento1, c.Argumento2 })
            {
                if (_concatenaciones.TryGetValue(operando, out List<string>? previas))
                    partes.AddRange(previas);
                else if (EsCadena(operando))
                    partes.Add(operando);
                else
                {
                    if (!Validar(c, operando)) return;
                    partes.Add(operando);
                }
            }

            _concatenaciones[c.Resultado] = partes;
            _codigo.Add($"    ; {c.Numero}: ({c.Operador}, {c.Argumento1}, {c.Argumento2}, {c.Resultado}) -> concatenación, se imprime por partes");
        }

        private void Imprimir(Cuadruplo c)
        {
            List<string> partes = _concatenaciones.TryGetValue(c.Argumento1, out List<string>? p)
                ? p
                : new List<string> { c.Argumento1 };

            foreach (string parte in partes)
            {
                if (!EsCadena(parte) && !Validar(c, parte)) return;
            }

            List<string> instrucciones = new();
            foreach (string parte in partes)
            {
                if (EsCadena(parte))
                {
                    string etiqueta = $"MSG{_mensajes.Count + 1}";
                    _mensajes.Add(DeclararMensaje(etiqueta, parte[1..^1]));
                    instrucciones.Add($"MOV DX, OFFSET {etiqueta}");
                    instrucciones.Add("MOV AH, 9");
                    instrucciones.Add("INT 21H");
                }
                else
                {
                    Registrar(parte);
                    _usaImprimir = true;
                    instrucciones.Add($"MOV AX, {Operando(parte)}");
                    instrucciones.Add("CALL IMPRIMIR_NUM");
                }
            }

            // Salto de línea al terminar la instrucción.
            instrucciones.AddRange(new[] { "MOV AH, 2", "MOV DL, 13", "INT 21H", "MOV DL, 10", "INT 21H" });
            Emitir(c, instrucciones.ToArray());
        }

        private static string DeclararMensaje(string etiqueta, string texto)
        {
            if (texto.Length == 0)
                return $"    {etiqueta} DB '$'";

            char comilla = texto.Contains('"') ? '\'' : '"';
            return $"    {etiqueta} DB {comilla}{texto}{comilla}, '$'";
        }

        // Deja 1 o 0 en el resultado. MOV no altera las banderas, así que el salto usa el CMP anterior.
        private void Comparar(Cuadruplo c)
        {
            if (!Validar(c, c.Argumento1, c.Argumento2)) return;
            Registrar(c.Argumento1, c.Argumento2, c.Resultado);

            string salto = c.Operador switch
            {
                ">" => "JG",
                "<" => "JL",
                ">=" => "JGE",
                "<=" => "JLE",
                "==" => "JE",
                _ => "JNE"
            };
            string fin = $"CMP_FIN{++_contadorComparaciones}";

            Emitir(c,
                $"MOV AX, {Operando(c.Argumento1)}",
                $"CMP AX, {Operando(c.Argumento2)}",
                $"MOV {Operando(c.Resultado)}, 1",
                $"{salto} {fin}",
                $"MOV {Operando(c.Resultado)}, 0");
            _codigo.Add($"{fin}:");
        }

        // Se usa JMP para el salto real porque los saltos condicionales de 8086 solo alcanzan ±127 bytes.
        private void SaltoCondicional(Cuadruplo c)
        {
            if (!Validar(c, c.Argumento1)) return;
            Registrar(c.Argumento1);

            string omitir = $"CMP_FIN{++_contadorComparaciones}";
            string saltoOmitir = c.Operador == "IF_TRUE" ? "JE" : "JNE";
            Emitir(c,
                $"MOV AX, {Operando(c.Argumento1)}",
                "CMP AX, 0",
                $"{saltoOmitir} {omitir}",
                $"JMP {c.Resultado}");
            _codigo.Add($"{omitir}:");
        }

        // Solo se aceptan enteros ENT: constantes enteras o variables/temporales no textuales ni decimales.
        private bool Validar(Cuadruplo c, params string[] operandos)
        {
            foreach (string operando in operandos)
            {
                if (string.IsNullOrWhiteSpace(operando))
                {
                    NoSoportada(c, "falta un operando");
                    return false;
                }

                if (EnteroRegex.IsMatch(operando))
                    continue;

                if (_concatenaciones.ContainsKey(operando) || EsCadena(operando))
                {
                    NoSoportada(c, $"el texto '{operando}' solo se puede usar dentro de IMPRIMIR");
                    return false;
                }

                if (!IdentificadorRegex.IsMatch(operando))
                {
                    NoSoportada(c, $"el operando '{operando}' no es un entero ni un identificador");
                    return false;
                }

                if ((_marcoActual == null || !_marcoActual.Desplazamientos.ContainsKey(operando)) &&
                    _tipos.TryGetValue(operando, out string? tipo) && tipo != "ENT")
                {
                    NoSoportada(c, $"el tipo '{tipo}' de '{operando}' aún no está soportado");
                    return false;
                }
            }

            if (!string.IsNullOrEmpty(c.Resultado) &&
                (_marcoActual == null || !_marcoActual.Desplazamientos.ContainsKey(c.Resultado)) &&
                _tipos.TryGetValue(c.Resultado, out string? tipoResultado) && tipoResultado != "ENT")
            {
                NoSoportada(c, $"el tipo '{tipoResultado}' de '{c.Resultado}' aún no está soportado");
                return false;
            }

            return true;
        }

        private void Registrar(params string[] operandos)
        {
            foreach (string operando in operandos)
            {
                if (!string.IsNullOrEmpty(operando) && IdentificadorRegex.IsMatch(operando) &&
                    (_marcoActual == null || !_marcoActual.Desplazamientos.ContainsKey(operando)) && !_variables.Contains(operando))
                    _variables.Add(operando);
            }
        }

        private void Emitir(Cuadruplo c, params string[] instrucciones)
        {
            _codigo.Add($"    ; {c.Numero}: ({c.Operador}, {c.Argumento1}, {c.Argumento2}, {c.Resultado})");
            foreach (string instruccion in instrucciones)
                _codigo.Add($"    {instruccion}");
        }

        private void NoSoportada(Cuadruplo c, string motivo)
        {
            string mensaje = $"Cuádruplo {c.Numero} ({c.Operador}, {c.Argumento1}, {c.Argumento2}, {c.Resultado}): {motivo}.";
            Advertencias.Add(mensaje);
            _codigo.Add($"    ; NO TRADUCIDO - {mensaje}");
        }

        private string ConstruirPrograma()
        {
            StringBuilder sb = new();
            sb.AppendLine(".MODEL SMALL");
            sb.AppendLine(".STACK 100H");
            sb.AppendLine();
            sb.AppendLine(".DATA");
            foreach (string variable in _variables)
                sb.AppendLine($"    {variable} DW ?");
            foreach (string mensaje in _mensajes)
                sb.AppendLine(mensaje);
            sb.AppendLine();
            sb.AppendLine(".CODE");
            sb.AppendLine("MAIN PROC");
            sb.AppendLine("    MOV AX, @DATA");
            sb.AppendLine("    MOV DS, AX");
            sb.AppendLine();
            foreach (string linea in _codigo)
                sb.AppendLine(linea);
            sb.AppendLine();
            sb.AppendLine("    MOV AH, 4CH");
            sb.AppendLine("    INT 21H");
            sb.AppendLine("MAIN ENDP");

            if (_usaImprimir)
            {
                sb.AppendLine();
                sb.Append(RutinaImprimir);
            }

            if (_usaLeer)
            {
                sb.AppendLine();
                sb.Append(RutinaLeer);
            }

            sb.AppendLine();
            sb.AppendLine("END MAIN");
            return sb.ToString();
        }

        // Imprime el entero con signo de AX (sin salto de línea).
        private const string RutinaImprimir =
            "IMPRIMIR_NUM PROC\r\n" +
            "    PUSH AX\r\n" +
            "    PUSH BX\r\n" +
            "    PUSH CX\r\n" +
            "    PUSH DX\r\n" +
            "    CMP AX, 0\r\n" +
            "    JGE POSITIVO\r\n" +
            "    PUSH AX\r\n" +
            "    MOV DL, '-'\r\n" +
            "    MOV AH, 2\r\n" +
            "    INT 21H\r\n" +
            "    POP AX\r\n" +
            "    NEG AX\r\n" +
            "POSITIVO:\r\n" +
            "    MOV BX, 10\r\n" +
            "    XOR CX, CX\r\n" +
            "DIVIDIR:\r\n" +
            "    XOR DX, DX\r\n" +
            "    DIV BX\r\n" +
            "    PUSH DX\r\n" +
            "    INC CX\r\n" +
            "    CMP AX, 0\r\n" +
            "    JNE DIVIDIR\r\n" +
            "MOSTRAR:\r\n" +
            "    POP DX\r\n" +
            "    ADD DL, '0'\r\n" +
            "    MOV AH, 2\r\n" +
            "    INT 21H\r\n" +
            "    LOOP MOSTRAR\r\n" +
            "    POP DX\r\n" +
            "    POP CX\r\n" +
            "    POP BX\r\n" +
            "    POP AX\r\n" +
            "    RET\r\n" +
            "IMPRIMIR_NUM ENDP\r\n";

        // Lee un entero con signo del teclado hasta ENTER y lo deja en AX.
        private const string RutinaLeer =
            "LEER_NUM PROC\r\n" +
            "    PUSH BX\r\n" +
            "    PUSH CX\r\n" +
            "    PUSH DX\r\n" +
            "    XOR BX, BX\r\n" +
            "    XOR CX, CX\r\n" +
            "LEER_CAR:\r\n" +
            "    MOV AH, 1\r\n" +
            "    INT 21H\r\n" +
            "    CMP AL, '-'\r\n" +
            "    JNE NO_NEGATIVO\r\n" +
            "    MOV CX, 1\r\n" +
            "    JMP LEER_CAR\r\n" +
            "NO_NEGATIVO:\r\n" +
            "    CMP AL, 13\r\n" +
            "    JE FIN_LEER\r\n" +
            "    CMP AL, '0'\r\n" +
            "    JB LEER_CAR\r\n" +
            "    CMP AL, '9'\r\n" +
            "    JA LEER_CAR\r\n" +
            "    SUB AL, '0'\r\n" +
            "    XOR AH, AH\r\n" +
            "    PUSH AX\r\n" +
            "    MOV AX, 10\r\n" +
            "    MUL BX\r\n" +
            "    MOV BX, AX\r\n" +
            "    POP AX\r\n" +
            "    ADD BX, AX\r\n" +
            "    JMP LEER_CAR\r\n" +
            "FIN_LEER:\r\n" +
            "    CMP CX, 0\r\n" +
            "    JE FIN_SIGNO\r\n" +
            "    NEG BX\r\n" +
            "FIN_SIGNO:\r\n" +
            "    MOV DL, 10\r\n" +
            "    MOV AH, 2\r\n" +
            "    INT 21H\r\n" +
            "    POP DX\r\n" +
            "    POP CX\r\n" +
            "    MOV AX, BX\r\n" +
            "    POP BX\r\n" +
            "    RET\r\n" +
            "LEER_NUM ENDP\r\n";
    }
}
