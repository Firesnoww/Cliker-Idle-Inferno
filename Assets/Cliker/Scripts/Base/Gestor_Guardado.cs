using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Gestor_Guardado
///
/// Único responsable de la persistencia del progreso del jugador.
///
/// Responsabilidades:
/// 1. Cargar la partida al arrancar (archivo, respaldo, migración o partida nueva).
/// 2. Entregar el estado cargado a los sistemas del juego.
/// 3. Escuchar los eventos existentes para saber cuándo hay cambios sin guardar.
/// 4. Autoguardar cada cierto intervalo, pero solo si hubo cambios.
/// 5. Ofrecer un guardado manual inmediato.
/// 6. Guardar en los momentos críticos (cierre, pausa, pérdida de foco, reinicio).
///
/// Importante:
/// - Ningún sistema del juego conoce esta clase. La dependencia va siempre en
///   este sentido: Gestor_Guardado -> Gestor_Economia. Las mecánicas no
///   escriben archivos ni saben que existe un guardado.
/// - Se marca con DefaultExecutionOrder para que su Awake corra antes que los
///   Start del resto. Aun así, la carga es idempotente: llamarla dos veces no
///   rompe nada.
/// - No conoce la interfaz. Avisa del resultado con un evento; quien quiera
///   mostrar un mensaje se suscribe.
/// </summary>
[DefaultExecutionOrder(-100)]
public class Gestor_Guardado : MonoBehaviour
{
    [Header("Sistemas de los que se guarda el progreso")]
    [Tooltip("Gestor de economía del que se captura y al que se restaura el estado.")]
    [SerializeField] private Gestor_Economia gestorEconomia;

    [Tooltip("Resto de sistemas con progreso que guardar (mejoras, prestigio, gacha, logros, estadísticas...). Cada uno debe implementar IGuardable. Para añadir un sistema nuevo al guardado basta con arrastrarlo aquí.")]
    [SerializeField] private MonoBehaviour[] sistemasGuardables;

    [Header("Autoguardado")]
    [Tooltip("Cada cuántos segundos se revisa si hay cambios pendientes de guardar. Solo escribe el archivo si realmente cambió algo.")]
    [SerializeField, Min(5f)] private float intervaloAutoguardado = 60f;

    [Tooltip("Si está activo, escribe en consola la ruta del archivo de guardado al arrancar. Útil para encontrarlo al depurar.")]
    [SerializeField] private bool registrarRutaEnConsola = true;

    [Tooltip("Si está activo, escribe en consola cada guardado realizado. Conviene desactivarlo cuando ya no se esté depurando el guardado.")]
    [SerializeField] private bool registrarCadaGuardado;

    /// <summary>
    /// Segundos mínimos entre dos guardados provocados por perder el foco.
    ///
    /// Sin este límite, hacer Alt+Tab repetidamente provocaría una escritura
    /// tras otra. El autoguardado periódico cubre el resto.
    /// </summary>
    private const float SEGUNDOS_MINIMOS_ENTRE_GUARDADOS_POR_FOCO = 10f;

    /// <summary>
    /// SOLO PARA PRUEBAS AUTOMÁTICAS. Si se le da una carpeta antes de cargar
    /// la escena, el guardado lee y escribe ahí en lugar de en la carpeta
    /// real del jugador, y no se intenta migrar nada desde PlayerPrefs. En el
    /// juego normal vale null y no tiene ningún efecto.
    /// </summary>
    public static string CarpetaDePruebas;

    /// <summary>Almacén de archivos. Se crea en Awake apuntando a la carpeta persistente.</summary>
    private AlmacenGuardado almacen;

    /// <summary>Datos cargados al arrancar, reutilizados para capturar el estado al guardar.</summary>
    private DatosGuardadoJuego datosEnMemoria;

    /// <summary>True cuando la carga inicial ya se hizo (con éxito o no).</summary>
    private bool cargaRealizada;

    /// <summary>
    /// True cuando la carga falló de forma irrecuperable.
    ///
    /// En ese estado NO se guarda automáticamente: sobrescribir el archivo
    /// sería destruir la única copia que quizá aún se pueda recuperar a mano.
    /// </summary>
    private bool modoSoloLectura;

    /// <summary>True cuando hay cambios en memoria que todavía no están en disco.</summary>
    private bool hayCambiosPendientes;

