using System;
using System.Collections.Generic;
using System.Globalization;

/// <summary>
/// DatosGuardadoJuego
///
/// Clase raíz del archivo de guardado en JSON.
///
/// Es un contenedor de datos puro (DTO): no tiene lógica de juego, no lee ni
/// escribe archivos, y no conoce ningún MonoBehaviour, ScriptableObject ni
/// componente. Su único propósito es ser el formato intermedio entre el
/// estado en memoria de los sistemas y el archivo en disco.
///
/// Reglas de diseño de esta estructura:
/// - Solo guarda PROGRESO DEL JUGADOR, nunca datos de diseño. El nombre, el
///   costo base o la producción base de un edificio siguen viviendo en su
///   ScriptableObject; aquí solo se guarda su ID y lo que el jugador hizo.
/// - Se relaciona con la configuración mediante IDs estables, nunca por el
///   orden de una lista ni por el nombre visible (que puede traducirse).
/// - Está agrupada en secciones ('economia', 'edificios'). Esa separación es
///   la que permitirá que un futuro sistema de prestigio reinicie unas
///   secciones y conserve otras sin rehacer el formato del archivo.
/// - Los campos son públicos y planos porque JsonUtility de Unity solo
///   serializa campos (no propiedades) y requiere [Serializable].
/// </summary>
[Serializable]
public class DatosGuardadoJuego
{
    /// <summary>
    /// Versión del FORMATO del archivo, no la versión del juego.
    ///
    /// Se incrementa solo cuando cambia la estructura de estos datos, para
    /// que MigradorGuardado pueda convertir partidas antiguas al formato
    /// actual sin que el jugador pierda su progreso.
    /// </summary>
    public int version;

    /// <summary>
    /// Momento del último guardado correcto, en UTC y formato ISO 8601
    /// ("o"), que hace round-trip exacto al volver a leerlo.
    ///
    /// Se guarda en UTC a propósito: si se guardara en hora local, un jugador
    /// que viaje o cambie de zona horaria produciría diferencias de horas.
    ///
    /// Hoy solo es informativo. Queda preparado para un futuro cálculo de
    /// producción offline, que NO está implementado.
    /// </summary>
    public string fechaGuardadoUtc;

    /// <summary>
    /// Estado de la moneda principal.
    /// </summary>
    public DatosEconomiaGuardada economia;

    /// <summary>
    /// Progreso de cada edificio que tiene algo que guardar.
    ///
    /// Los edificios sin progreso (0 unidades y 0 mejoras) pueden omitirse:
    /// al cargar, todo edificio ausente de esta lista se inicializa en cero.
    /// Gracias a eso, añadir un edificio nuevo al juego no invalida ninguna
    /// partida anterior.
    /// </summary>
    public List<DatosEdificioGuardado> edificios;

    /// <summary>
    /// Progreso de cada categoría de Infraestructura que tiene algo que
    /// guardar. Misma regla que 'edificios': una categoría en nivel 0 puede
    /// omitirse, y una categoría ausente de esta lista se inicializa en cero.
    ///
    /// Presente desde la versión 3 del formato de guardado.
    /// </summary>
    public List<DatosInfraestructuraGuardado> infraestructuras;

    /// <summary>
    /// IDs de las mejoras generales (clic, producción global...) ya compradas
    /// en ESTA vida. Se vacía al renacer. Presente desde la versión 4.
    /// </summary>
    public List<int> mejorasCompradas;

    /// <summary>Progreso de prestigio (almas y sus mejoras permanentes). Desde la versión 4.</summary>
    public DatosPrestigioGuardado prestigio;

    /// <summary>Progreso del gacha (óbolos, aspectos obtenidos y equipados). Desde la versión 4.</summary>
    public DatosGachaGuardado gacha;

    /// <summary>IDs de los logros ya obtenidos. Nunca se pierden. Desde la versión 4.</summary>
    public List<int> logros;

    /// <summary>Contadores históricos del jugador. Nunca se pierden. Desde la versión 4.</summary>
    public DatosEstadisticasGuardadas estadisticas;

    /// <summary>Partida del roguelite en curso (formato 5). Se pierde al terminar la partida.</summary>
    public DatosPartidaGuardada partida;

    /// <summary>Progreso permanente entre partidas (formato 5).</summary>
    public DatosPerfilGuardado perfil;

