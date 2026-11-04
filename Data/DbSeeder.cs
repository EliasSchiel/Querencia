using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;
using Querencia.Models;
using Querencia.Helpers;

namespace Querencia.Data;

/// <summary>
/// Aplica las migraciones pendientes y carga los datos iniciales.
/// Siempre: roles, provincias y localidades principales del país, especies y razas.
/// Si está configurado: el administrador real (Querencia:Admin:Email y Querencia:Admin:Password).
/// Solo en desarrollo (o con Querencia:DatosDemo = true): usuarios de prueba y publicaciones de
/// ejemplo con datos ficticios. En producción nunca se crean, porque sus contraseñas son públicas.
/// </summary>
public static class DbSeeder
{
    /// <summary>
    /// Nombres oficiales de Georef (así la geolocalización encuentra la provincia)
    /// y las localidades principales de cada una. El administrador puede sumar más.
    /// </summary>
    private static readonly Dictionary<string, string[]> Argentina = new()
    {
        ["Buenos Aires"] = new[] { "La Plata", "Mar del Plata", "Bahía Blanca", "Tandil", "Olavarría", "Junín", "Pergamino", "Luján", "Quilmes", "Morón", "San Isidro", "Tigre", "Necochea", "Azul", "Trenque Lauquen" },
        ["Catamarca"] = new[] { "San Fernando del Valle de Catamarca", "Andalgalá", "Belén" },
        ["Chaco"] = new[] { "Resistencia", "Presidencia Roque Sáenz Peña", "Villa Ángela" },
        ["Chubut"] = new[] { "Rawson", "Trelew", "Puerto Madryn", "Comodoro Rivadavia", "Esquel" },
        ["Ciudad Autónoma de Buenos Aires"] = new[] { "Ciudad de Buenos Aires" },
        ["Córdoba"] = new[] { "Córdoba", "Río Cuarto", "Villa María", "Villa Carlos Paz", "San Francisco", "Alta Gracia" },
        ["Corrientes"] = new[] { "Corrientes", "Goya", "Paso de los Libres" },
        ["Entre Ríos"] = new[] { "Paraná", "Concordia", "Gualeguaychú", "Concepción del Uruguay" },
        ["Formosa"] = new[] { "Formosa", "Clorinda" },
        ["Jujuy"] = new[] { "San Salvador de Jujuy", "Palpalá", "San Pedro de Jujuy" },
        ["La Pampa"] = new[] { "Santa Rosa", "Toay", "General Pico", "General Acha", "Eduardo Castex", "Realicó", "Intendente Alvear", "Macachín", "Guatraché", "25 de Mayo", "Victorica", "Winifreda" },
        ["La Rioja"] = new[] { "La Rioja", "Chilecito" },
        ["Mendoza"] = new[] { "Mendoza", "San Rafael", "Godoy Cruz", "Luján de Cuyo", "Maipú", "General Alvear" },
        ["Misiones"] = new[] { "Posadas", "Oberá", "Eldorado", "Puerto Iguazú" },
        ["Neuquén"] = new[] { "Neuquén", "Plottier", "Cutral Có", "Zapala", "San Martín de los Andes" },
        ["Río Negro"] = new[] { "Viedma", "San Carlos de Bariloche", "General Roca", "Cipolletti", "Allen" },
        ["Salta"] = new[] { "Salta", "San Ramón de la Nueva Orán", "Tartagal" },
        ["San Juan"] = new[] { "San Juan", "Rivadavia", "Caucete" },
        ["San Luis"] = new[] { "San Luis", "Villa Mercedes", "Merlo" },
        ["Santa Cruz"] = new[] { "Río Gallegos", "Caleta Olivia", "El Calafate" },
        ["Santa Fe"] = new[] { "Santa Fe", "Rosario", "Rafaela", "Venado Tuerto", "Reconquista" },
        ["Santiago del Estero"] = new[] { "Santiago del Estero", "La Banda", "Termas de Río Hondo" },
        ["Tierra del Fuego, Antártida e Islas del Atlántico Sur"] = new[] { "Ushuaia", "Río Grande" },
        ["Tucumán"] = new[] { "San Miguel de Tucumán", "Yerba Buena", "Tafí Viejo", "Concepción" }
    };

