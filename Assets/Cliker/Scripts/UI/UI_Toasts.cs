using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// UI_Toasts
///
/// Avisos breves que aparecen apilados en una esquina y se van solos
/// ("Logro conseguido", "Partida guardada", la recompensa de un alma
/// errante). No bloquean el juego ni requieren pulsar nada.
///
/// Cada aviso es una instancia de 'prefabAviso' dentro de 'contenedor' (un
/// VerticalLayoutGroup). El prefab solo necesita un TMP_Text en él o en un
/// hijo; si además tiene un CanvasGroup, el aviso se desvanece al final.
/// </summary>
public class UI_Toasts : MonoBehaviour
{
    [Tooltip("Prefab de un aviso. Debe tener un TMP_Text (en él o en un hijo).")]
    [SerializeField] private GameObject prefabAviso;

    [Tooltip("Contenedor donde se apilan los avisos.")]
    [SerializeField] private RectTransform contenedor;

    [Tooltip("Segundos que permanece cada aviso.")]
    [SerializeField, Min(0.5f)] private float segundosVisible = 4f;

    [Tooltip("Máximo de avisos a la vez. Si llega uno más, se quita el más antiguo.")]
    [SerializeField, Min(1)] private int maximoAvisos = 5;

    private const float SEGUNDOS_DE_DESVANECIMIENTO = 0.6f;

    private class Aviso
    {
        public GameObject objeto;
        public CanvasGroup grupo;
        public float restante;
    }

    private readonly List<Aviso> avisos = new List<Aviso>();

    public void Mostrar(string mensaje)
    {
        if (prefabAviso == null || contenedor == null || string.IsNullOrEmpty(mensaje))
        {
            return;
        }

        if (avisos.Count >= maximoAvisos)
        {
            Quitar(0);
        }

        GameObject objeto = Instantiate(prefabAviso, contenedor);
        TMP_Text texto = objeto.GetComponentInChildren<TMP_Text>(true);

        if (texto != null)
        {
            texto.text = mensaje;
        }

        avisos.Add(new Aviso { objeto = objeto, grupo = objeto.GetComponent<CanvasGroup>(), restante = segundosVisible });
    }

    private void Update()
    {
        for (int i = avisos.Count - 1; i >= 0; i--)
        {
            Aviso aviso = avisos[i];
            aviso.restante -= Time.unscaledDeltaTime;

            if (aviso.grupo != null)
            {
                aviso.grupo.alpha = Mathf.Clamp01(aviso.restante / SEGUNDOS_DE_DESVANECIMIENTO);
            }

            if (aviso.restante <= 0f)
            {
                Quitar(i);
            }
        }
    }

    private void Quitar(int indice)
    {
        if (avisos[indice].objeto != null)
        {
            Destroy(avisos[indice].objeto);
        }

        avisos.RemoveAt(indice);
    }
}
