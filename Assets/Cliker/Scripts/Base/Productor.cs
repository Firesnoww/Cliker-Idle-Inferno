using System;
using UnityEngine;

/// <summary>
/// Productor
///
/// Este script representa UN edificio comprable dentro del juego.
///
/// Responsabilidades actuales:
/// - Referenciar los datos fijos del edificio.
/// - Mantener en memoria la cantidad comprada y el nivel de mejora local.
/// - Exponer ese progreso para que el sistema de guardado lo capture y lo
///   restaure. Este script YA NO escribe ni lee archivos ni PlayerPrefs:
///   la persistencia es responsabilidad exclusiva de Gestor_Guardado.
/// - Calcular el costo actual del siguiente edificio.
/// - Calcular la producción total actual del edificio.
/// - Calcular si la siguiente mejora local ya se puede desbloquear.
/// - Calcular el costo de la siguiente mejora local.
///
/// Importante:
/// - Este script NO modifica directamente la Agonía global.
/// - La compra y el gasto global siguen siendo responsabilidad del Gestor_Economia.
/// - Este script solo expone la información del edificio y su progreso propio.
/// - TODOS los cálculos económicos son double. Nunca se convierten a float:
///   con float el costo se desbordaba a infinito antes de llegar a las 650
///   unidades que exige la última mejora local.
/// - Puede configurarse desde el Inspector (uso manual, como en el prototipo)
///   o desde código mediante Inicializar (uso del GeneradorEdificios, que crea
///   las 21 tarjetas a partir del mismo prefab).
/// - Avisa mediante OnDatosCambiados cuando cambian sus datos propios
///   (compra de unidad, compra de mejora local o reinicio), para que la UI
///   del edificio y el panel de mejoras se refresquen sin sondear cada frame.
/// - Implementa IFuenteDeNivelesObtenidos (compartida con Infraestructura)
///   para que UI_ZonaMejorasObtenidas pueda mostrar sus mejoras locales
///   obtenidas sin conocer el tipo Productor directamente.
/// </summary>
public class Productor : MonoBehaviour, IFuenteDeNivelesObtenidos
{
    /// <summary>
    /// Estado de progreso de la tarjeta de este edificio hacia su desbloqueo,
    /// calculado a partir de la Agonía ACTUAL disponible del jugador (nunca
    /// de la histórica: ver ObtenerEstadoProgreso).
    ///
    /// Oculto: la tarjeta no debe mostrarse en absoluto.
    /// Proximo: la tarjeta ocupa su lugar en la lista y puede mostrar
    ///          progreso, pero sigue bloqueada: no se puede comprar, no
    ///          produce y no participa en la lista de mejoras.
    /// Desbloqueado: la tarjeta muestra sus datos reales, se puede comprar,
    ///          y PERMANECE en este estado aunque el jugador gaste su Agonía
    ///          después (ver el campo 'desbloqueado').
    /// </summary>
    public enum EstadoProgresoEdificio
    {
        Oculto,
        Proximo,
        Desbloqueado
    }

    [Header("Datos fijos")]
    [Tooltip("Asset que define los datos base de este edificio.")]
    [SerializeField] private DatosEdificio datosEdificio;

    [Tooltip("Configuración global con las tablas de progreso de mejoras locales.")]
    [SerializeField] private ConfiguracionProgreso configuracionProgreso;

    [Header("Estado actual del edificio (se sobrescribe al cargar la partida)")]
    [Tooltip("Cantidad actual de unidades compradas de este edificio. Solo informativo en el Inspector: al iniciar se carga desde el guardado.")]
    [SerializeField] private int cantidadEdificios;

    [Tooltip("Nivel actual de la mejora local del edificio. Solo informativo en el Inspector: al iniciar se carga desde el guardado.")]
    [SerializeField] private int nivelMejoraLocal;

    [Tooltip("True cuando este edificio ya alcanzó permanentemente su requisito de Agonía. Una vez true, nunca vuelve a false salvo un reinicio. Solo informativo en el Inspector: se restaura desde el guardado.")]
    [SerializeField] private bool desbloqueado;

