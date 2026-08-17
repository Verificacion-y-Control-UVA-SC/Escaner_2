using System.Collections.ObjectModel;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EscanerVC.Core.Models;
using EscanerVC.Core.Services;
using EscanerVC.Core.Services.Reporting;

namespace EscanerVC_App.ViewModels;

/// <summary>
/// ViewModel de la pestaña Escáner: búsqueda de códigos, verificación contra la base
/// general, estadísticas y exportación de reporte. Equivale a buscar_codigo,
/// _detectar_y_guardar_items_faltantes y exportar_estadisticas en Escaner_1_0_1a.py.
/// </summary>
public partial class EscanerViewModel : ObservableObject
{
    private readonly PersistenceService _persistence;
    private readonly BaseVerificationService _baseVerification;
    private readonly ReportDataBuilder _reportDataBuilder;
    private readonly ReportGenerator _reportGenerator;
    private readonly ExcelIndexService _excelIndexService;
    private readonly MissingItemCaptureService _missingItemCaptureService;
    private readonly ReporteEditingService _reporteEditingService;

    private SearchService _searchService = new(new Dictionary<string, IndiceEntry>());

    [ObservableProperty] private string _codigoInput = "";
    [ObservableProperty] private bool _indiceCargado;
    [ObservableProperty] private string _cajasEscaneadas = "0";
    [ObservableProperty] private string _totalEscaneos = "0";
    [ObservableProperty] private string _estadoBase = "";
    [ObservableProperty] private string? _mensaje;
    [ObservableProperty] private SearchMatch? _resultadoSeleccionado;
    [ObservableProperty] private bool _isBusy;

    public ObservableCollection<SearchMatch> Resultados { get; } = new();

    public EscanerViewModel(
        PersistenceService persistence,
        BaseVerificationService baseVerification,
        ReportDataBuilder reportDataBuilder,
        ReportGenerator reportGenerator,
        ExcelIndexService excelIndexService,
        MissingItemCaptureService missingItemCaptureService,
        ReporteEditingService reporteEditingService)
    {
        _persistence = persistence;
        _baseVerification = baseVerification;
        _reportDataBuilder = reportDataBuilder;
        _reportGenerator = reportGenerator;
        _excelIndexService = excelIndexService;
        _missingItemCaptureService = missingItemCaptureService;
        _reporteEditingService = reporteEditingService;

        RecargarIndice();
        ActualizarEstadisticasDesdeConfig();
    }

    public void RecargarIndice()
    {
        var indice = _persistence.LoadIndice();
        _searchService = new SearchService(indice);
        IndiceCargado = indice.Count > 0;
    }

    private void ActualizarEstadisticasDesdeConfig()
    {
        var config = _persistence.LoadConfig();
        CajasEscaneadas = config.ItemsEscaneados.Count.ToString();
        TotalEscaneos = config.TotalEscaneos.ToString();
    }

    [RelayCommand]
    private void Buscar()
    {
        Mensaje = null;
        var codigo = CodigoInput.Trim();

        if (string.IsNullOrEmpty(codigo))
        {
            Mensaje = "Ingrese un código válido";
            CodigoInput = "";
            return;
        }

        if (!IndiceCargado)
        {
            Mensaje = "El índice no está cargado. Por favor, actualice el índice.";
            CodigoInput = "";
            return;
        }

        var resultados = _searchService.Buscar(codigo);
        Resultados.Clear();
        foreach (var r in resultados)
        {
            Resultados.Add(r);
        }
        ResultadoSeleccionado = Resultados.FirstOrDefault();
        CodigoInput = "";

        if (resultados.Count == 0)
        {
            Mensaje = "No se encontraron coincidencias";
            return;
        }

        ActualizarEstadoBase(resultados);
        RegistrarEscaneo(resultados);
    }

    private void ActualizarEstadoBase(IReadOnlyList<SearchMatch> resultados)
    {
        if (_baseVerification.BasePath is null)
        {
            EstadoBase = "";
            return;
        }

        var faltantes = 0;
        foreach (var r in resultados)
        {
            if (_baseVerification.VerificarCodigoInmediato(r.Item))
            {
                continue;
            }
            faltantes++;
            _persistence.AppendItemFaltantePermanente(r.Item);
        }
        EstadoBase = faltantes > 0 ? $"Faltantes: {faltantes}" : "Base OK";
    }

    private void RegistrarEscaneo(IReadOnlyList<SearchMatch> resultados)
    {
        var config = _persistence.LoadConfig();

        var items = new HashSet<string>(config.ItemsEscaneados);
        foreach (var r in resultados)
        {
            if (!string.IsNullOrEmpty(r.Item))
            {
                items.Add(r.Item);
            }
        }
        config.ItemsEscaneados = items.ToList();
        config.TotalEscaneos += 1;

        var ahora = DateTime.Now.ToString("yyyy-MM-ddTHH:mm:ss.ffffff");
        if (string.IsNullOrEmpty(config.PrimerEscaneo))
        {
            config.PrimerEscaneo = ahora;
            config.KpiInicio = ahora;
        }
        config.UltimoEscaneo = ahora;

        _persistence.SaveConfig(config);

        CajasEscaneadas = items.Count.ToString();
        TotalEscaneos = config.TotalEscaneos.ToString();
    }

