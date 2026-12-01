using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Helpers;
using Querencia.Models;
using Querencia.ViewModels;

namespace Querencia.Controllers;

/// <summary>
/// «Historias felices»: novedades del seguimiento post-adopción que la familia adoptante eligió
/// compartir. Es una página pública: muestra la foto, el texto, el nombre de la mascota y el
/// primer nombre de quien adoptó (nunca apellido ni datos de contacto).
/// </summary>
public class HistoriasController : BaseController
{
    private const int TamanioPagina = 12;
    private readonly ApplicationDbContext _db;

    public HistoriasController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(int pagina = 1)
    {
        var q = Publicas(_db);
        var total = await q.CountAsync();
        var totalPaginas = Math.Max(1, (int)Math.Ceiling(total / (double)TamanioPagina));
        pagina = Math.Clamp(pagina, 1, totalPaginas);

        var historias = await q
            .OrderByDescending(s => s.Fecha)
            .Skip((pagina - 1) * TamanioPagina)
            .Take(TamanioPagina)
            .Select(Proyeccion)
            .ToListAsync();

        return View(new HistoriasVM { Historias = historias, Pagina = pagina, TotalPaginas = totalPaginas, Total = total });
    }

    /// <summary>Un administrador puede sacar una novedad de la página pública (queda en el seguimiento).</summary>
    [HttpPost, ValidateAntiForgeryToken, Authorize(Roles = Roles.Administrador)]
    public async Task<IActionResult> Ocultar(int id)
    {
        var s = await _db.Seguimientos.FindAsync(id);
        if (s == null) return JsonError("No encontramos esa historia.");
        s.Publico = false;
        await _db.SaveChangesAsync();
        return JsonOk("La historia ya no se muestra en la página pública.");
    }

    /// <summary>
    /// Las últimas historias, una por adopción, para la portada. Se traen algunas de más y se
    /// filtran en memoria para no repetir la misma mascota.
    /// </summary>
    public static async Task<List<HistoriaFelizVM>> UltimasAsync(ApplicationDbContext db, int cantidad)
    {
        var candidatas = await Publicas(db)
            .OrderByDescending(s => s.Fecha)
            .Take(cantidad * 4)
            .Select(Proyeccion)
            .ToListAsync();
        return candidatas.DistinctBy(h => h.AdopcionId).Take(cantidad).ToList();
    }

    private static IQueryable<Seguimiento> Publicas(ApplicationDbContext db) => db.Seguimientos.AsNoTracking()
        .Where(s => s.Publico && !s.Adopcion!.EsTransito
                    // Si la cuenta de quien adoptó se eliminó, su historia deja de mostrarse.
                    && !s.Adopcion.Solicitud!.Solicitante!.Email!.EndsWith("@querencia.invalid"));

    private static readonly System.Linq.Expressions.Expression<Func<Seguimiento, HistoriaFelizVM>> Proyeccion = s => new HistoriaFelizVM
    {
        SeguimientoId = s.Id,
        AdopcionId = s.AdopcionId,
        Mascota = s.Adopcion!.Solicitud!.Publicacion!.Mascota!.Nombre,
        Foto = s.FotoRuta
               ?? s.Adopcion.Solicitud.Publicacion.Mascota.Fotos.OrderByDescending(f => f.EsPrincipal).ThenBy(f => f.Id).Select(f => f.Ruta).FirstOrDefault()
               ?? Extensiones.FotoPorDefecto,
        Texto = s.Comentario,
        Fecha = s.Fecha,
        FechaAdopcion = s.Adopcion.FechaEntrega,
        NombreAdoptante = s.Adopcion.Solicitud.Solicitante!.NombreCompleto,
        Lugar = s.Adopcion.Solicitud.Publicacion.Localidad!.Nombre + ", " + s.Adopcion.Solicitud.Publicacion.Localidad.Provincia!.Nombre,
        Especie = s.Adopcion.Solicitud.Publicacion.Mascota.Raza!.Especie!.Nombre
    };
}
