using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Resultado de un intento de lectura del guardado.
/// </summary>
public enum ResultadoLectura
{
    /// <summary>El archivo principal se leyó correctamente.</summary>
    Correcta,

    /// <summary>El principal falló, pero el respaldo sirvió. Hay que avisar.</summary>
    RecuperadaDeRespaldo,

    /// <summary>No hay ningún archivo de guardado todavía (partida nueva).</summary>
    NoExiste,

    /// <summary>Existen archivos pero ninguno se pudo leer. Hay que avisar fuerte.</summary>
    Corrupta
}

/// <summary>
/// AlmacenGuardado
///
/// Responsabilidad ÚNICA: leer y escribir el archivo de guardado en disco de
/// forma segura. No sabe nada del juego, ni de economía, ni de edificios.
///
/// Es una clase de C# normal, NO un MonoBehaviour: así se puede instanciar en
/// una prueba EditMode apuntando a una carpeta temporal, sin escena y sin
/// tocar la partida real del desarrollador.
///
/// La carpeta se recibe por constructor precisamente por eso. En el juego se
/// le pasa Application.persistentDataPath; en las pruebas, una carpeta
/// desechable.
///
/// GARANTÍA DE INTEGRIDAD:
/// Nunca existe un instante en el que el archivo principal y el respaldo
/// falten a la vez. La escritura pasa siempre por un archivo temporal que se
/// verifica antes de promoverse, y el reemplazo lo hace File.Replace, que en
/// una sola operación del sistema de archivos sustituye el principal y mueve
/// el anterior al respaldo.
/// </summary>
public class AlmacenGuardado
{
    /// <summary>Nombre del archivo principal de guardado.</summary>
    public const string NOMBRE_PRINCIPAL = "save.json";

    /// <summary>Nombre del archivo temporal usado durante la escritura.</summary>
    public const string NOMBRE_TEMPORAL = "save.tmp";

    /// <summary>Nombre del archivo de respaldo (la copia válida anterior).</summary>
    public const string NOMBRE_RESPALDO = "save.backup.json";

    /// <summary>
    /// Nombre al que se renombra un archivo principal ilegible, en lugar de
    /// borrarlo. Permite diagnosticar después qué ocurrió.
    /// </summary>
    public const string NOMBRE_CORRUPTO = "save.corrupt.json";

    /// <summary>Carpeta donde viven todos los archivos de guardado.</summary>
    public string Carpeta { get; }

    public string RutaPrincipal => Path.Combine(Carpeta, NOMBRE_PRINCIPAL);
    public string RutaTemporal => Path.Combine(Carpeta, NOMBRE_TEMPORAL);
    public string RutaRespaldo => Path.Combine(Carpeta, NOMBRE_RESPALDO);
    public string RutaCorrupto => Path.Combine(Carpeta, NOMBRE_CORRUPTO);

    /// <summary>
    /// Crea un almacén que trabaja sobre la carpeta indicada.
    /// La carpeta se crea si no existe.
    /// </summary>
    /// <param name="carpetaDestino">
    /// Carpeta de guardado. En el juego, Application.persistentDataPath.
    /// En pruebas, una carpeta temporal desechable.
    /// </param>
    public AlmacenGuardado(string carpetaDestino)
    {
        if (string.IsNullOrWhiteSpace(carpetaDestino))
        {
            throw new ArgumentException("AlmacenGuardado necesita una carpeta de destino válida.", nameof(carpetaDestino));
        }

        Carpeta = carpetaDestino;
    }

    /// <summary>
    /// Indica si ya existe algún archivo de guardado (principal o respaldo).
    /// Sirve para decidir si hay que intentar migrar desde PlayerPrefs.
    /// </summary>
    public bool ExisteAlgunGuardado()
    {
        return File.Exists(RutaPrincipal) || File.Exists(RutaRespaldo);
    }

    /// <summary>
    /// Escribe los datos en disco de forma segura.
    ///
    /// Secuencia:
    /// 1. Serializa a texto en memoria.
    /// 2. Escribe el archivo temporal.
    /// 3. Vuelve a leer el temporal y comprueba que se puede interpretar.
    ///    Este paso es el que impide promover un archivo truncado por un
    ///    disco lleno o una escritura interrumpida.
    /// 4. Reemplaza el principal por el temporal, moviendo el principal
    ///    anterior al respaldo en la misma operación.
    ///
    /// Devuelve true solo si el archivo quedó escrito y verificado.
    /// </summary>
    public bool Escribir(DatosGuardadoJuego datos, out string error)
    {
        error = null;

        if (datos == null)
        {
            error = "Se intentó guardar una estructura de datos nula.";
            return false;
        }

        try
        {
            if (!Directory.Exists(Carpeta))
            {
                Directory.CreateDirectory(Carpeta);
            }

            // 1. Serializar. prettyPrint = true para que el archivo se pueda
            //    leer y depurar a mano, que es una prioridad declarada.
            string json = JsonUtility.ToJson(datos, true);

            if (string.IsNullOrEmpty(json))
            {
                error = "La serialización devolvió un texto vacío.";
                return false;
            }

            // 2. Escribir el temporal.
            File.WriteAllText(RutaTemporal, json);

            // 3. Verificar releyendo el temporal antes de promoverlo.
            if (!VerificarArchivo(RutaTemporal, out string errorVerificacion))
            {
                error = "El archivo temporal no superó la verificación: " + errorVerificacion;
                return false;
            }

            // 4. Promover el temporal a principal.
            if (File.Exists(RutaPrincipal))
            {
                // File.Replace es atómico y además genera el respaldo en la
                // misma llamada, así que nunca faltan los dos archivos a la vez.
                File.Replace(RutaTemporal, RutaPrincipal, RutaRespaldo);
            }
            else
            {
                // Primer guardado: todavía no hay nada que respaldar.
                File.Move(RutaTemporal, RutaPrincipal);
            }

            return true;
        }
        catch (Exception excepcion)
        {
            error = excepcion.Message;

            // Si el temporal quedó a medias, se limpia para no confundir en
            // el siguiente arranque. Su fallo no debe romper el guardado.
            try
            {
                if (File.Exists(RutaTemporal))
                {
                    File.Delete(RutaTemporal);
                }
            }
            catch (Exception)
            {
                // Sin acción: no poder borrar un temporal no es un fallo grave.
            }

            return false;
        }
    }

