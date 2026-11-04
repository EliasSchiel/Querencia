using System.ComponentModel.DataAnnotations;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using Microsoft.AspNetCore.Mvc.ModelBinding.Validation;
using Querencia.Models;

namespace Querencia.ViewModels;

/// <summary>Datos que la asociación edita desde "Mi asociación".</summary>
public class AsociacionFormVM
{
    [BindNever, ValidateNever]
    public Asociacion? Actual { get; set; }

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

    [Required(ErrorMessage = "Ingresá un correo de contacto.")]
    [EmailAddress(ErrorMessage = "Ese correo no tiene un formato válido.")]
    [Display(Name = "Correo de contacto")]
    public string EmailContacto { get; set; } = string.Empty;

    [Url(ErrorMessage = "Escribí la dirección completa, con https://.")]
    [StringLength(300)]
    [Display(Name = "Sitio web (opcional)")]
    public string? SitioWeb { get; set; }

    [RegularExpression(@"^@?[A-Za-z0-9._]{1,30}$", ErrorMessage = "Solo el usuario, por ejemplo: @refugio.elcalden")]
    [Display(Name = "Instagram (opcional)")]
    public string? Instagram { get; set; }

    [Display(Name = "Logo (opcional)")]
    public IFormFile? Logo { get; set; }

    [Display(Name = "Documentación (PDF)")]
    public IFormFile? Documentacion { get; set; }

    // ---- Donaciones
    [RegularExpression(@"^[A-Za-z0-9.\-]{6,20}$", ErrorMessage = "El alias tiene entre 6 y 20 caracteres: letras, números, puntos o guiones.")]
    [Display(Name = "Alias")]
    public string? AliasDonacion { get; set; }

    [RegularExpression(@"^\d{22}$", ErrorMessage = "El CBU o CVU tiene 22 números, sin espacios.")]
    [Display(Name = "CBU o CVU")]
    public string? CbuCvu { get; set; }

    [StringLength(80, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Titular de la cuenta")]
    public string? TitularCuenta { get; set; }

    [Url(ErrorMessage = "Pegá el enlace completo, con https://.")]
    [RegularExpression(@"^https://(link\.)?mercadopago\.com(\.ar)?/.+|^https://mpago\.(la|li)/.+",
        ErrorMessage = "Tiene que ser un enlace de Mercado Pago (mpago.la, link.mercadopago.com.ar…).")]
    [Display(Name = "Enlace de Mercado Pago")]
    public string? LinkMercadoPago { get; set; }

    [RegularExpression(@"^https://cafecito\.app/[A-Za-z0-9_.\-]+/?$", ErrorMessage = "Tiene que ser un enlace de cafecito.app.")]
    [Display(Name = "Enlace de Cafecito")]
    public string? LinkCafecito { get; set; }

    [StringLength(500, ErrorMessage = "Máximo {1} caracteres.")]
    [Display(Name = "Mensaje para quien dona (opcional)")]
    public string? MensajeDonacion { get; set; }
}

public class AsociacionesIndexVM
{
    public int? ProvinciaId { get; set; }
    public string? ProvinciaNombre { get; set; }
    public List<Asociacion> Asociaciones { get; set; } = new();
    public Dictionary<int, int> PublicacionesActivas { get; set; } = new();
}

public class AsociacionPerfilVM
{
    public Asociacion Asociacion { get; set; } = null!;
    public List<Publicacion> Publicaciones { get; set; } = new();
}

public class DonarVM
{
    public int? ProvinciaId { get; set; }
    public string? ProvinciaNombre { get; set; }
    public List<Asociacion> Asociaciones { get; set; } = new();
    public List<Publicacion> PedidosDeAyuda { get; set; } = new();
}
