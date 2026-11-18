using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestor_Prestigio
///
/// Gestiona el prestigio del juego: "renacer" reinicia la vida actual
/// (Agonía, edificios, Infraestructura y mejoras generales) a cambio de
/// almas permanentes.
///
/// Hay dos números de almas, y conviene no confundirlos:
/// - AlmasTotales: todas las obtenidas alguna vez. Nunca baja. De ellas sale
///   el bono de producción, así que gastar almas NO reduce ese bono.
/// - AlmasDisponibles: las que quedan por gastar en mejoras permanentes.
///
/// Sobreviven a un renacimiento: almas, mejoras permanentes, gacha, logros y
/// estadísticas.
/// </summary>
public class Gestor_Prestigio : MonoBehaviour, IFuenteModificadores, IGuardable
{
    [Tooltip("Asset con la fórmula de almas y las mejoras permanentes.")]
    [SerializeField] private ConfiguracionPrestigio configuracion;

    [SerializeField] private ContextoJuego contexto;

    private double almasDisponibles;
    private double almasTotales;
    private int vecesPrestigio;
    private readonly Dictionary<int, int> nivelesMejoras = new Dictionary<int, int>();

    /// <summary>Se dispara cuando cambian las almas o las mejoras permanentes.</summary>
    public event Action OnCambio;

    /// <summary>Se dispara al renacer, con las almas ganadas en ese renacimiento.</summary>
    public event Action<double> OnRenacer;

    public event Action OnEstadoCambiado;

    public double AlmasDisponibles => almasDisponibles;
    public double AlmasTotales => almasTotales;
    public int VecesPrestigio => vecesPrestigio;
    public ConfiguracionPrestigio Configuracion => configuracion;

    /// <summary>Multiplicador de producción que dan las almas obtenidas (1 = sin bono).</summary>
    public double MultiplicadorPorAlmas => configuracion != null ? 1d + almasTotales * configuracion.bonoProduccionPorAlma : 1d;

    private void Start()
    {
        if (configuracion == null || contexto == null || contexto.Economia == null)
        {
            Debug.LogError("Gestor_Prestigio: falta asignar la configuración o el contexto.", this);
            enabled = false;
            return;
        }

        contexto.Economia.Modificadores.RegistrarFuente(this);
    }

    private void OnDestroy()
    {
        if (contexto != null && contexto.Economia != null)
        {
            contexto.Economia.Modificadores.QuitarFuente(this);
        }
    }

    /// <summary>Almas que se ganarían si se renaciera ahora mismo.</summary>
    public double ObtenerAlmasGanables()
    {
        if (configuracion == null || contexto == null || contexto.Economia == null)
        {
            return 0d;
        }

        double alcanzables = configuracion.CalcularAlmasAlcanzables(
            contexto.Economia.AgoniaTodasLasVidas,
            contexto.Economia.Modificadores.Multiplicador(Estadistica.GananciaAlmas));

        return Math.Max(0d, alcanzables - almasTotales);
    }

    /// <summary>Agonía (de todas las vidas) que falta para ganar una alma más al renacer.</summary>
    public double ObtenerAgoniaParaSiguienteAlma()
    {
        if (configuracion == null || contexto == null || contexto.Economia == null)
        {
            return double.PositiveInfinity;
        }

        double objetivo = almasTotales + ObtenerAlmasGanables() + 1d;
        double necesaria = configuracion.CalcularAgoniaParaAlmas(objetivo, contexto.Economia.Modificadores.Multiplicador(Estadistica.GananciaAlmas));

        return Math.Max(0d, necesaria - contexto.Economia.AgoniaTodasLasVidas);
    }

    public bool PuedeRenacer() => ObtenerAlmasGanables() >= 1d;

    /// <summary>
    /// Renace: entrega las almas ganables, regala óbolos y reinicia la vida.
    /// Devuelve false si todavía no hay ninguna alma que ganar.
    /// </summary>
    public bool Renacer()
    {
        double ganadas = ObtenerAlmasGanables();

        if (ganadas < 1d)
        {
            return false;
        }

        almasTotales += ganadas;
        almasDisponibles += ganadas;
        vecesPrestigio++;

        if (contexto.Gacha != null)
        {
            contexto.Gacha.AgregarObolos(configuracion.obolosPorRenacer);
        }

        // Primero se marcan las bonificaciones y después se reinicia la vida,
        // para que el primer cálculo de producción tras renacer ya use el
        // bono nuevo de almas.
        contexto.Economia.Modificadores.MarcarSucio();
        contexto.Economia.ReiniciarPorPrestigio();

        OnRenacer?.Invoke(ganadas);
        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();

        return true;
    }

