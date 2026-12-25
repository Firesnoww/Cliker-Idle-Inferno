using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// MigradorGuardado
///
/// Se ocupa de dos migraciones distintas que conviene no confundir:
///
/// 1. MIGRACIÓN DE ORIGEN: traer a JSON el progreso que quedó guardado en
///    PlayerPrefs con el sistema anterior. Ocurre una sola vez por jugador y
///    es temporal: cuando el juego se publique, ningún jugador tendrá
///    PlayerPrefs y este código podrá eliminarse por completo.
///
/// 2. MIGRACIÓN DE VERSIÓN: convertir un archivo JSON escrito por una
///    versión anterior del formato al formato actual. Es permanente y crecerá
///    con el proyecto.
///
/// Es una clase estática y sin estado, para poder probarla sin escena.
/// </summary>
public static class MigradorGuardado
{
    /// <summary>
    /// Versión actual del FORMATO de guardado.
    ///
    /// Se incrementa SOLO cuando cambia la estructura de DatosGuardadoJuego
    /// de una forma que requiera convertir partidas antiguas. No tiene
    /// relación con la versión del juego.
    ///
    /// Historial:
    /// - v1: economía + progreso de edificios (cantidad, nivel de mejora).
    /// - v2: se añade DatosEdificioGuardado.desbloqueado, para que el
    ///   progreso hacia un edificio (medido con Agonía ACTUAL desde esta
    ///   versión) no dependa de recalcularse contra el saldo del momento de
    ///   cargar. Ver MigrarDeV1AV2.
    /// - v3: se añade la sección 'infraestructuras' (progreso de las
    ///   categorías de Infraestructura). Ver MigrarDeV2AV3.
    /// </summary>
    // - v4: se añaden las secciones de mejoras generales, prestigio, gacha,
    //   logros y estadísticas, y economia.agoniaTodasLasVidas. Ver MigrarDeV3AV4.
    public const int VERSION_ACTUAL = 5;

    /// <summary>
    /// Marca en PlayerPrefs que indica que la migración a JSON ya se hizo.
    ///
    /// Es importante NO borrar esta marca al borrar la partida: si se
    /// borrara, la siguiente carga volvería a importar los PlayerPrefs
    /// antiguos y resucitaría la partida que se acaba de eliminar.
    /// </summary>
    public const string CLAVE_MIGRACION_COMPLETADA = "GUARDADO_MIGRADO_A_JSON";

    /// <summary>Clave antigua de la Agonía disponible.</summary>
    private const string CLAVE_ANTIGUA_AGONIA = "ECONOMIA_AGONIA_TOTAL";

    /// <summary>Clave antigua de la Agonía histórica.</summary>
    private const string CLAVE_ANTIGUA_AGONIA_HISTORICA = "ECONOMIA_AGONIA_HISTORICA";

    /// <summary>Prefijo antiguo de la cantidad comprada de un edificio.</summary>
    private const string PREFIJO_ANTIGUO_CANTIDAD = "EDIFICIO_CANTIDAD_";

    /// <summary>Prefijo antiguo del nivel de mejora local de un edificio.</summary>
    private const string PREFIJO_ANTIGUO_MEJORA = "EDIFICIO_MEJORA_LOCAL_";

    /// <summary>
    /// Rango de IDs que se explora al buscar edificios en PlayerPrefs.
    ///
    /// PlayerPrefs no permite enumerar claves, así que la única forma de
    /// descubrir qué edificios había guardados es preguntar por cada ID
    /// posible con HasKey. Se usa un rango generoso para no depender de
    /// cuántos edificios tenga el juego en este momento: los IDs que no
    /// existan simplemente no tendrán clave.
    /// </summary>
    private const int ID_MAXIMO_EXPLORADO = 200;

    /// <summary>
    /// Indica si hay progreso antiguo en PlayerPrefs que todavía no se ha
    /// migrado a JSON.
    /// </summary>
    public static bool HayProgresoAntiguoSinMigrar()
    {
        if (PlayerPrefs.GetInt(CLAVE_MIGRACION_COMPLETADA, 0) == 1)
        {
            return false;
        }

        return PlayerPrefs.HasKey(CLAVE_ANTIGUA_AGONIA)
            || PlayerPrefs.HasKey(CLAVE_ANTIGUA_AGONIA_HISTORICA)
            || HayAlgunEdificioGuardado();
    }

