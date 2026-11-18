using System;
using UnityEngine;

/// <summary>
/// Números del juego que se pueden usar como condición: para revelar una
/// mejora general o para conceder un logro. Los traduce a un valor real
/// ContextoJuego.ObtenerMetrica().
///
/// IMPORTANTE: los assets guardan el número, no el nombre. Añade métricas
/// nuevas SIEMPRE AL FINAL y no reordenes las existentes.
/// </summary>
public enum MetricaJuego
{
    AgoniaActual = 0,
    AgoniaHistoricaVida = 1,
    AgoniaTodasLasVidas = 2,
    ProduccionPorSegundo = 3,
    CantidadTotalEdificios = 4,
    /// <summary>Unidades de UN edificio concreto (objetivoId = id del edificio).</summary>
    CantidadDeEdificio = 5,
    /// <summary>Cuántos edificios distintos tienen al menos una unidad.</summary>
    TiposDeEdificio = 6,
    ClicsTotales = 7,
    AgoniaPorClics = 8,
    VecesPrestigio = 9,
    AlmasTotales = 10,
    EventosClicados = 11,
    TiradasGacha = 12,
    AspectosDistintos = 13,
    LogrosObtenidos = 14,
    NivelesInfraestructura = 15,
    MejorasLocales = 16,
    HorasJugadas = 17,
    MejorasGenerales = 18
}

/// <summary>Condición "esta métrica ha llegado a este valor".</summary>
[Serializable]
public struct Condicion
{
    public MetricaJuego metrica;

    [Tooltip("Solo para CantidadDeEdificio: id del edificio. En el resto se ignora.")]
    public int objetivoId;

    public double valor;

    public Condicion(MetricaJuego metrica, double valor, int objetivoId = 0)
    {
        this.metrica = metrica;
        this.valor = valor;
        this.objetivoId = objetivoId;
    }
}

/// <summary>
/// Una mejora general: se compra una sola vez con Agonía y aplica sus
/// efectos hasta el siguiente renacimiento. Vive dentro de CatalogoMejoras.
/// </summary>
[Serializable]
public class DefinicionMejora
{
    [Tooltip("ID único. Es la clave con la que se guarda la compra: no lo cambies una vez publicado.")]
    public int id;

    [Tooltip("Nombre por defecto. Se puede traducir en textos.txt con la clave 'mejora.<id>'.")]
    public string nombre;

    public Sprite icono;

    [Tooltip("Costo en Agonía.")]
    public double costo;

    [Tooltip("La mejora aparece en la lista cuando se cumple esta condición.")]
    public Condicion condicion;

    [Tooltip("Bonificaciones que da. La descripción se genera sola a partir de ellas.")]
    public Modificador[] efectos;
}

/// <summary>Un logro: se concede solo, una vez, cuando se cumple su condición.</summary>
[Serializable]
public class DefinicionLogro
{
    [Tooltip("ID único. Es la clave con la que se guarda: no lo cambies una vez publicado.")]
    public int id;

    [Tooltip("Nombre por defecto. Se puede traducir en textos.txt con la clave 'logro.<id>'.")]
    public string nombre;

    public Sprite icono;

    public Condicion condicion;
}

/// <summary>Rareza de un aspecto del gacha, de más común a más raro.</summary>
public enum Rareza
{
    Comun = 0,
    Raro = 1,
    Epico = 2,
    Legendario = 3
}

/// <summary>Pecado capital al que pertenece un aspecto. Solo es temático: agrupa y da color.</summary>
public enum Pecado
{
    Soberbia = 0,
    Avaricia = 1,
    Lujuria = 2,
    Envidia = 3,
    Gula = 4,
    Ira = 5,
    Pereza = 6
}

/// <summary>
/// Un aspecto del gacha: se obtiene en las tiradas, sube de nivel con copias
/// repetidas y da sus efectos SOLO mientras está equipado.
/// </summary>
[Serializable]
public class DefinicionAspecto
{
    [Tooltip("ID único. Es la clave con la que se guarda: no lo cambies una vez publicado.")]
    public int id;

    [Tooltip("Nombre por defecto. Se puede traducir en textos.txt con la clave 'aspecto.<id>'.")]
    public string nombre;

    public Pecado pecado;
    public Rareza rareza;
    public Sprite icono;

    [Tooltip("Efectos a nivel 1. Cada nivel extra los aumenta según 'escalaPorNivel' del catálogo.")]
    public Modificador[] efectos;
}

/// <summary>
/// Una mejora permanente de prestigio: se compra con almas, tiene niveles y
/// no se pierde al renacer. Vive dentro de ConfiguracionPrestigio.
/// </summary>
[Serializable]
public class DefinicionMejoraPrestigio
{
    [Tooltip("ID único. Es la clave con la que se guarda: no lo cambies una vez publicado.")]
    public int id;

    [Tooltip("Nombre por defecto. Se puede traducir en textos.txt con la clave 'prestigio.<id>'.")]
    public string nombre;

    public Sprite icono;

    [Tooltip("Costo en almas del primer nivel.")]
    public double costoBase = 1d;

    [Tooltip("Cuánto se multiplica el costo en cada nivel siguiente.")]
    public double multiplicadorCosto = 2d;

    public int nivelMaximo = 10;

    [Tooltip("Efecto de UN nivel. Se repite por cada nivel comprado.")]
    public Modificador efecto;

    /// <summary>Costo en almas del nivel siguiente al indicado (nivelActual = niveles ya comprados).</summary>
    public double ObtenerCosto(int nivelActual)
    {
        return Math.Ceiling(costoBase * Math.Pow(multiplicadorCosto, nivelActual));
    }
}
