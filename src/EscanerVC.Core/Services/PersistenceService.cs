using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using EscanerVC.Core.Models;

namespace EscanerVC.Core.Services;

/// <summary>
/// Resuelve la carpeta de datos de la app y lee/escribe los JSON persistentes
/// (config.json, indice.json, segundo_indice.json, accesos_local.json).
/// Calcado de persistence.py: misma ubicación (Documentos/OneDrive con fallback) y mismo
/// formato de archivo, para que las instalaciones existentes de la app Python sigan
/// funcionando sin que nadie tenga que migrar nada a mano.
/// </summary>
public sealed class PersistenceService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        // Equivalente a ensure_ascii=False en Python: no escapar tildes/ñ/etc.
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All),
    };

    private static readonly UTF8Encoding Utf8NoBom = new(encoderShouldEmitUTF8Identifier: false);

    public string DataDir { get; }
    public string ConfigPath { get; }
    public string IndicePath { get; }
    public string SegundoIndicePath { get; }
    public string AccesosLocalPath { get; }
    public string ItemsFaltantesPermanentesPath { get; }

    public PersistenceService(string appFolderName = "EscanerVC")
    {
        DataDir = GetDataDir(appFolderName);
        ConfigPath = Path.Combine(DataDir, "config.json");
        IndicePath = Path.Combine(DataDir, "indice.json");
        SegundoIndicePath = Path.Combine(DataDir, "segundo_indice.json");
        AccesosLocalPath = Path.Combine(DataDir, "accesos_local.json");
        ItemsFaltantesPermanentesPath = Path.Combine(DataDir, "items_faltantes_permanentes.json");

        MigrateLegacyCache(DataDir, appFolderName);
    }

    private PersistenceService(string explicitDataDir, bool _skipResolution)
    {
        DataDir = explicitDataDir;
        Directory.CreateDirectory(DataDir);
        ConfigPath = Path.Combine(DataDir, "config.json");
        IndicePath = Path.Combine(DataDir, "indice.json");
        SegundoIndicePath = Path.Combine(DataDir, "segundo_indice.json");
        AccesosLocalPath = Path.Combine(DataDir, "accesos_local.json");
        ItemsFaltantesPermanentesPath = Path.Combine(DataDir, "items_faltantes_permanentes.json");
        // Sin migración legacy: el llamador ya eligió explícitamente dónde vivir.
    }

    /// <summary>
    /// Crea una instancia apuntando a una carpeta de datos explícita, sin resolver
    /// Documentos/OneDrive ni migrar cachés legacy. Pensada para tests y para cuando el
    /// llamador ya sabe cuál es la carpeta correcta.
    /// </summary>
    public static PersistenceService ForDirectory(string dataDir) => new(dataDir, true);

    // ---- Resolución de rutas (port de persistence.py) ----

    public static string GetDocumentsDir()
    {
        var home = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        var oneDriveCandidate = Path.Combine(home, "OneDrive");
        var oneDrive = Directory.Exists(oneDriveCandidate) ? oneDriveCandidate : "";

        var candidates = new List<string>();
        if (!string.IsNullOrEmpty(oneDrive))
        {
            candidates.Add(Path.Combine(oneDrive, "Documentos"));
            candidates.Add(Path.Combine(oneDrive, "Documents"));
        }
        candidates.Add(Path.Combine(home, "Documentos"));
        candidates.Add(Path.Combine(home, "Documents"));

        foreach (var candidate in candidates)
        {
            try
            {
                if (Directory.Exists(candidate))
                {
                    return candidate;
                }
            }
            catch
            {
                // seguir intentando con el siguiente candidato
            }
        }

        return home;
    }

    public static string GetDataDir(string appFolderName = "EscanerVC")
    {
        var baseDir = GetDocumentsDir();
        var dataDir = Path.Combine(baseDir, appFolderName);
        try
        {
            Directory.CreateDirectory(dataDir);
            return dataDir;
        }
        catch
        {
            var local = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appFolderName);
            Directory.CreateDirectory(local);
            return local;
        }
    }

    private static void MigrateLegacyCache(string dataDir, string appFolderName)
    {
        try
        {
            var legacyCache = Path.Combine(AppContext.BaseDirectory, "cache");
            var legacyLocal = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), appFolderName);

            foreach (var legacy in new[] { legacyCache, legacyLocal })
            {
                foreach (var name in new[] { "config.json", "indice.json", "indice.csv" })
                {
                    MaybeCopy(Path.Combine(legacy, name), Path.Combine(dataDir, name));
                }
            }
        }
        catch
        {
            // Migración best-effort, igual que el original.
        }
    }

    private static void MaybeCopy(string src, string dst)
    {
        try
        {
            if (!File.Exists(src))
            {
                return;
            }
            if (!File.Exists(dst) || File.GetLastWriteTimeUtc(src) > File.GetLastWriteTimeUtc(dst))
            {
                Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
                File.Copy(src, dst, overwrite: true);
            }
        }
        catch
        {
            // best-effort
        }
    }

    // ---- config.json ----

    public AppConfig LoadConfig()
    {
        var config = ReadJsonOrDefault<AppConfig>(ConfigPath) ?? new AppConfig();

        if (!string.IsNullOrEmpty(config.Reporte) && string.IsNullOrEmpty(config.NombreArchivoReporte))
        {
            config.NombreArchivoReporte = config.Reporte;
        }

        return config;
    }

    public void SaveConfig(AppConfig config) => WriteJson(ConfigPath, config);

    // ---- indice.json ----

    public Dictionary<string, IndiceEntry> LoadIndice() =>
        ReadJsonOrDefault<Dictionary<string, IndiceEntry>>(IndicePath) ?? new();

    public void SaveIndice(Dictionary<string, IndiceEntry> indice) => WriteJson(IndicePath, indice);

    // ---- segundo_indice.json ----

    public HashSet<string> LoadSegundoIndice() =>
        ReadJsonOrDefault<HashSet<string>>(SegundoIndicePath) ?? new();

    public void SaveSegundoIndice(IEnumerable<string> segundoIndice) =>
        WriteJson(SegundoIndicePath, segundoIndice.ToList());

    public void BorrarSegundoIndice()
    {
        if (File.Exists(SegundoIndicePath))
        {
            File.Delete(SegundoIndicePath);
        }
    }

    // ---- accesos_local.json ----

    public List<AccesoRecord> LoadAccesos() =>
        ReadJsonOrDefault<List<AccesoRecord>>(AccesosLocalPath) ?? new();

    public void SaveAccesos(List<AccesoRecord> accesos) => WriteJson(AccesosLocalPath, accesos);

    public void AppendAcceso(AccesoRecord acceso)
    {
        var accesos = LoadAccesos();
        accesos.Add(acceso);
        SaveAccesos(accesos);
    }

    // ---- items_faltantes_permanentes.json ----
    // Lista incremental de items marcados como faltantes durante el escaneo en vivo. No es
    // lo mismo que el "segundo índice" de BaseVerificationService (ese se recalcula entero
    // en cada actualización de índice) — esta lista es la que alimenta el reporte de
    // exportación. Viene de _obtener_items_faltantes/_detectar_y_guardar_items_faltantes/
    // _limpiar_items_faltantes en Escaner_1_0_1a.py.

    public List<string> LoadItemsFaltantesPermanentes() =>
        ReadJsonOrDefault<List<string>>(ItemsFaltantesPermanentesPath) ?? new();

    public void SaveItemsFaltantesPermanentes(List<string> items) => WriteJson(ItemsFaltantesPermanentesPath, items);

    /// <summary>Agrega el item si aún no está en la lista. Devuelve true si lo agregó.</summary>
    public bool AppendItemFaltantePermanente(string codigo)
    {
        var items = LoadItemsFaltantesPermanentes();
        if (items.Contains(codigo))
        {
            return false;
        }
        items.Add(codigo);
        SaveItemsFaltantesPermanentes(items);
        return true;
    }

    public void LimpiarItemsFaltantesPermanentes() => SaveItemsFaltantesPermanentes(new List<string>());

    // ---- helpers ----

    private static T? ReadJsonOrDefault<T>(string path)
    {
        if (!File.Exists(path))
        {
            return default;
        }
        try
        {
            var json = File.ReadAllText(path, Encoding.UTF8);
            return JsonSerializer.Deserialize<T>(json, JsonOptions);
        }
        catch
        {
            return default;
        }
    }

    private void WriteJson<T>(string path, T value)
    {
        Directory.CreateDirectory(DataDir);
        var json = JsonSerializer.Serialize(value, JsonOptions);
        File.WriteAllText(path, json, Utf8NoBom);
    }
}
