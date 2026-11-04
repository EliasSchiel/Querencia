using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Querencia.Models;

namespace Querencia.ViewModels;

public class MascotaFormVM
{
    public int Id { get; set; }

    [Required(ErrorMessage = "¿Cómo se llama?")]
    [StringLength(50, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elegí la especie.")]
    [Display(Name = "Especie")]
    public int? EspecieId { get; set; }

    [Required(ErrorMessage = "Elegí la raza (si no sabés, elegí Mestizo).")]
    [Display(Name = "Raza")]
    public int? RazaId { get; set; }

    [Required(ErrorMessage = "Elegí el sexo.")]
    [Display(Name = "Sexo")]
    public Sexo? Sexo { get; set; }

    [Required(ErrorMessage = "Elegí el tamaño.")]
    [Display(Name = "Tamaño")]
    public Tamanio? Tamanio { get; set; }

    [Required(ErrorMessage = "Indicá una fecha aproximada.")]
    [DataType(DataType.Date)]
    [Display(Name = "Nacimiento aproximado")]
    public DateTime? FechaNacAprox { get; set; }

    [Display(Name = "Está castrado/a")]
    public bool Castrado { get; set; }

    [Display(Name = "Tiene vacunas al día")]
    public bool Vacunado { get; set; }

    [StringLength(1000, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Cómo es")]
    public string? Descripcion { get; set; }

    [Display(Name = "Fotos")]
    public List<IFormFile>? FotosNuevas { get; set; }

    [BindNever, ValidateNever]
    public List<FotoMascota> FotosActuales { get; set; } = new();
}
