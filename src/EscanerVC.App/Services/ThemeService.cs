using EscanerVC.Core.Services;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.UI;

namespace EscanerVC_App.Services;

/// <summary>
/// Aplica y persiste el tema claro/oscuro de la app. Los botones de minimizar/
/// maximizar/cerrar los dibuja Windows en la zona no-cliente y no siguen el
/// RequestedTheme de XAML (ver MainWindow.xaml.cs), así que hay que colorearlos a mano
/// en cada cambio de tema en vez de dejarlos resolverse solos vía ThemeDictionaries.
/// </summary>
public sealed class ThemeService
{
    private readonly PersistenceService _persistence;
    private Window? _window;
    private Grid? _rootGrid;

    public bool IsDarkMode { get; private set; }

    /// <summary>
    /// Un ContentDialog no es descendiente visual de RootGrid (se muestra en un popup
    /// aparte sobre el mismo XamlRoot), así que no hereda el RequestedTheme que se le
    /// aplica ahí — cada diálogo debe fijarlo a mano con este valor al crearse.
    /// </summary>
    public ElementTheme CurrentElementTheme => IsDarkMode ? ElementTheme.Dark : ElementTheme.Light;

    public ThemeService(PersistenceService persistence)
    {
        _persistence = persistence;
        IsDarkMode = _persistence.LoadConfig().TemaOscuro;
    }

    /// <summary>Engancha la ventana principal y aplica el tema ya cargado del config.json.</summary>
    public void AttachWindow(Window window, Grid rootGrid)
    {
        _window = window;
        _rootGrid = rootGrid;
        Apply(IsDarkMode);
    }

    public void SetDarkMode(bool isDarkMode)
    {
        Apply(isDarkMode);

        var config = _persistence.LoadConfig();
        config.TemaOscuro = isDarkMode;
        _persistence.SaveConfig(config);
    }

    private void Apply(bool isDarkMode)
    {
        IsDarkMode = isDarkMode;

        if (_rootGrid is not null)
        {
            _rootGrid.RequestedTheme = isDarkMode ? ElementTheme.Dark : ElementTheme.Light;
        }

        if (_window is null)
        {
            return;
        }

        var titleBar = _window.AppWindow.TitleBar;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonPressedBackgroundColor = Color.FromArgb(255, 0xC9, 0xB9, 0x20);
        titleBar.ButtonPressedForegroundColor = Colors.Black;

        if (isDarkMode)
        {
            titleBar.ButtonForegroundColor = Colors.White;
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 0xAF, 0xAF, 0xAF);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 0x5A, 0x5A, 0x5A);
            titleBar.ButtonHoverForegroundColor = Colors.White;
        }
        else
        {
            titleBar.ButtonForegroundColor = Colors.Black;
            titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 0x5A, 0x5A, 0x5A);
            titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 0xE0, 0xE0, 0xE0);
            titleBar.ButtonHoverForegroundColor = Colors.Black;
        }
    }
}
