using System.ComponentModel.DataAnnotations;

namespace Querencia.Models;

/// <summary>
/// Comercio o empresa que auspicia Querencia. Lo carga un administrador y se muestra en la banda
/// de auspiciantes (inicio y listado de mascotas) mientras esté activo y dentro de su vigencia.
/// </summary>
public class Auspiciante : EntidadAuditable
{
    [MaxLength(80)]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Rubro y lugar, por ejemplo «Veterinaria · Santa Rosa».</summary>
    [MaxLength(120)]
    public string? Descripcion { get; set; }

    [MaxLength(300)]
    public string LogoRuta { get; set; } = string.Empty;

    /// <summary>Sitio web, Instagram o WhatsApp del auspiciante (opcional).</summary>
    [MaxLength(300)]
    public string? Url { get; set; }

    /// <summary>Posición en la banda: menor número, más a la izquierda.</summary>
    public int Orden { get; set; }

    public bool Activo { get; set; } = true;

    /// <summary>Vigencia del auspicio (opcional): fuera de estas fechas no se muestra.</summary>
    public DateTime? Desde { get; set; }
    public DateTime? Hasta { get; set; }
}

/// <summary>
/// Mensaje del formulario de contacto: pedidos de auspicio, de nuevas localidades, sugerencias.
/// No hereda de EntidadAuditable ni pasa por la auditoría automática: tiene datos personales de
/// quien escribe y no hace falta copiarlos en el historial.
/// </summary>
public class MensajeContacto
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }

    public MotivoContacto Motivo { get; set; }

    [MaxLength(100)]
    public string Nombre { get; set; } = string.Empty;

    [MaxLength(256)]
    public string Email { get; set; } = string.Empty;

    [MaxLength(30)]
    public string? Telefono { get; set; }

    [MaxLength(2000)]
    public string Mensaje { get; set; } = string.Empty;

    // ---- Solo para pedidos de localidad
    public int? ProvinciaId { get; set; }
    public Provincia? Provincia { get; set; }

    [MaxLength(80)]
    public string? LocalidadPedida { get; set; }

    /// <summary>Si escribió con la sesión iniciada.</summary>
    [MaxLength(450)]
    public string? UsuarioId { get; set; }
    public ApplicationUser? Usuario { get; set; }

    public bool Atendido { get; set; }

    [MaxLength(450)]
    public string? AtendidoPorId { get; set; }
    public ApplicationUser? AtendidoPor { get; set; }
    public DateTime? FechaAtencion { get; set; }
}