    /// <summary>
    /// Construye una estructura de guardado a partir del progreso antiguo
    /// que haya en PlayerPrefs.
    ///
    /// IMPORTANTE: este método NO borra ni modifica ninguna clave antigua.
    /// Solo lee. Los PlayerPrefs se conservan intactos como respaldo durante
    /// las primeras versiones del sistema nuevo.
    /// </summary>
    public static DatosGuardadoJuego ConstruirDesdePlayerPrefs()
    {
        DatosGuardadoJuego datos = DatosGuardadoJuego.CrearPartidaNueva(VERSION_ACTUAL);

        // Las claves antiguas ya guardaban los double como texto en G17, así
        // que se copian tal cual: el formato coincide exactamente con el que
        // usa ValorEconomico y no hay conversión que pueda perder precisión.
        datos.economia.agonia = NormalizarTextoEconomico(PlayerPrefs.GetString(CLAVE_ANTIGUA_AGONIA, "0"));
        datos.economia.agoniaHistorica = NormalizarTextoEconomico(PlayerPrefs.GetString(CLAVE_ANTIGUA_AGONIA_HISTORICA, "0"));

        for (int id = 0; id <= ID_MAXIMO_EXPLORADO; id++)
        {
            bool tieneCantidad = PlayerPrefs.HasKey(PREFIJO_ANTIGUO_CANTIDAD + id);
            bool tieneMejora = PlayerPrefs.HasKey(PREFIJO_ANTIGUO_MEJORA + id);

            if (!tieneCantidad && !tieneMejora)
            {
                continue;
            }

            int cantidad = PlayerPrefs.GetInt(PREFIJO_ANTIGUO_CANTIDAD + id, 0);
            int nivelMejora = PlayerPrefs.GetInt(PREFIJO_ANTIGUO_MEJORA + id, 0);

            // Un edificio sin nada comprado no necesita ocupar sitio en el
            // archivo: al cargar, lo ausente se inicializa en cero igual.
            if (cantidad <= 0 && nivelMejora <= 0)
            {
                continue;
            }

            datos.edificios.Add(new DatosEdificioGuardado
            {
                idEdificio = id,
                cantidad = cantidad,
                nivelMejoraProduccion = nivelMejora,
                // PlayerPrefs nunca tuvo el concepto de desbloqueo permanente.
                // Un edificio con unidades o mejoras compradas es, por
                // definición, un edificio que el jugador ya desbloqueó.
                desbloqueado = cantidad > 0 || nivelMejora > 0
            });
        }

        return datos;
    }

    /// <summary>
    /// Deja constancia de que la migración desde PlayerPrefs se completó.
    ///
    /// Debe llamarse SOLO después de haber escrito el JSON y haber
    /// comprobado que se puede volver a leer. Marcarla antes de verificar
    /// convertiría un fallo de escritura en una pérdida de progreso.
    /// </summary>
    public static void MarcarMigracionCompletada()
    {
        PlayerPrefs.SetInt(CLAVE_MIGRACION_COMPLETADA, 1);
        PlayerPrefs.Save();
    }

    /// <summary>
    /// Lleva unos datos ya cargados desde su versión de formato hasta la
    /// versión actual, aplicando las migraciones necesarias en cadena.
    ///
    /// Devuelve false cuando los datos NO deben usarse. El caso importante
    /// es una versión superior a la actual: significa que el archivo lo
    /// escribió una versión más nueva del juego, y cargarlo (y después
    /// sobrescribirlo) destruiría progreso legítimo del jugador.
    /// </summary>
    public static bool LlevarAVersionActual(DatosGuardadoJuego datos, out string error)
    {
        error = null;

        if (datos == null)
        {
            error = "No hay datos que migrar.";
            return false;
        }

        if (datos.version > VERSION_ACTUAL)
        {
            error = "El guardado es de una versión más reciente del juego (formato " + datos.version +
                    ", este juego entiende hasta el " + VERSION_ACTUAL +
                    "). No se carga para no sobrescribir progreso más nuevo.";
            return false;
        }

        // Migraciones consecutivas. Cada bloque lleva los datos de una
        // versión a la siguiente, y se aplican en orden hasta alcanzar la
        // actual.
        while (datos.version < VERSION_ACTUAL)
        {
            switch (datos.version)
            {
                case 1:
                    MigrarDeV1AV2(datos);
                    datos.version = 2;
                    break;

                case 2:
                    MigrarDeV2AV3(datos);
                    datos.version = 3;
                    break;

                case 4:
                    MigrarDeV4AV5(datos);
                    datos.version = 5;
                    break;

                case 3:
                    MigrarDeV3AV4(datos);
                    datos.version = 4;
                    break;

                default:
                    error = "No existe una ruta de migración desde el formato " + datos.version + ".";
                    return false;
            }
        }

        return true;
    }

