using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// GeneradorInfraestructura
///
/// Crea, una sola vez al iniciar la partida, las tarjetas de las categorías
/// de Infraestructura a partir de un único prefab y de los assets
/// DatosInfraestructura configurados. Es el equivalente de GeneradorEdificios
/// para este sistema.
///
/// Responsabilidades:
/// 1. Ordenar los DatosInfraestructura por ordenProgresion.
/// 2. Validar que no falten referencias y que no haya IDs duplicados.
/// 3. Instanciar una tarjeta por categoría dentro del contenedor de su lista.
/// 4. Inicializar Infraestructura y UI_Infraestructura de cada tarjeta por código.
/// 5. Registrar todas las Infraestructuras creadas en Gestor_Economia.
/// 6. Mantener al día el estado de progreso (Oculto/Proximo/Desbloqueado) de
///    cada tarjeta.
///
/// Importante:
/// - Cada categoría puede usar una métrica distinta (cantidad de edificios,
///   producción actual, Agonía histórica o actual). Por eso este generador
///   se suscribe a TODOS los eventos que pueden mover alguna de esas cuatro
///   métricas: el cambio de Agonía (actual e histórica) desde Gestor_Economia,
///   y el aviso de cada Productor (que es lo único que puede cambiar la
///   cantidad total de edificios o la producción total). No hace falta
///   ningún evento nuevo para esto: ya existen todos.
/// - No revisa las 5 categorías en cada Update. Igual que GeneradorEdificios,
///   solo evalúa las que todavía no están desbloqueadas permanentemente.
/// </summary>
public class GeneradorInfraestructura : MonoBehaviour
{
    [Header("Prefab y contenedor")]
    [Tooltip("Prefab de la tarjeta de Infraestructura. Debe tener los componentes Infraestructura y UI_Infraestructura.")]
    [SerializeField] private GameObject prefabTarjeta;

    [Tooltip("Transform donde se instanciarán las tarjetas (el contenedor de la lista de compra de Infraestructura).")]
    [SerializeField] private RectTransform contenedor;

    [Header("Datos de diseño")]
    [Tooltip("Configuración de progreso compartida (de ahí se toma el porcentaje de aparición 'Proximo').")]
    [SerializeField] private ConfiguracionProgreso configuracionProgreso;

    [Tooltip("Los assets DatosInfraestructura del juego (una por categoría). El orden en esta lista no importa: se ordenan automáticamente por ordenProgresion.")]
    [SerializeField] private DatosInfraestructura[] datosInfraestructuras;

    [Header("Economía")]
    [Tooltip("Gestor de economía donde se registrarán las Infraestructuras generadas.")]
    [SerializeField] private Gestor_Economia gestorEconomia;

    /// <summary>Tarjetas que todavía no llegaron al estado Desbloqueado permanente.</summary>
    private readonly List<UI_Infraestructura> tarjetasPendientes = new List<UI_Infraestructura>();

    /// <summary>Todas las tarjetas generadas, usadas para reconstruir la lista de pendientes tras un reinicio.</summary>
    private readonly List<UI_Infraestructura> todasLasTarjetas = new List<UI_Infraestructura>();

    /// <summary>True una vez que ya se suscribió a cada Productor (para cubrir las métricas de edificios/producción).</summary>
    private bool suscritoAProductores;

    private void Start()
    {
        if (!VerificarConfiguracion())
        {
            return;
        }

        GenerarTarjetas();

        gestorEconomia.OnAgoniaCambio += RevisarPendientes;
        gestorEconomia.OnAgoniaHistoricaCambio += RevisarPendientes;
        gestorEconomia.OnReinicio += ReiniciarProgreso;

        gestorEconomia.OnProductoresRegistrados += SuscribirseAProductores;

        if (gestorEconomia.ProductoresRegistrados.Count > 0)
        {
            SuscribirseAProductores();
        }

        RevisarPendientes();
    }

    private void OnDestroy()
    {
        if (gestorEconomia == null)
        {
            return;
        }

        gestorEconomia.OnAgoniaCambio -= RevisarPendientes;
        gestorEconomia.OnAgoniaHistoricaCambio -= RevisarPendientes;
        gestorEconomia.OnReinicio -= ReiniciarProgreso;
        gestorEconomia.OnProductoresRegistrados -= SuscribirseAProductores;

        foreach (Productor productor in gestorEconomia.ProductoresRegistrados)
        {
            if (productor != null)
            {
                productor.OnDatosCambiados -= RevisarPendientes;
            }
        }
    }

