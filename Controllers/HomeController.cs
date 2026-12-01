using System.Diagnostics;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Services;
using Querencia.Helpers;

namespace Querencia.Controllers;

public class HomeController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly IUbicacionService _ubicacion;
    private readonly ILogger<HomeController> _log;

    public HomeController(ApplicationDbContext db, IUbicacionService ubicacion, ILogger<HomeController> log)
    {
        _db = db;
        _ubicacion = ubicacion;
        _log = log;
    }

    public async Task<IActionResult> Index()
    {
        var publicadas = PublicacionesController.ConDatosDeTarjeta(_db.Publicaciones.AsNoTracking())
            .Where(p => p.Estado == EstadoPublicacion.Publicada);

        ViewBag.Recientes = await publicadas
            .Where(p => p.Tipo != TipoPublicacion.PedidoAyuda)
            .OrderByDescending(p => p.FechaPublicacion)
            .Take(8)
            .ToListAsync();

        ViewBag.PedidosAyuda = await publicadas
            .Where(p => p.Tipo == TipoPublicacion.PedidoAyuda)
            .OrderBy(p => p.FechaLimite ?? DateTime.MaxValue)
            .Take(4)
            .ToListAsync();

        // La portada se arma en grupos de 4: 4 puertas, 8 mascotas (2 filas), 4 urgencias,
        // 4 pasos, 4 historias, 4 auspiciantes y 4 invitaciones.
        ViewBag.Historias = await HistoriasController.UltimasAsync(_db, 4);

        ViewBag.Adoptadas = await _db.Publicaciones.CountAsync(p => p.Estado == EstadoPublicacion.Adoptada);
        ViewBag.Asociaciones = await _db.Asociaciones.CountAsync(a => a.Estado == EstadoAsociacion.Verificada);
        ViewBag.Especies = await _db.Especies.AsNoTracking().OrderBy(e => e.Nombre).ToListAsync();
        ViewBag.Provincias = await _db.Provincias.AsNoTracking().OrderBy(p => p.Nombre).ToListAsync();
        ViewBag.ProvinciaPreferida = await _ubicacion.ProvinciaPreferidaAsync(HttpContext,
            User.Identity?.IsAuthenticated == true ? UsuarioId : null);
        return View();
    }

    public IActionResult Nosotros() => View();

    public IActionResult Privacidad() => View();

    public IActionResult Terminos() => View();

    /// <summary>
    /// Página de error de producción (UseExceptionHandler). Además de mostrar el aviso, guarda el
    /// error en la tabla RegistrosError, que el administrador ve en «Errores del sistema».
    /// </summary>
    [ResponseCache(Duration = 0, Location = ResponseCacheLocation.None, NoStore = true)]
    public async Task<IActionResult> Error()
    {
        var traceId = Activity.Current?.Id ?? HttpContext.TraceIdentifier;
        ViewBag.RequestId = traceId;

        var fallo = HttpContext.Features.Get<IExceptionHandlerPathFeature>();
        if (fallo?.Error is Exception ex)
        {
            try
            {
                // El contexto puede haber quedado con cambios a medio guardar del pedido que falló.
                _db.ChangeTracker.Clear();
                _db.RegistrosError.Add(new RegistroError
                {
                    Fecha = Hora.Ahora,
                    Metodo = HttpContext.Request.Method,
                    Ruta = Recortar(fallo.Path + HttpContext.Request.QueryString, 500),
                    UsuarioId = User.Identity?.IsAuthenticated == true ? UsuarioId : null,
                    Tipo = Recortar(ex.GetType().FullName ?? ex.GetType().Name, 200),
                    Mensaje = Recortar(ex.Message, 1000),
                    Detalle = ex.ToString(),
                    TraceId = Recortar(traceId, 100)
                });
                await _db.SaveChangesAsync();
            }
            catch (Exception ex2)
            {
                // Si la base no responde, al menos queda en el log del servidor.
                _log.LogError(ex2, "No se pudo guardar el error en la base. Error original: {Error}", ex);
            }
        }
        return View();
    }

    private static string Recortar(string texto, int max) => texto.Length <= max ? texto : texto[..max];

    [Route("Home/Estado/{codigo:int}")]
    public IActionResult Estado(int codigo)
    {
        ViewBag.Codigo = codigo;
        return View();
    }
}
