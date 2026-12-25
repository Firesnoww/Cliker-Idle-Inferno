using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

/// <summary>
/// Pruebas PlayMode que arrancan la escena real del juego (Juego.unity) y la
/// juegan por código de principio a fin: clic, compras, mantenimiento,
/// Tributo, deuda, expansión, bancarrota, nueva administración y guardado.
///
/// No sustituyen a jugar, pero avisan enseguida si un cambio rompe el
/// cableado de la escena o deja un sistema sin funcionar.
///
/// IMPORTANTE: usan una carpeta de guardado temporal
/// (Gestor_Guardado.CarpetaDePruebas), así que NUNCA tocan la partida real.
///
/// De paso dejan capturas de cada pestaña en Logs/Capturas, útiles para ver
/// la interfaz sin abrir Unity.
/// </summary>
public class PruebasJuegoCompleto
{
    private const string RUTA_ESCENA = "Assets/Cliker/Escenas/Juego.unity";

    private string carpetaGuardado;
    private ContextoJuego contexto;

    [UnitySetUp]
    public IEnumerator Preparar()
    {
        carpetaGuardado = Path.Combine(Path.GetTempPath(), "cliker_playmode_" + Guid.NewGuid().ToString("N"));
        Gestor_Guardado.CarpetaDePruebas = carpetaGuardado;
        Loc.EstablecerIdioma("es");

        yield return CargarEscena();
    }

    [TearDown]
    public void Limpiar()
    {
        Gestor_Guardado.CarpetaDePruebas = null;

        if (Directory.Exists(carpetaGuardado))
        {
            Directory.Delete(carpetaGuardado, true);
        }
    }

    private IEnumerator CargarEscena()
    {
#if UNITY_EDITOR
        yield return UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(RUTA_ESCENA, new LoadSceneParameters(LoadSceneMode.Single));
#else
        yield return SceneManager.LoadSceneAsync(0, LoadSceneMode.Single);
#endif

        // Los edificios se generan en Start y el progreso offline espera unos
        // frames: se dejan pasar para empezar con todo ya inicializado.
        for (int i = 0; i < 6; i++)
        {
            yield return null;
        }

        contexto = UnityEngine.Object.FindFirstObjectByType<ContextoJuego>();
        Assert.IsNotNull(contexto, "La escena no tiene ContextoJuego");
    }

    private static IEnumerator Esperar(int frames)
    {
        for (int i = 0; i < frames; i++)
        {
            yield return null;
        }
    }

    private Productor ProductorPorOrden(int orden)
    {
        foreach (Productor productor in contexto.Economia.ProductoresRegistrados)
        {
            if (productor.OrdenProgresion == orden)
            {
                return productor;
            }
        }

        return null;
    }

    private Transform VentanaEmergente()
    {
        return UnityEngine.Object.FindFirstObjectByType<UI_Popup>().transform.Find("Ventana");
    }

    private static void PulsarAceptar(Transform ventana)
    {
        ventana.Find("Caja/Botones/Boton_Aceptar").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
    }

    [UnityTest]
    public IEnumerator EscenaCableada_TodosLosGestoresPresentes()
    {
        Assert.IsNotNull(contexto.Economia);
        Assert.IsNotNull(contexto.Guardado);
        Assert.IsNotNull(contexto.Mejoras);
        Assert.IsNotNull(contexto.Eventos);
        Assert.IsNotNull(contexto.Logros);
        Assert.IsNotNull(contexto.Estadisticas);
        Assert.IsNotNull(contexto.Offline);
        Assert.IsNotNull(contexto.Opciones);
        Assert.IsNotNull(contexto.Sonido);
        Assert.IsNotNull(contexto.Partida, "La escena debe tener la partida del roguelite");
        Assert.IsNotNull(contexto.Partida.Configuracion);

        Assert.AreEqual(21, contexto.Economia.ProductoresRegistrados.Count, "Deben generarse los 21 edificios");
        Assert.AreEqual(5, contexto.Economia.InfraestructurasRegistradas.Count, "Deben generarse las 5 categorías de Infraestructura");
        Assert.AreEqual(0d, contexto.Economia.Agonia, "Una partida nueva empieza sin Agonía");

        MotorPartida motor = contexto.Partida.Motor;
        Assert.AreEqual(EstadoPartida.EnCurso, motor.Estado);
        Assert.AreEqual(0, motor.Circulo, "Se empieza en el primer Círculo");
        Assert.AreEqual(1, motor.Ciclo);
        Assert.AreEqual(4, motor.CantidadDeCirculos);

        int ultimo = motor.CirculoActual.ultimoOrdenDeEdificio;
        Assert.IsFalse(ProductorPorOrden(ultimo).BloqueadoPorCirculo, "Los edificios del primer Círculo están disponibles");
        Assert.IsTrue(ProductorPorOrden(ultimo + 1).BloqueadoPorCirculo, "Los del Círculo siguiente no");

        yield return Capturar("01_inicio");
    }

