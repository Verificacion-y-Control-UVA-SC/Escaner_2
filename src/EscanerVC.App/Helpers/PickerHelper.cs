using Windows.Storage.Pickers;
using WinRT.Interop;

namespace EscanerVC_App.Helpers;

/// <summary>
/// Los selectores de archivo de WinRT piden el HWND de la ventana dueña cuando estás en
/// una app de escritorio (en UWP no hace falta). Esto centraliza esa plomería para no
/// repetirla en cada página.
/// </summary>
public static class PickerHelper
{
    public static async Task<string?> PickFileAsync(params string[] extensions)
    {
        var picker = new FileOpenPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindowInstance));

        foreach (var ext in extensions)
        {
            picker.FileTypeFilter.Add(ext);
        }
        picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;

        var file = await picker.PickSingleFileAsync();
        return file?.Path;
    }

    public static async Task<string?> PickFolderAsync()
    {
        var picker = new FolderPicker();
        InitializeWithWindow.Initialize(picker, WindowNative.GetWindowHandle(App.MainWindowInstance));
        picker.SuggestedStartLocation = PickerLocationId.ComputerFolder;
        picker.FileTypeFilter.Add("*");

        var folder = await picker.PickSingleFolderAsync();
        return folder?.Path;
    }
}
