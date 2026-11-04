using Microsoft.AspNetCore.Mvc;
using Microsoft.Net.Http.Headers;
using Querencia.Helpers;

namespace Querencia.Controllers;

public abstract class BaseController : Controller
{
    protected string UsuarioId => User.Id() ?? string.Empty;

    protected JsonResult JsonOk(string mensaje, object? extra = null) =>
        Json(new { ok = true, mensaje, extra });

    protected JsonResult JsonError(string mensaje) =>
        Json(new { ok = false, mensaje });

    /// <summary>Devuelve un PDF privado para verlo en el navegador (no fuerza la descarga).</summary>
    protected IActionResult PdfEnLinea(string rutaFisica, string nombre)
    {
        var disposicion = new ContentDispositionHeaderValue("inline");
        disposicion.SetHttpFileName(nombre);
        Response.Headers.ContentDisposition = disposicion.ToString();
        Response.Headers.CacheControl = "private, no-store";
        return PhysicalFile(rutaFisica, "application/pdf");
    }

    /// <summary>Mensaje que el layout muestra como aviso (SweetAlert) en la siguiente página.</summary>
    protected void Avisar(string mensaje, string tipo = "success")
    {
        TempData["Aviso"] = mensaje;
        TempData["AvisoTipo"] = tipo;
    }
}
