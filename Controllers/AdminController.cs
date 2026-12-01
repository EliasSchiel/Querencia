using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.ViewModels;
using Querencia.Helpers;

namespace Querencia.Controllers;

[Authorize(Roles = Roles.Administrador)]
public class AdminController : BaseController
{
    private const int TamanioPagina = 40;
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;

    public AdminController(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        _db = db;
        _users = users;
    }

    public async Task<IActionResult> Index()
    {
        var porEstado = await _db.Publicaciones
            .GroupBy(p => p.Estado)
            .Select(g => new { Estado = g.Key, Cantidad = g.Count() })
            .ToListAsync();
        int Cant(EstadoPublicacion e) => porEstado.FirstOrDefault(x => x.Estado == e)?.Cantidad ?? 0;

        return View(new PanelAdminVM
        {
            Publicadas = Cant(EstadoPublicacion.Publicada),
            Pendientes = Cant(EstadoPublicacion.Pendiente),
            EnProceso = Cant(EstadoPublicacion.EnProceso),
            Adoptadas = Cant(EstadoPublicacion.Adoptada),
            Usuarios = await _db.Users.CountAsync(),
            SolicitudesAbiertas = await _db.SolicitudesAdopcion.CountAsync(s => s.Estado == EstadoSolicitud.Pendiente),
            AsociacionesPendientes = await _db.Asociaciones.CountAsync(a => a.Estado == EstadoAsociacion.Pendiente),
            ComprobantesEnRevision = await _db.ComprobantesColecta.CountAsync(c => c.Estado == EstadoComprobante.EnRevision),
            DenunciasPendientes = await _db.Denuncias.Where(d => d.Estado == EstadoDenuncia.Pendiente)
                .Select(d => d.PublicacionId).Distinct().CountAsync(),
            ErroresUltimaSemana = await _db.RegistrosError.CountAsync(e => e.Fecha >= Hora.Ahora.AddDays(-7)),
            MensajesPendientes = await _db.MensajesContacto.CountAsync(m => !m.Atendido),
            AuspiciantesActivos = await _db.Auspiciantes.CountAsync(a => a.Activo),
            HistoriasPublicas = await _db.Seguimientos.CountAsync(s => s.Publico),
            UltimosMovimientos = await _db.Auditorias.AsNoTracking().Include(a => a.Usuario)
                .OrderByDescending(a => a.Id).Take(8).ToListAsync()
        });
    }

    

    // ------------------------------------------------------------ mensajes de contacto

