using TMPro;
using UnityEngine;
using UnityEngine.Serialization;
using UnityEngine.UI;

/// <summary>
/// UI_Productor
///
/// Este script controla la interfaz visual de UN edificio/productor.
///
/// Su trabajo es:
/// 1. Leer los datos del Productor asignado.
/// 2. Mostrar en pantalla:
///    - Nombre del edificio
///    - Costo actual
///    - Cantidad comprada
///    - Producción por unidad (el aporte de una sola unidad, aunque la
///      cantidad comprada sea 0: así el jugador sabe qué gana con la primera compra)
///    - Producción total actual (cantidad × producción por unidad)
/// 3. Permitir comprar ese edificio desde un botón.
/// 4. Bloquear el botón si no hay suficiente Agonía.
///
/// Importante:
/// - Este script NO guarda datos.
/// - Este script NO calcula la economía global.
/// - Este script solo muestra datos y envía la orden de compra al Gestor_Economia.
/// - Todos los valores económicos se leen como double, sin conversiones a float.
/// - La producción por unidad y la producción total se leen siempre desde
///   Productor (ObtenerProduccionPorUnidad / ObtenerProduccionTotal), nunca
///   directamente desde DatosEdificio.produccionBase: cuando existan mejoras
///   locales, infraestructura, eventos, prestigio, runas o aspectos, el valor
///   efectivo cambiará en Productor y esta tarjeta lo reflejará sin cambios.
/// - Los textos solo se reescriben cuando su contenido cambia, para no
///   reconstruir la malla de TMP en cada frame.
/// - Puede configurarse desde el Inspector (uso manual, como en el prototipo)
///   o desde código mediante Inicializar (uso del GeneradorEdificios).
/// - Mientras la tarjeta esté Oculta o Sellada, Update() no actualiza los
///   textos ni el botón: no tiene sentido refrescar datos que no se muestran.
/// - Los textos (costo, cantidad, por unidad, total) NO se refrescan en cada
///   Update: solo cambian cuando el Productor avisa mediante OnDatosCambiados
///   (compra de unidad, compra de mejora local o reinicio). Update() solo
///   revisa el estado del botón de compra, porque ese sí depende de la
///   Agonía actual, que cambia continuamente por la producción pasiva.
/// </summary>
public class UI_Productor : MonoBehaviour
{
    [Header("Referencias principales")]
    [Tooltip("Referencia al Productor que este panel UI representa.")]
    [SerializeField] private Productor productor;

    [Tooltip("Referencia al gestor central de economía.")]
    [SerializeField] private Gestor_Economia gestorEconomia;

    [Header("Textos de UI")]
    [Tooltip("Texto donde se mostrará el nombre del edificio.")]
    [SerializeField] private TMP_Text textNombre;

    [Tooltip("Texto donde se mostrará el costo actual del siguiente edificio.")]
    [SerializeField] private TMP_Text textCosto;

    [Tooltip("Texto donde se mostrará cuántos edificios de este tipo tiene el jugador.")]
    [SerializeField] private TMP_Text textCantidad;

    [Tooltip("Texto donde se mostrará la producción por unidad de este edificio (el aporte de UNA sola unidad, visible incluso con 0 compradas).")]
    [SerializeField] private TMP_Text textProduccionPorUnidad;

    [FormerlySerializedAs("textProduccion")]
    [Tooltip("Texto donde se mostrará la producción total actual de este edificio (cantidad × producción por unidad).")]
    [SerializeField] private TMP_Text textProduccionTotal;

    [Header("Botón de compra")]
    [Tooltip("Botón que compra este edificio.")]
    [SerializeField] private Button botonComprar;

    [Header("Icono")]
    [Tooltip("Imagen donde se muestra el icono del edificio (el campo 'icono' de su asset DatosEdificio). Opcional: si se deja vacío o el edificio no tiene icono, la tarjeta conserva su imagen por defecto.")]
    [SerializeField] private Image imagenIcono;

