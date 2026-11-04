using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.StaticFiles;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Helpers;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;

namespace Querencia.Controllers;

public class PublicacionesController : BaseController
{
    private const int TamanioPagina = 12;
    private readonly ApplicationDbContext _db;
    private readonly IUbicacionService _ubicacion;
    private readonly IArchivoService _archivos;

    public PublicacionesController(ApplicationDbContext db, IUbicacionService ubicacion, IArchivoService archivos)
    {
        _db = db;
        _ubicacion = ubicacion;
        _archivos = archivos;
    }

    // ------------------------------------------------------------ públicas

    public async Task<IActionResult> Index([FromQuery] FiltroPublicacionesVM filtro)
    {
        var q = ConDatosDeTarjeta(_db.Publicaciones.AsNoTracking())
            .Where(p => p.Estado == EstadoPublicacion.Publicada);

        if (filtro.Tipo.HasValue) q = q.Where(p => p.Tipo == filtro.Tipo);
        if (filtro.ProvinciaId.HasValue) q = q.Where(p => p.Localidad!.ProvinciaId == filtro.ProvinciaId);
        if (filtro.LocalidadId.HasValue) q = q.Where(p => p.LocalidadId == filtro.LocalidadId);
        if (filtro.EspecieId.HasValue) q = q.Where(p => p.Mascota!.Raza!.EspecieId == filtro.EspecieId);
        if (filtro.Tamanio.HasValue) q = q.Where(p => p.Mascota!.Tamanio == filtro.Tamanio);
        if (filtro.Sexo.HasValue) q = q.Where(p => p.Mascota!.Sexo == filtro.Sexo);
        if (!string.IsNullOrWhiteSpace(filtro.Texto))
        {
            var t = filtro.Texto.Trim();
            q = q.Where(p => p.Mascota!.Nombre.Contains(t)
                             || (p.Mascota.Descripcion != null && p.Mascota.Descripcion.Contains(t))
                             || p.Mascota.Raza!.Nombre.Contains(t));
        }

        filtro.Total = await q.CountAsync();
        filtro.TotalPaginas = Math.Max(1, (int)Math.Ceiling(filtro.Total / (double)TamanioPagina));
        filtro.Pagina = Math.Clamp(filtro.Pagina, 1, filtro.TotalPaginas);
        filtro.Resultados = await q
            .OrderByDescending(p => p.FechaPublicacion)
            .Skip((filtro.Pagina - 1) * TamanioPagina)
            .Take(TamanioPagina)
            .ToListAsync();
        filtro.Favoritos = await FavoritosDelUsuario();

        ViewBag.Especies = new SelectList(await _db.Especies.AsNoTracking().OrderBy(e => e.Nombre).ToListAsync(), "Id", "Nombre");
        ViewBag.Provincias = await _ubicacion.ProvinciasAsync();
        ViewBag.Localidades = await _ubicacion.LocalidadesAsync(filtro.ProvinciaId);
        return View(filtro);
    }

