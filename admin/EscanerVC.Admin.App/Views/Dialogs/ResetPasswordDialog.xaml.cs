using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EscanerVC_Admin.Views.Dialogs;

public sealed partial class ResetPasswordDialog : ContentDialog
{
    public string Password { get; private set; } = string.Empty;

    public ResetPasswordDialog(string usuario)
    {
        InitializeComponent();
        UsuarioTextBlock.Text = $"Técnico: {usuario}";
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        if (string.IsNullOrEmpty(PasswordBox.Password))
        {
            MostrarError("La contraseña es obligatoria.");
            args.Cancel = true;
            return;
        }

        if (PasswordBox.Password != ConfirmPasswordBox.Password)
        {
            MostrarError("Las contraseñas no coinciden.");
            args.Cancel = true;
            return;
        }

        Password = PasswordBox.Password;
    }

    private void MostrarError(string mensaje)
    {
        ErrorTextBlock.Text = mensaje;
        ErrorTextBlock.Visibility = Visibility.Visible;
    }
}
