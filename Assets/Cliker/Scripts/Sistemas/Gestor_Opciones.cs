using System;
using UnityEngine;

/// <summary>
/// Gestor_Opciones
///
/// Guarda y aplica las preferencias del jugador: volúmenes, idioma, formato
/// de los números y pantalla completa.
///
/// Se guardan en PlayerPrefs y NO en el archivo de partida, a propósito: son
/// ajustes del equipo, no progreso. Así borrar la partida no cambia el
/// idioma ni el volumen, y la partida en la nube no arrastra la resolución
/// de otro ordenador.
/// </summary>
[DefaultExecutionOrder(-90)]
public class Gestor_Opciones : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    private const string CLAVE_VOLUMEN_MAESTRO = "OPCION_VOLUMEN_MAESTRO";
    private const string CLAVE_VOLUMEN_EFECTOS = "OPCION_VOLUMEN_EFECTOS";
    private const string CLAVE_VOLUMEN_MUSICA = "OPCION_VOLUMEN_MUSICA";
    private const string CLAVE_IDIOMA = "OPCION_IDIOMA";
    private const string CLAVE_NOTACION_CIENTIFICA = "OPCION_NOTACION_CIENTIFICA";

    /// <summary>Tamaño de ventana al salir de pantalla completa.</summary>
    private const int ANCHO_VENTANA = 1280;
    private const int ALTO_VENTANA = 720;

    public float VolumenMaestro { get; private set; } = 1f;
    public float VolumenEfectos { get; private set; } = 0.8f;
    public float VolumenMusica { get; private set; } = 0.5f;
    public bool NotacionCientifica { get; private set; }
    public string Idioma => Loc.Idioma;
    public bool PantallaCompleta => Screen.fullScreen;

    /// <summary>Se dispara cuando cambia cualquier opción.</summary>
    public event Action OnCambio;

    private void Awake()
    {
        VolumenMaestro = PlayerPrefs.GetFloat(CLAVE_VOLUMEN_MAESTRO, VolumenMaestro);
        VolumenEfectos = PlayerPrefs.GetFloat(CLAVE_VOLUMEN_EFECTOS, VolumenEfectos);
        VolumenMusica = PlayerPrefs.GetFloat(CLAVE_VOLUMEN_MUSICA, VolumenMusica);
        NotacionCientifica = PlayerPrefs.GetInt(CLAVE_NOTACION_CIENTIFICA, 0) == 1;

        Loc.EstablecerIdioma(PlayerPrefs.GetString(CLAVE_IDIOMA, Loc.IdiomaDelSistema()));
        FormateadorNumeros.NotacionCientifica = NotacionCientifica;
    }

    private void Start()
    {
        AplicarVolumenes();
    }

    public void EstablecerVolumenMaestro(float valor)
    {
        VolumenMaestro = Mathf.Clamp01(valor);
        PlayerPrefs.SetFloat(CLAVE_VOLUMEN_MAESTRO, VolumenMaestro);
        AplicarVolumenes();
        OnCambio?.Invoke();
    }

    public void EstablecerVolumenEfectos(float valor)
    {
        VolumenEfectos = Mathf.Clamp01(valor);
        PlayerPrefs.SetFloat(CLAVE_VOLUMEN_EFECTOS, VolumenEfectos);
        AplicarVolumenes();
        OnCambio?.Invoke();
    }

    public void EstablecerVolumenMusica(float valor)
    {
        VolumenMusica = Mathf.Clamp01(valor);
        PlayerPrefs.SetFloat(CLAVE_VOLUMEN_MUSICA, VolumenMusica);
        AplicarVolumenes();
        OnCambio?.Invoke();
    }

    public void EstablecerIdioma(string codigo)
    {
        Loc.EstablecerIdioma(codigo);
        PlayerPrefs.SetString(CLAVE_IDIOMA, Loc.Idioma);
        OnCambio?.Invoke();
    }

    /// <summary>Pasa al siguiente idioma disponible (para un botón "Idioma").</summary>
    public void CambiarAlSiguienteIdioma()
    {
        int indice = Array.IndexOf(Loc.IDIOMAS, Loc.Idioma);
        EstablecerIdioma(Loc.IDIOMAS[(indice + 1) % Loc.IDIOMAS.Length]);
    }

    public void EstablecerNotacionCientifica(bool activa)
    {
        NotacionCientifica = activa;
        FormateadorNumeros.NotacionCientifica = activa;
        PlayerPrefs.SetInt(CLAVE_NOTACION_CIENTIFICA, activa ? 1 : 0);
        OnCambio?.Invoke();
    }

    public void EstablecerPantallaCompleta(bool completa)
    {
        if (completa)
        {
            Resolution nativa = Screen.currentResolution;
            Screen.SetResolution(nativa.width, nativa.height, FullScreenMode.FullScreenWindow);
        }
        else
        {
            Screen.SetResolution(ANCHO_VENTANA, ALTO_VENTANA, FullScreenMode.Windowed);
        }

        OnCambio?.Invoke();
    }

    private void AplicarVolumenes()
    {
        AudioListener.volume = VolumenMaestro;

        if (contexto != null && contexto.Sonido != null)
        {
            contexto.Sonido.EstablecerVolumenes(VolumenEfectos, VolumenMusica);
        }
    }

    private void OnApplicationQuit()
    {
        PlayerPrefs.Save();
    }
}
