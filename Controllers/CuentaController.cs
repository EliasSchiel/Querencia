using System.Net;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Helpers;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;

namespace Querencia.Controllers;

public class CuentaController : BaseController
{
    private readonly UserManager<ApplicationUser> _users;
    private readonly SignInManager<ApplicationUser> _signIn;
    private readonly ApplicationDbContext _db;
    private readonly IArchivoService _archivos;
    private readonly IUbicacionService _ubicacion;
    private readonly ICorreoService _correo;
    private readonly IWebHostEnvironment _env;
    private readonly ILogger<CuentaController> _log;

    public CuentaController(UserManager<ApplicationUser> users, SignInManager<ApplicationUser> signIn,
        ApplicationDbContext db, IArchivoService archivos, IUbicacionService ubicacion,
        ICorreoService correo, IWebHostEnvironment env, ILogger<CuentaController> log)
    {
        _users = users;
        _signIn = signIn;
        _db = db;
        _archivos = archivos;
        _ubicacion = ubicacion;
        _correo = correo;
        _env = env;
        _log = log;
    }

    [HttpGet]
    public IActionResult Login(string? returnUrl = null)
    {
        if (User.Identity?.IsAuthenticated == true) return RedirectToAction("Index", "Home");
        return View(new LoginVM { ReturnUrl = returnUrl });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("cuenta")]
    public async Task<IActionResult> Login(LoginVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var resultado = await _signIn.PasswordSignInAsync(vm.Email, vm.Password, vm.Recordarme, lockoutOnFailure: true);
        if (resultado.Succeeded)
        {
            if (!string.IsNullOrEmpty(vm.ReturnUrl) && Url.IsLocalUrl(vm.ReturnUrl)) return Redirect(vm.ReturnUrl);
            return RedirectToAction("Index", "Home");
        }

        ModelState.AddModelError(string.Empty, resultado.IsLockedOut
            ? "Tu cuenta está bloqueada. Si te equivocaste varias veces, esperá 10 minutos; si no, escribinos."
            : "El correo o la contraseña no son correctos.");
        return View(vm);
    }

