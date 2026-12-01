using System.ComponentModel.DataAnnotations;
using Querencia.Helpers;

namespace Querencia.Models;

/// <summary>
/// El aviso de adopción. Se separa de la mascota para que un animal pueda
/// publicarse, retirarse y volver a publicarse sin perder su historial.
/// </summary>
public class Publicacion : EntidadAuditable
{
    public int MascotaId { get; set; }
    public Mascota? Mascota { get; set; }

    public int LocalidadId { get; set; }
    public Localidad? Localidad { get; set; }

    public TipoPublicacion Tipo { get; set; } = TipoPublicacion.Adopcion;

    public EstadoPublicacion Estado { get; set; } = EstadoPublicacion.Pendiente;

    [MaxLength(1000)]
    public string? Requisitos { get; set; }

    // ---- Solo para pedidos de ayuda (montos en pesos enteros)
    [MaxLength(1000)]
    public string? DetalleAyuda { get; set; }
    public int? MontoObjetivo { get; set; }
    public int? MontoRecaudado { get; set; }
    public DateTime? FechaLimite { get; set; }

    public DateTime? FechaPublicacion { get; set; }

    [MaxLength(450)]
    public string? RevisadoPorId { get; set; }
    public ApplicationUser? RevisadoPor { get; set; }
    public DateTime? FechaRevision { get; set; }

    [MaxLength(500)]
    public string? MotivoRechazo { get; set; }

    public ICollection<SolicitudAdopcion> Solicitudes { get; set; } = new List<SolicitudAdopcion>();
    public ICollection<Favorito> Favoritos { get; set; } = new List<Favorito>();
    public ICollection<Denuncia> Denuncias { get; set; } = new List<Denuncia>();

    /// <summary>Solo pedidos de ayuda: la rendición con el comprobante de lo pagado.</summary>
    public ComprobanteColecta? Comprobante { get; set; }

    /// <summary>Colectas abiertas o cerradas sin comprobante aprobado que puede tener una asociación a la vez.</summary>
    public const int MaxColectasSinRendir = 3;

    public static readonly EstadoPublicacion[] EstadosActivos =
        { EstadoPublicacion.Pendiente, EstadoPublicacion.Publicada, EstadoPublicacion.EnProceso };

    /// <summary>Los pedidos de ayuda reciben donaciones, no solicitudes.</summary>
    public bool RecibeSolicitudes => Tipo != TipoPublicacion.PedidoAyuda;

    /// <summary>
    /// Pedido de ayuda que todavía cuenta para el límite de colectas: está abierto, o se cerró
    /// habiendo recaudado algo y su comprobante no fue aprobado. Debe poder traducirse a SQL
    /// (se usa dentro de consultas), por eso es una expresión y no una propiedad calculada.
    /// </summary>
    public static readonly System.Linq.Expressions.Expression<Func<Publicacion, bool>> ColectaSinRendir = p =>
        p.Tipo == TipoPublicacion.PedidoAyuda &&
        (p.Estado == EstadoPublicacion.Pendiente || p.Estado == EstadoPublicacion.Publicada ||
         ((p.Estado == EstadoPublicacion.Finalizada || p.Estado == EstadoPublicacion.Retirada) && p.MontoRecaudado > 0)) &&
        (p.Comprobante == null || p.Comprobante.Estado != EstadoComprobante.Aprobado);

    /// <summary>La colecta terminó y corresponde presentar (o corregir) el comprobante.</summary>
    public bool DebeRendir => Tipo == TipoPublicacion.PedidoAyuda
        && (Estado == EstadoPublicacion.Finalizada || (Estado == EstadoPublicacion.Retirada && MontoRecaudado > 0))
        && Comprobante?.Estado != EstadoComprobante.Aprobado;

    public int PorcentajeRecaudado => MontoObjetivo is > 0
        ? Math.Min(100, (int)Math.Round(100.0 * (MontoRecaudado ?? 0) / MontoObjetivo.Value))
        : 0;
}

public class SolicitudAdopcion : EntidadAuditable
{
    public int PublicacionId { get; set; }
    public Publicacion? Publicacion { get; set; }

    [MaxLength(450)]
    public string SolicitanteId { get; set; } = string.Empty;
    public ApplicationUser? Solicitante { get; set; }

    public TipoVivienda TipoVivienda { get; set; }
    public bool TienePatio { get; set; }
    public bool TieneOtrasMascotas { get; set; }

    [MaxLength(500)]
    public string? Experiencia { get; set; }

    [MaxLength(1000)]
    public string Mensaje { get; set; } = string.Empty;

    /// <summary>Solo en publicaciones de tránsito: cuánto tiempo puede alojarlo.</summary>
    [MaxLength(100)]
    public string? TiempoTransito { get; set; }

    public EstadoSolicitud Estado { get; set; } = EstadoSolicitud.Pendiente;

    public Adopcion? Adopcion { get; set; }
}

public class Adopcion : EntidadAuditable
{
    public int SolicitudId { get; set; }
    public SolicitudAdopcion? Solicitud { get; set; }

    public DateTime FechaEntrega { get; set; }

    /// <summary>true si fue un hogar de tránsito y no una adopción definitiva.</summary>
    public bool EsTransito { get; set; }

    [MaxLength(300)]
    public string? ActaPdfRuta { get; set; }

    /// <summary>
    /// Última vez que quien dio la mascota abrió el seguimiento. Las novedades posteriores se
    /// cuentan como «nuevas» en el menú. No se registra en la auditoría (ver ApplicationDbContext).
    /// </summary>
    public DateTime? NovedadesVistasEn { get; set; }

    public ICollection<Seguimiento> Seguimientos { get; set; } = new List<Seguimiento>();

    /// <summary>Días sin novedades a partir de los cuales se le recuerda al adoptante que cuente cómo sigue.</summary>
    public const int DiasPrimerSeguimiento = 7;
    public const int DiasEntreSeguimientos = 30;
}

public class Seguimiento : EntidadAuditable
{
    public int AdopcionId { get; set; }
    public Adopcion? Adopcion { get; set; }

    public DateTime Fecha { get; set; } = Hora.Ahora;

    [MaxLength(1000)]
    public string Comentario { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? FotoRuta { get; set; }

    /// <summary>
    /// Quien adoptó aceptó mostrar esta novedad en «Historias felices» (foto, texto, nombre de la
    /// mascota y su primer nombre). Un administrador puede quitarla.
    /// </summary>
    public bool Publico { get; set; }
}

public class Favorito
{
    [MaxLength(450)]
    public string UsuarioId { get; set; } = string.Empty;
    public ApplicationUser? Usuario { get; set; }

    public int PublicacionId { get; set; }
    public Publicacion? Publicacion { get; set; }

    public DateTime Fecha { get; set; } = Hora.Ahora;
}

public class Auditoria
{
    public int Id { get; set; }

    [MaxLength(450)]
    public string? UsuarioId { get; set; }
    public ApplicationUser? Usuario { get; set; }

    [MaxLength(20)]
    public string Accion { get; set; } = string.Empty;

    [MaxLength(60)]
    public string Entidad { get; set; } = string.Empty;

    [MaxLength(50)]
    public string? EntidadId { get; set; }

    public DateTime Fecha { get; set; }

    [MaxLength(2000)]
    public string? Detalle { get; set; }
}
