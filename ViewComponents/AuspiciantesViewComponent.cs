using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Helpers;
using Querencia.Models;

namespace Querencia.ViewComponents;

/// <summary>
/// Banda de auspiciantes: hasta 4 activos y vigentes, ordenados por «Orden». Si hay menos de
/// 4, los lugares libres invitan a auspiciar (llevan al formulario de contacto). Se usa en el
/// inicio y en el listado de mascotas: @await Component.InvokeAsync("Auspiciantes", new { lugar = "inicio" })
/// </summary>
public class AuspiciantesViewComponent : ViewComponent
{
    public const int Lugares = 4;
    private readonly ApplicationDbContext _db;

    public AuspiciantesViewComponent(ApplicationDbContext db) => _db = db;

    public async Task<IViewComponentResult> InvokeAsync(string lugar = "inicio")
    {
        var hoy = Hora.Hoy;
        var lista = await _db.Auspiciantes.AsNoTracking()
            .Where(a => a.Activo && (a.Desde == null || a.Desde <= hoy) && (a.Hasta == null || a.Hasta >= hoy))
            .OrderBy(a => a.Orden).ThenBy(a => a.Nombre)
            .Take(Lugares)
            .ToListAsync();

        ViewBag.Lugar = lugar;
        return View(lista);
    }
}
