using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Un Círculo del infierno: qué edificios abre y cuánto exige.</summary>
[Serializable]
public class DefinicionCirculo
{
    [Tooltip("Último edificio (por orden de progresión) que se puede comprar en este Círculo.")]
    [Min(1)] public int ultimoOrdenDeEdificio = 5;

    [Tooltip("Parte de la producción máxima de un ciclo que se paga como Tributo al entrar (0.10 = 10 %).")]
    [Min(0f)] public double tasaDeTributoInicial = 0.10d;

    [Tooltip("Por cuánto se multiplica esa tasa en cada cierre de ciclo dentro del Círculo (1.12 = sube un 12 %).")]
    [Min(1f)] public double crecimientoDeTributoPorCiclo = 1.12d;

    [Tooltip("Agonía que cuesta pasar al Círculo siguiente. En el último Círculo es el costo de conquistar el infierno.")]
    [Min(0f)] public double costoDeExpansion = 2520000d;

    [Tooltip("Edificios totales necesarios para poder expandirse.")]
    [Min(0)] public int edificiosRequeridos = 40;
}

/// <summary>
/// ConfiguracionPartida
///
/// Todas las reglas numéricas de una partida del roguelite, en un solo
/// asset: duración del ciclo, ritmo de producción, mantenimiento, crédito,
/// Círculos y Legado. Ningún número de balance vive en el código.
///
/// VALORES PROVISIONALES. Salen de Tools/simular_partida.py y sirven para
/// que el prototipo sea jugable; se ajustarán jugando.
/// </summary>
[CreateAssetMenu(fileName = "ConfiguracionPartida", menuName = "Cliker/Configuración de partida")]
public class ConfiguracionPartida : ScriptableObject
{
    [Header("Tiempo")]
    [Tooltip("Segundos de juego que dura un ciclo. Al terminar se cobra el Tributo.")]
    [Min(10f)] public double duracionDelCicloSegundos = 120d;

    [Header("Ritmo de producción de la partida")]
    [Tooltip("Multiplica la producción base de todos los edificios. Acelera toda la partida por igual.")]
    [Min(0.01f)] public double ritmoDeProduccion = 3d;

    [Tooltip("Cada edificio produce esto más que el anterior, además de su producción base. Acorta la distancia entre edificios para que una partida recorra todos.")]
    [Min(1f)] public double aceleracionPorEdificio = 1.9d;

    [Header("Mantenimiento de edificios")]
    [Tooltip("Mantenimiento de una unidad del PRIMER edificio, como parte de su producción base (0.15 = 15 %).")]
    [Min(0f)] public double mantenimientoPrimerEdificio = 0.15d;

    [Tooltip("Lo mismo para el ÚLTIMO edificio. Los intermedios se reparten entre ambos valores.")]
    [Min(0f)] public double mantenimientoUltimoEdificio = 0.6d;

    [Tooltip("Cada mejora local multiplica el mantenimiento por esto (la producción se multiplica por 2).")]
    [Min(1f)] public double crecimientoMantenimientoPorMejora = 1.6d;

    [Tooltip("Parte del mantenimiento que se sigue pagando con el edificio suspendido (0.25 = 25 %).")]
    [Range(0f, 1f)] public double mantenimientoSuspendido = 0.25d;

    [Header("Venta, crédito y deuda")]
    [Tooltip("Parte del costo que se recupera al vender un edificio (0.5 = la mitad).")]
    [Range(0f, 1f)] public double reembolsoPorVenta = 0.5d;

    [Tooltip("Límite de crédito, como parte del valor de reventa de todos los edificios.")]
    [Min(0f)] public double limiteDeCreditoSobreActivos = 0.5d;

    [Tooltip("Interés que acumula la deuda en cada ciclo (0.10 = 10 %).")]
    [Min(0f)] public double interesPorCiclo = 0.10d;

    [Header("Círculos del infierno")]
    public List<DefinicionCirculo> circulos = new List<DefinicionCirculo>();

    [Header("Legado (puntuación al terminar)")]
    [Tooltip("Legado por cada Círculo conquistado más allá del primero.")]
    [Min(0)] public int legadoPorCirculo = 10;

    [Tooltip("Se gana 1 de Legado por cada tantos ciclos completados.")]
    [Min(1)] public int ciclosPorPuntoDeLegado = 4;

    [Tooltip("Legado extra por conquistar todo el infierno.")]
    [Min(0)] public int legadoPorConquista = 50;

    /// <summary>Rellena los Círculos con los valores provisionales del prototipo.</summary>
    public void RestablecerCirculosPorDefecto()
    {
        circulos = new List<DefinicionCirculo>
        {
            new DefinicionCirculo { ultimoOrdenDeEdificio = 5, tasaDeTributoInicial = 0.10d, crecimientoDeTributoPorCiclo = 1.12d, costoDeExpansion = 2.52e6d, edificiosRequeridos = 40 },
            new DefinicionCirculo { ultimoOrdenDeEdificio = 10, tasaDeTributoInicial = 0.12d, crecimientoDeTributoPorCiclo = 1.12d, costoDeExpansion = 5.4e11d, edificiosRequeridos = 150 },
            new DefinicionCirculo { ultimoOrdenDeEdificio = 15, tasaDeTributoInicial = 0.14d, crecimientoDeTributoPorCiclo = 1.12d, costoDeExpansion = 6e17d, edificiosRequeridos = 320 },
            new DefinicionCirculo { ultimoOrdenDeEdificio = 21, tasaDeTributoInicial = 0.16d, crecimientoDeTributoPorCiclo = 1.12d, costoDeExpansion = 4.32e24d, edificiosRequeridos = 520 }
        };
    }

    /// <summary>Convierte el asset en las reglas que entiende el motor de la partida.</summary>
    public ParametrosPartida CrearParametros()
    {
        if (circulos == null || circulos.Count == 0)
        {
            RestablecerCirculosPorDefecto();
        }

        var parametros = new ParametrosPartida
        {
            duracionDelCiclo = Math.Max(10d, duracionDelCicloSegundos),
            interesPorCiclo = Math.Max(0d, interesPorCiclo),
            limiteDeCreditoSobreActivos = Math.Max(0d, limiteDeCreditoSobreActivos),
            legadoPorCirculo = legadoPorCirculo,
            ciclosPorPuntoDeLegado = Math.Max(1, ciclosPorPuntoDeLegado),
            legadoPorConquista = legadoPorConquista,
            circulos = new ParametrosCirculo[circulos.Count]
        };

        for (int i = 0; i < circulos.Count; i++)
        {
            DefinicionCirculo c = circulos[i] ?? new DefinicionCirculo();

            parametros.circulos[i] = new ParametrosCirculo
            {
                ultimoOrdenDeEdificio = c.ultimoOrdenDeEdificio,
                tasaDeTributoInicial = c.tasaDeTributoInicial,
                crecimientoDeTributoPorCiclo = Math.Max(1d, c.crecimientoDeTributoPorCiclo),
                costoDeExpansion = c.costoDeExpansion,
                edificiosRequeridos = c.edificiosRequeridos
            };
        }

        return parametros;
    }
}
