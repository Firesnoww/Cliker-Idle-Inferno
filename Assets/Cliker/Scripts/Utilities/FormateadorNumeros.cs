using System;
using System.Globalization;

/// <summary>
/// FormateadorNumeros
///
/// Esta clase existe para convertir números grandes en versiones
/// más fáciles de leer en la interfaz.
///
/// Ejemplos:
/// 950        -> 950
/// 1200       -> 1.2K
/// 15000      -> 15K
/// 2300000    -> 2.3M
/// 4000000000 -> 4B
/// 2.4e+23    -> 240Sx
/// 1e+100     -> 1e+100  (más allá del último sufijo se usa notación científica)
///
/// Importante:
/// - Es una clase estática, así que no se pone en un GameObject.
/// - Se llama directamente desde otros scripts.
/// - Sirve para mantener consistente el formato de todos los números del juego.
/// - Trabaja íntegramente en double. NUNCA convierte a float: un idle llega a
///   valores muy por encima del máximo de float (3,4e38) y ese cast producía
///   infinitos en pantalla.
/// - Usa siempre CultureInfo.InvariantCulture para que el separador decimal sea
///   el punto en cualquier equipo, igual que en el guardado.
/// </summary>
public static class FormateadorNumeros
{
    /// <summary>
    /// Sufijos de escala corta, en pasos de 1000.
    ///
    /// El índice del arreglo es la potencia de 1000 aplicada:
    /// índice 0 = sin sufijo, índice 1 = K (1e3), índice 2 = M (1e6), etc.
    ///
    /// El último sufijo (Vg) cubre 1e63. Por encima de eso la función
    /// devuelve notación científica en lugar de inventar sufijos.
    /// </summary>
    /// <summary>
    /// Si es true, los números grandes se escriben en notación científica
    /// (1.50e+6) en lugar de con sufijos (1.50M). Lo cambia Gestor_Opciones.
    /// </summary>
    public static bool NotacionCientifica;

    /// <summary>
    /// Escribe una duración en segundos de forma compacta: "45s", "3m 20s",
    /// "2h 05m" o "3d 4h".
    /// </summary>
    public static string FormatearTiempo(double segundos)
    {
        if (double.IsNaN(segundos) || double.IsInfinity(segundos) || segundos < 0d)
        {
            segundos = 0d;
        }

        long total = (long)Math.Floor(segundos);
        long dias = total / 86400;
        long horas = total % 86400 / 3600;
        long minutos = total % 3600 / 60;
        long resto = total % 60;

        if (dias > 0) { return dias + "d " + horas + "h"; }
        if (horas > 0) { return horas + "h " + minutos.ToString("00", CultureInfo.InvariantCulture) + "m"; }
        if (minutos > 0) { return minutos + "m " + resto.ToString("00", CultureInfo.InvariantCulture) + "s"; }

        return resto + "s";
    }

    private static readonly string[] Sufijos =
    {
        "",     // 1e0
        "K",    // 1e3  mil
        "M",    // 1e6  millón
        "B",    // 1e9  billón (estilo idle/internacional)
        "T",    // 1e12 trillion
        "Qa",   // 1e15 quadrillion
        "Qi",   // 1e18 quintillion
        "Sx",   // 1e21 sextillion
        "Sp",   // 1e24 septillion
        "Oc",   // 1e27 octillion
        "No",   // 1e30 nonillion
        "Dc",   // 1e33 decillion
        "UDc",  // 1e36 undecillion
        "DDc",  // 1e39 duodecillion
        "TDc",  // 1e42 tredecillion
        "QaDc", // 1e45 quattuordecillion
        "QiDc", // 1e48 quindecillion
        "SxDc", // 1e51 sexdecillion
        "SpDc", // 1e54 septendecillion
        "OcDc", // 1e57 octodecillion
        "NoDc", // 1e60 novemdecillion
        "Vg"    // 1e63 vigintillion
    };

