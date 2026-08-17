using System.Globalization;
using EscanerVC.Core.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace EscanerVC.Core.Services.Reporting;

/// <summary>
/// Genera el PDF de estadísticas de escaneo. Equivale a
/// PDFReportGenerator._create_base_pdf (report_generator.py): mismas secciones, mismos
/// datos, misma lógica condicional (la gráfica de etiquetado solo sale si hay piezas,
/// por ejemplo). El layout lo rehicimos con coordenadas "de arriba hacia abajo" nativas
/// de PDFsharp en vez de traducir a mano la matemática de abajo-hacia-arriba de
/// reportlab (los dos motores usan orígenes de página opuestos) — lo que se pidió fue
/// portabilidad funcional, no que se viera pixel-idéntico.
///
/// Nos saltamos _apply_security_and_flatten (aplanado a imagen + cifrado con
/// PyPDF2/PyMuPDF) porque el original ya ni la invoca: generate_report dejó de
/// llamarla ("simplificado para evitar problemas de archivos temporales").
/// </summary>
public sealed class ReportPdfService
{
    private static readonly XColor PrimaryGold = XColor.FromArgb(0xEC, 0xD9, 0x25);
    private static readonly XColor TextBlack = XColor.FromArgb(0, 0, 0);
    private static readonly XColor TextGray = XColor.FromArgb(128, 128, 128);
    private static readonly XColor StatsTitle = XColor.FromArgb(51, 51, 51);
    private static readonly XColor StatsRowEven = XColor.FromArgb(242, 242, 242);
    private static readonly XColor ProgressBarBg = XColor.FromArgb(230, 230, 230);
    private static readonly XColor ProcessTypeLine = XColor.FromArgb(0x4B, 0x4B, 0x4B);
    private static readonly XColor WatermarkColor = XColor.FromArgb(38, 0x86, 0x7E, 0x00); // alpha ~0.15
    private static readonly XColor PieSliceGold = PrimaryGold;
    private static readonly XColor PieSliceGray = ProcessTypeLine;
    private static readonly CultureInfo Es = CultureInfo.GetCultureInfo("es-MX");

    private const double Margin = 50;

    static ReportPdfService() => WindowsArialFontResolver.AsegurarRegistrado();

    /// <param name="logoPath">Ruta a un logo opcional (si no existe o es null, se dibuja "V&amp;C" como texto de respaldo, igual que el original).</param>
    public bool GenerarReporte(ReportData data, string outputPath, string? logoPath = null)
    {
        try
        {
            var doc = new PdfDocument();
            var page = doc.AddPage();
            page.Size = PdfSharp.PageSize.Letter;
            using var gfx = XGraphics.FromPdfPage(page);

            var width = page.Width.Point;
            var height = page.Height.Point;
            var usableWidth = width - 2 * Margin;

            DrawWatermark(gfx, width, height);

            var y = Margin;
            y = DrawHeader(gfx, data, logoPath, width, y);
            y = DrawStatsTable(gfx, data, y, usableWidth);
            y = DrawKpiBar(gfx, data, y, usableWidth);
            y = DrawTiposProceso(gfx, data, y, usableWidth);
            DrawEstadoEtiquetado(gfx, data, y, usableWidth);

            DrawFooter(gfx, width, height);

            doc.Save(outputPath);
            return true;
        }
        catch
        {
            return false;
        }
    }

    private static void DrawWatermark(XGraphics gfx, double width, double height)
    {
        var font = new XFont(WindowsArialFontResolver.FamilyName, 90, XFontStyleEx.Bold);
        var brush = new XSolidBrush(WatermarkColor);

        gfx.Save();
        gfx.TranslateTransform(width / 2, height / 2);
        gfx.RotateTransform(-45);
        var size = gfx.MeasureString("CONFIDENCIAL", font);
        gfx.DrawString("CONFIDENCIAL", font, brush, new XPoint(-size.Width / 2, -size.Height / 2));
        gfx.Restore();
    }

