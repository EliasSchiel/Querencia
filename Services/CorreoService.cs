using System.Net;
using System.Net.Mail;

namespace Querencia.Services;

public interface ICorreoService
{
    /// <summary>True si hay un servidor SMTP configurado (sección "Correo").</summary>
    bool Configurado { get; }

    /// <param name="responderA">Si se indica, «Responder» en el correo va a esa dirección (por ejemplo, a quien escribió por el formulario de contacto).</param>
    Task EnviarAsync(string para, string asunto, string html, string? responderA = null);
}

/// <summary>
/// Envía correos por SMTP. En MonsterASP (plan gratuito) se usa Gmail:
/// smtp.gmail.com, puerto 587, SSL, y una contraseña de aplicación de Google.
/// Sin configuración no envía nada: deja el contenido en el log, que alcanza para desarrollo.
/// </summary>
public class CorreoService : ICorreoService
{
    private readonly IConfiguration _config;
    private readonly ILogger<CorreoService> _log;

    public CorreoService(IConfiguration config, ILogger<CorreoService> log)
    {
        _config = config;
        _log = log;
    }

    public bool Configurado =>
        !string.IsNullOrWhiteSpace(_config["Correo:Servidor"]) &&
        !string.IsNullOrWhiteSpace(_config["Correo:Usuario"]) &&
        !string.IsNullOrWhiteSpace(_config["Correo:Password"]);

    public async Task EnviarAsync(string para, string asunto, string html, string? responderA = null)
    {
        if (!Configurado)
        {
            _log.LogWarning("Correo sin configurar. No se envió «{Asunto}» a {Para}. Contenido:\n{Html}", asunto, para, html);
            return;
        }

        var usuario = _config["Correo:Usuario"]!;
        var remitente = string.IsNullOrWhiteSpace(_config["Correo:Remitente"]) ? usuario : _config["Correo:Remitente"]!;

        using var mensaje = new MailMessage
        {
            From = new MailAddress(remitente, _config["Correo:NombreRemitente"] ?? "Querencia"),
            Subject = asunto,
            Body = html,
            IsBodyHtml = true
        };
        mensaje.To.Add(para);
        if (!string.IsNullOrWhiteSpace(responderA)) mensaje.ReplyToList.Add(responderA);

        using var smtp = new SmtpClient(_config["Correo:Servidor"], _config.GetValue("Correo:Puerto", 587))
        {
            EnableSsl = true,
            DeliveryMethod = SmtpDeliveryMethod.Network,
            UseDefaultCredentials = false,
            Credentials = new NetworkCredential(usuario, _config["Correo:Password"]),
            Timeout = 15000
        };
        await smtp.SendMailAsync(mensaje);
    }
}
