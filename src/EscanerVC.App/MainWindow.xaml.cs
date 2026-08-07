using EscanerVC_App.Services;
using EscanerVC_App.Views;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Windows.Graphics;

namespace EscanerVC_App;

/// <summary>
/// Ventana única de la app: un Frame raíz que navega entre LoginPage y ShellPage (la
/// pantalla principal con NavigationView). Equivalente funcional a LoginApp/BuscadorApp
/// abriendo ventanas separadas en la app Python original, pero con navegación de Frame
/// en una sola ventana, más idiomático en WinUI3.
/// </summary>
public sealed partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new SizeInt32(1150, 780));

        // Aplica el tema claro/oscuro guardado (incluye colorear a mano los botones de
        // minimizar/maximizar/cerrar: ver ThemeService, esos no siguen el tema de XAML).
        App.Services.GetRequiredService<ThemeService>().AttachWindow(this, RootGrid);

        RootFrame.Navigate(typeof(LoginPage));
    }
}
