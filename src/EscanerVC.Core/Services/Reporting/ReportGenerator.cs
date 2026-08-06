using EscanerVC.Core.Models;

namespace EscanerVC.Core.Services.Reporting;

/// <summary>Fachada para generar el PDF y/o Excel de un reporte. Port de la clase ReportGenerator en report_generator.py.</summary>
public sealed class ReportGenerator
{
    private readonly ReportPdfService _pdfService;
    private readonly ReportExcelService _excelService;

    public ReportGenerator(ReportPdfService pdfService, ReportExcelService excelService)
    {
        _pdfService = pdfService;
        _excelService = excelService;
    }

    public bool GenerarPdf(ReportData data, string outputPath, string? logoPath = null) =>
        _pdfService.GenerarReporte(data, outputPath, logoPath);

    public bool GenerarExcel(ReportData data, AppConfig config, string outputPath) =>
        _excelService.GenerarReporte(data, config, outputPath);

    public (bool Pdf, bool Excel) GenerarAmbos(ReportData data, AppConfig config, string basePathSinExtension, string? logoPath = null)
    {
        var pdfOk = GenerarPdf(data, $"{basePathSinExtension}.pdf", logoPath);
        var excelOk = GenerarExcel(data, config, $"{basePathSinExtension}.xlsx");
        return (pdfOk, excelOk);
    }
}