    [UnityTest]
    public IEnumerator PartidaCompleta_DeClicABancarrotaYNuevaAdministracion()
    {
        Gestor_Economia economia = contexto.Economia;
        Gestor_Partida partida = contexto.Partida;
        MotorPartida motor = partida.Motor;
        ConfiguracionPartida configuracion = partida.Configuracion;

        // --- Clic ---
        for (int i = 0; i < 12; i++)
        {
            economia.HacerClickManual();
        }

        Assert.AreEqual(12d, economia.Agonia, 1e-9);
        Assert.AreEqual(12, contexto.Estadisticas.ClicsTotales);
        Assert.AreEqual(12d, motor.Libro.EnCicloActual(CategoriaFinanzas.Clic), 1e-9, "Los clics se anotan en el libro mayor");

        // A partir de aquí la prueba mueve el reloj a mano: se pausa para que
        // el tiempo real que tarda en ejecutarse no altere los resultados.
        partida.Pausada = true;

        // --- Primer edificio: produce al ritmo de la partida y cuesta mantenimiento ---
        yield return Esperar(2);
        Productor primero = ProductorPorOrden(1);
        Assert.IsTrue(primero.Desbloqueado, "El primer edificio debe desbloquearse al alcanzar su costo");
        Assert.IsTrue(economia.ComprarProductor(primero));
        yield return Esperar(3);

        Assert.AreEqual(configuracion.ritmoDeProduccion, economia.ProduccionTotalPorSegundo, 1e-6, "Una unidad del primer edificio produce el ritmo de la partida");
        Assert.AreEqual(configuracion.ritmoDeProduccion * configuracion.mantenimientoPrimerEdificio, partida.MantenimientoPorSegundo, 1e-6);
        Assert.Greater(motor.Libro.EnCicloActual(CategoriaFinanzas.Compras), 0d, "La compra se anota en el libro mayor");

        // --- Los edificios de otro Círculo no se pueden comprar, ni con Agonía de sobra ---
        economia.AgregarAgonia(1e8d);
        yield return Esperar(3);
        int ultimoDelCirculo = motor.CirculoActual.ultimoOrdenDeEdificio;
        Assert.IsFalse(economia.ComprarProductor(ProductorPorOrden(ultimoDelCirculo + 1)), "Un edificio de otro Círculo no se puede comprar");

        for (int orden = 1; orden <= ultimoDelCirculo; orden++)
        {
            Productor productor = ProductorPorOrden(orden);
            Assert.IsTrue(productor.Desbloqueado, "Con Agonía de sobra, el edificio " + orden + " debe estar desbloqueado");
            Assert.IsTrue(economia.ComprarProductor(productor, 12), "No se pudo comprar el lote del edificio " + orden);
        }

        Assert.GreaterOrEqual(economia.ObtenerCantidadTotalEdificios(), 60);
        yield return Capturar("02_edificios", 0);

        // --- Mejoras locales: suben la producción más que el mantenimiento ---
        yield return Esperar(2);
        double mantenimientoAntes = partida.MantenimientoPorSegundo;
        double produccionAntesDeMejoras = economia.ProduccionTotalPorSegundo;
        int mejorasLocales = 0;

        for (int orden = 1; orden <= ultimoDelCirculo; orden++)
        {
            while (economia.ComprarMejoraLocal(ProductorPorOrden(orden)))
            {
                mejorasLocales++;
            }
        }

        yield return Esperar(2);
        Assert.Greater(mejorasLocales, 0, "Con 12 unidades de cada edificio debe haber mejoras locales comprables");
        Assert.Greater(partida.MantenimientoPorSegundo, mantenimientoAntes, "Mejorar un edificio encarece su mantenimiento");
        Assert.Greater(economia.ProduccionTotalPorSegundo / produccionAntesDeMejoras, partida.MantenimientoPorSegundo / mantenimientoAntes, "Pero la producción sube más");

        // --- Suspender y vender ---
        Productor tercero = ProductorPorOrden(3);
        double produccionActiva = economia.ProduccionTotalPorSegundo;
        double mantenimientoActivo = partida.MantenimientoPorSegundo;

        partida.AlternarSuspension(tercero);
        yield return Esperar(2);
        Assert.IsTrue(tercero.Suspendido);
        Assert.Less(economia.ProduccionTotalPorSegundo, produccionActiva, "Un edificio suspendido no produce");
        Assert.Less(partida.MantenimientoPorSegundo, mantenimientoActivo, "Y paga menos mantenimiento");
        yield return Capturar("03_finanzas", 3);

        partida.AlternarSuspension(tercero);
        yield return Esperar(2);
        Assert.AreEqual(produccionActiva, economia.ProduccionTotalPorSegundo, produccionActiva * 1e-9);

        double agoniaAntesDeVender = economia.Agonia;
        double reembolso = partida.Vender(primero, 2);
        Assert.Greater(reembolso, 0d);
        Assert.AreEqual(11, primero.CantidadEdificios);
        Assert.AreEqual(agoniaAntesDeVender + reembolso, economia.Agonia, 1e-6);
        Assert.AreEqual(reembolso, motor.Libro.EnCicloActual(CategoriaFinanzas.VentaDeActivos), 1e-6);

        // --- Cierre de ciclo: mantenimiento continuo y Tributo ---
        yield return Esperar(2);
        double tributoEsperado = motor.TributoProximo;
        Assert.Greater(tributoEsperado, 0d);
        Assert.GreaterOrEqual(motor.ReservasProyectadasAlCierre, 0d, "Con tanta reserva, la proyección debe ser positiva");

        motor.Avanzar(motor.SegundosParaElCierre + 0.01d);

        Assert.AreEqual(2, motor.Ciclo);
        Assert.AreEqual(tributoEsperado, motor.Libro.EnCicloAnterior(CategoriaFinanzas.Tributo), tributoEsperado * 1e-6);
        Assert.Greater(motor.Libro.EnCicloAnterior(CategoriaFinanzas.Mantenimiento), 0d);
        Assert.IsFalse(motor.AvisoDeQuiebra);

        // --- Crédito ---
        double limite = motor.LimiteDeCredito;
        Assert.Greater(limite, 0d, "Con edificios hay crédito");
        double prestado = partida.PedirPrestamo(limite * 0.25d);
        Assert.AreEqual(limite * 0.25d, prestado, limite * 1e-9);
        Assert.AreEqual(prestado, motor.Deuda, prestado * 1e-9);
        Assert.Greater(partida.AmortizarTodo(), 0d);
        Assert.AreEqual(0d, motor.Deuda, 1e-6);

        // --- Mejoras generales e Infraestructura siguen funcionando ---
        yield return new WaitForSecondsRealtime(0.8f);
        int mejorasGenerales = 0;

        foreach (DefinicionMejora mejora in contexto.Mejoras.Catalogo)
        {
            if (contexto.Mejoras.Comprar(mejora))
            {
                mejorasGenerales++;
            }
        }

        Assert.Greater(mejorasGenerales, 0, "Debe haberse revelado y comprado alguna mejora general");
        yield return Capturar("04_mejoras", 1);

        // --- Expansión al segundo Círculo ---
        economia.AgregarAgonia(motor.CostoDeExpansion * 3d);
        Assert.IsTrue(motor.PuedeExpandir, "Con edificios y Agonía suficientes debe poder expandirse");
        Assert.IsTrue(partida.Expandir());
        yield return Esperar(3);

        Assert.AreEqual(1, motor.Circulo);
        Assert.IsFalse(ProductorPorOrden(ultimoDelCirculo + 1).BloqueadoPorCirculo, "La expansión abre los edificios del Círculo nuevo");
        Assert.IsTrue(economia.ComprarProductor(ProductorPorOrden(ultimoDelCirculo + 1)), "Y ya se pueden comprar");
        Assert.AreEqual(configuracion.circulos[1].tasaDeTributoInicial, motor.TasaDeTributo, 1e-9, "La tasa del Tributo vuelve a empezar");
        yield return Capturar("05_segundo_circulo", 0);

        // --- Idioma ---
        Loc.EstablecerIdioma("en");
        yield return Esperar(3);
        yield return Capturar("06_ingles", 3);
        Loc.EstablecerIdioma("es");

        // --- Camino a la bancarrota: sin edificios no hay crédito, y el Tributo no perdona ---
        foreach (Productor productor in economia.ProductoresRegistrados)
        {
            partida.Vender(productor, productor.CantidadEdificios);
        }

        economia.CobrarHasta(economia.Agonia, CategoriaFinanzas.OtrosGastos);
        yield return Esperar(2);
        Assert.AreEqual(0d, economia.Agonia, 1e-6);
        Assert.AreEqual(0d, motor.LimiteDeCredito, 1e-6);
        Assert.Less(motor.ReservasProyectadasAlCierre, 0d, "La proyección debe avisar de que no alcanzará");

        motor.Avanzar(motor.SegundosParaElCierre + 0.01d);
        yield return Esperar(2);

        Assert.IsTrue(motor.AvisoDeQuiebra, "El primer cierre con deuda por encima del límite solo avisa");
        Assert.AreEqual(EstadoPartida.EnCurso, motor.Estado);
        Assert.IsTrue(VentanaEmergente().gameObject.activeSelf, "El aviso de quiebra debe mostrarse");
        yield return Capturar("07_aviso_de_quiebra", 3);
        PulsarAceptar(VentanaEmergente());

        motor.Avanzar(motor.SegundosParaElCierre + 0.01d);
        yield return Esperar(3);

        Assert.IsTrue(partida.Terminada);
        Assert.AreEqual(CausaFin.Bancarrota, motor.Causa);
        Assert.AreEqual(2, motor.Resultado.circuloAlcanzado);
        Assert.Greater(motor.Resultado.legadoObtenido, 0, "Haber llegado al segundo Círculo da Legado");
        Assert.AreEqual(motor.Resultado.legadoObtenido, partida.Legado);
        Assert.IsTrue(VentanaEmergente().gameObject.activeSelf, "Debe mostrarse la pantalla de fin de partida");
        yield return Capturar("08_bancarrota");

        // Con la partida terminada no se puede seguir jugando.
        economia.HacerClickManual();
        Assert.AreEqual(0d, economia.Agonia, 1e-6, "Tras la bancarrota los clics no dan nada");
        economia.IngresarSinHistorico(1000d, CategoriaFinanzas.OtrosIngresos);
        Assert.IsFalse(economia.ComprarProductor(ProductorPorOrden(1)), "Ni se puede comprar");

        // --- Nueva administración ---
        int legado = partida.Legado;
        PulsarAceptar(VentanaEmergente());
        yield return Esperar(4);

        Assert.IsFalse(partida.Terminada);
        Assert.AreEqual(0, motor.Circulo);
        Assert.AreEqual(1, motor.Ciclo);
        Assert.AreEqual(0d, motor.Deuda);
        Assert.AreEqual(0d, economia.Agonia, 1e-6, "La administración nueva empieza sin Agonía");
        Assert.AreEqual(0, economia.ObtenerCantidadTotalEdificios());
        Assert.AreEqual(0, contexto.Mejoras.CantidadCompradas);
        Assert.AreEqual(legado, partida.Legado, "El Legado es lo que pasa de una administración a la siguiente");
        Assert.AreEqual(1, partida.PartidasTerminadas);
        Assert.IsTrue(ProductorPorOrden(ultimoDelCirculo + 1).BloqueadoPorCirculo, "Se vuelve a empezar en el primer Círculo");

        economia.HacerClickManual();
        Assert.AreEqual(1d, economia.Agonia, 1e-9, "Y se puede volver a jugar");

        yield return Capturar("09_nueva_administracion", 0);
        yield return Capturar("10_logros", 4);
        yield return Capturar("11_estadisticas", 5);
        yield return Capturar("12_opciones", 6);

        // --- Guardado ---
        Assert.IsTrue(contexto.Guardado.GuardarAhora(), "El guardado debe completarse");
        Assert.IsTrue(File.Exists(Path.Combine(carpetaGuardado, AlmacenGuardado.NOMBRE_PRINCIPAL)));
    }

