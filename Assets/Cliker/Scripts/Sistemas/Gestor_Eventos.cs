using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Lo que puede dar un alma errante al atraparla.</summary>
public enum TipoEvento
{
    /// <summary>Producción multiplicada durante un rato.</summary>
    Frenesi = 0,
    /// <summary>Clics multiplicados durante un rato.</summary>
    FuriaDeClics = 1,
    /// <summary>Agonía instantánea.</summary>
    Botin = 2,
    /// <summary>Óbolos para el gacha.</summary>
    Obolo = 3
}

/// <summary>Un efecto temporal activo, con el tiempo que le queda.</summary>
public class BuffActivo
{
    public TipoEvento tipo;
    public double segundosRestantes;
    public double segundosTotales;
    public Modificador efecto;
}

/// <summary>
/// Gestor_Eventos
///
/// El equivalente a la "galleta dorada": cada cierto tiempo aparece un ALMA
/// ERRANTE en pantalla durante unos segundos. Si el jugador la pulsa, recibe
/// una recompensa al azar: un frenesí de producción, una furia de clics, un
/// botín de Agonía u óbolos para el gacha.
///
/// Los efectos temporales se aplican como modificadores normales (este
/// gestor es una fuente más de SistemaModificadores), así que afectan a la
/// producción y al clic sin que la economía sepa que existen los eventos.
///
/// Usa tiempo real (sin escalar), igual que la producción pasiva.
/// </summary>
public class Gestor_Eventos : MonoBehaviour, IFuenteModificadores
{
    [SerializeField] private ContextoJuego contexto;

    [Header("Aparición del alma errante")]
    [Tooltip("Prefab del alma errante (botón con el componente UI_EventoClicable).")]
    [SerializeField] private UI_EventoClicable prefabEvento;

    [Tooltip("Zona de la pantalla dentro de la que puede aparecer.")]
    [SerializeField] private RectTransform zonaAparicion;

    [Tooltip("Segundos mínimos entre un alma y la siguiente.")]
    [SerializeField, Min(1f)] private float segundosMinimos = 90f;

    [Tooltip("Segundos máximos entre un alma y la siguiente.")]
    [SerializeField, Min(1f)] private float segundosMaximos = 210f;

    [Tooltip("Segundos que el alma permanece en pantalla antes de desvanecerse.")]
    [SerializeField, Min(1f)] private float segundosVisible = 13f;

    [Tooltip("Agonía histórica de esta vida necesaria para que empiecen a aparecer almas (evita distraer en los primeros segundos de juego).")]
    [SerializeField] private double agoniaMinimaParaAparecer = 150d;

    [Header("Probabilidad de cada recompensa (pesos relativos)")]
    [SerializeField, Min(0f)] private float pesoFrenesi = 40f;
    [SerializeField, Min(0f)] private float pesoFuriaDeClics = 20f;
    [SerializeField, Min(0f)] private float pesoBotin = 30f;
    [SerializeField, Min(0f)] private float pesoObolo = 10f;

    [Header("Frenesí")]
    [Tooltip("Multiplicador de producción durante el frenesí.")]
    [SerializeField] private double multiplicadorFrenesi = 7d;
    [SerializeField] private double segundosFrenesi = 60d;

    [Header("Furia de clics")]
    [Tooltip("Multiplicador del clic durante la furia.")]
    [SerializeField] private double multiplicadorFuria = 20d;
    [SerializeField] private double segundosFuria = 15d;

    [Header("Botín")]
    [Tooltip("El botín da como mucho esta fracción de la Agonía que el jugador tiene ahora (0.15 = 15%)...")]
    [SerializeField] private double fraccionDelBanco = 0.15d;

    [Tooltip("...y como mucho estos segundos de producción. Se entrega el menor de los dos.")]
    [SerializeField] private double segundosDeProduccion = 600d;

    [Tooltip("Agonía mínima que da un botín, para que nunca sea 0 al principio.")]
    [SerializeField] private double botinMinimo = 15d;

    [Header("Óbolos")]
    [SerializeField, Min(1)] private int obolosMinimos = 1;
    [SerializeField, Min(1)] private int obolosMaximos = 2;

