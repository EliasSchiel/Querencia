using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;

namespace Querencia.Controllers;

/// <summary>
/// "Doná": asociaciones verificadas de la provincia de la persona, con sus propios datos
/// para donar, y los pedidos de ayuda activos. Querencia no recibe ni maneja ese dinero.
/// </summary>
public class DonarController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly IUbicacionService _ubicacion;

    public DonarController(ApplicationDbContext db, IUbicacionService ubicacion)
    {
        _db = db;
        _ubicacion = ubicacion;
    }

    public async Task<IActionResult> Index(int? provinciaId)
    {
        if (provinciaId == 0) provinciaId = null;
        else if (provinciaId.HasValue) _ubicacion.RecordarProvincia(HttpContext, provinciaId.Value);
        else provinciaId = await _ubicacion.ProvinciaPreferidaAsync(HttpContext, User.Identity?.IsAuthenticated == true ? UsuarioId : null);

        IQueryable<Asociacion> asociaciones = _db.Asociaciones.AsNoTracking()
            .Include(a => a.Localidad!).ThenInclude(l => l.Provincia)
            .Where(a => a.Estado == EstadoAsociacion.Verificada);
        IQueryable<Publicacion> pedidos = _db.Publicaciones.AsNoTracking()
            .Where(p => p.Tipo == TipoPublicacion.PedidoAyuda && p.Estado == EstadoPublicacion.Publicada)
            .Include(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .Include(p => p.Mascota!).ThenInclude(m => m.Raza!).ThenInclude(r => r.Especie)
            .Include(p => p.Mascota!).ThenInclude(m => m.Duenio!).ThenInclude(u => u.Asociacion)
            .Include(p => p.Localidad!).ThenInclude(l => l.Provincia);

        if (provinciaId.HasValue)
        {
            asociaciones = asociaciones.Where(a => a.Localidad!.ProvinciaId == provinciaId);
            pedidos = pedidos.Where(p => p.Localidad!.ProvinciaId == provinciaId);
        }

        ViewBag.Provincias = await _ubicacion.ProvinciasAsync(provinciaId);
        return View(new DonarVM
        {
            ProvinciaId = provinciaId,
            ProvinciaNombre = provinciaId.HasValue
                ? await _db.Provincias.Where(p => p.Id == provinciaId).Select(p => p.Nombre).FirstOrDefaultAsync()
                : null,
            // Primero las que cargaron datos para donar.
            Asociaciones = (await asociaciones.OrderBy(a => a.Nombre).ToListAsync())
                .OrderByDescending(a => a.TieneDatosDonacion).ToList(),
            PedidosDeAyuda = await pedidos.OrderBy(p => p.FechaLimite ?? DateTime.MaxValue).Take(12).ToListAsync()
        });
    }
}