    [UnityTest]
    public IEnumerator GuardarYRecargar_ConservaLaPartidaYElPerfil()
    {
        Gestor_Economia economia = contexto.Economia;
        Gestor_Partida partida = contexto.Partida;

        for (int i = 0; i < 7; i++)
        {
            economia.HacerClickManual();
        }

        partida.Pausada = true;
        economia.AgregarAgonia(1e8d);
        yield return Esperar(3);

        int ultimo = partida.Motor.CirculoActual.ultimoOrdenDeEdificio;

        for (int orden = 1; orden <= ultimo; orden++)
        {
            Assert.IsTrue(economia.ComprarProductor(ProductorPorOrden(orden), 10));
        }

        Assert.IsTrue(economia.ComprarMejoraLocal(ProductorPorOrden(1)));
        partida.AlternarSuspension(ProductorPorOrden(2));

        yield return new WaitForSecondsRealtime(0.8f);

        DefinicionMejora mejoraComprada = null;

        foreach (DefinicionMejora mejora in contexto.Mejoras.Catalogo)
        {
            if (contexto.Mejoras.Comprar(mejora))
            {
                mejoraComprada = mejora;
                break;
            }
        }

        Assert.IsNotNull(mejoraComprada, "Debe poder comprarse alguna mejora general");

        yield return Esperar(2);
        partida.Motor.Avanzar(partida.Motor.DuracionDelCiclo + 20d);
        Assert.IsTrue(partida.Expandir());
        double prestado = partida.PedirPrestamo(partida.Motor.LimiteDeCredito * 0.1d);
        Assert.Greater(prestado, 0d);

        contexto.Logros.Revisar();
        int logros = contexto.Logros.CantidadObtenidos;
        long clics = contexto.Estadisticas.ClicsTotales;
        int ciclo = partida.Motor.Ciclo;
        double segundosEnCiclo = partida.Motor.SegundosEnCiclo;
        double deuda = partida.Motor.Deuda;
        double pico = partida.Motor.PicoDeProduccion;
        double tributoPagado = partida.Motor.Libro.EnTotal(CategoriaFinanzas.Tributo);
        double agonia = economia.Agonia;

        Assert.IsTrue(contexto.Guardado.GuardarAhora());

        // --- Recarga: se vuelve a abrir la escena, que lee el archivo recién escrito ---
        yield return CargarEscena();
        economia = contexto.Economia;
        partida = contexto.Partida;
        partida.Pausada = true;

        Assert.AreEqual(10, ProductorPorOrden(1).CantidadEdificios);
        Assert.AreEqual(1, ProductorPorOrden(1).NivelMejoraLocal);
        Assert.IsTrue(ProductorPorOrden(2).Suspendido, "La suspensión se guarda");
        Assert.IsFalse(ProductorPorOrden(3).Suspendido);
        Assert.IsTrue(contexto.Mejoras.EstaComprada(mejoraComprada.id));
        Assert.AreEqual(logros, contexto.Logros.CantidadObtenidos);
        Assert.AreEqual(clics, contexto.Estadisticas.ClicsTotales);

        Assert.AreEqual(1, partida.Motor.Circulo, "El Círculo alcanzado se guarda");
        Assert.AreEqual(ciclo, partida.Motor.Ciclo);
        Assert.AreEqual(segundosEnCiclo, partida.Motor.SegundosEnCiclo, 1.5d, "El reloj de la partida sigue donde estaba");
        Assert.AreEqual(deuda, partida.Motor.Deuda, deuda * 0.01d);
        Assert.AreEqual(pico, partida.Motor.PicoDeProduccion, pico * 1e-6);
        Assert.AreEqual(tributoPagado, partida.Motor.Libro.EnTotal(CategoriaFinanzas.Tributo), tributoPagado * 1e-6);
        Assert.AreEqual(agonia, economia.Agonia, agonia * 0.01d);
        Assert.IsFalse(ProductorPorOrden(ultimo + 1).BloqueadoPorCirculo, "Tras recargar, los edificios del Círculo alcanzado siguen abiertos");
        Assert.Greater(economia.ProduccionTotalPorSegundo, 0d);
    }