    /// <summary>Evita que dos guardados se solapen.</summary>
    private bool guardadoEnCurso;

    /// <summary>Segundos transcurridos desde la última revisión del autoguardado.</summary>
    private float tiempoDesdeUltimaRevision;

    /// <summary>Momento (tiempo sin escalar) del último guardado correcto.</summary>
    private float momentoUltimoGuardado = -999f;

    /// <summary>
    /// Se dispara al terminar un intento de guardado.
    /// El parámetro indica si tuvo éxito.
    ///
    /// Permite que un futuro botón o mensaje de "Partida guardada" reaccione
    /// sin que este gestor tenga que conocer ningún elemento de interfaz.
    /// </summary>
    public event Action<bool> OnGuardadoCompletado;

    /// <summary>Indica si hay cambios sin guardar. Útil para depurar y para la UI futura.</summary>
    public bool HayCambiosPendientes => hayCambiosPendientes;

    /// <summary>Ruta completa del archivo principal de guardado.</summary>
    public string RutaArchivoPrincipal => almacen != null ? almacen.RutaPrincipal : string.Empty;

    /// <summary>
    /// Fecha (UTC) en la que se guardó la partida que se cargó al arrancar,
    /// o null si era una partida nueva. Gestor_Offline la usa para saber
    /// cuánto tiempo estuvo cerrado el juego. No cambia con los guardados de
    /// esta sesión.
    /// </summary>
    public DateTime? FechaUltimoGuardadoUtc { get; private set; }

    /// <summary>
    /// True después de BorrarPartidaYReiniciar(): impide que el cierre o el
    /// autoguardado vuelvan a escribir la partida recién borrada mientras se
    /// recarga la escena.
    /// </summary>
    private bool guardadoBloqueado;

    /// <summary>Recorre los sistemas guardables válidos asignados en el Inspector.</summary>
    private IEnumerable<IGuardable> ObtenerGuardables()
    {
        if (sistemasGuardables == null)
        {
            yield break;
        }

        for (int i = 0; i < sistemasGuardables.Length; i++)
        {
            if (sistemasGuardables[i] is IGuardable guardable)
            {
                yield return guardable;
            }
            else if (sistemasGuardables[i] != null)
            {
                Debug.LogWarning("Gestor_Guardado: '" + sistemasGuardables[i].name + "' está en sistemasGuardables pero no implementa IGuardable. Se ignora.", this);
            }
        }
    }

    /// <summary>
    /// Guardado manual para conectar directamente al OnClick de un botón
    /// (los botones de Unity solo listan métodos que no devuelven nada).
    /// </summary>
    public void GuardarManual()
    {
        MarcarCambiosPendientes();
        GuardarAhora();
    }

