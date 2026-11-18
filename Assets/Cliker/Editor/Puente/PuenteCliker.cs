using System;
using System.Collections.Generic;
using System.IO;
using System.Text;
using UnityEditor;
using UnityEditor.Compilation;
using UnityEditor.TestTools.TestRunner.Api;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// PuenteCliker
///
/// Herramienta de DESARROLLO (solo editor, no entra en la build): permite
/// manejar desde fuera el Unity que ya está abierto con este proyecto, sin
/// tocar el ratón. La usa Tools/puente.py.
///
/// Funciona con archivos en Library/PuenteCliker:
/// - orden.txt      : lo escribe la herramienta externa con la orden a ejecutar.
/// - resultado.txt  : lo escribe este puente cuando la orden termina.
/// - arranque.txt   : se reescribe cada vez que el editor recarga los scripts.
///
/// Órdenes: refrescar, construir, regenerar, guardar-generada, pruebas-edit,
/// pruebas-play, estado.
///
/// Nunca muestra ventanas ni guarda escenas por su cuenta: si la escena
/// abierta tiene cambios sin guardar, las órdenes que la sustituirían se
/// niegan a ejecutarse y lo dicen en el resultado.
/// </summary>
[InitializeOnLoad]
public static class PuenteCliker
{
    private static readonly string Carpeta = Path.Combine(Directory.GetCurrentDirectory(), "Library", "PuenteCliker");
    private static readonly string RutaOrden = Path.Combine(Carpeta, "orden.txt");
    private static readonly string RutaResultado = Path.Combine(Carpeta, "resultado.txt");
    private static readonly string RutaPendiente = Path.Combine(Carpeta, "refresco_pendiente.txt");
    private static readonly string RutaArranque = Path.Combine(Carpeta, "arranque.txt");

    private const double SEGUNDOS_ENTRE_REVISIONES = 0.4d;
    private const double SEGUNDOS_DE_GRACIA_TRAS_REFRESCAR = 4d;

    private static readonly List<string> erroresDeCompilacion = new List<string>();
    private static readonly List<string> erroresDeConsola = new List<string>();

    private static double siguienteRevision;
    private static bool esperandoRefresco;
    private static double limiteRefresco;

    static PuenteCliker()
    {
        Directory.CreateDirectory(Carpeta);

        CompilationPipeline.assemblyCompilationFinished += AlCompilarEnsamblado;
        EditorApplication.update += Actualizar;

        // Las retrollamadas de pruebas no sobreviven a una recarga de
        // scripts (y entrar en Play recarga): se registran en cada arranque.
        ScriptableObject.CreateInstance<TestRunnerApi>().RegisterCallbacks(new RetrollamadasDePruebas());

        File.WriteAllText(RutaArranque, DateTime.Now.ToString("o"));

        if (File.Exists(RutaPendiente))
        {
            File.Delete(RutaPendiente);
            EscribirResultado("OK: scripts recompilados y recargados.");
        }
    }

    private static void AlCompilarEnsamblado(string ensamblado, CompilerMessage[] mensajes)
    {
        foreach (CompilerMessage mensaje in mensajes)
        {
            if (mensaje.type == CompilerMessageType.Error)
            {
                erroresDeCompilacion.Add(mensaje.message);
            }
        }
    }

    private static void Actualizar()
    {
        if (EditorApplication.timeSinceStartup < siguienteRevision)
        {
            return;
        }

        siguienteRevision = EditorApplication.timeSinceStartup + SEGUNDOS_ENTRE_REVISIONES;

        if (esperandoRefresco)
        {
            RevisarRefresco();
            return;
        }

        if (!File.Exists(RutaOrden))
        {
            return;
        }

        string orden;

        try
        {
            orden = File.ReadAllText(RutaOrden).Trim();
            File.Delete(RutaOrden);
        }
        catch (IOException)
        {
            // El archivo todavía se está escribiendo: se reintenta en la siguiente revisión.
            return;
        }

        Ejecutar(orden);
    }

