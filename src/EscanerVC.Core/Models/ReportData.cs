namespace EscanerVC.Core.Models;

/// <summary>
/// Datos ya preparados para generar un reporte (PDF y/o Excel). Port 1:1 de la
/// dataclass ReportData en report_generator.py.
/// </summary>
public sealed class ReportData
{
    public List<string> ItemsEscaneados { get; set; } = new();
    public int TotalItemsEmbarque { get; set; }
    public string InicioEscaneo { get; set; } = "";
    public string FinEscaneo { get; set; } = "";
    public string NombreReporte { get; set; } = "";
    public string NombreTecnico { get; set; } = "";

    /// <summary>Tipo de proceso -> cantidad de items (cajas) únicos de ese tipo.</summary>
    public Dictionary<string, int> TiposProceso { get; set; } = new();

    /// <summary>Tipo de proceso -> suma de piezas (columna cantidad) de todas las filas de ese tipo.</summary>
    public Dictionary<string, double> CantidadesProceso { get; set; } = new();

    public double PorcentajeKpi { get; set; }
    public int ObjetivoKpi { get; set; }
    public double MinutosTranscurridos { get; set; }
    public int SinEtiquetarPiezas { get; set; }
    public int EtiquetadosPiezas { get; set; }
}
