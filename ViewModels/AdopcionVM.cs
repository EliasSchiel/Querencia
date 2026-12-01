using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Querencia.Models;
using Querencia.Helpers;

namespace Querencia.ViewModels;

public class FiltroPublicacionesVM
{
    public TipoPublicacion? Tipo { get; set; }
    public int? ProvinciaId { get; set; }
    public int? EspecieId { get; set; }
    public Tamanio? Tamanio { get; set; }
    public Sexo? Sexo { get; set; }
    public int? LocalidadId { get; set; }
    public string? Texto { get; set; }
    public int Pagina { get; set; } = 1;

    public int Total { get; set; }
    public int TotalPaginas { get; set; }
    public List<Publicacion> Resultados { get; set; } = new();
    public HashSet<int> Favoritos { get; set; } = new();
}

public class PublicacionCardVM
{
    public Publicacion Publicacion { get; set; } = null!;
    public bool EsFavorito { get; set; }
    public bool PuedeMarcarFavorito { get; set; }
}

public class PublicacionFormVM : IValidatableObject
{
    public int Id { get; set; }
    public int MascotaId { get; set; }
    public string MascotaNombre { get; set; } = string.Empty;
    public string? MotivoRechazo { get; set; }

    /// <summary>true si publica una asociación verificada: puede elegir el tipo y no pasa por revisión.</summary>
    public bool EsAsociacion { get; set; }

    /// <summary>Colectas de la asociación que todavía cuentan para el límite (solo informativo).</summary>
    public int ColectasSinRendir { get; set; }

    [Display(Name = "Qué buscás")]
    public TipoPublicacion Tipo { get; set; } = TipoPublicacion.Adopcion;

    [Required(ErrorMessage = "Elegí la provincia.")]
    [Display(Name = "Provincia")]
    public int? ProvinciaId { get; set; }

    [Required(ErrorMessage = "Elegí dónde está la mascota.")]
    [Display(Name = "Localidad")]
    public int? LocalidadId { get; set; }

    [StringLength(1000, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Para qué se necesita la ayuda")]
    public string? DetalleAyuda { get; set; }

    [Range(1000, 100_000_000, ErrorMessage = "Ingresá un monto entre $ 1.000 y $ 100.000.000.")]
    [Display(Name = "Monto que necesitan (en pesos)")]
    public int? MontoObjetivo { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Hasta cuándo (opcional)")]
    public DateTime? FechaLimite { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Tipo != TipoPublicacion.PedidoAyuda) yield break;

        if (string.IsNullOrWhiteSpace(DetalleAyuda) || DetalleAyuda.Trim().Length < 30)
            yield return new ValidationResult("Contá para qué es la ayuda (al menos 30 caracteres).", new[] { nameof(DetalleAyuda) });
        if (!MontoObjetivo.HasValue)
            yield return new ValidationResult("Indicá cuánto dinero necesitan.", new[] { nameof(MontoObjetivo) });
        if (FechaLimite.HasValue && FechaLimite.Value.Date < Hora.Hoy)
            yield return new ValidationResult("La fecha no puede ser pasada.", new[] { nameof(FechaLimite) });
    }

    [StringLength(1000, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Qué le pedís a la familia adoptante")]
    public string? Requisitos { get; set; }
}

public class SolicitudFormVM
{
    public int PublicacionId { get; set; }
    [BindNever, ValidateNever]
    public Publicacion? Publicacion { get; set; }

    [Required(ErrorMessage = "Contanos dónde vivís.")]
    [Display(Name = "Vivo en")]
    public TipoVivienda? TipoVivienda { get; set; }

    [Display(Name = "Tengo patio o espacio cerrado")]
    public bool TienePatio { get; set; }

    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Cuánto tiempo podés alojarlo")]
    public string? TiempoTransito { get; set; }

    [Display(Name = "Ya tengo otras mascotas")]
    public bool TieneOtrasMascotas { get; set; }

    [StringLength(500, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Experiencia con mascotas")]
    public string? Experiencia { get; set; }

    [Required(ErrorMessage = "Escribile unas líneas a quien lo/la cuida hoy.")]
    [StringLength(1000, MinimumLength = 30, ErrorMessage = "Escribí entre {2} y {1} caracteres.")]
    [Display(Name = "Mensaje")]
    public string Mensaje { get; set; } = string.Empty;
}

public class AdopcionFormVM
{
    public int SolicitudId { get; set; }
    [BindNever, ValidateNever]
    public SolicitudAdopcion? Solicitud { get; set; }

    [Required(ErrorMessage = "Indicá la fecha de entrega.")]
    [DataType(DataType.Date)]
    [Display(Name = "Fecha de entrega")]
    public DateTime? FechaEntrega { get; set; }

    [Display(Name = "Acta de adopción firmada (PDF, opcional)")]
    public IFormFile? Acta { get; set; }
}

public class SeguimientoFormVM
{
    public int AdopcionId { get; set; }

    [Required(ErrorMessage = "Contá cómo está.")]
    [StringLength(1000, MinimumLength = 10, ErrorMessage = "Escribí entre {2} y {1} caracteres.")]
    [Display(Name = "Novedades")]
    public string Comentario { get; set; } = string.Empty;

    [Display(Name = "Foto (opcional)")]
    public IFormFile? Foto { get; set; }

    [Display(Name = "Compartir esta novedad en «Historias felices»")]
    public bool Publico { get; set; }
}

public class AdopcionDetalleVM
{
    public Adopcion Adopcion { get; set; } = null!;
    public bool EsAdoptante { get; set; }
    public bool EsDador { get; set; }

    /// <summary>Cuándo había visto el seguimiento quien dio la mascota (para marcar las novedades nuevas).</summary>
    public DateTime? NovedadesVistasAntes { get; set; }

    public SeguimientoFormVM NuevoSeguimiento { get; set; } = new();
}

public class HistoriaFelizVM
{
    public int SeguimientoId { get; set; }
    public int AdopcionId { get; set; }
    public string Mascota { get; set; } = string.Empty;
    public string Foto { get; set; } = string.Empty;
    public string Texto { get; set; } = string.Empty;
    public DateTime Fecha { get; set; }
    public DateTime FechaAdopcion { get; set; }
    public string NombreAdoptante { get; set; } = string.Empty;
    public string? Lugar { get; set; }
    public string? Especie { get; set; }

    /// <summary>En la página pública solo se muestra el primer nombre de quien adoptó.</summary>
    public string PrimerNombre => NombreAdoptante.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? "La familia";
}

public class HistoriasVM
{
    public List<HistoriaFelizVM> Historias { get; set; } = new();
    public int Pagina { get; set; } = 1;
    public int TotalPaginas { get; set; } = 1;
    public int Total { get; set; }
}

public class RechazoRequest
{
    public string? Motivo { get; set; }
}

public class ChatRequest
{
    public string? Mensaje { get; set; }
    public List<MensajeChatDto>? Historial { get; set; }
}

public class MensajeChatDto
{
    public string Rol { get; set; } = "usuario";
    public string Texto { get; set; } = string.Empty;
}

public class DescripcionRequest
{
    public string? Nombre { get; set; }
    public int? RazaId { get; set; }
    public Sexo? Sexo { get; set; }
    public Tamanio? Tamanio { get; set; }
    public DateTime? FechaNacAprox { get; set; }
    public bool Castrado { get; set; }
    public bool Vacunado { get; set; }
    public string? Notas { get; set; }
}

public class RecaudadoRequest
{
    public int? Monto { get; set; }
}
