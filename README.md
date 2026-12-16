# CompiladorCC

Compilador didáctico para el lenguaje CC. Incluye análisis léxico, sintáctico y semántico, generación y optimización de código intermedio, y generación de ensamblador TASM para 8086.

## Requisitos

- Windows 10 o posterior.
- .NET 10 SDK.
- SQL Server Express (o una instancia compatible) accesible como `tcp:Anapaula,1433`.
- SQL Server Management Studio (SSMS) para ejecutar el script de inicialización.

## Preparar la base de datos

1. Abre `scripts.sql` en SSMS y ejecútalo contra la instancia `tcp:Anapaula,1433`. El script crea la base `AnalizadorLexico` si no existe, crea la tabla de transiciones léxicas y carga sus datos.
2. De forma predeterminada, la aplicación se conecta a `tcp:Anapaula,1433` y a la base `AnalizadorLexico`, usando autenticación de Windows.
3. Para usar otra instancia, define `COMPILADORCC_SQL_CONNECTION_STRING` antes de iniciar la aplicación. Por ejemplo, en PowerShell:

   ```powershell
   $env:COMPILADORCC_SQL_CONNECTION_STRING = "Server=localhost;Database=AnalizadorLexico;Trusted_Connection=True;TrustServerCertificate=True;"
   ```

El script vuelve a cargar los datos de la tabla `dbo.AnalizadorLexico` cada vez que se ejecuta. No elimina ni recrea la base de datos.

## Restaurar, compilar y ejecutar

Desde la carpeta del repositorio:

```powershell
dotnet restore .\CompiladorCC.slnx
dotnet build .\CompiladorCC.slnx
dotnet run --project .\CompiladorCC\CompiladorCC.csproj
```

También puedes abrir `CompiladorCC.slnx` en Visual Studio con la carga de trabajo **Desarrollo de escritorio de .NET**.

## Estructura principal

- `CompiladorCC/`: aplicación Windows Forms y etapas del compilador.
- `scripts.sql`: base de datos y tabla de transiciones léxicas precargada.
- `CompiladorCC/Algoritmos/`: programas de ejemplo y archivos de ensamblador.

La generación de ensamblador cubre un subconjunto de las instrucciones del lenguaje y puede mostrar advertencias para operaciones aún no soportadas.
