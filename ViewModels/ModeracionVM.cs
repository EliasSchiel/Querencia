using System.ComponentModel.DataAnnotations;
using Querencia.Models;

namespace Querencia.ViewModels;

/// <summary>Formulario con el que la asociación rinde una colecta cerrada.</summary>
public class RendicionVM
{
    public int PublicacionId { get; set; }

    [Required(ErrorMessage = "Contá en qué se usó lo recaudado.")]
    [StringLength(1000, MinimumLength = 20, ErrorMessage = "Escribí entre {2} y {1} caracteres.")]
    [Display(Name = "En qué se usó lo recaudado")]
    public string Descripcion { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá el monto del comprobante.")]
    [Range(1, 100_000_000, ErrorMessage = "Ingresá un monto en pesos, sin centavos.")]
    [Display(Name = "Monto del comprobante ($)")]
    public int? MontoRendido { get; set; }

    [Display(Name = "Comprobante (PDF o foto)")]
    public IFormFile? Archivo { get; set; }

    // Para mostrar
    public Publicacion? Publicacion { get; set; }
}

public class DenunciaVM
{
    public int PublicacionId { get; set; }
    public string MascotaNombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elegí un motivo.")]
    [Display(Name = "Motivo")]
    public MotivoDenuncia? Motivo { get; set; }

    [StringLength(1000, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Contanos qué viste (opcional)")]
    public string? Detalle { get; set; }
}

public class DenunciasPublicacionVM
{
    public Publicacion Publicacion { get; set; } = null!;
    public List<Denuncia> Denuncias { get; set; } = new();
}

public class ErroresVM
{
    public List<RegistroError> Errores { get; set; } = new();
    public int Total { get; set; }
}