    private bool VerificarConfiguracion()
    {
        bool configuracionValida = true;

        if (prefabTarjeta == null)
        {
            Debug.LogError("GeneradorInfraestructura: falta asignar prefabTarjeta.", this);
            configuracionValida = false;
        }

        if (contenedor == null)
        {
            Debug.LogError("GeneradorInfraestructura: falta asignar el contenedor de la lista.", this);
            configuracionValida = false;
        }

        if (configuracionProgreso == null)
        {
            Debug.LogError("GeneradorInfraestructura: falta asignar configuracionProgreso.", this);
            configuracionValida = false;
        }

        if (gestorEconomia == null)
        {
            Debug.LogError("GeneradorInfraestructura: falta asignar gestorEconomia.", this);
            configuracionValida = false;
        }

        if (datosInfraestructuras == null || datosInfraestructuras.Length == 0)
        {
            Debug.LogError("GeneradorInfraestructura: la lista de datosInfraestructuras está vacía.", this);
            configuracionValida = false;
        }

        return configuracionValida;
    }

    private void GenerarTarjetas()
    {
        var datosOrdenados = new List<DatosInfraestructura>(datosInfraestructuras);
        datosOrdenados.Sort((a, b) =>
        {
            int ordenA = a != null ? a.ordenProgresion : int.MaxValue;
            int ordenB = b != null ? b.ordenProgresion : int.MaxValue;
            return ordenA.CompareTo(ordenB);
        });

        var idsVistos = new HashSet<int>();
        var infraestructurasGeneradas = new List<Infraestructura>();

        foreach (DatosInfraestructura datos in datosOrdenados)
        {
            if (datos == null)
            {
                Debug.LogError("GeneradorInfraestructura: hay un elemento vacío en datosInfraestructuras. Se omite.", this);
                continue;
            }

            if (!idsVistos.Add(datos.id))
            {
                Debug.LogError("GeneradorInfraestructura: ID duplicado (" + datos.id + ") en el asset '" + datos.name + "'. Se omite esta tarjeta.", this);
                continue;
            }

            GameObject instancia = Instantiate(prefabTarjeta, contenedor);
            instancia.name = "Tarjeta_" + datos.nombre;

            var infraestructura = instancia.GetComponent<Infraestructura>();
            var uiInfraestructura = instancia.GetComponent<UI_Infraestructura>();

            if (infraestructura == null || uiInfraestructura == null)
            {
                Debug.LogError("GeneradorInfraestructura: prefabTarjeta no tiene Infraestructura y UI_Infraestructura. Se destruye la instancia generada para '" + datos.nombre + "'.", this);
                Destroy(instancia);
                continue;
            }

            infraestructura.Inicializar(datos, configuracionProgreso);
            uiInfraestructura.Inicializar(infraestructura, gestorEconomia);

            instancia.SetActive(false);

            infraestructurasGeneradas.Add(infraestructura);
            todasLasTarjetas.Add(uiInfraestructura);
            tarjetasPendientes.Add(uiInfraestructura);
        }

        gestorEconomia.EstablecerInfraestructuras(infraestructurasGeneradas);
    }

    /// <summary>
    /// Se suscribe al aviso de cada Productor, que es lo único que puede
    /// cambiar la cantidad total de edificios o la producción total: las dos
    /// métricas de Infraestructura que no tienen su propio evento en
    /// Gestor_Economia.
    /// </summary>
    private void SuscribirseAProductores()
    {
        if (suscritoAProductores)
        {
            return;
        }

        suscritoAProductores = true;

        foreach (Productor productor in gestorEconomia.ProductoresRegistrados)
        {
            if (productor != null)
            {
                productor.OnDatosCambiados += RevisarPendientes;
            }
        }
    }

    /// <summary>
    /// Revisa únicamente las tarjetas todavía no desbloqueadas
    /// permanentemente, usando la métrica propia de cada una.
    /// </summary>
    private void RevisarPendientes()
    {
        if (tarjetasPendientes.Count == 0)
        {
            return;
        }

        for (int i = tarjetasPendientes.Count - 1; i >= 0; i--)
        {
            UI_Infraestructura tarjeta = tarjetasPendientes[i];

            // El valor de la métrica se consulta por tarjeta porque cada una
            // puede usar una distinta. ActualizarEstadoProgreso necesita el
            // valor ya calculado, igual que UI_Productor recibe la Agonía ya
            // calculada en vez de leerla él mismo.
            double valorMetrica = tarjeta.Infraestructura != null
                ? gestorEconomia.ObtenerValorDeMetrica(tarjeta.Infraestructura.Metrica)
                : 0d;

            bool yaDesbloqueada = tarjeta.ActualizarEstadoProgreso(valorMetrica);

            if (yaDesbloqueada)
            {
                tarjetasPendientes.RemoveAt(i);
            }
        }
    }

    /// <summary>
    /// Se ejecuta cuando Gestor_Economia termina un reinicio total: todas
    /// las tarjetas (incluidas las ya desbloqueadas) vuelven a considerarse
    /// pendientes y se recalcula su estado desde cero.
    /// </summary>
    private void ReiniciarProgreso()
    {
        tarjetasPendientes.Clear();
        tarjetasPendientes.AddRange(todasLasTarjetas);

        RevisarPendientes();
    }
}