    [UnityTest]
    public IEnumerator Interfaz_ElBotonDeClicYElAlmaErranteResponden()
    {
        // --- Botón de clic: se le envía una pulsación real de puntero ---
        UI_BotonClick botonClick = UnityEngine.Object.FindFirstObjectByType<UI_BotonClick>();
        Assert.IsNotNull(botonClick, "La escena no tiene el botón de clic");

        var pulsacion = new UnityEngine.EventSystems.PointerEventData(UnityEngine.EventSystems.EventSystem.current)
        {
            position = new Vector2(Screen.width * 0.15f, Screen.height * 0.6f)
        };

        UnityEngine.EventSystems.ExecuteEvents.Execute(botonClick.gameObject, pulsacion, UnityEngine.EventSystems.ExecuteEvents.pointerClickHandler);
        yield return null;

        Assert.AreEqual(1d, contexto.Economia.Agonia, 1e-9, "Pulsar el botón debe dar 1 de Agonía");
        Assert.IsNotNull(UnityEngine.Object.FindFirstObjectByType<UI_TextoFlotante>(), "Debe salir el número flotante del clic");

        // --- Alma errante: aparece, se pulsa su botón y entrega recompensa ---
        contexto.Eventos.Aparecer();
        yield return null;

        UI_EventoClicable alma = UnityEngine.Object.FindFirstObjectByType<UI_EventoClicable>();
        Assert.IsNotNull(alma, "El alma errante debe aparecer en pantalla");

        alma.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return null;
        yield return null;

        Assert.AreEqual(1, contexto.Estadisticas.EventosClicados, "Atrapar el alma debe contar como evento");
        Assert.IsNull(UnityEngine.Object.FindFirstObjectByType<UI_EventoClicable>(), "El alma debe desaparecer al atraparla");
    }

