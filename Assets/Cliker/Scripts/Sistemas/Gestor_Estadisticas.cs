using System;
using UnityEngine;

/// <summary>
/// Gestor_Estadisticas
///
/// Lleva los contadores históricos del jugador: clics, Agonía ganada a
/// clics, tiempo jugado, almas errantes atrapadas y mejor producción
/// alcanzada. No se pierden nunca (ni al renacer).
///
/// Sirven para el panel de Estadísticas y como condición de logros y mejoras.
/// No calcula economía: solo escucha eventos de otros gestores y cuenta.
/// </summary>
public class Gestor_Estadisticas : MonoBehaviour, IGuardable
{
    [SerializeField] private ContextoJuego contexto;

    private long clicsTotales;
    private double agoniaPorClics;
    private double segundosJugados;
    private int eventosClicados;
    private double mejorProduccionPorSegundo;

    public event Action OnEstadoCambiado;

    public long ClicsTotales => clicsTotales;
    public double AgoniaPorClics => agoniaPorClics;
    public double SegundosJugados => segundosJugados;
    public int EventosClicados => eventosClicados;
    public double MejorProduccionPorSegundo => mejorProduccionPorSegundo;

    private void Start()
    {
        if (contexto == null || contexto.Economia == null)
        {
            Debug.LogError("Gestor_Estadisticas: falta asignar el contexto.", this);
            enabled = false;
            return;
        }

        contexto.Economia.OnClickManual += AlHacerClic;

        if (contexto.Eventos != null)
        {
            contexto.Eventos.OnEventoResuelto += AlAtraparEvento;
        }
    }

    private void OnDestroy()
    {
        if (contexto == null)
        {
            return;
        }

        if (contexto.Economia != null)
        {
            contexto.Economia.OnClickManual -= AlHacerClic;
        }

        if (contexto.Eventos != null)
        {
            contexto.Eventos.OnEventoResuelto -= AlAtraparEvento;
        }
    }

    private void Update()
    {
        // Se limita cada frame para que suspender el equipo no cuente como horas jugadas.
        segundosJugados += Math.Min(Time.unscaledDeltaTime, 5f);

        double produccion = contexto.Economia.ProduccionTotalPorSegundo;

        if (produccion > mejorProduccionPorSegundo)
        {
            mejorProduccionPorSegundo = produccion;
        }
    }

    private void AlHacerClic(double agoniaGanada)
    {
        clicsTotales++;
        agoniaPorClics += agoniaGanada;
        OnEstadoCambiado?.Invoke();
    }

    private void AlAtraparEvento(TipoEvento tipo, double cantidad)
    {
        eventosClicados++;
        OnEstadoCambiado?.Invoke();
    }

    public void CapturarEstado(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();

        datos.estadisticas.clicsTotales = clicsTotales;
        datos.estadisticas.agoniaPorClics = ValorEconomico.ATexto(agoniaPorClics);
        datos.estadisticas.segundosJugados = segundosJugados;
        datos.estadisticas.eventosClicados = eventosClicados;
        datos.estadisticas.mejorProduccionPorSegundo = ValorEconomico.ATexto(mejorProduccionPorSegundo);
    }

    public void RestaurarEstado(DatosGuardadoJuego datos)
    {
        clicsTotales = 0;
        agoniaPorClics = 0d;
        segundosJugados = 0d;
        eventosClicados = 0;
        mejorProduccionPorSegundo = 0d;

        if (datos == null || datos.estadisticas == null)
        {
            return;
        }

        clicsTotales = Math.Max(0L, datos.estadisticas.clicsTotales);
        agoniaPorClics = ValorEconomico.DesdeTexto(datos.estadisticas.agoniaPorClics);
        segundosJugados = Math.Max(0d, datos.estadisticas.segundosJugados);
        eventosClicados = Mathf.Max(0, datos.estadisticas.eventosClicados);
        mejorProduccionPorSegundo = ValorEconomico.DesdeTexto(datos.estadisticas.mejorProduccionPorSegundo);
    }
}
