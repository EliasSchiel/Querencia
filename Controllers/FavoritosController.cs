using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Helpers;

namespace Querencia.Controllers;

[Authorize]
public class FavoritosController : BaseController
{
    private readonly ApplicationDbContext _db;

    public FavoritosController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index()
    {
        var uid = UsuarioId;
        var lista = await PublicacionesController.ConDatosDeTarjeta(_db.Publicaciones.AsNoTracking())
            .Where(p => p.Favoritos.Any(f => f.UsuarioId == uid))
            .OrderByDescending(p => p.Favoritos.Where(f => f.UsuarioId == uid).Max(f => f.Fecha))
            .ToListAsync();
        return View(lista);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Alternar(int id)
    {
        var existente = await _db.Favoritos.FindAsync(UsuarioId, id);
        if (existente != null)
        {
            _db.Favoritos.Remove(existente);
            await _db.SaveChangesAsync();
            return JsonOk("La quitaste de tus favoritas.", new { favorito = false });
        }

        if (!await _db.Publicaciones.AnyAsync(p => p.Id == id && p.Estado == EstadoPublicacion.Publicada))
            return JsonError("Esa publicación ya no está disponible.");

        _db.Favoritos.Add(new Favorito { UsuarioId = UsuarioId, PublicacionId = id, Fecha = Hora.Ahora });
        await _db.SaveChangesAsync();
        return JsonOk("Guardada en tus favoritas.", new { favorito = true });
    }
}