    /// <summary>
    /// Lee el guardado del disco.
    ///
    /// Prueba primero el archivo principal. Si falla, aparta el archivo
    /// ilegible con el nombre de corrupto (no lo borra, para poder
    /// diagnosticarlo) e intenta el respaldo.
    ///
    /// Nunca sobrescribe nada durante la lectura.
    /// </summary>
    public DatosGuardadoJuego Leer(out ResultadoLectura resultado, out string aviso)
    {
        aviso = null;

        bool existePrincipal = File.Exists(RutaPrincipal);
        bool existeRespaldo = File.Exists(RutaRespaldo);

        if (!existePrincipal && !existeRespaldo)
        {
            resultado = ResultadoLectura.NoExiste;
            return null;
        }

        // Intento 1: archivo principal.
        if (existePrincipal)
        {
            DatosGuardadoJuego datos = IntentarLeerArchivo(RutaPrincipal, out string errorPrincipal);

            if (datos != null)
            {
                resultado = ResultadoLectura.Correcta;
                return datos;
            }

            aviso = "El guardado principal no se pudo leer (" + errorPrincipal + ").";
            ApartarArchivoCorrupto();
        }

        // Intento 2: respaldo.
        if (existeRespaldo)
        {
            DatosGuardadoJuego datos = IntentarLeerArchivo(RutaRespaldo, out string errorRespaldo);

            if (datos != null)
            {
                resultado = ResultadoLectura.RecuperadaDeRespaldo;
                aviso = (aviso ?? string.Empty) + " Se recuperó la partida desde el respaldo.";
                return datos;
            }

            aviso = (aviso ?? string.Empty) + " El respaldo tampoco se pudo leer (" + errorRespaldo + ").";
        }

        resultado = ResultadoLectura.Corrupta;
        return null;
    }

    /// <summary>
    /// Borra todos los archivos de guardado de esta carpeta.
    ///
    /// Lo usa BorrarPartida(). No toca PlayerPrefs ni la marca de migración:
    /// eso se gestiona fuera, porque borrar la marca haría que la próxima
    /// carga volviera a importar los PlayerPrefs antiguos y "resucitara" la
    /// partida recién borrada.
    /// </summary>
    public bool BorrarTodo(out string error)
    {
        error = null;

        try
        {
            BorrarSiExiste(RutaPrincipal);
            BorrarSiExiste(RutaTemporal);
            BorrarSiExiste(RutaRespaldo);
            BorrarSiExiste(RutaCorrupto);
            return true;
        }
        catch (Exception excepcion)
        {
            error = excepcion.Message;
            return false;
        }
    }

    /// <summary>
    /// Intenta leer e interpretar un archivo concreto.
    /// Devuelve null si no se puede usar, con el motivo en 'error'.
    /// </summary>
    private DatosGuardadoJuego IntentarLeerArchivo(string ruta, out string error)
    {
        error = null;

        try
        {
            string json = File.ReadAllText(ruta);

            if (string.IsNullOrWhiteSpace(json))
            {
                error = "el archivo está vacío";
                return null;
            }

            DatosGuardadoJuego datos = JsonUtility.FromJson<DatosGuardadoJuego>(json);

            if (datos == null)
            {
                error = "el contenido no se pudo interpretar como guardado";
                return null;
            }

            // Un archivo sin versión (o con versión 0) no es un guardado
            // válido de este juego: la versión 1 es la primera que existe.
            if (datos.version <= 0)
            {
                error = "falta el número de versión";
                return null;
            }

            return datos;
        }
        catch (Exception excepcion)
        {
            error = excepcion.Message;
            return null;
        }
    }

    /// <summary>
    /// Comprueba que un archivo recién escrito se puede volver a leer e
    /// interpretar. Se usa sobre el temporal antes de promoverlo.
    /// </summary>
    private bool VerificarArchivo(string ruta, out string error)
    {
        DatosGuardadoJuego datos = IntentarLeerArchivo(ruta, out error);
        return datos != null;
    }

    /// <summary>
    /// Mueve el archivo principal ilegible a un nombre aparte, en vez de
    /// borrarlo, para poder revisarlo después.
    /// </summary>
    private void ApartarArchivoCorrupto()
    {
        try
        {
            if (!File.Exists(RutaPrincipal))
            {
                return;
            }

            BorrarSiExiste(RutaCorrupto);
            File.Move(RutaPrincipal, RutaCorrupto);
        }
        catch (Exception)
        {
            // Sin acción: si no se puede apartar, la carga sigue intentando
            // el respaldo igualmente. No conviene abortar por esto.
        }
    }

    /// <summary>
    /// Borra un archivo solo si existe.
    /// </summary>
    private static void BorrarSiExiste(string ruta)
    {
        if (File.Exists(ruta))
        {
            File.Delete(ruta);
        }
    }
}
