using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// UI_PanelEstadisticas
///
/// Escribe en un único texto todas las estadísticas del jugador (una por
/// línea). Se refresca un par de veces por segundo y solo mientras el panel
/// está abierto.
///
/// Para añadir una línea nueva basta con añadir su clave "stats.*" en
/// textos.txt y una llamada a Linea() aquí.
/// </summary>
public class UI_PanelEstadisticas : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;
    [SerializeField] private TMP_Text textoEstadisticas;

    private const float SEGUNDOS_ENTRE_REFRESCOS = 0.5f;

    private readonly StringBuilder constructor = new StringBuilder();
    private float tiempoHastaRefresco;

    private void OnEnable()
    {
        tiempoHastaRefresco = 0f;
    }

    private void Update()
    {
        tiempoHastaRefresco -= Time.unscaledDeltaTime;

        if (tiempoHastaRefresco > 0f || contexto == null || contexto.Economia == null || textoEstadisticas == null)
        {
            return;
        }

        tiempoHastaRefresco = SEGUNDOS_ENTRE_REFRESCOS;
        constructor.Length = 0;

        Gestor_Economia economia = contexto.Economia;

        Linea("stats.agonia_vida", Numero(economia.AgoniaHistorica));
        Linea("stats.agonia_total", Numero(economia.AgoniaTodasLasVidas));
        Linea("stats.produccion", Numero(economia.ProduccionTotalPorSegundo));
        Linea("stats.por_clic", Numero(economia.ObtenerAgoniaPorClick()));
        Linea("stats.edificios", economia.ObtenerCantidadTotalEdificios());
        Linea("stats.multiplicador", Numero(economia.Modificadores.Multiplicador(Estadistica.ProduccionGlobal)));

        if (contexto.Estadisticas != null)
        {
            Linea("stats.mejor_produccion", Numero(contexto.Estadisticas.MejorProduccionPorSegundo));
            Linea("stats.clics", Numero(contexto.Estadisticas.ClicsTotales));
            Linea("stats.agonia_clics", Numero(contexto.Estadisticas.AgoniaPorClics));
            Linea("stats.eventos", contexto.Estadisticas.EventosClicados);
            Linea("stats.tiempo", FormateadorNumeros.FormatearTiempo(contexto.Estadisticas.SegundosJugados));
        }

        if (contexto.Mejoras != null)
        {
            Linea("stats.mejoras", contexto.Mejoras.CantidadCompradas);
        }

        if (contexto.Prestigio != null)
        {
            Linea("stats.renacimientos", contexto.Prestigio.VecesPrestigio);
            Linea("stats.almas", Numero(contexto.Prestigio.AlmasTotales));
        }

        if (contexto.Gacha != null)
        {
            Linea("stats.tiradas", contexto.Gacha.TiradasTotales);
            Linea("stats.aspectos", contexto.Gacha.AspectosDistintos);
        }

        if (contexto.Logros != null)
        {
            Linea("stats.logros", contexto.Logros.CantidadObtenidos + "/" + contexto.Logros.CantidadTotal);
        }

        if (contexto.Offline != null)
        {
            Linea("stats.offline", Numero(contexto.Offline.Eficiencia * 100d), Numero(contexto.Offline.HorasMaximas));
        }

        string texto = constructor.ToString();

        if (textoEstadisticas.text != texto)
        {
            textoEstadisticas.text = texto;
        }
    }

    private void Linea(string clave, params object[] valores)
    {
        if (constructor.Length > 0)
        {
            constructor.Append('\n');
        }

        constructor.Append(Loc.T(clave, valores));
    }

    private static string Numero(double valor)
    {
        return FormateadorNumeros.FormatearNumero(valor, 2);
    }
}
