using PdfSharp.Fonts;

namespace EscanerVC.Core.Services.Reporting;

/// <summary>
/// PDFsharp 6+ ya no trae fuentes embebidas (reportlab sí resolvía "Helvetica" solo),
/// así que hay que registrar un IFontResolver a mano. Como la app es solo para Windows,
/// usamos el Arial del sistema (compatible en métricas con Helvetica) en vez de embeber
/// una fuente propia.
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
