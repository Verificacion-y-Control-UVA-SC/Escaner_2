using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EscanerVC.Core.Models;
using EscanerVC.Core.Services;
using EscanerVC_App.Services;

namespace EscanerVC_App.ViewModels;

/// <summary>
/// ViewModel de la pestaña Configuración: gestión de archivos (CLP/SHU/Reporte/Base) y
/// actualización del índice de búsqueda. Port funcional de _configurar_configuracion y
/// los métodos cargar_archivo_*/limpiar_archivo_*/actualizar_indice en Escaner_1_0_1a.py.
/// </summary>
public partial class ConfiguracionViewModel : ObservableObject
{
    private readonly PersistenceService _persistence;
    private readonly ExcelIndexService _excelIndexService;
    private readonly BaseVerificationService _baseVerification;
    private readonly ThemeService _themeService;

    [ObservableProperty] private string _clpPath = "";
    [ObservableProperty] private string _shuPath = "";
    [ObservableProperty] private string _reportePath = "";
    [ObservableProperty] private string _baseDatosPath = "";
    [ObservableProperty] private string _tipoArchivoActivo = "";
    [ObservableProperty] private string _ultimaActualizacion = "Nunca";
    [ObservableProperty] private string _estadoBaseDatos = "No cargada";
    [ObservableProperty] private int _totalRegistrosIndice;
    [ObservableProperty] private bool _isBusy;
    [ObservableProperty] private string? _statusMessage;
    [ObservableProperty] private bool _isDarkMode;

    public ConfiguracionViewModel(
        PersistenceService persistence, ExcelIndexService excelIndexService,
        BaseVerificationService baseVerification, ThemeService themeService)
    {
        _persistence = persistence;
        _excelIndexService = excelIndexService;
        _baseVerification = baseVerification;
        _themeService = themeService;
        _isDarkMode = _themeService.IsDarkMode;

        CargarDesdeConfig();
    }

    partial void OnIsDarkModeChanged(bool value) => _themeService.SetDarkMode(value);

    private void CargarDesdeConfig()
    {
        var config = _persistence.LoadConfig();
        ClpPath = config.Clp;
        ShuPath = config.Shu;
        ReportePath = config.Reporte;
        BaseDatosPath = config.BaseDatos;
        TipoArchivoActivo = config.TipoArchivoActivo;
        UltimaActualizacion = config.UltimaActualizacion;
        TotalRegistrosIndice = _persistence.LoadIndice().Count;

        if (_baseVerification.BasePath is null && !string.IsNullOrEmpty(BaseDatosPath) && File.Exists(BaseDatosPath))
        {
            _baseVerification.CargarBaseDesdeRuta(BaseDatosPath);
        }
        ActualizarEstadoBaseDatos();
    }

    private void ActualizarEstadoBaseDatos() => EstadoBaseDatos = _baseVerification.BasePath is not null
        ? $"{_baseVerification.BaseData.Count:N0} elementos"
        : "No cargada";

    public void CargarClp(string ruta)
    {
        var config = _persistence.LoadConfig();
        config.Shu = "";
        config.Clp = ruta;
        config.TipoArchivoActivo = "clp";
        _persistence.SaveConfig(config);

        ShuPath = "";
        ClpPath = ruta;
        TipoArchivoActivo = "clp";
        StatusMessage = null;
    }

    public void CargarShu(string ruta)
    {
        var config = _persistence.LoadConfig();
        config.Clp = "";
        config.Shu = ruta;
        config.TipoArchivoActivo = "shu";
        _persistence.SaveConfig(config);

        ClpPath = "";
        ShuPath = ruta;
        TipoArchivoActivo = "shu";
        StatusMessage = null;
    }

    public void CargarReporte(string ruta)
    {
        var config = _persistence.LoadConfig();
        config.Reporte = ruta;
        config.NombreArchivoReporte = ruta;
        _persistence.SaveConfig(config);

        ReportePath = ruta;
        StatusMessage = null;
    }

    public bool CargarBase(string ruta)
    {
        if (!_baseVerification.CargarBaseDesdeRuta(ruta))
        {
            StatusMessage = "No se pudo cargar la base de datos.";
            return false;
        }

        var config = _persistence.LoadConfig();
        config.BaseDatos = ruta;
        _persistence.SaveConfig(config);

        BaseDatosPath = ruta;
        ActualizarEstadoBaseDatos();
        StatusMessage = $"Base de datos cargada: {_baseVerification.BaseData.Count:N0} elementos.";
        return true;
    }

    [RelayCommand]
    private void LimpiarClp()
    {
        var config = _persistence.LoadConfig();
        config.Clp = "";
        config.TipoArchivoActivo = "";
        _persistence.SaveConfig(config);
        ClpPath = "";
        TipoArchivoActivo = "";
    }

    [RelayCommand]
    private void LimpiarShu()
    {
        var config = _persistence.LoadConfig();
        config.Shu = "";
        config.TipoArchivoActivo = "";
        _persistence.SaveConfig(config);
        ShuPath = "";
        TipoArchivoActivo = "";
    }

    [RelayCommand]
    private void LimpiarReporte()
    {
        var config = _persistence.LoadConfig();
        config.Reporte = "";
        config.NombreArchivoReporte = "";
        _persistence.SaveConfig(config);
        ReportePath = "";
    }

    [RelayCommand]
    private void LimpiarBase()
    {
        var config = _persistence.LoadConfig();
        config.BaseDatos = "";
        _persistence.SaveConfig(config);

        _baseVerification.Reset();
        _persistence.BorrarSegundoIndice();

        BaseDatosPath = "";
        ActualizarEstadoBaseDatos();
    }

    [RelayCommand]
    private async Task ActualizarIndiceAsync()
    {
        var config = _persistence.LoadConfig();
        var tipo = TipoArchivoExtensions.ParseConfigValue(config.TipoArchivoActivo);
        var archivoCodigos = tipo == TipoArchivo.Clp ? config.Clp : config.Shu;

        if (string.IsNullOrEmpty(archivoCodigos))
        {
            StatusMessage = "Debes cargar el archivo CLP o SHU.";
            return;
        }
        if (string.IsNullOrEmpty(config.Reporte))
        {
            StatusMessage = "Debes cargar el archivo de Tipos de Procesos.";
            return;
        }

        IsBusy = true;
        StatusMessage = null;
        try
        {
            var resultado = await Task.Run(() => _excelIndexService.ConstruirIndice(archivoCodigos, config.Reporte, tipo));
            _persistence.SaveIndice(resultado.Indice);

            config.UltimaActualizacion = DateTime.Now.ToString("dd/MM/yyyy HH:mm");
            _persistence.SaveConfig(config);

            TotalRegistrosIndice = resultado.Indice.Count;
            UltimaActualizacion = config.UltimaActualizacion;

            var mensajeDuplicados = resultado.Duplicados > 0 ? $" ({resultado.Duplicados} duplicados descartados)" : "";
            StatusMessage = $"Índice actualizado: {resultado.Indice.Count:N0} registros{mensajeDuplicados}.";

            if (_baseVerification.BasePath is not null)
            {
                var itemsCrudos = await Task.Run(() => _excelIndexService.ExtraerItemsCrudos(archivoCodigos, tipo));
                _baseVerification.RecalcularSegundoIndice(itemsCrudos);
                _persistence.SaveSegundoIndice(_baseVerification.SegundoIndice);
            }
        }
        catch (Exception ex)
        {
            StatusMessage = $"Error al actualizar el índice: {ex.Message}";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
