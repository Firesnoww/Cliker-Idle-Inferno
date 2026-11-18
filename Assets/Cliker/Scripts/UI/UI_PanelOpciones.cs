using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_PanelOpciones
///
/// Panel de opciones: volúmenes, idioma, formato de números, pantalla
/// completa, guardar ahora, borrar la partida (con confirmación) y salir.
///
/// Solo traslada lo que toca el jugador a Gestor_Opciones y Gestor_Guardado.
/// Todas las referencias son opcionales: quitar un control de la escena no
/// rompe los demás.
/// </summary>
public class UI_PanelOpciones : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Header("Sonido")]
    [SerializeField] private Slider sliderVolumenMaestro;
    [SerializeField] private Slider sliderVolumenEfectos;
    [SerializeField] private Slider sliderVolumenMusica;

    [Header("Pantalla y formato")]
    [SerializeField] private Toggle togglePantallaCompleta;
    [SerializeField] private Toggle toggleNotacionCientifica;

    [Tooltip("Botón que pasa al siguiente idioma.")]
    [SerializeField] private Button botonIdioma;

    [Tooltip("Texto del botón de idioma: muestra el idioma activo.")]
    [SerializeField] private TMP_Text textoIdioma;

    [Header("Partida")]
    [SerializeField] private Button botonGuardar;
    [SerializeField] private Button botonBorrarPartida;
    [SerializeField] private Button botonSalir;

    [Tooltip("Ventana de confirmación para borrar la partida. Sin ella, el botón de borrar no hace nada (nunca se borra sin preguntar).")]
    [SerializeField] private UI_Popup popup;

    [Tooltip("Avisos en pantalla, para confirmar 'Partida guardada'. Opcional.")]
    [SerializeField] private UI_Toasts toasts;

    /// <summary>True mientras se copian los valores guardados a los controles, para no tratarlos como cambios del jugador.</summary>
    private bool sincronizando;

    private void Awake()
    {
        if (sliderVolumenMaestro != null) { sliderVolumenMaestro.onValueChanged.AddListener(valor => { if (!sincronizando && Opciones != null) { Opciones.EstablecerVolumenMaestro(valor); } }); }
        if (sliderVolumenEfectos != null) { sliderVolumenEfectos.onValueChanged.AddListener(valor => { if (!sincronizando && Opciones != null) { Opciones.EstablecerVolumenEfectos(valor); } }); }
        if (sliderVolumenMusica != null) { sliderVolumenMusica.onValueChanged.AddListener(valor => { if (!sincronizando && Opciones != null) { Opciones.EstablecerVolumenMusica(valor); } }); }
        if (togglePantallaCompleta != null) { togglePantallaCompleta.onValueChanged.AddListener(valor => { if (!sincronizando && Opciones != null) { Opciones.EstablecerPantallaCompleta(valor); } }); }
        if (toggleNotacionCientifica != null) { toggleNotacionCientifica.onValueChanged.AddListener(valor => { if (!sincronizando && Opciones != null) { Opciones.EstablecerNotacionCientifica(valor); } }); }

        if (botonIdioma != null) { botonIdioma.onClick.AddListener(CambiarIdioma); }
        if (botonGuardar != null) { botonGuardar.onClick.AddListener(Guardar); }
        if (botonBorrarPartida != null) { botonBorrarPartida.onClick.AddListener(PedirBorrado); }
        if (botonSalir != null) { botonSalir.onClick.AddListener(Salir); }
    }

    private Gestor_Opciones Opciones => contexto != null ? contexto.Opciones : null;

    private void OnEnable()
    {
        Sincronizar();
    }

    /// <summary>Copia las opciones guardadas a los controles del panel.</summary>
    private void Sincronizar()
    {
        if (Opciones == null)
        {
            return;
        }

        sincronizando = true;

        if (sliderVolumenMaestro != null) { sliderVolumenMaestro.value = Opciones.VolumenMaestro; }
        if (sliderVolumenEfectos != null) { sliderVolumenEfectos.value = Opciones.VolumenEfectos; }
        if (sliderVolumenMusica != null) { sliderVolumenMusica.value = Opciones.VolumenMusica; }
        if (togglePantallaCompleta != null) { togglePantallaCompleta.isOn = Opciones.PantallaCompleta; }
        if (toggleNotacionCientifica != null) { toggleNotacionCientifica.isOn = Opciones.NotacionCientifica; }
        if (textoIdioma != null) { textoIdioma.text = Loc.T("opciones.idioma", Loc.T("idioma." + Loc.Idioma)); }

        sincronizando = false;
    }

    private void CambiarIdioma()
    {
        if (Opciones == null)
        {
            return;
        }

        Opciones.CambiarAlSiguienteIdioma();
        Sincronizar();
    }

    private void Guardar()
    {
        if (contexto == null || contexto.Guardado == null)
        {
            return;
        }

        contexto.Guardado.MarcarCambiosPendientes();
        bool exito = contexto.Guardado.GuardarAhora();

        if (toasts != null)
        {
            toasts.Mostrar(Loc.T(exito ? "aviso.guardado" : "aviso.guardado_error"));
        }
    }

    private void PedirBorrado()
    {
        if (popup == null || contexto == null || contexto.Guardado == null)
        {
            return;
        }

        popup.Mostrar(
            Loc.T("opciones.borrar_titulo"),
            Loc.T("opciones.borrar_mensaje"),
            Loc.T("opciones.borrar_aceptar"),
            () => contexto.Guardado.BorrarPartidaYReiniciar(),
            true);
    }

    private void Salir()
    {
        if (contexto != null && contexto.Guardado != null)
        {
            contexto.Guardado.MarcarCambiosPendientes();
            contexto.Guardado.GuardarAhora();
        }

#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
