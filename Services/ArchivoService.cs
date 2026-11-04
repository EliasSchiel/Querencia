using SixLabors.ImageSharp;
using SixLabors.ImageSharp.Formats;
using SixLabors.ImageSharp.Formats.Jpeg;
using SixLabors.ImageSharp.Formats.Png;
using SixLabors.ImageSharp.PixelFormats;
using SixLabors.ImageSharp.Processing;

namespace Querencia.Services;

/// <summary>
/// Guarda y borra los archivos que suben los usuarios.
/// - Imágenes públicas (fotos y logos): wwwroot/uploads/{carpeta}. Antes de guardarlas se
///   enderezan según la orientación de la cámara, se achican y se les borran los metadatos
///   (EXIF puede incluir la ubicación GPS de la casa de quien sacó la foto).
/// - Privados (documentación de asociaciones y actas): App_Data/privados/{carpeta}, fuera de
///   wwwroot. Solo se descargan a través de una acción que controla quién los pide.
/// En la base se guarda solo la ruta. Los controladores usan la interfaz, así que para pasar a un
/// almacenamiento en la nube alcanza con otra implementación y cambiar el registro en Program.cs.
/// </summary>
public interface IArchivoService
{
    /// <summary>Devuelve un mensaje de error, o null si el archivo es una imagen válida.</summary>
    string? ValidarImagen(IFormFile? archivo);

    /// <summary>Devuelve un mensaje de error, o null si el archivo es un PDF válido.</summary>
    string? ValidarPdf(IFormFile? archivo);

    /// <summary>Devuelve un mensaje de error, o null si es un PDF o una imagen válida (comprobantes).</summary>
    string? ValidarPdfOImagen(IFormFile? archivo);

    /// <summary>Optimiza la imagen, la guarda en wwwroot/uploads/{carpeta} y devuelve su ruta pública.</summary>
    Task<string> GuardarImagenAsync(IFormFile archivo, string carpeta);

    /// <summary>Guarda el archivo fuera de wwwroot y devuelve su ruta relativa ("actas/abc.pdf").</summary>
    Task<string> GuardarPrivadoAsync(IFormFile archivo, string carpeta);

    /// <summary>Ruta física de un archivo privado, o null si no existe o la ruta no es válida.</summary>
    string? RutaFisicaPrivada(string? ruta);

    /// <summary>Borra un archivo público o privado a partir de la ruta guardada en la base.</summary>
    void Eliminar(string? ruta);
}

public class ArchivoService : IArchivoService
{
    private static readonly string[] ExtensionesImagen = { ".jpg", ".jpeg", ".png", ".webp" };
    private const long MaxImagen = 5 * 1024 * 1024;
    private const long MaxPdf = 10 * 1024 * 1024;

    /// <summary>Lado mayor, en píxeles, con el que se guarda cada tipo de imagen.</summary>
    private static int LadoMaximo(string carpeta) => carpeta switch
    {
        "perfiles" or "asociaciones" => 600,
        _ => 1280
    };

    private readonly string _raizPublica;
    private readonly string _raizPrivada;

    public ArchivoService(IWebHostEnvironment env)
    {
        _raizPublica = Path.GetFullPath(Path.Combine(env.WebRootPath, "uploads"));
        _raizPrivada = Path.GetFullPath(Path.Combine(env.ContentRootPath, "App_Data", "privados"));
    }

    public string? ValidarImagen(IFormFile? archivo)
    {
        if (archivo == null || archivo.Length == 0) return "Elegí una imagen.";
        var ext = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        if (!ExtensionesImagen.Contains(ext)) return "La imagen tiene que ser JPG, PNG o WEBP.";
        if (archivo.Length > MaxImagen) return "La imagen no puede pesar más de 5 MB.";
        if (!EsImagenReal(archivo)) return "El archivo no es una imagen válida.";
        try
        {
            using var s = archivo.OpenReadStream();
            var info = Image.Identify(s);
            if ((long)info.Width * info.Height > 50_000_000) return "La imagen tiene demasiados píxeles. Probá con una más chica.";
        }
        catch (Exception)
        {
            return "No pudimos leer la imagen. Probá con otra.";
        }
        return null;
    }

    public string? ValidarPdf(IFormFile? archivo)
    {
        if (archivo == null || archivo.Length == 0) return "Elegí un archivo PDF.";
        if (Path.GetExtension(archivo.FileName).ToLowerInvariant() != ".pdf") return "El archivo tiene que ser un PDF.";
        if (archivo.Length > MaxPdf) return "El PDF no puede pesar más de 10 MB.";
        if (!Empieza(archivo, "%PDF"u8)) return "El archivo no es un PDF válido.";
        return null;
    }

    public string? ValidarPdfOImagen(IFormFile? archivo)
    {
        if (archivo == null || archivo.Length == 0) return "Elegí el archivo del comprobante.";
        return Path.GetExtension(archivo.FileName).ToLowerInvariant() == ".pdf"
            ? ValidarPdf(archivo)
            : ValidarImagen(archivo) is not null ? "El comprobante tiene que ser un PDF o una foto (JPG, PNG o WEBP)." : null;
    }

