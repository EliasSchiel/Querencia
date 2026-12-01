using System.Globalization;
using System.Security.Claims;
using Microsoft.AspNetCore.Identity.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.ChangeTracking;
using Querencia.Models;
using Querencia.Helpers;

namespace Querencia.Data;

public class ApplicationDbContext : IdentityDbContext<ApplicationUser>
{
    private readonly IHttpContextAccessor? _http;

    public ApplicationDbContext(DbContextOptions<ApplicationDbContext> options, IHttpContextAccessor? http = null)
        : base(options)
    {
        _http = http;
    }

    public DbSet<Provincia> Provincias => Set<Provincia>();
    public DbSet<Localidad> Localidades => Set<Localidad>();
    public DbSet<Asociacion> Asociaciones => Set<Asociacion>();
    public DbSet<Especie> Especies => Set<Especie>();
    public DbSet<Raza> Razas => Set<Raza>();
    public DbSet<Mascota> Mascotas => Set<Mascota>();
    public DbSet<FotoMascota> FotosMascota => Set<FotoMascota>();
    public DbSet<Publicacion> Publicaciones => Set<Publicacion>();
    public DbSet<SolicitudAdopcion> SolicitudesAdopcion => Set<SolicitudAdopcion>();
    public DbSet<Adopcion> Adopciones => Set<Adopcion>();
    public DbSet<Seguimiento> Seguimientos => Set<Seguimiento>();
    public DbSet<Favorito> Favoritos => Set<Favorito>();
    public DbSet<Auditoria> Auditorias => Set<Auditoria>();
    public DbSet<ComprobanteColecta> ComprobantesColecta => Set<ComprobanteColecta>();
    public DbSet<Denuncia> Denuncias => Set<Denuncia>();
    public DbSet<RegistroError> RegistrosError => Set<RegistroError>();
    public DbSet<Auspiciante> Auspiciantes => Set<Auspiciante>();
    public DbSet<MensajeContacto> MensajesContacto => Set<MensajeContacto>();

    protected override void ConfigureConventions(ModelConfigurationBuilder b)
    {
        base.ConfigureConventions(b);
        // Los enums se guardan como texto: la base se lee sin tener que recordar qué número era cada estado.
        b.Properties<EstadoPublicacion>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<EstadoSolicitud>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<Sexo>().HaveConversion<string>().HaveMaxLength(10);
        b.Properties<Tamanio>().HaveConversion<string>().HaveMaxLength(10);
        b.Properties<TipoVivienda>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<TipoPublicacion>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<EstadoAsociacion>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<EstadoComprobante>().HaveConversion<string>().HaveMaxLength(20);
        b.Properties<MotivoDenuncia>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<EstadoDenuncia>().HaveConversion<string>().HaveMaxLength(30);
        b.Properties<MotivoContacto>().HaveConversion<string>().HaveMaxLength(20);
    }

