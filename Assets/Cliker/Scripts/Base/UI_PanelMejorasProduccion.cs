using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI_PanelMejorasProduccion
///
/// Este script gestiona la lista dinámica y GLOBAL de mejoras locales de
/// producción disponibles, en Mejoras → Producción.
///
/// "Global" significa que la lista no depende de ningún edificio
/// seleccionado: reúne, al mismo tiempo, la siguiente mejora pendiente de
/// TODOS los edificios que ya la tengan desbloqueada. Como cada Productor
/// solo puede tener una mejora pendiente a la vez (nunca dos niveles del
/// mismo edificio simultáneamente), como mucho hay una tarjeta por edificio.
///
/// Responsabilidades:
/// 1. Esperar a que Gestor_Economia registre los Productores generados.
/// 2. Suscribirse al evento OnDatosCambiados de cada Productor registrado.
/// 3. Por cada aviso de cambio, revisar si ESE edificio debe mostrar una
///    tarjeta de mejora, creándola o destruyéndola según corresponda.
/// 4. Mantener el orden de la lista según ordenProgresion del edificio.
///
/// Importante:
/// - No revisa las 21×15 = 315 mejoras posibles en cada Update: no tiene
///   Update() en absoluto. Todo el trabajo ocurre como reacción a un cambio
///   real, notificado por Productor.OnDatosCambiados.
/// - No hace falta suscribirse aparte al reinicio de Gestor_Economia: cada
///   Productor.ReiniciarDatos() también dispara su propio OnDatosCambiados,
///   así que un reinicio ya se propaga solo, edificio por edificio, por el
///   mismo camino que una compra normal.
/// - No conoce Infraestructura, Eventos ni Gachapón. Solo mejoras locales de
///   Producción.
/// </summary>
public class UI_PanelMejorasProduccion : MonoBehaviour
{
    [Header("Prefab y contenedor")]
    [Tooltip("Prefab de la tarjeta de mejora de producción. Debe tener el componente UI_MejoraProduccionItem.")]
    [SerializeField] private GameObject prefabTarjetaMejora;

    [Tooltip("Transform donde se instanciarán las tarjetas de mejora (el contenedor de la lista de Mejoras → Producción).")]
    [SerializeField] private RectTransform contenedor;

    [Header("Economía")]
    [Tooltip("Gestor de economía del que se consultan los Productores registrados y la Agonía disponible.")]
    [SerializeField] private Gestor_Economia gestorEconomia;

    /// <summary>
    /// Tarjeta activa actualmente por Productor. Como mucho hay una entrada
    /// por Productor: si un edificio no tiene ninguna mejora pendiente
    /// mostrable, simplemente no aparece en este diccionario.
    /// </summary>
    private readonly Dictionary<Productor, UI_MejoraProduccionItem> tarjetasActivas = new Dictionary<Productor, UI_MejoraProduccionItem>();

    /// <summary>
    /// Delegado de suscripción usado por cada Productor, guardado para poder
    /// desuscribirse correctamente en OnDestroy (no se puede desuscribir una
    /// lambda sin conservar la misma instancia que se usó para suscribirse).
    /// </summary>
    private readonly Dictionary<Productor, Action> manejadoresPorProductor = new Dictionary<Productor, Action>();

    /// <summary>
    /// True una vez que ya se recorrieron y suscribieron los Productores
    /// registrados. Evita repetir la suscripción si, por alguna razón,
    /// InicializarConProductores() llegara a invocarse más de una vez.
    /// </summary>
    private bool productoresInicializados;

    /// <summary>
    /// Start:
    /// - valida la configuración del Inspector
    /// - se suscribe a OnProductoresRegistrados de Gestor_Economia
    /// - si los Productores ya estaban registrados (el GeneradorEdificios
    ///   pudo haber corrido antes que este panel: Unity no garantiza el
    ///   orden de Start() entre objetos distintos), se inicializa de una vez
    /// </summary>
    private void Start()
    {
        if (!VerificarConfiguracion())
        {
            return;
        }

        gestorEconomia.OnProductoresRegistrados += InicializarConProductores;

        if (gestorEconomia.ProductoresRegistrados.Count > 0)
        {
            InicializarConProductores();
        }
    }

    /// <summary>
    /// Se desuscribe de todos los eventos al destruirse: del propio
    /// Gestor_Economia y de cada Productor al que se haya suscrito.
    /// </summary>
    private void OnDestroy()
    {
        if (gestorEconomia != null)
        {
            gestorEconomia.OnProductoresRegistrados -= InicializarConProductores;
        }

        foreach (KeyValuePair<Productor, Action> par in manejadoresPorProductor)
        {
            if (par.Key != null)
            {
                par.Key.OnDatosCambiados -= par.Value;
            }
        }
    }