    private static double DrawHeader(XGraphics gfx, ReportData data, string? logoPath, double width, double y)
    {
        const double logoMaxW = 160, logoMaxH = 60;
        var titleRect = new XRect(Margin, y, width - 2 * Margin - logoMaxW - 10, 30);
        var logoBottom = y + 30; // altura mínima de la fila del encabezado si no hay logo

        if (!string.IsNullOrEmpty(logoPath) && File.Exists(logoPath))
        {
            using var img = XImage.FromFile(logoPath);
            var scale = Math.Min(logoMaxW / img.PixelWidth, logoMaxH / img.PixelHeight);
            var w = img.PixelWidth * scale;
            var h = img.PixelHeight * scale;
            gfx.DrawImage(img, width - Margin - w, y, w, h);
            logoBottom = y + h;
        }
        else
        {
            gfx.DrawString("V&C", new XFont(WindowsArialFontResolver.FamilyName, 20, XFontStyleEx.Bold), new XSolidBrush(TextBlack),
                new XRect(width - Margin - logoMaxW, y, logoMaxW, 30), XStringFormats.TopRight);
        }

        gfx.DrawString("REPORTE DE ESTADÍSTICAS DE ESCANEO",
            new XFont(WindowsArialFontResolver.FamilyName, 18, XFontStyleEx.Bold), new XSolidBrush(PrimaryGold),
            titleRect, XStringFormats.TopLeft);

        y = Math.Max(y + 28, logoBottom + 8);
        var fecha = DateTime.Now.ToString("d 'de' MMMM 'de' yyyy 'a las' HH:mm:ss", Es);
        gfx.DrawString($"Generado el {fecha}", new XFont(WindowsArialFontResolver.FamilyName, 11), new XSolidBrush(StatsTitle),
            new XRect(Margin, y, width - 2 * Margin, 16), XStringFormats.TopLeft);
        gfx.DrawString($"Ejecutivo Técnico: {data.NombreTecnico}", new XFont(WindowsArialFontResolver.FamilyName, 10), new XSolidBrush(TextBlack),
            new XRect(Margin, y, width - 2 * Margin, 16), XStringFormats.TopRight);

        y += 20;
        gfx.DrawLine(new XPen(PrimaryGold, 2), Margin, y, width - Margin, y);

        return y + 20;
    }

    private static double DrawStatsTable(XGraphics gfx, ReportData data, double y, double usableWidth)
    {
        gfx.DrawString("ESTADÍSTICAS DE ESCANEO", new XFont(WindowsArialFontResolver.FamilyName, 15, XFontStyleEx.Bold),
            new XSolidBrush(StatsTitle), new XPoint(Margin, y + 14));
        y += 30;

        var filas = new (string Label, string Value)[]
        {
            ("Cajas escaneadas", data.ItemsEscaneados.Count.ToString(CultureInfo.InvariantCulture)),
            ("Total de items en embarque", data.TotalItemsEmbarque.ToString(CultureInfo.InvariantCulture)),
            ("Inicio de escaneo", FormatearFechaEscaneo(data.InicioEscaneo)),
            ("Fin de escaneo", FormatearFechaEscaneo(data.FinEscaneo)),
            ("Control inspeccionado", data.NombreReporte),
        };

        var font = new XFont(WindowsArialFontResolver.FamilyName, 10.5);
        for (var i = 0; i < filas.Length; i++)
        {
            if (i % 2 == 0)
            {
                gfx.DrawRectangle(new XSolidBrush(StatsRowEven), Margin, y, usableWidth, 20);
            }
            gfx.DrawString($"• {filas[i].Label}:", font, new XSolidBrush(TextBlack), new XPoint(Margin + 8, y + 14));
            gfx.DrawString(filas[i].Value, font, new XSolidBrush(TextBlack),
                new XRect(Margin, y, usableWidth - 8, 20), XStringFormats.CenterRight);
            y += 22;
        }

        return y + 15;
    }

    private static double DrawKpiBar(XGraphics gfx, ReportData data, double y, double usableWidth)
    {
        gfx.DrawString($"PROGRESO KPI {data.ObjetivoKpi} cajas:", new XFont(WindowsArialFontResolver.FamilyName, 13, XFontStyleEx.Bold),
            new XSolidBrush(PrimaryGold), new XPoint(Margin, y + 12));
        y += 25;

        const double barH = 18;
        gfx.DrawRectangle(new XSolidBrush(ProgressBarBg), Margin, y, usableWidth, barH);
        var fillW = usableWidth * Math.Clamp(data.PorcentajeKpi / 100.0, 0, 1);
        gfx.DrawRectangle(new XSolidBrush(PrimaryGold), Margin, y, fillW, barH);
        gfx.DrawString($"{data.PorcentajeKpi.ToString("F1", CultureInfo.InvariantCulture)}% de {data.ObjetivoKpi} cajas",
            new XFont(WindowsArialFontResolver.FamilyName, 10.5, XFontStyleEx.Bold), new XSolidBrush(TextBlack),
            new XRect(Margin, y, usableWidth, barH), XStringFormats.Center);

        return y + barH + 25;
    }

