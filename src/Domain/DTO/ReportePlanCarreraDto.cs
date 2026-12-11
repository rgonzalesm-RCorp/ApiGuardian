public class ItemPlanCarrera
{
    public int Nro { get; set; }
    public string? Codigo { get; set; }
    public string? Ciclo { get; set; }
    public string? Tipo { get; set; }
    public string? Cuenta { get; set; }
    public string? CodigoBanco { get; set; }
    public string? Nombre { get; set; }
    public string? Carnet { get; set; }
    public string? Ciudad { get; set; }
    public decimal PuntosR { get; set; }
    public decimal Monto { get; set; }
    public string? NivelAlcanzadoCiclo { get; set; }
    public string? NivelConsolidado { get; set; }
    public int Escalados { get; set; }
    public bool SubieronNivel { get; set; }
    // reportesmontesion.Produccion: producción total de la red del ciclo.
    public decimal ProduccionRed { get; set; }
    // reportesmontesion.puntosacumulados: producción válida (después del límite VME).
    public decimal ProduccionValida { get; set; }
}
