using System;
using UnityEngine;

/// <summary>
/// Infraestructura
///
/// Representa UNA categoría global de Infraestructura (Transporte, Calles,
/// Capacidad Operativa, Expansión, Logística...) dentro del juego.
///
/// Es el equivalente de Productor para el sistema de Infraestructura: los
/// mismos conceptos (datos fijos vs. progreso runtime, descubrimiento
/// permanente, niveles comprables, guardado por separado) aplicados a una
/// mejora global en vez de a un edificio.
///
/// Diferencias clave respecto a Productor:
/// - El requisito para desbloquear el primer nivel (y para comprar cada
///   nivel siguiente) no se mide siempre con Agonía: cada categoría usa la
///   métrica que indique su DatosInfraestructura (cantidad total de
///   edificios, producción actual, Agonía histórica o Agonía actual). Este
///   componente no decide cuál: solo recibe el valor ya calculado desde
///   fuera (ver ObtenerEstadoProgreso), igual que Productor recibe la
///   Agonía actual ya calculada en vez de leerla él mismo.
/// - No produce nada por sí misma: su efecto es un porcentaje que
///   Gestor_Economia suma a la producción GLOBAL, no a un edificio.
///
/// Reutiliza el enum Productor.EstadoProgresoEdificio (Oculto/Proximo/
/// Desbloqueado) en vez de declarar uno propio idéntico: son exactamente el
/// mismo concepto aplicado a una cosa distinta.
/// </summary>
public class Infraestructura : MonoBehaviour, IFuenteDeNivelesObtenidos
{
    [Header("Datos fijos")]
    [Tooltip("Asset que define los datos base de esta categoría de Infraestructura.")]
    [SerializeField] private DatosInfraestructura datosInfraestructura;

    [Tooltip("Configuración general de progreso, de la que se toma el porcentaje de aparición 'Próximo' (el mismo que usan los edificios).")]
    [SerializeField] private ConfiguracionProgreso configuracionProgreso;

    [Header("Estado actual (se sobrescribe al cargar la partida)")]
    [Tooltip("Nivel actual comprado de esta categoría. Solo informativo en el Inspector: al iniciar se restaura desde el guardado.")]
    [SerializeField] private int nivelActual;

    [Tooltip("True cuando esta categoría ya alcanzó permanentemente el requisito de su primer nivel. Solo informativo en el Inspector.")]
    [SerializeField] private bool desbloqueada;

    /// <summary>
    /// True cuando ya se configuró por código mediante Inicializar().
    /// </summary>
    private bool inicializadoPorCodigo;

    /// <summary>
    /// Se dispara cuando cambian los datos propios de esta categoría: compra
    /// de un nivel, desbloqueo permanente conseguido, o reinicio.
    /// </summary>
    public event Action OnDatosCambiados;

    /// <summary>ID de esta categoría. Si no hay datos asignados, devuelve -1.</summary>
    public int Id => datosInfraestructura != null ? datosInfraestructura.id : -1;

    /// <summary>Nombre visible de la categoría.</summary>
    public string Nombre => datosInfraestructura != null ? Loc.TO("infraestructura." + datosInfraestructura.id, datosInfraestructura.nombre) : "Sin Datos";

    /// <summary>Posición de esta categoría dentro de la lista de Infraestructura.</summary>
    public int OrdenProgresion => datosInfraestructura != null ? datosInfraestructura.ordenProgresion : int.MaxValue;

    /// <summary>Nivel actual comprado.</summary>
    public int NivelActual => nivelActual;

    /// <summary>True cuando esta categoría ya quedó desbloqueada permanentemente.</summary>
    public bool Desbloqueada => desbloqueada;

    /// <summary>Indica si esta Infraestructura tiene sus datos fijos correctamente asignados.</summary>
    public bool EstaConfigurado => datosInfraestructura != null;

    /// <summary>Cantidad máxima de niveles que admite esta categoría.</summary>
    public int CantidadNiveles => datosInfraestructura != null ? datosInfraestructura.cantidadNiveles : 0;

    /// <summary>Métrica del juego contra la que se mide el requisito de esta categoría.</summary>
    public DatosInfraestructura.MetricaRequisito Metrica => datosInfraestructura != null
        ? datosInfraestructura.metrica
        : DatosInfraestructura.MetricaRequisito.AgoniaActual;

    /// <summary>Bonificación de producción global que aporta cada nivel comprado.</summary>
    public double EfectoProduccionPorNivel => datosInfraestructura != null ? datosInfraestructura.efectoProduccionPorNivel : 0d;

    string IFuenteDeNivelesObtenidos.NombreMostrado => Nombre;
    int IFuenteDeNivelesObtenidos.OrdenParaListado => OrdenProgresion;
    int IFuenteDeNivelesObtenidos.NivelObtenidoActual => nivelActual;

