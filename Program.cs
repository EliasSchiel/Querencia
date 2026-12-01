using System.Globalization;
using System.Text.Encodings.Web;
using System.Text.Unicode;
using System.Threading.RateLimiting;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Identity;
using Microsoft.AspNetCore.Localization;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using Querencia.Data;
using Querencia.Models;
using Querencia.Services;

var builder = WebApplication.CreateBuilder(args);

var cadena = builder.Configuration.GetConnectionString("DefaultConnection")
    ?? throw new InvalidOperationException("Falta la cadena de conexión 'DefaultConnection'.");

builder.Services.AddHttpContextAccessor();
builder.Services.AddDbContext<ApplicationDbContext>(o => o.UseSqlServer(cadena));

builder.Services
    .AddIdentity<ApplicationUser, IdentityRole>(o =>
    {
        o.Password.RequiredLength = 6;
        o.Password.RequireDigit = true;
        o.Password.RequireLowercase = true;
        o.Password.RequireUppercase = false;
        o.Password.RequireNonAlphanumeric = false;
        o.User.RequireUniqueEmail = true;
        o.Lockout.MaxFailedAccessAttempts = 5;
        o.Lockout.DefaultLockoutTimeSpan = TimeSpan.FromMinutes(10);
    })
    .AddEntityFrameworkStores<ApplicationDbContext>()
    .AddDefaultTokenProviders()
    .AddErrorDescriber<IdentityErrorDescriberEs>();

// Cada minuto se verifica que la sesión siga siendo válida (sello de seguridad). Así, si un
// administrador bloquea a alguien o le cambia el rol, o la persona cambia su contraseña en otro
// dispositivo, las sesiones viejas se cierran enseguida y no a los 30 minutos (valor por defecto).
builder.Services.Configure<SecurityStampValidatorOptions>(o => o.ValidationInterval = TimeSpan.FromMinutes(1));

// Los enlaces para restablecer la contraseña vencen a las 2 horas
builder.Services.Configure<DataProtectionTokenProviderOptions>(o => o.TokenLifespan = TimeSpan.FromHours(2));

// Las claves que cifran las cookies de sesión y los tokens antiforgery se guardan en disco.
builder.Services.AddDataProtection()
    .SetApplicationName("Querencia")
    .PersistKeysToFileSystem(new DirectoryInfo(Path.Combine(builder.Environment.ContentRootPath, "App_Data", "claves")));

builder.Services.ConfigureApplicationCookie(o =>
{
    o.LoginPath = "/Cuenta/Login";
    o.LogoutPath = "/Cuenta/Logout";
    o.AccessDeniedPath = "/Cuenta/AccesoDenegado";
    o.ExpireTimeSpan = TimeSpan.FromDays(7);
    o.SlidingExpiration = true;
});

builder.Services.AddControllersWithViews(o =>
{
    // Validamos solo con los atributos que escribimos nosotros (mensajes en español).
    o.SuppressImplicitRequiredAttributeForNonNullableReferenceTypes = true;

    var m = o.ModelBindingMessageProvider;
    m.SetValueMustNotBeNullAccessor(_ => "Este campo es obligatorio.");
    m.SetMissingKeyOrValueAccessor(() => "Este campo es obligatorio.");
    m.SetMissingBindRequiredValueAccessor(campo => $"Falta completar {campo}.");
    m.SetAttemptedValueIsInvalidAccessor((valor, campo) => $"'{valor}' no es un valor válido para {campo}.");
    m.SetNonPropertyAttemptedValueIsInvalidAccessor(valor => $"'{valor}' no es un valor válido.");
    m.SetUnknownValueIsInvalidAccessor(campo => $"El valor ingresado no es válido para {campo}.");
    m.SetNonPropertyUnknownValueIsInvalidAccessor(() => "El valor ingresado no es válido.");
    m.SetValueIsInvalidAccessor(valor => $"'{valor}' no es un valor válido.");
    m.SetValueMustBeANumberAccessor(campo => $"{campo} tiene que ser un número.");
    m.SetNonPropertyValueMustBeANumberAccessor(() => "El campo tiene que ser un número.");
    m.SetMissingRequestBodyRequiredValueAccessor(() => "Faltan los datos de la solicitud.");
});


builder.Services.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
    o.TextEncoderSettings = new TextEncoderSettings(UnicodeRanges.All));