    [UnityTest]
    public IEnumerator Interfaz_AbdicarPideConfirmacionYLaPausaDetieneElTiempo()
    {
        Gestor_Partida partida = contexto.Partida;
        UI_PanelFinanzas panel = UnityEngine.Object.FindFirstObjectByType<UI_PanelFinanzas>(FindObjectsInactive.Include);
        UI_Partida resumen = UnityEngine.Object.FindFirstObjectByType<UI_Partida>();
        Assert.IsNotNull(panel, "La escena no tiene el panel de finanzas");
        Assert.IsNotNull(resumen, "La escena no tiene el resumen de la partida");

        // --- El tiempo de partida corre solo, y la pausa lo detiene ---
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.Greater(partida.Motor.SegundosTotales, 0.2d, "El reloj de la partida avanza al jugar");

        Transform botonPausa = UnityEngine.Object.FindFirstObjectByType<Canvas>().transform.Find("Columna_Izquierda/Panel_Oficina/Boton_Pausa");
        Assert.IsNotNull(botonPausa, "Falta el botón de pausa");
        botonPausa.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Assert.IsTrue(partida.Pausada);

        double congelado = partida.Motor.SegundosTotales;
        contexto.Economia.HacerClickManual();
        yield return new WaitForSecondsRealtime(0.5f);
        Assert.AreEqual(congelado, partida.Motor.SegundosTotales, 1e-9, "En pausa no pasa el tiempo de partida");
        Assert.AreEqual(0d, contexto.Economia.Agonia, 1e-9, "Ni cuentan los clics");

        botonPausa.GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        Assert.IsFalse(partida.Pausada);

        // --- Abdicar pide confirmación ---
        Transform ventana = VentanaEmergente();
        Assert.IsFalse(ventana.gameObject.activeSelf, "La ventana debe empezar oculta");

        UnityEngine.Object.FindFirstObjectByType<UI_Pestanas>().Mostrar(3);
        yield return new WaitForSecondsRealtime(0.4f);

        panel.transform.Find("Panel_Resumen/Boton_Abdicar").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return null;

        Assert.IsTrue(ventana.gameObject.activeSelf, "Abdicar debe pedir confirmación");
        Assert.IsFalse(partida.Terminada, "Sin confirmar no se abdica");
        yield return Capturar("13_confirmar_abdicar");

        PulsarAceptar(ventana);
        yield return Esperar(3);

        Assert.IsTrue(partida.Terminada);
        Assert.AreEqual(CausaFin.Abdicacion, partida.Motor.Causa);
        Assert.IsTrue(ventana.gameObject.activeSelf, "Tras abdicar se muestra el resultado de la administración");
        yield return Capturar("14_fin_por_abdicacion");
    }

