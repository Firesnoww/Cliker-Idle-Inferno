using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// UI_BotonClick
///
/// El botón grande del juego: cada pulsación da Agonía. Además de avisar a
/// Gestor_Economia, da la respuesta visual del clic: el botón se encoge un
/// instante y sale un número flotante ("+12") desde donde se pulsó.
///
/// Recibe la pulsación con IPointerClickHandler en vez de con un Button para
/// conocer el punto exacto del clic sin depender de ningún sistema de entrada
/// concreto. Necesita una Image (con Raycast Target) en este mismo objeto.
/// </summary>
public class UI_BotonClick : MonoBehaviour, IPointerClickHandler
{
    [SerializeField] private Gestor_Economia gestorEconomia;

    [Header("Número flotante")]
    [Tooltip("Prefab del número que sale al hacer clic. Si se deja vacío, no salen números.")]
    [SerializeField] private UI_TextoFlotante prefabTextoFlotante;

    [Tooltip("Capa donde se crean los números flotantes (debe estar por encima del botón).")]
    [SerializeField] private RectTransform capaFlotantes;

    [Tooltip("Máximo de números flotantes vivos a la vez.")]
    [SerializeField, Min(1)] private int maximoFlotantes = 24;

    [Header("Animación de pulsación")]
    [Tooltip("Objeto que se encoge al pulsar (normalmente el arte del botón). Si se deja vacío, se usa este mismo objeto.")]
    [SerializeField] private RectTransform objetoAnimado;

    [Tooltip("Escala a la que baja el botón en el momento de pulsar.")]
    [SerializeField, Range(0.5f, 1f)] private float escalaAlPulsar = 0.92f;

    [Tooltip("Velocidad a la que recupera su tamaño.")]
    [SerializeField, Min(1f)] private float velocidadRecuperacion = 14f;

    private readonly List<UI_TextoFlotante> flotantes = new List<UI_TextoFlotante>();
    private int siguienteFlotante;

    private void Awake()
    {
        if (objetoAnimado == null)
        {
            objetoAnimado = (RectTransform)transform;
        }
    }

    private void Update()
    {
        if (objetoAnimado.localScale.x < 0.999f)
        {
            objetoAnimado.localScale = Vector3.Lerp(objetoAnimado.localScale, Vector3.one, Time.unscaledDeltaTime * velocidadRecuperacion);
        }
    }

    public void OnPointerClick(PointerEventData datos)
    {
        if (gestorEconomia == null)
        {
            return;
        }

        double ganado = gestorEconomia.ObtenerAgoniaPorClick();
        gestorEconomia.HacerClickManual();

        objetoAnimado.localScale = Vector3.one * escalaAlPulsar;

        MostrarFlotante("+" + FormateadorNumeros.FormatearNumero(ganado, 1), datos);
    }

    private void MostrarFlotante(string texto, PointerEventData datos)
    {
        if (prefabTextoFlotante == null || capaFlotantes == null)
        {
            return;
        }

        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(capaFlotantes, datos.position, datos.pressEventCamera, out Vector2 posicion))
        {
            return;
        }

        // Los números se reutilizan en círculo en lugar de crearse y
        // destruirse en cada clic, que a 10 clics por segundo generaría
        // basura de memoria constantemente.
        if (flotantes.Count < maximoFlotantes)
        {
            flotantes.Add(Instantiate(prefabTextoFlotante, capaFlotantes));
        }

        UI_TextoFlotante flotante = flotantes[siguienteFlotante % flotantes.Count];
        siguienteFlotante = (siguienteFlotante + 1) % maximoFlotantes;

        flotante.Mostrar(texto, posicion + new Vector2(Random.Range(-30f, 30f), 20f));
    }
}
