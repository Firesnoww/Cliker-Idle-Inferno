using System.Collections.Generic;
using UnityEngine;

/// <summary>Sonidos que el juego sabe reproducir.</summary>
public enum Sonido
{
    Click = 0,
    Compra = 1,
    Mejora = 2,
    Logro = 3,
    Evento = 4,
    Gacha = 5,
    Renacer = 6,
    Error = 7
}

/// <summary>
/// Gestor_Audio
///
/// Reproduce los efectos de sonido y la música del juego.
///
/// Cada sonido tiene un hueco en el Inspector para arrastrar su AudioClip
/// definitivo. Mientras un hueco esté VACÍO, se usa un tono generado por
/// código (un "bip" provisional distinto para cada sonido), para que el
/// juego suene desde ya y se oiga dónde falta poner audio de verdad.
///
/// El resto del juego nunca toca AudioSource: llama a Reproducir(Sonido).
/// </summary>
public class Gestor_Audio : MonoBehaviour
{
    [Header("Clips definitivos (vacío = tono provisional generado por código)")]
    [SerializeField] private AudioClip clipClick;
    [SerializeField] private AudioClip clipCompra;
    [SerializeField] private AudioClip clipMejora;
    [SerializeField] private AudioClip clipLogro;
    [SerializeField] private AudioClip clipEvento;
    [SerializeField] private AudioClip clipGacha;
    [SerializeField] private AudioClip clipRenacer;
    [SerializeField] private AudioClip clipError;

    [Header("Música")]
    [Tooltip("Música de fondo en bucle. Si se deja vacía, no suena música.")]
    [SerializeField] private AudioClip musicaDeFondo;

    [Header("Fuentes (si se dejan vacías se crean solas)")]
    [SerializeField] private AudioSource fuenteEfectos;
    [SerializeField] private AudioSource fuenteMusica;

    /// <summary>Segundos mínimos entre dos sonidos de clic, para que un clic muy rápido no sature.</summary>
    private const float SEGUNDOS_ENTRE_CLICS = 0.04f;

    private const int FRECUENCIA_DE_MUESTREO = 44100;

    private readonly Dictionary<Sonido, AudioClip> provisionales = new Dictionary<Sonido, AudioClip>();
    private float volumenEfectos = 0.8f;
    private float momentoUltimoClick = -1f;

    private void Awake()
    {
        if (fuenteEfectos == null)
        {
            fuenteEfectos = gameObject.AddComponent<AudioSource>();
            fuenteEfectos.playOnAwake = false;
        }

        if (fuenteMusica == null)
        {
            fuenteMusica = gameObject.AddComponent<AudioSource>();
            fuenteMusica.playOnAwake = false;
            fuenteMusica.loop = true;
        }
    }

    private void Start()
    {
        if (musicaDeFondo != null)
        {
            fuenteMusica.clip = musicaDeFondo;
            fuenteMusica.Play();
        }
    }

    /// <summary>Aplica los volúmenes de efectos y música (0 a 1). Lo llama Gestor_Opciones.</summary>
    public void EstablecerVolumenes(float efectos, float musica)
    {
        volumenEfectos = Mathf.Clamp01(efectos);

        if (fuenteMusica != null)
        {
            fuenteMusica.volume = Mathf.Clamp01(musica);
        }
    }

    public void Reproducir(Sonido sonido)
    {
        if (fuenteEfectos == null || volumenEfectos <= 0f)
        {
            return;
        }

        if (sonido == Sonido.Click)
        {
            if (Time.unscaledTime - momentoUltimoClick < SEGUNDOS_ENTRE_CLICS)
            {
                return;
            }

            momentoUltimoClick = Time.unscaledTime;
        }

        AudioClip clip = ObtenerClipAsignado(sonido);

        if (clip == null)
        {
            clip = ObtenerProvisional(sonido);
        }

        fuenteEfectos.PlayOneShot(clip, volumenEfectos);
    }

    private AudioClip ObtenerClipAsignado(Sonido sonido)
    {
        switch (sonido)
        {
            case Sonido.Click: return clipClick;
            case Sonido.Compra: return clipCompra;
            case Sonido.Mejora: return clipMejora;
            case Sonido.Logro: return clipLogro;
            case Sonido.Evento: return clipEvento;
            case Sonido.Gacha: return clipGacha;
            case Sonido.Renacer: return clipRenacer;
            default: return clipError;
        }
    }

    private AudioClip ObtenerProvisional(Sonido sonido)
    {
        if (provisionales.TryGetValue(sonido, out AudioClip clip) && clip != null)
        {
            return clip;
        }

        switch (sonido)
        {
            case Sonido.Click: clip = CrearTono("Prov_Click", 0.06f, 0.35f, 620f); break;
            case Sonido.Compra: clip = CrearTono("Prov_Compra", 0.12f, 0.35f, 440f, 660f); break;
            case Sonido.Mejora: clip = CrearTono("Prov_Mejora", 0.18f, 0.35f, 523f, 784f); break;
            case Sonido.Logro: clip = CrearTono("Prov_Logro", 0.40f, 0.35f, 523f, 659f, 784f, 1047f); break;
            case Sonido.Evento: clip = CrearTono("Prov_Evento", 0.30f, 0.35f, 880f, 1175f, 1568f); break;
            case Sonido.Gacha: clip = CrearTono("Prov_Gacha", 0.45f, 0.35f, 392f, 494f, 587f, 784f, 988f); break;
            case Sonido.Renacer: clip = CrearTono("Prov_Renacer", 0.90f, 0.35f, 262f, 330f, 392f, 523f, 659f, 784f); break;
            default: clip = CrearTono("Prov_Error", 0.15f, 0.30f, 160f, 130f); break;
        }

        provisionales[sonido] = clip;
        return clip;
    }

    /// <summary>
    /// Genera un tono provisional: una secuencia de notas (en Hz) repartidas
    /// en la duración indicada, cada una con una caída rápida para que suene
    /// a "bip" y no a pitido continuo.
    /// </summary>
    private static AudioClip CrearTono(string nombre, float segundos, float volumen, params float[] notas)
    {
        int muestras = Mathf.Max(1, Mathf.RoundToInt(segundos * FRECUENCIA_DE_MUESTREO));
        var datos = new float[muestras];
        int muestrasPorNota = Mathf.Max(1, muestras / notas.Length);

        for (int i = 0; i < muestras; i++)
        {
            int indiceNota = Mathf.Min(notas.Length - 1, i / muestrasPorNota);
            float progresoNota = (i - indiceNota * muestrasPorNota) / (float)muestrasPorNota;
            float tiempo = i / (float)FRECUENCIA_DE_MUESTREO;

            // Caída exponencial dentro de cada nota + fundido al final del clip para evitar chasquidos.
            float envolvente = Mathf.Exp(-4f * progresoNota) * Mathf.Clamp01((muestras - i) / 400f);

            datos[i] = Mathf.Sin(2f * Mathf.PI * notas[indiceNota] * tiempo) * envolvente * volumen;
        }

        AudioClip clip = AudioClip.Create(nombre, muestras, 1, FRECUENCIA_DE_MUESTREO, false);
        clip.SetData(datos, 0);
        return clip;
    }
}
