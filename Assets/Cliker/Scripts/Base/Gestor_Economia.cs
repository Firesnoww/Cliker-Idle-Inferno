using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Gestor_Economia
///
/// Este script centraliza toda la economía principal del juego.
///
/// Responsabilidades actuales:
/// 1. Guardar la Agonía actual del jugador.
/// 2. Guardar la Agonía histórica total generada.
/// 3. Calcular la producción total por segundo sumando todos los Productores.
/// 4. Sumar Agonía automáticamente con el tiempo.
/// 5. Actualizar la interfaz principal.
/// 6. Comprar edificios.
/// 7. Comprar la mejora local de un edificio.
/// 8. Registrar los Productores y las categorías de Infraestructura generados
///    en tiempo de ejecución, y aplicar el efecto global de Infraestructura
///    sobre la producción total.
/// 9. Exponer y restaurar su estado para el sistema de guardado.
///
/// Importante:
/// - Este script es el único que debe modificar la Agonía global.
/// - Los Productores no gastan ni suman Agonía por su cuenta.
/// - Los Productores solo exponen datos y progreso propio.
/// - Toda la economía es double. No se convierte a float en ningún punto.
/// - Solo hay dos puntos de mutación de la moneda: AgregarAgonia y GastarAgonia.
///   Cualquier sistema futuro (eventos, prestigio, gachapón) debe pasar por ahí.
/// - Ya NO se asigna un arreglo de Productores a mano en el Inspector: el
///   GeneradorEdificios los crea e inscribe con EstablecerProductores().
/// - Este script YA NO escribe ni lee archivos ni PlayerPrefs. Solo sabe
///   volcar su estado a una estructura de datos plana (CapturarEstado) y
///   recuperarlo de ella (RestaurarEstado). Que eso acabe en un JSON, en la
///   nube o en cualquier otro sitio es asunto de Gestor_Guardado.
/// </summary>
public class Gestor_Economia : MonoBehaviour, IFuenteModificadores
{
    [Header("Moneda principal")]
    [Tooltip("Cantidad actual de Agonía disponible para gastar.")]
    [SerializeField] private double agonia;

    [Tooltip("Cantidad histórica total de Agonía generada en esta partida. No disminuye al gastar.")]
    [SerializeField] private double agoniaHistorica;

    [Tooltip("Agonía generada sumando TODAS las vidas. No se reinicia al renacer: de ella salen las almas de prestigio.")]
    [SerializeField] private double agoniaTodasLasVidas;

    [Header("Interfaz")]
    [Tooltip("Texto TMP donde se mostrará la Agonía actual.")]
    [SerializeField] private TMP_Text textAgonia;

    [Tooltip("Texto TMP opcional donde se mostrará la producción total por segundo.")]
    [SerializeField] private TMP_Text textProduccionTotal;

    [Header("Debug / Solo lectura")]
    [Tooltip("Producción total por segundo calculada a partir de todos los productores.")]
    [SerializeField] private double produccionTotalPorSegundo;

    [Header("Click manual")]
    [Tooltip("Valor base de Agonía que se obtiene por cada click manual.")]
    [SerializeField] private double agoniaBasePorClick = 1d;

    [Tooltip("Multiplicador general aplicado al click manual.")]
    [SerializeField] private double multiplicadorClick = 1d;

    [Tooltip("Bono plano adicional al click manual. Se deja desde ya para mejoras futuras.")]
    [SerializeField] private double bonoPlanoClick = 0d;

    /// <summary>
    /// Productores registrados en tiempo de ejecución.
    ///
    /// No es un campo del Inspector: lo llena por completo el
    /// GeneradorEdificios mediante EstablecerProductores() al crear las
    /// 21 tarjetas, así que no hace falta (ni tiene sentido) asignarlo a mano.
    /// </summary>
    private readonly List<Productor> productoresRegistrados = new List<Productor>();

    /// <summary>Tope de tiempo que puede contar un solo frame para la producción pasiva.</summary>
    private const double SEGUNDOS_MAXIMOS_POR_FRAME = 5d;

    /// <summary>
    /// Categorías de Infraestructura registradas en tiempo de ejecución.
    ///
    /// Igual que productoresRegistrados: no es un campo del Inspector, lo
    /// llena GeneradorInfraestructura mediante EstablecerInfraestructuras().
    /// </summary>
    private readonly List<Infraestructura> infraestructurasRegistradas = new List<Infraestructura>();

    /// <summary>
    /// Se dispara cada vez que la Agonía histórica aumenta (click manual o
    /// producción pasiva). El GeneradorEdificios lo usa para revisar si algún
    /// edificio todavía oculto o sellado debe cambiar de estado, sin tener
    /// que comprobar los 21 edificios en cada Update.
    /// </summary>
    public event Action OnAgoniaHistoricaCambio;

    /// <summary>
    /// Se dispara siempre que cambia el saldo de Agonía, tanto al sumar como
    /// al gastar.
    ///
    /// Existe aparte de OnAgoniaHistoricaCambio porque son cosas distintas:
    /// la histórica solo sube (y por eso la usa el descubrimiento de
    /// edificios), mientras que el saldo también baja al comprar. El sistema
    /// de guardado necesita enterarse de las dos direcciones, así que escucha
    /// este evento y no el otro.
    /// </summary>
    public event Action OnAgoniaCambio;

