using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GeneradorEdificios
///
/// Este script crea, una sola vez al iniciar la partida, las tarjetas de los
/// 21 edificios a partir de un único prefab y de los 21 assets DatosEdificio.
///
/// Responsabilidades:
/// 1. Ordenar los DatosEdificio por ordenProgresion.
/// 2. Validar que no falten referencias y que no haya IDs duplicados.
/// 3. Instanciar una tarjeta por edificio dentro del contenedor de la lista.
/// 4. Inicializar el Productor y el UI_Productor de cada tarjeta por código,
///    para no tener que asignar 21 veces las mismas referencias en el
///    Inspector.
/// 5. Registrar todos los Productores creados en Gestor_Economia.
/// 6. Calcular el estado inicial de progreso (Oculto/Proximo/Desbloqueado)
///    de cada tarjeta, y mantenerlo al día después.
///
/// Importante:
/// - Este script NO conoce mejoras, infraestructura, eventos, gachapón ni
///   prestigio. Solo genera las tarjetas y gestiona su progreso de desbloqueo.
/// - No usa Resources.LoadAll ni ningún otro tipo de búsqueda global: los 21
///   DatosEdificio se asignan una sola vez en el Inspector de este mismo
///   objeto, igual que el prefab, el contenedor y la configuración de progreso.
/// - El progreso se mide con la Agonía ACTUAL (OnAgoniaCambio), no con la
///   histórica: antes de desbloquearse, una tarjeta puede pasar de Proximo a
///   Oculto si el jugador gasta Agonía, y eso es intencional. Por eso una
///   tarjeta permanece en la lista de pendientes mientras NO esté
///   desbloqueada permanentemente; solo sale de ahí (y deja de revisarse) en
///   cuanto Productor fija su desbloqueo para siempre.
/// </summary>
public class GeneradorEdificios : MonoBehaviour
{
    [Header("Prefab y contenedor")]
    [Tooltip("Prefab de la tarjeta de edificio. Debe tener los componentes Productor y UI_Productor.")]
    [SerializeField] private GameObject prefabTarjeta;

    [Tooltip("Transform donde se instanciarán las 21 tarjetas (el que tiene el VerticalLayoutGroup de la lista de edificios).")]
    [SerializeField] private RectTransform contenedor;

    [Header("Datos de diseño")]
    [Tooltip("Configuración de progreso compartida por todos los edificios (metas y costos de mejora local, porcentaje de sellado).")]
    [SerializeField] private ConfiguracionProgreso configuracionProgreso;

    [Tooltip("Los 21 assets DatosEdificio del juego. El orden en esta lista no importa: las tarjetas se ordenan automáticamente por ordenProgresion.")]
    [SerializeField] private DatosEdificio[] datosEdificios;

    [Header("Economía")]
    [Tooltip("Gestor de economía donde se registrarán los Productores generados.")]
    [SerializeField] private Gestor_Economia gestorEconomia;

    /// <summary>
    /// Tarjetas que todavía no llegaron al estado Desbloqueado PERMANENTE.
    /// Es la única lista que se revisa cuando cambia la Agonía actual: una
    /// tarjeta pendiente puede oscilar entre Oculto y Proximo libremente
    /// mientras se revisa, y solo sale de esta lista (dejando de revisarse)
    /// cuando su desbloqueo queda fijado para siempre.
    /// </summary>
    private readonly List<UI_Productor> tarjetasPendientesDeDescubrir = new List<UI_Productor>();

    /// <summary>
    /// Todas las tarjetas generadas, en el orden final de ordenProgresion.
    /// Se usa para reconstruir tarjetasPendientesDeDescubrir tras un reinicio,
    /// que devuelve a estado Oculto (o Proximo) tarjetas ya desbloqueadas.
    /// </summary>
    private readonly List<UI_Productor> todasLasTarjetas = new List<UI_Productor>();

    /// <summary>
    /// Start:
    /// - valida la configuración recibida en el Inspector
    /// - genera las 21 tarjetas
    /// - se suscribe a los eventos de Gestor_Economia
    /// - calcula el estado inicial de descubrimiento
    /// </summary>
    private void Start()
    {
        if (!VerificarConfiguracion())
        {
            return;
        }

        // No hace falta cargar nada aquí: Gestor_Guardado restaura la
        // economía desde su Awake, y Unity garantiza que todos los Awake
        // corren antes que cualquier Start. Cuando se llega a este punto, la
        // Agonía actual ya tiene su valor real, así que el estado inicial
        // de las tarjetas se calcula bien a la primera.
        GenerarTarjetas();

        gestorEconomia.OnAgoniaCambio += RevisarDescubrimientoPendientes;
        gestorEconomia.OnReinicio += ReiniciarDescubrimiento;

        RevisarDescubrimientoPendientes();
    }

    /// <summary>
    /// Se desuscribe de los eventos de Gestor_Economia al destruirse, para no
    /// dejar referencias colgadas si la escena cambia.
    /// </summary>
    private void OnDestroy()
    {
        if (gestorEconomia == null)
        {
            return;
        }

        gestorEconomia.OnAgoniaCambio -= RevisarDescubrimientoPendientes;
        gestorEconomia.OnReinicio -= ReiniciarDescubrimiento;
    }

