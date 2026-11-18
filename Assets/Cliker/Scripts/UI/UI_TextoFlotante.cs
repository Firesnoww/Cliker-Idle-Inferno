using TMPro;
using UnityEngine;

/// <summary>
/// UI_TextoFlotante
///
/// Un número que sube y se desvanece (el "+12" de cada clic). Cuando termina
/// se desactiva, y UI_BotonClick lo reutiliza para el siguiente clic.
/// </summary>
public class UI_TextoFlotante : MonoBehaviour
{
    [SerializeField] private TMP_Text texto;

    [Tooltip("Segundos que tarda en desaparecer.")]
    [SerializeField, Min(0.1f)] private float duracion = 0.9f;

    [Tooltip("Velocidad de subida, en unidades del Canvas por segundo.")]
    [SerializeField] private float velocidadSubida = 160f;

    private float tiempo;
    private Color colorBase = Color.white;
    private bool colorLeido;

    public void Mostrar(string contenido, Vector2 posicion)
    {
        if (texto == null)
        {
            return;
        }

        if (!colorLeido)
        {
            colorBase = texto.color;
            colorLeido = true;
        }

        tiempo = 0f;
        texto.text = contenido;
        texto.color = colorBase;
        ((RectTransform)transform).anchoredPosition = posicion;

        gameObject.SetActive(true);
        transform.SetAsLastSibling();
    }

    private void Update()
    {
        tiempo += Time.unscaledDeltaTime;

        var rect = (RectTransform)transform;
        rect.anchoredPosition += Vector2.up * (velocidadSubida * Time.unscaledDeltaTime);

        float progreso = Mathf.Clamp01(tiempo / duracion);
        Color color = colorBase;
        color.a = colorBase.a * (1f - progreso * progreso);
        texto.color = color;

        if (progreso >= 1f)
        {
            gameObject.SetActive(false);
        }
    }
}