    [Header("Descubrimiento progresivo")]
    [Tooltip("Objeto que cubre la tarjeta mientras el edificio está en estado Proximo (candado, silueta, etc.). Debe tener una Image con Raycast Target activado para bloquear los botones de abajo.")]
    [SerializeField] private GameObject sellado;

    [Header("Depuración")]
    [Tooltip("Si está activo, imprime en consola el progreso calculado de este edificio cada vez que se revisa. Es temporal: se puede desactivar (o quitar) una vez confirmado que la progresión funciona. Al estar en el prefab, activarlo aquí afecta a las 21 tarjetas generadas.")]
    [SerializeField] private bool depurarProgreso;

    /// <summary>
    /// Estado de progreso aplicado actualmente a esta tarjeta.
    /// Empieza en Oculto: hasta que alguien llame a ActualizarEstadoProgreso
    /// con la Agonía actual real, la tarjeta no debe mostrar nada.
    /// </summary>
    private Productor.EstadoProgresoEdificio estadoActual = Productor.EstadoProgresoEdificio.Oculto;

    /// <summary>
    /// True cuando esta tarjeta ya fue configurada por código mediante
    /// Inicializar(). En ese caso Start() no repite el trabajo.
    /// </summary>
    private bool inicializadoPorCodigo;

    /// <summary>
    /// Últimos textos escritos en cada TMP_Text.
    ///
    /// Comparamos contra estos antes de asignar: cada escritura en un TMP_Text
    /// fuerza la reconstrucción de su malla, y con 21 tarjetas en pantalla
    /// hacerlo cada frame es el mayor coste de la interfaz.
    /// </summary>
    private string ultimoTextoCosto;
    private string ultimoTextoCantidad;
    private string ultimoTextoProduccionPorUnidad;
    private string ultimoTextoProduccionTotal;

    /// <summary>
    /// Último estado aplicado al botón de compra, para no reasignar
    /// 'interactable' cuando no ha cambiado.
    /// </summary>
    private bool ultimoEstadoBoton;

    /// <summary>
    /// Start:
    /// Se ejecuta una vez al inicio.
    ///
    /// Aquí validamos referencias importantes, escribimos el nombre (que nunca
    /// cambia) y forzamos una primera actualización para que la UI no aparezca
    /// vacía al comenzar el juego.
    ///
    /// Si el GeneradorEdificios ya llamó a Inicializar() por código, este
    /// trabajo ya se hizo y no se repite.
    /// </summary>
    private void Start()
    {
        if (inicializadoPorCodigo)
        {
            return;
        }

        VerificarReferencias();
        SuscribirseAProductor();
        ActualizarNombre();
        ActualizarUICompleta();
        ActualizarEstadoBoton(true);
    }

    /// <summary>
    /// Update:
    /// Se ejecuta una vez por frame, pero solo hace trabajo real cuando la
    /// tarjeta está Revelada.
    ///
    /// Mientras está Oculta, el GameObject está desactivado y Unity ni
    /// siquiera llama a este método. Mientras está Sellada, el GameObject sí
    /// está activo (ocupa su lugar en la lista) pero no hay nada que
    /// refrescar: los datos reales permanecen cubiertos.
    ///
    /// Solo se revisa el botón de compra aquí. Los textos (costo, cantidad,
    /// por unidad, total) NO se recalculan cada frame: ninguno de ellos
    /// cambia salvo que el Productor dispare OnDatosCambiados, y eso ya está
    /// cubierto por la suscripción hecha en Inicializar()/Start().
    /// </summary>
    private void Update()
    {
        if (estadoActual != Productor.EstadoProgresoEdificio.Desbloqueado)
        {
            return;
        }

        // En modo "Máx" el número de unidades que alcanza a pagar (y por
        // tanto el costo mostrado) cambia solo, a medida que sube la Agonía.
        if (gestorEconomia != null && gestorEconomia.CantidadCompra == 0)
        {
            ActualizarCosto();
        }

        ActualizarEstadoBoton(false);
    }

