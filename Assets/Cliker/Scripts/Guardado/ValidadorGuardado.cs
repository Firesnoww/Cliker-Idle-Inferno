using System.Collections.Generic;

/// <summary>
/// ValidadorGuardado
///
/// Revisa y repara la estructura de un guardado recién leído, antes de que
/// llegue a los sistemas del juego.
///
/// Es una clase estática y sin estado: no lee archivos, no toca la escena y
/// no conoce ningún MonoBehaviour. Recibe datos, los corrige y devuelve la
/// lista de avisos. Eso la hace trivial de probar con pruebas EditMode.
///
/// PRINCIPIO DE REPARACIÓN:
/// Solo se corrige lo que tiene una respuesta inequívocamente segura (una
/// cantidad negativa solo puede querer decir cero). Nunca se inventa
/// progreso ni se elimina progreso legítimo por si acaso, y SIEMPRE se deja
/// un aviso: un guardado que se repara en silencio esconde el problema real.
///
/// La comprobación de que un ID de edificio existe realmente NO se hace
/// aquí, sino en Gestor_Economia, que es quien conoce los edificios cargados
/// en la escena. Este validador solo se ocupa de la coherencia interna de
/// los datos.
/// </summary>
public static class ValidadorGuardado
{
    /// <summary>
    /// Valida y repara los datos en el sitio.
    ///
    /// Devuelve false solo si los datos son irrecuperables (por ejemplo, si
    /// llegan nulos), en cuyo caso quien llama debe descartarlos y empezar
    /// partida nueva. Cualquier otro problema se corrige y se reporta.
    /// </summary>
    /// <param name="datos">Estructura a validar. Se modifica en el sitio.</param>
    /// <param name="nivelMaximoMejora">
    /// Número máximo de niveles de mejora local que admite la configuración
    /// actual. Los niveles guardados por encima de este valor se recortan.
    /// </param>
    /// <param name="avisos">Lista de problemas detectados y corregidos.</param>
    public static bool Validar(DatosGuardadoJuego datos, int nivelMaximoMejora, out List<string> avisos)
    {
        avisos = new List<string>();

        if (datos == null)
        {
            avisos.Add("Los datos de guardado llegaron nulos.");
            return false;
        }

        ValidarEconomia(datos, avisos);
        ValidarEdificios(datos, nivelMaximoMejora, avisos);
        ValidarInfraestructuras(datos, avisos);
        ValidarSistemasDeProgreso(datos, avisos);

        return true;
    }

    /// <summary>
    /// Revisa las secciones añadidas en la versión 4 (mejoras generales,
    /// prestigio, gacha, logros y estadísticas): que existan, que no tengan
    /// números negativos ni entradas repetidas.
    ///
    /// No comprueba que cada ID exista en los catálogos: eso lo hace cada
    /// gestor al restaurar, que es quien conoce su catálogo.
    /// </summary>
    private static void ValidarSistemasDeProgreso(DatosGuardadoJuego datos, List<string> avisos)
    {
        if (datos.AsegurarSecciones())
        {
            avisos.Add("Faltaban secciones de progreso (prestigio, gacha, logros o estadísticas). Se inicializaron vacías.");
        }

        if (!ValorEconomico.EsTextoValido(datos.economia.agoniaTodasLasVidas))
        {
            datos.economia.agoniaTodasLasVidas = datos.economia.agoniaHistorica;
        }
        else if (ValorEconomico.DesdeTexto(datos.economia.agoniaTodasLasVidas) < ValorEconomico.DesdeTexto(datos.economia.agoniaHistorica))
        {
            avisos.Add("La Agonía de todas las vidas era menor que la histórica de esta vida. Se igualó.");
            datos.economia.agoniaTodasLasVidas = datos.economia.agoniaHistorica;
        }

        QuitarRepetidos(datos.mejorasCompradas, "mejoras compradas", avisos);
        QuitarRepetidos(datos.logros, "logros", avisos);
        QuitarRepetidos(datos.gacha.equipados, "aspectos equipados", avisos);

        if (!ValorEconomico.EsTextoValido(datos.prestigio.almasTotales))
        {
            datos.prestigio.almasTotales = ValorEconomico.ATexto(0d);
        }

        if (!ValorEconomico.EsTextoValido(datos.prestigio.almasDisponibles))
        {
            datos.prestigio.almasDisponibles = ValorEconomico.ATexto(0d);
        }

        if (ValorEconomico.DesdeTexto(datos.prestigio.almasDisponibles) > ValorEconomico.DesdeTexto(datos.prestigio.almasTotales))
        {
            avisos.Add("Había más almas disponibles que almas totales obtenidas. Se recortaron.");
            datos.prestigio.almasDisponibles = datos.prestigio.almasTotales;
        }

        if (datos.prestigio.vecesPrestigio < 0) { datos.prestigio.vecesPrestigio = 0; }

        for (int i = datos.prestigio.mejoras.Count - 1; i >= 0; i--)
        {
            if (datos.prestigio.mejoras[i] == null || datos.prestigio.mejoras[i].nivel <= 0)
            {
                datos.prestigio.mejoras.RemoveAt(i);
            }
        }

        if (datos.gacha.obolos < 0)
        {
            avisos.Add("Los óbolos guardados eran negativos. Se pusieron a 0.");
            datos.gacha.obolos = 0;
        }

        if (datos.gacha.tiradasTotales < 0) { datos.gacha.tiradasTotales = 0; }
        if (datos.gacha.tiradasSinEpico < 0) { datos.gacha.tiradasSinEpico = 0; }
        if (datos.gacha.tiradasSinLegendario < 0) { datos.gacha.tiradasSinLegendario = 0; }

        var aspectosVistos = new HashSet<int>();

        for (int i = datos.gacha.aspectos.Count - 1; i >= 0; i--)
        {
            DatosAspectoGuardado aspecto = datos.gacha.aspectos[i];

            if (aspecto == null || aspecto.copias <= 0 || !aspectosVistos.Add(aspecto.id))
            {
                datos.gacha.aspectos.RemoveAt(i);
            }
        }

        // No se puede tener equipado un aspecto que no se posee.
        for (int i = datos.gacha.equipados.Count - 1; i >= 0; i--)
        {
            if (!aspectosVistos.Contains(datos.gacha.equipados[i]))
            {
                avisos.Add("Había equipado un aspecto que no se posee (ID " + datos.gacha.equipados[i] + "). Se desequipó.");
                datos.gacha.equipados.RemoveAt(i);
            }
        }

        if (datos.estadisticas.clicsTotales < 0) { datos.estadisticas.clicsTotales = 0; }
        if (datos.estadisticas.eventosClicados < 0) { datos.estadisticas.eventosClicados = 0; }

        if (double.IsNaN(datos.estadisticas.segundosJugados) || double.IsInfinity(datos.estadisticas.segundosJugados) || datos.estadisticas.segundosJugados < 0d)
        {
            datos.estadisticas.segundosJugados = 0d;
        }
    }

