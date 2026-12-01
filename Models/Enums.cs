using System.ComponentModel.DataAnnotations;

namespace Querencia.Models;

public enum EstadoPublicacion
{
    [Display(Name = "En revisión")] Pendiente,
    [Display(Name = "Publicada")] Publicada,
    [Display(Name = "Rechazada")] Rechazada,
    [Display(Name = "En proceso")] EnProceso,
    [Display(Name = "Adoptada")] Adoptada,
    [Display(Name = "Retirada")] Retirada,
    [Display(Name = "En tránsito")] EnTransito,
    [Display(Name = "Finalizada")] Finalizada
}

/// <summary>
/// Qué busca la publicación. Los usuarios particulares solo publican adopciones;
/// las asociaciones verificadas pueden usar los cuatro tipos.
/// </summary>
public enum TipoPublicacion
{
    [Display(Name = "Adopción")] Adopcion,
    [Display(Name = "Primer hogar")] PrimerHogar,
    [Display(Name = "Busca tránsito")] Transito,
    [Display(Name = "Pedido de ayuda")] PedidoAyuda
}

public enum EstadoAsociacion
{
    [Display(Name = "En verificación")] Pendiente,
    [Display(Name = "Verificada")] Verificada,
    [Display(Name = "Rechazada")] Rechazada
}

public enum EstadoSolicitud
{
    [Display(Name = "Pendiente")] Pendiente,
    [Display(Name = "Aceptada")] Aceptada,
    [Display(Name = "No seleccionada")] NoSeleccionada,
    [Display(Name = "Cancelada")] Cancelada
}

public enum Sexo
{
    [Display(Name = "Macho")] Macho,
    [Display(Name = "Hembra")] Hembra
}

public enum Tamanio
{
    [Display(Name = "Pequeño")] Pequenio,
    [Display(Name = "Mediano")] Mediano,
    [Display(Name = "Grande")] Grande
}

public enum TipoVivienda
{
    [Display(Name = "Casa")] Casa,
    [Display(Name = "Departamento")] Departamento,
    [Display(Name = "Campo o quinta")] Campo
}

/// <summary>Estado del comprobante con el que una asociación rinde una colecta.</summary>
public enum EstadoComprobante
{
    [Display(Name = "En revisión")] EnRevision,
    [Display(Name = "Aprobado")] Aprobado,
    [Display(Name = "Rechazado")] Rechazado
}

public enum MotivoDenuncia
{
    [Display(Name = "Venta encubierta o cobro por el animal")] VentaEncubierta,
    [Display(Name = "Información falsa o engañosa")] InformacionFalsa,
    [Display(Name = "Pedido de dinero sospechoso")] Estafa,
    [Display(Name = "Maltrato o animal en riesgo")] Maltrato,
    [Display(Name = "Otro motivo")] Otro
}

public enum MotivoContacto
{
    [Display(Name = "Quiero auspiciar Querencia")] Auspiciar,
    [Display(Name = "Pedir que agreguen una localidad")] Localidad,
    [Display(Name = "Sugerencia o idea")] Sugerencia,
    [Display(Name = "Algo no funciona")] Problema,
    [Display(Name = "Otro motivo")] Otro
}

public enum EstadoDenuncia
{
    [Display(Name = "Sin revisar")] Pendiente,
    [Display(Name = "Descartada")] Descartada,
    [Display(Name = "Publicación retirada")] PublicacionRetirada
}