    /// <summary>
    /// True cuando este Productor ya fue configurado por código mediante
    /// Inicializar(). En ese caso Start() no debe repetir la carga, porque
    /// Inicializar ya la hizo (y podría haber ocurrido en el mismo frame,
    /// antes de que Unity llegue a invocar Start()).
    /// </summary>
    private bool inicializadoPorCodigo;

    // --- Reglas del roguelite. Las fija Gestor_Partida; con los valores
    // por defecto el edificio se comporta como en el modo clásico.
    private bool suspendido;
    private bool bloqueadoPorCirculo;
    private double factorDePartida = 1d;
    private double mantenimientoRelativo;
    private double crecimientoMantenimientoPorMejora = 1d;
    private double factorMantenimientoSuspendido = 1d;

    /// <summary>
    /// Sistema del que se leen las bonificaciones externas. Lo inyecta
    /// Gestor_Economia; puede ser null (pruebas o uso aislado), y entonces
    /// todas las bonificaciones valen 1.
    /// </summary>
    private SistemaModificadores modificadores;

    /// <summary>Icono del edificio definido en su asset (puede ser null).</summary>
    public Sprite Icono => datosEdificio != null ? datosEdificio.icono : null;

    /// <summary>
    /// Se dispara cuando cambian los datos propios de este edificio: compra
    /// de una unidad, compra de una mejora local o reinicio.
    ///
    /// Lo escuchan UI_Productor (para refrescar su propia tarjeta) y
    /// UI_PanelMejorasProduccion (para revisar si apareció, desapareció o
    /// cambió la mejora pendiente de este edificio). Es el único mecanismo
    /// de notificación de este Productor: no hace falta un evento por tipo
    /// de cambio, porque en los tres casos lo único que importa para quien
    /// escucha es "vuelve a leer mis datos".
    /// </summary>
    public event Action OnDatosCambiados;

    /// <summary>
    /// ID del edificio.
    /// Si no hay datos asignados, devuelve -1.
    /// </summary>
    public int Id => datosEdificio != null ? datosEdificio.id : -1;

    /// <summary>
    /// Nombre visible del edificio.
    /// </summary>
    public string Nombre => datosEdificio != null ? Loc.TO("edificio." + datosEdificio.id, datosEdificio.nombre) : "Sin Datos";

    /// <summary>
    /// Posición del edificio dentro de la progresión general.
    /// Se usará para ordenar las tarjetas generadas desde el prefab.
    /// </summary>
    public int OrdenProgresion => datosEdificio != null ? datosEdificio.ordenProgresion : int.MaxValue;

    /// <summary>
    /// Cantidad comprada actual.
    /// </summary>
    public int CantidadEdificios => cantidadEdificios;

    /// <summary>
    /// Nivel actual de la mejora local.
    /// </summary>
    public int NivelMejoraLocal => nivelMejoraLocal;

    /// <summary>
    /// True cuando este edificio ya quedó desbloqueado permanentemente.
    /// Ver ObtenerEstadoProgreso y RevisarDesbloqueoPermanente.
    /// </summary>
    public bool Desbloqueado => desbloqueado;

    /// <summary>True si el jugador lo suspendió: no produce y paga menos mantenimiento.</summary>
    public bool Suspendido => suspendido;

    /// <summary>True si pertenece a un Círculo que el imperio aún no ha alcanzado.</summary>
    public bool BloqueadoPorCirculo => bloqueadoPorCirculo;

    string IFuenteDeNivelesObtenidos.NombreMostrado => Nombre;
    int IFuenteDeNivelesObtenidos.OrdenParaListado => OrdenProgresion;
    int IFuenteDeNivelesObtenidos.NivelObtenidoActual => nivelMejoraLocal;

    /// <summary>
    /// Indica si el edificio tiene sus datos fijos correctamente asignados.
    /// Sin esto, todos los cálculos económicos son inválidos.
    /// </summary>
    public bool EstaConfigurado => datosEdificio != null;

    /// <summary>
    /// Costo base definido por diseño.
    /// </summary>
    public double CostoBase => datosEdificio != null ? datosEdificio.costoBase : 0d;