    protected override void OnModelCreating(ModelBuilder b)
    {
        base.OnModelCreating(b);

        b.Entity<Especie>().HasIndex(e => e.Nombre).IsUnique();

        b.Entity<Provincia>().HasIndex(p => p.Nombre).IsUnique();
        b.Entity<Localidad>()
            .HasOne(l => l.Provincia).WithMany(p => p.Localidades)
            .HasForeignKey(l => l.ProvinciaId).IsRequired();
        b.Entity<Localidad>().HasIndex(l => new { l.ProvinciaId, l.Nombre }).IsUnique();

        // Cada asociación pertenece a una sola cuenta (1:1) y la verifica un administrador.
        b.Entity<Asociacion>()
            .HasOne(a => a.Usuario).WithOne(u => u.Asociacion)
            .HasForeignKey<Asociacion>(a => a.UsuarioId);
        b.Entity<Asociacion>()
            .HasOne(a => a.VerificadaPor).WithMany()
            .HasForeignKey(a => a.VerificadaPorId);
        b.Entity<Asociacion>().HasIndex(a => a.Cuit).IsUnique();
        b.Entity<Asociacion>().HasIndex(a => a.Estado);

        b.Entity<Publicacion>().HasIndex(p => p.Tipo);

        b.Entity<Raza>()
            .HasOne(r => r.Especie).WithMany(e => e.Razas)
            .HasForeignKey(r => r.EspecieId).IsRequired();

        b.Entity<Mascota>()
            .HasOne(m => m.Duenio).WithMany(u => u.Mascotas)
            .HasForeignKey(m => m.DuenioId);

        b.Entity<Mascota>().Property(m => m.FechaNacAprox).HasColumnType("date");

        b.Entity<Publicacion>()
            .HasOne(p => p.RevisadoPor).WithMany()
            .HasForeignKey(p => p.RevisadoPorId);
        b.Entity<Publicacion>().HasIndex(p => p.Estado);

        b.Entity<SolicitudAdopcion>()
            .HasOne(s => s.Solicitante).WithMany()
            .HasForeignKey(s => s.SolicitanteId);

        // Una solicitud aceptada da lugar, como mucho, a una adopción (1:1).
        b.Entity<Adopcion>()
            .HasOne(a => a.Solicitud).WithOne(s => s.Adopcion)
            .HasForeignKey<Adopcion>(a => a.SolicitudId);
        b.Entity<Adopcion>().Property(a => a.FechaEntrega).HasColumnType("date");

        // N:M usuarios ↔ publicaciones con clave compuesta.
        b.Entity<Favorito>().HasKey(f => new { f.UsuarioId, f.PublicacionId });

        b.Entity<Auditoria>()
            .HasOne(a => a.Usuario).WithMany()
            .HasForeignKey(a => a.UsuarioId);
        b.Entity<Auditoria>().HasIndex(a => a.Fecha);

        // Cada pedido de ayuda tiene, como mucho, un comprobante de rendición (1:1).
        b.Entity<ComprobanteColecta>()
            .HasOne(c => c.Publicacion).WithOne(p => p.Comprobante)
            .HasForeignKey<ComprobanteColecta>(c => c.PublicacionId);
        b.Entity<ComprobanteColecta>()
            .HasOne(c => c.RevisadoPor).WithMany()
            .HasForeignKey(c => c.RevisadoPorId);
        b.Entity<ComprobanteColecta>().HasIndex(c => c.Estado);

        // Una persona denuncia una publicación una sola vez.
        b.Entity<Denuncia>()
            .HasOne(d => d.Publicacion).WithMany(p => p.Denuncias)
            .HasForeignKey(d => d.PublicacionId);
        b.Entity<Denuncia>()
            .HasOne(d => d.Denunciante).WithMany()
            .HasForeignKey(d => d.DenuncianteId);
        b.Entity<Denuncia>()
            .HasOne(d => d.RevisadaPor).WithMany()
            .HasForeignKey(d => d.RevisadaPorId);
        b.Entity<Denuncia>().HasIndex(d => new { d.PublicacionId, d.DenuncianteId }).IsUnique();
        b.Entity<Denuncia>().HasIndex(d => d.Estado);

        b.Entity<RegistroError>().HasIndex(e => e.Fecha);

        // Historias felices: se buscan las novedades públicas, de la más nueva a la más vieja.
        b.Entity<Seguimiento>().HasIndex(s => new { s.Publico, s.Fecha });

        b.Entity<Auspiciante>().HasIndex(a => new { a.Activo, a.Orden });
        b.Entity<Auspiciante>().Property(a => a.Desde).HasColumnType("date");
        b.Entity<Auspiciante>().Property(a => a.Hasta).HasColumnType("date");

        b.Entity<MensajeContacto>()
            .HasOne(m => m.Provincia).WithMany()
            .HasForeignKey(m => m.ProvinciaId);
        b.Entity<MensajeContacto>()
            .HasOne(m => m.Usuario).WithMany()
            .HasForeignKey(m => m.UsuarioId);
        b.Entity<MensajeContacto>()
            .HasOne(m => m.AtendidoPor).WithMany()
            .HasForeignKey(m => m.AtendidoPorId);
        b.Entity<MensajeContacto>().HasIndex(m => new { m.Atendido, m.Fecha });

        // SQL Server no admite varios caminos de borrado en cascada hacia una tabla.
        // Por defecto nada se borra en cascada; se habilita solo donde tiene sentido.
        foreach (var fk in b.Model.GetEntityTypes()
                     .Where(t => t.ClrType.Namespace == typeof(Mascota).Namespace)
                     .SelectMany(t => t.GetForeignKeys()))
        {
            fk.DeleteBehavior = DeleteBehavior.Restrict;
        }

        b.Entity<FotoMascota>()
            .HasOne(f => f.Mascota).WithMany(m => m.Fotos)
            .HasForeignKey(f => f.MascotaId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Seguimiento>()
            .HasOne(s => s.Adopcion).WithMany(a => a.Seguimientos)
            .HasForeignKey(s => s.AdopcionId).OnDelete(DeleteBehavior.Cascade);

        b.Entity<Favorito>()
            .HasOne(f => f.Publicacion).WithMany(p => p.Favoritos)
            .HasForeignKey(f => f.PublicacionId).OnDelete(DeleteBehavior.Cascade);
    }

    // ---------------------------------------------------------------- Auditoría

    private static readonly HashSet<string> CamposIgnorados = new()
    {
        "PasswordHash", "SecurityStamp", "ConcurrencyStamp", "NormalizedEmail", "NormalizedUserName",
        "CreadoEn", "CreadoPorId", "ModificadoEn", "ModificadoPorId",
        // Marca de lectura del seguimiento: cambia cada vez que se abre y no aporta al historial.
        "NovedadesVistasEn"
    };

    public override async Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        var usuarioId = _http?.HttpContext?.User?.FindFirstValue(ClaimTypes.NameIdentifier);
        var ahora = Hora.Ahora;

        ChangeTracker.DetectChanges();

        // 1) Columnas de auditoría en cada entidad (quién y cuándo).
        foreach (var e in ChangeTracker.Entries<EntidadAuditable>())
        {
            if (e.State == EntityState.Added)
            {
                e.Entity.CreadoEn = ahora;
                e.Entity.CreadoPorId ??= usuarioId;
            }
            else if (e.State == EntityState.Modified)
            {
                e.Entity.ModificadoEn = ahora;
                e.Entity.ModificadoPorId = usuarioId ?? e.Entity.ModificadoPorId;
                e.Property(x => x.CreadoEn).IsModified = false;
                e.Property(x => x.CreadoPorId).IsModified = false;
            }
        }

        // 2) Historial en la tabla Auditorias (qué cambió).
        var pendientes = new List<(EntityEntry Entry, string Accion, string? Clave, string? Detalle)>();
        foreach (var e in ChangeTracker.Entries())
        {
            if (e.Entity is Auditoria or RegistroError or MensajeContacto || e.Metadata.ClrType.Namespace != typeof(Mascota).Namespace) continue;

            switch (e.State)
            {
                case EntityState.Added:
                    pendientes.Add((e, "Alta", null, Describir(e, usarOriginales: false)));
                    break;
                case EntityState.Modified:
                    var cambios = DescribirCambios(e);
                    if (cambios != null) pendientes.Add((e, "Modificación", ObtenerClave(e), cambios));
                    break;
                case EntityState.Deleted:
                    pendientes.Add((e, "Baja", ObtenerClave(e), Describir(e, usarOriginales: true)));
                    break;
            }
        }

        var resultado = await base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
        if (pendientes.Count == 0) return resultado;

        foreach (var (entry, accion, clave, detalle) in pendientes)
        {
            Auditorias.Add(new Auditoria
            {
                UsuarioId = usuarioId ?? (entry.Entity is ApplicationUser nuevo ? nuevo.Id : null),
                Accion = accion,
                Entidad = entry.Metadata.ClrType.Name,
                // Las altas reciben su Id recién después de guardar.
                EntidadId = clave ?? ObtenerClave(entry),
                Fecha = ahora,
                Detalle = Recortar(detalle, 2000)
            });
        }
        await base.SaveChangesAsync(true, cancellationToken);
        return resultado;
    }

