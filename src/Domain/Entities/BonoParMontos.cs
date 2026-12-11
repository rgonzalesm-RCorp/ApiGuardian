namespace ApiGuardian.Domain.Entities;

// Monto del bono par: lo usan el proceso de comisiones (BonoResidualService) y la simulación.
// El tramo se elige por personas directas (líneas) que vendieron en el ciclo:
// 2-3, 4-5, 6-7, 8-9, 10 o más. Menos de 2 personas no cobra.
// El monto depende de la moneda del ciclo: SUS 200..2000, BS 1400..14000.
public static class BonoParMontos
{
    private static readonly decimal[] MontosSus = { 200m, 700m, 1100m, 1400m, 2000m };
    private static readonly decimal[] MontosBs = { 1400m, 4900m, 7700m, 9800m, 14000m };

    public static decimal Calcular(int personasQueVendieron, MonedaCiclo moneda)
    {
        var tramo = personasQueVendieron switch
        {
            >= 10 => 4,
            >= 8 => 3,
            >= 6 => 2,
            >= 4 => 1,
            >= 2 => 0,
            _ => -1,
        };
        if (tramo < 0)
            return 0m;

        return moneda == MonedaCiclo.BS ? MontosBs[tramo] : MontosSus[tramo];
    }
}
