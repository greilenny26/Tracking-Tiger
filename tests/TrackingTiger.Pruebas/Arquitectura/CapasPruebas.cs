namespace TrackingTiger.Pruebas.Arquitectura;

// RD-01, RD-02 y RD-03: cada módulo tiene sus propias capas y las dependencias van en un solo sentido
// (docs/adr/0002-capas-por-modulo.md). Revisa los using del código fuente: el proyecto no usa nombres
// completos de tipos, así que toda dependencia entre capas aparece como un using.
public sealed class CapasPruebas
{
    private static readonly string[] Capas = ["Api", "Aplicacion", "Dominio", "Infraestructura"];

    // Piezas compartidas del Core que no son módulos: utilidades, la base de datos y el manejo de errores HTTP.
    private static readonly string[] Compartidas = ["Comun", "Persistencia", "Web"];

    private static readonly string Fuente = BuscarFuente();

    [Fact]
    public void CadaModulo_TieneSusArchivosDentroDeSusCapas()
    {
        // Preparar
        var modulos = Modulos();

        // Actuar
        var fueraDeCapa = modulos
            .SelectMany(m => Directory.GetFiles(m, "*.cs", SearchOption.TopDirectoryOnly))
            .Concat(modulos.SelectMany(Directory.GetDirectories).Where(d => !Capas.Contains(Path.GetFileName(d))))
            .Select(Relativa)
            .ToList();

        // Verificar
        Assert.NotEmpty(modulos);
        Assert.Empty(fueraDeCapa);
    }

    [Fact]
    public void CadaArchivo_TieneElNamespaceDeSuCarpeta()
    {
        // Preparar y actuar
        var distintos = ArchivosDeCapa(Capas)
            .Where(a => !File.ReadAllText(a).Contains($"namespace {NamespaceEsperado(a)};"))
            .Select(Relativa)
            .ToList();

        // Verificar
        Assert.Empty(distintos);
    }

    [Fact]
    public void Dominio_NoDependeDeOtrasCapasNiDeLaBaseNiDeHttp()
    {
        var prohibidos = UsingsProhibidos(["Dominio"],
            [".Api", ".Aplicacion", ".Infraestructura", "Tracking_Tiger.Core.Persistencia", "Microsoft.EntityFrameworkCore", "Microsoft.AspNetCore"]);

        Assert.Empty(prohibidos);
    }

    [Fact]
    public void Aplicacion_NoDependeDeApiNiDeInfraestructuraNiDeHttp()
    {
        var prohibidos = UsingsProhibidos(["Aplicacion"], [".Api", ".Infraestructura", "Microsoft.AspNetCore"]);

        Assert.Empty(prohibidos);
    }

    [Fact]
    public void Infraestructura_NoDependeDeApi()
    {
        var prohibidos = UsingsProhibidos(["Infraestructura"], [".Api"]);

        Assert.Empty(prohibidos);
    }

    // RD-03: si se elimina el módulo de negocio, el Core sigue compilando.
    [Fact]
    public void Core_NoDependeDelModuloDeNegocio()
    {
        var conNegocio = Directory.GetFiles(Path.Combine(Fuente, "Core"), "*.cs", SearchOption.AllDirectories)
            .Where(a => File.ReadAllText(a).Contains("Tracking_Tiger.Negocio"))
            .Select(Relativa)
            .ToList();

        Assert.Empty(conNegocio);
    }

    private static List<string> Modulos() =>
        Directory.GetDirectories(Path.Combine(Fuente, "Core"))
            .Where(d => !Compartidas.Contains(Path.GetFileName(d)))
            .Concat(Directory.GetDirectories(Path.Combine(Fuente, "Negocio")))
            .ToList();

    private static IEnumerable<string> ArchivosDeCapa(IEnumerable<string> capas) =>
        Modulos().SelectMany(m => capas
            .Select(c => Path.Combine(m, c))
            .Where(Directory.Exists)
            .SelectMany(c => Directory.GetFiles(c, "*.cs", SearchOption.AllDirectories)));

    // "using X;" de los archivos de esas capas cuyo X termina en (o empieza por) un nombre prohibido.
    private static List<string> UsingsProhibidos(string[] capas, string[] prohibidos) =>
        ArchivosDeCapa(capas)
            .SelectMany(a => File.ReadLines(a)
                .Where(l => l.StartsWith("using ") && l.EndsWith(';'))
                .Select(l => l[6..^1])
                .Where(ns => prohibidos.Any(p => p.StartsWith('.') ? ns.EndsWith(p) : ns.StartsWith(p)))
                .Select(ns => $"{Relativa(a)} usa {ns}"))
            .ToList();

    private static string NamespaceEsperado(string archivo) =>
        "Tracking_Tiger." + Path.GetRelativePath(Fuente, Path.GetDirectoryName(archivo)!).Replace(Path.DirectorySeparatorChar, '.');

    private static string Relativa(string ruta) => Path.GetRelativePath(Fuente, ruta);

    // Sube desde la carpeta de la prueba hasta la raíz del repositorio (donde está TrackingTiger.sln).
    private static string BuscarFuente()
    {
        var carpeta = new DirectoryInfo(AppContext.BaseDirectory);
        while (carpeta is not null && !File.Exists(Path.Combine(carpeta.FullName, "TrackingTiger.sln")))
            carpeta = carpeta.Parent;

        return Path.Combine(carpeta?.FullName ?? throw new DirectoryNotFoundException("No se encontró TrackingTiger.sln."),
            "src", "TrackingTiger");
    }
}