    /// <summary>
    /// Se dispara al final de ReiniciarDatos(), después de que la Agonía
    /// histórica ya volvió a 0. El GeneradorEdificios lo usa para devolver
    /// todas las tarjetas a su estado de descubrimiento correspondiente.
    /// </summary>
    public event Action OnReinicio;

    /// <summary>
    /// Se dispara una sola vez, justo después de que EstablecerProductores()
    /// registra el conjunto completo de Productores (lo llama el
    /// GeneradorEdificios al terminar de crear las 21 tarjetas).
    ///
    /// Lo usa UI_PanelMejorasProduccion para saber en qué momento ya puede
    /// empezar a suscribirse a cada Productor, sin depender de en qué orden
    /// Unity decida llamar a los Start() de escena.
    /// </summary>
    public event Action OnProductoresRegistrados;

    /// <summary>
    /// Se dispara una sola vez, justo después de que EstablecerInfraestructuras()
    /// registra el conjunto completo de categorías (lo llama
    /// GeneradorInfraestructura al terminar de crear sus tarjetas). Mismo
    /// motivo que OnProductoresRegistrados, para el sistema de Infraestructura.
    /// </summary>
    public event Action OnInfraestructurasRegistradas;

    /// <summary>
    /// Se dispara en cada clic manual, con la Agonía que dio ese clic. Lo
    /// usan las estadísticas, el texto flotante y el sonido.
    /// </summary>
    public event Action<double> OnClickManual;

    /// <summary>
    /// Se dispara tras cualquier compra completada (edificio, mejora local o
    /// nivel de Infraestructura). Lo usa el sonido de compra.
    /// </summary>
    public event Action OnCompraRealizada;

    /// <summary>Se dispara al cambiar el modo de compra (x1, x10, x100, Máx).</summary>
    public event Action OnCantidadCompraCambio;

    /// <summary>
    /// Se dispara con cada entrada o salida de Agonía, con su categoría.
    /// Lo escucha la partida para llevar el libro mayor.
    /// </summary>
    public event Action<CategoriaFinanzas, double> OnMovimiento;

    /// <summary>True mientras la partida está en pausa o terminada: no hay producción ni clics.</summary>
    public bool ProduccionDetenida { get; set; }

    /// <summary>True cuando la partida terminó: tampoco se puede comprar.</summary>
    public bool OperacionesBloqueadas { get; set; }

    /// <summary>
    /// Cuántas unidades compra cada pulsación del botón de un edificio.
    /// 0 significa "Máx": todas las que alcance a pagar.
    /// </summary>
    private int cantidadCompra = 1;

    public int CantidadCompra
    {
        get => cantidadCompra;
        set
        {
            int nuevo = Mathf.Max(0, value);

            if (nuevo == cantidadCompra)
            {
                return;
            }

            cantidadCompra = nuevo;
            OnCantidadCompraCambio?.Invoke();
        }
    }

    private SistemaModificadores modificadores;

    /// <summary>
    /// Sistema donde se combinan TODAS las bonificaciones del juego
    /// (infraestructura, mejoras, logros, prestigio, gacha, eventos).
    ///
    /// Se crea la primera vez que alguien lo pide, así que existe siempre y
    /// no hay que cablear nada en la escena. Los demás gestores se registran
    /// aquí como fuentes; la Infraestructura la aporta este mismo gestor.
    /// </summary>
    public SistemaModificadores Modificadores
    {
        get
        {
            if (modificadores == null)
            {
                modificadores = new SistemaModificadores();
                modificadores.RegistrarFuente(this);
            }

            return modificadores;
        }
    }

    /// <summary>Agonía generada sumando todas las vidas (no se reinicia al renacer).</summary>
    public double AgoniaTodasLasVidas => agoniaTodasLasVidas;

