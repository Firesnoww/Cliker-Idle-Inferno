using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// ConfiguracionPrestigio
///
/// Datos de diseño del prestigio ("renacer"): cuántas almas da cada
/// renacimiento, cuánto bonifica cada alma y qué mejoras permanentes se
/// pueden comprar con ellas.
///
/// Fórmula de almas (misma idea que Cookie Clicker):
///
///     almas totales alcanzables = (Agonía de todas las vidas / agoniaPorPrimeraAlma) ^ exponente
///
/// Al renacer se ganan las alcanzables MENOS las que ya se habían obtenido,
/// así que renacer muy seguido no regala nada: siempre cuenta el total.
/// </summary>
[CreateAssetMenu(fileName = "ConfiguracionPrestigio", menuName = "Idle Game/Configuracion Prestigio")]
public class ConfiguracionPrestigio : ScriptableObject
{
    [Header("Fórmula de almas")]
    [Tooltip("Agonía de todas las vidas necesaria para la primera alma.")]
    public double agoniaPorPrimeraAlma = 1e9d;

    [Tooltip("Curva de la fórmula. 0.5 = raíz cuadrada: hace falta 4 veces más Agonía para el doble de almas.")]
    public double exponente = 0.5d;

    [Header("Recompensas")]
    [Tooltip("Producción global que da CADA alma obtenida en total, en escala 0 a 1 (0.02 = +2%). Las almas gastadas siguen contando.")]
    public double bonoProduccionPorAlma = 0.02d;

    [Tooltip("Óbolos (tiradas de gacha) que regala cada renacimiento.")]
    public int obolosPorRenacer = 5;

    [Header("Mejoras permanentes (se compran con almas)")]
    public List<DefinicionMejoraPrestigio> mejoras = new List<DefinicionMejoraPrestigio>();

    /// <summary>
    /// Almas totales que corresponden a una cantidad de Agonía de todas las
    /// vidas, antes de restar las ya obtenidas.
    /// </summary>
    public double CalcularAlmasAlcanzables(double agoniaTodasLasVidas, double multiplicadorGanancia)
    {
        if (agoniaPorPrimeraAlma <= 0d || agoniaTodasLasVidas < agoniaPorPrimeraAlma)
        {
            return 0d;
        }

        double almas = Math.Pow(agoniaTodasLasVidas / agoniaPorPrimeraAlma, exponente) * Math.Max(0d, multiplicadorGanancia);

        return double.IsNaN(almas) || double.IsInfinity(almas) ? 0d : Math.Floor(almas);
    }

    /// <summary>Agonía de todas las vidas necesaria para alcanzar una cantidad de almas totales.</summary>
    public double CalcularAgoniaParaAlmas(double almasObjetivo, double multiplicadorGanancia)
    {
        if (exponente <= 0d || multiplicadorGanancia <= 0d)
        {
            return double.PositiveInfinity;
        }

        return agoniaPorPrimeraAlma * Math.Pow(almasObjetivo / multiplicadorGanancia, 1d / exponente);
    }
}
