using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.ViewModels;

namespace Querencia.Controllers;

[Authorize]
public class SolicitudesController : BaseController
{
    private readonly ApplicationDbContext _db;

    public SolicitudesController(ApplicationDbContext db) => _db = db;

    /// <summary>Mis postulaciones como interesado/a.</summary>
    public async Task<IActionResult> Index()
    {
        var lista = await _db.SolicitudesAdopcion.AsNoTracking()
            .Where(s => s.SolicitanteId == UsuarioId)
            .Include(s => s.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .Include(s => s.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Duenio)
            .Include(s => s.Publicacion!).ThenInclude(p => p.Localidad!).ThenInclude(l => l.Provincia)
            .Include(s => s.Adopcion)
            .OrderByDescending(s => s.CreadoEn)
            .ToListAsync();
        return View(lista);
    }

    [HttpGet]
    public async Task<IActionResult> Crear(int publicacionId)
    {
        var p = await CargarPublicacion(publicacionId);
        if (p == null) return NotFound();

        var bloqueo = await MotivoParaNoPostularse(p);
        if (bloqueo != null)
        {
            Avisar(bloqueo, "info");
            return RedirectToAction("Detalle", "Publicaciones", new { id = publicacionId });
        }

        return View(new SolicitudFormVM { PublicacionId = p.Id, Publicacion = p });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(SolicitudFormVM vm)
    {
        var p = await CargarPublicacion(vm.PublicacionId);
        if (p == null) return NotFound();

        var bloqueo = await MotivoParaNoPostularse(p);
        if (bloqueo != null) ModelState.AddModelError(string.Empty, bloqueo);
        if (p.Tipo == TipoPublicacion.Transito && string.IsNullOrWhiteSpace(vm.TiempoTransito))
            ModelState.AddModelError(nameof(vm.TiempoTransito), "Contá por cuánto tiempo podrías alojarlo.");

        if (!ModelState.IsValid)
        {
            vm.Publicacion = p;
            return View(vm);
        }

        _db.SolicitudesAdopcion.Add(new SolicitudAdopcion
        {
            PublicacionId = p.Id,
            SolicitanteId = UsuarioId,
            TipoVivienda = vm.TipoVivienda!.Value,
            TienePatio = vm.TienePatio,
            TieneOtrasMascotas = vm.TieneOtrasMascotas,
            Experiencia = string.IsNullOrWhiteSpace(vm.Experiencia) ? null : vm.Experiencia.Trim(),
            TiempoTransito = p.Tipo == TipoPublicacion.Transito && !string.IsNullOrWhiteSpace(vm.TiempoTransito)
                ? vm.TiempoTransito.Trim() : null,
            Mensaje = vm.Mensaje.Trim()
        });
        await _db.SaveChangesAsync();

        Avisar($"Le enviamos tu solicitud a {p.Mascota!.Duenio!.NombreCorto}. Vas a ver la respuesta en «Mis solicitudes».");
        return RedirectToAction(nameof(Index));
    }

    /// <summary>El dueño elige esta solicitud; las demás quedan como no seleccionadas.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Aceptar(int id)
    {
        var s = await _db.SolicitudesAdopcion
            .Include(x => x.Solicitante)
            .Include(x => x.Publicacion!).ThenInclude(p => p.Mascota)
            .Include(x => x.Publicacion!).ThenInclude(p => p.Solicitudes)
            .FirstOrDefaultAsync(x => x.Id == id && x.Publicacion!.Mascota!.DuenioId == UsuarioId);
        if (s == null) return JsonError("No encontramos esa solicitud.");

        var p = s.Publicacion!;
        if (p.Estado != EstadoPublicacion.Publicada || s.Estado != EstadoSolicitud.Pendiente)
            return JsonError("Esta solicitud ya no se puede aceptar.");

        s.Estado = EstadoSolicitud.Aceptada;
        foreach (var otra in p.Solicitudes.Where(o => o.Id != s.Id && o.Estado == EstadoSolicitud.Pendiente))
            otra.Estado = EstadoSolicitud.NoSeleccionada;
        p.Estado = EstadoPublicacion.EnProceso;

        await _db.SaveChangesAsync();
        return JsonOk($"Elegiste a {s.Solicitante!.NombreCorto}. Ya pueden ver los datos de contacto del otro para coordinar el encuentro.");
    }

    /// <summary>El interesado retira su solicitud. Si ya estaba aceptada, la mascota vuelve a publicarse.</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Cancelar(int id)
    {
        var s = await _db.SolicitudesAdopcion
            .Include(x => x.Publicacion)
            .Include(x => x.Adopcion)
            .FirstOrDefaultAsync(x => x.Id == id && x.SolicitanteId == UsuarioId);
        if (s == null) return JsonError("No encontramos esa solicitud.");
        if (s.Adopcion != null || s.Estado is EstadoSolicitud.Cancelada or EstadoSolicitud.NoSeleccionada)
            return JsonError("Esta solicitud ya no se puede cancelar.");

        if (s.Estado == EstadoSolicitud.Aceptada && s.Publicacion!.Estado == EstadoPublicacion.EnProceso)
            s.Publicacion.Estado = EstadoPublicacion.Publicada;

        s.Estado = EstadoSolicitud.Cancelada;
        await _db.SaveChangesAsync();
        return JsonOk("Cancelaste la solicitud.");
    }

    private Task<Publicacion?> CargarPublicacion(int id) =>
        _db.Publicaciones
            .Include(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .Include(p => p.Mascota!).ThenInclude(m => m.Duenio)
            .Include(p => p.Mascota!).ThenInclude(m => m.Raza)
            .Include(p => p.Localidad!).ThenInclude(l => l.Provincia)
            .FirstOrDefaultAsync(p => p.Id == id);

    private async Task<string?> MotivoParaNoPostularse(Publicacion p)
    {
        if (!p.RecibeSolicitudes)
            return "Los pedidos de ayuda reciben donaciones, no solicitudes.";
        if (p.Estado != EstadoPublicacion.Publicada)
            return "Esta publicación ya no recibe solicitudes.";
        if (p.Mascota!.DuenioId == UsuarioId)
            return "No podés postularte para tu propia publicación.";
        if (await _db.SolicitudesAdopcion.AnyAsync(s => s.PublicacionId == p.Id && s.SolicitanteId == UsuarioId &&
                (s.Estado == EstadoSolicitud.Pendiente || s.Estado == EstadoSolicitud.Aceptada)))
            return "Ya te postulaste para esta publicación. Podés seguir la respuesta en «Mis solicitudes».";
        return null;
    }
}