    [HttpGet]
    public async Task<IActionResult> Registro()
    {
        var vm = new RegistroVM { ProvinciaId = await _ubicacion.ProvinciaPreferidaAsync(HttpContext, null) };
        await CargarUbicacion(vm.ProvinciaId);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("cuenta")]
    public async Task<IActionResult> Registro(RegistroVM vm)
    {
        await ValidarUbicacion(vm.LocalidadId, vm.ProvinciaId);
        if (ModelState.IsValid)
        {
            var usuario = new ApplicationUser
            {
                UserName = vm.Email.Trim(),
                Email = vm.Email.Trim(),
                NombreCompleto = vm.NombreCompleto.Trim(),
                PhoneNumber = vm.Telefono.Trim(),
                LocalidadId = vm.LocalidadId
            };

            var resultado = await _users.CreateAsync(usuario, vm.Password);
            if (resultado.Succeeded)
            {
                await _users.AddToRoleAsync(usuario, Roles.Usuario);
                await _signIn.SignInAsync(usuario, isPersistent: false);
                Avisar($"¡Bienvenido/a, {usuario.PrimerNombre}! Ya podés publicar o postularte para adoptar.");
                return RedirectToAction("Index", "Home");
            }

            foreach (var error in resultado.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
        }

        await CargarUbicacion(vm.ProvinciaId);
        return View(vm);
    }

    // ------------------------------------------------------------ asociaciones

    [HttpGet]
    public async Task<IActionResult> RegistroAsociacion()
    {
        if (User.Identity?.IsAuthenticated == true)
        {
            Avisar("Para registrar una asociación cerrá la sesión: la asociación tiene su propia cuenta.", "info");
            return RedirectToAction("Index", "Home");
        }
        var vm = new RegistroAsociacionVM { ProvinciaId = await _ubicacion.ProvinciaPreferidaAsync(HttpContext, null) };
        await CargarUbicacion(vm.ProvinciaId);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("cuenta")]
    public async Task<IActionResult> RegistroAsociacion(RegistroAsociacionVM vm)
    {
        await ValidarUbicacion(vm.LocalidadId, vm.ProvinciaId);

        var cuit = CuitAttribute.Normalizar(vm.Cuit);
        if (cuit.Length == 11 && await _db.Asociaciones.AnyAsync(a => a.Cuit == cuit))
            ModelState.AddModelError(nameof(vm.Cuit), "Ya hay una asociación registrada con ese CUIT.");

        if (vm.Documentacion == null)
            ModelState.AddModelError(nameof(vm.Documentacion), "Adjuntá el estatuto, la personería jurídica o la constancia de CUIT.");
        else if (_archivos.ValidarPdf(vm.Documentacion) is string errorPdf)
            ModelState.AddModelError(nameof(vm.Documentacion), errorPdf);

        if (ModelState.IsValid)
        {
            var usuario = new ApplicationUser
            {
                UserName = vm.Email.Trim(),
                Email = vm.Email.Trim(),
                NombreCompleto = vm.Nombre.Trim(),
                PhoneNumber = vm.Telefono.Trim(),
                LocalidadId = vm.LocalidadId,
                EsAsociacion = true
            };

            var resultado = await _users.CreateAsync(usuario, vm.Password);
            if (resultado.Succeeded)
            {
                await _users.AddToRoleAsync(usuario, Roles.Asociacion);

                _db.Asociaciones.Add(new Asociacion
                {
                    UsuarioId = usuario.Id,
                    CreadoPorId = usuario.Id,
                    Nombre = vm.Nombre.Trim(),
                    Responsable = vm.Responsable.Trim(),
                    Cuit = cuit,
                    Descripcion = vm.Descripcion.Trim(),
                    LocalidadId = vm.LocalidadId!.Value,
                    Telefono = vm.Telefono.Trim(),
                    EmailContacto = vm.Email.Trim(),
                    DocumentacionRuta = await _archivos.GuardarPrivadoAsync(vm.Documentacion!, "asociaciones"),
                    Estado = EstadoAsociacion.Pendiente
                });
                await _db.SaveChangesAsync();

                await _signIn.SignInAsync(usuario, isPersistent: false);
                Avisar("Recibimos los datos de la asociación. Te avisamos acá cuando esté verificada; mientras tanto podés cargar mascotas.");
                return RedirectToAction("Mia", "Asociaciones");
            }

            foreach (var error in resultado.Errors)
                ModelState.AddModelError(string.Empty, error.Description);
        }

        await CargarUbicacion(vm.ProvinciaId);
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Logout()
    {
        await _signIn.SignOutAsync();
        return RedirectToAction("Index", "Home");
    }

    public IActionResult AccesoDenegado() => View();

    // ------------------------------------------------------------ cambiar contraseña

    [Authorize, HttpGet]
    public IActionResult CambiarContrasena() => View(new CambiarContrasenaVM());

    /// <summary>
    /// Cambia la contraseña verificando la actual. Identity actualiza el sello de seguridad, así que
    /// las sesiones abiertas en otros dispositivos se cierran; la de este navegador se renueva.
    /// </summary>
    [Authorize, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("cuenta")]
    public async Task<IActionResult> CambiarContrasena(CambiarContrasenaVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var u = await _users.GetUserAsync(User);
        if (u == null) return RedirectToAction(nameof(Login));

        var resultado = await _users.ChangePasswordAsync(u, vm.PasswordActual, vm.PasswordNueva);
        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors)
                ModelState.AddModelError(error.Code == "PasswordMismatch" ? nameof(vm.PasswordActual) : string.Empty, error.Description);
            return View(vm);
        }

        await _signIn.RefreshSignInAsync(u);
        Avisar("Cambiaste tu contraseña. Las sesiones abiertas en otros dispositivos se cerraron.");
        return User.IsInRole(Roles.Asociacion) ? RedirectToAction("Mia", "Asociaciones") : RedirectToAction(nameof(Perfil));
    }

    // ------------------------------------------------------------ eliminar cuenta