    public static async Task SeedAsync(IServiceProvider sp)
    {
        var db = sp.GetRequiredService<ApplicationDbContext>();
        await db.Database.MigrateAsync();

        var roles = sp.GetRequiredService<RoleManager<IdentityRole>>();
        foreach (var rol in new[] { Roles.Administrador, Roles.Usuario, Roles.Asociacion })
        {
            if (!await roles.RoleExistsAsync(rol))
                await roles.CreateAsync(new IdentityRole(rol));
        }

        if (!await db.Provincias.AnyAsync())
        {
            foreach (var (provincia, localidades) in Argentina)
            {
                db.Provincias.Add(new Provincia
                {
                    Nombre = provincia,
                    Localidades = localidades.Select(n => new Localidad { Nombre = n }).ToList()
                });
            }
            await db.SaveChangesAsync();
        }

        if (!await db.Especies.AnyAsync())
        {
            db.Especies.AddRange(
                new Especie
                {
                    Nombre = "Perro",
                    Razas = Razas("Mestizo", "Labrador", "Caniche", "Ovejero alemán", "Golden retriever",
                                  "Beagle", "Border collie", "Dogo argentino", "Galgo")
                },
                new Especie
                {
                    Nombre = "Gato",
                    Razas = Razas("Mestizo", "Europeo de pelo corto", "Siamés", "Persa", "Angora")
                },
                new Especie
                {
                    Nombre = "Conejo",
                    Razas = Razas("Mestizo", "Belier", "Cabeza de león")
                });
            await db.SaveChangesAsync();
        }

        var config = sp.GetRequiredService<IConfiguration>();
        var env = sp.GetRequiredService<IWebHostEnvironment>();
        var log = sp.GetRequiredService<ILoggerFactory>().CreateLogger("Querencia.Semilla");
        var users = sp.GetRequiredService<UserManager<ApplicationUser>>();

        await CrearAdministradorAsync(users, config, log);

        var datosDemo = config.GetValue<bool?>("Querencia:DatosDemo") ?? env.IsDevelopment();
        if (datosDemo) await SembrarDemoAsync(db, users);
        else if (!await users.Users.AnyAsync())
            log.LogWarning("No hay usuarios y los datos de prueba están desactivados. " +
                           "Configurá Querencia:Admin:Email y Querencia:Admin:Password para crear el administrador.");
    }

    /// <summary>
    /// Crea el administrador real con los datos de la configuración (en producción, en
    /// appsettings.Production.json o variables de entorno; nunca en el código).
    /// Si la cuenta ya existe solo se asegura de que tenga el rol: no cambia su contraseña.
    /// </summary>
    private static async Task CrearAdministradorAsync(UserManager<ApplicationUser> users, IConfiguration config, ILogger log)
    {
        var email = config["Querencia:Admin:Email"]?.Trim();
        var clave = config["Querencia:Admin:Password"];
        if (string.IsNullOrWhiteSpace(email) || string.IsNullOrWhiteSpace(clave)) return;

        var admin = await users.FindByEmailAsync(email);
        if (admin == null)
        {
            admin = new ApplicationUser
            {
                UserName = email,
                Email = email,
                EmailConfirmed = true,
                NombreCompleto = config["Querencia:Admin:Nombre"] ?? "Administración Querencia"
            };
            var resultado = await users.CreateAsync(admin, clave);
            if (!resultado.Succeeded)
            {
                log.LogError("No se pudo crear el administrador {Email}: {Errores}", email,
                    string.Join(" ", resultado.Errors.Select(e => e.Description)));
                return;
            }
            log.LogInformation("Se creó el administrador {Email}.", email);
        }
        if (!await users.IsInRoleAsync(admin, Roles.Administrador))
            await users.AddToRoleAsync(admin, Roles.Administrador);
    }

