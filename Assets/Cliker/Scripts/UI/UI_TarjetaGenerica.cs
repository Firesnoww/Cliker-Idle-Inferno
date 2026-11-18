using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_TarjetaGenerica
///
/// Tarjeta reutilizable: título, descripción, una línea de detalle, un icono
/// y un botón. La usan las mejoras generales, las mejoras de prestigio, los
/// aspectos del gacha y los logros, para que todas compartan el mismo prefab
/// y cambiar su aspecto sea editar UN solo prefab.
///
/// No sabe nada del juego: quien la crea le pasa los textos y qué hacer al
/// pulsar el botón. Todas las referencias son opcionales, así que se puede
/// quitar del prefab lo que no se quiera mostrar (por ejemplo, el icono).
/// </summary>
public class UI_TarjetaGenerica : MonoBehaviour
{
    [Header("Referencias (todas opcionales)")]
    [SerializeField] private TMP_Text textoTitulo;
    [SerializeField] private TMP_Text textoDescripcion;
    [SerializeField] private TMP_Text textoDetalle;
    [SerializeField] private TMP_Text textoBoton;
    [SerializeField] private Button boton;
    [SerializeField] private Image icono;

    [Tooltip("Imagen de fondo de la tarjeta. Se tiñe para indicar rareza o estado.")]
    [SerializeField] private Image fondo;

    private Action alPulsar;
    private bool escuchaConectada;
    private bool? ultimoInteractuable;

    private void Awake()
    {
        ConectarBoton();
    }

    private void ConectarBoton()
    {
        if (escuchaConectada || boton == null)
        {
            return;
        }

        escuchaConectada = true;
        boton.onClick.AddListener(() => alPulsar?.Invoke());
    }

    /// <summary>
    /// Rellena la tarjeta. Un texto null u vacío oculta su línea; una acción
    /// null oculta el botón.
    /// </summary>
    public void Configurar(string titulo, string descripcion, string detalle, string textoDelBoton, Action accion)
    {
        ConectarBoton();

        Escribir(textoTitulo, titulo);
        Escribir(textoDescripcion, descripcion);
        Escribir(textoDetalle, detalle);
        Escribir(textoBoton, textoDelBoton);

        alPulsar = accion;

        if (boton != null)
        {
            boton.gameObject.SetActive(accion != null);
        }
    }

    public void EstablecerInteractuable(bool interactuable)
    {
        if (boton == null || ultimoInteractuable == interactuable)
        {
            return;
        }

        boton.interactable = interactuable;
        ultimoInteractuable = interactuable;
    }

    /// <summary>Pone el icono. Con null se conserva la imagen por defecto del prefab.</summary>
    public void EstablecerIcono(Sprite sprite)
    {
        if (icono != null && sprite != null)
        {
            icono.sprite = sprite;
        }
    }

    public void EstablecerColorFondo(Color color)
    {
        if (fondo != null)
        {
            fondo.color = color;
        }
    }

    private static void Escribir(TMP_Text destino, string texto)
    {
        if (destino == null)
        {
            return;
        }

        bool visible = !string.IsNullOrEmpty(texto);

        if (destino.gameObject.activeSelf != visible)
        {
            destino.gameObject.SetActive(visible);
        }

        if (visible && destino.text != texto)
        {
            destino.text = texto;
        }
    }
}
