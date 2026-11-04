using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;

namespace Querencia.Controllers;

/// <summary>
/// Directorio público de asociaciones verificadas, su perfil, y el panel
/// "Mi asociación" donde cada una edita sus datos y sus datos para donar.
/// </summary>
public class AsociacionesController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly IArchivoService _archivos;
    private readonly IUbicacionService _ubicacion;

    public AsociacionesController(ApplicationDbContext db, IArchivoService archivos, IUbicacionService ubicacion)
    {
        _db = db;
        _archivos = archivos;
        _ubicacion = ubicacion;
    }

    // ------------------------------------------------------------ públicas

    public async Task<IActionResult> Index(int? provinciaId)
    {
        // 0 = "todo el país"; sin valor = la provincia que la persona eligió antes o la de su perfil.
        if (provinciaId == 0) provinciaId = null;
        else if (provinciaId.HasValue) _ubicacion.RecordarProvincia(HttpContext, provinciaId.Value);
        else provinciaId = await _ubicacion.ProvinciaPreferidaAsync(HttpContext, User.Identity?.IsAuthenticated == true ? UsuarioId : null);

        var q = _db.Asociaciones.AsNoTracking()
            .Include(a => a.Localidad!).ThenInclude(l => l.Provincia)
            .Where(a => a.Estado == EstadoAsociacion.Verificada);
        if (provinciaId.HasValue) q = q.Where(a => a.Localidad!.ProvinciaId == provinciaId);

        var lista = await q.OrderBy(a => a.Nombre).ToListAsync();
        var usuarios = lista.Select(a => a.UsuarioId).ToList();
        var activas = await _db.Publicaciones
            .Where(p => usuarios.Contains(p.Mascota!.DuenioId) && p.Estado == EstadoPublicacion.Publicada)
            .GroupBy(p => p.Mascota!.DuenioId)
            .Select(g => new { g.Key, Cantidad = g.Count() })
            .ToListAsync();

        ViewBag.Provincias = await _ubicacion.ProvinciasAsync(provinciaId);
        return View(new AsociacionesIndexVM
        {
            ProvinciaId = provinciaId,
            ProvinciaNombre = provinciaId.HasValue
                ? await _db.Provincias.Where(p => p.Id == provinciaId).Select(p => p.Nombre).FirstOrDefaultAsync()
                : null,
            Asociaciones = lista,
            PublicacionesActivas = lista.ToDictionary(a => a.Id,
                a => activas.FirstOrDefault(x => x.Key == a.UsuarioId)?.Cantidad ?? 0)
        });
    }

    public async Task<IActionResult> Perfil(int id)
    {
        var a = await _db.Asociaciones.AsNoTracking()
            .Include(x => x.Localidad!).ThenInclude(l => l.Provincia)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (a == null || (!a.EstaVerificada && a.UsuarioId != UsuarioId && !User.IsInRole(Roles.Administrador)))
            return NotFound();

        var publicaciones = await _db.Publicaciones.AsNoTracking()
            .Where(p => p.Mascota!.DuenioId == a.UsuarioId && p.Estado == EstadoPublicacion.Publicada)
            .Include(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .Include(p => p.Mascota!).ThenInclude(m => m.Raza!).ThenInclude(r => r.Especie)
            .Include(p => p.Mascota!).ThenInclude(m => m.Duenio!).ThenInclude(u => u.Asociacion)
            .Include(p => p.Localidad!).ThenInclude(l => l.Provincia)
            .OrderBy(p => p.Tipo == TipoPublicacion.PedidoAyuda ? 0 : 1)
            .ThenByDescending(p => p.FechaPublicacion)
            .ToListAsync();

        return View(new AsociacionPerfilVM { Asociacion = a, Publicaciones = publicaciones });
    }

    /// <summary>
    /// Documentación que presentó la asociación (estatuto, CUIT, etc.). Está fuera de wwwroot:
    /// solo la ven el administrador y la propia asociación.
    /// </summary>
    [Authorize]
    public async Task<IActionResult> Documentacion(int id)
    {
        var a = await _db.Asociaciones.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();
        if (a.UsuarioId != UsuarioId && !User.IsInRole(Roles.Administrador)) return Forbid();

        var fisica = _archivos.RutaFisicaPrivada(a.DocumentacionRuta);
        if (fisica == null) return NotFound();
        return PdfEnLinea(fisica, $"documentacion-{a.Cuit}.pdf");
    }

    // ------------------------------------------------------------ panel de la asociación

    [Authorize(Roles = Roles.Asociacion), HttpGet]
    public async Task<IActionResult> Mia()
    {
        var a = await BuscarPropia();
        if (a == null) return NotFound();

        var vm = new AsociacionFormVM
        {
            Actual = a,
            Descripcion = a.Descripcion,
            ProvinciaId = a.Localidad!.ProvinciaId,
            LocalidadId = a.LocalidadId,
            Telefono = a.Telefono,
            EmailContacto = a.EmailContacto,
            SitioWeb = a.SitioWeb,
            Instagram = a.Instagram,
            AliasDonacion = a.AliasDonacion,
            CbuCvu = a.CbuCvu,
            TitularCuenta = a.TitularCuenta,
            LinkMercadoPago = a.LinkMercadoPago,
            LinkCafecito = a.LinkCafecito,
            MensajeDonacion = a.MensajeDonacion
        };
        await CargarUbicacion(vm.ProvinciaId);
        return View(vm);
    }

    [Authorize(Roles = Roles.Asociacion), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Mia(AsociacionFormVM vm)
    {
        var a = await BuscarPropia();
        if (a == null) return NotFound();

        if (vm.LocalidadId.HasValue && vm.ProvinciaId.HasValue && !await _ubicacion.LocalidadEnProvinciaAsync(vm.LocalidadId, vm.ProvinciaId))
            ModelState.AddModelError(nameof(vm.LocalidadId), "Esa localidad no pertenece a la provincia elegida.");
        if (vm.Logo != null && _archivos.ValidarImagen(vm.Logo) is string errorLogo)
            ModelState.AddModelError(nameof(vm.Logo), errorLogo);
        if (vm.Documentacion != null && _archivos.ValidarPdf(vm.Documentacion) is string errorPdf)
            ModelState.AddModelError(nameof(vm.Documentacion), errorPdf);
        if (a.Estado == EstadoAsociacion.Rechazada && vm.Documentacion == null && string.IsNullOrEmpty(a.DocumentacionRuta))
            ModelState.AddModelError(nameof(vm.Documentacion), "Adjuntá la documentación para volver a pedir la verificación.");

        if (!ModelState.IsValid)
        {
            vm.Actual = a;
            await CargarUbicacion(vm.ProvinciaId);
            return View(vm);
        }

        a.Descripcion = vm.Descripcion.Trim();
        a.LocalidadId = vm.LocalidadId!.Value;
        a.Telefono = vm.Telefono.Trim();
        a.EmailContacto = vm.EmailContacto.Trim();
        a.SitioWeb = Limpiar(vm.SitioWeb);
        a.Instagram = Limpiar(vm.Instagram)?.TrimStart('@');
        a.AliasDonacion = Limpiar(vm.AliasDonacion)?.ToLowerInvariant();
        a.CbuCvu = Limpiar(vm.CbuCvu);
        a.TitularCuenta = Limpiar(vm.TitularCuenta);
        a.LinkMercadoPago = Limpiar(vm.LinkMercadoPago);
        a.LinkCafecito = Limpiar(vm.LinkCafecito);
        a.MensajeDonacion = Limpiar(vm.MensajeDonacion);

        if (vm.Logo != null)
        {
            _archivos.Eliminar(a.LogoRuta);
            a.LogoRuta = await _archivos.GuardarImagenAsync(vm.Logo, "asociaciones");
        }

        var mensaje = "Guardamos los datos de la asociación.";
        if (vm.Documentacion != null)
        {
            _archivos.Eliminar(a.DocumentacionRuta);
            a.DocumentacionRuta = await _archivos.GuardarPrivadoAsync(vm.Documentacion, "asociaciones");
        }
        if (a.Estado == EstadoAsociacion.Rechazada)
        {
            a.Estado = EstadoAsociacion.Pendiente;
            a.MotivoRechazo = null;
            mensaje = "Guardamos los cambios y volvimos a pedir la verificación.";
        }

        // El usuario de la cuenta comparte teléfono y localidad con la asociación.
        var u = await _db.Users.FirstAsync(x => x.Id == a.UsuarioId);
        u.PhoneNumber = a.Telefono;
        u.LocalidadId = a.LocalidadId;

        await _db.SaveChangesAsync();
        Avisar(mensaje);
        return RedirectToAction(nameof(Mia));
    }

    private Task<Asociacion?> BuscarPropia() =>
        _db.Asociaciones
            .Include(a => a.Localidad!).ThenInclude(l => l.Provincia)
            .FirstOrDefaultAsync(a => a.UsuarioId == UsuarioId);

    private async Task CargarUbicacion(int? provinciaId)
    {
        ViewBag.Provincias = await _ubicacion.ProvinciasAsync();
        ViewBag.Localidades = await _ubicacion.LocalidadesAsync(provinciaId);
    }

    private static string? Limpiar(string? texto) => string.IsNullOrWhiteSpace(texto) ? null : texto.Trim();
}
