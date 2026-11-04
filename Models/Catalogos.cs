using System.ComponentModel.DataAnnotations;

namespace Querencia.Models;

/// <summary>Las 24 jurisdicciones del país, con los nombres oficiales de Georef (datos.gob.ar).</summary>
public class Provincia
{
    public int Id { get; set; }

    [MaxLength(80)]
    public string Nombre { get; set; } = string.Empty;

    public ICollection<Localidad> Localidades { get; set; } = new List<Localidad>();
}

public class Localidad
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingresá el nombre de la localidad.")]
    [StringLength(80, ErrorMessage = "Máximo {1} caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elegí la provincia.")]
    [Display(Name = "Provincia")]
    public int? ProvinciaId { get; set; }
    public Provincia? Provincia { get; set; }

    /// <summary>"Santa Rosa, La Pampa". Requiere haber incluido la provincia.</summary>
    public string NombreCompleto => Provincia == null ? Nombre : $"{Nombre}, {Provincia.Nombre}";
}

public class Especie
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingresá el nombre de la especie.")]
    [StringLength(40, ErrorMessage = "Máximo {1} caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    public ICollection<Raza> Razas { get; set; } = new List<Raza>();
}

public class Raza
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingresá el nombre de la raza.")]
    [StringLength(60, ErrorMessage = "Máximo {1} caracteres.")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elegí la especie.")]
    [Display(Name = "Especie")]
    public int? EspecieId { get; set; }
    public Especie? Especie { get; set; }
}
