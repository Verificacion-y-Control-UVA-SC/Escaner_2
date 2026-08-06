using EscanerVC.Core.Services;
using EscanerVC.Core.Services.Auth;

namespace EscanerVC.Core.Tests;

public class LocalAccessLogServiceTests : IDisposable
{
    private readonly string _tempDir;
    private readonly LocalAccessLogService _service;

    public LocalAccessLogServiceTests()
    {
        _tempDir = Path.Combine(Path.GetTempPath(), "EscanerVC.Tests." + Guid.NewGuid());
        _service = new LocalAccessLogService(PersistenceService.ForDirectory(_tempDir));
    }

    public void Dispose() => Directory.Delete(_tempDir, recursive: true);

    [Fact]
    public void ContarFallosConsecutivos_SinHistorial_DevuelveCero()
    {
        Assert.Equal(0, _service.ContarFallosConsecutivos("jperez"));
    }

    [Fact]
    public void ContarFallosConsecutivos_CuentaSoloLosFallosMasRecientesDelUsuario()
    {
        _service.RegistrarAcceso("jperez", exitoso: true, usuarioRegistrado: true);
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);

        Assert.Equal(2, _service.ContarFallosConsecutivos("jperez"));
    }

    [Fact]
    public void ContarFallosConsecutivos_IgnoraAccesosDeOtrosUsuarios()
    {
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("agomez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("agomez", exitoso: false, usuarioRegistrado: true);

        Assert.Equal(1, _service.ContarFallosConsecutivos("jperez"));
        Assert.Equal(2, _service.ContarFallosConsecutivos("agomez"));
    }

    [Fact]
    public void ContarFallosConsecutivos_EsInsensibleAMayusculas()
    {
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);

        Assert.Equal(1, _service.ContarFallosConsecutivos("JPEREZ"));
    }

    [Fact]
    public void RegistrarAcceso_ExitoReseteaElContadorAZero()
    {
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("jperez", exitoso: true, usuarioRegistrado: true);

        var accesos = PersistenceService.ForDirectory(_tempDir).LoadAccesos();
        Assert.Equal(0, accesos[^1].ConsecutivosFallidos);
        Assert.Equal(0, _service.ContarFallosConsecutivos("jperez"));
    }

    [Fact]
    public void RegistrarAcceso_TresFallosConsecutivosDeUsuarioRegistrado_AgregaObservacion()
    {
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);

        var accesos = PersistenceService.ForDirectory(_tempDir).LoadAccesos();
        Assert.Equal(3, accesos[^1].ConsecutivosFallidos);
        Assert.Equal("Múltiples fallos consecutivos detectados", accesos[^1].Observaciones);
    }

    [Fact]
    public void RegistrarAcceso_TresFallosDeUsuarioNoRegistrado_NoAgregaObservacion()
    {
        _service.RegistrarAcceso("desconocido", exitoso: false, usuarioRegistrado: false);
        _service.RegistrarAcceso("desconocido", exitoso: false, usuarioRegistrado: false);
        _service.RegistrarAcceso("desconocido", exitoso: false, usuarioRegistrado: false);

        var accesos = PersistenceService.ForDirectory(_tempDir).LoadAccesos();
        Assert.Equal("", accesos[^1].Observaciones);
    }

    [Fact]
    public void ContarFallosConsecutivos_SoloConsideraLosUltimos50Accesos()
    {
        // 60 fallos viejos de otro usuario para desplazar la ventana, luego 2 fallos de jperez.
        for (var i = 0; i < 60; i++)
        {
            _service.RegistrarAcceso("relleno", exitoso: false, usuarioRegistrado: false);
        }
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);
        _service.RegistrarAcceso("jperez", exitoso: false, usuarioRegistrado: true);

        Assert.Equal(2, _service.ContarFallosConsecutivos("jperez"));
    }
}
