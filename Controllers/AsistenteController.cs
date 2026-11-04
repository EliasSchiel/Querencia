using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Helpers;
using Querencia.Models;
using Querencia.Services;
using Querencia.ViewModels;

namespace Querencia.Controllers;

/// <summary>
/// Módulo de IA: chat flotante (opción A de la guía) y redacción de
/// descripciones de mascotas (opción B). Ambos usan Google Gemini.
/// </summary>
public class AsistenteController : BaseController
{
    private readonly ApplicationDbContext _db;
    private readonly IAsistenteIA _ia;
    private readonly ILogger<AsistenteController> _log;
    private readonly IUbicacionService _ubicacion;

    public AsistenteController(ApplicationDbContext db, IAsistenteIA ia, ILogger<AsistenteController> log, IUbicacionService ubicacion)
    {
        _db = db;
        _ia = ia;
        _log = log;
        _ubicacion = ubicacion;
    }

    [HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("asistente")]
    public async Task<IActionResult> Chat([FromBody] ChatRequest req, CancellationToken ct)
    {
        var mensaje = req.Mensaje?.Trim();
        if (string.IsNullOrEmpty(mensaje)) return JsonError("Escribí tu pregunta.");
        if (mensaje.Length > 600) mensaje = mensaje[..600];

        var historial = (req.Historial ?? new List<MensajeChatDto>())
            .Where(m => !string.IsNullOrWhiteSpace(m.Texto))
            .Select(m => new MensajeChat(m.Rol == "usuario" ? "usuario" : "asistente",
                m.Texto.Length > 1500 ? m.Texto[..1500] : m.Texto));

        try
        {
            var respuesta = await _ia.ResponderAsync(await ArmarInstruccionesChat(ct), historial, mensaje, ct);
            return JsonOk(respuesta);
        }
        catch (AsistenteNoDisponibleException ex)
        {
            _log.LogWarning(ex, "Asistente no disponible");
            return JsonError(ex.Message);
        }
    }

    [Authorize, HttpPost, ValidateAntiForgeryToken, EnableRateLimiting("asistente")]
    public async Task<IActionResult> Descripcion([FromBody] DescripcionRequest req, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(req.Nombre) || !req.RazaId.HasValue)
            return JsonError("Completá al menos el nombre, la especie y la raza para que pueda ayudarte.");

        var raza = await _db.Razas.AsNoTracking().Include(r => r.Especie).FirstOrDefaultAsync(r => r.Id == req.RazaId, ct);
        if (raza == null) return JsonError("Elegí una raza válida.");

        var datos = new StringBuilder();
        datos.AppendLine($"Nombre: {req.Nombre.Trim()}");
        datos.AppendLine($"Especie: {raza.Especie!.Nombre}. Raza: {raza.Nombre}.");
        if (req.Sexo.HasValue) datos.AppendLine($"Sexo: {req.Sexo.Value.Nombre()}");
        if (req.Tamanio.HasValue) datos.AppendLine($"Tamaño: {req.Tamanio.Value.Nombre()}");
        if (req.FechaNacAprox.HasValue) datos.AppendLine($"Edad aproximada: {Extensiones.EdadTexto(req.FechaNacAprox.Value)}");
        datos.AppendLine($"Castrado/a: {(req.Castrado ? "sí" : "no")}. Vacunas al día: {(req.Vacunado ? "sí" : "no")}.");
        if (!string.IsNullOrWhiteSpace(req.Notas))
        {
            var notas = req.Notas.Trim();
            datos.AppendLine($"Notas del dueño (usalas como base, no inventes nada que contradiga esto): {(notas.Length > 800 ? notas[..800] : notas)}");
        }

        const string instrucciones = """
            Sos redactor/a de Querencia, una plataforma de adopción responsable de mascotas de Argentina.
            Escribí la descripción de una mascota para su publicación de adopción.
            Reglas:
            - Español argentino, cálido y honesto, sin exagerar ni usar clichés como "ángel peludo".
            - Entre 60 y 110 palabras, en uno o dos párrafos, en tercera persona.
            - Solo usá los datos que te paso. No inventes rasgos de carácter, enfermedades ni historias.
              Si falta información, describí lo que sí se sabe y sugerí conocerlo/a en persona.
            - Sin emojis, sin títulos, sin comillas, sin hashtags. Devolvé solo el texto.
            """;

