using EscanerVC.Core.Services;
using EscanerVC.Core.Services.Auth;
using EscanerVC.Core.Services.Reporting;
using EscanerVC_App.Services;
using EscanerVC_App.ViewModels;
using EscanerVC_App.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;

namespace EscanerVC_App;

/// <summary>
/// Punto de composición de la app: registra los servicios de EscanerVC.Core y los
/// ViewModel en un contenedor de DI simple (ServiceCollection directo, sin todo
/// Microsoft.Extensions.Hosting — es una app de escritorio, no necesita el ciclo de vida
/// de un host genérico).
/// </summary>
public partial class App : Application
{
    // Login vía Supabase (ver db/schema.sql): la tabla de técnicos tiene Row Level
    // Security sin políticas, así que esta llave "publishable" solo sirve para invocar
    // verificar_credenciales(usuario, password) — no puede leer la tabla ni tocar nada
    // más. Para eso Supabase la diseñó pública/embebible en el cliente, a diferencia de
    // una contraseña de base de datos de verdad.
    private const string SupabaseUrl = "https://pdjsntxdvgvtcughilat.supabase.co";
    private const string SupabasePublishableKey = "sb_publishable_2dc36kJSqzfHQ8gBczSfIQ_E1eECupu";

    public static IServiceProvider Services { get; private set; } = null!;
    public static Window? MainWindowInstance { get; private set; }

    private Window? _window;

    public App()
    {
        InitializeComponent();
        var services = new ServiceCollection();
        ConfigureServices(services);
        Services = services.BuildServiceProvider();
    }

    private static void ConfigureServices(IServiceCollection services)
    {
        services.AddSingleton<PersistenceService>();
        services.AddSingleton<ExcelIndexService>();
        services.AddSingleton(CrearBaseVerificationService);
        services.AddSingleton<ReportDataBuilder>();
        services.AddSingleton<ReportPdfService>();
        services.AddSingleton<ReportExcelService>();
        services.AddSingleton<ReportGenerator>();
        services.AddSingleton<LocalAccessLogService>();
        services.AddSingleton<MissingItemCaptureService>();
        services.AddSingleton<ReporteEditingService>();
        services.AddSingleton(CrearAuthenticationService);
        services.AddSingleton<ThemeService>();

        services.AddTransient<LoginViewModel>();
        services.AddTransient<EscanerViewModel>();
        services.AddTransient<ConfiguracionViewModel>();
    }

    /// <summary>
    /// Calca la auto-carga de la base de datos general que hacía
    /// actualizar_etiquetas_configuracion: el original la carga desde la ruta guardada en
    /// config.json apenas arranca la app (si el archivo existe y todavía no está
    /// cargada), no solo cuando el usuario la elige a mano en Configuración.
    /// </summary>
    private static BaseVerificationService CrearBaseVerificationService(IServiceProvider sp)
    {
        var baseVerification = new BaseVerificationService();
        var config = sp.GetRequiredService<PersistenceService>().LoadConfig();
        if (!string.IsNullOrEmpty(config.BaseDatos) && File.Exists(config.BaseDatos))
        {
            baseVerification.CargarBaseDesdeRuta(config.BaseDatos);
        }
        return baseVerification;
    }

    private static AuthenticationService CrearAuthenticationService(IServiceProvider sp)
    {
        IUserCredentialsSource credentialsSource = new SupabaseAuthService(SupabaseUrl, SupabasePublishableKey);

        return new AuthenticationService(
            credentialsSource,
            sp.GetRequiredService<LocalAccessLogService>(),
            sp.GetRequiredService<PersistenceService>());
    }

    protected override void OnLaunched(LaunchActivatedEventArgs args)
    {
        _window = new MainWindow();
        MainWindowInstance = _window;
        _window.Activate();
    }
}