// Las llamadas AJAX mandan el token antiforgery en este encabezado.
builder.Services.AddAntiforgery(o => o.HeaderName = "RequestVerificationToken");

builder.Services.AddScoped<IArchivoService, ArchivoService>();
builder.Services.AddScoped<ICorreoService, CorreoService>();
builder.Services.AddScoped<IUbicacionService, UbicacionService>();
builder.Services.AddScoped<IAvisosService, AvisosService>();
builder.Services.AddHttpClient("georef", c =>
{
    c.BaseAddress = new Uri("https://apis.datos.gob.ar/georef/api/v2.0/");
    c.Timeout = TimeSpan.FromSeconds(8);
});
builder.Services.AddHttpClient<IAsistenteIA, GeminiService>(c => c.Timeout = TimeSpan.FromSeconds(30));

// Límites de pedidos por persona (usuario logueado o, si no, su IP). Protegen la cuota gratuita
// de Gemini, frenan a quien prueba contraseñas y evitan que se usen los formularios para mandar
// correos o denuncias en masa. 
var limitarPedidos = builder.Configuration.GetValue("Querencia:LimitarPedidos", true);
builder.Services.AddRateLimiter(o =>
{
    o.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
    o.OnRejected = async (contexto, ct) =>
    {
        var http = contexto.HttpContext;
        // Las llamadas AJAX reciben el mismo JSON que el resto de los errores ({ ok, mensaje }).
        // Las páginas normales muestran Home/Estado/429 (UseStatusCodePagesWithReExecute).
        if (http.Request.Headers.XRequestedWith == "XMLHttpRequest")
            await http.Response.WriteAsJsonAsync(new { ok = false, mensaje = "Hiciste muchos pedidos seguidos. Esperá un rato y probá de nuevo." }, ct);
    };

    static string Clave(HttpContext h) =>
        h.User.Identity?.IsAuthenticated == true
            ? "u:" + h.User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value
            : "ip:" + (h.Connection.RemoteIpAddress?.ToString() ?? "desconocida");

    RateLimitPartition<string> Ventana(HttpContext h, int permitidos, TimeSpan ventana) =>
        !limitarPedidos ? RateLimitPartition.GetNoLimiter(Clave(h)) :
        RateLimitPartition.GetSlidingWindowLimiter(Clave(h), _ => new SlidingWindowRateLimiterOptions
        {
            PermitLimit = permitidos,
            Window = ventana,
            SegmentsPerWindow = 6,
            QueueLimit = 0
        });

    o.AddPolicy("asistente", h => Ventana(h, 15, TimeSpan.FromMinutes(10)));   // chat y descripciones con IA
    o.AddPolicy("cuenta", h => Ventana(h, 10, TimeSpan.FromMinutes(10)));      // login, registro, recuperar contraseña
    o.AddPolicy("denuncias", h => Ventana(h, 5, TimeSpan.FromHours(1)));
    o.AddPolicy("contacto", h => Ventana(h, 5, TimeSpan.FromHours(1)));      // formulario de contacto
});

var app = builder.Build();

var cultura = new CultureInfo("es-AR");
app.UseRequestLocalization(new RequestLocalizationOptions
{
    DefaultRequestCulture = new RequestCulture(cultura),
    SupportedCultures = new[] { cultura },
    SupportedUICultures = new[] { cultura }
});

using (var scope = app.Services.CreateScope())
{
    await DbSeeder.SeedAsync(scope.ServiceProvider);
}

if (!app.Environment.IsDevelopment())
{
    app.UseExceptionHandler("/Home/Error");
    app.UseHsts();
}

// Encabezados de seguridad básicos para todas las respuestas.
app.Use(async (contexto, siguiente) =>
{
    var h = contexto.Response.Headers;
    h["X-Content-Type-Options"] = "nosniff";
    h["X-Frame-Options"] = "SAMEORIGIN";
    h["Referrer-Policy"] = "strict-origin-when-cross-origin";
    await siguiente();
});

app.UseStatusCodePagesWithReExecute("/Home/Estado/{0}");
app.UseHttpsRedirection();
app.UseStaticFiles();
app.UseRouting();
app.UseAuthentication();
app.UseRateLimiter(); // después de la autenticación, para limitar por usuario
app.UseAuthorization();

app.MapControllerRoute(
    name: "default",
    pattern: "{controller=Home}/{action=Index}/{id?}");

app.Run();
