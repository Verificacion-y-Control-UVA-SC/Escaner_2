using PdfSharp.Fonts;

namespace EscanerVC.Core.Services.Reporting;

/// <summary>
/// PDFsharp 6+ no trae fuentes embebidas (a diferencia de reportlab, que resuelve
/// "Helvetica" internamente); hay que registrar un IFontResolver explícito. Como la app
/// es exclusiva de Windows, se usa Arial del sistema (métricamente compatible con
/// Helvetica) en vez de embeber una fuente propia.
/// </summary>
public sealed class WindowsArialFontResolver : IFontResolver
{
    public const string FamilyName = "Arial";

    private static readonly string FontsDir = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
    private static bool _registrado;

    public static void AsegurarRegistrado()
    {
        if (_registrado)
        {
            return;
        }
        GlobalFontSettings.FontResolver = new WindowsArialFontResolver();
        _registrado = true;
    }

    public byte[] GetFont(string faceName) => File.ReadAllBytes(Path.Combine(FontsDir, faceName));

    public FontResolverInfo ResolveTypeface(string familyName, bool isBold, bool isItalic)
    {
        var archivo = (isBold, isItalic) switch
        {
            (true, true) => "arialbi.ttf",
            (true, false) => "arialbd.ttf",
            (false, true) => "ariali.ttf",
            _ => "arial.ttf",
        };
        return new FontResolverInfo(archivo);
    }
}