    public async Task<IActionResult> Mensajes(bool todos = false)
    {
        var q = _db.MensajesContacto.AsNoTracking()
            .Include(m => m.Provincia)
            .Include(m => m.AtendidoPor)
            .AsQueryable();
        if (!todos) q = q.Where(m => !m.Atendido);

        var mensajes = await q.OrderBy(m => m.Atendido).ThenByDescending(m => m.Fecha).Take(200).ToListAsync();

        // Pedidos de localidad que ya están cargadas (por ejemplo, porque otra persona pidió la misma).
        var yaCargadas = new HashSet<int>();
        foreach (var m in mensajes.Where(m => m.LocalidadPedida != null && m.ProvinciaId != null))
        {
            if (await _db.Localidades.AnyAsync(l => l.ProvinciaId == m.ProvinciaId && l.Nombre == m.LocalidadPedida))
                yaCargadas.Add(m.Id);
        }

        return View(new MensajesAdminVM
        {
            Mensajes = mensajes,
            Todos = todos,
            Pendientes = await _db.MensajesContacto.CountAsync(m => !m.Atendido),
            LocalidadYaCargada = yaCargadas
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AlternarAtendido(int id)
    {
        var m = await _db.MensajesContacto.FindAsync(id);
        if (m == null) return JsonError("No encontramos ese mensaje.");
        m.Atendido = !m.Atendido;
        m.AtendidoPorId = m.Atendido ? UsuarioId : null;
        m.FechaAtencion = m.Atendido ? Hora.Ahora : null;
        await _db.SaveChangesAsync();
        return JsonOk(m.Atendido ? "Mensaje marcado como atendido." : "El mensaje volvió a pendientes.");
    }

    /// <summary>
    /// Crea la localidad que alguien pidió por el formulario de contacto y marca el mensaje como
    /// atendido. El alta de la localidad queda en la auditoría como cualquier otra.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> CrearLocalidadPedida(int id)
    {
        var m = await _db.MensajesContacto.FindAsync(id);
        if (m == null || m.LocalidadPedida == null || m.ProvinciaId == null) return JsonError("Ese mensaje no pide una localidad.");

        var nombre = string.Join(' ', m.LocalidadPedida.Split(' ', StringSplitOptions.RemoveEmptyEntries));
        if (nombre.Length is < 2 or > 80) return JsonError("El nombre de la localidad no es válido. Cargala a mano desde Catálogos.");

        var existe = await _db.Localidades.AnyAsync(l => l.ProvinciaId == m.ProvinciaId && l.Nombre == nombre);
        if (!existe) _db.Localidades.Add(new Localidad { Nombre = nombre, ProvinciaId = m.ProvinciaId });

        m.Atendido = true;
        m.AtendidoPorId = UsuarioId;
        m.FechaAtencion = Hora.Ahora;
        await _db.SaveChangesAsync();

        return JsonOk(existe
            ? $"{nombre} ya estaba cargada. El mensaje quedó atendido."
            : $"Se agregó {nombre}. Ya se puede elegir al publicar. Acordate de responderle a {m.Nombre}.");
    }

        public async Task<IActionResult> Moderacion()
    {
        var pendientes = await _db.Publicaciones.AsNoTracking()
            .Where(p => p.Estado == EstadoPublicacion.Pendiente)
            .Include(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .Include(p => p.Mascota!).ThenInclude(m => m.Raza!).ThenInclude(r => r.Especie)
            .Include(p => p.Mascota!).ThenInclude(m => m.Duenio)
            .Include(p => p.Localidad!).ThenInclude(l => l.Provincia)
            .OrderBy(p => p.CreadoEn)
            .ToListAsync();
        return View(pendientes);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Aprobar(int id)
    {
        var p = await _db.Publicaciones.Include(x => x.Mascota).FirstOrDefaultAsync(x => x.Id == id);
        if (p == null || p.Estado != EstadoPublicacion.Pendiente) return JsonError("Esta publicación ya fue revisada.");

        p.Estado = EstadoPublicacion.Publicada;
        p.FechaPublicacion = Hora.Ahora;
        p.RevisadoPorId = UsuarioId;
        p.FechaRevision = Hora.Ahora;
        p.MotivoRechazo = null;
        await _db.SaveChangesAsync();
        return JsonOk($"{p.Mascota!.Nombre} ya está publicado/a.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Rechazar(int id, [FromBody] RechazoRequest req)
    {
        var motivo = req.Motivo?.Trim();
        if (string.IsNullOrEmpty(motivo) || motivo.Length < 10)
            return JsonError("Escribí un motivo de al menos 10 caracteres: el dueño lo va a leer para corregir.");
        if (motivo.Length > 500) motivo = motivo[..500];

        var p = await _db.Publicaciones.Include(x => x.Mascota).FirstOrDefaultAsync(x => x.Id == id);
        if (p == null || p.Estado != EstadoPublicacion.Pendiente) return JsonError("Esta publicación ya fue revisada.");

        p.Estado = EstadoPublicacion.Rechazada;
        p.MotivoRechazo = motivo;
        p.RevisadoPorId = UsuarioId;
        p.FechaRevision = Hora.Ahora;
        await _db.SaveChangesAsync();
        return JsonOk($"Rechazaste la publicación de {p.Mascota!.Nombre}. El dueño verá el motivo.");
    }

    // ------------------------------------------------------------ colectas

    /// <summary>Comprobantes de colectas para corroborar (y los últimos revisados, como referencia).</summary>
    public async Task<IActionResult> Colectas()
    {
        var lista = await _db.ComprobantesColecta.AsNoTracking()
            .Include(c => c.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .Include(c => c.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Duenio!).ThenInclude(u => u.Asociacion)
            .Include(c => c.RevisadoPor)
            .Where(c => c.Estado == EstadoComprobante.EnRevision || c.FechaRevision >= Hora.Ahora.AddDays(-30))
            .OrderBy(c => c.Estado != EstadoComprobante.EnRevision).ThenByDescending(c => c.ModificadoEn ?? c.CreadoEn)
            .ToListAsync();
        return View(lista);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AprobarComprobante(int id)
    {
        var c = await _db.ComprobantesColecta.Include(x => x.Publicacion!).ThenInclude(p => p.Mascota).FirstOrDefaultAsync(x => x.Id == id);
        if (c == null || c.Estado != EstadoComprobante.EnRevision) return JsonError("Este comprobante ya fue revisado.");

        c.Estado = EstadoComprobante.Aprobado;
        c.MotivoRechazo = null;
        c.RevisadoPorId = UsuarioId;
        c.FechaRevision = Hora.Ahora;
        await _db.SaveChangesAsync();
        return JsonOk($"Aprobaste la rendición de la colecta de {c.Publicacion!.Mascota!.Nombre}.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RechazarComprobante(int id, [FromBody] RechazoRequest req)
    {
        var motivo = req.Motivo?.Trim();
        if (string.IsNullOrEmpty(motivo) || motivo.Length < 10)
            return JsonError("Escribí un motivo de al menos 10 caracteres: la asociación lo va a leer para corregir.");
        if (motivo.Length > 500) motivo = motivo[..500];

        var c = await _db.ComprobantesColecta.Include(x => x.Publicacion!).ThenInclude(p => p.Mascota).FirstOrDefaultAsync(x => x.Id == id);
        if (c == null || c.Estado != EstadoComprobante.EnRevision) return JsonError("Este comprobante ya fue revisado.");

        c.Estado = EstadoComprobante.Rechazado;
        c.MotivoRechazo = motivo;
        c.RevisadoPorId = UsuarioId;
        c.FechaRevision = Hora.Ahora;
        await _db.SaveChangesAsync();
        return JsonOk($"Rechazaste el comprobante de {c.Publicacion!.Mascota!.Nombre}. La asociación verá el motivo.");
    }

    // ------------------------------------------------------------ denuncias

    public async Task<IActionResult> Denuncias()
    {
        var pendientes = await _db.Denuncias.AsNoTracking()
            .Where(d => d.Estado == EstadoDenuncia.Pendiente)
            .Include(d => d.Denunciante)
            .Include(d => d.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Fotos)
            .Include(d => d.Publicacion!).ThenInclude(p => p.Mascota!).ThenInclude(m => m.Duenio)
            .Include(d => d.Publicacion!).ThenInclude(p => p.Localidad!).ThenInclude(l => l.Provincia)
            .OrderBy(d => d.CreadoEn)
            .ToListAsync();

        var grupos = pendientes
            .GroupBy(d => d.PublicacionId)
            .Select(g => new DenunciasPublicacionVM { Publicacion = g.First().Publicacion!, Denuncias = g.ToList() })
            .OrderByDescending(g => g.Denuncias.Count)
            .ToList();
        return View(grupos);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> DescartarDenuncias(int id)
    {
        var denuncias = await _db.Denuncias.Where(d => d.PublicacionId == id && d.Estado == EstadoDenuncia.Pendiente).ToListAsync();
        if (denuncias.Count == 0) return JsonError("Estas denuncias ya fueron revisadas.");
        foreach (var d in denuncias) Resolver(d, EstadoDenuncia.Descartada);
        await _db.SaveChangesAsync();
        return JsonOk("Descartaste las denuncias. La publicación sigue visible.");
    }

    /// <summary>Retira la publicación denunciada. Quien publicó ve el motivo en «Mis publicaciones».</summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RetirarDenunciada(int id, [FromBody] RechazoRequest req)
    {
        var motivo = req.Motivo?.Trim();
        if (string.IsNullOrEmpty(motivo) || motivo.Length < 10)
            return JsonError("Escribí un motivo de al menos 10 caracteres: quien publicó lo va a leer.");
        if (motivo.Length > 500) motivo = motivo[..500];

        var p = await _db.Publicaciones.Include(x => x.Mascota).Include(x => x.Solicitudes).Include(x => x.Denuncias)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return JsonError("No encontramos esa publicación.");

        if (p.Estado is EstadoPublicacion.Pendiente or EstadoPublicacion.Publicada or EstadoPublicacion.EnProceso)
        {
            p.Estado = EstadoPublicacion.Retirada;
            foreach (var s in p.Solicitudes.Where(s => s.Estado is EstadoSolicitud.Pendiente or EstadoSolicitud.Aceptada))
                s.Estado = EstadoSolicitud.NoSeleccionada;
        }
        p.MotivoRechazo = $"Retirada por moderación: {motivo}";
        p.RevisadoPorId = UsuarioId;
        p.FechaRevision = Hora.Ahora;
        foreach (var d in p.Denuncias.Where(d => d.Estado == EstadoDenuncia.Pendiente)) Resolver(d, EstadoDenuncia.PublicacionRetirada);

        await _db.SaveChangesAsync();
        return JsonOk($"Retiraste la publicación de {p.Mascota!.Nombre}.");
    }

    private void Resolver(Denuncia d, EstadoDenuncia estado)
    {
        d.Estado = estado;
        d.RevisadaPorId = UsuarioId;
        d.FechaRevision = Hora.Ahora;
    }

    // ------------------------------------------------------------ errores

    public async Task<IActionResult> Errores()
    {
        return View(new ErroresVM
        {
            Total = await _db.RegistrosError.CountAsync(),
            Errores = await _db.RegistrosError.AsNoTracking().OrderByDescending(e => e.Id).Take(100).ToListAsync()
        });
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VaciarErrores()
    {
        var errores = await _db.RegistrosError.ToListAsync();
        _db.RegistrosError.RemoveRange(errores);
        await _db.SaveChangesAsync();
        var borrados = errores.Count;
        return JsonOk(borrados == 1 ? "Borraste 1 error del registro." : $"Borraste {borrados} errores del registro.");
    }

    // ------------------------------------------------------------ asociaciones

    public async Task<IActionResult> Asociaciones(string? ver)
    {
        EstadoAsociacion? estado = ver switch
        {
            "verificadas" => EstadoAsociacion.Verificada,
            "rechazadas" => EstadoAsociacion.Rechazada,
            "todas" => null,
            _ => EstadoAsociacion.Pendiente
        };

        var q = _db.Asociaciones.AsNoTracking()
            .Include(a => a.Localidad!).ThenInclude(l => l.Provincia)
            .Include(a => a.Usuario)
            .Include(a => a.VerificadaPor)
            .AsQueryable();
        if (estado.HasValue) q = q.Where(a => a.Estado == estado);

        ViewBag.Ver = ver ?? "pendientes";
        ViewBag.Pendientes = await _db.Asociaciones.CountAsync(a => a.Estado == EstadoAsociacion.Pendiente);
        return View(await q.OrderBy(a => a.CreadoEn).ToListAsync());
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> VerificarAsociacion(int id)
    {
        var a = await _db.Asociaciones.FindAsync(id);
        if (a == null) return JsonError("No encontramos esa asociación.");
        if (a.Estado == EstadoAsociacion.Verificada) return JsonError("Ya estaba verificada.");

        a.Estado = EstadoAsociacion.Verificada;
        a.MotivoRechazo = null;
        a.VerificadaPorId = UsuarioId;
        a.FechaVerificacion = Hora.Ahora;
        await _db.SaveChangesAsync();
        return JsonOk($"{a.Nombre} quedó verificada. Ya puede publicar.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> RechazarAsociacion(int id, [FromBody] RechazoRequest req)
    {
        var motivo = req.Motivo?.Trim();
        if (string.IsNullOrEmpty(motivo) || motivo.Length < 10)
            return JsonError("Escribí un motivo de al menos 10 caracteres: la asociación lo va a leer para corregir.");
        if (motivo.Length > 500) motivo = motivo[..500];

        var a = await _db.Asociaciones.FindAsync(id);
        if (a == null) return JsonError("No encontramos esa asociación.");

        // Si estaba verificada, sus publicaciones abiertas dejan de verse.
        if (a.Estado == EstadoAsociacion.Verificada)
        {
            var abiertas = await _db.Publicaciones
                .Where(p => p.Mascota!.DuenioId == a.UsuarioId && p.Estado == EstadoPublicacion.Publicada)
                .ToListAsync();
            foreach (var p in abiertas) p.Estado = EstadoPublicacion.Retirada;
        }

        a.Estado = EstadoAsociacion.Rechazada;
        a.MotivoRechazo = motivo;
        a.VerificadaPorId = UsuarioId;
        a.FechaVerificacion = Hora.Ahora;
        await _db.SaveChangesAsync();
        return JsonOk($"Rechazaste a {a.Nombre}. Va a ver el motivo en su panel.");
    }

    // ------------------------------------------------------------ usuarios

    public async Task<IActionResult> Usuarios(string? q)
    {
        var admins = (await _users.GetUsersInRoleAsync(Roles.Administrador)).Select(u => u.Id).ToHashSet();

        var consulta = _db.Users.AsNoTracking().AsQueryable();
        if (!string.IsNullOrWhiteSpace(q))
        {
            var t = q.Trim();
            consulta = consulta.Where(u => u.NombreCompleto.Contains(t) || u.Email!.Contains(t));
        }

        var ahora = DateTimeOffset.UtcNow;
        var filas = await consulta
            .OrderBy(u => u.NombreCompleto)
            .Select(u => new UsuarioFilaVM
            {
                Id = u.Id,
                Nombre = u.NombreCompleto,
                Email = u.Email ?? string.Empty,
                Telefono = u.PhoneNumber,
                Localidad = u.Localidad != null ? u.Localidad.Nombre + ", " + u.Localidad.Provincia!.Nombre : null,
                EsAsociacion = u.EsAsociacion,
                FechaAlta = u.FechaAlta,
                Bloqueado = u.LockoutEnd != null && u.LockoutEnd > ahora,
                Mascotas = u.Mascotas.Count
            })
            .ToListAsync();
        foreach (var f in filas) f.EsAdmin = admins.Contains(f.Id);

        ViewBag.Busqueda = q;
        return View(filas);
    }

    /// <summary>
    /// Agrega o quita el rol de Administrador. No permite quitárselo a uno mismo ni dejar el
    /// sitio sin administradores. Los roles de Identity (AspNetUserRoles) no pasan por la auditoría
    /// automática, así que el cambio se registra a mano en Auditorias.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AlternarAdministrador(string id)
    {
        var u = await _users.FindByIdAsync(id);
        if (u == null) return JsonError("No encontramos ese usuario.");
        if (u.EsAsociacion) return JsonError("Una cuenta de asociación no puede ser administradora. Usá una cuenta personal.");
        if (u.Email?.EndsWith("@querencia.invalid") == true) return JsonError("Esa cuenta fue eliminada.");

        var esAdmin = await _users.IsInRoleAsync(u, Roles.Administrador);
        if (esAdmin)
        {
            if (u.Id == UsuarioId) return JsonError("No podés quitarte el rol a vos mismo. Pedíselo a otro administrador.");
            if ((await _users.GetUsersInRoleAsync(Roles.Administrador)).Count <= 1)
                return JsonError("Es el único administrador: primero nombrá a otro.");
            await _users.RemoveFromRoleAsync(u, Roles.Administrador);
        }
        else
        {
            await _users.AddToRoleAsync(u, Roles.Administrador);
        }

        // Cambia el sello de seguridad: su sesión abierta se cierra (en hasta un minuto, ver Program.cs)
        // y al volver a ingresar la cookie trae los roles nuevos.
        await _users.UpdateSecurityStampAsync(u);

        _db.Auditorias.Add(new Auditoria
        {
            UsuarioId = UsuarioId,
            Accion = "Modificación",
            Entidad = nameof(ApplicationUser),
            EntidadId = u.Id.Length > 50 ? u.Id[..50] : u.Id,
            Fecha = Hora.Ahora,
            Detalle = esAdmin ? "Rol Administrador: quitado" : "Rol Administrador: asignado"
        });
        await _db.SaveChangesAsync();

        return JsonOk(esAdmin
            ? $"{u.NombreCompleto} ya no es administrador/a."
            : $"{u.NombreCompleto} ahora es administrador/a. Si tenía la sesión abierta, en un minuto se le pide ingresar de nuevo para ver el menú.");
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> AlternarBloqueo(string id)
    {
        if (id == UsuarioId) return JsonError("No podés bloquear tu propia cuenta.");

        var u = await _users.FindByIdAsync(id);
        if (u == null) return JsonError("No encontramos ese usuario.");

        var bloqueado = u.LockoutEnd.HasValue && u.LockoutEnd > DateTimeOffset.UtcNow;
        await _users.SetLockoutEnabledAsync(u, true);
        await _users.SetLockoutEndDateAsync(u, bloqueado ? null : DateTimeOffset.MaxValue);
        if (!bloqueado) await _users.UpdateSecurityStampAsync(u); // cierra sus sesiones abiertas

        return JsonOk(bloqueado ? $"Desbloqueaste a {u.NombreCompleto}." : $"Bloqueaste a {u.NombreCompleto}.");
    }

    // ------------------------------------------------------------ auditoría

    public async Task<IActionResult> Auditoria([FromQuery] AuditoriaFiltroVM f)
    {
        var q = _db.Auditorias.AsNoTracking().Include(a => a.Usuario).AsQueryable();

        if (!string.IsNullOrEmpty(f.Entidad)) q = q.Where(a => a.Entidad == f.Entidad);
        if (!string.IsNullOrEmpty(f.Accion)) q = q.Where(a => a.Accion == f.Accion);
        if (!string.IsNullOrWhiteSpace(f.Usuario))
        {
            var t = f.Usuario.Trim();
            q = q.Where(a => a.Usuario != null && (a.Usuario.NombreCompleto.Contains(t) || a.Usuario.Email!.Contains(t)));
        }
        if (f.Desde.HasValue) q = q.Where(a => a.Fecha >= f.Desde.Value.Date);
        if (f.Hasta.HasValue)
        {
            var hasta = f.Hasta.Value.Date.AddDays(1);
            q = q.Where(a => a.Fecha < hasta);
        }

        f.Total = await q.CountAsync();
        f.TotalPaginas = Math.Max(1, (int)Math.Ceiling(f.Total / (double)TamanioPagina));
        f.Pagina = Math.Clamp(f.Pagina, 1, f.TotalPaginas);
        f.Resultados = await q.OrderByDescending(a => a.Id)
            .Skip((f.Pagina - 1) * TamanioPagina).Take(TamanioPagina).ToListAsync();
        f.Entidades = await _db.Auditorias.Select(a => a.Entidad).Distinct().OrderBy(e => e).ToListAsync();
        return View(f);
    }
}
