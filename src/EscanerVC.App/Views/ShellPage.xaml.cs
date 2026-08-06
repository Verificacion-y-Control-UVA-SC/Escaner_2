using Microsoft.UI.Xaml.Controls;

namespace EscanerVC_App.Views;

/// <summary>Pantalla principal: NavigationView con las páginas Escáner y Configuración.</summary>
public sealed partial class ShellPage : Page
{
    public ShellPage()
    {
        InitializeComponent();
    }

    private void Nav_Loaded(object sender, Microsoft.UI.Xaml.RoutedEventArgs e)
    {
        Nav.SelectedItem = Nav.MenuItems[0];
        ContentFrame.Navigate(typeof(EscanerPage));
    }

    private void Nav_SelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        var tag = (args.SelectedItemContainer as NavigationViewItem)?.Tag as string;
        ContentFrame.Navigate(tag switch
        {
            "Configuracion" => typeof(ConfiguracionPage),
            _ => typeof(EscanerPage),
        });
    }
}