    /// <summary>
    /// Producción base por una sola unidad de este edificio.
    /// </summary>
    public double ProduccionBase => datosEdificio != null ? datosEdificio.produccionBase : 0d;

    /// <summary>
    /// Multiplicador de crecimiento del costo por compra.
    /// </summary>
    public double MultiplicadorCosto => datosEdificio != null ? datosEdificio.multiplicadorCosto : 1.15d;

    /// <summary>
    /// Start:
    /// Valida referencias.
    ///
    /// Ya no carga nada: el progreso lo restaura Gestor_Guardado a través de
    /// Gestor_Economia, con RestaurarEstado(), en cuanto los Productores
    /// quedan registrados.
    ///
    /// Si el GeneradorEdificios ya llamó a Inicializar() por código, la
    /// validación ya se hizo y no se repite.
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
    /// Configura este Productor por código, para el caso en que la tarjeta
    /// se instancie dinámicamente desde un prefab (ver GeneradorEdificios).
    ///
    /// Debe llamarse inmediatamente después de Instantiate() y antes de que
    /// termine el frame actual: como Start() todavía no se ha ejecutado en
    /// ese momento, este método deja el Productor con sus datos de diseño
    /// asignados antes de que nada intente leerlo.
    ///
    /// El progreso guardado NO se carga aquí. Lo restaura después
    /// Gestor_Economia.EstablecerProductores() con RestaurarEstado(), cuando
    /// ya tiene a la vez la lista de Productores y los datos del archivo.
    /// </summary>
    public void Inicializar(DatosEdificio datosEdificioAsignado, ConfiguracionProgreso configuracionAsignada)
    {
        if (datosEdificioAsignado == null)
        {
            Debug.LogError("Productor.Inicializar: se intentó inicializar con DatosEdificio nulo en " + gameObject.name, this);
            return;
        }

        datosEdificio = datosEdificioAsignado;
        configuracionProgreso = configuracionAsignada;
        inicializadoPorCodigo = true;

        VerificarReferencias();
    }

    /// <summary>
    /// Vuelca el progreso de este edificio en una estructura serializable
    /// para que el sistema de guardado la escriba.
    ///
    /// Solo se guarda progreso del jugador. El nombre, el costo base y la
    /// producción base siguen viniendo del ScriptableObject y no se copian
    /// aquí: el ID basta para volver a relacionarlos al cargar.
    /// </summary>
    public DatosEdificioGuardado CapturarEstado()
    {
        return new DatosEdificioGuardado
        {
            idEdificio = Id,
            cantidad = cantidadEdificios,
            nivelMejoraProduccion = nivelMejoraLocal,
            desbloqueado = desbloqueado,
            suspendido = suspendido
        };
    }

    /// <summary>
    /// Restaura el progreso de este edificio desde el guardado.
    ///
    /// Si se recibe null significa que el edificio no aparecía en el archivo
    /// (por ejemplo, un edificio añadido al juego después de esa partida), y
    /// entonces empieza en cero, que es exactamente lo correcto.
    ///
    /// Los valores ya vienen validados por ValidadorGuardado, pero se vuelven
    /// a acotar aquí para que el método sea seguro por sí mismo si algún día
    /// se llama desde otro sitio.
    ///
    /// RED DE SEGURIDAD para 'desbloqueado': un edificio con unidades
    /// compradas, con una mejora comprada, o sin requisito (costoBase <= 0),
    /// SIEMPRE se restaura como desbloqueado, sin importar lo que diga el
    /// campo. Esto cubre tanto los archivos de la versión 1 del guardado
    /// (que no tenían este campo y por tanto llegan con el valor por
    /// defecto 'false') como cualquier archivo editado a mano de forma
    /// inconsistente: es imposible poseer un edificio y que no esté
    /// desbloqueado.
    /// </summary>
    public void RestaurarEstado(DatosEdificioGuardado estadoGuardado)
    {
        if (estadoGuardado == null)
        {
            cantidadEdificios = 0;
            nivelMejoraLocal = 0;
            desbloqueado = false;
            suspendido = false;
        }
        else
        {
            suspendido = estadoGuardado.suspendido;
            cantidadEdificios = Mathf.Max(0, estadoGuardado.cantidad);
            nivelMejoraLocal = Mathf.Clamp(estadoGuardado.nivelMejoraProduccion, 0, ObtenerCantidadMaximaMejorasLocales());
            desbloqueado = estadoGuardado.desbloqueado;
        }

        if (cantidadEdificios > 0 || nivelMejoraLocal > 0 || CostoBase <= 0d)
        {
            desbloqueado = true;
        }

        OnDatosCambiados?.Invoke();
    }

