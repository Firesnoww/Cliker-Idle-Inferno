using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI_ZonaMejorasObtenidas
///
/// Mantiene la zona visual que representa, mediante un icono por cada nivel
/// ya comprado, el conjunto completo de mejoras obtenidas del juego: tanto
/// las mejoras locales de los 21 edificios como los niveles de las 5
/// categorías de Infraestructura, en el mismo panel.
///
/// Trabaja exclusivamente contra IFuenteDeNivelesObtenidos: no conoce
/// Productor ni Infraestructura como tipos concretos, así que no hay que
/// tocar este script si en el futuro aparece un tercer sistema con la misma
/// forma (por ejemplo, mejoras del Gachapón).
///
/// Es un espejo directo de NivelObtenidoActual de cada fuente: en todo
/// momento existen exactamente tantos iconos como nivel tenga esa fuente.
/// No hay ningún otro criterio.
///
/// Responsabilidades:
/// 1. Esperar a que Gestor_Economia registre los Productores y las
///    Infraestructuras generados.
/// 2. Suscribirse al evento OnDatosCambiados de cada uno.
/// 3. Ante cada aviso, sincronizar el número de iconos de ESA fuente para
///    que coincida exactamente con su nivel actual: crear los que falten,
///    destruir los que sobren.
/// 4. Mantener los iconos agrupados por fuente y ordenados por
///    OrdenParaListado, igual que el resto de listas del juego.
///
/// Importante:
/// - No tiene Update(): todo el trabajo ocurre como reacción a
///   OnDatosCambiados. No hace falta ningún evento nuevo.
/// - Comprar una UNIDAD de un edificio (sin comprar mejora) también dispara
///   OnDatosCambiados; como el nivel obtenido no cambió, la sincronización
///   no hace nada en ese caso (compara conteos, no reconstruye si ya coinciden).
/// - Un reinicio de depuración pone el nivel en 0 y dispara OnDatosCambiados
///   igual que una compra: por eso, sin código adicional, un reinicio hace
///   desaparecer todos los iconos de esa fuente.
/// - Para que los iconos de Infraestructura queden agrupados después de los
///   de edificios (y no intercalados por coincidencia de números), las 5
///   categorías deben usar valores de ordenProgresion mayores que los 21
///   edificios (ver instrucciones al crear esos assets).
/// </summary>
public class UI_ZonaMejorasObtenidas : MonoBehaviour
{
    [Header("Prefab y contenedor")]
    [Tooltip("Prefab del icono de una mejora obtenida. Debe tener el componente UI_IconoMejoraObtenida.")]
    [SerializeField] private GameObject prefabIcono;

    [Tooltip("Transform donde se instanciarán los iconos (el contenedor de la zona de Mejoras obtenidas).")]
    [SerializeField] private RectTransform contenedor;

    [Header("Economía")]
    [Tooltip("Gestor de economía del que se consultan los Productores y las Infraestructuras registrados.")]
    [SerializeField] private Gestor_Economia gestorEconomia;

    /// <summary>
    /// Iconos actualmente instanciados para cada fuente, en el orden en que
    /// representan sus niveles (índice 0 = nivel 1, índice 1 = nivel 2,
    /// etc.). El tamaño de esta lista SIEMPRE coincide con
    /// NivelObtenidoActual justo después de sincronizar.
    /// </summary>
    private readonly Dictionary<IFuenteDeNivelesObtenidos, List<UI_IconoMejoraObtenida>> iconosPorFuente = new Dictionary<IFuenteDeNivelesObtenidos, List<UI_IconoMejoraObtenida>>();

    /// <summary>
    /// Delegado de suscripción usado por cada fuente, guardado para poder
    /// desuscribirse correctamente en OnDestroy.
    /// </summary>
    private readonly Dictionary<IFuenteDeNivelesObtenidos, Action> manejadoresPorFuente = new Dictionary<IFuenteDeNivelesObtenidos, Action>();

    /// <summary>True una vez que ya se recorrieron y suscribieron los Productores registrados.</summary>
    private bool productoresInicializados;

    /// <summary>True una vez que ya se recorrieron y suscribieron las Infraestructuras registradas.</summary>
    private bool infraestructurasInicializadas;

    /// <summary>
    /// Start:
    /// - valida la configuración del Inspector
    /// - se suscribe a OnProductoresRegistrados y OnInfraestructurasRegistradas
    /// - si alguno ya estaba registrado (el orden de Start() entre objetos de
    ///   la escena no está garantizado), se inicializa de una vez
    /// </summary>
    private void Start()
    {
        if (!VerificarConfiguracion())
        {
            return;
        }

        gestorEconomia.OnProductoresRegistrados += InicializarConProductores;
        gestorEconomia.OnInfraestructurasRegistradas += InicializarConInfraestructuras;

        if (gestorEconomia.ProductoresRegistrados.Count > 0)
        {
            InicializarConProductores();
        }

        if (gestorEconomia.InfraestructurasRegistradas.Count > 0)
        {
            InicializarConInfraestructuras();
        }
    }

