using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_Pestanas
///
/// Controla un grupo de pestañas: cada botón muestra su panel y oculta los
/// demás. Sustituye a conectar a mano varios SetActive en el OnClick de cada
/// botón (que se rompe en cuanto se añade una pestaña nueva).
///
/// El botón de la posición N abre el panel de la posición N. Puede haber
/// botones repartidos por distintas zonas de la pantalla: solo importa el
/// orden de las dos listas.
/// </summary>
public class UI_Pestanas : MonoBehaviour
{
    [Tooltip("Botones de las pestañas, en el mismo orden que 'paneles'.")]
    [SerializeField] private Button[] botones;

    [Tooltip("Paneles que abre cada botón, en el mismo orden que 'botones'.")]
    [SerializeField] private GameObject[] paneles;

    [Tooltip("Pestaña que se muestra al empezar.")]
    [SerializeField] private int pestanaInicial;

    [Header("Color del botón según esté o no su pestaña abierta")]
    [SerializeField] private Color colorActivo = new Color(0.85f, 0.35f, 0.15f, 1f);
    [SerializeField] private Color colorInactivo = new Color(0.25f, 0.2f, 0.22f, 1f);

    /// <summary>Índice de la pestaña abierta ahora mismo.</summary>
    public int Actual { get; private set; } = -1;

    private void Awake()
    {
        if (botones == null)
        {
            return;
        }

        for (int i = 0; i < botones.Length; i++)
        {
            if (botones[i] == null)
            {
                continue;
            }

            int indice = i;
            botones[i].onClick.AddListener(() => Mostrar(indice));
        }
    }

    private void Start()
    {
        Mostrar(pestanaInicial);
    }

    /// <summary>Abre la pestaña indicada y cierra las demás.</summary>
    public void Mostrar(int indice)
    {
        if (paneles == null || indice < 0 || indice >= paneles.Length)
        {
            return;
        }

        Actual = indice;

        for (int i = 0; i < paneles.Length; i++)
        {
            if (paneles[i] != null && paneles[i].activeSelf != (i == indice))
            {
                paneles[i].SetActive(i == indice);
            }

            if (botones != null && i < botones.Length && botones[i] != null && botones[i].targetGraphic != null)
            {
                botones[i].targetGraphic.color = i == indice ? colorActivo : colorInactivo;
            }
        }
    }
}
