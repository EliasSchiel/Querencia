using System.ComponentModel.DataAnnotations;
using System.Reflection;
using System.Security.Claims;
using Querencia.Models;
using Querencia.Helpers;

namespace Querencia.Helpers;

public static class Extensiones
{
    public const string FotoPorDefecto = "/img/sin-foto.svg";

    public static string? Id(this ClaimsPrincipal user) => user.FindFirstValue(ClaimTypes.NameIdentifier);

    /// <summary>Texto del atributo [Display(Name)] de un valor de enum.</summary>
    public static string Nombre(this Enum valor) =>
        valor.GetType().GetMember(valor.ToString()).FirstOrDefault()?
            .GetCustomAttribute<DisplayAttribute>()?.GetName() ?? valor.ToString();

    public static string FotoUrl(this Mascota m) =>
        m.Fotos.OrderByDescending(f => f.EsPrincipal).ThenBy(f => f.Id).FirstOrDefault()?.Ruta ?? FotoPorDefecto;

    public static string EdadTexto(this Mascota m) => EdadTexto(m.FechaNacAprox);

    public static string EdadTexto(DateTime nacimiento)
    {
        var hoy = Hora.Hoy;
        var meses = (hoy.Year - nacimiento.Year) * 12 + hoy.Month - nacimiento.Month;
        if (hoy.Day < nacimiento.Day) meses--;
        if (meses < 1) return "Menos de un mes";
        if (meses < 12) return meses == 1 ? "1 mes" : $"{meses} meses";
        var anios = meses / 12;
        return anios == 1 ? "1 año" : $"{anios} años";
    }

    public static string Articulo(this Mascota m) => m.Sexo == Sexo.Hembra ? "a" : "o";

    public static string CssClase(this EstadoPublicacion e) => e switch
    {
        EstadoPublicacion.Pendiente => "estado estado-espera",
        EstadoPublicacion.Publicada => "estado estado-ok",
        EstadoPublicacion.EnProceso => "estado estado-proceso",
        EstadoPublicacion.Adoptada => "estado estado-hogar",
        EstadoPublicacion.Rechazada => "estado estado-alerta",
        EstadoPublicacion.EnTransito => "estado estado-proceso",
        EstadoPublicacion.Finalizada => "estado estado-hogar",
        _ => "estado estado-neutro"
    };

    public static string CssClase(this EstadoAsociacion e) => e switch
    {
        EstadoAsociacion.Verificada => "estado estado-ok",
        EstadoAsociacion.Pendiente => "estado estado-espera",
        _ => "estado estado-alerta"
    };

    /// <summary>Clase de la etiqueta de tipo; las adopciones comunes no llevan etiqueta.</summary>
    public static string CssClase(this TipoPublicacion t) => t switch
    {
        TipoPublicacion.PrimerHogar => "tipo tipo-primer-hogar",
        TipoPublicacion.Transito => "tipo tipo-transito",
        TipoPublicacion.PedidoAyuda => "tipo tipo-ayuda",
        _ => "tipo"
    };

    /// <summary>Texto del botón principal de la ficha según lo que busca la publicación.</summary>
    public static string LlamadoAccion(this Publicacion p, string nombre) => p.Tipo switch
    {
        TipoPublicacion.Transito => $"Quiero ser tránsito de {nombre}",
        TipoPublicacion.PrimerHogar => $"Quiero darle hogar a {nombre}",
        _ => $"Quiero adoptar a {nombre}"
    };

    public static string Pesos(this int monto) =>
        "$ " + monto.ToString("N0", System.Globalization.CultureInfo.GetCultureInfo("es-AR"));

    public static string Lugar(this Localidad? l) =>
        l == null ? string.Empty : l.Provincia == null ? l.Nombre : $"{l.Nombre}, {l.Provincia.Nombre}";

    /// <summary>Publicación hecha por una asociación verificada (para mostrar la insignia).</summary>
    public static Asociacion? AsociacionVerificada(this Mascota m) =>
        m.Duenio?.Asociacion is { Estado: EstadoAsociacion.Verificada } a ? a : null;

    public static string CssClase(this EstadoComprobante e) => e switch
    {
        EstadoComprobante.Aprobado => "estado estado-ok",
        EstadoComprobante.EnRevision => "estado estado-espera",
        _ => "estado estado-alerta"
    };

    public static string CssClase(this EstadoSolicitud e) => e switch
    {
        EstadoSolicitud.Pendiente => "estado estado-espera",
        EstadoSolicitud.Aceptada => "estado estado-ok",
        EstadoSolicitud.NoSeleccionada => "estado estado-neutro",
        _ => "estado estado-neutro"
    };

    public static string NombreEntidad(string entidad) => entidad switch
    {
        "ApplicationUser" => "Usuario",
        "Publicacion" => "Publicación",
        "SolicitudAdopcion" => "Solicitud",
        "Adopcion" => "Adopción",
        "FotoMascota" => "Foto de mascota",
        "Asociacion" => "Asociación",
        "ComprobanteColecta" => "Comprobante de colecta",
        _ => entidad
    };
}