    /// <summary>
    /// Calcula el progreso normalizado hacia el desbloqueo de este edificio,
    /// en el rango [0, 1], a partir de la Agonía ACTUAL disponible.
    ///
    /// Si el edificio ya está desbloqueado permanentemente, devuelve 1
    /// directamente: el progreso hacia algo que ya se tiene es siempre completo,
    /// sin importar cuánta Agonía quede disponible en este momento.
    ///
    /// Un requisito de costoBase &lt;= 0 devuelve 1 sin dividir entre cero.
    /// </summary>
    public double ObtenerProgresoNormalizado(double agoniaActual)
    {
        if (desbloqueado)
        {
            return 1d;
        }

        double costoBase = CostoBase;

        if (costoBase <= 0d)
        {
            return 1d;
        }

        if (agoniaActual <= 0d)
        {
            return 0d;
        }

        return Math.Clamp(agoniaActual / costoBase, 0d, 1d);
    }

    /// <summary>
    /// Calcula el estado de progreso actual de este edificio (Oculto,
    /// Proximo o Desbloqueado) a partir de la Agonía ACTUAL disponible.
    ///
    /// Es una consulta pura: NO modifica el desbloqueo permanente. Para
    /// fijar el desbloqueo la primera vez que corresponda, ver
    /// RevisarDesbloqueoPermanente(), que se llama por separado antes que
    /// este método desde UI_Productor.
    ///
    /// Por qué Agonía actual y no histórica:
    /// la Agonía histórica solo crece, así que un edificio "revelado" con
    /// ese criterio nunca se ocultaba, pero tampoco reflejaba lo que el
    /// jugador ve en pantalla (su saldo actual). Mostrar progreso sobre un
    /// número invisible y siempre creciente confundía más de lo que ayudaba.
    /// Con Agonía actual, la barra de progreso sube y baja de forma
    /// coherente con lo que el jugador ve y gasta, hasta el momento en que
    /// se desbloquea permanentemente.
    /// </summary>
    public EstadoProgresoEdificio ObtenerEstadoProgreso(double agoniaActual)
    {
        if (datosEdificio == null || bloqueadoPorCirculo)
        {
            return EstadoProgresoEdificio.Oculto;
        }

        if (desbloqueado)
        {
            return EstadoProgresoEdificio.Desbloqueado;
        }

        double costoBase = CostoBase;

        if (costoBase <= 0d || agoniaActual >= costoBase)
        {
            return EstadoProgresoEdificio.Desbloqueado;
        }

        double progresoNormalizado = ObtenerProgresoNormalizado(agoniaActual);
        double umbralProximo = configuracionProgreso != null
            ? configuracionProgreso.UmbralAparicionProximo
            : 0.8d;

        return progresoNormalizado >= umbralProximo
            ? EstadoProgresoEdificio.Proximo
            : EstadoProgresoEdificio.Oculto;
    }

