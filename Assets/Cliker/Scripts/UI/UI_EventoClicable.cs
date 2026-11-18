using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_EventoClicable
///
/// El ALMA ERRANTE en pantalla: un botón que late, y que se desvanece si
/// nadie lo pulsa a tiempo. Al pulsarlo avisa a Gestor_Eventos, que es quien
/// decide y entrega la recompensa.
///
/// Lo crea Gestor_Eventos a partir de su prefab; no hay que ponerlo a mano
/// en la escena.
/// </summary>
[RequireComponent(typeof(Button))]
public class UI_EventoClicable : MonoBehaviour
{
    [Tooltip("CanvasGroup para desvanecer el alma al final. Opcional.")]
    [SerializeField] private CanvasGroup grupo;

    [Tooltip("Cuánto crece y encoge al latir (0.1 = un 10%).")]
    [SerializeField, Range(0f, 0.5f)] private float amplitudLatido = 0.12f;

    [Tooltip("Latidos por segundo.")]
    [SerializeField, Min(0f)] private float velocidadLatido = 1.6f;

    /// <summary>Segundos finales durante los que se desvanece.</summary>
    private const float SEGUNDOS_DE_DESVANECIMIENTO = 2.5f;

    private Gestor_Eventos gestor;
    private float segundosRestantes;
    private float tiempo;

    public void Inicializar(Gestor_Eventos gestorEventos, float segundosVisible)
    {
        gestor = gestorEventos;
        segundosRestantes = segundosVisible;

        GetComponent<Button>().onClick.AddListener(AlPulsar);
    }

    private void Update()
    {
        tiempo += Time.unscaledDeltaTime;
        segundosRestantes -= Time.unscaledDeltaTime;

        transform.localScale = Vector3.one * (1f + Mathf.Sin(tiempo * velocidadLatido * 2f * Mathf.PI) * amplitudLatido);

        if (grupo != null)
        {
            grupo.alpha = Mathf.Clamp01(segundosRestantes / SEGUNDOS_DE_DESVANECIMIENTO);
        }

        if (segundosRestantes <= 0f)
        {
            if (gestor != null)
            {
                gestor.Desvanecer(this);
            }

            Destroy(gameObject);
        }
    }

    private void AlPulsar()
    {
        if (gestor != null)
        {
            gestor.Atrapar(this);
        }

        Destroy(gameObject);
    }
}
