using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Rendering;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;

namespace Querencia.Services;

/// <summary>
/// Provincias y localidades: combos en cascada, validación y detección de la provincia
/// del visitante (por su perfil, por la cookie que guarda su elección o por coordenadas
/// usando la API pública Georef del Estado argentino).
/// </summary>
public interface IUbicacionService
{
    Task<SelectList> ProvinciasAsync(int? seleccionada = null);
    Task<SelectList> LocalidadesAsync(int? provinciaId, int? seleccionada = null);
    Task<int?> ProvinciaDeLocalidadAsync(int? localidadId);
    Task<bool> LocalidadEnProvinciaAsync(int? localidadId, int? provinciaId);

    /// <summary>Provincia "de la persona": la elegida (cookie) o la de su perfil.</summary>
    Task<int?> ProvinciaPreferidaAsync(HttpContext http, string? usuarioId);
    void RecordarProvincia(HttpContext http, int provinciaId);

    /// <summary>Consulta Georef con lat/lon y devuelve el Id de nuestra provincia, si la reconoce.</summary>
    Task<int?> ProvinciaPorCoordenadasAsync(double lat, double lon, CancellationToken ct = default);
}

public class UbicacionService : IUbicacionService
{
    public const string CookieProvincia = "q_provincia";

    private readonly ApplicationDbContext _db;
    private readonly IHttpClientFactory _http;
    private readonly ILogger<UbicacionService> _log;

    public UbicacionService(ApplicationDbContext db, IHttpClientFactory http, ILogger<UbicacionService> log)
    {
        _db = db;
        _http = http;
        _log = log;
    }

    public async Task<SelectList> ProvinciasAsync(int? seleccionada = null) =>
        new SelectList(await _db.Provincias.AsNoTracking().OrderBy(p => p.Nombre).ToListAsync(), "Id", "Nombre", seleccionada);

    public async Task<SelectList> LocalidadesAsync(int? provinciaId, int? seleccionada = null)
    {
        var lista = provinciaId.HasValue
            ? await _db.Localidades.AsNoTracking().Where(l => l.ProvinciaId == provinciaId).OrderBy(l => l.Nombre).ToListAsync()
            : new List<Localidad>();
        return new SelectList(lista, "Id", "Nombre", seleccionada);
    }

    public async Task<int?> ProvinciaDeLocalidadAsync(int? localidadId) =>
        localidadId.HasValue
            ? await _db.Localidades.Where(l => l.Id == localidadId).Select(l => l.ProvinciaId).FirstOrDefaultAsync()
            : null;

    public Task<bool> LocalidadEnProvinciaAsync(int? localidadId, int? provinciaId) =>
        localidadId.HasValue && provinciaId.HasValue
            ? _db.Localidades.AnyAsync(l => l.Id == localidadId && l.ProvinciaId == provinciaId)
            : Task.FromResult(false);

    public async Task<int?> ProvinciaPreferidaAsync(HttpContext http, string? usuarioId)
    {
        if (int.TryParse(http.Request.Cookies[CookieProvincia], out var elegida)
            && await _db.Provincias.AnyAsync(p => p.Id == elegida))
            return elegida;

        if (string.IsNullOrEmpty(usuarioId)) return null;
        return await _db.Users.Where(u => u.Id == usuarioId).Select(u => u.Localidad!.ProvinciaId).FirstOrDefaultAsync();
    }

    public void RecordarProvincia(HttpContext http, int provinciaId) =>
        http.Response.Cookies.Append(CookieProvincia, provinciaId.ToString(CultureInfo.InvariantCulture),
            new CookieOptions { Expires = DateTimeOffset.Now.AddYears(1), IsEssential = true, HttpOnly = true, SameSite = SameSiteMode.Lax });

    public async Task<int?> ProvinciaPorCoordenadasAsync(double lat, double lon, CancellationToken ct = default)
    {
        if (lat is < -56 or > -21 || lon is < -74 or > -53) return null; // fuera de Argentina

        try
        {
            var cliente = _http.CreateClient("georef");
            var url = string.Create(CultureInfo.InvariantCulture, $"ubicacion?lat={lat:0.#####}&lon={lon:0.#####}");
            using var resp = await cliente.GetAsync(url, ct);
            if (!resp.IsSuccessStatusCode) return null;

            using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync(ct));
            var nombre = doc.RootElement.GetProperty("ubicacion").GetProperty("provincia").GetProperty("nombre").GetString();
            if (string.IsNullOrEmpty(nombre)) return null;

            var provincias = await _db.Provincias.AsNoTracking().ToListAsync(ct);
            var buscado = SinTildes(nombre);
            return provincias.FirstOrDefault(p => SinTildes(p.Nombre) == buscado)?.Id
                   ?? provincias.FirstOrDefault(p => buscado.StartsWith(SinTildes(p.Nombre)))?.Id;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or JsonException or KeyNotFoundException or InvalidOperationException)
        {
            _log.LogWarning(ex, "No se pudo consultar Georef");
            return null;
        }
    }

    private static string SinTildes(string texto)
    {
        var normal = texto.Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder(normal.Length);
        foreach (var c in normal)
            if (CharUnicodeInfo.GetUnicodeCategory(c) != UnicodeCategory.NonSpacingMark) sb.Append(c);
        return sb.ToString().ToLowerInvariant().Trim();
    }
}
