using System.Collections.ObjectModel;
using EscanerVC_Admin.Models;
using EscanerVC_Admin.Services;
using EscanerVC_Admin.Views.Dialogs;
using Microsoft.UI;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Windows.Graphics;
using Windows.UI;

namespace EscanerVC_Admin;

public sealed partial class MainWindow : Window
{
    private readonly SupabaseAdminService? _service;

    public ObservableCollection<Tecnico> Tecnicos { get; } = [];

    public MainWindow()
    {
        InitializeComponent();

        ExtendsContentIntoTitleBar = true;
        SetTitleBar(AppTitleBar);

        AppWindow.SetIcon("Assets/AppIcon.ico");
        AppWindow.Resize(new SizeInt32(1400, 800));

        // Mismo tema de EscanerVC.App: Windows pinta los botones de minimizar/maximizar/
        // cerrar según el tema del sistema, no el de la app (que aquí está fija en claro).
        var titleBar = AppWindow.TitleBar;
        titleBar.ButtonBackgroundColor = Colors.Transparent;
        titleBar.ButtonInactiveBackgroundColor = Colors.Transparent;
        titleBar.ButtonForegroundColor = Colors.Black;
        titleBar.ButtonInactiveForegroundColor = Color.FromArgb(255, 0x5A, 0x5A, 0x5A);
        titleBar.ButtonHoverBackgroundColor = Color.FromArgb(255, 0xE0, 0xE0, 0xE0);
        titleBar.ButtonHoverForegroundColor = Colors.Black;
        titleBar.ButtonPressedBackgroundColor = Color.FromArgb(255, 0xC9, 0xB9, 0x20);
        titleBar.ButtonPressedForegroundColor = Colors.Black;

        var rutaConfig = Path.Combine(AppContext.BaseDirectory, "appsettings.local.json");
        var config = AdminConfig.CargarDesdeArchivo(rutaConfig);
        if (config is null)
        {
            ConfigErrorPanel.Visibility = Visibility.Visible;
            return;
        }

        _service = new SupabaseAdminService(config.SupabaseUrl, config.ServiceRoleKey);
        ContenidoPanel.Visibility = Visibility.Visible;

        _ = EjecutarConManejoDeErroresAsync(RecargarListaAsync);
    }

    private async void Actualizar_Click(object sender, RoutedEventArgs e)
        => await EjecutarConManejoDeErroresAsync(RecargarListaAsync);

    private async void AgregarTecnico_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new TecnicoFormDialog(null) { XamlRoot = Content.XamlRoot };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        await EjecutarConManejoDeErroresAsync(async () =>
        {
            await _service!.CrearTecnicoAsync(dialog.Usuario, dialog.Password, NuloSiVacio(dialog.Nombre));
            await RecargarListaAsync();
        });
    }

    private async void Editar_Click(object sender, RoutedEventArgs e)
    {
        var tecnico = (Tecnico)((Button)sender).Tag;
        var dialog = new TecnicoFormDialog(tecnico) { XamlRoot = Content.XamlRoot };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        await EjecutarConManejoDeErroresAsync(async () =>
        {
            await _service!.ActualizarTecnicoAsync(tecnico.Id, dialog.Usuario, NuloSiVacio(dialog.Nombre));
            await RecargarListaAsync();
        });
    }

    private async void RestablecerPassword_Click(object sender, RoutedEventArgs e)
    {
        var tecnico = (Tecnico)((Button)sender).Tag;
        var dialog = new ResetPasswordDialog(tecnico.Usuario) { XamlRoot = Content.XamlRoot };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        await EjecutarConManejoDeErroresAsync(async () =>
            await _service!.RestablecerPasswordAsync(tecnico.Id, dialog.Password));
    }

    private async void Eliminar_Click(object sender, RoutedEventArgs e)
    {
        var tecnico = (Tecnico)((Button)sender).Tag;
        var confirmacion = new ContentDialog
        {
            XamlRoot = Content.XamlRoot,
            Title = "Eliminar técnico",
            Content = $"¿Eliminar a \"{tecnico.Usuario}\"? Esta acción no se puede deshacer.",
            PrimaryButtonText = "Eliminar",
            CloseButtonText = "Cancelar",
            DefaultButton = ContentDialogButton.Close
        };
        if (await confirmacion.ShowAsync() != ContentDialogResult.Primary)
        {
            return;
        }

        await EjecutarConManejoDeErroresAsync(async () =>
        {
            await _service!.EliminarTecnicoAsync(tecnico.Id);
            await RecargarListaAsync();
        });
    }

    private async Task RecargarListaAsync()
    {
        var lista = await _service!.ListarTecnicosAsync();
        Tecnicos.Clear();
        foreach (var tecnico in lista)
        {
            Tecnicos.Add(tecnico);
        }
    }

    private async Task EjecutarConManejoDeErroresAsync(Func<Task> accion)
    {
        try
        {
            CargandoRing.IsActive = true;
            ErrorTextBlock.Visibility = Visibility.Collapsed;
            await accion();
        }
        catch (SupabaseAdminException ex)
        {
            MostrarError(ex.Message);
        }
        catch (HttpRequestException ex)
        {
            MostrarError($"No se pudo conectar con Supabase: {ex.Message}");
        }
        finally
        {
            CargandoRing.IsActive = false;
        }
    }

    private void MostrarError(string mensaje)
    {
        ErrorTextBlock.Text = mensaje;
        ErrorTextBlock.Visibility = Visibility.Visible;
    }

    private static string? NuloSiVacio(string valor) => string.IsNullOrEmpty(valor) ? null : valor;

    public static string FormatFecha(DateTimeOffset fecha) => fecha.LocalDateTime.ToString("dd/MM/yyyy HH:mm");
}
