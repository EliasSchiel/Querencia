namespace Querencia.Helpers;

/// <summary>
/// Fecha y hora de Argentina, sin importar dónde esté el servidor. En el hosting la zona
/// horaria del servidor puede ser otra (UTC, Europa), y DateTime.Now mostraría horas corridas
/// o, cerca de la medianoche, hasta el día equivocado (fechas límite, "hoy", auditoría).
/// </summary>
public static class Hora
{
    private static readonly TimeZoneInfo Argentina = BuscarZona();

    public static DateTime Ahora => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Argentina);

    public static DateTime Hoy => Ahora.Date;

    private static TimeZoneInfo BuscarZona()
    {
        // Nombre IANA (Linux y Windows con .NET 6+) y nombre de Windows, por las dudas.
        foreach (var id in new[] { "America/Argentina/Buenos_Aires", "Argentina Standard Time" })
        {
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); }
            catch (TimeZoneNotFoundException) { }
            catch (InvalidTimeZoneException) { }
        }
        // Argentina no usa horario de verano: UTC−3 fijo.
        return TimeZoneInfo.CreateCustomTimeZone("Argentina", TimeSpan.FromHours(-3), "Argentina", "Argentina");
    }
}
