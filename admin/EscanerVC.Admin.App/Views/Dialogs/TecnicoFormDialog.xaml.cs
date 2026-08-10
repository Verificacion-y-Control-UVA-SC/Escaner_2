using EscanerVC_Admin.Models;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;

namespace EscanerVC_Admin.Views.Dialogs;

public sealed partial class TecnicoFormDialog : ContentDialog
{
    private readonly bool _esEdicion;

    public string Usuario { get; private set; } = string.Empty;
    public string Nombre { get; private set; } = string.Empty;
    public string Password { get; private set; } = string.Empty;

    public TecnicoFormDialog(Tecnico? existente)
    {
        InitializeComponent();

        _esEdicion = existente is not null;
        Title = _esEdicion ? "Editar técnico" : "Agregar técnico";
        PasswordPanel.Visibility = _esEdicion ? Visibility.Collapsed : Visibility.Visible;

        if (existente is not null)
        {
            UsuarioBox.Text = existente.Usuario;
            NombreBox.Text = existente.NombreTecnico ?? string.Empty;
        }
    }

    private void ContentDialog_PrimaryButtonClick(ContentDialog sender, ContentDialogButtonClickEventArgs args)
    {
        var usuario = UsuarioBox.Text.Trim();
        if (string.IsNullOrEmpty(usuario))
        {
            MostrarError("El usuario es obligatorio.");
            args.Cancel = true;
            return;
        }

        if (!_esEdicion)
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

        Usuario = usuario;
        Nombre = NombreBox.Text.Trim();
    }

    private void MostrarError(string mensaje)
    {
        ErrorTextBlock.Text = mensaje;
        ErrorTextBlock.Visibility = Visibility.Visible;
    }
}