    /// <summary>
    /// Crea una estructura de partida nueva, con todos los valores a cero y
    /// la versión de formato actual.
    /// </summary>
    public static DatosGuardadoJuego CrearPartidaNueva(int versionActual)
    {
        var datos = new DatosGuardadoJuego
        {
            version = versionActual,
            fechaGuardadoUtc = string.Empty,
            economia = new DatosEconomiaGuardada(),
            edificios = new List<DatosEdificioGuardado>(),
            infraestructuras = new List<DatosInfraestructuraGuardado>()
        };

        datos.AsegurarSecciones();
        return datos;
    }

    /// <summary>
    /// Garantiza que ninguna sección ni lista sea nula, creando vacías las
    /// que falten. Lo usan la partida nueva, la migración a la versión 4 y el
    /// validador, para que el resto del código nunca tenga que comprobar null.
    /// Devuelve true si tuvo que crear algo.
    /// </summary>
    public bool AsegurarSecciones()
    {
        bool creoAlgo = false;

        if (economia == null) { economia = new DatosEconomiaGuardada(); creoAlgo = true; }
        if (edificios == null) { edificios = new List<DatosEdificioGuardado>(); creoAlgo = true; }
        if (infraestructuras == null) { infraestructuras = new List<DatosInfraestructuraGuardado>(); creoAlgo = true; }
        if (mejorasCompradas == null) { mejorasCompradas = new List<int>(); creoAlgo = true; }
        if (prestigio == null) { prestigio = new DatosPrestigioGuardado(); creoAlgo = true; }
        if (prestigio.mejoras == null) { prestigio.mejoras = new List<DatosNivelGuardado>(); creoAlgo = true; }
        if (gacha == null) { gacha = new DatosGachaGuardado(); creoAlgo = true; }
        if (gacha.aspectos == null) { gacha.aspectos = new List<DatosAspectoGuardado>(); creoAlgo = true; }
        if (gacha.equipados == null) { gacha.equipados = new List<int>(); creoAlgo = true; }
        if (logros == null) { logros = new List<int>(); creoAlgo = true; }
        if (estadisticas == null) { estadisticas = new DatosEstadisticasGuardadas(); creoAlgo = true; }
        if (partida == null) { partida = new DatosPartidaGuardada(); creoAlgo = true; }
        if (perfil == null) { perfil = new DatosPerfilGuardado(); creoAlgo = true; }

        return creoAlgo;
    }

    /// <summary>
    /// Busca el progreso guardado de un edificio por su ID.
    /// Devuelve null si ese edificio no tiene entrada en el guardado, lo que
    /// significa que debe empezar en cero.
    /// </summary>
    public DatosEdificioGuardado BuscarEdificio(int idEdificio)
    {
        if (edificios == null)
        {
            return null;
        }

        for (int i = 0; i < edificios.Count; i++)
        {
            if (edificios[i] != null && edificios[i].idEdificio == idEdificio)
            {
                return edificios[i];
            }
        }

        return null;
    }

    /// <summary>
    /// Busca el progreso guardado de una categoría de Infraestructura por su
    /// ID. Devuelve null si esa categoría no tiene entrada en el guardado,
    /// lo que significa que debe empezar en nivel 0.
    /// </summary>
    public DatosInfraestructuraGuardado BuscarInfraestructura(int idInfraestructura)
    {
        if (infraestructuras == null)
        {
            return null;
        }

        for (int i = 0; i < infraestructuras.Count; i++)
        {
            if (infraestructuras[i] != null && infraestructuras[i].idInfraestructura == idInfraestructura)
            {
                return infraestructuras[i];
            }
        }

        return null;
    }
}

/// <summary>
/// Estado guardado de la economía principal.
///
/// Los valores económicos se guardan como TEXTO, no como número, y eso es
/// deliberado: ver la explicación completa en ValorEconomico.
/// </summary>
[Serializable]
public class DatosEconomiaGuardada
{
    /// <summary>
    /// Agonía disponible actualmente, en formato de texto G17.
    /// </summary>
    public string agonia;

    /// <summary>
    /// Agonía histórica total generada, en formato de texto G17.
    /// Nunca disminuye al gastar.
    /// </summary>
    public string agoniaHistorica;

    /// <summary>
    /// Agonía generada sumando TODAS las vidas, en formato G17. No se
    /// reinicia al renacer: de ella se calculan las almas de prestigio.
    /// Presente desde la versión 4 (al migrar se iguala a agoniaHistorica).
    /// </summary>
    public string agoniaTodasLasVidas;
}

/// <summary>Par genérico "id + nivel" para guardar mejoras con niveles.</summary>
[Serializable]
public class DatosNivelGuardado
{
    public int id;
    public int nivel;
}