    public int ObtenerNivel(DefinicionMejoraPrestigio mejora)
    {
        return mejora != null && nivelesMejoras.TryGetValue(mejora.id, out int nivel) ? nivel : 0;
    }

    public bool EstaAlMaximo(DefinicionMejoraPrestigio mejora)
    {
        return mejora == null || ObtenerNivel(mejora) >= mejora.nivelMaximo;
    }

    /// <summary>Costo en almas del siguiente nivel de una mejora permanente.</summary>
    public double ObtenerCosto(DefinicionMejoraPrestigio mejora)
    {
        return EstaAlMaximo(mejora) ? double.PositiveInfinity : mejora.ObtenerCosto(ObtenerNivel(mejora));
    }

    /// <summary>Intenta comprar el siguiente nivel de una mejora permanente con almas disponibles.</summary>
    public bool ComprarMejora(DefinicionMejoraPrestigio mejora)
    {
        if (EstaAlMaximo(mejora))
        {
            return false;
        }

        double costo = ObtenerCosto(mejora);

        if (almasDisponibles < costo)
        {
            return false;
        }

        almasDisponibles -= costo;
        nivelesMejoras[mejora.id] = ObtenerNivel(mejora) + 1;

        contexto.Economia.Modificadores.MarcarSucio();
        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();

        return true;
    }

    public void AportarModificadores(SistemaModificadores sistema)
    {
        if (configuracion == null)
        {
            return;
        }

        // El bono de almas es un multiplicador propio (no un porcentaje
        // sumado al resto) para que renacer siempre se note, por muchas
        // otras bonificaciones que tenga el jugador.
        if (almasTotales > 0d)
        {
            sistema.Agregar(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, MultiplicadorPorAlmas));
        }

        foreach (DefinicionMejoraPrestigio mejora in configuracion.mejoras)
        {
            int nivel = ObtenerNivel(mejora);

            if (nivel > 0)
            {
                sistema.Agregar(mejora.efecto, nivel);
            }
        }
    }

    public void CapturarEstado(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();

        datos.prestigio.almasDisponibles = ValorEconomico.ATexto(almasDisponibles);
        datos.prestigio.almasTotales = ValorEconomico.ATexto(almasTotales);
        datos.prestigio.vecesPrestigio = vecesPrestigio;
        datos.prestigio.mejoras.Clear();

        foreach (KeyValuePair<int, int> par in nivelesMejoras)
        {
            if (par.Value > 0)
            {
                datos.prestigio.mejoras.Add(new DatosNivelGuardado { id = par.Key, nivel = par.Value });
            }
        }
    }

    public void RestaurarEstado(DatosGuardadoJuego datos)
    {
        nivelesMejoras.Clear();
        almasDisponibles = 0d;
        almasTotales = 0d;
        vecesPrestigio = 0;

        if (datos == null || datos.prestigio == null)
        {
            return;
        }

        almasTotales = ValorEconomico.DesdeTexto(datos.prestigio.almasTotales);
        almasDisponibles = Math.Min(almasTotales, ValorEconomico.DesdeTexto(datos.prestigio.almasDisponibles));
        vecesPrestigio = Mathf.Max(0, datos.prestigio.vecesPrestigio);

        if (datos.prestigio.mejoras == null)
        {
            return;
        }

        foreach (DatosNivelGuardado guardado in datos.prestigio.mejoras)
        {
            if (guardado == null || guardado.nivel <= 0)
            {
                continue;
            }

            // El nivel se recorta contra el máximo actual del diseño, por si
            // se redujo después de guardar la partida.
            int maximo = int.MaxValue;

            if (configuracion != null)
            {
                DefinicionMejoraPrestigio definicion = configuracion.mejoras.Find(m => m != null && m.id == guardado.id);

                if (definicion != null)
                {
                    maximo = definicion.nivelMaximo;
                }
            }

            nivelesMejoras[guardado.id] = Mathf.Min(guardado.nivel, maximo);
        }
    }
}