    /// <summary>
    /// Baja de la cuenta (derecho de supresión, Ley 25.326). No se borra la fila: otras tablas la
    /// referencian (adopciones, auditoría) y la otra parte de una adopción tiene que conservar su
    /// historial. En cambio se anonimizan los datos personales, se cierran sus publicaciones y
    /// solicitudes, se borran sus archivos y la cuenta queda sin contraseña ni acceso.
    /// </summary>
    [Authorize, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("cuenta")]
    public async Task<IActionResult> EliminarCuenta(EliminarCuentaVM vm)
    {
        var volver = User.IsInRole(Roles.Asociacion) ? Url.Action("Mia", "Asociaciones")! : Url.Action(nameof(Perfil))!;
        var u = await _users.GetUserAsync(User);
        if (u == null) return RedirectToAction("Index", "Home");

        if (User.IsInRole(Roles.Administrador))
        {
            Avisar("Las cuentas de administración no se pueden eliminar desde acá.", "error");
            return Redirect(volver);
        }
        if (!ModelState.IsValid || !await _users.CheckPasswordAsync(u, vm.Password))
        {
            Avisar("La contraseña no es correcta. No eliminamos la cuenta.", "error");
            return Redirect(volver);
        }

        // Publicaciones abiertas → retiradas, y sus solicitudes se cierran.
        var publicaciones = await _db.Publicaciones.Include(p => p.Solicitudes)
            .Where(p => p.Mascota!.DuenioId == u.Id && (p.Estado == EstadoPublicacion.Pendiente
                        || p.Estado == EstadoPublicacion.Publicada || p.Estado == EstadoPublicacion.EnProceso))
            .ToListAsync();
        foreach (var p in publicaciones)
        {
            p.Estado = EstadoPublicacion.Retirada;
            foreach (var s in p.Solicitudes.Where(s => s.Estado is EstadoSolicitud.Pendiente or EstadoSolicitud.Aceptada))
                s.Estado = EstadoSolicitud.NoSeleccionada;
        }

        // Sus postulaciones abiertas se cancelan.
        var solicitudes = await _db.SolicitudesAdopcion
            .Where(s => s.SolicitanteId == u.Id && (s.Estado == EstadoSolicitud.Pendiente || s.Estado == EstadoSolicitud.Aceptada))
            .ToListAsync();
        foreach (var s in solicitudes) s.Estado = EstadoSolicitud.Cancelada;

        _db.Favoritos.RemoveRange(_db.Favoritos.Where(f => f.UsuarioId == u.Id));

        // Sus novedades dejan de mostrarse en «Historias felices» (quedan solo en el seguimiento).
        var historias = await _db.Seguimientos
            .Where(x => x.Publico && x.Adopcion!.Solicitud!.SolicitanteId == u.Id)
            .ToListAsync();
        foreach (var h in historias) h.Publico = false;

        // Asociación: deja de mostrarse y se borran sus datos de contacto y de cobro.
        var a = await _db.Asociaciones.FirstOrDefaultAsync(x => x.UsuarioId == u.Id);
        if (a != null)
        {
            _archivos.Eliminar(a.LogoRuta);
            _archivos.Eliminar(a.DocumentacionRuta);
            a.Estado = EstadoAsociacion.Rechazada;
            a.MotivoRechazo = "Cuenta dada de baja por la asociación.";
            a.Responsable = "—";
            a.Telefono = string.Empty;
            a.EmailContacto = string.Empty;
            a.SitioWeb = a.Instagram = a.LogoRuta = a.DocumentacionRuta = null;
            a.AliasDonacion = a.CbuCvu = a.TitularCuenta = a.LinkMercadoPago = a.LinkCafecito = a.MensajeDonacion = null;
        }
        await _db.SaveChangesAsync();

        // Datos personales de la cuenta.
        _archivos.Eliminar(u.FotoPerfilRuta);
        var anonimo = $"eliminada-{Guid.NewGuid():N}@querencia.invalid";
        u.NombreCompleto = a != null ? "Asociación dada de baja" : "Cuenta eliminada";
        u.PhoneNumber = null;
        u.FotoPerfilRuta = null;
        u.LocalidadId = null;
        u.EmailConfirmed = false;
        await _users.SetEmailAsync(u, anonimo);
        await _users.SetUserNameAsync(u, anonimo);
        await _users.RemovePasswordAsync(u);
        await _users.SetLockoutEnabledAsync(u, true);
        await _users.SetLockoutEndDateAsync(u, DateTimeOffset.MaxValue);
        await _users.UpdateSecurityStampAsync(u);

        await _signIn.SignOutAsync();
        Avisar("Eliminamos tu cuenta y tus datos personales. Gracias por haber sido parte de Querencia.");
        return RedirectToAction("Index", "Home");
    }

