using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Helpers;
using Querencia.Models;

namespace Querencia.Services;

/// <summary>Lo que el menú «Mi cuenta» le marca a cada persona como pendiente.</summary>
public record AvisosCuenta(int SeguimientosPendientes, int NovedadesNuevas)
{
    public int Total => SeguimientosPendientes + NovedadesNuevas;
}

public interface IAvisosService
{
    Task<AvisosCuenta> ContarAsync(string usuarioId);
}

/// <summary>
/// Cuenta los avisos del seguimiento post-adopción:
/// - A quien adoptó: adopciones (no tránsitos) del último año sin novedades recientes
///   (la primera a los 7 días de la entrega, después cada 30 días).
/// - A quien dio la mascota: novedades que compartió la familia y todavía no vio.
/// Se calcula una vez por página (lo usa el layout), así que son dos consultas simples.
/// </summary>
public class AvisosService : IAvisosService
{
    private readonly ApplicationDbContext _db;

    public AvisosService(ApplicationDbContext db) => _db = db;

    public async Task<AvisosCuenta> ContarAsync(string usuarioId)
    {
        var hoy = Hora.Hoy;
        var haceUnAnio = hoy.AddYears(-1);
        var limitePrimero = hoy.AddDays(-Adopcion.DiasPrimerSeguimiento);
        var limiteSiguientes = hoy.AddDays(-Adopcion.DiasEntreSeguimientos);

        var pendientes = await _db.Adopciones
            .Where(a => a.Solicitud!.SolicitanteId == usuarioId && !a.EsTransito && a.FechaEntrega >= haceUnAnio)
            .Where(a => (!a.Seguimientos.Any() && a.FechaEntrega <= limitePrimero)
                     || (a.Seguimientos.Any() && !a.Seguimientos.Any(s => s.Fecha > limiteSiguientes)))
            .CountAsync();

        var nuevas = await _db.Seguimientos
            .Where(s => s.Adopcion!.Solicitud!.Publicacion!.Mascota!.DuenioId == usuarioId
                        && (s.Adopcion.NovedadesVistasEn == null || s.Fecha > s.Adopcion.NovedadesVistasEn))
            .CountAsync();

        return new AvisosCuenta(pendientes, nuevas);
    }

    /// <summary>true si a esta adopción le corresponde una novedad (misma regla que el conteo).</summary>
    public static bool FaltaNovedad(Adopcion a)
    {
        if (a.EsTransito || a.FechaEntrega < Hora.Hoy.AddYears(-1)) return false;
        return a.Seguimientos.Count > 0
            ? a.Seguimientos.Max(s => s.Fecha) <= Hora.Hoy.AddDays(-Adopcion.DiasEntreSeguimientos)
            : a.FechaEntrega <= Hora.Hoy.AddDays(-Adopcion.DiasPrimerSeguimiento);
    }
}