    /// <summary>Usuarios, asociaciones y publicaciones de prueba (todo ficticio). Solo para desarrollo.</summary>
    private static async Task SembrarDemoAsync(ApplicationDbContext db, UserManager<ApplicationUser> users)
    {
        int Loc(string nombre, string provincia = "La Pampa") =>
            db.Localidades.First(l => l.Nombre == nombre && l.Provincia!.Nombre == provincia).Id;

        int RazaId(string especie, string raza) =>
            db.Razas.First(r => r.Nombre == raza && r.Especie!.Nombre == especie).Id;

        var admin = await CrearUsuarioAsync(users, "admin@querencia.com", "Admin123", "Administración Querencia", "2954000000", Loc("Santa Rosa"), Roles.Administrador);
        var demo = await CrearUsuarioAsync(users, "usuario@querencia.com", "Usuario123", "Usuario Demo", "2954111111", Loc("Santa Rosa"), Roles.Usuario);
        var maria = await CrearUsuarioAsync(users, "maria@querencia.com", "Maria123", "María Gómez", "2954222222", Loc("Toay"), Roles.Usuario);
        var refugio = await CrearUsuarioAsync(users, "refugio@querencia.com", "Refugio123", "Refugio El Caldén", "2954333333", Loc("Santa Rosa"), Roles.Asociacion, esAsociacion: true);
        var huellas = await CrearUsuarioAsync(users, "asociacion@querencia.com", "Asociacion123", "Huellas Solidarias", "2994444444", Loc("Neuquén", "Neuquén"), Roles.Asociacion, esAsociacion: true);

        await SembrarAsociacionesAsync(db, admin, refugio, huellas, Loc("Santa Rosa"), Loc("Neuquén", "Neuquén"));

        if (await db.Mascotas.AnyAsync()) return;

        var hoy = Hora.Hoy;
        var ejemplos = new List<(ApplicationUser Duenio, Mascota Mascota, TipoPublicacion Tipo, EstadoPublicacion Estado, int LocalidadId, string? Requisitos)>
        {
            (maria, new Mascota
            {
                Nombre = "Lola", Sexo = Sexo.Hembra, Tamanio = Tamanio.Mediano, FechaNacAprox = hoy.AddYears(-2),
                Castrado = true, Vacunado = true, RazaId = RazaId("Perro", "Mestizo"),
                Descripcion = "La encontramos en la ruta 35 hace un año. Es tranquila adentro de la casa y le encanta salir a caminar. Se lleva bien con otros perros; con gatos no la probamos."
            }, TipoPublicacion.Adopcion, EstadoPublicacion.Publicada, Loc("Santa Rosa"), "Patio cerrado. Que siga con sus vacunas al día."),

            (maria, new Mascota
            {
                Nombre = "Tito", Sexo = Sexo.Macho, Tamanio = Tamanio.Pequenio, FechaNacAprox = hoy.AddMonths(-8),
                Castrado = false, Vacunado = true, RazaId = RazaId("Gato", "Europeo de pelo corto"),
                Descripcion = "Gatito curioso y charlatán. Usa bandeja sanitaria y ya come alimento balanceado. Busca una familia que tenga tiempo para jugar."
            }, TipoPublicacion.Adopcion, EstadoPublicacion.Publicada, Loc("Toay"), "Compromiso de castración a los 10 meses. Ventanas con red si es departamento."),

            (demo, new Mascota
            {
                Nombre = "Coco", Sexo = Sexo.Macho, Tamanio = Tamanio.Pequenio, FechaNacAprox = hoy.AddYears(-6),
                Castrado = true, Vacunado = true, RazaId = RazaId("Perro", "Caniche"),
                Descripcion = "Era de una señora mayor que ya no puede cuidarlo. Es mimoso, duerme mucho y no ladra salvo cuando tocan el timbre. Ideal para departamento."
            }, TipoPublicacion.Adopcion, EstadoPublicacion.Publicada, Loc("Córdoba", "Córdoba"), "Que no pase muchas horas solo."),

            (maria, new Mascota
            {
                Nombre = "Nina", Sexo = Sexo.Hembra, Tamanio = Tamanio.Pequenio, FechaNacAprox = hoy.AddYears(-3),
                Castrado = true, Vacunado = true, RazaId = RazaId("Gato", "Mestizo"),
                Descripcion = "Tímida los primeros días, después no se despega. Convive con otra gata y con un perro grande sin problemas."
            }, TipoPublicacion.Adopcion, EstadoPublicacion.Publicada, Loc("Santa Rosa"), null),

            (maria, new Mascota
            {
                Nombre = "Bruno", Sexo = Sexo.Macho, Tamanio = Tamanio.Grande, FechaNacAprox = hoy.AddYears(-4),
                Castrado = true, Vacunado = false, RazaId = RazaId("Perro", "Ovejero alemán"),
                Descripcion = "Grandote y bueno. Necesita espacio y caminatas largas. Está aprendiendo a caminar con correa sin tironear."
            }, TipoPublicacion.Adopcion, EstadoPublicacion.Pendiente, Loc("Santa Rosa"), "Casa con patio grande."),

            (demo, new Mascota
            {
                Nombre = "Manchita", Sexo = Sexo.Hembra, Tamanio = Tamanio.Pequenio, FechaNacAprox = hoy.AddYears(-1),
                Castrado = false, Vacunado = true, RazaId = RazaId("Conejo", "Belier"),
                Descripcion = "Coneja muy sociable, se deja alzar y viene cuando la llaman. Se entrega con su jaula y comedero."
            }, TipoPublicacion.Adopcion, EstadoPublicacion.Publicada, Loc("Rosario", "Santa Fe"), "Que pueda andar suelta algunas horas por día."),

            // ---- Publicaciones del Refugio El Caldén (asociación verificada: publica sin revisión previa)
            (refugio, new Mascota
            {
                Nombre = "Pimienta", Sexo = Sexo.Hembra, Tamanio = Tamanio.Mediano, FechaNacAprox = hoy.AddMonths(-2),
                Castrado = false, Vacunado = true, RazaId = RazaId("Perro", "Mestizo"),
                Descripcion = "Es parte de una camada de cinco que rescatamos en un baldío. Ya come sola, tiene la primera vacuna y desparasitación. Va a ser de tamaño mediano."
            }, TipoPublicacion.PrimerHogar, EstadoPublicacion.Publicada, Loc("Santa Rosa"), "Compromiso de completar las vacunas y castrarla a los 6 meses (la castración la cubrimos nosotros)."),

            (refugio, new Mascota
            {
                Nombre = "Canela", Sexo = Sexo.Hembra, Tamanio = Tamanio.Mediano, FechaNacAprox = hoy.AddMonths(-2),
                Castrado = false, Vacunado = true, RazaId = RazaId("Perro", "Mestizo"),
                Descripcion = "Hermana de Pimienta. Más tranquila, le gusta dormir encima de los pies. Buscamos que tenga su primera casa antes del invierno."
            }, TipoPublicacion.PrimerHogar, EstadoPublicacion.Publicada, Loc("Santa Rosa"), "Compromiso de completar las vacunas y castrarla a los 6 meses."),

            (refugio, new Mascota
            {
                Nombre = "Ramón", Sexo = Sexo.Macho, Tamanio = Tamanio.Grande, FechaNacAprox = hoy.AddYears(-7),
                Castrado = true, Vacunado = true, RazaId = RazaId("Perro", "Mestizo"),
                Descripcion = "Lo operamos de la cadera y necesita reposo lejos del ruido del refugio. Es tranquilo y educado. Nosotros cubrimos alimento y veterinaria."
            }, TipoPublicacion.Transito, EstadoPublicacion.Publicada, Loc("Santa Rosa"), "Planta baja o casa sin escaleras. Dos meses aproximadamente.")
        };

        foreach (var ej in ejemplos)
        {
            ej.Mascota.DuenioId = ej.Duenio.Id;
            ej.Mascota.CreadoPorId = ej.Duenio.Id;
            ej.Mascota.Publicaciones.Add(new Publicacion
            {
                Tipo = ej.Tipo,
                LocalidadId = ej.LocalidadId,
                Estado = ej.Estado,
                Requisitos = ej.Requisitos,
                FechaPublicacion = ej.Estado == EstadoPublicacion.Publicada ? Hora.Ahora : null,
                CreadoPorId = ej.Duenio.Id
            });
            db.Mascotas.Add(ej.Mascota);
        }

        // Pedido de ayuda: recibe donaciones en lugar de solicitudes.
        db.Mascotas.Add(new Mascota
        {
            Nombre = "Ojitos", Sexo = Sexo.Hembra, Tamanio = Tamanio.Pequenio, FechaNacAprox = hoy.AddYears(-1),
            Castrado = false, Vacunado = false, RazaId = RazaId("Gato", "Mestizo"),
            DuenioId = refugio.Id, CreadoPorId = refugio.Id,
            Descripcion = "La atropellaron en la avenida Spinetto. Está internada, estable y muy mimosa.",
            Publicaciones =
            {
                new Publicacion
                {
                    Tipo = TipoPublicacion.PedidoAyuda,
                    LocalidadId = Loc("Santa Rosa"),
                    Estado = EstadoPublicacion.Publicada,
                    FechaPublicacion = Hora.Ahora,
                    CreadoPorId = refugio.Id,
                    DetalleAyuda = "Necesita una cirugía de fémur y diez días de internación. Con lo que juntemos pagamos la cirugía, la medicación y los controles.",
                    MontoObjetivo = 180000,
                    MontoRecaudado = 65000,
                    FechaLimite = hoy.AddDays(20)
                }
            }
        });
        // Colecta ya cerrada que todavía no se rindió: muestra el aviso «Falta el comprobante».
        db.Mascotas.Add(new Mascota
        {
            Nombre = "Tobi", Sexo = Sexo.Macho, Tamanio = Tamanio.Mediano, FechaNacAprox = hoy.AddYears(-5),
            Castrado = true, Vacunado = true, RazaId = RazaId("Perro", "Mestizo"),
            DuenioId = refugio.Id, CreadoPorId = refugio.Id,
            Descripcion = "Lo rescatamos con sarna avanzada. Hoy está recuperado y espera familia.",
            Publicaciones =
            {
                new Publicacion
                {
                    Tipo = TipoPublicacion.PedidoAyuda,
                    LocalidadId = Loc("Santa Rosa"),
                    Estado = EstadoPublicacion.Finalizada,
                    FechaPublicacion = Hora.Ahora.AddDays(-40),
                    CreadoPorId = refugio.Id,
                    DetalleAyuda = "Tratamiento dermatológico de dos meses: medicación, baños y controles.",
                    MontoObjetivo = 60000,
                    MontoRecaudado = 48000,
                    FechaLimite = hoy.AddDays(-10)
                }
            }
        });
        await db.SaveChangesAsync();

        // Una solicitud de ejemplo para que María vea cómo se evalúa a un interesado.
        var lola = await db.Publicaciones.FirstAsync(p => p.Mascota!.Nombre == "Lola");
        db.SolicitudesAdopcion.Add(new SolicitudAdopcion
        {
            PublicacionId = lola.Id,
            SolicitanteId = demo.Id,
            CreadoPorId = demo.Id,
            TipoVivienda = TipoVivienda.Casa,
            TienePatio = true,
            TieneOtrasMascotas = false,
            Experiencia = "Tuve perros toda la vida; el último falleció el año pasado a los 14 años.",
            Mensaje = "Hola María, vivo en una casa con patio cerrado en Santa Rosa y trabajo desde casa. Me gustaría conocer a Lola y llevarla a caminar todos los días."
        });
        await db.SaveChangesAsync();
    }

