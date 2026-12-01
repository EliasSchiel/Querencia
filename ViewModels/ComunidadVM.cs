using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Querencia.Models;

namespace Querencia.ViewModels;

public class AuspicianteFormVM : IValidatableObject
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Ingresá el nombre del comercio o empresa.")]
    [StringLength(80, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Nombre")]
    public string Nombre { get; set; } = string.Empty;

    [StringLength(120, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Rubro y lugar (opcional)")]
    public string? Descripcion { get; set; }

    [StringLength(300, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Enlace (opcional)")]
    public string? Url { get; set; }

    [Range(0, 999, ErrorMessage = "Ingresá un número entre {1} y {2}.")]
    [Display(Name = "Orden en la banda")]
    public int Orden { get; set; }

    [Display(Name = "Mostrar en el sitio")]
    public bool Activo { get; set; } = true;

    [DataType(DataType.Date)]
    [Display(Name = "Desde (opcional)")]
    public DateTime? Desde { get; set; }

    [DataType(DataType.Date)]
    [Display(Name = "Hasta (opcional)")]
    public DateTime? Hasta { get; set; }

    [Display(Name = "Logo")]
    public IFormFile? Logo { get; set; }

    [BindNever, ValidateNever]
    public string? LogoActual { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (!string.IsNullOrWhiteSpace(Url) && !EsEnlaceValido(Url))
            yield return new ValidationResult("Ingresá un enlace completo que empiece con https:// (por ejemplo, https://instagram.com/comercio).", new[] { nameof(Url) });
        if (Desde.HasValue && Hasta.HasValue && Hasta.Value.Date < Desde.Value.Date)
            yield return new ValidationResult("La fecha de fin no puede ser anterior a la de inicio.", new[] { nameof(Hasta) });
    }

    public static bool EsEnlaceValido(string url) =>
        Uri.TryCreate(url.Trim(), UriKind.Absolute, out var u) && (u.Scheme == Uri.UriSchemeHttps || u.Scheme == Uri.UriSchemeHttp);
}

public class ContactoVM : IValidatableObject
{
    [Required(ErrorMessage = "Elegí el motivo.")]
    [Display(Name = "Motivo")]
    public MotivoContacto? Motivo { get; set; }

    [Required(ErrorMessage = "Ingresá tu nombre.")]
    [StringLength(100, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Nombre (o nombre del comercio)")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá tu correo para poder responderte.")]
    [EmailAddress(ErrorMessage = "Ese correo no parece válido.")]
    [StringLength(256)]
    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;

    [StringLength(30, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Teléfono o WhatsApp (opcional)")]
    public string? Telefono { get; set; }

    [Display(Name = "Provincia")]
    public int? ProvinciaId { get; set; }

    [StringLength(80, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Localidad que falta")]
    public string? LocalidadPedida { get; set; }

    [Required(ErrorMessage = "Escribí tu mensaje.")]
    [StringLength(2000, MinimumLength = 10, ErrorMessage = "Escribí entre {2} y {1} caracteres.")]
    [Display(Name = "Mensaje")]
    public string Mensaje { get; set; } = string.Empty;

    /// <summary>Campo trampa: invisible para las personas; si viene completo, lo llenó un robot.</summary>
    public string? Sitio { get; set; }

    public IEnumerable<ValidationResult> Validate(ValidationContext context)
    {
        if (Motivo != MotivoContacto.Localidad) yield break;
        if (!ProvinciaId.HasValue)
            yield return new ValidationResult("Elegí la provincia.", new[] { nameof(ProvinciaId) });
        if (string.IsNullOrWhiteSpace(LocalidadPedida))
            yield return new ValidationResult("Escribí el nombre de la localidad.", new[] { nameof(LocalidadPedida) });
    }
}

public class MensajesAdminVM
{
    public List<MensajeContacto> Mensajes { get; set; } = new();
    public bool Todos { get; set; }
    public int Pendientes { get; set; }
    /// <summary>Pedidos de localidad que ya existen (para no ofrecer crearlas de nuevo).</summary>
    public HashSet<int> LocalidadYaCargada { get; set; } = new();
}
