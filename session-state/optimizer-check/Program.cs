using AnalizadorLexico;

static Cuadruplo Q(string op, string a = "", string b = "", string r = "") => new() { Operador = op, Argumento1 = a, Argumento2 = b, Resultado = r };
static void Check(bool condition, string message) { if (!condition) throw new Exception(message); }
static List<Cuadruplo> Optimize(params Cuadruplo[] input) => new Optimizacion().Optimizar(input.ToList());

var code = Optimize(Q("=", "0", "", "A"), Q("=", "0", "", "B"), Q("=", "0", "", "R"),
    Q("PRINT", "\"Ingresa el primer numero:\""), Q("READ", "A"),
    Q("PRINT", "\"Ingresa el segundo numero:\""), Q("READ", "B"),
    Q("+", "A", "B", "t1"), Q("=", "t1", "", "R"),
    Q("+", "\"El resultado es:\"", "R", "t2"), Q("PRINT", "t2"));
Check(code.Where(x => x.Operador == "READ").Select(x => x.Argumento1).SequenceEqual(new[] { "A", "B" }), "READ destinos incorrectos");
Check(code.Any(x => x.Operador == "+" && x.Argumento1 == "A" && x.Argumento2 == "B"), "Suma reemplazada incorrectamente");
var generator = new GeneradorCodigoEnsamblador();
string asm = generator.Generar(code, new[] { new Simbolo { Nombre = "A", Tipo = "ENT" }, new Simbolo { Nombre = "B", Tipo = "ENT" }, new Simbolo { Nombre = "R", Tipo = "ENT" } });
Check(generator.Advertencias.Count == 0, string.Join("; ", generator.Advertencias));
Check(asm.Contains("MOV A, AX") && asm.Contains("MOV B, AX") && asm.Contains("ADD AX, B") && asm.Contains("El resultado es:"), "Faltan instrucciones de suma o impresión");

static string RunIr(List<Cuadruplo> instructions, params int[] input)
{
    var values = new Dictionary<string, object>();
    var output = new List<string>();
    var numbers = new Queue<int>(input);
    object Value(string operand) => operand.StartsWith('"') ? operand[1..^1] : int.TryParse(operand, out int n) ? n : values[operand];
    foreach (var instruction in instructions)
    {
        switch (instruction.Operador)
        {
            case "=": values[instruction.Resultado] = Value(instruction.Argumento1); break;
            case "READ": values[instruction.Argumento1] = numbers.Dequeue(); break;
            case "+":
                object a = Value(instruction.Argumento1), b = Value(instruction.Argumento2);
                values[instruction.Resultado] = a is int x && b is int y ? x + y : $"{a}{b}";
                break;
            case "PRINT": output.Add(Value(instruction.Argumento1).ToString()!); break;
            default: throw new Exception($"Operador de prueba no previsto: {instruction.Operador}");
        }
    }
    return output.Last();
}
Check(RunIr(code, 4, 2) == "El resultado es:6", "Resultado esperado de 4 + 2");
Check(RunIr(code, -4, 4) == "El resultado es:0", "Resultado esperado de -4 + 4");

var zero = Optimize(Q("=", "0", "", "R"), Q("+", "\"Resultado:\"", "R", "t1"), Q("PRINT", "t1"));
Check(zero.Any(x => x.Operador == "+" && x.Argumento1 == "\"Resultado:\"" && x.Argumento2 == "0"), "Se eliminó el cero de una concatenación");
generator.Generar(zero, new[] { new Simbolo { Nombre = "R", Tipo = "ENT" } });
Check(generator.Advertencias.Count == 0, "Concatenación con cero no traducible");

var copies = Optimize(Q("=", "B", "", "A"), Q("READ", "B"), Q("PRINT", "A"));
Check(copies.Last().Argumento1 == "A" && copies[1].Argumento1 == "B", "Copia inválida después de READ");
var loop = Optimize(Q("=", "0", "", "A"), Q("LABEL", "", "", "L1"), Q("READ", "A"), Q("+", "A", "1", "t1"), Q("PRINT", "t1"), Q("GOTO", "", "", "L1"));
Check(loop.FindIndex(x => x.Operador == "+") > loop.FindIndex(x => x.Operador == "READ"), "Se movió la suma antes de la lectura del ciclo");

var ten = Optimize(Q("=", "0", "", "SU"), Q("=", "0", "", "VA"), Q("=", "1", "", "C"),
    Q("LABEL", "", "", "L1"), Q("<=", "C", "10", "t1"), Q("IF_TRUE", "t1", "", "L2"),
    Q("GOTO", "", "", "L3"), Q("LABEL", "", "", "L2"), Q("READ", "VA"),
    Q("+", "SU", "VA", "t2"), Q("=", "t2", "", "SU"), Q("+", "C", "1", "t3"),
    Q("=", "t3", "", "C"), Q("GOTO", "", "", "L1"), Q("LABEL", "", "", "L3"),
    Q("+", "\"La suma es:\"", "SU", "t4"), Q("PRINT", "t4"));
string loopAsm = generator.Generar(ten, new[] { new Simbolo { Nombre = "SU", Tipo = "ENT" }, new Simbolo { Nombre = "VA", Tipo = "ENT" }, new Simbolo { Nombre = "C", Tipo = "ENT" } });
Check(generator.Advertencias.Count == 0 && loopAsm.Contains("MOV VA, AX") && loopAsm.Contains("ADD AX, VA") && loopAsm.Contains("JMP L1"), "Regresión en el algoritmo de diez lecturas");
Console.WriteLine("OK: suma de dos, concatenación con cero, copia y lectura en ciclo.");
