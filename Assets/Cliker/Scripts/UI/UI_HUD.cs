using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_HUD
///
/// Datos siempre visibles que no pertenecen a ningún panel: Agonía por clic,
/// almas, óbolos, efectos temporales activos y el selector de cuántas
/// unidades compra cada pulsación (x1, x10, x100, Máx).
///
/// La Agonía y la producción por segundo NO se escriben aquí: las sigue
/// escribiendo Gestor_Economia en sus propios textos, como hasta ahora.
///
/// Todas las referencias son opcionales: se puede quitar cualquier texto de
/// la escena sin tocar este script.
/// </summary>
public class UI_HUD : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Header("Textos (opcionales)")]
    [SerializeField] private TMP_Text textoPorClick;
    [SerializeField] private TMP_Text textoAlmas;
    [SerializeField] private TMP_Text textoObolos;

    [Tooltip("Lista de efectos temporales activos (frenesí, furia de clics) con su cuenta atrás.")]
    [SerializeField] private TMP_Text textoBuffs;

    [Header("Selector de cantidad de compra")]
    [Tooltip("Botones del selector, en el mismo orden que 'cantidades'.")]
    [SerializeField] private Button[] botonesCantidad;

    [Tooltip("Unidades que compra cada botón. 0 = Máx.")]
    [SerializeField] private int[] cantidades = { 1, 10, 100, 0 };

    [SerializeField] private Color colorCantidadActiva = new Color(0.85f, 0.35f, 0.15f, 1f);
    [SerializeField] private Color colorCantidadInactiva = new Color(0.25f, 0.2f, 0.22f, 1f);

    private const float SEGUNDOS_ENTRE_REFRESCOS = 0.15f;

    private readonly StringBuilder constructor = new StringBuilder();
    private float tiempoHastaRefresco;

    private void Awake()
    {
        if (botonesCantidad == null)
        {
            return;
        }

        for (int i = 0; i < botonesCantidad.Length; i++)
        {
            if (botonesCantidad[i] == null || i >= cantidades.Length)
            {
                continue;
            }

            int cantidad = cantidades[i];
            botonesCantidad[i].onClick.AddListener(() => ElegirCantidad(cantidad));
        }
    }

    private void Start()
    {
        PintarSelector();
    }

    private void Update()
    {
        tiempoHastaRefresco -= Time.unscaledDeltaTime;

        if (tiempoHastaRefresco > 0f || contexto == null || contexto.Economia == null)
        {
            return;
        }

        tiempoHastaRefresco = SEGUNDOS_ENTRE_REFRESCOS;

        Escribir(textoPorClick, Loc.T("hud.por_clic", FormateadorNumeros.FormatearNumero(contexto.Economia.ObtenerAgoniaPorClick(), 1)));

        if (contexto.Prestigio != null && contexto.Partida == null)
        {
            Escribir(textoAlmas, Loc.T("hud.almas", FormateadorNumeros.FormatearNumero(contexto.Prestigio.AlmasDisponibles, 1)));
        }

        if (contexto.Gacha != null && contexto.Partida == null)
        {
            Escribir(textoObolos, Loc.T("hud.obolos", contexto.Gacha.Obolos));
        }

        EscribirBuffs();
    }

    private void EscribirBuffs()
    {
        if (textoBuffs == null)
        {
            return;
        }

        constructor.Length = 0;

        if (contexto.Eventos != null)
        {
            foreach (BuffActivo buff in contexto.Eventos.Buffs)
            {
                if (constructor.Length > 0)
                {
                    constructor.Append('\n');
                }

                constructor.Append(Loc.T("evento." + buff.tipo + ".activo", FormateadorNumeros.FormatearTiempo(buff.segundosRestantes)));
            }
        }

        Escribir(textoBuffs, constructor.ToString());
    }

    private void ElegirCantidad(int cantidad)
    {
        if (contexto != null && contexto.Economia != null)
        {
            contexto.Economia.CantidadCompra = cantidad;
        }

        PintarSelector();
    }

    private void PintarSelector()
    {
        if (botonesCantidad == null || contexto == null || contexto.Economia == null)
        {
            return;
        }

        for (int i = 0; i < botonesCantidad.Length && i < cantidades.Length; i++)
        {
            if (botonesCantidad[i] != null && botonesCantidad[i].targetGraphic != null)
            {
                botonesCantidad[i].targetGraphic.color = cantidades[i] == contexto.Economia.CantidadCompra ? colorCantidadActiva : colorCantidadInactiva;
            }
        }
    }

    private static void Escribir(TMP_Text destino, string texto)
    {
        if (destino != null && destino.text != texto)
        {
            destino.text = texto;
        }
    }
}
