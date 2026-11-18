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
/// juegan por código de principio a fin: clic, compras, mejoras,
/// infraestructura, eventos, logros, gacha, prestigio y guardado.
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

    [UnityTest]
    public IEnumerator EscenaCableada_TodosLosGestoresPresentes()
    {
        Assert.IsNotNull(contexto.Economia);
        Assert.IsNotNull(contexto.Guardado);
        Assert.IsNotNull(contexto.Mejoras);
        Assert.IsNotNull(contexto.Prestigio);
        Assert.IsNotNull(contexto.Gacha);
        Assert.IsNotNull(contexto.Eventos);
        Assert.IsNotNull(contexto.Logros);
        Assert.IsNotNull(contexto.Estadisticas);
        Assert.IsNotNull(contexto.Offline);
        Assert.IsNotNull(contexto.Opciones);
        Assert.IsNotNull(contexto.Sonido);

        Assert.AreEqual(21, contexto.Economia.ProductoresRegistrados.Count, "Deben generarse los 21 edificios");
        Assert.AreEqual(5, contexto.Economia.InfraestructurasRegistradas.Count, "Deben generarse las 5 categorías de Infraestructura");
        Assert.AreEqual(0d, contexto.Economia.Agonia, "Una partida nueva empieza sin Agonía");

        yield return Capturar("01_inicio");
    }

    [UnityTest]
    public IEnumerator PartidaCompleta_DeClicARenacer()
    {
        Gestor_Economia economia = contexto.Economia;

        // --- Clic ---
        for (int i = 0; i < 12; i++)
        {
            economia.HacerClickManual();
        }

        Assert.AreEqual(12d, economia.Agonia, 1e-9);
        Assert.AreEqual(12, contexto.Estadisticas.ClicsTotales);

        // --- Primer edificio ---
        yield return Esperar(2);
        Productor primero = ProductorPorOrden(1);
        Assert.IsTrue(primero.Desbloqueado, "El primer edificio debe desbloquearse al alcanzar su costo");
        Assert.IsTrue(economia.ComprarProductor(primero));
        Assert.AreEqual(1, primero.CantidadEdificios);

        yield return Esperar(3);
        Assert.Greater(economia.ProduccionTotalPorSegundo, 0d);

        // --- Compra en lote de los diez primeros edificios ---
        economia.AgregarAgonia(1e13d);
        yield return Esperar(3);

        for (int orden = 1; orden <= 10; orden++)
        {
            Productor productor = ProductorPorOrden(orden);
            Assert.IsTrue(productor.Desbloqueado, "Con Agonía de sobra, el edificio " + orden + " debe estar desbloqueado");
            Assert.IsTrue(economia.ComprarProductor(productor, 30), "No se pudo comprar el lote del edificio " + orden);
        }

        Assert.GreaterOrEqual(economia.ObtenerCantidadTotalEdificios(), 300);
        yield return Capturar("02_edificios");

        // --- Mejoras locales ---
        int mejorasLocales = 0;

        for (int orden = 1; orden <= 10; orden++)
        {
            Productor productor = ProductorPorOrden(orden);

            while (economia.ComprarMejoraLocal(productor))
            {
                mejorasLocales++;
            }
        }

        Assert.Greater(mejorasLocales, 0, "Con 30 unidades de cada edificio debe haber mejoras locales comprables");

        // --- Infraestructura ---
        yield return Esperar(3);
        double produccionAntes = economia.ProduccionTotalPorSegundo;
        int nivelesInfraestructura = 0;

        foreach (Infraestructura infraestructura in economia.InfraestructurasRegistradas)
        {
            while (economia.ComprarNivelInfraestructura(infraestructura))
            {
                nivelesInfraestructura++;
            }
        }

        Assert.Greater(nivelesInfraestructura, 0, "Debe poder comprarse algún nivel de Infraestructura");
        yield return Esperar(2);
        Assert.Greater(economia.ProduccionTotalPorSegundo, produccionAntes, "La Infraestructura debe subir la producción");

        // --- Mejoras generales ---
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
        Assert.Greater(economia.ObtenerAgoniaPorClick(), 1d, "Las mejoras de clic deben notarse");
        yield return Capturar("03_mejoras", 1);
        yield return Capturar("04_infraestructura", 2);

        // --- Evento: frenesí ---
        yield return Esperar(2);
        double produccionSinFrenesi = economia.ProduccionTotalPorSegundo;
        contexto.Eventos.AplicarEvento(TipoEvento.Frenesi);
        yield return Esperar(2);

        Assert.AreEqual(produccionSinFrenesi * 7d, economia.ProduccionTotalPorSegundo, produccionSinFrenesi * 0.01d, "El frenesí debe multiplicar la producción por 7");
        Assert.AreEqual(1, contexto.Eventos.Buffs.Count);
        Assert.AreEqual(1, contexto.Estadisticas.EventosClicados);

        contexto.Eventos.Aparecer();
        yield return Esperar(2);
        yield return Capturar("05_evento_y_frenesi", 0);

        // --- Logros y óbolos ---
        contexto.Logros.Revisar();
        Assert.Greater(contexto.Logros.CantidadObtenidos, 3, "A estas alturas debe haber varios logros");
        Assert.GreaterOrEqual(contexto.Gacha.Obolos, contexto.Logros.CantidadObtenidos, "Cada logro regala un óbolo");

        // --- Gacha ---
        contexto.Gacha.AgregarObolos(20);
        int obolosAntes = contexto.Gacha.Obolos;
        List<ResultadoTirada> resultados = contexto.Gacha.Tirar(10);

        Assert.AreEqual(10, resultados.Count);
        Assert.LessOrEqual(contexto.Gacha.Obolos, obolosAntes - 10 + 10);
        Assert.IsTrue(contexto.Gacha.Equipar(resultados[0].aspecto.id), "Debe poder equiparse un aspecto recién conseguido");
        Assert.AreEqual(1, contexto.Gacha.Equipados.Count);
        yield return Capturar("06_gacha", 3);

        // --- Prestigio ---
        economia.AgregarAgonia(1e14d);
        double ganables = contexto.Prestigio.ObtenerAlmasGanables();
        Assert.Greater(ganables, 0d, "Con tanta Agonía debe poder renacerse");
        yield return Capturar("07_prestigio_antes", 4);

        int aspectosAntes = contexto.Gacha.AspectosDistintos;
        int logrosAntes = contexto.Logros.CantidadObtenidos;

        Assert.IsTrue(contexto.Prestigio.Renacer());
        yield return Esperar(3);

        Assert.AreEqual(0d, economia.Agonia, 1e-6, "Renacer deja la Agonía a cero");
        Assert.AreEqual(0, economia.ObtenerCantidadTotalEdificios(), "Renacer quita los edificios");
        Assert.AreEqual(0, contexto.Mejoras.CantidadCompradas, "Renacer quita las mejoras generales");
        Assert.AreEqual(0, contexto.Eventos.Buffs.Count, "Renacer corta los efectos temporales");
        Assert.AreEqual(ganables, contexto.Prestigio.AlmasTotales, 1e-9);
        Assert.AreEqual(1, contexto.Prestigio.VecesPrestigio);
        Assert.AreEqual(aspectosAntes, contexto.Gacha.AspectosDistintos, "El gacha sobrevive al renacer");
        Assert.GreaterOrEqual(contexto.Logros.CantidadObtenidos, logrosAntes, "Los logros sobreviven al renacer");
        Assert.Greater(economia.AgoniaTodasLasVidas, 1e13d, "El total de todas las vidas no se reinicia");
        Assert.Greater(economia.Modificadores.Multiplicador(Estadistica.ProduccionGlobal), 1d, "Las almas bonifican la producción");

        // --- Mejora permanente de prestigio ---
        DefinicionMejoraPrestigio primeraMejora = contexto.Prestigio.Configuracion.mejoras[0];
        Assert.IsTrue(contexto.Prestigio.ComprarMejora(primeraMejora));
        Assert.AreEqual(1, contexto.Prestigio.ObtenerNivel(primeraMejora));

        yield return Capturar("08_prestigio_despues", 4);
        yield return Capturar("09_logros", 5);
        yield return Capturar("10_estadisticas", 6);
        yield return Capturar("11_opciones", 7);

        // --- Idioma ---
        Loc.EstablecerIdioma("en");
        yield return Esperar(3);
        yield return Capturar("12_ingles", 0);
        Loc.EstablecerIdioma("es");

        // --- Guardado ---
        Assert.IsTrue(contexto.Guardado.GuardarAhora(), "El guardado debe completarse");
        Assert.IsTrue(File.Exists(Path.Combine(carpetaGuardado, AlmacenGuardado.NOMBRE_PRINCIPAL)));
    }

    [UnityTest]
    public IEnumerator GuardarYRecargar_ConservaElProgresoDeTodosLosSistemas()
    {
        Gestor_Economia economia = contexto.Economia;

        economia.AgregarAgonia(5e9d);
        yield return Esperar(3);

        Productor primero = ProductorPorOrden(1);
        Productor tercero = ProductorPorOrden(3);
        Assert.IsTrue(economia.ComprarProductor(primero, 12));
        Assert.IsTrue(economia.ComprarProductor(tercero, 5));
        Assert.IsTrue(economia.ComprarMejoraLocal(primero));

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

        contexto.Logros.Revisar();
        contexto.Gacha.AgregarObolos(10);
        List<ResultadoTirada> resultados = contexto.Gacha.Tirar(5);
        int aspectoEquipado = resultados[0].aspecto.id;
        Assert.IsTrue(contexto.Gacha.Equipar(aspectoEquipado));

        for (int i = 0; i < 7; i++)
        {
            economia.HacerClickManual();
        }

        int logros = contexto.Logros.CantidadObtenidos;
        int obolos = contexto.Gacha.Obolos;
        int aspectos = contexto.Gacha.AspectosDistintos;
        long clics = contexto.Estadisticas.ClicsTotales;

        Assert.IsTrue(contexto.Guardado.GuardarAhora());

        // --- Recarga: se vuelve a abrir la escena, que lee el archivo recién escrito ---
        yield return CargarEscena();
        economia = contexto.Economia;

        Assert.AreEqual(12, ProductorPorOrden(1).CantidadEdificios);
        Assert.AreEqual(1, ProductorPorOrden(1).NivelMejoraLocal);
        Assert.AreEqual(5, ProductorPorOrden(3).CantidadEdificios);
        Assert.IsTrue(contexto.Mejoras.EstaComprada(mejoraComprada.id));
        Assert.AreEqual(logros, contexto.Logros.CantidadObtenidos);
        Assert.AreEqual(obolos, contexto.Gacha.Obolos);
        Assert.AreEqual(aspectos, contexto.Gacha.AspectosDistintos);
        Assert.IsTrue(contexto.Gacha.EstaEquipado(aspectoEquipado));
        Assert.AreEqual(clics, contexto.Estadisticas.ClicsTotales);
        Assert.Greater(economia.Agonia, 0d);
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
    public IEnumerator Interfaz_RenacerPideConfirmacion()
    {
        contexto.Economia.AgregarAgonia(1e12d);
        Assert.IsTrue(contexto.Prestigio.PuedeRenacer());

        UI_PanelPrestigio panel = UnityEngine.Object.FindFirstObjectByType<UI_PanelPrestigio>(FindObjectsInactive.Include);
        UI_Popup popup = UnityEngine.Object.FindFirstObjectByType<UI_Popup>();
        Assert.IsNotNull(panel, "La escena no tiene el panel de prestigio");
        Assert.IsNotNull(popup, "La escena no tiene la ventana emergente");

        Transform ventana = popup.transform.Find("Ventana");
        Assert.IsFalse(ventana.gameObject.activeSelf, "La ventana debe empezar oculta");

        UnityEngine.Object.FindFirstObjectByType<UI_Pestanas>().Mostrar(4);
        yield return new WaitForSecondsRealtime(0.4f);

        panel.transform.Find("Panel_Resumen/Boton_Renacer").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return null;

        Assert.IsTrue(ventana.gameObject.activeSelf, "Renacer debe pedir confirmación");
        Assert.AreEqual(0, contexto.Prestigio.VecesPrestigio, "Sin confirmar no se renace");
        yield return Capturar("13_confirmar_renacer");

        ventana.Find("Caja/Botones/Boton_Aceptar").GetComponent<UnityEngine.UI.Button>().onClick.Invoke();
        yield return null;

        Assert.IsFalse(ventana.gameObject.activeSelf, "La ventana se cierra al aceptar");
        Assert.AreEqual(1, contexto.Prestigio.VecesPrestigio);
        Assert.Greater(contexto.Prestigio.AlmasTotales, 0d);
    }

    [UnityTest]
    public IEnumerator VolverTrasDosHoras_EntregaProduccionConElJuegoCerrado()
    {
        Gestor_Economia economia = contexto.Economia;

        economia.AgregarAgonia(1e6d);
        yield return Esperar(3);
        Assert.IsTrue(economia.ComprarProductor(ProductorPorOrden(1), 20));
        yield return Esperar(3);

        Assert.IsTrue(contexto.Guardado.GuardarAhora());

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
        double esperado = economia.ProduccionTotalPorSegundo * 7200d * contexto.Offline.Eficiencia;

        Assert.Greater(esperado, 0d);
        Assert.GreaterOrEqual(economia.Agonia, agoniaGuardada + esperado * 0.99d, "Deben entregarse dos horas de producción con la eficiencia offline");
        Assert.Less(economia.Agonia, agoniaGuardada + esperado * 1.05d, "No debe entregarse más de lo que corresponde");

        Transform ventana = UnityEngine.Object.FindFirstObjectByType<UI_Popup>().transform.Find("Ventana");
        Assert.IsTrue(ventana.gameObject.activeSelf, "Debe mostrarse el aviso de 'Mientras no estabas...'");
        yield return Capturar("14_mientras_no_estabas");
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