    public async Task<string> GuardarImagenAsync(IFormFile archivo, string carpeta)
    {
        var lado = LadoMaximo(carpeta);
        await using var entrada = archivo.OpenReadStream();

        // TargetSize decodifica directamente en tamaño reducido: usa mucha menos memoria
        // que abrir una foto de 12 MP completa (importante en un hosting compartido).
        using var imagen = await Image.LoadAsync<Rgba32>(new DecoderOptions { TargetSize = new Size(lado, lado) }, entrada);
        imagen.Mutate(x => x.AutoOrient());
        if (imagen.Width > lado || imagen.Height > lado)
            imagen.Mutate(x => x.Resize(new ResizeOptions { Mode = ResizeMode.Max, Size = new Size(lado, lado) }));

        imagen.Metadata.ExifProfile = null;
        imagen.Metadata.IptcProfile = null;
        imagen.Metadata.XmpProfile = null;

        // Las fotos van a JPEG (livianas y compatibles con las vistas previas de WhatsApp y Facebook).
        // Los PNG con transparencia (logos) se mantienen en PNG para no perder el fondo transparente.
        var transparente = TieneTransparencia(imagen);
        var ext = transparente ? ".png" : ".jpg";
        IImageEncoder codificador = transparente
            ? new PngEncoder { CompressionLevel = PngCompressionLevel.BestCompression }
            : new JpegEncoder { Quality = 80 };

        var directorio = Path.Combine(_raizPublica, carpeta);
        Directory.CreateDirectory(directorio);
        var nombre = $"{Guid.NewGuid():N}{ext}";
        await imagen.SaveAsync(Path.Combine(directorio, nombre), codificador);
        return $"/uploads/{carpeta}/{nombre}";
    }

    public Task<string> GuardarPrivadoAsync(IFormFile archivo, string carpeta) =>
        GuardarEnAsync(archivo, _raizPrivada, carpeta, nombre => $"{carpeta}/{nombre}");

    public string? RutaFisicaPrivada(string? ruta)
    {
        var fisica = ResolverRuta(ruta);
        return fisica != null && File.Exists(fisica) ? fisica : null;
    }

    public void Eliminar(string? ruta)
    {
        var fisica = ResolverRuta(ruta);
        if (fisica != null && File.Exists(fisica)) File.Delete(fisica);
    }

    // ------------------------------------------------------------------

    private static async Task<string> GuardarEnAsync(IFormFile archivo, string raiz, string carpeta, Func<string, string> ruta)
    {
        var ext = Path.GetExtension(archivo.FileName).ToLowerInvariant();
        var directorio = Path.Combine(raiz, carpeta);
        Directory.CreateDirectory(directorio);

        // Nombre propio (GUID): evita choques y que alguien pise o adivine archivos ajenos.
        var nombre = $"{Guid.NewGuid():N}{ext}";
        await using var destino = new FileStream(Path.Combine(directorio, nombre), FileMode.CreateNew);
        await archivo.CopyToAsync(destino);

        return ruta(nombre);
    }

    /// <summary>
    /// Convierte la ruta guardada en la base en una ruta física, y descarta cualquier ruta que
    /// intente salir de las carpetas de archivos (por ejemplo con "..").
    /// Las rutas que empiezan con /uploads/ son públicas (y los PDF que se subieron antes de
    /// separar los privados); el resto son privadas.
    /// </summary>
    private string? ResolverRuta(string? ruta)
    {
        if (string.IsNullOrWhiteSpace(ruta)) return null;

        string raiz, fisica;
        if (ruta.StartsWith("/uploads/"))
        {
            raiz = _raizPublica;
            fisica = Path.GetFullPath(Path.Combine(_raizPublica, ruta["/uploads/".Length..]));
        }
        else
        {
            raiz = _raizPrivada;
            fisica = Path.GetFullPath(Path.Combine(_raizPrivada, ruta));
        }
        return fisica.StartsWith(raiz + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) ? fisica : null;
    }

    private static bool TieneTransparencia(Image<Rgba32> imagen)
    {
        var hay = false;
        imagen.ProcessPixelRows(filas =>
        {
            for (var y = 0; y < filas.Height && !hay; y++)
            {
                foreach (ref var px in filas.GetRowSpan(y))
                {
                    if (px.A < 250) { hay = true; break; }
                }
            }
        });
        return hay;
    }

    /// <summary>Revisa los primeros bytes: un archivo renombrado a .jpg no pasa.</summary>
    private static bool EsImagenReal(IFormFile archivo)
    {
        Span<byte> b = stackalloc byte[12];
        var leidos = Leer(archivo, b);
        if (leidos < 12) return false;
        return (b[0] == 0xFF && b[1] == 0xD8 && b[2] == 0xFF)                                   // JPG
            || b[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }) // PNG
            || (b[..4].SequenceEqual("RIFF"u8) && b[8..12].SequenceEqual("WEBP"u8));            // WEBP
    }

    private static bool Empieza(IFormFile archivo, ReadOnlySpan<byte> firma)
    {
        Span<byte> b = stackalloc byte[firma.Length];
        return Leer(archivo, b) == firma.Length && b.SequenceEqual(firma);
    }

    private static int Leer(IFormFile archivo, Span<byte> destino)
    {
        using var s = archivo.OpenReadStream();
        var total = 0;
        while (total < destino.Length)
        {
            var n = s.Read(destino[total..]);
            if (n == 0) break;
            total += n;
        }
        return total;
    }
}