    /// <summary>
    /// Se desuscribe del Productor al destruirse, para no dejar un delegado
    /// apuntando a un componente que ya no existe.
    /// </summary>
    private void OnDestroy()
    {
        if (productor != null)
        {
            productor.OnDatosCambiados -= ActualizarUICompleta;
        }

        if (gestorEconomia != null)
        {
            gestorEconomia.Modificadores.OnCambio -= ActualizarUICompleta;
            gestorEconomia.OnCantidadCompraCambio -= ActualizarUICompleta;
        }

        Loc.OnIdiomaCambio -= AlCambiarIdioma;
    }

    /// <summary>
    /// Al cambiar de idioma hay que reescribir también el nombre, que el
    /// resto del tiempo no cambia nunca.
    /// </summary>
    private void AlCambiarIdioma()
    {
        ActualizarNombre();
        ActualizarUICompleta();
    }

    /// <summary>
    /// Configura esta tarjeta por código, para el caso en que se instancie
    /// dinámicamente desde un prefab (ver GeneradorEdificios).
    ///
    /// Debe llamarse inmediatamente después de Instantiate() y antes de que
    /// termine el frame actual, igual que Productor.Inicializar().
    /// </summary>
    public void Inicializar(Productor productorAsignado, Gestor_Economia gestorAsignado)
    {
        if (productorAsignado == null)
        {
            Debug.LogError("UI_Productor.Inicializar: se intentó inicializar con un Productor nulo en " + gameObject.name, this);
            return;
        }

        productor = productorAsignado;
        gestorEconomia = gestorAsignado;
        inicializadoPorCodigo = true;

        VerificarReferencias();
        SuscribirseAProductor();
        ActualizarNombre();
        ActualizarUICompleta();
        ActualizarEstadoBoton(true);
    }

    /// <summary>
    /// Se suscribe a los cambios de datos del Productor asignado, para
    /// refrescar los textos de la tarjeta solo cuando realmente cambia algo
    /// (compra de unidad, compra de mejora local o reinicio) en vez de en
    /// cada frame.
    /// </summary>
    private void SuscribirseAProductor()
    {
        if (productor != null)
        {
            productor.OnDatosCambiados += ActualizarUICompleta;
        }

        if (gestorEconomia != null)
        {
            // Una bonificación nueva (mejora, evento, prestigio...) cambia la
            // producción y los costos que muestra la tarjeta sin que el
            // Productor cambie ningún dato propio.
            gestorEconomia.Modificadores.OnCambio += ActualizarUICompleta;

            // Cambiar entre x1, x10, x100 y Máx cambia el costo mostrado.
            gestorEconomia.OnCantidadCompraCambio += ActualizarUICompleta;
        }

        Loc.OnIdiomaCambio += AlCambiarIdioma;
    }

    /// <summary>
    /// Permite asignar el objeto Sellado por código cuando no quede conectado
    /// directamente en el prefab. No hace falta llamarlo si ya está asignado
    /// en el Inspector del prefab, que es la forma recomendada.
    /// </summary>
    public void EstablecerSellado(GameObject objetoSellado)
    {
        sellado = objetoSellado;
    }