    public async Task<IActionResult> Detalle(int id)
    {
        var p = await ConDatosDeTarjeta(_db.Publicaciones.AsNoTracking())
            .Include(x => x.Comprobante)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound();

        var esDuenio = p.Mascota!.DuenioId == UsuarioId;
        var esAdmin = User.IsInRole(Roles.Administrador);
        var visibleParaTodos = p.Estado is EstadoPublicacion.Publicada or EstadoPublicacion.EnProceso
            or EstadoPublicacion.Adoptada or EstadoPublicacion.EnTransito or EstadoPublicacion.Finalizada;
        if (!visibleParaTodos && !esDuenio && !esAdmin) return NotFound();

        ViewBag.EsDuenio = esDuenio;
        ViewBag.EsFavorito = (await FavoritosDelUsuario()).Contains(id);
        ViewBag.MiSolicitud = User.Identity?.IsAuthenticated == true
            ? await _db.SolicitudesAdopcion.AsNoTracking()
                .Where(s => s.PublicacionId == id && s.SolicitanteId == UsuarioId && s.Estado != EstadoSolicitud.Cancelada)
                .OrderByDescending(s => s.CreadoEn).FirstOrDefaultAsync()
            : null;
        ViewBag.SolicitudesPendientes = esDuenio
            ? await _db.SolicitudesAdopcion.CountAsync(s => s.PublicacionId == id && s.Estado == EstadoSolicitud.Pendiente)
            : 0;
        ViewBag.YaDenuncio = User.Identity?.IsAuthenticated == true && !esDuenio
            && await _db.Denuncias.AnyAsync(d => d.PublicacionId == id && d.DenuncianteId == UsuarioId);

        // Historial de rendiciones de la asociación: da confianza a quien está por donar.
        if (p.Tipo == TipoPublicacion.PedidoAyuda)
        {
            var duenioId = p.Mascota.DuenioId;
            var cerradas = _db.Publicaciones.Where(x => x.Mascota!.DuenioId == duenioId && x.Id != id
                && x.Tipo == TipoPublicacion.PedidoAyuda
                && (x.Estado == EstadoPublicacion.Finalizada || (x.Estado == EstadoPublicacion.Retirada && x.MontoRecaudado > 0)));
            ViewBag.ColectasRendidas = await cerradas.CountAsync(x => x.Comprobante != null && x.Comprobante.Estado == EstadoComprobante.Aprobado);
            ViewBag.ColectasSinRendir = await cerradas.CountAsync(x => x.Comprobante == null || x.Comprobante.Estado != EstadoComprobante.Aprobado);
        }
        return View(p);
    }

    // ------------------------------------------------------------ dueño