    [UnityTest]
    public IEnumerator CerrarElJuegoDosHoras_CongelaLaPartida()
    {
        Gestor_Economia economia = contexto.Economia;

        economia.AgregarAgonia(1e6d);
        yield return Esperar(3);
        Assert.IsTrue(economia.ComprarProductor(ProductorPorOrden(1), 20));
        yield return Esperar(3);

        contexto.Partida.Pausada = true;
        Assert.IsTrue(contexto.Guardado.GuardarAhora());
        double segundosGuardados = contexto.Partida.Motor.SegundosTotales;

        // Se retrasa dos horas la fecha del archivo, como si el juego hubiera estado cerrado.
        var almacen = new AlmacenGuardado(carpetaGuardado);
        DatosGuardadoJuego datos = almacen.Leer(out ResultadoLectura resultado, out _);
        Assert.AreEqual(ResultadoLectura.Correcta, resultado);

        double agoniaGuardada = ValorEconomico.DesdeTexto(datos.economia.agonia);
        datos.fechaGuardadoUtc = DateTime.UtcNow.AddHours(-2).ToString("o", System.Globalization.CultureInfo.InvariantCulture);
        Assert.IsTrue(almacen.Escribir(datos, out string error), error);

        yield return CargarEscena();
        yield return Esperar(4);

        economia = contexto.Economia;
        double produccion = economia.ProduccionTotalPorSegundo;

        Assert.Greater(produccion, 0d);
        Assert.Less(economia.Agonia, agoniaGuardada + produccion * 10d, "Con el juego cerrado no se acumulan ingresos");
        Assert.Greater(economia.Agonia, agoniaGuardada - produccion * 10d, "Ni se cobran gastos");
        Assert.Less(contexto.Partida.Motor.SegundosTotales, segundosGuardados + 10d, "El reloj de la partida no avanza con el juego cerrado");
        Assert.AreEqual(1, contexto.Partida.Motor.Ciclo, "Ni se cierran ciclos ni se cobra Tributo");
        Assert.IsFalse(VentanaEmergente().gameObject.activeSelf, "No hay aviso de progreso mientras no estabas");
    }