    /// <summary>
    /// Se desuscribe de todos los eventos al destruirse.
    /// </summary>
    private void OnDestroy()
    {
        if (gestorEconomia != null)
        {
            gestorEconomia.OnProductoresRegistrados -= InicializarConProductores;
            gestorEconomia.OnInfraestructurasRegistradas -= InicializarConInfraestructuras;
        }

        foreach (KeyValuePair<IFuenteDeNivelesObtenidos, Action> par in manejadoresPorFuente)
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

        if (prefabIcono == null)
        {
            Debug.LogError("UI_ZonaMejorasObtenidas: falta asignar prefabIcono.", this);
            configuracionValida = false;
        }

        if (contenedor == null)
        {
            Debug.LogError("UI_ZonaMejorasObtenidas: falta asignar el contenedor de la zona.", this);
            configuracionValida = false;
        }

        if (gestorEconomia == null)
        {
            Debug.LogError("UI_ZonaMejorasObtenidas: falta asignar gestorEconomia.", this);
            configuracionValida = false;
        }

        return configuracionValida;
    }

    private void InicializarConProductores()
    {
        if (productoresInicializados)
        {
            return;
        }

        productoresInicializados = true;

        foreach (Productor productor in gestorEconomia.ProductoresRegistrados)
        {
            if (productor != null)
            {
                RegistrarFuente(productor);
            }
        }
    }

    private void InicializarConInfraestructuras()
    {
        if (infraestructurasInicializadas)
        {
            return;
        }

        infraestructurasInicializadas = true;

        foreach (Infraestructura infraestructura in gestorEconomia.InfraestructurasRegistradas)
        {
            if (infraestructura != null)
            {
                RegistrarFuente(infraestructura);
            }
        }
    }

    /// <summary>
    /// Se suscribe al evento OnDatosCambiados de una fuente y sincroniza sus
    /// iconos de una vez, para reflejar de inmediato el progreso que traiga
    /// una partida recién cargada.
    /// </summary>
    private void RegistrarFuente(IFuenteDeNivelesObtenidos fuente)
    {
        IFuenteDeNivelesObtenidos fuenteCapturada = fuente;
        Action manejador = () => SincronizarIconos(fuenteCapturada);

        fuenteCapturada.OnDatosCambiados += manejador;
        manejadoresPorFuente[fuenteCapturada] = manejador;

        SincronizarIconos(fuenteCapturada);
    }

    /// <summary>
    /// Ajusta el número de iconos de una fuente para que coincida
    /// exactamente con su nivel obtenido actual. Crea los que falten,
    /// destruye los que sobren. No hace nada si el conteo ya coincide.
    /// </summary>
    private void SincronizarIconos(IFuenteDeNivelesObtenidos fuente)
    {
        if (!iconosPorFuente.TryGetValue(fuente, out List<UI_IconoMejoraObtenida> iconos))
        {
            iconos = new List<UI_IconoMejoraObtenida>();
            iconosPorFuente[fuente] = iconos;
        }

        int nivelObjetivo = fuente.NivelObtenidoActual;

        while (iconos.Count > nivelObjetivo)
        {
            UI_IconoMejoraObtenida sobrante = iconos[iconos.Count - 1];
            iconos.RemoveAt(iconos.Count - 1);

            if (sobrante != null)
            {
                Destroy(sobrante.gameObject);
            }
        }

        while (iconos.Count < nivelObjetivo)
        {
            int nivelDelIcono = iconos.Count + 1;
            UI_IconoMejoraObtenida nuevoIcono = CrearIcono(fuente, nivelDelIcono);

            if (nuevoIcono == null)
            {
                // La fuente o el prefab no están bien configurados: se
                // detiene aquí para no repetir el mismo error indefinidamente.
                break;
            }

            iconos.Add(nuevoIcono);
        }
    }

    /// <summary>
    /// Instancia un icono para un nivel concreto de una fuente concreta, y
    /// lo coloca en su posición correcta: agrupado con los demás iconos de
    /// esa misma fuente, y esos grupos ordenados por OrdenParaListado.
    /// </summary>
    private UI_IconoMejoraObtenida CrearIcono(IFuenteDeNivelesObtenidos fuente, int nivel)
    {
        GameObject instancia = Instantiate(prefabIcono, contenedor);
        instancia.name = "MejoraObtenida_" + fuente.NombreMostrado + "_Nivel" + nivel;

        UI_IconoMejoraObtenida icono = instancia.GetComponent<UI_IconoMejoraObtenida>();

        if (icono == null)
        {
            Debug.LogError("UI_ZonaMejorasObtenidas: prefabIcono no tiene UI_IconoMejoraObtenida. Se destruye la instancia generada para '" + fuente.NombreMostrado + "'.", this);
            Destroy(instancia);
            return null;
        }

        icono.Inicializar(fuente, nivel);
        instancia.transform.SetSiblingIndex(CalcularIndiceInsercion(fuente));

        return icono;
    }

    /// <summary>
    /// Calcula en qué posición de la lista debe insertarse el icono nuevo:
    /// después de todos los iconos de fuentes con OrdenParaListado menor, y
    /// después de los iconos que ya existan de esta misma fuente.
    /// </summary>
    private int CalcularIndiceInsercion(IFuenteDeNivelesObtenidos fuente)
    {
        int indice = 0;

        foreach (KeyValuePair<IFuenteDeNivelesObtenidos, List<UI_IconoMejoraObtenida>> par in iconosPorFuente)
        {
            if (par.Key == fuente)
            {
                indice += par.Value.Count;
                continue;
            }

            if (par.Key.OrdenParaListado < fuente.OrdenParaListado)
            {
                indice += par.Value.Count;
            }
        }

        return indice;
    }
}