    /// <summary>
    /// Recalcula el estado de progreso de esta tarjeta (Oculto, Proximo o
    /// Desbloqueado) a partir de la Agonía ACTUAL disponible, y aplica el
    /// resultado de forma visual:
    ///
    /// - Oculto: desactiva toda la tarjeta.
    /// - Proximo: activa la tarjeta, activa el overlay 'Sellado' y bloquea el
    ///   botón de compra por lógica (no solo por el raycast del overlay).
    /// - Desbloqueado: desactiva el overlay y refresca todos los datos reales.
    ///
    /// Primero le pide al Productor que revise si, con esta Agonía, debe
    /// quedar desbloqueado permanentemente por primera vez (RevisarDesbloqueoPermanente).
    /// Solo después consulta el estado a mostrar (ObtenerEstadoProgreso), para
    /// que un desbloqueo recién conseguido se refleje en la misma pasada.
    ///
    /// Devuelve true cuando el edificio ya quedó Desbloqueado. Quien orquesta
    /// el progreso (GeneradorEdificios) usa ese valor para dejar de revisar
    /// esta tarjeta: una vez desbloqueada permanentemente, nunca vuelve a
    /// ocultarse aunque el jugador gaste su Agonía (solo un reinicio lo
    /// revierte). Antes de llegar a ese punto, en cambio, la tarjeta puede
    /// pasar de Proximo a Oculto y viceversa libremente.
    /// </summary>
    public bool ActualizarEstadoProgreso(double agoniaActual)
    {
        if (productor == null)
        {
            // Sin Productor no hay nada que descubrir. Se marca como resuelta
            // para que el generador no siga insistiendo con una tarjeta rota.
            return true;
        }

        productor.RevisarDesbloqueoPermanente(agoniaActual);
        estadoActual = productor.ObtenerEstadoProgreso(agoniaActual);

        if (depurarProgreso)
        {
            RegistrarProgresoEnConsola(agoniaActual);
        }

        switch (estadoActual)
        {
            case Productor.EstadoProgresoEdificio.Oculto:
                gameObject.SetActive(false);
                return false;

            case Productor.EstadoProgresoEdificio.Proximo:
                gameObject.SetActive(true);

                if (sellado != null)
                {
                    sellado.SetActive(true);
                }

                if (botonComprar != null)
                {
                    botonComprar.interactable = false;
                }

                return false;

            case Productor.EstadoProgresoEdificio.Desbloqueado:
            default:
                gameObject.SetActive(true);

                if (sellado != null)
                {
                    sellado.SetActive(false);
                }

                ActualizarNombre();
                ActualizarUICompleta();
                ActualizarEstadoBoton(true);

                return true;
        }
    }

    /// <summary>
    /// Escribe en consola el detalle del progreso calculado para este
    /// edificio. Solo se llama cuando depurarProgreso está activo.
    ///
    /// Es una herramienta temporal para verificar la fórmula de progresión
    /// (ver PruebasProgresoEdificios para las mismas comprobaciones de forma
    /// automatizada). No debe depender de ella ninguna lógica de juego.
    /// </summary>
    private void RegistrarProgresoEnConsola(double agoniaActual)
    {
        double progresoNormalizado = productor.ObtenerProgresoNormalizado(agoniaActual);

        Debug.Log(
            "[PROGRESO EDIFICIO] ID: " + productor.Id +
            " | Actual: " + agoniaActual.ToString("F2") +
            " | Requisito: " + productor.CostoBase.ToString("F2") +
            " | Normalizado: " + progresoNormalizado.ToString("F4") +
            " | Porcentaje: " + (progresoNormalizado * 100d).ToString("F2") + "%" +
            " | Estado: " + estadoActual,
            this);
    }

    /// <summary>
    /// Actualiza los textos variables del panel de este Productor:
    /// costo, cantidad, producción por unidad y producción total.
    ///
    /// Es el método que se ejecuta cada vez que el Productor avisa (mediante
    /// OnDatosCambiados) que algo suyo cambió, así como al inicializar la
    /// tarjeta y justo al revelarse.
    /// </summary>
    private void ActualizarUICompleta()
    {
        ActualizarCosto();
        ActualizarCantidad();
        ActualizarProduccionPorUnidad();
        ActualizarProduccionTotal();
    }