    /// <summary>
    /// Comprueba que todas las referencias necesarias estén asignadas.
    /// </summary>
    private bool VerificarConfiguracion()
    {
        bool configuracionValida = true;

        if (prefabTarjetaMejora == null)
        {
            Debug.LogError("UI_PanelMejorasProduccion: falta asignar prefabTarjetaMejora.", this);
            configuracionValida = false;
        }

        if (contenedor == null)
        {
            Debug.LogError("UI_PanelMejorasProduccion: falta asignar el contenedor de la lista.", this);
            configuracionValida = false;
        }

        if (gestorEconomia == null)
        {
            Debug.LogError("UI_PanelMejorasProduccion: falta asignar gestorEconomia.", this);
            configuracionValida = false;
        }

        return configuracionValida;
    }

    /// <summary>
    /// Se suscribe al evento OnDatosCambiados de cada Productor registrado y
    /// hace la primera revisión de todos ellos, para mostrar de una vez las
    /// mejoras que ya correspondan (por ejemplo, al cargar una partida con
    /// progreso guardado).
    /// </summary>
    private void InicializarConProductores()
    {
        if (productoresInicializados)
        {
            return;
        }

        productoresInicializados = true;

        foreach (Productor productor in gestorEconomia.ProductoresRegistrados)
        {
            if (productor == null)
            {
                continue;
            }

            Productor productorCapturado = productor;
            Action manejador = () => RevisarProductor(productorCapturado);

            productorCapturado.OnDatosCambiados += manejador;
            manejadoresPorProductor[productorCapturado] = manejador;

            RevisarProductor(productorCapturado);
        }
    }

    /// <summary>
    /// Revisa si el Productor recibido debe mostrar actualmente una tarjeta
    /// de mejora, y aplica el resultado creando o quitando su tarjeta.
    ///
    /// Siempre se parte quitando cualquier tarjeta previa de este Productor
    /// (si la había) antes de decidir si corresponde una nueva. Esto es
    /// necesario porque, tras comprar una mejora, la tarjeta vieja (del
    /// nivel recién comprado) deja de ser válida sin importar si el
    /// siguiente nivel ya califica o no: no se puede reutilizar la misma
    /// tarjeta para dos niveles distintos, y decidir "crear" o "quitar" por
    /// separado (en vez de quitar siempre primero) dejaría la tarjeta vieja
    /// visible en el caso exacto de la Prueba 6 (el nivel siguiente ya
    /// califica en el mismo instante en que se compra el anterior).
    /// </summary>
    private void RevisarProductor(Productor productor)
    {
        if (tarjetasActivas.TryGetValue(productor, out UI_MejoraProduccionItem tarjetaExistente))
        {
            tarjetasActivas.Remove(productor);

            if (tarjetaExistente != null)
            {
                Destroy(tarjetaExistente.gameObject);
            }
        }

        bool debeMostrarse = productor.EstaConfigurado
            && !productor.TieneMaximaMejoraLocal()
            && productor.PuedeDesbloquearSiguienteMejoraLocal()
            && productor.ObtenerEstadoProgreso(gestorEconomia.Agonia) == Productor.EstadoProgresoEdificio.Desbloqueado;

        if (debeMostrarse)
        {
            CrearTarjeta(productor);
        }
    }

    /// <summary>
    /// Instancia una tarjeta de mejora para el Productor recibido, la
    /// inicializa y la coloca en su posición correcta dentro de la lista
    /// según ordenProgresion.
    /// </summary>
    private void CrearTarjeta(Productor productor)
    {
        GameObject instancia = Instantiate(prefabTarjetaMejora, contenedor);
        instancia.name = "Mejora_" + productor.Nombre + "_Nivel" + (productor.NivelMejoraLocal + 1);

        UI_MejoraProduccionItem item = instancia.GetComponent<UI_MejoraProduccionItem>();

        if (item == null)
        {
            Debug.LogError("UI_PanelMejorasProduccion: prefabTarjetaMejora no tiene UI_MejoraProduccionItem. Se destruye la instancia generada para '" + productor.Nombre + "'.", this);
            Destroy(instancia);
            return;
        }

        item.Inicializar(productor, gestorEconomia);
        instancia.transform.SetSiblingIndex(CalcularIndiceInsercion(productor));

        tarjetasActivas[productor] = item;
    }

    /// <summary>
    /// Calcula en qué posición de la lista debe insertarse la tarjeta nueva,
    /// contando cuántas tarjetas activas pertenecen a edificios con
    /// ordenProgresion menor. Como cada edificio aporta como mucho una
    /// tarjeta, ordenar solo por ordenProgresion ya es suficiente: nunca hay
    /// dos tarjetas activas del mismo edificio entre las que desempatar por
    /// nivel de mejora.
    /// </summary>
    private int CalcularIndiceInsercion(Productor productor)
    {
        int indice = 0;

        foreach (Productor otro in tarjetasActivas.Keys)
        {
            if (otro.OrdenProgresion < productor.OrdenProgresion)
            {
                indice++;
            }
        }

        return indice;
    }
}