    /// <summary>
    /// Borra la partida del disco y recarga la escena, de modo que el juego
    /// arranca como una instalación nueva. La confirmación al jugador debe
    /// pedirla quien llame a este método.
    /// </summary>
    public void BorrarPartidaYReiniciar()
    {
        if (!BorrarPartida())
        {
            return;
        }

        guardadoBloqueado = true;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    /// <summary>
    /// Awake:
    /// Carga la partida y se la entrega a los sistemas.
    ///
    /// Se hace en Awake y no en Start porque Unity garantiza que TODOS los
    /// Awake corren antes que cualquier Start. Así, cuando GeneradorEdificios
    /// cree las tarjetas en su Start, el estado ya está cargado y disponible.
    /// </summary>
    private void Awake()
    {
        almacen = new AlmacenGuardado(string.IsNullOrEmpty(CarpetaDePruebas) ? Application.persistentDataPath : CarpetaDePruebas);

        if (registrarRutaEnConsola)
        {
            Debug.Log("Gestor_Guardado: archivo de guardado en " + almacen.RutaPrincipal, this);
        }

        if (gestorEconomia == null)
        {
            Debug.LogError("Gestor_Guardado: falta asignar gestorEconomia. No se podrá cargar ni guardar el progreso.", this);
            return;
        }

        CargarPartida();
    }

    /// <summary>
    /// Start:
    /// Se suscribe a los eventos que indican que el progreso cambió.
    ///
    /// Se hace en Start (no en Awake) porque para entonces Gestor_Economia ya
    /// terminó su propia inicialización.
    /// </summary>
    private void Start()
    {
        if (gestorEconomia == null)
        {
            return;
        }

        gestorEconomia.OnAgoniaHistoricaCambio += MarcarCambiosPendientes;
        gestorEconomia.OnAgoniaCambio += MarcarCambiosPendientes;
        gestorEconomia.OnProductoresRegistrados += SuscribirseAProductores;
        gestorEconomia.OnReinicio += AlReiniciarPartida;

        foreach (IGuardable guardable in ObtenerGuardables())
        {
            guardable.OnEstadoCambiado += MarcarCambiosPendientes;
        }
    }

    /// <summary>
    /// Se desuscribe de todo al destruirse, para no dejar delegados
    /// apuntando a un componente que ya no existe.
    /// </summary>
    private void OnDestroy()
    {
        if (gestorEconomia == null)
        {
            return;
        }

        gestorEconomia.OnAgoniaHistoricaCambio -= MarcarCambiosPendientes;
        gestorEconomia.OnAgoniaCambio -= MarcarCambiosPendientes;
        gestorEconomia.OnProductoresRegistrados -= SuscribirseAProductores;
        gestorEconomia.OnReinicio -= AlReiniciarPartida;

        foreach (IGuardable guardable in ObtenerGuardables())
        {
            guardable.OnEstadoCambiado -= MarcarCambiosPendientes;
        }

        foreach (Productor productor in gestorEconomia.ProductoresRegistrados)
        {
            if (productor != null)
            {
                productor.OnDatosCambiados -= MarcarCambiosPendientes;
            }
        }
    }

    /// <summary>
    /// Update:
    /// Lleva el temporizador del autoguardado.
    ///
    /// Usa tiempo sin escalar para que una futura pausa del juego (Time.timeScale = 0)
    /// no detenga el autoguardado.
    ///
    /// No serializa ni toca el disco si no hay cambios pendientes: en ese caso
    /// solo reinicia el contador y sale.
    /// </summary>
    private void Update()
    {
        if (modoSoloLectura || guardadoBloqueado)
        {
            return;
        }

        tiempoDesdeUltimaRevision += Time.unscaledDeltaTime;

        if (tiempoDesdeUltimaRevision < intervaloAutoguardado)
        {
            return;
        }

        tiempoDesdeUltimaRevision = 0f;

        if (!hayCambiosPendientes)
        {
            return;
        }

        GuardarAhora();
    }

    /// <summary>
    /// Marca que hay progreso sin guardar.
    ///
    /// Es deliberadamente lo más barato posible (asignar un bool), porque lo
    /// llama el evento de Agonía histórica, que se dispara en cada frame
    /// mientras haya producción pasiva.
    ///
    /// Este es el punto clave de la política de guardado: un cambio NUNCA
    /// escribe el archivo, solo levanta esta bandera.
    /// </summary>
    public void MarcarCambiosPendientes()
    {
        hayCambiosPendientes = true;
    }

    /// <summary>
    /// Guarda la partida inmediatamente, sin esperar al autoguardado.
    ///
    /// Es público, void-compatible y sin parámetros, así que un futuro botón
    /// de "Guardar partida" puede conectarlo directamente en su OnClick sin
    /// método puente.
    ///
    /// La bandera de cambios pendientes solo se limpia si el guardado tuvo
    /// éxito: si falla, el autoguardado volverá a intentarlo.
    /// </summary>
    public bool GuardarAhora()
    {
        if (guardadoEnCurso || guardadoBloqueado)
        {
            return false;
        }

        if (almacen == null || gestorEconomia == null)
        {
            Debug.LogError("Gestor_Guardado: no se puede guardar, faltan referencias.", this);
            OnGuardadoCompletado?.Invoke(false);
            return false;
        }

        if (modoSoloLectura)
        {
            Debug.LogWarning("Gestor_Guardado: no se guarda porque la carga inicial falló. Se protege el archivo existente.", this);
            OnGuardadoCompletado?.Invoke(false);
            return false;
        }

        guardadoEnCurso = true;

        try
        {
            if (datosEnMemoria == null)
            {
                datosEnMemoria = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
            }

            gestorEconomia.CapturarEstado(datosEnMemoria);

            foreach (IGuardable guardable in ObtenerGuardables())
            {
                guardable.CapturarEstado(datosEnMemoria);
            }

            datosEnMemoria.version = MigradorGuardado.VERSION_ACTUAL;
            datosEnMemoria.fechaGuardadoUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

            bool exito = almacen.Escribir(datosEnMemoria, out string error);

            if (exito)
            {
                hayCambiosPendientes = false;
                momentoUltimoGuardado = Time.unscaledTime;

                if (registrarCadaGuardado)
                {
                    Debug.Log("Gestor_Guardado: partida guardada.", this);
                }
            }
            else
            {
                Debug.LogError("Gestor_Guardado: fallo al guardar (" + error + "). Se reintentará en el próximo autoguardado.", this);
            }

            OnGuardadoCompletado?.Invoke(exito);
            return exito;
        }
        finally
        {
            guardadoEnCurso = false;
        }
    }

    /// <summary>
    /// Borra la partida guardada del disco.
    ///
    /// No la llama nada todavía: queda disponible para un futuro botón de
    /// "Borrar partida" que deberá pedir confirmación al jugador.
    ///
    /// NO borra la marca de migración a propósito: si se borrara, la próxima
    /// carga volvería a importar los PlayerPrefs antiguos y resucitaría la
    /// partida recién eliminada.
    /// </summary>
    public bool BorrarPartida()
    {
        if (almacen == null)
        {
            return false;
        }

        bool exito = almacen.BorrarTodo(out string error);

        if (!exito)
        {
            Debug.LogError("Gestor_Guardado: no se pudieron borrar los archivos de guardado (" + error + ").", this);
            return false;
        }

        datosEnMemoria = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        hayCambiosPendientes = false;
        modoSoloLectura = false;

        Debug.Log("Gestor_Guardado: archivos de guardado eliminados.", this);
        return true;
    }

    /// <summary>
    /// Carga la partida siguiendo el orden de prioridad:
    /// archivo principal, respaldo, migración desde PlayerPrefs, partida nueva.
    /// </summary>
    private void CargarPartida()
    {
        if (cargaRealizada)
        {
            return;
        }

        cargaRealizada = true;

        DatosGuardadoJuego datos = almacen.Leer(out ResultadoLectura resultado, out string aviso);

        switch (resultado)
        {
            case ResultadoLectura.Correcta:
                break;

            case ResultadoLectura.RecuperadaDeRespaldo:
                Debug.LogWarning("Gestor_Guardado: " + aviso, this);
                break;

            case ResultadoLectura.NoExiste:
                datos = CargarDesdeOrigenAlternativo();
                break;

            case ResultadoLectura.Corrupta:
                Debug.LogError("Gestor_Guardado: " + aviso + " No se sobrescribirá nada hasta resolverlo.", this);
                modoSoloLectura = true;
                datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
                break;
        }

        if (datos == null)
        {
            datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        }

        // Migrar de versión de formato si hiciera falta.
        if (!MigradorGuardado.LlevarAVersionActual(datos, out string errorMigracion))
        {
            Debug.LogError("Gestor_Guardado: " + errorMigracion, this);
            modoSoloLectura = true;
            datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        }

        // Validar y reparar lo que sea seguro reparar.
        int nivelMaximoMejora = gestorEconomia.ObtenerNivelMaximoMejoraLocal();

        if (ValidadorGuardado.Validar(datos, nivelMaximoMejora, out List<string> avisos))
        {
            for (int i = 0; i < avisos.Count; i++)
            {
                Debug.LogWarning("Gestor_Guardado (validación): " + avisos[i], this);
            }
        }
        else
        {
            Debug.LogError("Gestor_Guardado: los datos cargados no son utilizables. Se empieza partida nueva.", this);
            datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        }

        datosEnMemoria = datos;

        // La fecha se lee ahora, antes de que el primer guardado de esta
        // sesión la sobrescriba: es el dato del que sale el progreso offline.
        if (DateTime.TryParse(datos.fechaGuardadoUtc, CultureInfo.InvariantCulture, DateTimeStyles.RoundtripKind, out DateTime fechaGuardado))
        {
            FechaUltimoGuardadoUtc = fechaGuardado.ToUniversalTime();
        }

        // Entregar el estado a los sistemas del juego.
        gestorEconomia.RestaurarEstado(datosEnMemoria);

        foreach (IGuardable guardable in ObtenerGuardables())
        {
            guardable.RestaurarEstado(datosEnMemoria);
        }
    }

    /// <summary>
    /// Cuando no hay archivo JSON, busca progreso antiguo en PlayerPrefs.
    ///
    /// Si lo encuentra, lo convierte, escribe el JSON y solo entonces marca
    /// la migración como completada. Si no hay nada, arranca partida nueva.
    /// </summary>
    private DatosGuardadoJuego CargarDesdeOrigenAlternativo()
    {
        // En pruebas no se toca PlayerPrefs: migrar ahí marcaría como migrada
        // la partida real del desarrollador sin haberla escrito.
        if (!string.IsNullOrEmpty(CarpetaDePruebas) || !MigradorGuardado.HayProgresoAntiguoSinMigrar())
        {
            return DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        }

        Debug.Log("Gestor_Guardado: se encontró progreso antiguo en PlayerPrefs. Migrando a JSON.", this);

        DatosGuardadoJuego datosMigrados = MigradorGuardado.ConstruirDesdePlayerPrefs();
        datosMigrados.fechaGuardadoUtc = DateTime.UtcNow.ToString("o", CultureInfo.InvariantCulture);

        if (!almacen.Escribir(datosMigrados, out string error))
        {
            Debug.LogError("Gestor_Guardado: la migración no se pudo escribir (" + error +
                           "). Los PlayerPrefs antiguos siguen intactos y se reintentará al volver a abrir.", this);
            return datosMigrados;
        }

        // Verificación explícita: releer lo escrito antes de dar la migración
        // por buena. Marcarla sin comprobar convertiría un fallo de escritura
        // en una pérdida silenciosa de progreso.
        DatosGuardadoJuego relectura = almacen.Leer(out ResultadoLectura resultadoRelectura, out _);

        if (relectura == null || resultadoRelectura == ResultadoLectura.Corrupta)
        {
            Debug.LogError("Gestor_Guardado: la migración se escribió pero no se pudo releer. No se marca como completada.", this);
            return datosMigrados;
        }

        MigradorGuardado.MarcarMigracionCompletada();
        Debug.Log("Gestor_Guardado: migración completada. Los PlayerPrefs antiguos se conservan como respaldo.", this);

        return relectura;
    }

    /// <summary>
    /// Se suscribe al evento de cambio de cada Productor una vez que el
    /// GeneradorEdificios los ha registrado en la economía.
    /// </summary>
    private void SuscribirseAProductores()
    {
        foreach (Productor productor in gestorEconomia.ProductoresRegistrados)
        {
            if (productor == null)
            {
                continue;
            }

            // Se quita antes de añadir para no duplicar la suscripción si
            // este método llegara a ejecutarse más de una vez.
            productor.OnDatosCambiados -= MarcarCambiosPendientes;
            productor.OnDatosCambiados += MarcarCambiosPendientes;
        }
    }

    /// <summary>
    /// Un reinicio es una operación destructiva: se guarda de inmediato en
    /// lugar de esperar al autoguardado, para que el estado en disco refleje
    /// lo que el jugador acaba de ver.
    /// </summary>
    private void AlReiniciarPartida()
    {
        MarcarCambiosPendientes();
        GuardarAhora();
    }

    /// <summary>
    /// Guarda al cerrar el juego de forma normal.
    /// </summary>
    private void OnApplicationQuit()
    {
        if (hayCambiosPendientes)
        {
            GuardarAhora();
        }
    }

    /// <summary>
    /// Guarda al pausar la aplicación.
    /// </summary>
    private void OnApplicationPause(bool estaPausada)
    {
        if (estaPausada && hayCambiosPendientes)
        {
            GuardarAhora();
        }
    }

    /// <summary>
    /// Guarda al perder el foco, pero con un límite de frecuencia.
    ///
    /// Alt+Tab es una acción muy repetida; sin el límite, cada cambio de
    /// ventana provocaría una escritura. El autoguardado periódico cubre lo
    /// que este límite deja pasar.
    /// </summary>
    private void OnApplicationFocus(bool tieneFoco)
    {
        if (tieneFoco || !hayCambiosPendientes)
        {
            return;
        }

        if (Time.unscaledTime - momentoUltimoGuardado < SEGUNDOS_MINIMOS_ENTRE_GUARDADOS_POR_FOCO)
        {
            return;
        }

        GuardarAhora();
    }
}