    /// <summary>
    /// Muestra el nombre del edificio.
    ///
    /// El nombre se toma directamente desde el Productor,
    /// que a su vez lo obtiene desde su ScriptableObject.
    ///
    /// Es público para que el futuro generador de tarjetas pueda refrescarlo
    /// justo después de inyectar los datos del edificio.
    /// </summary>
    public void ActualizarNombre()
    {
        if (textNombre == null || productor == null)
        {
            return;
        }

        textNombre.text = productor.Nombre;

        if (imagenIcono != null && productor.Icono != null)
        {
            imagenIcono.sprite = productor.Icono;
        }
    }

    /// <summary>
    /// Muestra el costo actual del siguiente edificio.
    ///
    /// Este valor cambia conforme sube la cantidad comprada,
    /// porque el precio escala con la fórmula del Productor.
    ///
    /// Usamos el FormateadorNumeros para que el costo
    /// se vea limpio cuando crezca mucho.
    /// </summary>
    private void ActualizarCosto()
    {
        if (textCosto == null || productor == null)
        {
            return;
        }

        int unidades = gestorEconomia != null ? gestorEconomia.ObtenerUnidadesAComprar(productor) : 1;
        double costoActual = productor.ObtenerCostoDeVarios(unidades);

        string nuevoTexto = unidades > 1
            ? Loc.T("ui.costo_varios", unidades, FormateadorNumeros.FormatearNumero(costoActual, 2))
            : Loc.T("ui.costo", FormateadorNumeros.FormatearNumero(costoActual, 2));

        if (nuevoTexto == ultimoTextoCosto)
        {
            return;
        }

        textCosto.text = nuevoTexto;
        ultimoTextoCosto = nuevoTexto;
    }

    /// <summary>
    /// Muestra la cantidad comprada de este edificio.
    /// </summary>
    private void ActualizarCantidad()
    {
        if (textCantidad == null || productor == null)
        {
            return;
        }

        string nuevoTexto = Loc.T("ui.cantidad", productor.CantidadEdificios);

        if (nuevoTexto == ultimoTextoCantidad)
        {
            return;
        }

        textCantidad.text = nuevoTexto;
        ultimoTextoCantidad = nuevoTexto;
    }

    /// <summary>
    /// Muestra la producción por unidad de este edificio: cuánto aporta UNA
    /// sola unidad, incluyendo el efecto de la mejora local (y, más
    /// adelante, de infraestructura, eventos, prestigio, runas y aspectos).
    ///
    /// Se muestra siempre, incluso con 0 unidades compradas, para que el
    /// jugador sepa qué va a ganar antes de comprar la primera.
    ///
    /// El valor se lee de Productor.ObtenerProduccionPorUnidad(), nunca de
    /// DatosEdificio.produccionBase directamente: así, cuando existan más
    /// fuentes de multiplicador, esta tarjeta seguirá mostrando el valor
    /// efectivo sin que haya que tocar la UI.
    /// </summary>
    private void ActualizarProduccionPorUnidad()
    {
        if (textProduccionPorUnidad == null || productor == null)
        {
            return;
        }

        double produccionPorUnidad = productor.ObtenerProduccionPorUnidad();
        string nuevoTexto = Loc.T("ui.por_unidad", FormateadorNumeros.FormatearNumero(produccionPorUnidad, 2));

        if (nuevoTexto == ultimoTextoProduccionPorUnidad)
        {
            return;
        }

        textProduccionPorUnidad.text = nuevoTexto;
        ultimoTextoProduccionPorUnidad = nuevoTexto;
    }

