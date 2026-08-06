using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using EscanerVC.Core.Services.Auth;

namespace EscanerVC_App.ViewModels;

/// <summary>ViewModel de la pantalla de login. Port funcional de LoginApp.login() en login.py, sin la parte de UI.</summary>
public partial class LoginViewModel : ObservableObject
{
    private readonly AuthenticationService _authenticationService;

    [ObservableProperty]
    private string _username = "";

    [ObservableProperty]
    private string _password = "";

    [ObservableProperty]
    private string? _errorMessage;

    [ObservableProperty]
    private bool _isBusy;

    public event EventHandler? LoginSucceeded;

    public LoginViewModel(AuthenticationService authenticationService)
    {
        _authenticationService = authenticationService;
    }

    [RelayCommand]
    private async Task IniciarSesionAsync()
    {
        var username = Username.Trim();
        var password = Password.Trim();

        if (string.IsNullOrEmpty(username) || string.IsNullOrEmpty(password))
        {
            ErrorMessage = "Por favor, complete todos los campos";
            return;
        }

        IsBusy = true;
        ErrorMessage = null;
        try
        {
            var resultado = await Task.Run(() => _authenticationService.IniciarSesion(username, password));

            if (resultado is null)
            {
                ErrorMessage = "Verifique su conexión a internet.";
                return;
            }

            if (resultado.CredencialesValidas)
            {
                LoginSucceeded?.Invoke(this, EventArgs.Empty);
            }
            else
            {
                ErrorMessage = "Credenciales incorrectas";
                Password = "";
            }
        }
        catch
        {
            ErrorMessage = "Error al validar credenciales";
        }
        finally
        {
            IsBusy = false;
        }
    }
}
