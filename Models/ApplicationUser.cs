using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Identity;
using Querencia.Helpers;

namespace Querencia.Models;

public class ApplicationUser : IdentityUser
{
    [MaxLength(100)]
    public string NombreCompleto { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? FotoPerfilRuta { get; set; }

    public int? LocalidadId { get; set; }
    public Localidad? Localidad { get; set; }

    public DateTime FechaAlta { get; set; } = Hora.Ahora;

    public ICollection<Mascota> Mascotas { get; set; } = new List<Mascota>();

    /// <summary>Solo las cuentas con rol Asociacion tienen estos datos.</summary>
    public Asociacion? Asociacion { get; set; }

    /// <summary>true para las cuentas de asociaciones (su NombreCompleto es el nombre de la asociación).</summary>
    public bool EsAsociacion { get; set; }

    public string PrimerNombre => NombreCompleto.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? NombreCompleto;

    /// <summary>Cómo nombrarlo en los mensajes: "María" o "Refugio El Caldén".</summary>
    public string NombreCorto => EsAsociacion ? NombreCompleto : PrimerNombre;
}