    /// <summary>
    /// Tras pedir un refresco hay tres finales posibles: los scripts
    /// recompilan y el editor recarga (lo anuncia el constructor estático),
    /// la compilación falla (no hay recarga, se informa aquí) o no había
    /// nada que compilar (se informa aquí al agotarse el margen).
    /// </summary>
    private static void RevisarRefresco()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            limiteRefresco = EditorApplication.timeSinceStartup + SEGUNDOS_DE_GRACIA_TRAS_REFRESCAR;
            return;
        }

        if (EditorUtility.scriptCompilationFailed)
        {
            TerminarRefresco("ERROR DE COMPILACION\n" + string.Join("\n", erroresDeCompilacion));
            return;
        }

        if (EditorApplication.timeSinceStartup > limiteRefresco)
        {
            TerminarRefresco("OK: no había scripts que recompilar.");
        }
    }

    private static void TerminarRefresco(string resultado)
    {
        esperandoRefresco = false;

        if (File.Exists(RutaPendiente))
        {
            File.Delete(RutaPendiente);
        }

        EscribirResultado(resultado);
    }

    private static void Ejecutar(string orden)
    {
        switch (orden)
        {
            case "estado":
                EscribirResultado(DescribirEstado());
                break;

            case "refrescar":
                File.WriteAllText(RutaPendiente, DateTime.Now.ToString("o"));
                erroresDeCompilacion.Clear();
                esperandoRefresco = true;
                limiteRefresco = EditorApplication.timeSinceStartup + SEGUNDOS_DE_GRACIA_TRAS_REFRESCAR;
                AssetDatabase.Refresh();
                break;

            case "guardar-generada":
                // Solo guarda si la escena abierta es la generada (Juego.unity).
                ConstructorCliker.GuardarEscenaGeneradaSiQuedoSucia();
                EscribirResultado("OK: " + DescribirEstado().Replace('\n', ' '));
                break;

            case "construir":
            case "regenerar":
                Construir(orden == "regenerar");
                break;

            case "pruebas-edit":
            case "pruebas-play":
                LanzarPruebas(orden == "pruebas-edit" ? TestMode.EditMode : TestMode.PlayMode);
                break;

            default:
                EscribirResultado("ORDEN DESCONOCIDA: " + orden);
                break;
        }
    }

    private static string DescribirEstado()
    {
        Scene escena = SceneManager.GetActiveScene();

        return "enPlay=" + EditorApplication.isPlaying +
               "\ncompilando=" + EditorApplication.isCompiling +
               "\ncompilacionFallida=" + EditorUtility.scriptCompilationFailed +
               "\nescena=" + escena.path +
               "\nescenaConCambios=" + HayEscenasConCambios();
    }

    private static bool HayEscenasConCambios()
    {
        for (int i = 0; i < SceneManager.sceneCount; i++)
        {
            if (SceneManager.GetSceneAt(i).isDirty)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>Devuelve el motivo por el que no se puede sustituir la escena abierta, o null si se puede.</summary>
    private static string MotivoDeBloqueo()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return "BLOQUEADO: el editor está en Play. Sal de Play y repite la orden.";
        }

        if (EditorApplication.isCompiling || EditorUtility.scriptCompilationFailed)
        {
            return "BLOQUEADO: los scripts están compilando o tienen errores. Usa la orden 'refrescar' para verlos.";
        }

        if (HayEscenasConCambios())
        {
            return "BLOQUEADO: la escena abierta tiene cambios sin guardar. Guárdala (o descártalos) en Unity y repite la orden.";
        }

        return null;
    }

    private static void Construir(bool regenerar)
    {
        string bloqueo = MotivoDeBloqueo();

        if (bloqueo != null)
        {
            EscribirResultado(bloqueo);
            return;
        }

        erroresDeConsola.Clear();
        Application.logMessageReceived += AnotarErrorDeConsola;

        try
        {
            if (regenerar)
            {
                ConstructorCliker.RegenerarDesdeLote();
            }
            else
            {
                ConstructorCliker.ConstruirDesdeLote();
            }

            EscribirResultado(erroresDeConsola.Count == 0
                ? "OK: construcción terminada sin errores."
                : "TERMINADO CON ERRORES EN CONSOLA\n" + string.Join("\n", erroresDeConsola));
        }
        catch (Exception excepcion)
        {
            EscribirResultado("EXCEPCION\n" + excepcion + "\n" + string.Join("\n", erroresDeConsola));
        }
        finally
        {
            Application.logMessageReceived -= AnotarErrorDeConsola;
        }
    }

    private static void AnotarErrorDeConsola(string mensaje, string pila, LogType tipo)
    {
        if (tipo == LogType.Error || tipo == LogType.Exception || tipo == LogType.Assert)
        {
            erroresDeConsola.Add(tipo + ": " + mensaje);
        }
    }

    private static void LanzarPruebas(TestMode modo)
    {
        string bloqueo = MotivoDeBloqueo();

        if (bloqueo != null)
        {
            EscribirResultado(bloqueo);
            return;
        }

        ScriptableObject.CreateInstance<TestRunnerApi>().Execute(new ExecutionSettings(new Filter { testMode = modo }));
    }

    private static void EscribirResultado(string texto)
    {
        Directory.CreateDirectory(Carpeta);
        File.WriteAllText(RutaResultado, texto, Encoding.UTF8);
    }

    /// <summary>Recibe el final de una tanda de pruebas y lo resume en resultado.txt.</summary>
    private class RetrollamadasDePruebas : ICallbacks
    {
        public void RunStarted(ITestAdaptor pruebas)
        {
        }

        public void TestStarted(ITestAdaptor prueba)
        {
        }

        public void TestFinished(ITestResultAdaptor resultado)
        {
        }

        public void RunFinished(ITestResultAdaptor resultado)
        {
            var texto = new StringBuilder();

            texto.Append("PRUEBAS: correctas=").Append(resultado.PassCount)
                 .Append(" fallidas=").Append(resultado.FailCount)
                 .Append(" omitidas=").Append(resultado.SkipCount)
                 .Append(" segundos=").Append(resultado.Duration.ToString("0.0")).Append('\n');

            AnotarFallos(resultado, texto);
            EscribirResultado(texto.ToString());
        }

        private static void AnotarFallos(ITestResultAdaptor resultado, StringBuilder texto)
        {
            if (resultado.HasChildren)
            {
                foreach (ITestResultAdaptor hijo in resultado.Children)
                {
                    AnotarFallos(hijo, texto);
                }

                return;
            }

            if (resultado.TestStatus == TestStatus.Failed)
            {
                texto.Append("FALLA ").Append(resultado.FullName).Append('\n');
                texto.Append("      ").Append((resultado.Message ?? string.Empty).Trim().Replace("\n", "\n      ")).Append('\n');
            }
        }
    }
}
