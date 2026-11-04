using System.Text.Json;

namespace Querencia.Services;

public record MensajeChat(string Rol, string Texto);

public interface IAsistenteIA
{
    bool Configurado { get; }

    /// <summary>Envía la conversación a la IA y devuelve la respuesta en texto.</summary>
    Task<string> ResponderAsync(string instrucciones, IEnumerable<MensajeChat> historial, string mensaje, CancellationToken ct = default);
}

public class AsistenteNoDisponibleException : Exception
{
    public AsistenteNoDisponibleException(string mensaje, Exception? interna = null) : base(mensaje, interna) { }
}

/// <summary>
/// Cliente mínimo de la API de Google Gemini (generateContent) con HttpClient.
/// La API key se lee de configuración: User Secrets en desarrollo y variable
/// de entorno Gemini__ApiKey en el servidor. Nunca va en appsettings.json.
/// </summary>
public class GeminiService : IAsistenteIA
{
    private readonly HttpClient _http;
    private readonly IConfiguration _config;
    private readonly ILogger<GeminiService> _log;

    public GeminiService(HttpClient http, IConfiguration config, ILogger<GeminiService> log)
    {
        _http = http;
        _config = config;
        _log = log;
    }

    public bool Configurado => !string.IsNullOrWhiteSpace(_config["Gemini:ApiKey"]);

    public async Task<string> ResponderAsync(string instrucciones, IEnumerable<MensajeChat> historial, string mensaje, CancellationToken ct = default)
    {
        if (!Configurado)
            throw new AsistenteNoDisponibleException("El asistente todavía no tiene configurada su clave de API.");

        var modelo = string.IsNullOrWhiteSpace(_config["Gemini:Modelo"]) ? "gemini-3.5-flash-lite" : _config["Gemini:Modelo"]!;

        var contenidos = historial
            .TakeLast(10)
            .Select(m => new Contenido(m.Rol == "usuario" ? "user" : "model", new[] { new Parte(m.Texto) }))
            .ToList();
        contenidos.Add(new Contenido("user", new[] { new Parte(mensaje) }));

        var generacion = new Dictionary<string, object>
        {
            ["temperature"] = 0.6,
            ["maxOutputTokens"] = 2048
        };
        // Los modelos nuevos "piensan" antes de responder y eso consume tokens y tiempo.
        // Para un chat corto alcanza con el nivel más bajo.
        if (modelo.StartsWith("gemini-3"))
            generacion["thinkingConfig"] = new Dictionary<string, object> { ["thinkingLevel"] = "low" };
        else if (modelo.StartsWith("gemini-2.5-flash"))
            generacion["thinkingConfig"] = new Dictionary<string, object> { ["thinkingBudget"] = 0 };

        var cuerpo = new Dictionary<string, object>
        {
            ["systemInstruction"] = new { parts = new[] { new Parte(instrucciones) } },
            ["contents"] = contenidos,
            ["generationConfig"] = generacion
        };

        var url = $"https://generativelanguage.googleapis.com/v1beta/models/{modelo}:generateContent";
        using var request = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = JsonContent.Create(cuerpo)
        };
        request.Headers.Add("x-goog-api-key", _config["Gemini:ApiKey"]);

        HttpResponseMessage respuesta;
        try
        {
            respuesta = await _http.SendAsync(request, ct);
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException)
        {
            throw new AsistenteNoDisponibleException("No pudimos comunicarnos con el asistente. Probá de nuevo en unos segundos.", ex);
        }

        using (respuesta)
        {
            var json = await respuesta.Content.ReadAsStringAsync(ct);
            if (!respuesta.IsSuccessStatusCode)
            {
                _log.LogWarning("Gemini respondió {Codigo}: {Cuerpo}", (int)respuesta.StatusCode, json);
                var codigo = (int)respuesta.StatusCode;
                if (codigo == 404)
                    _log.LogError("El modelo '{Modelo}' no existe o tu clave no tiene acceso. Revisá Gemini:Modelo en appsettings.json.", modelo);
                else if (codigo is 400 or 401 or 403)
                    _log.LogError("Gemini rechazó la clave o el pedido ({Codigo}). Revisá Gemini:ApiKey en User Secrets.", codigo);

                var msg = codigo == 429
                    ? "El asistente recibió muchas consultas seguidas. Esperá un minuto y volvé a preguntar."
                    : "El asistente no está disponible en este momento.";
                throw new AsistenteNoDisponibleException(msg);
            }

            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("candidates", out var candidatos)
                && candidatos.GetArrayLength() > 0
                && candidatos[0].TryGetProperty("content", out var contenido)
                && contenido.TryGetProperty("parts", out var partes))
            {
                var texto = string.Concat(partes.EnumerateArray()
                    .Select(p => p.TryGetProperty("text", out var t) ? t.GetString() : null));
                if (!string.IsNullOrWhiteSpace(texto)) return texto.Trim();
            }

            _log.LogWarning("Gemini devolvió una respuesta sin texto: {Cuerpo}", json);
            throw new AsistenteNoDisponibleException("El asistente no pudo armar una respuesta. Probá reformular la pregunta.");
        }
    }

    private record Parte(string text);
    private record Contenido(string role, Parte[] parts);
}