    /// <summary>
    /// Comprueba que todas las referencias necesarias para generar los
    /// edificios estén asignadas. Si falta algo crítico, cancela la
    /// generación en lugar de fallar a medias con tarjetas mal formadas.
    /// </summary>
    private bool VerificarConfiguracion()
    {
        bool configuracionValida = true;

        if (prefabTarjeta == null)
        {
            Debug.LogError("GeneradorEdificios: falta asignar prefabTarjeta.", this);
            configuracionValida = false;
        }

        if (contenedor == null)
        {
            Debug.LogError("GeneradorEdificios: falta asignar el contenedor de la lista.", this);
            configuracionValida = false;
        }

        if (configuracionProgreso == null)
        {
            Debug.LogError("GeneradorEdificios: falta asignar configuracionProgreso.", this);
            configuracionValida = false;
        }

        if (gestorEconomia == null)
        {
            Debug.LogError("GeneradorEdificios: falta asignar gestorEconomia.", this);
            configuracionValida = false;
        }

        if (datosEdificios == null || datosEdificios.Length == 0)
        {
            Debug.LogError("GeneradorEdificios: la lista de datosEdificios está vacía.", this);
            configuracionValida = false;
        }

        return configuracionValida;
    }

    /// <summary>
    /// Ordena los DatosEdificio por ordenProgresion, instancia una tarjeta
    /// por cada uno, la inicializa por código y registra su Productor en
    /// Gestor_Economia.
    ///
    /// Descarta con un error cualquier DatosEdificio nulo o con un ID
    /// repetido, para no generar dos tarjetas controlando el mismo progreso
    /// guardado.
    /// </summary>
    private void GenerarTarjetas()
    {
        var datosOrdenados = new List<DatosEdificio>(datosEdificios);
        datosOrdenados.Sort((a, b) =>
        {
            int ordenA = a != null ? a.ordenProgresion : int.MaxValue;
            int ordenB = b != null ? b.ordenProgresion : int.MaxValue;
            return ordenA.CompareTo(ordenB);
        });

        var idsVistos = new HashSet<int>();
        var productoresGenerados = new List<Productor>();

        foreach (DatosEdificio datos in datosOrdenados)
        {
            if (datos == null)
            {
                Debug.LogError("GeneradorEdificios: hay un elemento vacío en datosEdificios. Se omite.", this);
                continue;
            }

            if (!idsVistos.Add(datos.id))
            {
                Debug.LogError("GeneradorEdificios: ID duplicado (" + datos.id + ") en el asset '" + datos.name + "'. Se omite esta tarjeta.", this);
                continue;
            }

            GameObject instancia = Instantiate(prefabTarjeta, contenedor);
            instancia.name = "Tarjeta_" + datos.nombre;

            var productor = instancia.GetComponent<Productor>();
            var uiProductor = instancia.GetComponent<UI_Productor>();

            if (productor == null || uiProductor == null)
            {
                Debug.LogError("GeneradorEdificios: prefabTarjeta no tiene Productor y UI_Productor. Se destruye la instancia generada para '" + datos.nombre + "'.", this);
                Destroy(instancia);
                continue;
            }

            // Se inicializan aquí mismo, en el mismo frame de la instanciación
            // y antes de que Unity llegue a llamar a Start() de estos
            // componentes, así nunca muestran datos a medias.
            productor.Inicializar(datos, configuracionProgreso);
            uiProductor.Inicializar(productor, gestorEconomia);

            // Oculta por defecto hasta la primera revisión de descubrimiento:
            // evita que se vea un parpadeo con el contenido de ejemplo del prefab.
            instancia.SetActive(false);

            productoresGenerados.Add(productor);
            todasLasTarjetas.Add(uiProductor);
            tarjetasPendientesDeDescubrir.Add(uiProductor);
        }

        gestorEconomia.EstablecerProductores(productoresGenerados);
    }

    /// <summary>
    /// Revisa únicamente las tarjetas que todavía no llegaron al desbloqueo
    /// permanente y actualiza su estado visual según la Agonía ACTUAL.
    ///
    /// Una tarjeta pendiente puede pasar de Oculto a Proximo y viceversa
    /// varias veces mientras el jugador gana y gasta Agonía: eso es
    /// intencional y no la saca de la lista. Solo se quita cuando su
    /// desbloqueo queda fijado para siempre, así que con el tiempo esta
    /// revisión se vuelve cada vez más barata hasta no hacer nada cuando ya
    /// están todos los edificios desbloqueados.
    /// </summary>
    private void RevisarDescubrimientoPendientes()
    {
        if (tarjetasPendientesDeDescubrir.Count == 0)
        {
            return;
        }

        double agoniaActual = gestorEconomia.Agonia;

        for (int i = tarjetasPendientesDeDescubrir.Count - 1; i >= 0; i--)
        {
            bool yaDesbloqueado = tarjetasPendientesDeDescubrir[i].ActualizarEstadoProgreso(agoniaActual);

            if (yaDesbloqueado)
            {
                tarjetasPendientesDeDescubrir.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Se ejecuta cuando Gestor_Economia termina un reinicio total.
    ///
    /// La Agonía actual y el desbloqueo permanente de cada Productor ya
    /// volvieron a su estado inicial en ese momento, así que todas las
    /// tarjetas (incluidas las ya desbloqueadas) vuelven a considerarse
    /// pendientes y se recalcula su estado desde cero.
    /// </summary>
    private void ReiniciarDescubrimiento()
    {
        tarjetasPendientesDeDescubrir.Clear();
        tarjetasPendientesDeDescubrir.AddRange(todasLasTarjetas);

        RevisarDescubrimientoPendientes();
    }
}
