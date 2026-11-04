using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;
using Querencia.Helpers;

namespace Querencia.Controllers;

[Authorize]
public class MascotasController : BaseController
{
    private const int MaxFotos = 5;
    private readonly ApplicationDbContext _db;
    private readonly IArchivoService _archivos;

    public MascotasController(ApplicationDbContext db, IArchivoService archivos)
    {
        _db = db;
        _archivos = archivos;
    }

    public async Task<IActionResult> Index()
    {
        var mascotas = await _db.Mascotas.AsNoTracking()
            .Where(m => m.DuenioId == UsuarioId)
            .Include(m => m.Fotos)
            .Include(m => m.Raza!).ThenInclude(r => r.Especie)
            .Include(m => m.Publicaciones)
            .OrderBy(m => m.Nombre)
            .ToListAsync();

        if (User.IsInRole(Roles.Asociacion))
            ViewBag.EstadoAsociacion = await _db.Asociaciones.Where(a => a.UsuarioId == UsuarioId)
                .Select(a => (EstadoAsociacion?)a.Estado).FirstOrDefaultAsync();
        return View(mascotas);
    }

    [HttpGet]
    public async Task<IActionResult> Crear()
    {
        await CargarCombos(null);
        return View(new MascotaFormVM());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(MascotaFormVM vm)
    {
        ValidarFotos(vm, cantidadActual: 0);
        await ValidarRaza(vm);

        if (!ModelState.IsValid)
        {
            await CargarCombos(vm.EspecieId);
            return View(vm);
        }

        var mascota = new Mascota { DuenioId = UsuarioId };
        Copiar(vm, mascota);
        await AgregarFotos(vm, mascota);

        _db.Mascotas.Add(mascota);
        await _db.SaveChangesAsync();

        Avisar($"{mascota.Nombre} ya está en tus mascotas. Cuando quieras, publicalo/a para adopción.");
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var m = await BuscarPropia(id);
        if (m == null) return NotFound();

        var vm = new MascotaFormVM
        {
            Id = m.Id,
            Nombre = m.Nombre,
            EspecieId = m.Raza!.EspecieId,
            RazaId = m.RazaId,
            Sexo = m.Sexo,
            Tamanio = m.Tamanio,
            FechaNacAprox = m.FechaNacAprox,
            Castrado = m.Castrado,
            Vacunado = m.Vacunado,
            Descripcion = m.Descripcion,
            FotosActuales = m.Fotos.OrderByDescending(f => f.EsPrincipal).ToList()
        };
        await CargarCombos(vm.EspecieId);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(int id, MascotaFormVM vm)
    {
        var m = await BuscarPropia(id);
        if (m == null) return NotFound();

        ValidarFotos(vm, m.Fotos.Count);
        await ValidarRaza(vm);

        if (!ModelState.IsValid)
        {
            vm.FotosActuales = m.Fotos.OrderByDescending(f => f.EsPrincipal).ToList();
            await CargarCombos(vm.EspecieId);
            return View(vm);
        }

        Copiar(vm, m);
        await AgregarFotos(vm, m);
        await _db.SaveChangesAsync();

        Avisar($"Guardamos los cambios de {m.Nombre}.");
        return RedirectToAction(nameof(Index));
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Eliminar(int id)
    {
        var m = await BuscarPropia(id);
        if (m == null) return JsonError("No encontramos esa mascota.");

        if (await _db.Publicaciones.AnyAsync(p => p.MascotaId == id))
            return JsonError($"{m.Nombre} ya tiene publicaciones con historial, por eso no se puede eliminar. Si no querés que siga visible, retirá la publicación.");

        foreach (var f in m.Fotos) _archivos.Eliminar(f.Ruta);
        _db.Mascotas.Remove(m);
        await _db.SaveChangesAsync();
        return JsonOk($"Eliminaste a {m.Nombre}.");
    }

    /// <summary>
    /// Copia los datos (sin fotos) para cargar rápido a los hermanos de una camada:
    /// cada cachorro tiene su propia ficha y su propia familia.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Duplicar(int id)
    {
        var m = await BuscarPropia(id);
        if (m == null) return NotFound();

        var copia = new Mascota
        {
            DuenioId = UsuarioId,
            Nombre = (m.Nombre.Length > 42 ? m.Nombre[..42] : m.Nombre) + " (copia)",
            RazaId = m.RazaId,
            Sexo = m.Sexo,
            Tamanio = m.Tamanio,
            FechaNacAprox = m.FechaNacAprox,
            Castrado = m.Castrado,
            Vacunado = m.Vacunado,
            Descripcion = m.Descripcion
        };
        _db.Mascotas.Add(copia);
        await _db.SaveChangesAsync();

        Avisar("Creamos una copia. Cambiale el nombre, revisá el sexo y sumale sus fotos.", "info");
        return RedirectToAction(nameof(Editar), new { id = copia.Id });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> EliminarFoto(int id)
    {
        var foto = await _db.FotosMascota.Include(f => f.Mascota)
            .FirstOrDefaultAsync(f => f.Id == id && f.Mascota!.DuenioId == UsuarioId);
        if (foto == null) return JsonError("No encontramos esa foto.");

        var eraPrincipal = foto.EsPrincipal;
        _archivos.Eliminar(foto.Ruta);
        _db.FotosMascota.Remove(foto);

        if (eraPrincipal)
        {
            var otra = await _db.FotosMascota.Where(f => f.MascotaId == foto.MascotaId && f.Id != id)
                .OrderBy(f => f.Id).FirstOrDefaultAsync();
            if (otra != null) otra.EsPrincipal = true;
        }

        await _db.SaveChangesAsync();
        return JsonOk("Foto eliminada.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> FotoPrincipal(int id)
    {
        var foto = await _db.FotosMascota.Include(f => f.Mascota)
            .FirstOrDefaultAsync(f => f.Id == id && f.Mascota!.DuenioId == UsuarioId);
        if (foto == null) return JsonError("No encontramos esa foto.");

        var fotos = await _db.FotosMascota.Where(f => f.MascotaId == foto.MascotaId).ToListAsync();
        foreach (var f in fotos) f.EsPrincipal = f.Id == id;
        await _db.SaveChangesAsync();
        return JsonOk("Esa es ahora la foto de portada.");
    }

    /// <summary>Razas de una especie, para el combo dependiente del formulario.</summary>
    [AllowAnonymous, HttpGet]
    public async Task<IActionResult> Razas(int especieId)
    {
        var razas = await _db.Razas.AsNoTracking()
            .Where(r => r.EspecieId == especieId)
            .OrderBy(r => r.Nombre == "Mestizo" ? 0 : 1).ThenBy(r => r.Nombre)
            .Select(r => new { id = r.Id, nombre = r.Nombre })
            .ToListAsync();
        return Json(razas);
    }

    // ------------------------------------------------------------ auxiliares

    private Task<Mascota?> BuscarPropia(int id) =>
        _db.Mascotas
            .Include(m => m.Fotos)
            .Include(m => m.Raza)
            .FirstOrDefaultAsync(m => m.Id == id && m.DuenioId == UsuarioId);

    private static void Copiar(MascotaFormVM vm, Mascota m)
    {
        m.Nombre = vm.Nombre.Trim();
        m.RazaId = vm.RazaId!.Value;
        m.Sexo = vm.Sexo!.Value;
        m.Tamanio = vm.Tamanio!.Value;
        m.FechaNacAprox = vm.FechaNacAprox!.Value.Date;
        m.Castrado = vm.Castrado;
        m.Vacunado = vm.Vacunado;
        m.Descripcion = string.IsNullOrWhiteSpace(vm.Descripcion) ? null : vm.Descripcion.Trim();
    }

    private void ValidarFotos(MascotaFormVM vm, int cantidadActual)
    {
        var nuevas = vm.FotosNuevas?.Where(f => f.Length > 0).ToList() ?? new List<IFormFile>();
        if (cantidadActual + nuevas.Count > MaxFotos)
            ModelState.AddModelError(nameof(vm.FotosNuevas), $"Podés tener hasta {MaxFotos} fotos por mascota.");

        foreach (var f in nuevas)
        {
            var error = _archivos.ValidarImagen(f);
            if (error != null)
            {
                ModelState.AddModelError(nameof(vm.FotosNuevas), $"{f.FileName}: {error}");
            }
        }

        if (vm.FechaNacAprox.HasValue && vm.FechaNacAprox.Value.Date > Hora.Hoy)
            ModelState.AddModelError(nameof(vm.FechaNacAprox), "La fecha no puede ser futura.");
    }

    private async Task ValidarRaza(MascotaFormVM vm)
    {
        if (vm.RazaId.HasValue && vm.EspecieId.HasValue &&
            !await _db.Razas.AnyAsync(r => r.Id == vm.RazaId && r.EspecieId == vm.EspecieId))
        {
            ModelState.AddModelError(nameof(vm.RazaId), "Esa raza no corresponde a la especie elegida.");
        }
    }

    private async Task AgregarFotos(MascotaFormVM vm, Mascota m)
    {
        if (vm.FotosNuevas == null) return;
        var hayPrincipal = m.Fotos.Any(f => f.EsPrincipal);
        foreach (var archivo in vm.FotosNuevas.Where(f => f.Length > 0))
        {
            var ruta = await _archivos.GuardarImagenAsync(archivo, "mascotas");
            m.Fotos.Add(new FotoMascota { Ruta = ruta, EsPrincipal = !hayPrincipal });
            hayPrincipal = true;
        }
    }

    private async Task CargarCombos(int? especieId)
    {
        ViewBag.Especies = new SelectList(
            await _db.Especies.AsNoTracking().OrderBy(e => e.Nombre).ToListAsync(), "Id", "Nombre", especieId);

        var razas = especieId.HasValue
            ? await _db.Razas.AsNoTracking().Where(r => r.EspecieId == especieId)
                .OrderBy(r => r.Nombre == "Mestizo" ? 0 : 1).ThenBy(r => r.Nombre).ToListAsync()
            : new List<Raza>();
        ViewBag.Razas = new SelectList(razas, "Id", "Nombre");
    }
}