    private readonly List<BuffActivo> buffs = new List<BuffActivo>();
    private readonly System.Random azar = new System.Random();
    private UI_EventoClicable eventoEnPantalla;
    private double segundosHastaSiguiente;

    /// <summary>
    /// Se dispara al atrapar un alma. El número es la Agonía del botín, los
    /// óbolos ganados o los segundos que dura el efecto, según el tipo.
    /// </summary>
    public event Action<TipoEvento, double> OnEventoResuelto;

    /// <summary>Se dispara cuando empieza o termina un efecto temporal.</summary>
    public event Action OnBuffsCambiaron;

    /// <summary>Efectos temporales activos ahora mismo.</summary>
    public IReadOnlyList<BuffActivo> Buffs => buffs;

    private void Start()
    {
        if (contexto == null || contexto.Economia == null)
        {
            Debug.LogError("Gestor_Eventos: falta asignar el contexto.", this);
            enabled = false;
            return;
        }

        contexto.Economia.Modificadores.RegistrarFuente(this);
        contexto.Economia.OnReinicio += QuitarTodosLosBuffs;
        ProgramarSiguiente();
    }

    private void OnDestroy()
    {
        if (contexto != null && contexto.Economia != null)
        {
            contexto.Economia.Modificadores.QuitarFuente(this);
            contexto.Economia.OnReinicio -= QuitarTodosLosBuffs;
        }
    }

    private void Update()
    {
        double segundos = Math.Min(Time.unscaledDeltaTime, 5f);

        ActualizarBuffs(segundos);

        if (eventoEnPantalla != null || prefabEvento == null || zonaAparicion == null)
        {
            return;
        }

        if (contexto.Economia.AgoniaHistorica < agoniaMinimaParaAparecer)
        {
            return;
        }

        // La frecuencia acelera el reloj en lugar de acortar el intervalo ya
        // sorteado, para que una bonificación comprada a mitad de espera se
        // note de inmediato.
        segundosHastaSiguiente -= segundos * contexto.Economia.Modificadores.Multiplicador(Estadistica.FrecuenciaEventos);

        if (segundosHastaSiguiente <= 0d)
        {
            Aparecer();
        }
    }

    private void ActualizarBuffs(double segundos)
    {
        bool terminoAlguno = false;

        for (int i = buffs.Count - 1; i >= 0; i--)
        {
            buffs[i].segundosRestantes -= segundos;

            if (buffs[i].segundosRestantes <= 0d)
            {
                buffs.RemoveAt(i);
                terminoAlguno = true;
            }
        }

        if (terminoAlguno)
        {
            contexto.Economia.Modificadores.MarcarSucio();
            OnBuffsCambiaron?.Invoke();
        }
    }

    private void ProgramarSiguiente()
    {
        float minimo = Mathf.Min(segundosMinimos, segundosMaximos);
        float maximo = Mathf.Max(segundosMinimos, segundosMaximos);

        segundosHastaSiguiente = minimo + azar.NextDouble() * (maximo - minimo);
    }

    /// <summary>
    /// Hace aparecer un alma errante ahora mismo, si no hay ya una. Es
    /// público para poder forzarla en pruebas o con un botón de depuración.
    /// </summary>
    public void Aparecer()
    {
        if (eventoEnPantalla != null || prefabEvento == null || zonaAparicion == null)
        {
            return;
        }

        eventoEnPantalla = Instantiate(prefabEvento, zonaAparicion);

        // Posición al azar dentro de la zona, dejando un margen para que el
        // alma nunca quede cortada por el borde.
        var rect = (RectTransform)eventoEnPantalla.transform;
        Vector2 tamanoZona = zonaAparicion.rect.size;
        Vector2 margen = rect.rect.size * 0.5f;

        rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
        rect.anchoredPosition = new Vector2(
            Mathf.Lerp(-tamanoZona.x * 0.5f + margen.x, tamanoZona.x * 0.5f - margen.x, (float)azar.NextDouble()),
            Mathf.Lerp(-tamanoZona.y * 0.5f + margen.y, tamanoZona.y * 0.5f - margen.y, (float)azar.NextDouble()));

        eventoEnPantalla.Inicializar(this, segundosVisible);
    }

