using System.ComponentModel.DataAnnotations;

namespace Querencia.Models;

public class Mascota : EntidadAuditable
{
    [MaxLength(50)]
    public string Nombre { get; set; } = string.Empty;

    public Sexo Sexo { get; set; }
    public Tamanio Tamanio { get; set; }

    // Fecha de nacimiento aproximada: con eso la edad se mantiene al día sola
    public DateTime FechaNacAprox { get; set; }

    public bool Castrado { get; set; }
    public bool Vacunado { get; set; }

    [MaxLength(1000)]
    public string? Descripcion { get; set; }

    public int RazaId { get; set; }
    public Raza? Raza { get; set; }

    [MaxLength(450)]
    public string DuenioId { get; set; } = string.Empty;
    public ApplicationUser? Duenio { get; set; }

    public ICollection<FotoMascota> Fotos { get; set; } = new List<FotoMascota>();
    public ICollection<Publicacion> Publicaciones { get; set; } = new List<Publicacion>();
}

public class FotoMascota
{
    public int Id { get; set; }

    public int MascotaId { get; set; }
    public Mascota? Mascota { get; set; }

    [MaxLength(300)]
    public string Ruta { get; set; } = string.Empty;

    public bool EsPrincipal { get; set; }
}