    /// <summary>
    /// Guarda en Logs/Capturas una imagen 1920x1080 de la interfaz. Si se
    /// indica una pestaña, la abre antes.
    ///
    /// El Canvas es de tipo Overlay, que no se puede renderizar a una
    /// textura: durante la captura se pasa un momento a modo Cámara y luego
    /// se devuelve a como estaba. Si algo falla, la captura se omite sin
    /// hacer fallar la prueba: es una ayuda visual, no una comprobación.
    /// </summary>
    private IEnumerator Capturar(string nombre, int pestana = -1)
    {
        if (pestana >= 0)
        {
            UI_Pestanas pestanas = UnityEngine.Object.FindFirstObjectByType<UI_Pestanas>();

            if (pestanas != null)
            {
                pestanas.Mostrar(pestana);
            }
        }

        // Tiempo para que los paneles reconstruyan sus listas y refresquen sus textos.
        yield return new WaitForSecondsRealtime(0.35f);

        Canvas canvas = UnityEngine.Object.FindFirstObjectByType<Canvas>();
        Camera camara = Camera.main;

        if (canvas == null || camara == null)
        {
            yield break;
        }

        var textura = new RenderTexture(1920, 1080, 24);
        RenderMode modoPrevio = canvas.renderMode;

        canvas.renderMode = RenderMode.ScreenSpaceCamera;
        canvas.worldCamera = camara;
        canvas.planeDistance = 5f;
        camara.targetTexture = textura;

        yield return null;
        yield return null;

        try
        {
            Canvas.ForceUpdateCanvases();
            camara.Render();

            RenderTexture.active = textura;
            var imagen = new Texture2D(1920, 1080, TextureFormat.RGB24, false);
            imagen.ReadPixels(new Rect(0, 0, 1920, 1080), 0, 0);
            imagen.Apply();
            RenderTexture.active = null;

            string carpeta = Path.Combine(Directory.GetCurrentDirectory(), "Logs", "Capturas");
            Directory.CreateDirectory(carpeta);
            File.WriteAllBytes(Path.Combine(carpeta, nombre + ".png"), imagen.EncodeToPNG());

            UnityEngine.Object.Destroy(imagen);
        }
        catch (Exception excepcion)
        {
            Debug.LogWarning("No se pudo guardar la captura '" + nombre + "': " + excepcion.Message);
        }

        camara.targetTexture = null;
        canvas.renderMode = modoPrevio;
        textura.Release();

        yield return null;
    }
}