    /// <summary>
    /// Revisa si, con la Agonía actual recibida, este edificio debe quedar
    /// desbloqueado PERMANENTEMENTE por primera vez, y si es así, fija el
    /// desbloqueo y avisa mediante OnDatosCambiados.
    ///
    /// No hace nada (y devuelve false) si el edificio ya estaba desbloqueado
    /// o si la Agonía actual todavía no alcanza su requisito: en ese caso el
    /// progreso puede seguir subiendo y bajando libremente, porque nada se
    /// ha fijado todavía.
    ///
    /// Debe llamarse ANTES de ObtenerEstadoProgreso() en cada revisión, para
    /// que el desbloqueo recién conseguido se refleje de inmediato en el
    /// mismo ciclo, en vez de un frame después.
    /// </summary>
    public bool RevisarDesbloqueoPermanente(double agoniaActual)
    {
        if (desbloqueado || datosEdificio == null || bloqueadoPorCirculo)
        {
            return false;
        }

        double costoBase = CostoBase;

        if (costoBase <= 0d || agoniaActual >= costoBase)
        {
            desbloqueado = true;
            OnDatosCambiados?.Invoke();
            return true;
        }

        return false;
    }

    /// <summary>
    /// Calcula el costo actual del siguiente edificio.
    ///
    /// Fórmula:
    /// costoBase * multiplicadorCosto ^ cantidadComprada
    ///
    /// El resultado se redondea hacia arriba.
    ///
    /// Si el edificio no está configurado devuelve infinito, no cero:
    /// un costo de cero permitiría comprar unidades gratis sin límite.
    /// </summary>
    public double ObtenerCostoActual()
    {
        if (datosEdificio == null)
        {
            return double.PositiveInfinity;
        }

        double costoCalculado = CostoBase * Math.Pow(MultiplicadorCosto, cantidadEdificios) * ObtenerDescuentoCosto();

        return Math.Ceiling(costoCalculado);
    }

    /// <summary>
    /// Recibe el sistema de modificadores del que este edificio leerá sus
    /// bonificaciones (producción propia, producción global y descuentos).
    /// Lo llama Gestor_Economia al registrar los Productores. Sin él, el
    /// edificio funciona igual pero sin ninguna bonificación externa.
    /// </summary>
    public void EstablecerModificadores(SistemaModificadores sistema)
    {
        modificadores = sistema;
    }

    /// <summary>Multiplicador de costo por descuentos (1 = sin descuento).</summary>
    private double ObtenerDescuentoCosto()
    {
        return modificadores != null ? modificadores.Multiplicador(Estadistica.CostoEdificios) : 1d;
    }

    /// <summary>
    /// Costo total de comprar 'unidades' edificios seguidos a partir de la
    /// cantidad actual (suma de la serie geométrica de costos).
    ///
    /// Se calcula con la fórmula cerrada en lugar de sumar uno a uno, para
    /// que "Comprar x100" o "Máx" no cuesten cientos de potencias por frame.
    /// </summary>
    public double ObtenerCostoDeVarios(int unidades)
    {
        if (datosEdificio == null || unidades <= 0)
        {
            return double.PositiveInfinity;
        }

        if (unidades == 1)
        {
            return ObtenerCostoActual();
        }

        double multiplicador = MultiplicadorCosto;
        double primero = CostoBase * Math.Pow(multiplicador, cantidadEdificios) * ObtenerDescuentoCosto();

        double total = Math.Abs(multiplicador - 1d) < 1e-9
            ? primero * unidades
            : primero * (Math.Pow(multiplicador, unidades) - 1d) / (multiplicador - 1d);

        return Math.Ceiling(total);
    }

    /// <summary>
    /// Cuántas unidades seguidas se pueden pagar con la Agonía indicada.
    /// Devuelve 0 si no alcanza ni para una.
    /// </summary>
    public int ObtenerMaximoComprable(double agoniaDisponible)
    {
        if (datosEdificio == null || agoniaDisponible <= 0d)
        {
            return 0;
        }

        double multiplicador = MultiplicadorCosto;
        double primero = CostoBase * Math.Pow(multiplicador, cantidadEdificios) * ObtenerDescuentoCosto();

        if (primero <= 0d)
        {
            return 0;
        }

        int estimado;

        if (Math.Abs(multiplicador - 1d) < 1e-9)
        {
            estimado = (int)Math.Min(100000d, Math.Floor(agoniaDisponible / primero));
        }
        else
        {
            double unidades = Math.Log(agoniaDisponible * (multiplicador - 1d) / primero + 1d) / Math.Log(multiplicador);
            estimado = (int)Math.Min(100000d, Math.Floor(unidades));
        }

        // El redondeo hacia arriba del costo puede dejar la estimación una
        // unidad por encima de lo que realmente se puede pagar: se ajusta.
        while (estimado > 0 && ObtenerCostoDeVarios(estimado) > agoniaDisponible)
        {
            estimado--;
        }

        return Math.Max(0, estimado);
    }

