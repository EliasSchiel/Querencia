using System.ComponentModel.DataAnnotations;
using Querencia.Helpers;

namespace Querencia.ViewModels;

public class LoginVM
{
    [Required(ErrorMessage = "Ingresá tu correo.")]
    [EmailAddress(ErrorMessage = "Ese correo no tiene un formato válido.")]
    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá tu contraseña.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    [Display(Name = "Mantener la sesión iniciada")]
    public bool Recordarme { get; set; }

    public string? ReturnUrl { get; set; }
}

public class RegistroVM
{
    [Required(ErrorMessage = "Ingresá tu nombre y apellido.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Entre {2} y {1} caracteres.")]
    [Display(Name = "Nombre y apellido")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá tu correo.")]
    [EmailAddress(ErrorMessage = "Ese correo no tiene un formato válido.")]
    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá un teléfono de contacto.")]
    [RegularExpression(@"^[0-9 +()-]{8,20}$", ErrorMessage = "Usá solo números, espacios o guiones (8 a 20 caracteres).")]
    [Display(Name = "Teléfono")]
    public string Telefono { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elegí tu provincia.")]
    [Display(Name = "Provincia")]
    public int? ProvinciaId { get; set; }

    [Required(ErrorMessage = "Elegí tu localidad.")]
    [Display(Name = "Localidad")]
    public int? LocalidadId { get; set; }

    [Required(ErrorMessage = "Ingresá una contraseña.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repetí la contraseña.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    [Display(Name = "Repetir contraseña")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public class PerfilVM
{
    public string Email { get; set; } = string.Empty;
    public string? FotoActual { get; set; }

    [Required(ErrorMessage = "Ingresá tu nombre y apellido.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Entre {2} y {1} caracteres.")]
    [Display(Name = "Nombre y apellido")]
    public string NombreCompleto { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá un teléfono de contacto.")]
    [RegularExpression(@"^[0-9 +()-]{8,20}$", ErrorMessage = "Usá solo números, espacios o guiones (8 a 20 caracteres).")]
    [Display(Name = "Teléfono")]
    public string Telefono { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elegí tu provincia.")]
    [Display(Name = "Provincia")]
    public int? ProvinciaId { get; set; }

    [Required(ErrorMessage = "Elegí tu localidad.")]
    [Display(Name = "Localidad")]
    public int? LocalidadId { get; set; }

    [Display(Name = "Foto de perfil")]
    public IFormFile? Foto { get; set; }
}

/// <summary>Alta de una asociación: crea la cuenta y el perfil, que queda en verificación.</summary>
public class RegistroAsociacionVM
{
    [Required(ErrorMessage = "Ingresá el nombre de la asociación.")]
    [StringLength(120, MinimumLength = 3, ErrorMessage = "Entre {2} y {1} caracteres.")]
    [Display(Name = "Nombre de la asociación")]
    public string Nombre { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá el CUIT.")]
    [RegularExpression(@"^\d{2}-?\d{8}-?\d$", ErrorMessage = "Escribilo así: 30-12345678-9.")]
    [Cuit]
    [Display(Name = "CUIT")]
    public string Cuit { get; set; } = string.Empty;

    [Required(ErrorMessage = "Contá brevemente qué hacen.")]
    [StringLength(1500, MinimumLength = 40, ErrorMessage = "Escribí entre {2} y {1} caracteres.")]
    [Display(Name = "Qué hacen")]
    public string Descripcion { get; set; } = string.Empty;

    [Required(ErrorMessage = "Elegí la provincia.")]
    [Display(Name = "Provincia")]
    public int? ProvinciaId { get; set; }

    [Required(ErrorMessage = "Elegí la localidad.")]
    [Display(Name = "Localidad")]
    public int? LocalidadId { get; set; }

    [Required(ErrorMessage = "Ingresá un teléfono de contacto.")]
    [RegularExpression(@"^[0-9 +()-]{8,20}$", ErrorMessage = "Usá solo números, espacios o guiones (8 a 20 caracteres).")]
    [Display(Name = "Teléfono")]
    public string Telefono { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá el nombre de quien administra la cuenta.")]
    [StringLength(100, MinimumLength = 3, ErrorMessage = "Entre {2} y {1} caracteres.")]
    [Display(Name = "Persona responsable de la cuenta")]
    public string Responsable { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá un correo.")]
    [EmailAddress(ErrorMessage = "Ese correo no tiene un formato válido.")]
    [Display(Name = "Correo (para ingresar y para contacto)")]
    public string Email { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá una contraseña.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repetí la contraseña.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    [Display(Name = "Repetir contraseña")]
    public string ConfirmarPassword { get; set; } = string.Empty;

    [Display(Name = "Documentación (PDF)")]
    public IFormFile? Documentacion { get; set; }
}

public class OlvideContrasenaVM
{
    [Required(ErrorMessage = "Ingresá tu correo.")]
    [EmailAddress(ErrorMessage = "Ese correo no tiene un formato válido.")]
    [Display(Name = "Correo")]
    public string Email { get; set; } = string.Empty;
}

public class RestablecerContrasenaVM
{
    [Required]
    public string UsuarioId { get; set; } = string.Empty;

    [Required]
    public string Codigo { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá una contraseña.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Nueva contraseña")]
    public string Password { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repetí la contraseña.")]
    [DataType(DataType.Password)]
    [Compare(nameof(Password), ErrorMessage = "Las contraseñas no coinciden.")]
    [Display(Name = "Repetir contraseña")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}

public class EliminarCuentaVM
{
    [Required(ErrorMessage = "Ingresá tu contraseña para confirmar.")]
    [DataType(DataType.Password)]
    [Display(Name = "Tu contraseña")]
    public string Password { get; set; } = string.Empty;
}

public class CambiarContrasenaVM
{
    [Required(ErrorMessage = "Ingresá tu contraseña actual.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña actual")]
    public string PasswordActual { get; set; } = string.Empty;

    [Required(ErrorMessage = "Ingresá la contraseña nueva.")]
    [StringLength(100, MinimumLength = 6, ErrorMessage = "La contraseña debe tener al menos {2} caracteres.")]
    [DataType(DataType.Password)]
    [Display(Name = "Contraseña nueva")]
    public string PasswordNueva { get; set; } = string.Empty;

    [Required(ErrorMessage = "Repetí la contraseña nueva.")]
    [DataType(DataType.Password)]
    [Compare(nameof(PasswordNueva), ErrorMessage = "Las contraseñas no coinciden.")]
    [Display(Name = "Repetir contraseña nueva")]
    public string ConfirmarPassword { get; set; } = string.Empty;
}