    private static string? ObtenerClave(EntityEntry e)
    {
        var pk = e.Metadata.FindPrimaryKey();
        if (pk == null) return null;
        return Recortar(string.Join(",", pk.Properties.Select(p => e.Property(p.Name).CurrentValue?.ToString())), 50);
    }

    private static string? Describir(EntityEntry e, bool usarOriginales)
    {
        var partes = e.Properties
            .Where(p => !CamposIgnorados.Contains(p.Metadata.Name) && !p.Metadata.IsPrimaryKey())
            .Select(p => (Nombre: p.Metadata.Name, Valor: usarOriginales ? p.OriginalValue : p.CurrentValue))
            .Where(x => x.Valor != null && x.Valor.ToString() != string.Empty)
            .Select(x => $"{x.Nombre}: {Formatear(x.Valor)}");
        var texto = string.Join(" | ", partes);
        return texto.Length == 0 ? null : texto;
    }

    private static string? DescribirCambios(EntityEntry e)
    {
        var partes = e.Properties
            .Where(p => p.IsModified && !CamposIgnorados.Contains(p.Metadata.Name) && !Equals(p.OriginalValue, p.CurrentValue))
            .Select(p => $"{p.Metadata.Name}: {Formatear(p.OriginalValue)} → {Formatear(p.CurrentValue)}")
            .ToList();
        return partes.Count == 0 ? null : string.Join(" | ", partes);
    }

    private static string Formatear(object? valor) => valor switch
    {
        null => "—",
        DateTime d => d.TimeOfDay == TimeSpan.Zero ? d.ToString("dd/MM/yyyy") : d.ToString("dd/MM/yyyy HH:mm"),
        DateTimeOffset o => o.LocalDateTime.ToString("dd/MM/yyyy HH:mm"),
        bool v => v ? "Sí" : "No",
        string s => s.Length > 120 ? s[..120] + "…" : s,
        IFormattable f => f.ToString(null, CultureInfo.GetCultureInfo("es-AR")),
        _ => valor.ToString() ?? "—"
    };

    private static string? Recortar(string? texto, int max) =>
        texto == null || texto.Length <= max ? texto : texto[..max];
}
