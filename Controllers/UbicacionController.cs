using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Services;

namespace Querencia.Controllers;

/// <summary>Endpoints JSON para los combos de provincia → localidad y la geolocalización.</summary>
public class UbicacionController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly IUbicacionService _ubicacion;

    public UbicacionController(ApplicationDbContext db, IUbicacionService ubicacion)
    {
        _db = db;
        _ubicacion = ubicacion;
    }

    [HttpGet]
    public async Task<IActionResult> Localidades(int provinciaId)
    {
        var lista = await _db.Localidades.AsNoTracking()
            .Where(l => l.ProvinciaId == provinciaId)
            .OrderBy(l => l.Nombre)
            .Select(l => new { id = l.Id, nombre = l.Nombre })
            .ToListAsync();
        return Json(lista);
    }

    /// <summary>
    /// Recibe las coordenadas que dio el navegador (solo si la persona lo permite),
    /// pregunta a Georef en qué provincia están y la recuerda. Las coordenadas no se guardan.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Provincia(double lat, double lon, CancellationToken ct)
    {
        var id = await _ubicacion.ProvinciaPorCoordenadasAsync(lat, lon, ct);
        if (id == null) return JsonError("No pudimos reconocer tu provincia. Elegila de la lista.");

        _ubicacion.RecordarProvincia(HttpContext, id.Value);
        var nombre = await _db.Provincias.Where(p => p.Id == id).Select(p => p.Nombre).FirstAsync(ct);
        return JsonOk($"Te mostramos lo que hay en {nombre}.", new { provinciaId = id });
    }
}