    [RelayCommand]
    private void ResetearEstadisticas()
    {
        var config = _persistence.LoadConfig();
        config.ItemsEscaneados = new List<string>();
        config.TotalEscaneos = 0;
        config.PrimerEscaneo = "";
        config.UltimoEscaneo = "";
        config.KpiInicio = "";
        _persistence.SaveConfig(config);

        CajasEscaneadas = "0";
        TotalEscaneos = "0";
        EstadoBase = "";
        Resultados.Clear();
        ResultadoSeleccionado = null;
    }

    /// <summary>Arma los datos del reporte; la página se encarga de pedir la carpeta destino y generar los archivos.</summary>
    public ReportData PrepararDatosReporte()
    {
        var config = _persistence.LoadConfig();
        var itemsFaltantes = _persistence.LoadItemsFaltantesPermanentes();
        return _reportDataBuilder.Construir(config, itemsFaltantes, config.ItemsEscaneados);
    }

    public async Task<(bool Pdf, bool Excel)> ExportarReporteAsync(string carpetaDestino, string? logoPath)
    {
        IsBusy = true;
        try
        {
            var config = _persistence.LoadConfig();
            var data = PrepararDatosReporte();
            var basePath = Path.Combine(carpetaDestino, $"reporte_escaneo_{DateTime.Now:yyyyMMdd_HHmmss}");
            return await Task.Run(() => _reportGenerator.GenerarAmbos(data, config, basePath, logoPath));
        }
        finally
        {
            IsBusy = false;
        }
    }

    // ---- Verificar base / captura de items faltantes (verificar_base_datos + guardar_datos_capturados) ----

    /// <summary>Si hay una base de datos general cargada (Configuración > Cargar Archivo Base).</summary>
    public bool BaseDatosCargada => _baseVerification.BasePath is not null;

    /// <summary>Items únicos del escaneo actual que no están en la base de datos general.</summary>
    public List<string> ObtenerItemsFaltantesActuales()
    {
        var itemsUnicos = Resultados.Select(r => r.Item).Where(i => !string.IsNullOrEmpty(i)).Distinct().ToList();
        return itemsUnicos.Count == 0 ? new List<string>() : _baseVerification.VerificarItemsFaltantes(itemsUnicos);
    }

    /// <summary>Tipo/norma/criterio/descripción por item, tal como están hoy en el archivo de Tipos de Proceso.</summary>
    public IReadOnlyDictionary<string, ExcelIndexService.FilaReporte> ObtenerFilaReportePorItem()
    {
        var config = _persistence.LoadConfig();
        if (string.IsNullOrEmpty(config.Reporte) || !File.Exists(config.Reporte))
        {
            return new Dictionary<string, ExcelIndexService.FilaReporte>();
        }
        return _excelIndexService.ObtenerPrimeraFilaReportePorItem(config.Reporte);
    }

    /// <summary>Guarda un item capturado en la base general y en la hoja BaseDeEtiquetado del reporte.</summary>
    public void GuardarItemCapturado(string item, IReadOnlyDictionary<string, string> camposCapturados, string nomItem, string descripcionItem)
    {
        var itemCompleto = _missingItemCaptureService.ConstruirItemCompleto(item, camposCapturados, nomItem, descripcionItem);
        _baseVerification.AgregarItemCompleto(itemCompleto);
        _baseVerification.GuardarBaseDatos();

        var config = _persistence.LoadConfig();
        if (!string.IsNullOrEmpty(config.Reporte) && File.Exists(config.Reporte))
        {
            _missingItemCaptureService.GuardarEnBaseDeEtiquetado(config.Reporte, item, camposCapturados, nomItem, descripcionItem);
        }

        EstadoBase = _baseVerification.VerificarItemsFaltantes(Resultados.Select(r => r.Item).Distinct().ToList()).Count > 0
            ? EstadoBase
            : "Base OK";
    }

    // ---- Editor de items (abrir_editor_items + guardar_cambios_items) ----

    /// <summary>Item -> (nuevo tipo de proceso, nuevo criterio). Devuelve cuántos items cambiaron de verdad.</summary>
    public int GuardarEdicionesDeItems(IReadOnlyDictionary<string, (string NuevoTipo, string NuevoCriterio)> ediciones)
    {
        var config = _persistence.LoadConfig();
        if (string.IsNullOrEmpty(config.Reporte) || !File.Exists(config.Reporte))
        {
            return 0;
        }

        var cambios = _reporteEditingService.GuardarEdiciones(config.Reporte, ediciones);
        if (cambios == 0)
        {
            return 0;
        }

        // Como en guardar_cambios_items: hay que reconstruir el índice y recargar la base general.
        var tipoArchivo = TipoArchivoExtensions.ParseConfigValue(config.TipoArchivoActivo);
        var archivoActivo = tipoArchivo == TipoArchivo.Clp ? config.Clp : config.Shu;
        if (!string.IsNullOrEmpty(archivoActivo) && File.Exists(archivoActivo))
        {
            var resultado = _excelIndexService.ConstruirIndice(archivoActivo, config.Reporte, tipoArchivo);
            _persistence.SaveIndice(resultado.Indice);
            config.UltimaActualizacion = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            _persistence.SaveConfig(config);
            RecargarIndice();
        }

        if (_baseVerification.BasePath is not null)
        {
            _baseVerification.CargarBaseDesdeRuta(_baseVerification.BasePath);
        }

        Resultados.Clear();
        ResultadoSeleccionado = null;
        EstadoBase = "";

        return cambios;
    }
}
