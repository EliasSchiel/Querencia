using System.ComponentModel.DataAnnotations;

namespace Querencia.Models;

/// <summary>
/// Rendición de una colecta (pedido de ayuda): la asociación sube la factura o el comprobante
/// de lo que pagó con lo recaudado y un administrador lo corrobora. Una asociación puede tener
/// como máximo <see cref="Publicacion.MaxColectasSinRendir"/> colectas sin comprobante aprobado.
/// El archivo es privado (puede tener datos personales); la descripción y el monto se muestran
/// en la ficha cuando el comprobante está aprobado.
/// </summary>
public class ComprobanteColecta : EntidadAuditable
{
    public int PublicacionId { get; set; }
    public Publicacion? Publicacion { get; set; }

    [MaxLength(300)]
    public string ArchivoRuta { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Descripcion { get; set; } = string.Empty;

    /// <summary>Lo que se pagó con lo recaudado, en pesos enteros.</summary>
    public int MontoRendido { get; set; }

    public EstadoComprobante Estado { get; set; } = EstadoComprobante.EnRevision;

    [MaxLength(500)]
    public string? MotivoRechazo { get; set; }

    [MaxLength(450)]
    public string? RevisadoPorId { get; set; }
    public ApplicationUser? RevisadoPor { get; set; }
    public DateTime? FechaRevision { get; set; }
}

/// <summary>Aviso de un usuario sobre una publicación que no cumple las reglas.</summary>
public class Denuncia : EntidadAuditable
{
    public int PublicacionId { get; set; }
    public Publicacion? Publicacion { get; set; }

    [MaxLength(450)]
    public string DenuncianteId { get; set; } = string.Empty;
    public ApplicationUser? Denunciante { get; set; }

    public MotivoDenuncia Motivo { get; set; }

    [MaxLength(1000)]
    public string? Detalle { get; set; }

    public EstadoDenuncia Estado { get; set; } = EstadoDenuncia.Pendiente;

    [MaxLength(450)]
    public string? RevisadaPorId { get; set; }
    public ApplicationUser? RevisadaPor { get; set; }
    public DateTime? FechaRevision { get; set; }
}

/// <summary>
/// Errores no controlados de producción (en el servidor no se ve la consola).
/// No hereda de EntidadAuditable ni se audita: es un registro técnico.
/// </summary>
public class RegistroError
{
    public int Id { get; set; }
    public DateTime Fecha { get; set; }

    [MaxLength(10)]
    public string Metodo { get; set; } = string.Empty;

    [MaxLength(500)]
    public string Ruta { get; set; } = string.Empty;

    [MaxLength(450)]
    public string? UsuarioId { get; set; }

    [MaxLength(200)]
    public string Tipo { get; set; } = string.Empty;

    [MaxLength(1000)]
    public string Mensaje { get; set; } = string.Empty;

    /// <summary>Pila de llamadas completa (nvarchar(max)).</summary>
    public string? Detalle { get; set; }

    [MaxLength(100)]
    public string? TraceId { get; set; }
}
