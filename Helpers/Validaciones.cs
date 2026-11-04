using System.ComponentModel.DataAnnotations;

namespace Querencia.Helpers;

/// <summary>
/// Valida un CUIT/CUIL argentino: 11 dígitos (con o sin guiones) y dígito verificador correcto.
/// </summary>
public class CuitAttribute : ValidationAttribute
{
    public CuitAttribute() : base("El CUIT no es válido. Revisá los 11 números.") { }

    public static string Normalizar(string? cuit) =>
        new string((cuit ?? string.Empty).Where(char.IsDigit).ToArray());

    public static bool EsValido(string? cuit)
    {
        var d = Normalizar(cuit);
        if (d.Length != 11) return false;

        int[] pesos = { 5, 4, 3, 2, 7, 6, 5, 4, 3, 2 };
        var suma = 0;
        for (var i = 0; i < 10; i++) suma += (d[i] - '0') * pesos[i];

        var verificador = 11 - suma % 11;
        if (verificador == 11) verificador = 0;
        if (verificador == 10) return false;
        return verificador == d[10] - '0';
    }

    public override bool IsValid(object? value) =>
        value is null || (value is string s && (string.IsNullOrWhiteSpace(s) || EsValido(s)));
}
