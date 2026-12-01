using System.Net;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Helpers;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;

namespace Querencia.Controllers;

/// <summary>
/// Formulario de contacto: pedidos de auspicio, de localidades que faltan, sugerencias y
/// problemas. Guarda el mensaje (lo ve la administración en «Mensajes de contacto») y además
/// avisa por correo a la casilla de Querencia.
/// </summary>
public class ContactoController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly UserManager<ApplicationUser> _users;
    private readonly ICorreoService _correo;
    private readonly IConfiguration _config;
    private readonly ILogger<ContactoController> _log;

    public ContactoController(ApplicationDbContext db, UserManager<ApplicationUser> users, ICorreoService correo,
        IConfiguration config, ILogger<ContactoController> log)
    {
        _db = db;
        _users = users;
        _correo = correo;
        _config = config;
        _log = log;
    }

    [HttpGet]
    public async Task<IActionResult> Index(MotivoContacto? motivo, bool enviado = false)
    {
        ViewBag.Enviado = enviado;
        var vm = new ContactoVM { Motivo = motivo };

        // Con la sesión iniciada se completan nombre y correo.
        if (User.Identity?.IsAuthenticated == true && await _users.GetUserAsync(User) is { } u)
        {
            vm.Nombre = u.NombreCompleto;
            vm.Email = u.Email ?? string.Empty;
            vm.Telefono = u.PhoneNumber;
        }
        await CargarProvinciasAsync();
        return View(vm);
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("contacto")]
    public async Task<IActionResult> Index(ContactoVM vm)
    {
        // Si el campo trampa vino completo, se responde como si nada para no darle pistas al robot.
        if (!string.IsNullOrEmpty(vm.Sitio)) return RedirectToAction(nameof(Index), new { enviado = true });

        if (vm.ProvinciaId.HasValue && !await _db.Provincias.AnyAsync(p => p.Id == vm.ProvinciaId))
            ModelState.AddModelError(nameof(vm.ProvinciaId), "Elegí una provincia de la lista.");

        if (!ModelState.IsValid)
        {
            ViewBag.Enviado = false;
            await CargarProvinciasAsync();
            return View(vm);
        }

        var esLocalidad = vm.Motivo == MotivoContacto.Localidad;
        var m = new MensajeContacto
        {
            Fecha = Hora.Ahora,
            Motivo = vm.Motivo!.Value,
            Nombre = vm.Nombre.Trim(),
            Email = vm.Email.Trim(),
            Telefono = string.IsNullOrWhiteSpace(vm.Telefono) ? null : vm.Telefono.Trim(),
            Mensaje = vm.Mensaje.Trim(),
            ProvinciaId = esLocalidad ? vm.ProvinciaId : null,
            LocalidadPedida = esLocalidad ? vm.LocalidadPedida!.Trim() : null,
            UsuarioId = User.Identity?.IsAuthenticated == true ? UsuarioId : null
        };
        _db.MensajesContacto.Add(m);
        await _db.SaveChangesAsync();

        await AvisarPorCorreoAsync(m);

        return RedirectToAction(nameof(Index), new { enviado = true });
    }

    /// <summary>Copia por correo a la casilla de Querencia. Si falla, el mensaje igual quedó guardado.</summary>
    private async Task AvisarPorCorreoAsync(MensajeContacto m)
    {
        var destino = new[] { _config["Querencia:EmailContacto"], _config["Correo:Remitente"], _config["Correo:Usuario"] }
            .FirstOrDefault(x => !string.IsNullOrWhiteSpace(x));
        if (destino == null) return;

        string E(string? texto) => WebUtility.HtmlEncode(texto ?? string.Empty);
        var provincia = m.ProvinciaId.HasValue ? await _db.Provincias.Where(p => p.Id == m.ProvinciaId).Select(p => p.Nombre).FirstOrDefaultAsync() : null;
        var html = $"""
            <p><strong>{E(m.Motivo.Nombre())}</strong></p>
            <p>De: {E(m.Nombre)} &lt;{E(m.Email)}&gt;{(m.Telefono != null ? " · " + E(m.Telefono) : "")}</p>
            {(m.LocalidadPedida != null ? $"<p>Localidad pedida: <strong>{E(m.LocalidadPedida)}</strong>, {E(provincia)}</p>" : "")}
            <p style="white-space:pre-line">{E(m.Mensaje)}</p>
            <p><a href="{Request.Scheme}://{Request.Host}{Url.Action("Mensajes", "Admin")}">Ver en Querencia</a></p>
            """;
        try
        {
            await _correo.EnviarAsync(destino, $"Contacto: {m.Motivo.Nombre()} — {m.Nombre}", html, responderA: m.Email);
        }
        catch (Exception ex)
        {
            _log.LogWarning(ex, "No se pudo enviar el aviso del mensaje de contacto {Id}.", m.Id);
        }
    }

    private async Task CargarProvinciasAsync() =>
        ViewBag.Provincias = new SelectList(await _db.Provincias.AsNoTracking().OrderBy(p => p.Nombre).ToListAsync(), "Id", "Nombre");
}