    /// <summary>
    /// Devuelve la producción de UNA sola unidad de este edificio,
    /// incluyendo el efecto de la mejora local.
    ///
    /// Cada nivel de mejora local duplica la producción:
    /// producciónBase * 2^nivelMejoraLocal
    ///
    /// PUNTO DE EXTENSIÓN:
    /// Este es el único método donde deberán multiplicarse, cuando existan,
    /// los bonos de runas, aspectos, infraestructura, eventos y prestigio.
    /// No hay que tocar nada más de la cadena económica.
    /// </summary>
    public double ObtenerProduccionPorUnidad()
    {
        if (datosEdificio == null)
        {
            return 0d;
        }

        double multiplicadorLocal = Math.Pow(2d, nivelMejoraLocal);
        double produccion = ProduccionBase * factorDePartida * multiplicadorLocal;

        // Bonificaciones externas: las propias de este edificio y las
        // globales (infraestructura, mejoras, logros, prestigio, gacha,
        // eventos). Todas llegan ya combinadas desde SistemaModificadores.
        if (modificadores != null)
        {
            produccion *= modificadores.Multiplicador(Estadistica.ProduccionEdificio, Id);
            produccion *= modificadores.Multiplicador(Estadistica.ProduccionGlobal);
        }

        return produccion;
    }

    /// <summary>
    /// Devuelve la producción total actual de este edificio.
    ///
    /// Fórmula:
    /// cantidadComprada * producciónPorUnidad
    /// </summary>
    public double ObtenerProduccionTotal()
    {
        if (suspendido)
        {
            return 0d;
        }

        return cantidadEdificios * ObtenerProduccionPorUnidad();
    }

    /// <summary>
    /// Fija las reglas que la partida impone a este edificio.
    /// - bloqueado: pertenece a un Círculo aún no alcanzado.
    /// - factor: ritmo de producción de la partida para este edificio.
    /// - mantenimiento: parte de su producción base que cuesta mantener una unidad.
    /// - crecimientoPorMejora: cuánto encarece el mantenimiento cada mejora local.
    /// - factorSuspendido: parte del mantenimiento que se sigue pagando al suspenderlo.
    /// </summary>
    public void EstablecerReglasDePartida(bool bloqueado, double factor, double mantenimiento, double crecimientoPorMejora, double factorSuspendido)
    {
        bloqueadoPorCirculo = bloqueado;
        factorDePartida = factor > 0d ? factor : 1d;
        mantenimientoRelativo = Math.Max(0d, mantenimiento);
        crecimientoMantenimientoPorMejora = crecimientoPorMejora > 0d ? crecimientoPorMejora : 1d;
        factorMantenimientoSuspendido = Math.Min(1d, Math.Max(0d, factorSuspendido));
        OnDatosCambiados?.Invoke();
    }

    public void EstablecerSuspendido(bool valor)
    {
        if (suspendido == valor)
        {
            return;
        }

        suspendido = valor;
        OnDatosCambiados?.Invoke();
    }

    /// <summary>Mantenimiento por segundo de UNA unidad, sin contar si está suspendido.</summary>
    public double ObtenerMantenimientoPorUnidad()
    {
        if (datosEdificio == null || mantenimientoRelativo <= 0d)
        {
            return 0d;
        }

        double mantenimiento = ProduccionBase * factorDePartida * mantenimientoRelativo * Math.Pow(crecimientoMantenimientoPorMejora, nivelMejoraLocal);

        if (modificadores != null)
        {
            mantenimiento *= modificadores.Multiplicador(Estadistica.MantenimientoEdificios);
        }

        return mantenimiento;
    }