    /// <summary>
    /// Start: valida referencias. No carga nada: el progreso lo restaura
    /// Gestor_Economia a través de RestaurarEstado(), igual que Productor.
    /// </summary>
    private void Start()
    {
        if (inicializadoPorCodigo)
        {
            return;
        }

        VerificarReferencias();
    }

    /// <summary>
    /// Configura esta Infraestructura por código, para el caso en que la
    /// tarjeta se instancie dinámicamente desde un prefab (ver
    /// GeneradorInfraestructura). Debe llamarse inmediatamente después de
    /// Instantiate(), igual que Productor.Inicializar().
    /// </summary>
    public void Inicializar(DatosInfraestructura datosAsignados, ConfiguracionProgreso configuracionAsignada)
    {
        if (datosAsignados == null)
        {
            Debug.LogError("Infraestructura.Inicializar: se intentó inicializar con DatosInfraestructura nulo en " + gameObject.name, this);
            return;
        }

        datosInfraestructura = datosAsignados;
        configuracionProgreso = configuracionAsignada;
        inicializadoPorCodigo = true;

        VerificarReferencias();
    }

    /// <summary>
    /// Vuelca el progreso de esta categoría en una estructura serializable
    /// para que el sistema de guardado la escriba.
    /// </summary>
    public DatosInfraestructuraGuardado CapturarEstado()
    {
        return new DatosInfraestructuraGuardado
        {
            idInfraestructura = Id,
            nivelActual = nivelActual,
            desbloqueada = desbloqueada
        };
    }

    /// <summary>
    /// Restaura el progreso de esta categoría desde el guardado.
    ///
    /// Misma red de seguridad que Productor.RestaurarEstado: tener niveles
    /// comprados, o no tener requisito de descubrimiento, siempre implica
    /// estar desbloqueada, sin importar lo que diga el campo guardado.
    /// </summary>
    public void RestaurarEstado(DatosInfraestructuraGuardado estadoGuardado)
    {
        if (estadoGuardado == null)
        {
            nivelActual = 0;
            desbloqueada = false;
        }
        else
        {
            nivelActual = Mathf.Clamp(estadoGuardado.nivelActual, 0, CantidadNiveles);
            desbloqueada = estadoGuardado.desbloqueada;
        }

        if (nivelActual > 0 || ObtenerRequisitoDescubrimiento() <= 0d)
        {
            desbloqueada = true;
        }

        OnDatosCambiados?.Invoke();
    }

    /// <summary>
    /// Reinicia el progreso de esta categoría, incluido el desbloqueo
    /// permanente. Solo cambia valores en memoria y avisa: el guardado en
    /// disco lo decide Gestor_Guardado.
    /// </summary>
    public void ReiniciarDatos()
    {
        nivelActual = 0;
        desbloqueada = ObtenerRequisitoDescubrimiento() <= 0d;

        OnDatosCambiados?.Invoke();
    }

    /// <summary>
    /// Requisito de la métrica asignada para un nivel concreto (base 0: el
    /// nivel 1 usa nivel=0, el nivel 2 usa nivel=1, etc.).
    /// </summary>
    public double ObtenerRequisitoNivel(int nivel)
    {
        if (datosInfraestructura == null)
        {
            return double.PositiveInfinity;
        }

        return datosInfraestructura.requisitoBase * Math.Pow(datosInfraestructura.multiplicadorRequisito, nivel);
    }

    /// <summary>
    /// Costo en Agonía para un nivel concreto (base 0, igual que ObtenerRequisitoNivel).
    /// </summary>
    public double ObtenerCostoNivel(int nivel)
    {
        if (datosInfraestructura == null)
        {
            return double.PositiveInfinity;
        }

        return Math.Ceiling(datosInfraestructura.costoBase * Math.Pow(datosInfraestructura.multiplicadorCosto, nivel));
    }

    /// <summary>
    /// Requisito de la métrica para desbloquear (descubrir) esta categoría,
    /// que es exactamente el requisito de su primer nivel.
    /// </summary>
    public double ObtenerRequisitoDescubrimiento()
    {
        return ObtenerRequisitoNivel(0);
    }

    /// <summary>Indica si esta categoría ya alcanzó su nivel máximo de niveles.</summary>
    public bool TieneNivelMaximo()
    {
        return datosInfraestructura == null || nivelActual >= CantidadNiveles;
    }