    /// <summary>Elimina IDs repetidos de una lista conservando la primera aparición.</summary>
    private static void QuitarRepetidos(List<int> lista, string nombre, List<string> avisos)
    {
        var vistos = new HashSet<int>();

        for (int i = 0; i < lista.Count; i++)
        {
            if (vistos.Add(lista[i]))
            {
                continue;
            }

            avisos.Add("Había un ID repetido en " + nombre + " (" + lista[i] + "). Se eliminó el duplicado.");
            lista.RemoveAt(i);
            i--;
        }
    }

    /// <summary>
    /// Revisa la sección de economía: que exista, que sus valores sean
    /// números finitos y no negativos, y que la Agonía histórica sea
    /// coherente con la actual.
    /// </summary>
    private static void ValidarEconomia(DatosGuardadoJuego datos, List<string> avisos)
    {
        if (datos.economia == null)
        {
            datos.economia = new DatosEconomiaGuardada();
            avisos.Add("Faltaba la sección de economía. Se inicializó en cero.");
        }

        if (!ValorEconomico.EsTextoValido(datos.economia.agonia))
        {
            avisos.Add("La Agonía guardada era inválida ('" + (datos.economia.agonia ?? "vacío") + "'). Se puso a 0.");
            datos.economia.agonia = ValorEconomico.ATexto(0d);
        }

        if (!ValorEconomico.EsTextoValido(datos.economia.agoniaHistorica))
        {
            avisos.Add("La Agonía histórica guardada era inválida ('" + (datos.economia.agoniaHistorica ?? "vacío") + "'). Se puso a 0.");
            datos.economia.agoniaHistorica = ValorEconomico.ATexto(0d);
        }

        double agonia = ValorEconomico.DesdeTexto(datos.economia.agonia);
        double historica = ValorEconomico.DesdeTexto(datos.economia.agoniaHistorica);

        // La histórica es acumulativa y nunca baja, así que no puede ser
        // menor que la disponible. Si lo es, el archivo fue editado a mano o
        // está corrupto. Importa porque el descubrimiento de edificios se
        // deriva de la histórica: dejarla incoherente produce tarjetas en
        // estados imposibles.
        if (historica < agonia)
        {
            avisos.Add("La Agonía histórica (" + historica + ") era menor que la disponible (" + agonia + "). Se ajustó al valor de la disponible.");
            datos.economia.agoniaHistorica = ValorEconomico.ATexto(agonia);
        }
    }

