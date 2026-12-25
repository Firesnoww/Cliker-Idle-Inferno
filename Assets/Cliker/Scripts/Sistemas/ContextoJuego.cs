using System;
using UnityEngine;

/// <summary>
/// Cualquier sistema cuyo progreso deba guardarse. Gestor_Guardado recorre
/// todos los que tenga asignados: les pide su estado al guardar y se lo
/// devuelve al cargar. Así, añadir un sistema nuevo al guardado no obliga a
/// tocar Gestor_Guardado.
///
/// OJO: RestaurarEstado se llama desde el Awake de Gestor_Guardado, que corre
/// ANTES que el Awake/Start de los demás. Debe limitarse a copiar datos a
/// campos propios, sin depender de otros componentes.
/// </summary>
public interface IGuardable
{
    void CapturarEstado(DatosGuardadoJuego datos);
    void RestaurarEstado(DatosGuardadoJuego datos);

    /// <summary>Se dispara cuando cambia algo que merece guardarse.</summary>
    event Action OnEstadoCambiado;
}

/// <summary>
/// ContextoJuego
///
/// Reúne en un solo componente las referencias a todos los gestores del
/// juego. Cada panel de interfaz y cada gestor recibe UNA referencia a este
/// contexto en lugar de una por cada sistema, lo que deja la escena mucho
/// más fácil de cablear y de reordenar.
///
/// No es un singleton ni una búsqueda global: sigue siendo una referencia
/// explícita asignada en el Inspector, como el resto del proyecto.
///
/// También es el único lugar que traduce una MetricaJuego a su valor real,
/// para que mejoras y logros compartan exactamente las mismas condiciones.
/// </summary>
public class ContextoJuego : MonoBehaviour
{
    [Header("Gestores del juego")]
    [SerializeField] private Gestor_Economia economia;
    [SerializeField] private Gestor_Guardado guardado;
    [SerializeField] private Gestor_Mejoras mejoras;
    [SerializeField] private Gestor_Prestigio prestigio;
    [SerializeField] private Gestor_Gacha gacha;
    [SerializeField] private Gestor_Eventos eventos;
    [SerializeField] private Gestor_Logros logros;
    [SerializeField] private Gestor_Estadisticas estadisticas;
    [SerializeField] private Gestor_Offline offline;
    [SerializeField] private Gestor_Opciones opciones;
    [SerializeField] private Gestor_Audio sonido;
    [SerializeField] private Gestor_Partida partida;

    public Gestor_Economia Economia => economia;
    public Gestor_Guardado Guardado => guardado;
    public Gestor_Mejoras Mejoras => mejoras;
    public Gestor_Prestigio Prestigio => prestigio;
    public Gestor_Gacha Gacha => gacha;
    public Gestor_Eventos Eventos => eventos;
    public Gestor_Logros Logros => logros;
    public Gestor_Estadisticas Estadisticas => estadisticas;
    public Gestor_Offline Offline => offline;
    public Gestor_Opciones Opciones => opciones;
    public Gestor_Audio Sonido => sonido;

    /// <summary>Partida del roguelite. Si existe, el juego funciona con Tributo, deuda y bancarrota.</summary>
    public Gestor_Partida Partida => partida;

    /// <summary>Atajo al sistema de bonificaciones, que vive en Gestor_Economia.</summary>
    public SistemaModificadores Modificadores => economia != null ? economia.Modificadores : null;

    /// <summary>Indica si una condición (de mejora o de logro) ya se cumple.</summary>
    public bool Cumple(Condicion condicion)
    {
        return ObtenerMetrica(condicion.metrica, condicion.objetivoId) >= condicion.valor;
    }

    /// <summary>
    /// Valor actual de una métrica del juego. Un gestor sin asignar hace que
    /// sus métricas valgan 0, en lugar de romper.
    /// </summary>
    public double ObtenerMetrica(MetricaJuego metrica, int objetivoId = 0)
    {
        switch (metrica)
        {
            case MetricaJuego.AgoniaActual:
                return economia != null ? economia.Agonia : 0d;

            case MetricaJuego.AgoniaHistoricaVida:
                return economia != null ? economia.AgoniaHistorica : 0d;

            case MetricaJuego.AgoniaTodasLasVidas:
                return economia != null ? economia.AgoniaTodasLasVidas : 0d;

            case MetricaJuego.ProduccionPorSegundo:
                return economia != null ? economia.ProduccionTotalPorSegundo : 0d;

            case MetricaJuego.CantidadTotalEdificios:
                return economia != null ? economia.ObtenerCantidadTotalEdificios() : 0d;

            case MetricaJuego.CantidadDeEdificio:
            case MetricaJuego.TiposDeEdificio:
            case MetricaJuego.MejorasLocales:
                return ContarEnEdificios(metrica, objetivoId);

            case MetricaJuego.NivelesInfraestructura:
                return ContarNivelesInfraestructura();

            case MetricaJuego.ClicsTotales:
                return estadisticas != null ? estadisticas.ClicsTotales : 0d;

            case MetricaJuego.AgoniaPorClics:
                return estadisticas != null ? estadisticas.AgoniaPorClics : 0d;

            case MetricaJuego.EventosClicados:
                return estadisticas != null ? estadisticas.EventosClicados : 0d;

            case MetricaJuego.HorasJugadas:
                return estadisticas != null ? estadisticas.SegundosJugados / 3600d : 0d;

            case MetricaJuego.VecesPrestigio:
                return prestigio != null ? prestigio.VecesPrestigio : 0d;

            case MetricaJuego.AlmasTotales:
                return prestigio != null ? prestigio.AlmasTotales : 0d;

            case MetricaJuego.TiradasGacha:
                return gacha != null ? gacha.TiradasTotales : 0d;

            case MetricaJuego.AspectosDistintos:
                return gacha != null ? gacha.AspectosDistintos : 0d;

            case MetricaJuego.LogrosObtenidos:
                return logros != null ? logros.CantidadObtenidos : 0d;

            case MetricaJuego.MejorasGenerales:
                return mejoras != null ? mejoras.CantidadCompradas : 0d;

            default:
                return 0d;
        }
    }

    private double ContarEnEdificios(MetricaJuego metrica, int objetivoId)
    {
        if (economia == null)
        {
            return 0d;
        }

        double total = 0d;

        foreach (Productor productor in economia.ProductoresRegistrados)
        {
            if (productor == null)
            {
                continue;
            }

            switch (metrica)
            {
                case MetricaJuego.CantidadDeEdificio:
                    if (productor.Id == objetivoId)
                    {
                        return productor.CantidadEdificios;
                    }
                    break;

                case MetricaJuego.TiposDeEdificio:
                    if (productor.CantidadEdificios > 0)
                    {
                        total += 1d;
                    }
                    break;

                case MetricaJuego.MejorasLocales:
                    total += productor.NivelMejoraLocal;
                    break;
            }
        }

        return total;
    }

    private double ContarNivelesInfraestructura()
    {
        if (economia == null)
        {
            return 0d;
        }

        double total = 0d;

        foreach (Infraestructura infraestructura in economia.InfraestructurasRegistradas)
        {
            if (infraestructura != null)
            {
                total += infraestructura.NivelActual;
            }
        }

        return total;
    }
}
