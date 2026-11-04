using System.ComponentModel.DataAnnotations;

namespace Querencia.Models;

/// <summary>
/// Perfil de una asociación protectora. Está ligado 1:1 a la cuenta (ApplicationUser)
/// que la administra. Hasta que un administrador la verifica no puede publicar.
/// Querencia no maneja dinero: solo muestra los datos de donación que carga la asociación.
/// </summary>
public class Asociacion : EntidadAuditable
{
    [MaxLength(450)]
    public string UsuarioId { get; set; } = string.Empty;
    public ApplicationUser? Usuario { get; set; }

    [MaxLength(120)]
    public string Nombre { get; set; } = string.Empty;

    /// <summary>Persona que administra la cuenta (la ve solo el administrador).</summary>
    [MaxLength(100)]
    public string Responsable { get; set; } = string.Empty;

    /// <summary>Solo dígitos (11).</summary>
    [MaxLength(11)]
    public string Cuit { get; set; } = string.Empty;

    [MaxLength(1500)]
    public string Descripcion { get; set; } = string.Empty;

    public int LocalidadId { get; set; }
    public Localidad? Localidad { get; set; }

    [MaxLength(30)]
    public string Telefono { get; set; } = string.Empty;

    [MaxLength(256)]
    public string EmailContacto { get; set; } = string.Empty;

    [MaxLength(300)]
    public string? SitioWeb { get; set; }

    [MaxLength(60)]
    public string? Instagram { get; set; }

    [MaxLength(300)]
    public string? LogoRuta { get; set; }

    /// <summary>Estatuto, personería jurídica o constancia de CUIT, en PDF.</summary>
    [MaxLength(300)]
    public string? DocumentacionRuta { get; set; }

    // ---- Verificación
    public EstadoAsociacion Estado { get; set; } = EstadoAsociacion.Pendiente;

    [MaxLength(500)]
    public string? MotivoRechazo { get; set; }

    [MaxLength(450)]
    public string? VerificadaPorId { get; set; }
    public ApplicationUser? VerificadaPor { get; set; }
    public DateTime? FechaVerificacion { get; set; }

    // ---- Datos para donar (los muestra Querencia; el dinero va directo a la asociación)
    [MaxLength(20)]
    public string? AliasDonacion { get; set; }

    [MaxLength(22)]
    public string? CbuCvu { get; set; }

    [MaxLength(80)]
    public string? TitularCuenta { get; set; }

    [MaxLength(300)]
    public string? LinkMercadoPago { get; set; }

    [MaxLength(300)]
    public string? LinkCafecito { get; set; }

    [MaxLength(500)]
    public string? MensajeDonacion { get; set; }

    public bool EstaVerificada => Estado == EstadoAsociacion.Verificada;

    public bool TieneDatosDonacion =>
        !string.IsNullOrWhiteSpace(AliasDonacion) || !string.IsNullOrWhiteSpace(CbuCvu)
        || !string.IsNullOrWhiteSpace(LinkMercadoPago) || !string.IsNullOrWhiteSpace(LinkCafecito);

    public string CuitFormateado => Cuit.Length == 11 ? $"{Cuit[..2]}-{Cuit[2..10]}-{Cuit[10..]}" : Cuit;
}