    /// <summary>Mantenimiento por segundo de todas las unidades, ya con la rebaja por suspensión.</summary>
    public double ObtenerMantenimientoPorSegundo()
    {
        double total = cantidadEdificios * ObtenerMantenimientoPorUnidad();
        return suspendido ? total * factorMantenimientoSuspendido : total;
    }

    /// <summary>Agonía que se obtendría vendiendo todas las unidades, con el reembolso dado (0.5 = la mitad de su costo).</summary>
    public double ObtenerValorDeReventa(double reembolso)
    {
        return ObtenerReembolsoDe(cantidadEdificios, reembolso);
    }

    /// <summary>Agonía que devolvería vender las últimas 'unidades' compradas.</summary>
    public double ObtenerReembolsoDe(int unidades, double reembolso)
    {
        unidades = Math.Min(Math.Max(0, unidades), cantidadEdificios);

        if (unidades == 0 || reembolso <= 0d || datosEdificio == null)
        {
            return 0d;
        }

        double m = MultiplicadorCosto;
        double costoDeEsasUnidades = Math.Abs(m - 1d) < 1e-9d
            ? CostoBase * unidades
            : CostoBase * (Math.Pow(m, cantidadEdificios) - Math.Pow(m, cantidadEdificios - unidades)) / (m - 1d);

        return costoDeEsasUnidades * reembolso;
    }

    /// <summary>Vende unidades y devuelve la Agonía recuperada. Las mejoras locales ya compradas se conservan.</summary>
    public double VenderEdificios(int unidades, double reembolso)
    {
        unidades = Math.Min(Math.Max(0, unidades), cantidadEdificios);

        if (unidades == 0)
        {
            return 0d;
        }

        double recuperado = ObtenerReembolsoDe(unidades, reembolso);
        cantidadEdificios -= unidades;
        OnDatosCambiados?.Invoke();
        return recuperado;
    }

    /// <summary>
    /// Compra una unidad del edificio.
    ///
    /// Este método solo aumenta la cantidad y avisa del cambio.
    /// El gasto de Agonía lo valida y lo hace el Gestor_Economia, y la
    /// escritura en disco la decide Gestor_Guardado a partir del evento.
    /// </summary>
    public void ComprarEdificio()
    {
        ComprarEdificios(1);
    }

    /// <summary>
    /// Compra varias unidades de una vez (botones x10, x100 y Máx). Igual que
    /// ComprarEdificio, solo aumenta la cantidad y avisa UNA vez: el cobro lo
    /// hace Gestor_Economia.
    /// </summary>
    public void ComprarEdificios(int unidades)
    {
        if (unidades <= 0)
        {
            return;
        }

        cantidadEdificios += unidades;

        OnDatosCambiados?.Invoke();
    }

    /// <summary>
    /// Devuelve cuántos niveles máximos de mejora local existen,
    /// según la configuración cargada.
    ///
    /// Se toma el mínimo de las dos tablas para no salirse de rango si una
    /// está incompleta. ConfiguracionProgreso avisa en el Inspector cuando
    /// las longitudes no coinciden.
    /// </summary>
    public int ObtenerCantidadMaximaMejorasLocales()
    {
        if (configuracionProgreso == null ||
            configuracionProgreso.metasLocales == null ||
            configuracionProgreso.multiplicadoresCostoLocal == null)
        {
            return 0;
        }

        return Math.Min(
            configuracionProgreso.metasLocales.Length,
            configuracionProgreso.multiplicadoresCostoLocal.Length
        );
    }

    /// <summary>
    /// Indica si este edificio ya alcanzó el máximo nivel de mejora local.
    /// </summary>
    public bool TieneMaximaMejoraLocal()
    {
        return nivelMejoraLocal >= ObtenerCantidadMaximaMejorasLocales();
    }

    /// <summary>
    /// Devuelve la meta de cantidad necesaria para desbloquear
    /// la SIGUIENTE mejora local.
    ///
    /// Si ya está al máximo o falta configuración, devuelve -1.
    /// </summary>
    public int ObtenerMetaSiguienteMejoraLocal()
    {
        if (TieneMaximaMejoraLocal())
        {
            return -1;
        }

        // TieneMaximaMejoraLocal ya cubre el caso de configuración nula
        // (devuelve true cuando el máximo es 0), pero lo comprobamos de forma
        // explícita para que el método sea seguro por sí mismo y no dependa
        // de un efecto secundario de otro método.
        if (configuracionProgreso == null || configuracionProgreso.metasLocales == null)
        {
            return -1;
        }

        return configuracionProgreso.metasLocales[nivelMejoraLocal];
    }