    private static double DrawTiposProceso(XGraphics gfx, ReportData data, double y, double usableWidth)
    {
        if (data.TiposProceso.Count == 0)
        {
            return y;
        }

        gfx.DrawString("TIPOS DE PROCESO", new XFont(WindowsArialFontResolver.FamilyName, 15, XFontStyleEx.Bold),
            new XSolidBrush(StatsTitle), new XPoint(Margin, y + 14));
        y += 20;
        gfx.DrawLine(new XPen(ProcessTypeLine, 2), Margin, y, Margin + 150, y);
        y += 15;

        var maxVal = data.TiposProceso.Values.Max();
        var fontTipo = new XFont(WindowsArialFontResolver.FamilyName, 11, XFontStyleEx.Bold);
        var fontStats = new XFont(WindowsArialFontResolver.FamilyName, 9.5);

        foreach (var (tipo, valor) in data.TiposProceso.OrderByDescending(kv => kv.Value))
        {
            var piezas = (long)data.CantidadesProceso.GetValueOrDefault(tipo);
            var barW = maxVal == 0 ? 0 : usableWidth * valor / maxVal;

            gfx.DrawRectangle(new XSolidBrush(StatsRowEven), Margin, y, usableWidth, 18);
            gfx.DrawRectangle(new XSolidBrush(PrimaryGold), Margin, y, barW, 18);
            gfx.DrawRectangle(new XPen(XColor.FromArgb(180, 180, 180), 0.5), Margin, y, usableWidth, 18);

            gfx.DrawString(tipo, fontTipo, new XSolidBrush(TextBlack), new XPoint(Margin + 6, y + 13));
            gfx.DrawString($"{valor:N0} items, {piezas:N0} piezas", fontStats, new XSolidBrush(TextBlack),
                new XRect(Margin, y, usableWidth - 6, 18), XStringFormats.CenterRight);

            y += 24;
        }

        var totalItems = data.TiposProceso.Values.Sum();
        var totalPiezas = (long)data.CantidadesProceso.Values.Sum();
        y += 4;
        gfx.DrawString($"TOTAL: {totalItems:N0} items, {totalPiezas:N0} piezas",
            new XFont(WindowsArialFontResolver.FamilyName, 11, XFontStyleEx.Bold), new XSolidBrush(TextBlack),
            new XRect(Margin, y, usableWidth, 16), XStringFormats.TopRight);

        return y + 30;
    }

    private static void DrawEstadoEtiquetado(XGraphics gfx, ReportData data, double y, double usableWidth)
    {
        var total = data.SinEtiquetarPiezas + data.EtiquetadosPiezas;
        if (total <= 0)
        {
            return;
        }

        gfx.DrawString("ESTADO DE ETIQUETADO", new XFont(WindowsArialFontResolver.FamilyName, 15, XFontStyleEx.Bold),
            new XSolidBrush(StatsTitle), new XPoint(Margin, y + 14));
        y += 20;
        gfx.DrawLine(new XPen(ProcessTypeLine, 2), Margin, y, Margin + 150, y);
        y += 25;

        const double pieDiameter = 110;
        var pieRect = new XRect(Margin, y, pieDiameter, pieDiameter);
        var sinEtiquetarAngulo = 360.0 * data.SinEtiquetarPiezas / total;

        gfx.DrawPie(new XSolidBrush(PieSliceGold), pieRect, -90, sinEtiquetarAngulo);
        gfx.DrawPie(new XSolidBrush(PieSliceGray), pieRect, -90 + sinEtiquetarAngulo, 360 - sinEtiquetarAngulo);

        var legendX = Margin + pieDiameter + 25;
        var legendY = y + 10;
        var pctSinEtiquetar = (double)data.SinEtiquetarPiezas / total * 100;
        var pctEtiquetados = (double)data.EtiquetadosPiezas / total * 100;
        var fontLegend = new XFont(WindowsArialFontResolver.FamilyName, 10.5);

        gfx.DrawRectangle(new XSolidBrush(PieSliceGold), legendX, legendY, 12, 12);
        gfx.DrawString($"ARTICULOS SIN ETIQUETAR: {data.SinEtiquetarPiezas:N0} piezas ({pctSinEtiquetar.ToString("F1", CultureInfo.InvariantCulture)}%)",
            fontLegend, new XSolidBrush(TextBlack), new XPoint(legendX + 18, legendY + 10));

        legendY += 24;
        gfx.DrawRectangle(new XSolidBrush(PieSliceGray), legendX, legendY, 12, 12);
        gfx.DrawString($"ARTICULOS POR ETIQUETAR: {data.EtiquetadosPiezas:N0} piezas ({pctEtiquetados.ToString("F1", CultureInfo.InvariantCulture)}%)",
            fontLegend, new XSolidBrush(TextBlack), new XPoint(legendX + 18, legendY + 10));
    }

    private static void DrawFooter(XGraphics gfx, double width, double height)
    {
        var y = height - Margin + 5;
        gfx.DrawLine(new XPen(PrimaryGold, 1), Margin, y, width - Margin, y);
        y += 6;

        var font = new XFont(WindowsArialFontResolver.FamilyName, 8);
        var brush = new XSolidBrush(TextGray);
        var rect = new XRect(Margin, y, width - 2 * Margin, 14);

        gfx.DrawString("Sistema de Escaneo V&C - Generado automáticamente", font, brush, rect, XStringFormats.TopLeft);
        gfx.DrawString($"Página 1 - {DateTime.Now:dd/MM/yyyy HH:mm:ss}", font, brush, rect, XStringFormats.TopRight);
        gfx.DrawString("vyc.com.mx", font, brush, rect, XStringFormats.TopCenter);
    }

    private static string FormatearFechaEscaneo(string dateStr)
    {
        if (string.IsNullOrEmpty(dateStr))
        {
            return "No registrado";
        }
        try
        {
            var dt = DateTime.Parse(dateStr, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind);
            return dt.ToString("dd/MM/yyyy HH:mm:ss", CultureInfo.InvariantCulture);
        }
        catch
        {
            return "Formato inválido";
        }
    }
}