/// <summary>
/// Progreso de prestigio. Sobrevive a cada renacimiento.
/// Las almas se guardan como texto G17, igual que la Agonía.
/// </summary>
[Serializable]
public class DatosPrestigioGuardado
{
    /// <summary>Almas que el jugador puede gastar en mejoras permanentes.</summary>
    public string almasDisponibles;

    /// <summary>Almas obtenidas en total (nunca baja): de ellas sale el bono de producción.</summary>
    public string almasTotales;

    /// <summary>Número de veces que el jugador ha renacido.</summary>
    public int vecesPrestigio;

    /// <summary>Nivel comprado de cada mejora permanente de prestigio.</summary>
    public List<DatosNivelGuardado> mejoras;
}

/// <summary>Un aspecto del gacha que el jugador ya obtuvo, con sus copias acumuladas.</summary>
[Serializable]
public class DatosAspectoGuardado
{
    public int id;
    public int copias;
}

/// <summary>Progreso del gacha. Sobrevive a cada renacimiento.</summary>
[Serializable]
public class DatosGachaGuardado
{
    /// <summary>Óbolos disponibles (la moneda de las tiradas).</summary>
    public int obolos;

    public int tiradasTotales;

    /// <summary>Tiradas seguidas sin sacar Épico o superior (para la garantía).</summary>
    public int tiradasSinEpico;

    /// <summary>Tiradas seguidas sin sacar Legendario (para la garantía).</summary>
    public int tiradasSinLegendario;

    public List<DatosAspectoGuardado> aspectos;

    /// <summary>IDs de los aspectos equipados actualmente.</summary>
    public List<int> equipados;
}

/// <summary>Contadores históricos. Sobreviven a cada renacimiento.</summary>
/// <summary>
/// Estado de la partida del roguelite: reloj, Círculo, deuda y libro mayor.
/// Los edificios y la Agonía siguen en sus secciones de siempre.
/// </summary>
[Serializable]
public class DatosPartidaGuardada
{
    public bool terminada;
    public int causaFin;
    public double segundosTotales;
    public double segundosEnCiclo;
    public int ciclo = 1;
    public int circulo;
    public int ciclosEnCirculo;
    public string deuda;
    public string picoDeProduccion;
    public string tributoTotalPagado;
    public bool avisoDeQuiebra;
    public int legadoDelResultado;
    public bool legadoYaSumado;
    public double[] libroCicloActual;
    public double[] libroCicloAnterior;
    public double[] libroTotal;
}

/// <summary>Lo que sobrevive a todas las partidas.</summary>
[Serializable]
public class DatosPerfilGuardado
{
    public int legado;
    public int legadoHistorico;
    public int partidasTerminadas;
    public int bancarrotas;
    public int conquistas;
    public int mejorCirculo;
}

[Serializable]
public class DatosEstadisticasGuardadas
{
    public long clicsTotales;
    public string agoniaPorClics;
    public double segundosJugados;
    public int eventosClicados;
    public string mejorProduccionPorSegundo;
}

/// <summary>
/// Progreso guardado de UN edificio.
///
/// Contiene únicamente lo que el jugador ha hecho con ese edificio. Todo lo
/// demás (nombre, costo base, producción base, curva de costo) se sigue
/// leyendo del asset DatosEdificio correspondiente mediante el ID.
/// </summary>
[Serializable]
public class DatosEdificioGuardado
{
    /// <summary>
    /// ID estable del edificio, el mismo campo 'id' de su asset DatosEdificio.
    ///
    /// Es la única relación entre el guardado y la configuración de diseño.
    /// No se usa el índice de la lista ni el nombre, porque ambos pueden
    /// cambiar sin que cambie la identidad del edificio.
    /// </summary>
    public int idEdificio;

    /// <summary>
    /// Unidades compradas de este edificio.
    /// </summary>
    public int cantidad;

    /// <summary>
    /// Nivel actual de la línea de mejoras locales de producción.
    /// </summary>
    public int nivelMejoraProduccion;

    /// <summary>
    /// True cuando este edificio ya alcanzó permanentemente su requisito de
    /// Agonía. Es un dato de progreso, no un valor derivado: se guarda
    /// explícitamente porque, a partir de esta fase, el progreso hacia el
    /// desbloqueo se mide con la Agonía ACTUAL (que baja al gastar), y sin
    /// este campo un edificio ya desbloqueado parecería volver a ocultarse
    /// cada vez que el jugador comprara algo.
    ///
    /// Presente desde la versión 2 del formato de guardado. Los archivos de
    /// la versión 1 no lo tienen; MigradorGuardado lo rellena de forma segura
    /// a partir de la cantidad y el nivel de mejora guardados (ver
    /// MigradorGuardado.MigrarDeV1AV2).
    /// </summary>
    public bool desbloqueado;