    /// <summary>
    /// Convierte un número en un formato abreviado para UI.
    ///
    /// Ejemplo:
    /// FormatearNumero(1530, 1) -> "1.5K"
    /// FormatearNumero(1530, 2) -> "1.53K"
    /// FormatearNumero(2.4e23, 2) -> "240.00Sp"
    ///
    /// Parámetros:
    /// - valor: número que se quiere formatear.
    /// - decimales: cuántos decimales mostrar cuando el número se abrevia.
    ///   Por debajo de 1000 nunca se muestran decimales.
    /// </summary>
    public static string FormatearNumero(double valor, int decimales = 1)
    {
        // Casos degenerados. Preferimos mostrar algo legible antes que "NaN"
        // o "Infinity" crudos en pantalla, que confunden al jugador.
        if (double.IsNaN(valor))
        {
            return "0";
        }

        if (double.IsPositiveInfinity(valor))
        {
            return "∞";
        }

        if (double.IsNegativeInfinity(valor))
        {
            return "-∞";
        }

        // Si el número es negativo, guardamos el signo
        // y trabajamos con el valor absoluto para no romper la lógica.
        bool esNegativo = valor < 0d;
        double valorAbsoluto = Math.Abs(valor);

        // No permitimos decimales negativos: reventaría el formato "F-1".
        if (decimales < 0)
        {
            decimales = 0;
        }

        // Si el número es menor a 1000, no lo abreviamos.
        // Solo lo devolvemos normal, redondeado sin decimales.
        if (valorAbsoluto < 1000d)
        {
            double redondeadoSimple = Math.Round(valorAbsoluto);

            if (redondeadoSimple < 1000d)
            {
                string numeroSimple = redondeadoSimple.ToString("F0", CultureInfo.InvariantCulture);
                return esNegativo ? "-" + numeroSimple : numeroSimple;
            }

            // Caso límite: 999,6 redondea a 1000. Mostrarlo como "1000" al lado
            // de "1.00K" parecería un fallo, así que lo dejamos continuar por la
            // escala de sufijos con el valor ya redondeado.
            valorAbsoluto = redondeadoSimple;
        }

        if (NotacionCientifica && valorAbsoluto >= 1e6d)
        {
            string textoCientifico = valorAbsoluto.ToString("0.00e+0", CultureInfo.InvariantCulture);
            return esNegativo ? "-" + textoCientifico : textoCientifico;
        }

        // Índice del sufijo que se va a usar.
        int indiceSufijo = 0;
        double valorReducido = valorAbsoluto;

        // Mientras el número sea 1000 o más, lo dividimos entre 1000
        // y subimos al siguiente sufijo.
        while (valorReducido >= 1000d && indiceSufijo < Sufijos.Length - 1)
        {
            valorReducido /= 1000d;
            indiceSufijo++;
        }

        // Si tras agotar todos los sufijos el número sigue siendo enorme,
        // caemos a notación científica en lugar de mostrar "12000.00Vg".
        if (valorReducido >= 1000d)
        {
            string cientifico = valorAbsoluto.ToString("0.##e+0", CultureInfo.InvariantCulture);
            return esNegativo ? "-" + cientifico : cientifico;
        }

        // Redondeamos ANTES de escribir para evitar el caso "1000.00K":
        // si al redondear se alcanza 1000, subimos un sufijo más.
        double valorRedondeado = Math.Round(valorReducido, decimales);

        if (valorRedondeado >= 1000d && indiceSufijo < Sufijos.Length - 1)
        {
            valorRedondeado /= 1000d;
            indiceSufijo++;
        }

        // Construimos el formato de decimales dinámicamente.
        // decimales = 1 -> "F1", decimales = 2 -> "F2"
        string formato = "F" + decimales.ToString(CultureInfo.InvariantCulture);
        string numeroFormateado = valorRedondeado.ToString(formato, CultureInfo.InvariantCulture);

        // Aplicamos el signo negativo si hacía falta.
        if (esNegativo)
        {
            numeroFormateado = "-" + numeroFormateado;
        }

        // Devolvemos el número + el sufijo.
        return numeroFormateado + Sufijos[indiceSufijo];
    }
}
