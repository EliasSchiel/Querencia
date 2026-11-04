using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;
using Querencia.Helpers;

namespace Querencia.Controllers;

[Authorize]
public class AdopcionesController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly IArchivoService _archivos;

    public AdopcionesController(ApplicationDbContext db, IArchivoService archivos)
    {
        _db = db;
        _archivos = archivos;
    }

    public async Task<IActionResult> Index()
    {
        var lista = await ConDatos(_db.Adopciones.AsNoTracking())
            .Include(a => a.Seguimientos)
            .Where(a => a.Solicitud!.SolicitanteId == UsuarioId || a.Solicitud.Publicacion!.Mascota!.DuenioId == UsuarioId)
            .OrderByDescending(a => a.FechaEntrega)
            .ToListAsync();
        return View(lista);
    }

    [HttpGet]
    public async Task<IActionResult> Registrar(int solicitudId)
    {
        var s = await BuscarSolicitudAceptada(solicitudId);
        if (s == null) return NotFound();
        return View(new AdopcionFormVM { SolicitudId = s.Id, Solicitud = s, FechaEntrega = Hora.Hoy });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Registrar(AdopcionFormVM vm)
    {
        var s = await BuscarSolicitudAceptada(vm.SolicitudId);
        if (s == null) return NotFound();

        if (vm.Acta != null)
        {
            var error = _archivos.ValidarPdf(vm.Acta);
            if (error != null) ModelState.AddModelError(nameof(vm.Acta), error);
        }
        if (vm.FechaEntrega.HasValue && vm.FechaEntrega.Value.Date > Hora.Hoy.AddDays(30))
            ModelState.AddModelError(nameof(vm.FechaEntrega), "Registrá la entrega cuando esté por concretarse (hasta 30 días).");

        if (!ModelState.IsValid)
        {
            vm.Solicitud = s;
            return View(vm);
        }

        var esTransito = s.Publicacion!.Tipo == TipoPublicacion.Transito;
        var adopcion = new Adopcion
        {
            SolicitudId = s.Id,
            EsTransito = esTransito,
            FechaEntrega = vm.FechaEntrega!.Value.Date,
            ActaPdfRuta = vm.Acta != null ? await _archivos.GuardarPrivadoAsync(vm.Acta, "actas") : null
        };
        _db.Adopciones.Add(adopcion);
        // Un tránsito no cierra la historia: la asociación después puede publicarlo para adopción.
        s.Publicacion.Estado = esTransito ? EstadoPublicacion.EnTransito : EstadoPublicacion.Adoptada;
        await _db.SaveChangesAsync();

        var nombre = s.Publicacion.Mascota!.Nombre;
        Avisar(esTransito
            ? $"Quedó registrado el tránsito de {nombre}. Cuando quieras, podés publicarlo para adopción."
            : $"¡{nombre} encontró su querencia! Quedó registrada la adopción.");
        return RedirectToAction(nameof(Detalle), new { id = adopcion.Id });
    }

    public async Task<IActionResult> Detalle(int id)
    {
        var a = await ConDatos(_db.Adopciones.AsNoTracking())
            .Include(x => x.Seguimientos)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (a == null) return NotFound();

        var esAdoptante = a.Solicitud!.SolicitanteId == UsuarioId;
        var esDador = a.Solicitud.Publicacion!.Mascota!.DuenioId == UsuarioId;
        if (!esAdoptante && !esDador && !User.IsInRole(Roles.Administrador)) return Forbid();

        return View(new AdopcionDetalleVM
        {
            Adopcion = a,
            EsAdoptante = esAdoptante,
            NuevoSeguimiento = new SeguimientoFormVM { AdopcionId = a.Id }
        });
    }

    /// <summary>
    /// Acta de la adopción. Tiene datos personales, así que está fuera de wwwroot y solo la
    /// descargan quien la dio, quien la recibió y el administrador.
    /// </summary>
    public async Task<IActionResult> Acta(int id)
    {
        var a = await _db.Adopciones.AsNoTracking()
            .Where(x => x.Id == id)
            .Select(x => new
            {
                x.ActaPdfRuta,
                x.Solicitud!.SolicitanteId,
                x.Solicitud.Publicacion!.Mascota!.DuenioId,
                Mascota = x.Solicitud.Publicacion.Mascota.Nombre
            })
            .FirstOrDefaultAsync();
        if (a == null) return NotFound();
        if (a.SolicitanteId != UsuarioId && a.DuenioId != UsuarioId && !User.IsInRole(Roles.Administrador)) return Forbid();

        var fisica = _archivos.RutaFisicaPrivada(a.ActaPdfRuta);
        if (fisica == null) return NotFound();
        return PdfEnLinea(fisica, $"acta-{a.Mascota}.pdf");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AgregarSeguimiento([Bind(Prefix = "NuevoSeguimiento")] SeguimientoFormVM vm)
    {
        var a = await _db.Adopciones.Include(x => x.Solicitud)
            .FirstOrDefaultAsync(x => x.Id == vm.AdopcionId && x.Solicitud!.SolicitanteId == UsuarioId);
        if (a == null) return NotFound();

        if (vm.Foto != null)
        {
            var error = _archivos.ValidarImagen(vm.Foto);
            if (error != null) ModelState.AddModelError("NuevoSeguimiento.Foto", error);
        }

        if (!ModelState.IsValid)
        {
            var errores = ModelState.Values.SelectMany(v => v.Errors).Select(e => e.ErrorMessage);
            Avisar(string.Join(" ", errores), "error");
            return RedirectToAction(nameof(Detalle), new { id = vm.AdopcionId });
        }

        _db.Seguimientos.Add(new Seguimiento
        {
            AdopcionId = a.Id,
            Fecha = Hora.Ahora,
            Comentario = vm.Comentario.Trim(),
            FotoRuta = vm.Foto != null ? await _archivos.GuardarImagenAsync(vm.Foto, "seguimientos") : null
        });
        await _db.SaveChangesAsync();

        Avisar("Gracias por contar cómo sigue.");
        return RedirectToAction(nameof(Detalle), new { id = vm.AdopcionId });
    }

    private static IQueryable<Adopcion> ConDatos(IQueryable<Adopcion> q) => q
        .Include(a => a.Solicitud!).ThenInclude(s => s.Solicitante)
        .Include(a => a.Solicitud!).ThenInclude(s => s.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Fotos)
        .Include(a => a.Solicitud!).ThenInclude(s => s.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Duenio)
        .Include(a => a.Solicitud!).ThenInclude(s => s.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Raza!).ThenInclude(r => r.Especie);

    private Task<SolicitudAdopcion?> BuscarSolicitudAceptada(int id) =>
        _db.SolicitudesAdopcion
            .Include(s => s.Solicitante)
            .Include(s => s.Adopcion)
            .Include(s => s.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .FirstOrDefaultAsync(s => s.Id == id
                && s.Estado == EstadoSolicitud.Aceptada
                && s.Adopcion == null
                && s.Publicacion!.Estado == EstadoPublicacion.EnProceso
                && s.Publicacion.Mascota!.DuenioId == UsuarioId);
}