    // ------------------------------------------------------------ recuperar contraseña

    [HttpGet]
    public IActionResult OlvideContrasena(bool enviado = false)
    {
        ViewBag.Enviado = enviado;
        return View(new OlvideContrasenaVM());
    }

    /// <summary>
    /// Genera un token de Identity (vence a las 2 horas, ver Program.cs) y manda el enlace por correo.
    /// Siempre responde lo mismo, exista o no la cuenta, para no revelar qué correos están registrados.
    /// </summary>
    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("cuenta")]
    public async Task<IActionResult> OlvideContrasena(OlvideContrasenaVM vm)
    {
        if (!ModelState.IsValid)
        {
            ViewBag.Enviado = false;
            return View(vm);
        }

        var usuario = await _users.FindByEmailAsync(vm.Email.Trim());
        if (usuario != null)
        {
            var token = await _users.GeneratePasswordResetTokenAsync(usuario);
            var codigo = WebEncoders.Base64UrlEncode(Encoding.UTF8.GetBytes(token));
            var enlace = Url.Action(nameof(RestablecerContrasena), "Cuenta", new { id = usuario.Id, codigo }, Request.Scheme)!;

            try
            {
                await _correo.EnviarAsync(usuario.Email!, "Restablecé tu contraseña de Querencia",
                    CorreoRestablecer(usuario.PrimerNombre, enlace));
            }
            catch (Exception ex)
            {
                _log.LogError(ex, "No se pudo enviar el correo para restablecer la contraseña.");
                ModelState.AddModelError(string.Empty, "No pudimos enviar el correo en este momento. Probá de nuevo en unos minutos.");
                ViewBag.Enviado = false;
                return View(vm);
            }

            // Solo en desarrollo y sin correo configurado: muestra el enlace para poder probar el flujo.
            if (_env.IsDevelopment() && !_correo.Configurado) TempData["EnlaceDesarrollo"] = enlace;
        }

        return RedirectToAction(nameof(OlvideContrasena), new { enviado = true });
    }

    [HttpGet]
    public IActionResult RestablecerContrasena(string? id, string? codigo)
    {
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(codigo))
        {
            Avisar("El enlace está incompleto. Pedí uno nuevo.", "error");
            return RedirectToAction(nameof(OlvideContrasena));
        }
        return View(new RestablecerContrasenaVM { UsuarioId = id, Codigo = codigo });
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("cuenta")]
    public async Task<IActionResult> RestablecerContrasena(RestablecerContrasenaVM vm)
    {
        if (!ModelState.IsValid) return View(vm);

        var usuario = await _users.FindByIdAsync(vm.UsuarioId);
        string? token = null;
        try { token = Encoding.UTF8.GetString(WebEncoders.Base64UrlDecode(vm.Codigo)); }
        catch (FormatException) { }

        if (usuario == null || token == null)
        {
            ModelState.AddModelError(string.Empty, "El enlace no es válido o ya venció. Pedí uno nuevo.");
            return View(vm);
        }

        var resultado = await _users.ResetPasswordAsync(usuario, token, vm.Password);
        if (!resultado.Succeeded)
        {
            foreach (var error in resultado.Errors) ModelState.AddModelError(string.Empty, error.Description);
            return View(vm);
        }

        // Si estaba bloqueada por intentos fallidos, la desbloquea. Un bloqueo del administrador
        // (fecha máxima) se mantiene: cambiar la contraseña no lo saltea.
        await _users.ResetAccessFailedCountAsync(usuario);
        if (usuario.LockoutEnd.HasValue && usuario.LockoutEnd < DateTimeOffset.UtcNow.AddYears(1))
            await _users.SetLockoutEndDateAsync(usuario, null);

        Avisar("Listo, ya cambiaste tu contraseña. Ingresá con la nueva.");
        return RedirectToAction(nameof(Login));
    }

    private static string CorreoRestablecer(string nombre, string enlace)
    {
        var n = WebUtility.HtmlEncode(nombre);
        var e = WebUtility.HtmlEncode(enlace);
        return $"""
            <div style="font-family:Arial,Helvetica,sans-serif;max-width:520px;margin:0 auto;color:#24302A">
              <h1 style="font-family:Georgia,serif;color:#2E4A3B;font-size:24px">Querencia</h1>
              <p>Hola, {n}:</p>
              <p>Recibimos un pedido para restablecer la contraseña de tu cuenta. Tocá el botón para elegir una nueva:</p>
              <p style="margin:28px 0">
                <a href="{e}" style="background:#2E4A3B;color:#fff;padding:12px 22px;border-radius:999px;text-decoration:none;font-weight:bold">Elegir nueva contraseña</a>
              </p>
              <p style="font-size:14px;color:#5b6660">El enlace vence en 2 horas. Si no lo pediste, ignorá este correo: tu contraseña no cambia.</p>
              <p style="font-size:12px;color:#8A938C;word-break:break-all">Si el botón no funciona, copiá este enlace: {e}</p>
              <p style="font-size:12px;color:#8A938C">Querencia · Amar es adoptar</p>
            </div>
            """;
    }

    [Authorize, HttpGet]
    public async Task<IActionResult> Perfil()
    {
        var u = await _users.GetUserAsync(User);
        if (u == null) return Challenge();

        if (u.EsAsociacion) return RedirectToAction("Mia", "Asociaciones");

        var provincia = await _ubicacion.ProvinciaDeLocalidadAsync(u.LocalidadId);
        await CargarUbicacion(provincia);
        return View(new PerfilVM
        {
            Email = u.Email ?? string.Empty,
            NombreCompleto = u.NombreCompleto,
            Telefono = u.PhoneNumber ?? string.Empty,
            ProvinciaId = provincia,
            LocalidadId = u.LocalidadId,
            FotoActual = u.FotoPerfilRuta
        });
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken]
    public async Task<IActionResult> Perfil(PerfilVM vm)
    {
        var u = await _users.GetUserAsync(User);
        if (u == null) return Challenge();

        if (vm.Foto != null)
        {
            var error = _archivos.ValidarImagen(vm.Foto);
            if (error != null) ModelState.AddModelError(nameof(vm.Foto), error);
        }
        await ValidarUbicacion(vm.LocalidadId, vm.ProvinciaId);

        if (!ModelState.IsValid)
        {
            vm.Email = u.Email ?? string.Empty;
            vm.FotoActual = u.FotoPerfilRuta;
            await CargarUbicacion(vm.ProvinciaId);
            return View(vm);
        }

        u.NombreCompleto = vm.NombreCompleto.Trim();
        u.PhoneNumber = vm.Telefono.Trim();
        u.LocalidadId = vm.LocalidadId;
        if (vm.Foto != null)
        {
            _archivos.Eliminar(u.FotoPerfilRuta);
            u.FotoPerfilRuta = await _archivos.GuardarImagenAsync(vm.Foto, "perfiles");
        }

        await _users.UpdateAsync(u);
        await _signIn.RefreshSignInAsync(u);
        Avisar("Guardamos los cambios de tu perfil.");
        return RedirectToAction(nameof(Perfil));
    }

    private async Task CargarUbicacion(int? provinciaId)
    {
        ViewBag.Provincias = await _ubicacion.ProvinciasAsync();
        ViewBag.Localidades = await _ubicacion.LocalidadesAsync(provinciaId);
    }

    private async Task ValidarUbicacion(int? localidadId, int? provinciaId)
    {
        if (localidadId.HasValue && provinciaId.HasValue && !await _ubicacion.LocalidadEnProvinciaAsync(localidadId, provinciaId))
            ModelState.AddModelError("LocalidadId", "Esa localidad no pertenece a la provincia elegida.");
    }
}
