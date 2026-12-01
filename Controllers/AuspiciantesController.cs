using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;

namespace Querencia.Controllers;

/// <summary>
/// Alta, edición y baja de auspiciantes (solo administración). La banda pública la arma el
/// componente <see cref="ViewComponents.AuspiciantesViewComponent"/>.
/// </summary>
[Authorize(Roles = Roles.Administrador)]
public class AuspiciantesController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly IArchivoService _archivos;

    public AuspiciantesController(ApplicationDbContext db, IArchivoService archivos)
    {
        _db = db;
        _archivos = archivos;
    }

    public async Task<IActionResult> Index() =>
        View(await _db.Auspiciantes.AsNoTracking().OrderBy(a => a.Orden).ThenBy(a => a.Nombre).ToListAsync());

    [HttpGet]
    public async Task<IActionResult> Crear()
    {
        var siguiente = await _db.Auspiciantes.Select(a => (int?)a.Orden).MaxAsync() ?? 0;
        return View("Form", new AuspicianteFormVM { Orden = siguiente + 1 });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(AuspicianteFormVM vm)
    {
        var error = _archivos.ValidarImagen(vm.Logo);
        if (error != null) ModelState.AddModelError(nameof(vm.Logo), error);
        if (!ModelState.IsValid) return View("Form", vm);

        var a = new Auspiciante { LogoRuta = await _archivos.GuardarImagenAsync(vm.Logo!, "auspiciantes") };
        Copiar(vm, a);
        _db.Auspiciantes.Add(a);
        await _db.SaveChangesAsync();

        Avisar($"Se agregó a {a.Nombre} como auspiciante.");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var a = await _db.Auspiciantes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();
        return View("Form", new AuspicianteFormVM
        {
            Id = a.Id, Nombre = a.Nombre, Descripcion = a.Descripcion, Url = a.Url, Orden = a.Orden,
            Activo = a.Activo, Desde = a.Desde, Hasta = a.Hasta, LogoActual = a.LogoRuta
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(AuspicianteFormVM vm)
    {
        var a = await _db.Auspiciantes.FindAsync(vm.Id);
        if (a == null) return NotFound();

        // El logo es opcional al editar: si no se sube uno nuevo, queda el que estaba.
        if (vm.Logo != null)
        {
            var error = _archivos.ValidarImagen(vm.Logo);
            if (error != null) ModelState.AddModelError(nameof(vm.Logo), error);
        }
        if (!ModelState.IsValid)
        {
            vm.LogoActual = a.LogoRuta;
            return View("Form", vm);
        }

        if (vm.Logo != null)
        {
            var anterior = a.LogoRuta;
            a.LogoRuta = await _archivos.GuardarImagenAsync(vm.Logo, "auspiciantes");
            _archivos.Eliminar(anterior);
        }
        Copiar(vm, a);
        await _db.SaveChangesAsync();

        Avisar($"Se guardaron los cambios de {a.Nombre}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AlternarActivo(int id)
    {
        var a = await _db.Auspiciantes.FindAsync(id);
        if (a == null) return JsonError("No encontramos ese auspiciante.");
        a.Activo = !a.Activo;
        await _db.SaveChangesAsync();
        return JsonOk(a.Activo ? $"{a.Nombre} vuelve a mostrarse en el sitio." : $"{a.Nombre} dejó de mostrarse en el sitio.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Eliminar(int id)
    {
        var a = await _db.Auspiciantes.FindAsync(id);
        if (a == null) return JsonError("No encontramos ese auspiciante.");
        _db.Auspiciantes.Remove(a);
        await _db.SaveChangesAsync();
        _archivos.Eliminar(a.LogoRuta);
        return JsonOk($"Se eliminó a {a.Nombre}.");
    }

    private static void Copiar(AuspicianteFormVM vm, Auspiciante a)
    {
        a.Nombre = vm.Nombre.Trim();
        a.Descripcion = string.IsNullOrWhiteSpace(vm.Descripcion) ? null : vm.Descripcion.Trim();
        a.Url = string.IsNullOrWhiteSpace(vm.Url) ? null : vm.Url.Trim();
        a.Orden = vm.Orden;
        a.Activo = vm.Activo;
        a.Desde = vm.Desde?.Date;
        a.Hasta = vm.Hasta?.Date;
    }
}