    /// <summary>
    /// Muestra la producción total actual de este edificio (cantidad
    /// comprada × producción por unidad).
    ///
    /// Ojo:
    /// Aquí estamos mostrando la producción de ESTE productor solamente,
    /// no la producción global del juego.
    ///
    /// Al comprar una unidad o una mejora local el valor cambia de
    /// inmediato, porque se lee directamente del Productor en lugar de
    /// guardarse aparte.
    /// </summary>
    private void ActualizarProduccionTotal()
    {
        if (textProduccionTotal == null || productor == null)
        {
            return;
        }

        double produccionTotal = productor.ObtenerProduccionTotal();
        string nuevoTexto = Loc.T("ui.produccion_total", FormateadorNumeros.FormatearNumero(produccionTotal, 2));

        if (nuevoTexto == ultimoTextoProduccionTotal)
        {
            return;
        }

        textProduccionTotal.text = nuevoTexto;
        ultimoTextoProduccionTotal = nuevoTexto;
    }

    /// <summary>
    /// Activa o desactiva el botón de compra dependiendo de si
    /// el jugador tiene suficiente Agonía para comprar este edificio.
    /// </summary>
    /// <param name="forzar">
    /// Si es true se aplica el estado aunque coincida con el anterior.
    /// Se usa en Start, cuando todavía no hay estado previo válido.
    /// </param>
    private void ActualizarEstadoBoton(bool forzar)
    {
        if (botonComprar == null || productor == null || gestorEconomia == null)
        {
            return;
        }

        // El costo es el del lote completo que compraría una pulsación
        // según el modo activo (x1, x10, x100 o Máx).
        double costoActual = productor.ObtenerCostoDeVarios(gestorEconomia.ObtenerUnidadesAComprar(productor));

        // Si el jugador puede pagar el costo, el botón queda activo. Si no, se desactiva.
        bool puedeComprar = gestorEconomia.PuedeComprar(costoActual);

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
    /// Cuando se pulsa el botón:
    /// - se valida que existan referencias
    /// - se le pide al Gestor_Economia que intente comprar este Productor
    ///
    /// El Gestor_Economia sigue siendo quien autoriza realmente la compra.
    /// Este script solo manda la solicitud.
    /// </summary>
    public void ComprarDesdeBoton()
    {
        if (gestorEconomia == null)
        {
            Debug.LogError("UI_Productor: no hay Gestor_Economia asignado.", this);
            return;
        }

        if (productor == null)
        {
            Debug.LogError("UI_Productor: no hay Productor asignado.", this);
            return;
        }

        gestorEconomia.ComprarProductor(productor);
    }

    /// <summary>
    /// Verifica si las referencias principales están bien conectadas.
    ///
    /// Esto ayuda mucho a detectar errores de configuración
    /// en el Inspector al empezar.
    /// </summary>
    private void VerificarReferencias()
    {
        if (productor == null)
        {
            Debug.LogWarning("UI_Productor: no se asignó un Productor en el objeto " + gameObject.name, this);
        }

        if (gestorEconomia == null)
        {
            Debug.LogWarning("UI_Productor: no se asignó Gestor_Economia en el objeto " + gameObject.name, this);
        }

        if (textNombre == null)
        {
            Debug.LogWarning("UI_Productor: falta asignar textNombre en " + gameObject.name, this);
        }

        if (textCosto == null)
        {
            Debug.LogWarning("UI_Productor: falta asignar textCosto en " + gameObject.name, this);
        }

        if (textCantidad == null)
        {
            Debug.LogWarning("UI_Productor: falta asignar textCantidad en " + gameObject.name, this);
        }

        if (textProduccionPorUnidad == null)
        {
            Debug.LogWarning("UI_Productor: falta asignar textProduccionPorUnidad en " + gameObject.name, this);
        }

        if (textProduccionTotal == null)
        {
            Debug.LogWarning("UI_Productor: falta asignar textProduccionTotal en " + gameObject.name, this);
        }

        if (botonComprar == null)
        {
            Debug.LogWarning("UI_Productor: falta asignar botonComprar en " + gameObject.name, this);
        }

        if (sellado == null)
        {
            Debug.LogWarning("UI_Productor: falta asignar el objeto 'Sellado' en " + gameObject.name + ". La tarjeta no podrá mostrarse cubierta durante el estado Sellado.", this);
        }
    }
}
