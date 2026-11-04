using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.ViewModels;

namespace Querencia.Controllers;

/// <summary>
/// ABM de especies, razas y localidades. Los formularios se abren en un modal
/// (vista parcial cargada por AJAX) y se guardan sin recargar la página.
/// </summary>
[Authorize(Roles = Roles.Administrador)]
public class CatalogosController : BaseController
{
    private readonly ApplicationDbContext _db;

    public CatalogosController(ApplicationDbContext db) => _db = db;

    public async Task<IActionResult> Index(string tab = "especies", int? provinciaId = null)
    {
        ViewBag.Tab = tab;
        // Son muchas localidades en todo el país: se muestran por provincia.
        provinciaId ??= await _db.Provincias.Where(p => p.Nombre == "La Pampa").Select(p => (int?)p.Id).FirstOrDefaultAsync();
        return View(new CatalogosVM
        {
            Provincias = await _db.Provincias.AsNoTracking().Include(p => p.Localidades).OrderBy(p => p.Nombre).ToListAsync(),
            ProvinciaFiltro = provinciaId,
            Especies = await _db.Especies.AsNoTracking().Include(e => e.Razas).OrderBy(e => e.Nombre).ToListAsync(),
            Razas = await _db.Razas.AsNoTracking().Include(r => r.Especie).OrderBy(r => r.Especie!.Nombre).ThenBy(r => r.Nombre).ToListAsync(),
            Localidades = await _db.Localidades.AsNoTracking().Include(l => l.Provincia)
                .Where(l => l.ProvinciaId == provinciaId).OrderBy(l => l.Nombre).ToListAsync(),
            UsoRazas = await _db.Mascotas.GroupBy(m => m.RazaId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C),
            UsoLocalidades = await _db.Publicaciones.GroupBy(p => p.LocalidadId).Select(g => new { g.Key, C = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.C)
        });
    }

    // ------------------------------------------------------------ especies

    [HttpGet]
    public async Task<IActionResult> FormEspecie(int? id)
    {
        var e = id.HasValue ? await _db.Especies.FindAsync(id.Value) : new Especie();
        return e == null ? NotFound() : PartialView("_FormEspecie", e);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarEspecie(Especie modelo)
    {
        ModelState.Remove(nameof(Especie.Razas));
        modelo.Nombre = modelo.Nombre?.Trim() ?? string.Empty;
        if (await _db.Especies.AnyAsync(e => e.Nombre == modelo.Nombre && e.Id != modelo.Id))
            ModelState.AddModelError(nameof(Especie.Nombre), "Ya existe una especie con ese nombre.");
        if (!ModelState.IsValid) return PartialView("_FormEspecie", modelo);

        if (modelo.Id == 0)
        {
            _db.Especies.Add(new Especie { Nombre = modelo.Nombre, Razas = { new Raza { Nombre = "Mestizo" } } });
        }
        else
        {
            var e = await _db.Especies.FindAsync(modelo.Id);
            if (e == null) return JsonError("No encontramos esa especie.");
            e.Nombre = modelo.Nombre;
        }
        await _db.SaveChangesAsync();
        return JsonOk(modelo.Id == 0 ? $"Agregaste la especie {modelo.Nombre} (con la raza Mestizo)." : "Guardamos los cambios.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarEspecie(int id)
    {
        var e = await _db.Especies.Include(x => x.Razas).FirstOrDefaultAsync(x => x.Id == id);
        if (e == null) return JsonError("No encontramos esa especie.");
        var razaIds = e.Razas.Select(r => r.Id).ToList();
        if (await _db.Mascotas.AnyAsync(m => razaIds.Contains(m.RazaId)))
            return JsonError($"Hay mascotas cargadas como {e.Nombre}; no se puede eliminar.");

        _db.Razas.RemoveRange(e.Razas);
        _db.Especies.Remove(e);
        await _db.SaveChangesAsync();
        return JsonOk($"Eliminaste la especie {e.Nombre}.");
    }

    // ------------------------------------------------------------ razas

    [HttpGet]
    public async Task<IActionResult> FormRaza(int? id)
    {
        var r = id.HasValue ? await _db.Razas.FindAsync(id.Value) : new Raza();
        if (r == null) return NotFound();
        await CargarEspecies();
        return PartialView("_FormRaza", r);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarRaza(Raza modelo)
    {
        ModelState.Remove(nameof(Raza.Especie));
        modelo.Nombre = modelo.Nombre?.Trim() ?? string.Empty;
        if (await _db.Razas.AnyAsync(r => r.Nombre == modelo.Nombre && r.EspecieId == modelo.EspecieId && r.Id != modelo.Id))
            ModelState.AddModelError(nameof(Raza.Nombre), "Esa raza ya existe para la especie elegida.");
        if (!ModelState.IsValid)
        {
            await CargarEspecies();
            return PartialView("_FormRaza", modelo);
        }

        if (modelo.Id == 0)
        {
            _db.Razas.Add(new Raza { Nombre = modelo.Nombre, EspecieId = modelo.EspecieId });
        }
        else
        {
            var r = await _db.Razas.FindAsync(modelo.Id);
            if (r == null) return JsonError("No encontramos esa raza.");
            r.Nombre = modelo.Nombre;
            r.EspecieId = modelo.EspecieId;
        }
        await _db.SaveChangesAsync();
        return JsonOk(modelo.Id == 0 ? $"Agregaste la raza {modelo.Nombre}." : "Guardamos los cambios.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarRaza(int id)
    {
        var r = await _db.Razas.FindAsync(id);
        if (r == null) return JsonError("No encontramos esa raza.");
        var uso = await _db.Mascotas.CountAsync(m => m.RazaId == id);
        if (uso > 0) return JsonError($"Hay {uso} mascota(s) con esta raza; no se puede eliminar.");

        _db.Razas.Remove(r);
        await _db.SaveChangesAsync();
        return JsonOk($"Eliminaste la raza {r.Nombre}.");
    }

    // ------------------------------------------------------------ localidades

    [HttpGet]
    public async Task<IActionResult> FormLocalidad(int? id, int? provinciaId)
    {
        var l = id.HasValue ? await _db.Localidades.FindAsync(id.Value) : new Localidad { ProvinciaId = provinciaId };
        if (l == null) return NotFound();
        await CargarProvincias();
        return PartialView("_FormLocalidad", l);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> GuardarLocalidad(Localidad modelo)
    {
        ModelState.Remove(nameof(Localidad.Provincia));
        modelo.Nombre = modelo.Nombre?.Trim() ?? string.Empty;
        if (await _db.Localidades.AnyAsync(l => l.Nombre == modelo.Nombre && l.ProvinciaId == modelo.ProvinciaId && l.Id != modelo.Id))
            ModelState.AddModelError(nameof(Localidad.Nombre), "Esa localidad ya está cargada en esa provincia.");
        if (!ModelState.IsValid)
        {
            await CargarProvincias();
            return PartialView("_FormLocalidad", modelo);
        }

        if (modelo.Id == 0)
        {
            _db.Localidades.Add(new Localidad { Nombre = modelo.Nombre, ProvinciaId = modelo.ProvinciaId });
        }
        else
        {
            var l = await _db.Localidades.FindAsync(modelo.Id);
            if (l == null) return JsonError("No encontramos esa localidad.");
            l.Nombre = modelo.Nombre;
            l.ProvinciaId = modelo.ProvinciaId;
        }
        await _db.SaveChangesAsync();
        return JsonOk(modelo.Id == 0 ? $"Agregaste {modelo.Nombre}." : "Guardamos los cambios.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarLocalidad(int id)
    {
        var l = await _db.Localidades.FindAsync(id);
        if (l == null) return JsonError("No encontramos esa localidad.");
        if (await _db.Publicaciones.AnyAsync(p => p.LocalidadId == id) || await _db.Users.AnyAsync(u => u.LocalidadId == id)
            || await _db.Asociaciones.AnyAsync(a => a.LocalidadId == id))
            return JsonError($"{l.Nombre} está en uso por usuarios o publicaciones; no se puede eliminar.");

        _db.Localidades.Remove(l);
        await _db.SaveChangesAsync();
        return JsonOk($"Eliminaste {l.Nombre}.");
    }

    private async Task CargarProvincias()
    {
        ViewBag.Provincias = new SelectList(await _db.Provincias.AsNoTracking().OrderBy(p => p.Nombre).ToListAsync(), "Id", "Nombre");
    }

    private async Task CargarEspecies()
    {
        ViewBag.Especies = new SelectList(await _db.Especies.AsNoTracking().OrderBy(e => e.Nombre).ToListAsync(), "Id", "Nombre");
    }
}
