using EscanerVC_App.ViewModels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;

namespace EscanerVC_App.Views;

public sealed partial class LoginPage : Page
{
    public LoginViewModel ViewModel { get; }

    public LoginPage()
    {
        ViewModel = App.Services.GetRequiredService<LoginViewModel>();
        InitializeComponent();

        ViewModel.LoginSucceeded += (_, _) => Frame.Navigate(typeof(ShellPage));
    }

    private void PasswordBox_PasswordChanged(object sender, RoutedEventArgs e) =>
        ViewModel.Password = ((PasswordBox)sender).Password;

    private void PasswordBox_KeyDown(object sender, KeyRoutedEventArgs e)
    {
        if (e.Key == Windows.System.VirtualKey.Enter && ViewModel.IniciarSesionCommand.CanExecute(null))
        {
            ViewModel.IniciarSesionCommand.Execute(null);
        }
    }

    private Visibility TieneError(string? errorMessage) =>
        string.IsNullOrEmpty(errorMessage) ? Visibility.Collapsed : Visibility.Visible;

    private bool NoEsta(bool valor) => !valor;
}
