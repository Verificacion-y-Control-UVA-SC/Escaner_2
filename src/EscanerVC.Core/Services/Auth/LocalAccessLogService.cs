using EscanerVC.Core.Models;

namespace EscanerVC.Core.Services.Auth;

/// <summary>
/// Registro local de accesos (accesos_local.json) y conteo de fallos consecutivos. Port
/// de _obtener_fallos_consecutivos_local / _log_access / _guardar_acceso_local en
/// login.py. Sirve como respaldo cuando no hay conexión y como bitácora local siempre.
/// </summary>
public sealed class LocalAccessLogService
{
    private const int VentanaUltimosAccesos = 50;

    private readonly PersistenceService _persistence;

    public LocalAccessLogService(PersistenceService persistence)
    {
        _persistence = persistence;
    }

    /// <summary>
    /// Cuenta los fallos consecutivos más recientes del usuario dado, mirando los
    /// últimos <see cref="VentanaUltimosAccesos"/> accesos (de cualquier usuario) en
    /// orden inverso, y deteniéndose en el primer "OK" (o cualquier resultado que no sea
    /// "FAIL") de ese usuario.
    /// </summary>
    public int ContarFallosConsecutivos(string username)
    {
        var accesos = _persistence.LoadAccesos();
        var ultimos = accesos.Count > VentanaUltimosAccesos
            ? accesos.Skip(accesos.Count - VentanaUltimosAccesos).ToList()
            : accesos;

        var count = 0;
        for (var i = ultimos.Count - 1; i >= 0; i--)
        {
            var acceso = ultimos[i];
            if (!string.Equals(acceso.Usuario.Trim(), username, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            var resultado = acceso.Resultado.Trim().ToUpperInvariant();
            if (resultado == "OK")
            {
                break;
            }
            if (resultado == "FAIL")
            {
                count++;
            }
            else
            {
                break;
            }
        }
        return count;
    }

    /// <summary>Registra un intento de acceso, calculando fallos consecutivos y observaciones automáticamente.</summary>
    public void RegistrarAcceso(string username, bool exitoso, bool usuarioRegistrado)
    {
        var fallosPrevios = ContarFallosConsecutivos(username);
        var consecutivos = exitoso ? 0 : fallosPrevios + 1;
        var observaciones = !exitoso && usuarioRegistrado && consecutivos >= 3
            ? "Múltiples fallos consecutivos detectados"
            : "";

        _persistence.AppendAcceso(new AccesoRecord
        {
            FechaHora = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss"),
            Usuario = username,
            Resultado = exitoso ? "OK" : "FAIL",
            ConsecutivosFallidos = consecutivos,
            UsuarioRegistrado = usuarioRegistrado ? "SI" : "NO",
            Observaciones = observaciones,
        });
    }
}