    /// <summary>
    /// Aporta al sistema de modificadores el efecto de la Infraestructura:
    /// cada nivel comprado suma su porcentaje a la producción global.
    /// </summary>
    public void AportarModificadores(SistemaModificadores sistema)
    {
        for (int i = 0; i < infraestructurasRegistradas.Count; i++)
        {
            Infraestructura infraestructura = infraestructurasRegistradas[i];

            if (infraestructura == null || !infraestructura.EstaConfigurado)
            {
                continue;
            }

            sistema.Agregar(
                new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.PorcentajeAditivo, infraestructura.EfectoProduccionPorNivel),
                infraestructura.NivelActual);
        }
    }

    /// <summary>Una categoría de Infraestructura cambió: sus bonificaciones hay que recalcularlas.</summary>
    private void AlCambiarInfraestructura()
    {
        Modificadores.MarcarSucio();
    }

    /// <summary>
    /// Acceso de solo lectura a los Productores registrados.
    ///
    /// Es la forma "controlada" de consultarlos desde otros sistemas (por
    /// ejemplo, el panel de mejoras de Producción): permite leerlos, pero no
    /// permite que nadie fuera de Gestor_Economia añada, quite o reemplace
    /// entradas de la lista real.
    /// </summary>
    public IReadOnlyList<Productor> ProductoresRegistrados => productoresRegistrados;

    /// <summary>
    /// Acceso de solo lectura a las categorías de Infraestructura registradas.
    /// Mismo motivo que ProductoresRegistrados.
    /// </summary>
    public IReadOnlyList<Infraestructura> InfraestructurasRegistradas => infraestructurasRegistradas;

    /// <summary>
    /// Estado guardado que se recibió al cargar la partida.
    ///
    /// Se conserva porque los Productores todavía no existen cuando llega
    /// (los crea GeneradorEdificios más tarde). En cuanto se registran, en
    /// EstablecerProductores(), se usa esta referencia para devolverle a cada
    /// uno su progreso.
    /// </summary>
    private DatosGuardadoJuego datosGuardadoCargados;

    /// <summary>
    /// Último texto escrito en textAgonia.
    ///
    /// Sirve para no reasignar la cadena cuando no ha cambiado: cada asignación
    /// a un TMP_Text reconstruye la malla del texto, y hacerlo cada frame es
    /// uno de los costes más altos de la UI.
    /// </summary>
    private string ultimoTextoAgonia;

    /// <summary>
    /// Último texto escrito en textProduccionTotal. Mismo motivo que el anterior.
    /// </summary>
    private string ultimoTextoProduccion;

    /// <summary>
    /// Propiedad pública de solo lectura para consultar la Agonía actual.
    /// </summary>
    public double Agonia => agonia;

    /// <summary>
    /// Propiedad pública de solo lectura para consultar la Agonía histórica.
    /// </summary>
    public double AgoniaHistorica => agoniaHistorica;

    /// <summary>
    /// Propiedad pública de solo lectura para consultar la producción total por segundo.
    /// </summary>
    public double ProduccionTotalPorSegundo => produccionTotalPorSegundo;

    /// <summary>
    /// Start:
    /// - Verifica referencias
    /// - Actualiza la UI inicial
    ///
    /// Ya no carga nada: para cuando se ejecuta este Start, Gestor_Guardado
    /// ya llamó a RestaurarEstado() desde su Awake (Unity garantiza que todos
    /// los Awake corren antes que cualquier Start).
    /// </summary>
    private void Start()
    {
        VerificarReferencias();
        ActualizarTextosEconomia();
    }

    /// <summary>
    /// Update:
    /// - Recalcula la producción total
    /// - Genera Agonía por tiempo
    /// - Actualiza la UI principal
    ///
    /// Nota: los textos solo se reescriben cuando su contenido cambia
    /// realmente, así que este Update no reconstruye malla TMP cada frame.
    /// </summary>
    private void Update()
    {
        CalcularProduccionTotal();
        GenerarAgoniaPorTiempo();
        ActualizarTextosEconomia();
    }

    /// <summary>
    /// Recorre todos los Productores y suma su producción total actual, y
    /// aplica encima el multiplicador global que aportan las categorías de
    /// Infraestructura ya compradas.
    /// </summary>
    private void CalcularProduccionTotal()
    {
        double produccionDeEdificios = 0d;

        for (int i = 0; i < productoresRegistrados.Count; i++)
        {
            produccionDeEdificios += productoresRegistrados[i].ObtenerProduccionTotal();
        }

        // Cada Productor ya devuelve su producción con TODAS las
        // bonificaciones aplicadas (las suyas y las globales), porque las lee
        // del mismo SistemaModificadores. Aquí solo se suma.
        produccionTotalPorSegundo = produccionDeEdificios;
    }

    /// <summary>
    /// Suma cuántas unidades de edificios tiene el jugador en total, sin
    /// importar de qué edificio. Lo usan las categorías de Infraestructura
    /// cuya métrica de requisito es 'CantidadTotalEdificios'.
    /// </summary>
    public int ObtenerCantidadTotalEdificios()
    {
        int total = 0;

        for (int i = 0; i < productoresRegistrados.Count; i++)
        {
            total += productoresRegistrados[i].CantidadEdificios;
        }

        return total;
    }

    /// <summary>
    /// Suma, entre todas las categorías de Infraestructura, el efecto de
    /// producción de cada nivel comprado. Por ejemplo, 5 niveles comprados
    /// en total con un efecto de 0.05 cada uno devuelven 0.25 (un +25%).
    ///
    /// Se recalcula cada vez que se necesita en vez de guardarse en caché:
    /// es una suma sobre 5 categorías como mucho, así que no hace falta
    /// optimizarlo, y evita tener que invalidar manualmente un valor guardado.
    /// </summary>
    public double ObtenerMultiplicadorGlobalInfraestructura()
    {
        double multiplicador = 0d;

        for (int i = 0; i < infraestructurasRegistradas.Count; i++)
        {
            Infraestructura infraestructura = infraestructurasRegistradas[i];

            if (infraestructura == null || !infraestructura.EstaConfigurado)
            {
                continue;
            }

            multiplicador += infraestructura.NivelActual * infraestructura.EfectoProduccionPorNivel;
        }

        return multiplicador;
    }

    /// <summary>
    /// Devuelve el valor actual de la métrica que usa una categoría de
    /// Infraestructura concreta, según cuál tenga asignada.
    ///
    /// Es el único lugar del proyecto que traduce
    /// DatosInfraestructura.MetricaRequisito a un valor real: así,
    /// GeneradorInfraestructura y UI_Infraestructura no necesitan conocer
    /// esa lógica por su cuenta.
    /// </summary>
    public double ObtenerValorDeMetrica(DatosInfraestructura.MetricaRequisito metrica)
    {
        switch (metrica)
        {
            case DatosInfraestructura.MetricaRequisito.CantidadTotalEdificios:
                return ObtenerCantidadTotalEdificios();

            case DatosInfraestructura.MetricaRequisito.ProduccionActualPorSegundo:
                return produccionTotalPorSegundo;

            case DatosInfraestructura.MetricaRequisito.AgoniaHistorica:
                return agoniaHistorica;

            case DatosInfraestructura.MetricaRequisito.AgoniaActual:
            default:
                return agonia;
        }
    }

    /// <summary>
    /// Genera Agonía automáticamente según la producción total por segundo.
    ///
    /// Importante:
    /// - Suma a la Agonía actual.
    /// - También suma a la Agonía histórica.
    /// - No guarda en disco: el tick pasa cada frame y guardar aquí
    ///   saturaría el almacenamiento. El guardado ocurre en las acciones
    ///   del jugador y al salir de la aplicación.
    /// </summary>
    private void GenerarAgoniaPorTiempo()
    {
        if (produccionTotalPorSegundo <= 0d)
        {
            return;
        }

        // Tiempo real, no escalado: Time.deltaTime se recorta a 1/3 de
        // segundo por frame y se perdería producción en cualquier tirón.
        // Se limita a unos segundos para que suspender el equipo no regale
        // horas de producción al 100% (eso lo calcula Gestor_Offline).
        double segundos = Math.Min(Time.unscaledDeltaTime, SEGUNDOS_MAXIMOS_POR_FRAME);
        if (ProduccionDetenida)
        {
            return;
        }

        double agoniaGeneradaEsteFrame = produccionTotalPorSegundo * segundos;

        agonia += agoniaGeneradaEsteFrame;
        agoniaHistorica += agoniaGeneradaEsteFrame;
        agoniaTodasLasVidas += agoniaGeneradaEsteFrame;

        if (agoniaGeneradaEsteFrame > 0d)
        {
            OnMovimiento?.Invoke(CategoriaFinanzas.Produccion, agoniaGeneradaEsteFrame);
        }

        OnAgoniaCambio?.Invoke();
        OnAgoniaHistoricaCambio?.Invoke();
    }

    /// <summary>
    /// Actualiza los textos principales de economía usando formato abreviado.
    ///
    /// Solo escribe en el TMP_Text si la cadena resultante cambió respecto
    /// a la anterior, para evitar reconstrucciones de malla innecesarias.
    /// </summary>
    private void ActualizarTextosEconomia()
    {
        if (textAgonia != null)
        {
            string nuevoTexto = FormateadorNumeros.FormatearNumero(agonia, 2);

            if (nuevoTexto != ultimoTextoAgonia)
            {
                textAgonia.text = nuevoTexto;
                ultimoTextoAgonia = nuevoTexto;
            }
        }

        if (textProduccionTotal != null)
        {
            string nuevoTexto = FormateadorNumeros.FormatearNumero(produccionTotalPorSegundo, 2) + "/s";

            if (nuevoTexto != ultimoTextoProduccion)
            {
                textProduccionTotal.text = nuevoTexto;
                ultimoTextoProduccion = nuevoTexto;
            }
        }
    }

    /// <summary>
    /// Devuelve true si el jugador tiene suficiente Agonía para pagar un costo.
    /// </summary>
    public bool PuedeComprar(double costo)
    {
        return agonia >= costo;
    }

    /// <summary>
    /// Suma Agonía.
    ///
    /// Es el ÚNICO punto por el que debe entrar moneda al juego:
    /// click manual, recompensas, bonos, eventos y pruebas.
    ///
    /// También aumenta la Agonía histórica.
    ///
    /// No escribe nada en disco: dispara OnAgoniaHistoricaCambio, y es
    /// Gestor_Guardado quien decide cuándo conviene guardar de verdad.
    /// </summary>
    public void AgregarAgonia(double cantidad, CategoriaFinanzas categoria = CategoriaFinanzas.OtrosIngresos)
    {
        if (cantidad <= 0d)
        {
            return;
        }

        agonia += cantidad;
        agoniaHistorica += cantidad;
        agoniaTodasLasVidas += cantidad;
        OnMovimiento?.Invoke(categoria, cantidad);

        ActualizarTextosEconomia();

        OnAgoniaCambio?.Invoke();
        OnAgoniaHistoricaCambio?.Invoke();
    }

    /// <summary>
    /// Intenta gastar Agonía.
    ///
    /// Es el ÚNICO punto por el que debe salir moneda del juego.
    ///
    /// Si alcanza: resta la Agonía, actualiza la UI, guarda y devuelve true.
    /// Si no alcanza: no hace nada y devuelve false.
    /// </summary>
    public bool GastarAgonia(double cantidad, CategoriaFinanzas categoria = CategoriaFinanzas.Compras)
    {
        if (cantidad <= 0d || OperacionesBloqueadas)
        {
            return false;
        }

        if (!PuedeComprar(cantidad))
        {
            return false;
        }

        agonia -= cantidad;
        OnMovimiento?.Invoke(categoria, cantidad);

        ActualizarTextosEconomia();

        OnAgoniaCambio?.Invoke();

        return true;
    }

    /// <summary>
    /// Calcula cuánta Agonía da actualmente un click manual.
    ///
    /// Fórmula base actual:
    /// (Agonía base por click + bono plano) * multiplicador
    ///
    /// PUNTO DE EXTENSIÓN:
    /// Aquí se conectarán más adelante las mejoras de click, las mejoras
    /// globales, los efectos temporales, el prestigio y el gachapón,
    /// sin tener que rehacer la base.
    /// </summary>
    public double ObtenerAgoniaPorClick()
    {
        SistemaModificadores mods = Modificadores;

        double porClic = (agoniaBasePorClick + bonoPlanoClick + mods.Plano(Estadistica.ClickPlano))
                         * multiplicadorClick
                         * mods.Multiplicador(Estadistica.PoderClick);

        // Parte del clic escala con la producción, para que hacer clic siga
        // valiendo la pena cuando los edificios ya producen millones.
        porClic += produccionTotalPorSegundo * mods.Plano(Estadistica.ClickPorcentajeProduccion) * mods.Multiplicador(Estadistica.PoderClick);

        return porClic;
    }

    /// <summary>
    /// Ejecuta un click manual del jugador.
    ///
    /// Este método es público, void y sin parámetros, así que se conecta
    /// directamente al OnClick del botón principal sin método puente.
    /// </summary>
    /// <summary>
    /// Cobra hasta 'cantidad' de la Agonía disponible, aunque no alcance
    /// para todo, y devuelve lo realmente cobrado. Lo usa la partida para
    /// el mantenimiento y el Tributo: lo que falte se convierte en deuda.
    /// </summary>
    public double CobrarHasta(double cantidad, CategoriaFinanzas categoria)
    {
        if (cantidad <= 0d || agonia <= 0d)
        {
            return 0d;
        }

        double cobrado = Math.Min(cantidad, agonia);
        agonia -= cobrado;

        ActualizarTextosEconomia();
        OnMovimiento?.Invoke(categoria, cobrado);
        OnAgoniaCambio?.Invoke();

        return cobrado;
    }

    /// <summary>
    /// Añade Agonía que no es ganancia: préstamos y venta de edificios. No
    /// cuenta para la Agonía histórica, que es la que desbloquea contenido.
    /// </summary>
    public void IngresarSinHistorico(double cantidad, CategoriaFinanzas categoria)
    {
        if (cantidad <= 0d)
        {
            return;
        }

        agonia += cantidad;

        ActualizarTextosEconomia();
        OnMovimiento?.Invoke(categoria, cantidad);
        OnAgoniaCambio?.Invoke();
    }

    public void HacerClickManual()
    {
        if (ProduccionDetenida)
        {
            return;
        }

        double ganado = ObtenerAgoniaPorClick();

        AgregarAgonia(ganado, CategoriaFinanzas.Clic);
        OnClickManual?.Invoke(ganado);
    }

    /// <summary>
    /// Cuántas unidades compraría ahora mismo una pulsación del botón de ese
    /// edificio, según el modo de compra activo. En modo Máx devuelve las que
    /// alcance a pagar, con un mínimo de 1 para que el costo mostrado sea el
    /// de la siguiente unidad cuando todavía no alcanza para ninguna.
    /// </summary>
    public int ObtenerUnidadesAComprar(Productor productor)
    {
        if (productor == null)
        {
            return 1;
        }

        if (cantidadCompra > 0)
        {
            return cantidadCompra;
        }

        return Mathf.Max(1, productor.ObtenerMaximoComprable(agonia));
    }

    /// <summary>
    /// Intenta comprar una unidad de un Productor específico.
    ///
    /// Flujo:
    /// 1. Verifica que exista el Productor
    /// 2. Consulta el costo actual
    /// 3. Intenta gastar la Agonía
    /// 4. Suma la unidad al edificio
    /// 5. Recalcula la producción total
    ///
    /// Devuelve true solo si la compra se completó.
    /// </summary>
    public bool ComprarProductor(Productor productor)
    {
        return ComprarProductor(productor, ObtenerUnidadesAComprar(productor));
    }

    /// <summary>
    /// Intenta comprar 'unidades' de un Productor de una sola vez. Es todo o
    /// nada: si no alcanza para el lote completo, no compra ninguna.
    /// </summary>
    public bool ComprarProductor(Productor productor, int unidades)
    {
        if (productor == null)
        {
            Debug.LogError("Se intentó comprar un Productor nulo.", this);
            return false;
        }

        if (unidades <= 0 || productor.BloqueadoPorCirculo)
        {
            return false;
        }

        double costo = productor.ObtenerCostoDeVarios(unidades);

        if (!GastarAgonia(costo))
        {
            return false;
        }

        productor.ComprarEdificios(unidades);
        CalcularProduccionTotal();
        ActualizarTextosEconomia();
        OnCompraRealizada?.Invoke();

        return true;
    }

    /// <summary>
    /// Intenta comprar la siguiente mejora local de un Productor.
    ///
    /// Flujo:
    /// 1. Verifica que exista el Productor.
    /// 2. Verifica que no tenga el máximo nivel.
    /// 3. Verifica que la mejora ya esté desbloqueada por cantidad.
    /// 4. Consulta el costo de la mejora y comprueba que alcance.
    /// 5. Sube el nivel de mejora.
    /// 6. Cobra la Agonía y recalcula la producción.
    ///
    /// El orden es "validar todo, aplicar, cobrar" a propósito: así nunca
    /// existe un estado intermedio en el que se haya cobrado sin entregar la
    /// mejora, y no hace falta ningún reembolso (un reembolso contaría como
    /// Agonía nueva e inflaría la Agonía histórica).
    ///
    /// Devuelve true solo si la mejora se compró.
    /// </summary>
    public bool ComprarMejoraLocal(Productor productor)
    {
        if (productor == null)
        {
            Debug.LogError("Se intentó comprar una mejora local de un Productor nulo.", this);
            return false;
        }

        if (productor.TieneMaximaMejoraLocal())
        {
            return false;
        }

        if (!productor.PuedeDesbloquearSiguienteMejoraLocal())
        {
            return false;
        }

        double costoMejora = productor.ObtenerCostoSiguienteMejoraLocal();

        if (!PuedeComprar(costoMejora))
        {
            return false;
        }

        if (!productor.ComprarSiguienteMejoraLocal())
        {
            return false;
        }

        // Llegados aquí el gasto está garantizado, porque ya validamos el saldo
        // y nada pudo modificarlo entre medias.
        GastarAgonia(costoMejora);

        CalcularProduccionTotal();
        ActualizarTextosEconomia();
        OnCompraRealizada?.Invoke();

        return true;
    }

    /// <summary>
    /// Intenta comprar el siguiente nivel de una categoría de Infraestructura.
    ///
    /// Mismo flujo y mismo motivo de orden que ComprarMejoraLocal: "validar
    /// todo, aplicar, cobrar", para no dejar nunca un estado intermedio en el
    /// que se cobró sin entregar el nivel.
    ///
    /// El valor de la métrica de esa categoría se consulta aquí mismo con
    /// ObtenerValorDeMetrica(), así quien llama a este método (la UI) no
    /// necesita calcularlo por su cuenta.
    ///
    /// Devuelve true solo si el nivel se compró.
    /// </summary>
    public bool ComprarNivelInfraestructura(Infraestructura infraestructura)
    {
        if (infraestructura == null)
        {
            Debug.LogError("Se intentó comprar un nivel de una Infraestructura nula.", this);
            return false;
        }

        double valorMetrica = ObtenerValorDeMetrica(infraestructura.Metrica);

        if (!infraestructura.PuedeComprarSiguienteNivel(valorMetrica))
        {
            return false;
        }

        double costoNivel = infraestructura.ObtenerCostoSiguienteNivel();

        if (!PuedeComprar(costoNivel))
        {
            return false;
        }

        if (!infraestructura.ComprarSiguienteNivel(valorMetrica))
        {
            return false;
        }

        GastarAgonia(costoNivel);

        CalcularProduccionTotal();
        ActualizarTextosEconomia();
        OnCompraRealizada?.Invoke();

        return true;
    }

    /// <summary>
    /// Registra el conjunto completo de Productores que va a gestionar la
    /// economía, reemplazando cualquier registro anterior.
    ///
    /// La llama una sola vez el GeneradorEdificios, justo después de crear
    /// las 21 tarjetas. No está pensada para llamarse productor por
    /// productor: recibe la lista completa de una sola vez.
    ///
    /// Descarta con un aviso cualquier Productor nulo o con un ID repetido,
    /// para no dejar sumar producción dos veces por el mismo edificio.
    /// </summary>
    public void EstablecerProductores(IEnumerable<Productor> productoresNuevos)
    {
        productoresRegistrados.Clear();

        if (productoresNuevos == null)
        {
            Debug.LogError("Gestor_Economia: EstablecerProductores recibió una lista nula.", this);
            CalcularProduccionTotal();
            ActualizarTextosEconomia();
            return;
        }

        var idsRegistrados = new HashSet<int>();

        foreach (Productor productorNuevo in productoresNuevos)
        {
            if (productorNuevo == null)
            {
                Debug.LogWarning("Gestor_Economia: se intentó registrar un Productor nulo. Se omite.", this);
                continue;
            }

            if (!idsRegistrados.Add(productorNuevo.Id))
            {
                Debug.LogError("Gestor_Economia: ID de Productor duplicado (" + productorNuevo.Id + "). Se omite la segunda instancia.", this);
                continue;
            }

            productorNuevo.EstablecerModificadores(Modificadores);
            productoresRegistrados.Add(productorNuevo);
        }

        RestaurarProgresoDeProductores();

        CalcularProduccionTotal();
        ActualizarTextosEconomia();

        Debug.Log("Gestor_Economia: " + productoresRegistrados.Count + " productores registrados.", this);

        OnProductoresRegistrados?.Invoke();
    }

    /// <summary>
    /// Devuelve a cada Productor recién registrado el progreso que le
    /// corresponde según el guardado cargado.
    ///
    /// Este es el momento en el que por fin coinciden las dos piezas: los
    /// datos del archivo (que llegaron en Awake) y los Productores (que se
    /// crean en Start). Por eso la restauración por edificio ocurre aquí y
    /// no en RestaurarEstado().
    ///
    /// Un Productor sin entrada en el guardado se restaura a cero, que es lo
    /// correcto para un edificio añadido al juego después de esa partida.
    ///
    /// Las entradas del guardado que no correspondan a ningún Productor
    /// actual se avisan pero no bloquean la carga: puede ser un edificio
    /// retirado del diseño, y perder toda la partida por eso sería peor.
    /// </summary>
    private void RestaurarProgresoDeProductores()
    {
        var idsRestaurados = new HashSet<int>();

        for (int i = 0; i < productoresRegistrados.Count; i++)
        {
            Productor productor = productoresRegistrados[i];

            DatosEdificioGuardado estadoGuardado = datosGuardadoCargados != null
                ? datosGuardadoCargados.BuscarEdificio(productor.Id)
                : null;

            productor.RestaurarEstado(estadoGuardado);
            idsRestaurados.Add(productor.Id);
        }

        if (datosGuardadoCargados == null || datosGuardadoCargados.edificios == null)
        {
            return;
        }

        for (int i = 0; i < datosGuardadoCargados.edificios.Count; i++)
        {
            DatosEdificioGuardado guardado = datosGuardadoCargados.edificios[i];

            if (guardado != null && !idsRestaurados.Contains(guardado.idEdificio))
            {
                Debug.LogWarning("Gestor_Economia: el guardado contiene el edificio con ID " + guardado.idEdificio +
                                 ", que ya no existe en el juego. Se ignora esa entrada.", this);
            }
        }
    }

    /// <summary>
    /// Registra el conjunto completo de categorías de Infraestructura,
    /// reemplazando cualquier registro anterior. Mismo flujo y mismas
    /// validaciones que EstablecerProductores.
    ///
    /// La llama una sola vez GeneradorInfraestructura, al terminar de crear
    /// las tarjetas de las categorías.
    /// </summary>
    public void EstablecerInfraestructuras(IEnumerable<Infraestructura> infraestructurasNuevas)
    {
        for (int i = 0; i < infraestructurasRegistradas.Count; i++)
        {
            if (infraestructurasRegistradas[i] != null)
            {
                infraestructurasRegistradas[i].OnDatosCambiados -= AlCambiarInfraestructura;
            }
        }

        infraestructurasRegistradas.Clear();

        if (infraestructurasNuevas == null)
        {
            Debug.LogError("Gestor_Economia: EstablecerInfraestructuras recibió una lista nula.", this);
            CalcularProduccionTotal();
            ActualizarTextosEconomia();
            return;
        }

        var idsRegistrados = new HashSet<int>();

        foreach (Infraestructura infraestructuraNueva in infraestructurasNuevas)
        {
            if (infraestructuraNueva == null)
            {
                Debug.LogWarning("Gestor_Economia: se intentó registrar una Infraestructura nula. Se omite.", this);
                continue;
            }

            if (!idsRegistrados.Add(infraestructuraNueva.Id))
            {
                Debug.LogError("Gestor_Economia: ID de Infraestructura duplicado (" + infraestructuraNueva.Id + "). Se omite la segunda instancia.", this);
                continue;
            }

            infraestructuraNueva.OnDatosCambiados += AlCambiarInfraestructura;
            infraestructurasRegistradas.Add(infraestructuraNueva);
        }

        RestaurarProgresoDeInfraestructuras();
        Modificadores.MarcarSucio();

        CalcularProduccionTotal();
        ActualizarTextosEconomia();

        Debug.Log("Gestor_Economia: " + infraestructurasRegistradas.Count + " categorías de Infraestructura registradas.", this);

        OnInfraestructurasRegistradas?.Invoke();
    }

    /// <summary>
    /// Devuelve a cada Infraestructura recién registrada el progreso que le
    /// corresponde según el guardado cargado. Mismo motivo y mismo flujo que
    /// RestaurarProgresoDeProductores.
    /// </summary>
    private void RestaurarProgresoDeInfraestructuras()
    {
        var idsRestaurados = new HashSet<int>();

        for (int i = 0; i < infraestructurasRegistradas.Count; i++)
        {
            Infraestructura infraestructura = infraestructurasRegistradas[i];

            DatosInfraestructuraGuardado estadoGuardado = datosGuardadoCargados != null
                ? datosGuardadoCargados.BuscarInfraestructura(infraestructura.Id)
                : null;

            infraestructura.RestaurarEstado(estadoGuardado);
            idsRestaurados.Add(infraestructura.Id);
        }

        if (datosGuardadoCargados == null || datosGuardadoCargados.infraestructuras == null)
        {
            return;
        }

        for (int i = 0; i < datosGuardadoCargados.infraestructuras.Count; i++)
        {
            DatosInfraestructuraGuardado guardado = datosGuardadoCargados.infraestructuras[i];

            if (guardado != null && !idsRestaurados.Contains(guardado.idInfraestructura))
            {
                Debug.LogWarning("Gestor_Economia: el guardado contiene la Infraestructura con ID " + guardado.idInfraestructura +
                                 ", que ya no existe en el juego. Se ignora esa entrada.", this);
            }
        }
    }

    /// <summary>
    /// Vuelca todo el progreso económico (moneda y edificios) en la
    /// estructura serializable que recibe.
    ///
    /// La lista de edificios se reconstruye entera en cada captura, para que
    /// no queden entradas obsoletas de edificios que ya no existan.
    ///
    /// Los edificios sin nada comprado se omiten: al cargar, lo ausente se
    /// inicializa en cero igualmente, y así el archivo se mantiene pequeño
    /// en las primeras partidas.
    /// </summary>
    public void CapturarEstado(DatosGuardadoJuego datos)
    {
        if (datos == null)
        {
            Debug.LogError("Gestor_Economia: CapturarEstado recibió una estructura nula.", this);
            return;
        }

        if (datos.economia == null)
        {
            datos.economia = new DatosEconomiaGuardada();
        }

        datos.economia.agonia = ValorEconomico.ATexto(agonia);
        datos.economia.agoniaHistorica = ValorEconomico.ATexto(agoniaHistorica);
        datos.economia.agoniaTodasLasVidas = ValorEconomico.ATexto(agoniaTodasLasVidas);

        if (datos.edificios == null)
        {
            datos.edificios = new List<DatosEdificioGuardado>();
        }

        datos.edificios.Clear();

        for (int i = 0; i < productoresRegistrados.Count; i++)
        {
            Productor productor = productoresRegistrados[i];

            if (productor == null || !productor.EstaConfigurado)
            {
                continue;
            }

            if (productor.CantidadEdificios <= 0 && productor.NivelMejoraLocal <= 0)
            {
                continue;
            }

            datos.edificios.Add(productor.CapturarEstado());
        }

        if (datos.infraestructuras == null)
        {
            datos.infraestructuras = new List<DatosInfraestructuraGuardado>();
        }

        datos.infraestructuras.Clear();

        for (int i = 0; i < infraestructurasRegistradas.Count; i++)
        {
            Infraestructura infraestructura = infraestructurasRegistradas[i];

            if (infraestructura == null || !infraestructura.EstaConfigurado)
            {
                continue;
            }

            if (infraestructura.NivelActual <= 0 && !infraestructura.Desbloqueada)
            {
                continue;
            }

            datos.infraestructuras.Add(infraestructura.CapturarEstado());
        }
    }

    /// <summary>
    /// Restaura el progreso económico desde el guardado.
    ///
    /// Solo restaura la moneda: los Productores todavía no existen en este
    /// momento, porque los crea GeneradorEdificios más tarde. La estructura
    /// se conserva en datosGuardadoCargados y se aplica a cada Productor en
    /// EstablecerProductores().
    /// </summary>
    public void RestaurarEstado(DatosGuardadoJuego datos)
    {
        datosGuardadoCargados = datos;

        if (datos == null || datos.economia == null)
        {
            agonia = 0d;
            agoniaHistorica = 0d;
            agoniaTodasLasVidas = 0d;
        }
        else
        {
            agonia = ValorEconomico.DesdeTexto(datos.economia.agonia);
            agoniaHistorica = ValorEconomico.DesdeTexto(datos.economia.agoniaHistorica);
            agoniaTodasLasVidas = Math.Max(agoniaHistorica, ValorEconomico.DesdeTexto(datos.economia.agoniaTodasLasVidas));
        }

        ActualizarTextosEconomia();
    }

    /// <summary>
    /// Devuelve cuántos niveles de mejora local admite la configuración
    /// actual, consultando al primer Productor configurado.
    ///
    /// Lo usa el validador de guardado para recortar niveles fuera de rango.
    /// Si todavía no hay Productores registrados devuelve -1, que el
    /// validador interpreta como "no se puede comprobar el máximo".
    /// </summary>
    public int ObtenerNivelMaximoMejoraLocal()
    {
        for (int i = 0; i < productoresRegistrados.Count; i++)
        {
            if (productoresRegistrados[i] != null && productoresRegistrados[i].EstaConfigurado)
            {
                return productoresRegistrados[i].ObtenerCantidadMaximaMejorasLocales();
            }
        }

        return -1;
    }

    /// <summary>
    /// Reinicia la economía base del juego.
    ///
    /// Esto:
    /// - pone la Agonía actual en 0
    /// - pone la Agonía histórica en 0
    /// - reinicia todos los Productores
    /// - recalcula producción
    /// - guarda el estado limpio
    ///
    /// Más adelante, cuando exista el sistema de prestigio,
    /// este método se podrá separar entre:
    /// - reinicio total
    /// - reinicio de prestigio
    /// </summary>
    public void ReiniciarDatos()
    {
        agoniaTodasLasVidas = 0d;
        ReiniciarVida();
    }

    /// <summary>
    /// Reinicio de PRESTIGIO: vuelve a empezar la vida (Agonía, edificios e
    /// Infraestructura a cero) pero conserva la Agonía de todas las vidas,
    /// que es de donde se calculan las almas. Lo llama Gestor_Prestigio.
    /// </summary>
    public void ReiniciarPorPrestigio()
    {
        ReiniciarVida();
    }

    /// <summary>
    /// Añade Agonía equivalente a 'segundos' de producción actual, con la
    /// eficiencia indicada (1 = 100%). Lo usa el progreso con el juego
    /// cerrado. Devuelve la Agonía entregada.
    /// </summary>
    public double AgregarProduccionDeTiempo(double segundos, double eficiencia)
    {
        if (segundos <= 0d || eficiencia <= 0d)
        {
            return 0d;
        }

        CalcularProduccionTotal();

        double ganado = produccionTotalPorSegundo * segundos * eficiencia;
        AgregarAgonia(ganado, CategoriaFinanzas.Produccion);

        return ganado;
    }

    /// <summary>Parte común de los dos reinicios: deja la vida actual a cero y avisa.</summary>
    private void ReiniciarVida()
    {
        agonia = 0d;
        agoniaHistorica = 0d;

        for (int i = 0; i < productoresRegistrados.Count; i++)
        {
            productoresRegistrados[i].ReiniciarDatos();
        }

        for (int i = 0; i < infraestructurasRegistradas.Count; i++)
        {
            infraestructurasRegistradas[i].ReiniciarDatos();
        }

        Modificadores.MarcarSucio();
        CalcularProduccionTotal();
        ActualizarTextosEconomia();

        OnAgoniaCambio?.Invoke();
        OnReinicio?.Invoke();
    }

    /// <summary>
    /// Verifica referencias importantes del script.
    ///
    /// No comprueba aquí que existan Productores registrados: al arrancar la
    /// escena todavía no los hay (el GeneradorEdificios los registra después,
    /// vía EstablecerProductores), así que una lista vacía en este punto es
    /// el estado normal, no un error de configuración.
    /// </summary>
    private void VerificarReferencias()
    {
        if (textAgonia == null)
        {
            Debug.LogWarning("Gestor_Economia: no se asignó el TMP_Text de Agonía.", this);
        }
    }

}