    private static async Task SembrarAsociacionesAsync(ApplicationDbContext db, ApplicationUser admin,
        ApplicationUser refugio, ApplicationUser huellas, int santaRosa, int neuquen)
    {
        if (await db.Asociaciones.AnyAsync()) return;

        db.Asociaciones.AddRange(
            new Asociacion
            {
                UsuarioId = refugio.Id,
                CreadoPorId = refugio.Id,
                Nombre = "Refugio El Caldén",
                Responsable = "Laura Fernández",
                Cuit = "30710000014",
                Descripcion = "Somos un grupo de vecinos que rescata perros y gatos en situación de calle en Santa Rosa desde 2019. " +
                              "Tenemos un refugio chico y una red de hogares de tránsito. Castramos, vacunamos y buscamos familias responsables.",
                LocalidadId = santaRosa,
                Telefono = "2954333333",
                EmailContacto = "refugio@querencia.com",
                Instagram = "refugio.elcalden.demo",
                Estado = EstadoAsociacion.Verificada,
                VerificadaPorId = admin.Id,
                FechaVerificacion = Hora.Ahora,
                AliasDonacion = "demo.no.transferir",
                TitularCuenta = "Refugio El Caldén (demo)",
                MensajeDonacion = "Datos de demostración: no transfieras dinero a esta cuenta."
            },
            new Asociacion
            {
                UsuarioId = huellas.Id,
                CreadoPorId = huellas.Id,
                Nombre = "Huellas Solidarias",
                Responsable = "Martín Sosa",
                Cuit = "30710000022",
                Descripcion = "Asociación civil de Neuquén capital. Hacemos campañas de castración gratuitas y atendemos urgencias de animales de la calle.",
                LocalidadId = neuquen,
                Telefono = "2994444444",
                EmailContacto = "asociacion@querencia.com",
                Estado = EstadoAsociacion.Pendiente
            });
        await db.SaveChangesAsync();
    }

    private static List<Raza> Razas(params string[] nombres) =>
        nombres.Select(n => new Raza { Nombre = n }).ToList();

    private static async Task<ApplicationUser> CrearUsuarioAsync(
        UserManager<ApplicationUser> users, string email, string clave, string nombre,
        string telefono, int localidadId, string rol, bool esAsociacion = false)
    {
        var usuario = await users.FindByEmailAsync(email);
        if (usuario != null) return usuario;

        usuario = new ApplicationUser
        {
            UserName = email,
            Email = email,
            EmailConfirmed = true,
            NombreCompleto = nombre,
            PhoneNumber = telefono,
            LocalidadId = localidadId,
            EsAsociacion = esAsociacion
        };
        var resultado = await users.CreateAsync(usuario, clave);
        if (!resultado.Succeeded)
            throw new InvalidOperationException($"No se pudo crear {email}: " +
                string.Join(", ", resultado.Errors.Select(e => e.Description)));

        await users.AddToRoleAsync(usuario, rol);
        return usuario;
    }
}