    /// <summary>
    /// Progreso normalizado [0, 1] hacia el desbloqueo de esta categoría, a
    /// partir del valor actual de su métrica asignada. Si ya está
    /// desbloqueada, el progreso es siempre 1 (completo).
    /// </summary>
    public double ObtenerProgresoNormalizado(double valorMetrica)
    {
        if (desbloqueada)
        {
            return 1d;
        }

        double requisito = ObtenerRequisitoDescubrimiento();

        if (requisito <= 0d)
        {
            return 1d;
        }

        if (valorMetrica <= 0d)
        {
            return 0d;
        }

        return Math.Clamp(valorMetrica / requisito, 0d, 1d);
    }

    /// <summary>
    /// Estado de progreso actual (Oculto, Proximo o Desbloqueado) a partir
    /// del valor actual de la métrica asignada. Consulta pura: no modifica
    /// el desbloqueo permanente (ver RevisarDesbloqueoPermanente).
    /// </summary>
    public Productor.EstadoProgresoEdificio ObtenerEstadoProgreso(double valorMetrica)
    {
        if (datosInfraestructura == null)
        {
            return Productor.EstadoProgresoEdificio.Oculto;
        }

        if (desbloqueada)
        {
            return Productor.EstadoProgresoEdificio.Desbloqueado;
        }

        double requisito = ObtenerRequisitoDescubrimiento();

        if (requisito <= 0d || valorMetrica >= requisito)
        {
            return Productor.EstadoProgresoEdificio.Desbloqueado;
        }

        double progresoNormalizado = ObtenerProgresoNormalizado(valorMetrica);
        double umbralProximo = configuracionProgreso != null
            ? configuracionProgreso.UmbralAparicionProximo
            : 0.8d;

        return progresoNormalizado >= umbralProximo
            ? Productor.EstadoProgresoEdificio.Proximo
            : Productor.EstadoProgresoEdificio.Oculto;
    }

    /// <summary>
    /// Revisa si, con el valor de métrica recibido, esta categoría debe
    /// quedar desbloqueada PERMANENTEMENTE por primera vez. Mismo
    /// comportamiento que Productor.RevisarDesbloqueoPermanente.
    /// </summary>
    public bool RevisarDesbloqueoPermanente(double valorMetrica)
    {
        if (desbloqueada || datosInfraestructura == null)
        {
            return false;
        }

        double requisito = ObtenerRequisitoDescubrimiento();

        if (requisito <= 0d || valorMetrica >= requisito)
        {
            desbloqueada = true;
            OnDatosCambiados?.Invoke();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Requisito de métrica para comprar el SIGUIENTE nivel (el nivel
    /// nivelActual+1). Distinto del requisito de descubrimiento salvo para
    /// el primer nivel: cada nivel adicional pide más que el anterior.
    /// </summary>
    public double ObtenerRequisitoSiguienteNivel()
    {
        if (TieneNivelMaximo())
        {
            return double.PositiveInfinity;
        }

        return ObtenerRequisitoNivel(nivelActual);
    }

    /// <summary>Costo en Agonía del siguiente nivel.</summary>
    public double ObtenerCostoSiguienteNivel()
    {
        if (TieneNivelMaximo())
        {
            return double.PositiveInfinity;
        }

        return ObtenerCostoNivel(nivelActual);
    }

    /// <summary>
    /// Indica si el siguiente nivel ya se puede comprar: la categoría debe
    /// estar desbloqueada, no haber alcanzado el máximo, y el valor de
    /// métrica recibido debe alcanzar el requisito de ese nivel.
    ///
    /// No comprueba Agonía: eso lo valida Gestor_Economia, que es quien
    /// autoriza el gasto real.
    /// </summary>
    public bool PuedeComprarSiguienteNivel(double valorMetrica)
    {
        if (!desbloqueada || TieneNivelMaximo())
        {
            return false;
        }

        return valorMetrica >= ObtenerRequisitoSiguienteNivel();
    }

    /// <summary>
    /// Compra el siguiente nivel. Solo sube el contador y avisa: el gasto de
    /// Agonía lo hace y lo valida Gestor_Economia, igual que con edificios y
    /// mejoras locales.
    /// </summary>
    public bool ComprarSiguienteNivel(double valorMetrica)
    {
        if (!PuedeComprarSiguienteNivel(valorMetrica))
        {
            return false;
        }

        nivelActual++;

        OnDatosCambiados?.Invoke();

        return true;
    }

    /// <summary>
    /// Revisa si están todas las referencias necesarias.
    /// </summary>
    private void VerificarReferencias()
    {
        if (datosInfraestructura == null)
        {
            Debug.LogError("Infraestructura sin DatosInfraestructura asignada en el objeto: " + gameObject.name, this);
        }

        if (configuracionProgreso == null)
        {
            Debug.LogError("Infraestructura sin ConfiguracionProgreso asignada en el objeto: " + gameObject.name, this);
        }
    }
}
