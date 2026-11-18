using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_MejoraProduccionItem
///
/// Este script controla la interfaz visual de UNA tarjeta de mejora local de
/// producción, dentro de la lista dinámica de Mejoras → Producción.
///
/// Cada tarjeta muestra siempre la SIGUIENTE mejora pendiente de un edificio
/// concreto (nunca varias a la vez del mismo edificio: eso lo garantiza
/// Productor, que solo permite subir su nivel de mejora local de uno en uno).
///
/// Su trabajo es:
/// 1. Recibir el Productor dueño de la mejora y el Gestor_Economia.
/// 2. Mostrar nombre del edificio, nivel de la mejora, efecto, requisito y costo.
/// 3. Habilitar o deshabilitar el botón de compra según la Agonía disponible.
/// 4. Pedirle al Gestor_Economia que compre la mejora al pulsar el botón.
///
/// Importante:
/// - Esta tarjeta NO calcula metas, costos ni niveles por su cuenta: todo se
///   lee de métodos ya existentes en Productor (ObtenerMetaSiguienteMejoraLocal,
///   ObtenerCostoSiguienteMejoraLocal, NivelMejoraLocal, etc.).
/// - Esta tarjeta NO modifica la Agonía directamente ni guarda datos: eso es
///   responsabilidad exclusiva de Gestor_Economia y Productor.
/// - Esta tarjeta NO se autodestruye ni avisa a un panel con una llamada
///   directa. Cuando la compra tiene éxito, Productor dispara su evento
///   OnDatosCambiados, y es UI_PanelMejorasProduccion quien está escuchando
///   ese evento y decide destruir esta tarjeta (y crear la siguiente, si ya
///   corresponde). Así hay un solo camino de notificación en vez de dos.
/// - Los textos de nombre, nivel, efecto, requisito y costo se escriben una
///   sola vez en Inicializar(): mientras esta tarjeta exista, todos esos
///   valores describen la MISMA mejora pendiente y no cambian solos. Solo el
///   estado del botón se revisa cada frame, porque depende de la Agonía
///   actual, que sí cambia continuamente por la producción pasiva.
/// </summary>
public class UI_MejoraProduccionItem : MonoBehaviour
{
    [Header("Textos de la tarjeta")]
    [Tooltip("Texto donde se mostrará el nombre del edificio dueño de la mejora.")]
    [SerializeField] private TMP_Text textNombreEdificio;

    [Tooltip("Texto donde se mostrará el nivel de la mejora, por ejemplo '1/15'.")]
    [SerializeField] private TMP_Text textNivel;

    [Tooltip("Texto donde se mostrará el efecto de la mejora, por ejemplo 'Efecto: x2'.")]
    [SerializeField] private TMP_Text textEfecto;

    [Tooltip("Texto donde se mostrará la cantidad de edificios requerida, por ejemplo 'Requiere: 10 edificios'.")]
    [SerializeField] private TMP_Text textRequisito;

    [Tooltip("Texto donde se mostrará el costo en Agonía de la mejora.")]
    [SerializeField] private TMP_Text textCosto;

    [Tooltip("Imagen o icono de la mejora. Todavía no hay iconos definidos por mejora: queda como espacio preparado.")]
    [SerializeField] private Image imagenIcono;

    [Header("Botón de compra")]
    [Tooltip("Botón que compra esta mejora local.")]
    [SerializeField] private Button botonComprar;

    /// <summary>
    /// Productor dueño de la mejora que muestra esta tarjeta.
    /// Se asigna por código desde UI_PanelMejorasProduccion.
    /// </summary>
    private Productor productor;

    /// <summary>
    /// Gestor de economía usado para consultar si alcanza la Agonía y para
    /// pedir la compra. Se asigna por código desde UI_PanelMejorasProduccion.
    /// </summary>
    private Gestor_Economia gestorEconomia;

    /// <summary>
    /// Último estado aplicado al botón de compra, para no reasignar
    /// 'interactable' cuando no ha cambiado.
    /// </summary>
    private bool ultimoEstadoBoton;

    /// <summary>
    /// True desde que Inicializar() se ejecutó correctamente, para que
    /// Update() no intente trabajar con referencias todavía sin asignar.
    /// </summary>
    private bool inicializada;

    /// <summary>
    /// Update:
    /// Revisa únicamente si el botón de compra debe activarse o
    /// desactivarse, porque es lo único que puede cambiar sin que el
    /// Productor avise (la Agonía actual sube sola con la producción pasiva).
    /// </summary>
    private void Update()
    {
        if (!inicializada)
        {
            return;
        }

        ActualizarEstadoBoton(false);
    }