    /// <summary>El jugador pulsó el alma: se sortea y se entrega la recompensa.</summary>
    public void Atrapar(UI_EventoClicable evento)
    {
        if (evento == null || evento != eventoEnPantalla)
        {
            return;
        }

        eventoEnPantalla = null;
        ProgramarSiguiente();
        AplicarEvento(SortearTipo());
    }

    /// <summary>El alma se desvaneció sin que nadie la pulsara.</summary>
    public void Desvanecer(UI_EventoClicable evento)
    {
        if (evento == eventoEnPantalla)
        {
            eventoEnPantalla = null;
            ProgramarSiguiente();
        }
    }

    private TipoEvento SortearTipo()
    {
        float total = pesoFrenesi + pesoFuriaDeClics + pesoBotin + pesoObolo;

        if (total <= 0f)
        {
            return TipoEvento.Botin;
        }

        double tirada = azar.NextDouble() * total;

        if (tirada < pesoFrenesi) { return TipoEvento.Frenesi; }
        tirada -= pesoFrenesi;
        if (tirada < pesoFuriaDeClics) { return TipoEvento.FuriaDeClics; }
        tirada -= pesoFuriaDeClics;
        if (tirada < pesoBotin) { return TipoEvento.Botin; }

        return TipoEvento.Obolo;
    }

    /// <summary>
    /// Entrega la recompensa de un tipo concreto. Es público para poder
    /// probar cada recompensa por separado sin depender del azar.
    /// </summary>
    public void AplicarEvento(TipoEvento tipo)
    {
        SistemaModificadores mods = contexto.Economia.Modificadores;
        double cantidad;

        switch (tipo)
        {
            case TipoEvento.Frenesi:
                cantidad = segundosFrenesi * mods.Multiplicador(Estadistica.DuracionEventos);
                AgregarBuff(tipo, cantidad, new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, multiplicadorFrenesi));
                break;

            case TipoEvento.FuriaDeClics:
                cantidad = segundosFuria * mods.Multiplicador(Estadistica.DuracionEventos);
                AgregarBuff(tipo, cantidad, new Modificador(Estadistica.PoderClick, OperacionModificador.Multiplicador, multiplicadorFuria));
                break;

            case TipoEvento.Obolo:
                cantidad = azar.Next(Mathf.Min(obolosMinimos, obolosMaximos), Mathf.Max(obolosMinimos, obolosMaximos) + 1);

                if (contexto.Gacha != null)
                {
                    contexto.Gacha.AgregarObolos((int)cantidad);
                }
                break;

            case TipoEvento.Botin:
            default:
                double porBanco = contexto.Economia.Agonia * fraccionDelBanco;
                double porProduccion = contexto.Economia.ProduccionTotalPorSegundo * segundosDeProduccion;

                cantidad = Math.Max(botinMinimo, Math.Min(porBanco, porProduccion)) * mods.Multiplicador(Estadistica.RecompensaEventos);
                contexto.Economia.AgregarAgonia(cantidad, CategoriaFinanzas.Eventos);
                break;
        }

        OnEventoResuelto?.Invoke(tipo, cantidad);
    }

    private void AgregarBuff(TipoEvento tipo, double segundos, Modificador efecto)
    {
        // Atrapar el mismo efecto otra vez no lo apila: renueva su duración.
        BuffActivo existente = buffs.Find(b => b.tipo == tipo);

        if (existente != null)
        {
            existente.segundosRestantes = Math.Max(existente.segundosRestantes, segundos);
            existente.segundosTotales = existente.segundosRestantes;
        }
        else
        {
            buffs.Add(new BuffActivo { tipo = tipo, segundosRestantes = segundos, segundosTotales = segundos, efecto = efecto });
        }

        contexto.Economia.Modificadores.MarcarSucio();
        OnBuffsCambiaron?.Invoke();
    }

    private void QuitarTodosLosBuffs()
    {
        if (buffs.Count == 0)
        {
            return;
        }

        buffs.Clear();
        contexto.Economia.Modificadores.MarcarSucio();
        OnBuffsCambiaron?.Invoke();
    }

    public void AportarModificadores(SistemaModificadores sistema)
    {
        for (int i = 0; i < buffs.Count; i++)
        {
            sistema.Agregar(buffs[i].efecto);
        }
    }
}