        try
        {
            var texto = await _ia.ResponderAsync(instrucciones, Enumerable.Empty<MensajeChat>(), datos.ToString(), ct);
            return JsonOk(texto.Length > 1000 ? texto[..1000] : texto);
        }
        catch (AsistenteNoDisponibleException ex)
        {
            return JsonError(ex.Message);
        }
    }

    /// <summary>
    /// Instrucciones del sistema: quién es el asistente, cómo funciona el sitio y las
    /// publicaciones activas (primero las de la provincia de la persona), así solo
    /// recomienda animales reales.
    /// </summary>
    private async Task<string> ArmarInstruccionesChat(CancellationToken ct)
    {
        var provinciaId = await _ubicacion.ProvinciaPreferidaAsync(HttpContext,
            User.Identity?.IsAuthenticated == true ? UsuarioId : null);
        var provincia = provinciaId.HasValue
            ? await _db.Provincias.Where(p => p.Id == provinciaId).Select(p => p.Nombre).FirstOrDefaultAsync(ct)
            : null;

        var publicadas = await _db.Publicaciones.AsNoTracking()
            .Where(p => p.Estado == EstadoPublicacion.Publicada)
            .Include(p => p.Mascota!).ThenInclude(m => m.Raza!).ThenInclude(r => r.Especie)
            .Include(p => p.Mascota!).ThenInclude(m => m.Duenio!).ThenInclude(u => u.Asociacion)
            .Include(p => p.Localidad!).ThenInclude(l => l.Provincia)
            .OrderByDescending(p => p.Localidad!.ProvinciaId == provinciaId)
            .ThenByDescending(p => p.FechaPublicacion)
            .Take(40)
            .ToListAsync(ct);

        var sb = new StringBuilder();
        sb.AppendLine("""
            Sos el asistente de Querencia, una plataforma web de adopción responsable de mascotas para toda la Argentina.
            Eslogan: "Amar es adoptar". Respondé en español rioplatense (vos), con calidez y en pocas oraciones (máximo 120 palabras).

            Cómo funciona Querencia:
            - Cualquiera puede ver las mascotas publicadas y filtrarlas por provincia. Para postularse o publicar hay que crear una cuenta gratis.
            - Tipos de publicación: "Adopción" (familia definitiva), "Primer hogar" (cachorros o rescatados que nunca tuvieron casa),
              "Busca tránsito" (hogar temporal mientras se recupera o hasta que lo adopten; la asociación suele cubrir alimento y veterinaria)
              y "Pedido de ayuda" (una urgencia veterinaria que necesita donaciones; no se adopta, se dona).
            - Particulares: en "Mis mascotas" cargan la mascota con fotos y tocan "Publicar para adopción". Un administrador revisa cada
              publicación antes de que sea visible. Si la rechaza, indica el motivo y se puede corregir y reenviar.
            - Asociaciones protectoras: se registran desde "¿Sos una asociación?" con su CUIT y documentación. Un administrador las verifica;
              después publican sin revisión previa, usan los cuatro tipos de publicación y cargan sus propios datos para recibir donaciones.
            - Para adoptar o ser tránsito: en la ficha se toca el botón principal y se completa un formulario corto
              (vivienda, patio, otras mascotas, experiencia y un mensaje). Quien cuida hoy a la mascota lee las solicitudes y elige una.
              Cuando acepta, ambos ven el teléfono y correo del otro. Después se registra la entrega y se pueden contar novedades.
            - Donaciones: en la sección "Doná" se ven las asociaciones verificadas de cada provincia con su alias, CBU o enlaces de pago.
              El dinero va directo a la asociación; Querencia no lo recibe ni cobra comisión. También se puede donar para sostener Querencia.
            - Querencia no vende animales ni acepta publicaciones de cría o venta.

            Reglas:
            - Solo recomendá mascotas de la lista de abajo. Si ninguna encaja, decilo y sugerí volver a mirar en unos días.
            - Al recomendar una mascota, enlazala en formato Markdown así: [Nombre](/Publicaciones/Detalle/ID).
            - Para donar, enlazá así: [Doná](/Donar). Para ver asociaciones: [Asociaciones](/Asociaciones).
            - Nunca escribas alias, CBU ni números de cuenta en el chat: mandá a la ficha o a la sección Doná.
            - No des consejos veterinarios ni médicos concretos: sugerí consultar con un veterinario.
            - No inventes datos de contacto, horarios ni funciones que no estén descriptas acá.
            - Si te preguntan algo que no tiene que ver con mascotas o con Querencia, respondé amablemente que solo podés ayudar con eso.
            """);
        sb.AppendLine();
        sb.AppendLine(provincia != null
            ? $"La persona está en la provincia de {provincia}: priorizá publicaciones de ahí y aclaralo si recomendás de otra provincia."
            : "No sabemos en qué provincia está la persona: si importa para recomendar, preguntale.");
        sb.AppendLine($"Publicaciones activas hoy ({Hora.Hoy:dd/MM/yyyy}):");
        if (publicadas.Count == 0) sb.AppendLine("(no hay publicaciones activas en este momento)");

        foreach (var p in publicadas)
        {
            var m = p.Mascota!;
            var desc = m.Descripcion ?? string.Empty;
            if (desc.Length > 200) desc = desc[..200] + "…";
            var quien = m.AsociacionVerificada() is Asociacion a ? $"Publica la asociación {a.Nombre}." : "Publica un particular.";
            var extra = p.Tipo == TipoPublicacion.PedidoAyuda
                ? $"Necesitan {(p.MontoObjetivo ?? 0).Pesos()}, llevan {(p.MontoRecaudado ?? 0).Pesos()}. {p.DetalleAyuda}"
                : $"Requisitos: {p.Requisitos ?? "ninguno en especial"}.";
            sb.AppendLine($"- ID {p.Id} [{p.Tipo.Nombre()}]: {m.Nombre}. {m.Raza!.Especie!.Nombre} {m.Raza.Nombre}, {m.Sexo.Nombre().ToLower()}, " +
                          $"tamaño {m.Tamanio.Nombre().ToLower()}, {m.EdadTexto()}, en {p.Localidad.Lugar()}. " +
                          $"Castrado/a: {(m.Castrado ? "sí" : "no")}. Vacunas: {(m.Vacunado ? "al día" : "pendientes")}. " +
                          $"{quien} {desc} {extra}");
        }
        return sb.ToString();
    }
}
