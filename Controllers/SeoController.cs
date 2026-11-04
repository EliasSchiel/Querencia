using System.Text;
using System.Xml;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;

namespace Querencia.Controllers;

/// <summary>
/// robots.txt y sitemap.xml para los buscadores. El sitemap lista las páginas públicas y cada
/// publicación y asociación activa, así Google las encuentra sin tener que recorrer el sitio.
/// </summary>
public class SeoController : Controller
{
    private readonly ApplicationDbContext _db;

    public SeoController(ApplicationDbContext db) => _db = db;

    private string Base => $"{Request.Scheme}://{Request.Host}";

    [Route("robots.txt"), ResponseCache(Duration = 86400)]
    public IActionResult Robots()
    {
        var privadas = new[] { "Admin", "Cuenta", "Mascotas", "Solicitudes", "Adopciones", "Favoritos", "Asistente", "Catalogos", "Ubicacion" };
        var texto = new StringBuilder("User-agent: *\n");
        foreach (var p in privadas) texto.Append($"Disallow: /{p}/\n");
        texto.Append("Disallow: /Publicaciones/Mias\nDisallow: /Asociaciones/Mia\n");
        texto.Append($"\nSitemap: {Base}/sitemap.xml\n");
        return Content(texto.ToString(), "text/plain", Encoding.UTF8);
    }

    [Route("sitemap.xml"), ResponseCache(Duration = 3600)]
    public async Task<IActionResult> Sitemap()
    {
        var urls = new List<(string Ruta, DateTime? Modificado)>
        {
            ("/", null), ("/Publicaciones", null), ("/Asociaciones", null), ("/Donar", null),
            ("/Home/Nosotros", null), ("/Home/Privacidad", null), ("/Home/Terminos", null)
        };

        var publicaciones = await _db.Publicaciones.AsNoTracking()
            .Where(p => p.Estado == EstadoPublicacion.Publicada)
            .Select(p => new { p.Id, Fecha = p.ModificadoEn ?? p.FechaPublicacion ?? p.CreadoEn })
            .ToListAsync();
        urls.AddRange(publicaciones.Select(p => ($"/Publicaciones/Detalle/{p.Id}", (DateTime?)p.Fecha)));

        var asociaciones = await _db.Asociaciones.AsNoTracking()
            .Where(a => a.Estado == EstadoAsociacion.Verificada)
            .Select(a => new { a.Id, Fecha = a.ModificadoEn ?? a.CreadoEn })
            .ToListAsync();
        urls.AddRange(asociaciones.Select(a => ($"/Asociaciones/Perfil/{a.Id}", (DateTime?)a.Fecha)));

        var sb = new StringBuilder();
        using (var xml = XmlWriter.Create(sb, new XmlWriterSettings { Indent = true, Encoding = Encoding.UTF8 }))
        {
            xml.WriteStartElement("urlset", "http://www.sitemaps.org/schemas/sitemap/0.9");
            foreach (var (ruta, fecha) in urls)
            {
                xml.WriteStartElement("url");
                xml.WriteElementString("loc", Base + ruta);
                if (fecha.HasValue) xml.WriteElementString("lastmod", fecha.Value.ToString("yyyy-MM-dd"));
                xml.WriteEndElement();
            }
            xml.WriteEndElement();
        }
        // StringBuilder escribe la cabecera como utf-16: se corrige para que coincida con la respuesta.
        return Content(sb.ToString().Replace("encoding=\"utf-16\"", "encoding=\"utf-8\""), "application/xml", Encoding.UTF8);
    }
}