    /// <summary>
    /// Revisa la lista de edificios: que exista, que no tenga entradas nulas
    /// ni IDs repetidos, y que cantidades y niveles estén en rango.
    /// </summary>
    private static void ValidarEdificios(DatosGuardadoJuego datos, int nivelMaximoMejora, List<string> avisos)
    {
        if (datos.edificios == null)
        {
            datos.edificios = new List<DatosEdificioGuardado>();
            avisos.Add("Faltaba la lista de edificios. Se inicializó vacía.");
            return;
        }

        var idsVistos = new HashSet<int>();

        // Se recorre hacia atrás porque se eliminan elementos por el camino.
        for (int i = datos.edificios.Count - 1; i >= 0; i--)
        {
            DatosEdificioGuardado edificio = datos.edificios[i];

            if (edificio == null)
            {
                datos.edificios.RemoveAt(i);
                avisos.Add("Se encontró una entrada de edificio nula. Se eliminó.");
                continue;
            }

            if (edificio.cantidad < 0)
            {
                avisos.Add("El edificio con ID " + edificio.idEdificio + " tenía cantidad negativa (" + edificio.cantidad + "). Se puso a 0.");
                edificio.cantidad = 0;
            }

            if (edificio.nivelMejoraProduccion < 0)
            {
                avisos.Add("El edificio con ID " + edificio.idEdificio + " tenía nivel de mejora negativo (" + edificio.nivelMejoraProduccion + "). Se puso a 0.");
                edificio.nivelMejoraProduccion = 0;
            }

            if (nivelMaximoMejora >= 0 && edificio.nivelMejoraProduccion > nivelMaximoMejora)
            {
                avisos.Add("El edificio con ID " + edificio.idEdificio + " tenía nivel de mejora " + edificio.nivelMejoraProduccion +
                           ", por encima del máximo (" + nivelMaximoMejora + "). Se recortó al máximo.");
                edificio.nivelMejoraProduccion = nivelMaximoMejora;
            }

            // Poseer un edificio o una mejora implica haberlo desbloqueado.
            // Esto no debería ocurrir en un archivo escrito por el propio
            // juego, pero un archivo editado a mano podría dejarlos
            // inconsistentes, y de ahí saldría un edificio que el jugador ya
            // compró desapareciendo de la lista por falta de saldo actual.
            if (!edificio.desbloqueado && (edificio.cantidad > 0 || edificio.nivelMejoraProduccion > 0))
            {
                avisos.Add("El edificio con ID " + edificio.idEdificio + " tenía unidades o mejoras compradas pero no figuraba desbloqueado. Se corrigió a desbloqueado.");
                edificio.desbloqueado = true;
            }
        }

        // Los duplicados se resuelven en una segunda pasada hacia delante,
        // para conservar la PRIMERA aparición de cada ID y no la última.
        for (int i = 0; i < datos.edificios.Count; i++)
        {
            DatosEdificioGuardado edificio = datos.edificios[i];

            if (idsVistos.Add(edificio.idEdificio))
            {
                continue;
            }

            avisos.Add("Había varias entradas para el edificio con ID " + edificio.idEdificio + ". Se conservó la primera.");
            datos.edificios.RemoveAt(i);
            i--;
        }
    }

    /// <summary>
    /// Revisa la lista de Infraestructura: que exista, que no tenga entradas
    /// nulas ni IDs repetidos, y que el nivel no sea negativo.
    ///
    /// No recorta contra un máximo aquí: a diferencia de las mejoras locales
    /// (que comparten una sola tabla para los 21 edificios), cada categoría
    /// de Infraestructura puede tener su propia cantidad de niveles, y este
    /// validador no conoce esos assets. Ese recorte lo hace
    /// Infraestructura.RestaurarEstado(), que sí sabe cuál es su propio máximo.
    /// </summary>
    private static void ValidarInfraestructuras(DatosGuardadoJuego datos, List<string> avisos)
    {
        if (datos.infraestructuras == null)
        {
            datos.infraestructuras = new List<DatosInfraestructuraGuardado>();
            avisos.Add("Faltaba la lista de Infraestructura. Se inicializó vacía.");
            return;
        }

        var idsVistos = new HashSet<int>();

        for (int i = datos.infraestructuras.Count - 1; i >= 0; i--)
        {
            DatosInfraestructuraGuardado infraestructura = datos.infraestructuras[i];

            if (infraestructura == null)
            {
                datos.infraestructuras.RemoveAt(i);
                avisos.Add("Se encontró una entrada de Infraestructura nula. Se eliminó.");
                continue;
            }

            if (infraestructura.nivelActual < 0)
            {
                avisos.Add("La Infraestructura con ID " + infraestructura.idInfraestructura + " tenía nivel negativo (" + infraestructura.nivelActual + "). Se puso a 0.");
                infraestructura.nivelActual = 0;
            }

            if (!infraestructura.desbloqueada && infraestructura.nivelActual > 0)
            {
                avisos.Add("La Infraestructura con ID " + infraestructura.idInfraestructura + " tenía niveles comprados pero no figuraba desbloqueada. Se corrigió a desbloqueada.");
                infraestructura.desbloqueada = true;
            }
        }

        for (int i = 0; i < datos.infraestructuras.Count; i++)
        {
            DatosInfraestructuraGuardado infraestructura = datos.infraestructuras[i];

            if (idsVistos.Add(infraestructura.idInfraestructura))
            {
                continue;
            }

            avisos.Add("Había varias entradas para la Infraestructura con ID " + infraestructura.idInfraestructura + ". Se conservó la primera.");
            datos.infraestructuras.RemoveAt(i);
            i--;
        }
    }
}
