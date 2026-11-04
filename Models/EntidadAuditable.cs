using System.ComponentModel.DataAnnotations;

namespace Querencia.Models;

/// <summary>
/// Base de las entidades principales. ApplicationDbContext completa estos
/// campos automáticamente en SaveChangesAsync con el usuario logueado.
/// </summary>
public abstract class EntidadAuditable
{
    public int Id { get; set; }

    [MaxLength(450)]
    public string? CreadoPorId { get; set; }
    public DateTime CreadoEn { get; set; }

    [MaxLength(450)]
    public string? ModificadoPorId { get; set; }
    public DateTime? ModificadoEn { get; set; }
}