    /// <summary>True si el jugador lo tiene suspendido: no produce y paga menos mantenimiento.</summary>
    public bool suspendido;
}

/// <summary>
/// Progreso guardado de UNA categoría de Infraestructura.
///
/// Contiene únicamente lo que el jugador ha comprado. El nombre, la métrica
/// que usa y sus fórmulas de requisito/costo siguen viniendo del asset
/// DatosInfraestructura correspondiente, relacionado mediante el ID.
///
/// Presente desde la versión 3 del formato de guardado.
/// </summary>
[Serializable]
public class DatosInfraestructuraGuardado
{
    /// <summary>
    /// ID estable de la categoría, el mismo campo 'id' de su asset
    /// DatosInfraestructura.
    /// </summary>
    public int idInfraestructura;

    /// <summary>
    /// Nivel actual comprado de esta categoría (0 = ninguno todavía).
    /// </summary>
    public int nivelActual;

    /// <summary>
    /// True cuando esta categoría ya alcanzó permanentemente el requisito de
    /// su primer nivel. Mismo motivo que Productor.desbloqueado: el
    /// requisito se mide con una métrica que puede bajar (Agonía actual,
    /// producción actual), así que hace falta recordar el desbloqueo por
    /// separado en vez de recalcularlo cada vez que se carga la partida.
    /// </summary>
    public bool desbloqueada;
}

/// <summary>
/// ValorEconomico
///
/// Convierte los valores económicos (double) a texto y de vuelta, para
/// guardarlos y cargarlos sin pérdida de precisión.
///
/// POR QUÉ SE GUARDAN COMO TEXTO Y NO COMO NÚMERO:
/// Un idle alcanza cifras muy por encima de lo que se puede escribir con
/// pocos dígitos significativos. El formato "G17" garantiza que un double se
/// pueda reconstruir EXACTAMENTE al leerlo, cosa que no está garantizada si
/// se delega el formateo del número al serializador. Guardarlo como texto en
/// G17 elimina por completo esa dependencia.
///
/// Se usa siempre CultureInfo.InvariantCulture: sin eso, un Windows
/// configurado en español escribiría "1,5" y otro en inglés lo leería como
/// "15", corrompiendo la partida al cambiar de equipo o de idioma.
///
/// IMPORTANTE: aquí se guarda el NÚMERO REAL, nunca el texto ya formateado
/// para la interfaz. "1.5K" es presentación; 1500 es el dato.
/// </summary>
public static class ValorEconomico
{
    /// <summary>
    /// Formato de guardado que permite reconstruir el double exactamente.
    /// </summary>
    private const string FORMATO = "G17";

    /// <summary>
    /// Convierte un valor económico a su representación de texto para guardar.
    ///
    /// Los valores no finitos (NaN, infinito) se guardan como "0": son
    /// siempre resultado de un error de cálculo, y persistirlos propagaría
    /// la corrupción a todas las partidas siguientes.
    /// </summary>
    public static string ATexto(double valor)
    {
        if (double.IsNaN(valor) || double.IsInfinity(valor))
        {
            return "0";
        }

        return valor.ToString(FORMATO, CultureInfo.InvariantCulture);
    }

    /// <summary>
    /// Reconstruye un valor económico desde su texto guardado.
    ///
    /// Si el texto falta, está vacío, no es un número o no es finito,
    /// devuelve el valor por defecto indicado en lugar de propagar basura.
    /// </summary>
    public static double DesdeTexto(string texto, double valorPorDefecto = 0d)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return valorPorDefecto;
        }

        if (!double.TryParse(texto, NumberStyles.Any, CultureInfo.InvariantCulture, out double valor))
        {
            return valorPorDefecto;
        }

        if (double.IsNaN(valor) || double.IsInfinity(valor))
        {
            return valorPorDefecto;
        }

        return valor;
    }

    /// <summary>
    /// Indica si un texto guardado representa un valor económico válido.
    /// Lo usa el validador para avisar de datos corruptos o editados a mano.
    /// </summary>
    public static bool EsTextoValido(string texto)
    {
        if (string.IsNullOrWhiteSpace(texto))
        {
            return false;
        }

        if (!double.TryParse(texto, NumberStyles.Any, CultureInfo.InvariantCulture, out double valor))
        {
            return false;
        }

        return !double.IsNaN(valor) && !double.IsInfinity(valor) && valor >= 0d;
    }
}
