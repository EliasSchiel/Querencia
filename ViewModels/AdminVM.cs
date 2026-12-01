using Querencia.Models;

namespace Querencia.ViewModels;

public class PanelAdminVM
{
    public int Publicadas { get; set; }
    public int Pendientes { get; set; }
    public int EnProceso { get; set; }
    public int Adoptadas { get; set; }
    public int Usuarios { get; set; }
    public int SolicitudesAbiertas { get; set; }
    public int AsociacionesPendientes { get; set; }
    public int ComprobantesEnRevision { get; set; }
    public int DenunciasPendientes { get; set; }
    public int ErroresUltimaSemana { get; set; }
    public int MensajesPendientes { get; set; }
    public int AuspiciantesActivos { get; set; }
    public int HistoriasPublicas { get; set; }
    public List<Auditoria> UltimosMovimientos { get; set; } = new();
}

public class UsuarioFilaVM
{
    public string Id { get; set; } = string.Empty;
    public string Nombre { get; set; } = string.Empty;
    public string Email { get; set; } = string.Empty;
    public string? Telefono { get; set; }
    public string? Localidad { get; set; }
    public DateTime FechaAlta { get; set; }
    public bool EsAdmin { get; set; }
    public bool EsAsociacion { get; set; }
    public bool Bloqueado { get; set; }
    public int Mascotas { get; set; }
}

public class AuditoriaFiltroVM
{
    public string? Entidad { get; set; }
    public string? Accion { get; set; }
    public string? Usuario { get; set; }
    public DateTime? Desde { get; set; }
    public DateTime? Hasta { get; set; }
    public int Pagina { get; set; } = 1;

    public int Total { get; set; }
    public int TotalPaginas { get; set; }
    public List<Auditoria> Resultados { get; set; } = new();
    public List<string> Entidades { get; set; } = new();
}

public class CatalogosVM
{
    public List<Especie> Especies { get; set; } = new();
    public List<Raza> Razas { get; set; } = new();
    public List<Localidad> Localidades { get; set; } = new();
    public List<Provincia> Provincias { get; set; } = new();
    public int? ProvinciaFiltro { get; set; }
    public Dictionary<int, int> UsoRazas { get; set; } = new();
    public Dictionary<int, int> UsoLocalidades { get; set; } = new();
}
