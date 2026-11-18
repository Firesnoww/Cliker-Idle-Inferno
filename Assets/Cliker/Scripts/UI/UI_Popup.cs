using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_Popup
///
/// Ventana emergente única para todo el juego: sirve tanto para confirmar
/// una acción ("¿Renacer?", "¿Borrar partida?") como para dar un aviso con
/// un solo botón ("Mientras no estabas...").
///
/// IMPORTANTE: este componente debe estar en un objeto que esté SIEMPRE
/// activo, y 'raiz' debe ser un hijo suyo (la ventana en sí), que es lo que
/// se muestra y se oculta. Si estuviera en el propio objeto que se oculta,
/// nunca llegaría a conectar sus botones.
/// </summary>
public class UI_Popup : MonoBehaviour
{
    [Tooltip("Objeto de la ventana (con su fondo oscuro), que se muestra y se oculta.")]
    [SerializeField] private GameObject raiz;

    [SerializeField] private TMP_Text textoTitulo;
    [SerializeField] private TMP_Text textoMensaje;
    [SerializeField] private Button botonAceptar;
    [SerializeField] private TMP_Text textoBotonAceptar;
    [SerializeField] private Button botonCancelar;
    [SerializeField] private TMP_Text textoBotonCancelar;

    private Action alAceptar;

    private void Awake()
    {
        if (botonAceptar != null)
        {
            botonAceptar.onClick.AddListener(Aceptar);
        }

        if (botonCancelar != null)
        {
            botonCancelar.onClick.AddListener(Ocultar);
        }

        Ocultar();
    }

    /// <summary>
    /// Muestra la ventana. Con 'conCancelar' en false solo aparece el botón
    /// de aceptar (un aviso); en true aparecen los dos (una confirmación).
    /// 'accionAlAceptar' puede ser null.
    /// </summary>
    public void Mostrar(string titulo, string mensaje, string textoAceptar, Action accionAlAceptar, bool conCancelar)
    {
        alAceptar = accionAlAceptar;

        if (textoTitulo != null) { textoTitulo.text = titulo; }
        if (textoMensaje != null) { textoMensaje.text = mensaje; }
        if (textoBotonAceptar != null) { textoBotonAceptar.text = textoAceptar; }
        if (textoBotonCancelar != null) { textoBotonCancelar.text = Loc.T("ui.cancelar"); }
        if (botonCancelar != null) { botonCancelar.gameObject.SetActive(conCancelar); }

        if (raiz != null)
        {
            raiz.SetActive(true);
            raiz.transform.SetAsLastSibling();
        }
    }

    public void Ocultar()
    {
        alAceptar = null;

        if (raiz != null)
        {
            raiz.SetActive(false);
        }
    }

    private void Aceptar()
    {
        // Se guarda la acción antes de ocultar, porque ocultar la borra, y
        // se ejecuta después por si la propia acción vuelve a abrir la ventana.
        Action accion = alAceptar;

        Ocultar();
        accion?.Invoke();
    }
}