    /// <summary>
    /// Migración de la versión 1 a la 2: añade el campo 'desbloqueado'.
    ///
    /// Los archivos de la versión 1 no tenían ese campo, así que
    /// JsonUtility ya los deserializó con el valor por defecto de C# para
    /// bool, que es 'false', para cada edificio. Sin esta migración, un
    /// edificio que el jugador ya poseía (cantidad > 0) o había mejorado
    /// (nivel > 0) parecería no desbloqueado todavía, y el nuevo sistema de
    /// progresión (que usa Agonía actual) podría llegar a ocultarlo de la
    /// lista si el jugador se había quedado con poco saldo. Poseer un
    /// edificio implica, por definición, haberlo desbloqueado ya.
    ///
    /// No toca ningún otro dato: Agonía, cantidades y niveles de mejora
    /// llegan intactos.
    /// </summary>
    private static void MigrarDeV1AV2(DatosGuardadoJuego datos)
    {
        if (datos.edificios == null)
        {
            return;
        }

        for (int i = 0; i < datos.edificios.Count; i++)
        {
            DatosEdificioGuardado edificio = datos.edificios[i];

            if (edificio == null)
            {
                continue;
            }

            if (edificio.cantidad > 0 || edificio.nivelMejoraProduccion > 0)
            {
                edificio.desbloqueado = true;
            }
        }
    }

    /// <summary>
    /// Migración de la versión 2 a la 3: añade la sección 'infraestructuras'.
    ///
    /// A diferencia de MigrarDeV1AV2, aquí no hay nada que inferir: la
    /// Infraestructura es un sistema nuevo que no existía en versiones
    /// anteriores del juego, así que ningún jugador pudo haber comprado
    /// ningún nivel todavía. Basta con asegurarse de que la lista exista (en
    /// vez de quedar nula), para que el resto del código no tenga que
    /// comprobar null en cada sitio donde se use.
    /// </summary>
    private static void MigrarDeV2AV3(DatosGuardadoJuego datos)
    {
        if (datos.infraestructuras == null)
        {
            datos.infraestructuras = new List<DatosInfraestructuraGuardado>();
        }
    }

    /// <summary>
    /// Migración de la versión 3 a la 4: añade mejoras generales, prestigio,
    /// gacha, logros y estadísticas.
    ///
    /// Todos son sistemas nuevos, así que empiezan vacíos. Lo único que se
    /// infiere es agoniaTodasLasVidas: una partida anterior a la versión 4
    /// nunca pudo renacer, así que su total de todas las vidas es
    /// exactamente su Agonía histórica. Sin esto, el jugador perdería el
    /// progreso acumulado hacia su primer prestigio.
    /// </summary>
    private static void MigrarDeV3AV4(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();

        if (string.IsNullOrWhiteSpace(datos.economia.agoniaTodasLasVidas))
        {
            datos.economia.agoniaTodasLasVidas = NormalizarTextoEconomico(datos.economia.agoniaHistorica);
        }
    }

    /// <summary>
    /// Comprueba si existe alguna clave de edificio en PlayerPrefs.
    /// </summary>
    /// <summary>
    /// Versión 4 -> 5: el juego pasa de idle clásico a roguelite.
    ///
    /// La partida idle antigua no se puede convertir en una partida del
    /// roguelite (no tiene Círculos, deuda ni Tributo, y sus bonos
    /// permanentes romperían el equilibrio), así que se empieza una
    /// administración nueva. Se conservan las estadísticas.
    /// </summary>
    private static void MigrarDeV4AV5(DatosGuardadoJuego datos)
    {
        DatosEstadisticasGuardadas estadisticas = datos.estadisticas;

        datos.economia = new DatosEconomiaGuardada();
        datos.edificios = new List<DatosEdificioGuardado>();
        datos.infraestructuras = new List<DatosInfraestructuraGuardado>();
        datos.mejorasCompradas = new List<int>();
        datos.prestigio = null;
        datos.gacha = null;
        datos.logros = new List<int>();
        datos.partida = new DatosPartidaGuardada();
        datos.perfil = new DatosPerfilGuardado();
        datos.estadisticas = estadisticas;
        datos.AsegurarSecciones();
    }

    private static bool HayAlgunEdificioGuardado()
    {
        for (int id = 0; id <= ID_MAXIMO_EXPLORADO; id++)
        {
            if (PlayerPrefs.HasKey(PREFIJO_ANTIGUO_CANTIDAD + id))
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>
    /// Se asegura de que un texto económico heredado sea utilizable.
    ///
    /// Si la clave antigua tuviera un valor corrupto, se sustituye por "0"
    /// en lugar de arrastrar el problema al archivo nuevo.
    /// </summary>
    private static string NormalizarTextoEconomico(string textoAntiguo)
    {
        if (ValorEconomico.EsTextoValido(textoAntiguo))
        {
            return textoAntiguo;
        }

        return ValorEconomico.ATexto(0d);
    }
}