    /// <summary>
    /// Revisa si la siguiente mejora local ya está desbloqueada
    /// por cantidad de edificios comprados.
    /// </summary>
    public bool PuedeDesbloquearSiguienteMejoraLocal()
    {
        if (TieneMaximaMejoraLocal())
        {
            return false;
        }

        int metaNecesaria = ObtenerMetaSiguienteMejoraLocal();

        if (metaNecesaria < 0)
        {
            return false;
        }

        return cantidadEdificios >= metaNecesaria;
    }

    /// <summary>
    /// Calcula el costo de la siguiente mejora local.
    ///
    /// Fórmula:
    /// costoBaseDelEdificio * multiplicadorDeCostoDelNivel
    ///
    /// El resultado se redondea hacia arriba.
    ///
    /// Si no hay siguiente mejora o falta configuración devuelve infinito,
    /// no cero, para que nunca pueda comprarse gratis.
    /// </summary>
    public double ObtenerCostoSiguienteMejoraLocal()
    {
        if (datosEdificio == null ||
            configuracionProgreso == null ||
            configuracionProgreso.multiplicadoresCostoLocal == null ||
            TieneMaximaMejoraLocal())
        {
            return double.PositiveInfinity;
        }

        double multiplicadorDelNivel = configuracionProgreso.multiplicadoresCostoLocal[nivelMejoraLocal];
        double costoCalculado = CostoBase * multiplicadorDelNivel;

        if (modificadores != null)
        {
            costoCalculado *= modificadores.Multiplicador(Estadistica.CostoMejoras);
        }

        return Math.Ceiling(costoCalculado);
    }

    /// <summary>
    /// Compra la siguiente mejora local.
    ///
    /// Ojo:
    /// Este método NO descuenta Agonía. Eso lo hace el Gestor_Economia,
    /// que es el único autorizado a mover la moneda.
    ///
    /// Aquí solo:
    /// - valida si no está al máximo
    /// - valida si ya se desbloqueó por cantidad
    /// - sube el nivel
    /// - avisa del cambio
    /// </summary>
    public bool ComprarSiguienteMejoraLocal()
    {
        if (TieneMaximaMejoraLocal())
        {
            return false;
        }

        if (!PuedeDesbloquearSiguienteMejoraLocal())
        {
            return false;
        }

        nivelMejoraLocal++;

        OnDatosCambiados?.Invoke();

        return true;
    }

    /// <summary>
    /// Reinicia el progreso local del edificio, incluido el desbloqueo
    /// permanente: tras un reinicio de depuración, solo quedan desbloqueados
    /// los edificios sin requisito (costoBase &lt;= 0). El resto vuelve a
    /// evaluarse desde cero contra la Agonía actual, que también se reinicia.
    ///
    /// Solo cambia los valores en memoria y avisa. El guardado en disco lo
    /// decide Gestor_Guardado, que ante un reinicio escribe de inmediato por
    /// tratarse de una operación destructiva.
    /// </summary>
    public void ReiniciarDatos()
    {
        cantidadEdificios = 0;
        nivelMejoraLocal = 0;
        suspendido = false;
        desbloqueado = CostoBase <= 0d;

        OnDatosCambiados?.Invoke();
    }

    /// <summary>
    /// Revisa si están todas las referencias necesarias.
    /// </summary>
    private void VerificarReferencias()
    {
        if (datosEdificio == null)
        {
            Debug.LogError("Productor sin DatosEdificio asignado en el objeto: " + gameObject.name, this);
        }

        if (configuracionProgreso == null)
        {
            Debug.LogError("Productor sin ConfiguracionProgreso asignada en el objeto: " + gameObject.name, this);
        }
    }
}