    [Authorize]
    public async Task<IActionResult> Mias()
    {
        var lista = await ConDatosDeTarjeta(_db.Publicaciones.AsNoTracking())
            .Include(p => p.Solicitudes)
            .Include(p => p.Comprobante)
            .Where(p => p.Mascota!.DuenioId == UsuarioId)
            .OrderByDescending(p => p.CreadoEn)
            .ToListAsync();
        return View(lista);
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> Crear(int mascotaId, TipoPublicacion tipo = TipoPublicacion.Adopcion)
    {
        var m = await _db.Mascotas.AsNoTracking().Include(x => x.Fotos)
            .FirstOrDefaultAsync(x => x.Id == mascotaId && x.DuenioId == UsuarioId);
        if (m == null) return NotFound();

        var bloqueo = await MotivoParaNoPublicar(mascotaId);
        if (bloqueo != null)
        {
            Avisar(bloqueo, "info");
            return User.IsInRole(Roles.Asociacion) && bloqueo.Contains("verific")
                ? RedirectToAction("Mia", "Asociaciones")
                : RedirectToAction(nameof(Mias));
        }

        if (m.Fotos.Count == 0) ViewBag.SinFotos = true;

        var esAsociacion = await EsAsociacionVerificada();
        var localidad = await _db.Users.Where(u => u.Id == UsuarioId).Select(u => u.LocalidadId).FirstOrDefaultAsync();
        var vm = new PublicacionFormVM
        {
            MascotaId = m.Id,
            MascotaNombre = m.Nombre,
            EsAsociacion = esAsociacion,
            ColectasSinRendir = esAsociacion ? await ContarColectasSinRendir() : 0,
            Tipo = esAsociacion ? tipo : TipoPublicacion.Adopcion,
            LocalidadId = localidad,
            ProvinciaId = await _ubicacion.ProvinciaDeLocalidadAsync(localidad)
        };
        await CargarUbicacion(vm.ProvinciaId);
        return View(vm);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Crear(PublicacionFormVM vm)
    {
        var m = await _db.Mascotas.FirstOrDefaultAsync(x => x.Id == vm.MascotaId && x.DuenioId == UsuarioId);
        if (m == null) return NotFound();

        var esAsociacion = await EsAsociacionVerificada();
        if (!esAsociacion) vm.Tipo = TipoPublicacion.Adopcion; // un particular no puede elegir otro tipo

        if (await MotivoParaNoPublicar(vm.MascotaId) is string bloqueo)
            ModelState.AddModelError(string.Empty, bloqueo);
        await ValidarUbicacion(vm);

        // Regla de negocio: como máximo 3 colectas sin comprobante aprobado a la vez.
        var sinRendir = esAsociacion ? await ContarColectasSinRendir() : 0;
        if (vm.Tipo == TipoPublicacion.PedidoAyuda && sinRendir >= Publicacion.MaxColectasSinRendir)
            ModelState.AddModelError(string.Empty,
                $"Ya tenés {sinRendir} colectas sin rendir. Para abrir una nueva, cerrá alguna y subí su comprobante " +
                "(por ejemplo, la factura del veterinario). Cuando lo aprobemos, se libera el lugar.");

        if (!ModelState.IsValid)
        {
            vm.MascotaNombre = m.Nombre;
            vm.EsAsociacion = esAsociacion;
            vm.ColectasSinRendir = sinRendir;
            await CargarUbicacion(vm.ProvinciaId);
            return View(vm);
        }

        var p = new Publicacion { MascotaId = m.Id };
        CopiarDatos(vm, p);

        // Las asociaciones verificadas publican directo; los particulares pasan por revisión.
        if (esAsociacion)
        {
            p.Estado = EstadoPublicacion.Publicada;
            p.FechaPublicacion = Hora.Ahora;
        }
        else
        {
            p.Estado = EstadoPublicacion.Pendiente;
        }

        _db.Publicaciones.Add(p);
        await _db.SaveChangesAsync();

        Avisar(esAsociacion
            ? $"Publicamos a {m.Nombre}. Ya está visible para todos."
            : $"Enviamos la publicación de {m.Nombre} a revisión. Te avisamos acá cuando esté aprobada.");
        return RedirectToAction(nameof(Mias));
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> Editar(int id)
    {
        var p = await BuscarPropiaEditable(id);
        if (p == null) return NotFound();

        var vm = new PublicacionFormVM
        {
            Id = p.Id,
            MascotaId = p.MascotaId,
            MascotaNombre = p.Mascota!.Nombre,
            EsAsociacion = await EsAsociacionVerificada(),
            Tipo = p.Tipo,
            ProvinciaId = p.Localidad!.ProvinciaId,
            LocalidadId = p.LocalidadId,
            Requisitos = p.Requisitos,
            DetalleAyuda = p.DetalleAyuda,
            MontoObjetivo = p.MontoObjetivo,
            FechaLimite = p.FechaLimite,
            MotivoRechazo = p.MotivoRechazo
        };
        await CargarUbicacion(vm.ProvinciaId);
        return View(vm);
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Editar(int id, PublicacionFormVM vm)
    {
        var p = await BuscarPropiaEditable(id);
        if (p == null) return NotFound();

        var esAsociacion = await EsAsociacionVerificada();
        // El tipo no cambia una vez creada (las solicitudes dependen de él).
        vm.Tipo = p.Tipo;
        await ValidarUbicacion(vm);

        if (!ModelState.IsValid)
        {
            vm.MascotaNombre = p.Mascota!.Nombre;
            vm.MotivoRechazo = p.MotivoRechazo;
            vm.EsAsociacion = esAsociacion;
            await CargarUbicacion(vm.ProvinciaId);
            return View(vm);
        }

        CopiarDatos(vm, p);
        var reenviada = p.Estado == EstadoPublicacion.Rechazada;
        if (!esAsociacion)
        {
            p.Estado = EstadoPublicacion.Pendiente;
            p.MotivoRechazo = null;
        }
        await _db.SaveChangesAsync();

        Avisar(reenviada ? "Reenviamos la publicación a revisión." : "Guardamos los cambios.");
        return RedirectToAction(nameof(Mias));
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Retirar(int id)
    {
        var p = await _db.Publicaciones.Include(x => x.Mascota).Include(x => x.Solicitudes)
            .FirstOrDefaultAsync(x => x.Id == id && x.Mascota!.DuenioId == UsuarioId);
        if (p == null) return JsonError("No encontramos esa publicación.");
        if (p.Estado is EstadoPublicacion.Adoptada or EstadoPublicacion.Retirada or EstadoPublicacion.EnTransito or EstadoPublicacion.Finalizada)
            return JsonError("Esta publicación ya está cerrada.");

        p.Estado = EstadoPublicacion.Retirada;
        foreach (var s in p.Solicitudes.Where(s => s.Estado is EstadoSolicitud.Pendiente or EstadoSolicitud.Aceptada))
            s.Estado = EstadoSolicitud.NoSeleccionada;

        await _db.SaveChangesAsync();
        return JsonOk($"Retiraste la publicación de {p.Mascota!.Nombre}.");
    }

    // ------------------------------------------------------------ pedidos de ayuda

    /// <summary>La asociación actualiza cuánto lleva juntado (lo informa ella: el dinero no pasa por Querencia).</summary>
    [Authorize(Roles = Roles.Asociacion), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> ActualizarRecaudado(int id, [FromBody] RecaudadoRequest req)
    {
        var p = await BuscarPedidoPropio(id);
        if (p == null) return JsonError("No encontramos ese pedido de ayuda.");
        if (req.Monto is null or < 0 or > 100_000_000) return JsonError("Ingresá un monto válido, en pesos y sin centavos.");

        p.MontoRecaudado = req.Monto;
        await _db.SaveChangesAsync();
        return JsonOk($"Actualizamos lo recaudado: {req.Monto.Value.Pesos()}.");
    }

    [Authorize(Roles = Roles.Asociacion), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Finalizar(int id)
    {
        var p = await BuscarPedidoPropio(id);
        if (p == null) return JsonError("No encontramos ese pedido de ayuda.");

        p.Estado = EstadoPublicacion.Finalizada;
        await _db.SaveChangesAsync();
        return JsonOk((p.MontoRecaudado ?? 0) > 0
            ? "Cerraste la colecta. Ahora subí el comprobante de lo que pagaste para rendirla."
            : "Cerraste el pedido de ayuda. Como no se recaudó nada, no hace falta rendirlo.");
    }

    // ------------------------------------------------------------ rendición de colectas

    [Authorize(Roles = Roles.Asociacion), HttpGet]
    public async Task<IActionResult> Rendir(int id)
    {
        var p = await BuscarColectaParaRendir(id);
        if (p == null) return NotFound();
        return View(new RendicionVM
        {
            PublicacionId = p.Id,
            Publicacion = p,
            Descripcion = p.Comprobante?.Descripcion ?? string.Empty,
            MontoRendido = p.Comprobante?.MontoRendido ?? p.MontoRecaudado
        });
    }

    /// <summary>
    /// La asociación sube el comprobante de una colecta cerrada. Queda «En revisión» hasta que un
    /// administrador lo corrobora; si lo rechazan, puede subir otro (se reemplaza el anterior).
    /// </summary>
    [Authorize(Roles = Roles.Asociacion), HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Rendir(int id, RendicionVM vm)
    {
        var p = await BuscarColectaParaRendir(id);
        if (p == null) return NotFound();

        if (_archivos.ValidarPdfOImagen(vm.Archivo) is string error)
            ModelState.AddModelError(nameof(vm.Archivo), error);
        if (!ModelState.IsValid)
        {
            vm.PublicacionId = p.Id;
            vm.Publicacion = p;
            return View(vm);
        }

        var ruta = await _archivos.GuardarPrivadoAsync(vm.Archivo!, "comprobantes");
        var c = p.Comprobante;
        if (c == null)
        {
            c = new ComprobanteColecta { PublicacionId = p.Id };
            _db.ComprobantesColecta.Add(c);
        }
        else
        {
            _archivos.Eliminar(c.ArchivoRuta);
        }
        c.ArchivoRuta = ruta;
        c.Descripcion = vm.Descripcion.Trim();
        c.MontoRendido = vm.MontoRendido!.Value;
        c.Estado = EstadoComprobante.EnRevision;
        c.MotivoRechazo = null;
        c.RevisadoPorId = null;
        c.FechaRevision = null;
        await _db.SaveChangesAsync();

        Avisar("Recibimos el comprobante. Te avisamos acá cuando lo revisemos.");
        return RedirectToAction(nameof(Mias));
    }

    /// <summary>Archivo del comprobante: privado, solo para la asociación y el administrador.</summary>
    [Authorize]
    public async Task<IActionResult> Comprobante(int id)
    {
        var c = await _db.ComprobantesColecta.AsNoTracking()
            .Where(x => x.PublicacionId == id)
            .Select(x => new { x.ArchivoRuta, x.Publicacion!.Mascota!.DuenioId, Mascota = x.Publicacion.Mascota.Nombre })
            .FirstOrDefaultAsync();
        if (c == null) return NotFound();
        if (c.DuenioId != UsuarioId && !User.IsInRole(Roles.Administrador)) return Forbid();

        var fisica = _archivos.RutaFisicaPrivada(c.ArchivoRuta);
        if (fisica == null) return NotFound();
        if (fisica.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            return PdfEnLinea(fisica, $"comprobante-{c.Mascota}.pdf");

        new FileExtensionContentTypeProvider().TryGetContentType(fisica, out var tipo);
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(fisica, tipo ?? "application/octet-stream");
    }

    // ------------------------------------------------------------ denuncias

    /// <summary>Formulario de denuncia (se abre en el modal general).</summary>
    [Authorize, HttpGet]
    public async Task<IActionResult> FormDenuncia(int id)
    {
        var p = await _db.Publicaciones.AsNoTracking().Include(x => x.Mascota)
            .FirstOrDefaultAsync(x => x.Id == id);
        if (p == null) return NotFound();
        return PartialView("_FormDenuncia", new DenunciaVM { PublicacionId = p.Id, MascotaNombre = p.Mascota!.Nombre });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("denuncias")]
    public async Task<IActionResult> Denunciar(DenunciaVM vm)
    {
        var p = await _db.Publicaciones.AsNoTracking().Include(x => x.Mascota)
            .FirstOrDefaultAsync(x => x.Id == vm.PublicacionId);
        if (p == null) return JsonError("No encontramos esa publicación.");
        if (p.Mascota!.DuenioId == UsuarioId) return JsonError("No podés denunciar tu propia publicación.");
        if (await _db.Denuncias.AnyAsync(d => d.PublicacionId == p.Id && d.DenuncianteId == UsuarioId))
            return JsonError("Ya habías denunciado esta publicación. La estamos revisando.");

        if (!ModelState.IsValid)
        {
            vm.MascotaNombre = p.Mascota.Nombre;
            return PartialView("_FormDenuncia", vm);
        }

        _db.Denuncias.Add(new Denuncia
        {
            PublicacionId = p.Id,
            DenuncianteId = UsuarioId,
            Motivo = vm.Motivo!.Value,
            Detalle = string.IsNullOrWhiteSpace(vm.Detalle) ? null : vm.Detalle.Trim()
        });
        await _db.SaveChangesAsync();
        return JsonOk("Gracias por avisar. Un administrador va a revisar la publicación.");
    }

    /// <summary>El dueño revisa a los interesados y elige a uno.</summary>
    [Authorize]
    public async Task<IActionResult> Solicitudes(int id)
    {
        var p = await ConDatosDeTarjeta(_db.Publicaciones.AsNoTracking())
            .Include(x => x.Solicitudes).ThenInclude(s => s.Solicitante!).ThenInclude(u => u.Localidad!).ThenInclude(l => l.Provincia)
            .Include(x => x.Solicitudes).ThenInclude(s => s.Adopcion)
            .FirstOrDefaultAsync(x => x.Id == id && x.Mascota!.DuenioId == UsuarioId);
        if (p == null) return NotFound();
        if (!p.RecibeSolicitudes) return RedirectToAction(nameof(Detalle), new { id });
        return View(p);
    }

    // ------------------------------------------------------------ auxiliares

    /// <summary>Todo lo que muestran las tarjetas y la ficha: fotos, raza, lugar y asociación.</summary>
    public static IQueryable<Publicacion> ConDatosDeTarjeta(IQueryable<Publicacion> q) => q
        .Include(p => p.Mascota!).ThenInclude(m => m.Fotos)
        .Include(p => p.Mascota!).ThenInclude(m => m.Raza!).ThenInclude(r => r.Especie)
        .Include(p => p.Mascota!).ThenInclude(m => m.Duenio!).ThenInclude(u => u.Asociacion)
        .Include(p => p.Localidad!).ThenInclude(l => l.Provincia);

    private static void CopiarDatos(PublicacionFormVM vm, Publicacion p)
    {
        p.Tipo = vm.Tipo;
        p.LocalidadId = vm.LocalidadId!.Value;
        p.Requisitos = string.IsNullOrWhiteSpace(vm.Requisitos) ? null : vm.Requisitos.Trim();

        if (vm.Tipo == TipoPublicacion.PedidoAyuda)
        {
            p.DetalleAyuda = vm.DetalleAyuda?.Trim();
            p.MontoObjetivo = vm.MontoObjetivo;
            p.MontoRecaudado ??= 0;
            p.FechaLimite = vm.FechaLimite?.Date;
        }
        else
        {
            p.DetalleAyuda = null;
            p.MontoObjetivo = null;
            p.MontoRecaudado = null;
            p.FechaLimite = null;
        }
    }

    private async Task ValidarUbicacion(PublicacionFormVM vm)
    {
        if (vm.LocalidadId.HasValue && vm.ProvinciaId.HasValue && !await _ubicacion.LocalidadEnProvinciaAsync(vm.LocalidadId, vm.ProvinciaId))
            ModelState.AddModelError(nameof(vm.LocalidadId), "Esa localidad no pertenece a la provincia elegida.");
    }

    private async Task CargarUbicacion(int? provinciaId)
    {
        ViewBag.Provincias = await _ubicacion.ProvinciasAsync();
        ViewBag.Localidades = await _ubicacion.LocalidadesAsync(provinciaId);
    }

    private Task<bool> EsAsociacionVerificada() =>
        _db.Asociaciones.AnyAsync(a => a.UsuarioId == UsuarioId && a.Estado == EstadoAsociacion.Verificada);

    /// <summary>null si se puede publicar; si no, el motivo para mostrarle a la persona.</summary>
    private async Task<string?> MotivoParaNoPublicar(int mascotaId)
    {
        if (User.IsInRole(Roles.Asociacion) && !await EsAsociacionVerificada())
            return "Tu asociación todavía está en verificación. Vas a poder publicar cuando un administrador la apruebe.";

        var activa = await _db.Publicaciones.AnyAsync(p => p.MascotaId == mascotaId &&
            (p.Estado == EstadoPublicacion.Pendiente || p.Estado == EstadoPublicacion.Publicada || p.Estado == EstadoPublicacion.EnProceso));
        return activa ? "Esta mascota ya tiene una publicación activa." : null;
    }

    private Task<Publicacion?> BuscarPropiaEditable(int id) =>
        _db.Publicaciones.Include(p => p.Mascota).Include(p => p.Localidad)
            .FirstOrDefaultAsync(p => p.Id == id && p.Mascota!.DuenioId == UsuarioId &&
                (p.Estado == EstadoPublicacion.Pendiente || p.Estado == EstadoPublicacion.Rechazada
                 || (p.Estado == EstadoPublicacion.Publicada && p.Tipo == TipoPublicacion.PedidoAyuda)));

    private Task<Publicacion?> BuscarPedidoPropio(int id) =>
        _db.Publicaciones.Include(p => p.Mascota)
            .FirstOrDefaultAsync(p => p.Id == id && p.Mascota!.DuenioId == UsuarioId
                && p.Tipo == TipoPublicacion.PedidoAyuda && p.Estado == EstadoPublicacion.Publicada);

    /// <summary>Colectas del usuario que cuentan para el límite (ver Publicacion.ColectaSinRendir).</summary>
    private Task<int> ContarColectasSinRendir() =>
        _db.Publicaciones.Where(p => p.Mascota!.DuenioId == UsuarioId).CountAsync(Publicacion.ColectaSinRendir);

    private Task<Publicacion?> BuscarColectaParaRendir(int id) =>
        _db.Publicaciones.Include(p => p.Mascota).Include(p => p.Comprobante)
            .FirstOrDefaultAsync(p => p.Id == id && p.Mascota!.DuenioId == UsuarioId
                && p.Tipo == TipoPublicacion.PedidoAyuda
                && (p.Estado == EstadoPublicacion.Finalizada || (p.Estado == EstadoPublicacion.Retirada && p.MontoRecaudado > 0))
                && (p.Comprobante == null || p.Comprobante.Estado != EstadoComprobante.Aprobado));

    private async Task<HashSet<int>> FavoritosDelUsuario()
    {
        if (User.Identity?.IsAuthenticated != true) return new HashSet<int>();
        var ids = await _db.Favoritos.Where(f => f.UsuarioId == UsuarioId).Select(f => f.PublicacionId).ToListAsync();
        return ids.ToHashSet();
    }
}
