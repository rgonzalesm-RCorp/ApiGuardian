public class ItemAscensoRango
{
    public int Nro { get; set; }
    public string? Mes { get; set; }
    public string? Nombre { get; set; }
    public string? CI { get; set; }
    public string? Telefono { get; set; }
    public string? Ciudad { get; set; }
    public string? Pais { get; set; }
    public int PuntosAlcanzado { get; set; }
    // reportesmontesion.Produccion: producción total de la red del ciclo.
    public decimal ProduccionRed { get; set; }
    // reportesmontesion.puntosacumulados: producción válida (después del límite VME).
    public decimal ProduccionValida { get; set; }
    public string? NivelAlcanzado { get; set; }
    public string? Adicional { get; set; }
    public string? RangosTotalesAscendidos { get; set; }
    public decimal IncentivoDolares { get; set; }
    public string? Incentivo { get; set; }
    public decimal ValorEspecie { get; set; }
}