    /// <summary>
    /// Configura esta tarjeta con la mejora pendiente actual del Productor
    /// recibido, y escribe sus textos una sola vez.
    ///
    /// Debe llamarlo UI_PanelMejorasProduccion inmediatamente después de
    /// instanciar el prefab, con el Productor que ya cumple la condición
    /// para mostrar su siguiente mejora local.
    /// </summary>
    public void Inicializar(Productor productorAsignado, Gestor_Economia gestorAsignado)
    {
        if (productorAsignado == null)
        {
            Debug.LogError("UI_MejoraProduccionItem.Inicializar: se intentó inicializar con un Productor nulo en " + gameObject.name, this);
            return;
        }

        if (gestorAsignado == null)
        {
            Debug.LogError("UI_MejoraProduccionItem.Inicializar: se intentó inicializar con un Gestor_Economia nulo en " + gameObject.name, this);
            return;
        }

        productor = productorAsignado;
        gestorEconomia = gestorAsignado;

        VerificarReferencias();
        ActualizarTextos();
        ActualizarEstadoBoton(true);

        inicializada = true;
    }

    /// <summary>
    /// Escribe los textos de la tarjeta a partir de la mejora pendiente
    /// actual del Productor. Se llama una sola vez, en Inicializar(): esta
    /// tarjeta representa siempre la misma mejora mientras exista.
    /// </summary>
    private void ActualizarTextos()
    {
        if (textNombreEdificio != null)
        {
            textNombreEdificio.text = productor.Nombre;
        }

        if (textNivel != null)
        {
            int nivelMostrado = productor.NivelMejoraLocal + 1;
            int nivelMaximo = productor.ObtenerCantidadMaximaMejorasLocales();
            textNivel.text = Loc.T("mejora_local.nivel", nivelMostrado, nivelMaximo);
        }

        if (textEfecto != null)
        {
            textEfecto.text = Loc.T("mejora_local.efecto");
        }

        if (textRequisito != null)
        {
            int requisito = productor.ObtenerMetaSiguienteMejoraLocal();
            textRequisito.text = Loc.T("mejora_local.requiere", requisito);
        }

        if (textCosto != null)
        {
            double costo = productor.ObtenerCostoSiguienteMejoraLocal();
            textCosto.text = Loc.T("ui.costo", FormateadorNumeros.FormatearNumero(costo, 2));
        }
    }

    /// <summary>
    /// Activa o desactiva el botón de compra según si el jugador tiene
    /// Agonía suficiente para pagar el costo de esta mejora.
    /// </summary>
    /// <param name="forzar">
    /// Si es true se aplica el estado aunque coincida con el anterior. Se
    /// usa en Inicializar, cuando todavía no hay estado previo válido.
    /// </param>
    private void ActualizarEstadoBoton(bool forzar)
    {
        if (botonComprar == null || productor == null || gestorEconomia == null)
        {
            return;
        }

        double costo = productor.ObtenerCostoSiguienteMejoraLocal();
        bool puedeComprar = gestorEconomia.PuedeComprar(costo);

        if (!forzar && puedeComprar == ultimoEstadoBoton)
        {
            return;
        }

        botonComprar.interactable = puedeComprar;
        ultimoEstadoBoton = puedeComprar;
    }

    /// <summary>
    /// Método público para ser llamado desde el botón UI de compra.
    ///
    /// Le pide al Gestor_Economia que compre la mejora pendiente de ESTE
    /// Productor. Si la compra tiene éxito, Productor dispara
    /// OnDatosCambiados y es UI_PanelMejorasProduccion quien reacciona
    /// destruyendo esta tarjeta (y creando la siguiente, si corresponde).
    /// Si falla (falta Agonía), no pasa nada más: la tarjeta sigue igual y
    /// el botón seguirá reflejando que no alcanza en el siguiente Update().
    /// </summary>
    public void ComprarDesdeBoton()
    {
        if (gestorEconomia == null)
        {
            Debug.LogError("UI_MejoraProduccionItem: no hay Gestor_Economia asignado.", this);
            return;
        }

        if (productor == null)
        {
            Debug.LogError("UI_MejoraProduccionItem: no hay Productor asignado.", this);
            return;
        }

        gestorEconomia.ComprarMejoraLocal(productor);
    }

    /// <summary>
    /// Verifica si las referencias principales están bien conectadas.
    /// </summary>
    private void VerificarReferencias()
    {
        if (textNombreEdificio == null)
        {
            Debug.LogWarning("UI_MejoraProduccionItem: falta asignar textNombreEdificio en " + gameObject.name, this);
        }

        if (textNivel == null)
        {
            Debug.LogWarning("UI_MejoraProduccionItem: falta asignar textNivel en " + gameObject.name, this);
        }

        if (textEfecto == null)
        {
            Debug.LogWarning("UI_MejoraProduccionItem: falta asignar textEfecto en " + gameObject.name, this);
        }

        if (textRequisito == null)
        {
            Debug.LogWarning("UI_MejoraProduccionItem: falta asignar textRequisito en " + gameObject.name, this);
        }

        if (textCosto == null)
        {
            Debug.LogWarning("UI_MejoraProduccionItem: falta asignar textCosto en " + gameObject.name, this);
        }

        if (botonComprar == null)
        {
            Debug.LogWarning("UI_MejoraProduccionItem: falta asignar botonComprar en " + gameObject.name, this);
        }
    }
}
