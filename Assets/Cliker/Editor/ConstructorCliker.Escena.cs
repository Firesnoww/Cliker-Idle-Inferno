using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Parte del constructor que monta la ESCENA de juego (Juego.unity): los
/// gestores, el Canvas con toda la interfaz base y el cableado entre ambos.
///
/// Distribución (referencia 1920x1080, se adapta a cualquier resolución):
/// - Columna izquierda: arriba el botón de clic con la Agonía; abajo la
///   "Oficina" con almas, óbolos y los accesos a Renacer, Logros,
///   Estadísticas y Opciones.
/// - Columna derecha: la botonera (Edificios, Mejoras, Infraestructura,
///   Gacha y el selector x1/x10/x100/Máx) y, debajo, la zona de la pestaña
///   abierta.
/// - Por encima de todo: almas errantes, avisos y la ventana emergente.
/// </summary>
public static partial class ConstructorCliker
{
    private static void ConstruirEscena(bool pisar)
    {
        if (!pisar && AssetDatabase.LoadAssetAtPath<SceneAsset>(RUTA_ESCENA) != null)
        {
            Debug.Log("ConstructorCliker: la escena " + RUTA_ESCENA + " ya existe y no se toca.");
            return;
        }

        if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo())
        {
            return;
        }

        AsegurarCarpeta(CARPETA_ESCENAS);

        Scene escena = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        CrearCamaraYEventos();

        // ---------------------------------------------------------------- Gestores
        var sistemas = new GameObject("Sistemas");
        var contexto = sistemas.AddComponent<ContextoJuego>();

        Gestor_Economia economia = Gestor<Gestor_Economia>(sistemas.transform, "GestorEconomia");
        Gestor_Guardado guardado = Gestor<Gestor_Guardado>(sistemas.transform, "GestorGuardado");
        Gestor_Opciones opciones = Gestor<Gestor_Opciones>(sistemas.transform, "GestorOpciones");
        Gestor_Audio sonido = Gestor<Gestor_Audio>(sistemas.transform, "GestorAudio");
        Gestor_Mejoras mejoras = Gestor<Gestor_Mejoras>(sistemas.transform, "GestorMejoras");
        Gestor_Prestigio prestigio = Gestor<Gestor_Prestigio>(sistemas.transform, "GestorPrestigio");
        Gestor_Gacha gacha = Gestor<Gestor_Gacha>(sistemas.transform, "GestorGacha");
        Gestor_Eventos eventos = Gestor<Gestor_Eventos>(sistemas.transform, "GestorEventos");
        Gestor_Logros logros = Gestor<Gestor_Logros>(sistemas.transform, "GestorLogros");
        Gestor_Estadisticas estadisticas = Gestor<Gestor_Estadisticas>(sistemas.transform, "GestorEstadisticas");
        Gestor_Offline offline = Gestor<Gestor_Offline>(sistemas.transform, "GestorOffline");
        Gestor_Feedback feedback = Gestor<Gestor_Feedback>(sistemas.transform, "GestorFeedback");
        Gestor_Partida partida = Gestor<Gestor_Partida>(sistemas.transform, "GestorPartida");

        GeneradorEdificios generadorEdificios = Gestor<GeneradorEdificios>(sistemas.transform, "GeneradorEdificios");
        GeneradorInfraestructura generadorInfraestructura = Gestor<GeneradorInfraestructura>(sistemas.transform, "GeneradorInfraestructura");
        UI_PanelMejorasProduccion panelMejorasProduccion = Gestor<UI_PanelMejorasProduccion>(sistemas.transform, "ListaMejorasDeEdificio");
        UI_ZonaMejorasObtenidas zonaObtenidas = Gestor<UI_ZonaMejorasObtenidas>(sistemas.transform, "ListaMejorasObtenidas");

        // ---------------------------------------------------------------- Canvas
        var objetoCanvas = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster)) { layer = CAPA_UI };
        var canvas = objetoCanvas.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;

        var escalador = objetoCanvas.GetComponent<CanvasScaler>();
        escalador.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        escalador.referenceResolution = new Vector2(1920f, 1080f);
        escalador.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        escalador.matchWidthOrHeight = 0.5f;

        Transform raiz = objetoCanvas.transform;

        Imagen(Estirar(Nodo("Fondo", raiz)), FONDO, false);

        // ---------------------------------------------------------------- Columna izquierda
        RectTransform columnaIzquierda = Estirar(Nodo("Columna_Izquierda", raiz), 0f, 0f, 0.30f, 1f, 12f, 12f, 6f, 12f);

        RectTransform panelClick = Estirar(Nodo("Panel_Click", columnaIzquierda), 0f, 0.38f, 1f, 1f, 0f, 6f, 0f, 0f);
        Imagen(panelClick, PANEL, false);

        TextMeshProUGUI textoAgonia = Texto("Texto_Agonia", panelClick, "0", 76f, TextAlignmentOptions.Center, DESTACADO);
        FranjaSuperior(textoAgonia.rectTransform, 18f, 92f, 10f, 10f);
        textoAgonia.fontStyle = FontStyles.Bold;

        TextMeshProUGUI textoProduccion = Texto("Texto_Produccion", panelClick, "0/s", 34f);
        FranjaSuperior(textoProduccion.rectTransform, 112f, 46f, 10f, 10f);

        TextMeshProUGUI textoPorClic = Texto("Texto_PorClic", panelClick, "1 por clic", 24f, TextAlignmentOptions.Center, TEXTO_TENUE);
        FranjaSuperior(textoPorClic.rectTransform, 160f, 34f, 10f, 10f);

        RectTransform botonClick = Fijar(Nodo("Boton_Click", panelClick), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -50f), new Vector2(340f, 340f));
        Imagen(botonClick, ACENTO, true, spriteCirculo);
        Texto("Texto", botonClick, null, 52f, TextAlignmentOptions.Center, TEXTO, "titulo.click").fontStyle = FontStyles.Bold;
        var scriptClick = botonClick.gameObject.AddComponent<UI_BotonClick>();

        TextMeshProUGUI textoBuffs = Texto("Texto_Buffs", panelClick, string.Empty, 22f, TextAlignmentOptions.Center, DESTACADO);
        FranjaInferior(textoBuffs.rectTransform, 10f, 70f, 10f, 10f);

        RectTransform capaFlotantes = Estirar(Nodo("Capa_Flotantes", panelClick));

        RectTransform panelOficina = Estirar(Nodo("Panel_Oficina", columnaIzquierda), 0f, 0f, 1f, 0.38f, 0f, 0f, 0f, 6f);
        Imagen(panelOficina, PANEL, false);

        TextMeshProUGUI tituloOficina = Texto("Titulo", panelOficina, null, 28f, TextAlignmentOptions.Center, TEXTO, "titulo.oficina");
        FranjaSuperior(tituloOficina.rectTransform, 8f, 40f);
        tituloOficina.fontStyle = FontStyles.Bold;

        // Resumen de la partida, siempre a la vista: Círculo y ciclo, Tributo y neto.
        TextMeshProUGUI textoCirculo = Texto("Texto_Circulo", panelOficina, "Círculo 1", 22f, TextAlignmentOptions.Left);
        FranjaSuperior(textoCirculo.rectTransform, 52f, 32f, 24f, 24f);

        TextMeshProUGUI textoTributo = Texto("Texto_Tributo", panelOficina, "Tributo próximo: 0", 22f, TextAlignmentOptions.Left, DESTACADO);
        FranjaSuperior(textoTributo.rectTransform, 86f, 32f, 24f, 24f);

        TextMeshProUGUI textoNeto = Texto("Texto_Neto", panelOficina, "Neto: +0/s", 22f, TextAlignmentOptions.Left);
        FranjaSuperior(textoNeto.rectTransform, 120f, 32f, 24f, 24f);

        Button botonPausa = BotonDeOficina(panelOficina, "Boton_Pausa", "partida.pausar", 0, 1);
        Button botonLogros = BotonDeOficina(panelOficina, "Boton_Logros", "pestana.logros", 1, 1);
        Button botonEstadisticas = BotonDeOficina(panelOficina, "Boton_Estadisticas", "pestana.estadisticas", 0, 0);
        Button botonOpciones = BotonDeOficina(panelOficina, "Boton_Opciones", "pestana.opciones", 1, 0);

        // ---------------------------------------------------------------- Columna derecha
        RectTransform columnaDerecha = Estirar(Nodo("Columna_Derecha", raiz), 0.30f, 0f, 1f, 1f, 6f, 12f, 12f, 12f);

        RectTransform botonera = FranjaSuperior(Nodo("Botonera", columnaDerecha), 0f, 84f);
        Imagen(botonera, PANEL, false);

        Button botonEdificios = BotonDePestana(botonera, "Boton_Edificios", "pestana.edificios", 0);
        Button botonMejoras = BotonDePestana(botonera, "Boton_Mejoras", "pestana.mejoras", 1);
        Button botonInfraestructura = BotonDePestana(botonera, "Boton_Infraestructura", "pestana.infraestructura", 2);
        Button botonFinanzas = BotonDePestana(botonera, "Boton_Finanzas", "pestana.finanzas", 3);

        var botonesCantidad = new List<Object>();
        string[] etiquetasCantidad = { "x1", "x10", "x100", null };

        for (int i = 0; i < etiquetasCantidad.Length; i++)
        {
            Button boton = Boton("Boton_Cantidad_" + i, botonera, etiquetasCantidad[i] == null ? "ui.max" : null, 24f, BOTON, etiquetasCantidad[i]);
            Fijar((RectTransform)boton.transform, new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-10f - (3 - i) * 94f, 0f), new Vector2(88f, 56f));
            botonesCantidad.Add(boton);
        }

        RectTransform zonas = Estirar(Nodo("Zonas", columnaDerecha), 0f, 0f, 1f, 1f, 0f, 0f, 0f, 90f);

        // Zona: Edificios
        RectTransform zonaEdificios = Zona(zonas, "Zona_Edificios");
        RectTransform contenedorEdificios = ListaConScroll("Lista", zonaEdificios);
        ApilarEnVertical(contenedorEdificios);

        // Zona: Mejoras (tres columnas)
        RectTransform zonaMejoras = Zona(zonas, "Zona_Mejoras");
        RectTransform contenedorMejorasEdificio = ListaConScroll("Lista", Columna(zonaMejoras, "Columna_MejorasDeEdificio", 0f, 0.345f, "titulo.mejoras_edificio"));
        ApilarEnVertical(contenedorMejorasEdificio);
        RectTransform contenedorMejorasGenerales = ListaConScroll("Lista", Columna(zonaMejoras, "Columna_MejorasGenerales", 0.345f, 0.69f, "titulo.mejoras_generales"));
        ApilarEnVertical(contenedorMejorasGenerales);
        RectTransform contenedorObtenidas = ListaConScroll("Lista", Columna(zonaMejoras, "Columna_Obtenidas", 0.69f, 1f, "titulo.mejoras_obtenidas"));
        ColocarEnRejilla(contenedorObtenidas, new Vector2(88f, 88f), 6f, 8);
        var panelMejorasGenerales = zonaMejoras.gameObject.AddComponent<UI_PanelMejorasGenerales>();

        // Zona: Infraestructura
        RectTransform zonaInfraestructura = Zona(zonas, "Zona_Infraestructura");
        RectTransform contenedorInfraestructura = ListaConScroll("Lista", zonaInfraestructura);
        ApilarEnVertical(contenedorInfraestructura);

        // Zona: Finanzas
        RectTransform zonaFinanzas = Zona(zonas, "Zona_Finanzas");
        RectTransform panelResumenFinanzas = Estirar(Nodo("Panel_Resumen", zonaFinanzas), 0f, 0f, 0.42f, 1f, 10f, 10f, 5f, 10f);
        Imagen(panelResumenFinanzas, PANEL_CLARO, false);
        TextMeshProUGUI resumenFinanzas = Texto("Texto_Resumen", panelResumenFinanzas, string.Empty, 21f, TextAlignmentOptions.TopLeft);
        Estirar(resumenFinanzas.rectTransform, 0f, 0.40f, 1f, 1f, 18f, 0f, 18f, 14f);
        resumenFinanzas.overflowMode = TextOverflowModes.Truncate;
        TextMeshProUGUI ultimoCicloFinanzas = Texto("Texto_UltimoCiclo", panelResumenFinanzas, string.Empty, 17f, TextAlignmentOptions.TopLeft, TEXTO_TENUE);
        Estirar(ultimoCicloFinanzas.rectTransform, 0f, 0f, 1f, 0.40f, 18f, 150f, 18f, 0f);
        ultimoCicloFinanzas.overflowMode = TextOverflowModes.Truncate;

        Button botonPrestamo = Boton("Boton_Prestamo", panelResumenFinanzas, null, 18f, BOTON, "Pedir préstamo");
        Fijar((RectTransform)botonPrestamo.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 78f), new Vector2(248f, 58f));
        Button botonAmortizar = Boton("Boton_PagarDeuda", panelResumenFinanzas, "finanzas.amortizar", 18f, BOTON);
        Fijar((RectTransform)botonAmortizar.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 78f), new Vector2(248f, 58f));
        Button botonExpandir = Boton("Boton_Expandir", panelResumenFinanzas, null, 17f, ACENTO, "Expandir");
        Fijar((RectTransform)botonExpandir.transform, new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(12f, 12f), new Vector2(346f, 58f));
        Button botonAbdicar = Boton("Boton_Abdicar", panelResumenFinanzas, "finanzas.abdicar", 18f, PELIGRO);
        Fijar((RectTransform)botonAbdicar.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-12f, 12f), new Vector2(150f, 58f));

        RectTransform columnaActivos = Estirar(Nodo("Panel_Activos", zonaFinanzas), 0.42f, 0f, 1f, 1f, 5f, 10f, 10f, 10f);
        RectTransform contenedorActivos = ListaConScroll("Lista", CuerpoConTitulo(columnaActivos, "titulo.activos"));
        ApilarEnVertical(contenedorActivos);
        var panelFinanzas = zonaFinanzas.gameObject.AddComponent<UI_PanelFinanzas>();

        // Zona: Logros
        RectTransform zonaLogros = Zona(zonas, "Zona_Logros");
        TextMeshProUGUI resumenLogros = Texto("Texto_Resumen", zonaLogros, "Logros", 26f, TextAlignmentOptions.Left);
        FranjaSuperior(resumenLogros.rectTransform, 8f, 44f, 20f, 20f);
        RectTransform cuerpoLogros = Estirar(Nodo("Cuerpo", zonaLogros), 0f, 0f, 1f, 1f, 10f, 10f, 10f, 58f);
        RectTransform contenedorLogros = ListaConScroll("Lista", cuerpoLogros);
        ColocarEnRejilla(contenedorLogros, new Vector2(408f, 112f));
        var panelLogros = zonaLogros.gameObject.AddComponent<UI_PanelLogros>();

        // Zona: Estadísticas
        RectTransform zonaEstadisticas = Zona(zonas, "Zona_Estadisticas");
        TextMeshProUGUI textoEstadisticas = Texto("Texto_Estadisticas", zonaEstadisticas, string.Empty, 28f, TextAlignmentOptions.TopLeft);
        Estirar(textoEstadisticas.rectTransform, 0f, 0f, 1f, 1f, 30f, 24f, 30f, 24f);
        textoEstadisticas.lineSpacing = 18f;
        textoEstadisticas.overflowMode = TextOverflowModes.Truncate;
        var panelEstadisticas = zonaEstadisticas.gameObject.AddComponent<UI_PanelEstadisticas>();

        // Zona: Opciones
        RectTransform zonaOpciones = Zona(zonas, "Zona_Opciones");
        var panelOpciones = zonaOpciones.gameObject.AddComponent<UI_PanelOpciones>();
        RectTransform columnaOpciones = Estirar(Nodo("Columna", zonaOpciones), 0.18f, 0f, 0.82f, 1f, 0f, 30f, 0f, 30f);

        var apilado = columnaOpciones.gameObject.AddComponent<VerticalLayoutGroup>();
        apilado.spacing = 16f;
        apilado.childAlignment = TextAnchor.UpperCenter;
        apilado.childControlWidth = true;
        apilado.childControlHeight = true;
        apilado.childForceExpandWidth = true;
        apilado.childForceExpandHeight = false;

        Slider sliderMaestro = FilaDeSlider(columnaOpciones, "Fila_VolumenMaestro", "opciones.volumen_maestro");
        Slider sliderEfectos = FilaDeSlider(columnaOpciones, "Fila_VolumenEfectos", "opciones.volumen_efectos");
        Slider sliderMusica = FilaDeSlider(columnaOpciones, "Fila_VolumenMusica", "opciones.volumen_musica");
        Toggle togglePantalla = FilaDeToggle(columnaOpciones, "Fila_PantallaCompleta", "opciones.pantalla_completa");
        Toggle toggleNotacion = FilaDeToggle(columnaOpciones, "Fila_Notacion", "opciones.notacion");
        Button botonIdioma = FilaDeBoton(columnaOpciones, "Boton_Idioma", null, BOTON);
        Button botonGuardar = FilaDeBoton(columnaOpciones, "Boton_Guardar", "opciones.guardar", BOTON);
        Button botonBorrar = FilaDeBoton(columnaOpciones, "Boton_BorrarPartida", "opciones.borrar", PELIGRO);
        Button botonSalir = FilaDeBoton(columnaOpciones, "Boton_Salir", "opciones.salir", BOTON);

        // ---------------------------------------------------------------- Capas superiores
        RectTransform capaEventos = Estirar(Nodo("Capa_Eventos", raiz), 0f, 0f, 1f, 1f, 80f, 80f, 80f, 80f);

        RectTransform capaAvisos = Fijar(Nodo("Capa_Avisos", raiz), new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-34f, 22f), new Vector2(460f, 260f));
        var apiladoAvisos = capaAvisos.gameObject.AddComponent<VerticalLayoutGroup>();
        apiladoAvisos.spacing = 8f;
        apiladoAvisos.childAlignment = TextAnchor.LowerRight;
        apiladoAvisos.childControlWidth = true;
        apiladoAvisos.childControlHeight = true;
        apiladoAvisos.childForceExpandWidth = true;
        apiladoAvisos.childForceExpandHeight = false;
        var toasts = capaAvisos.gameObject.AddComponent<UI_Toasts>();

        RectTransform popups = Estirar(Nodo("Popups", raiz));
        var popup = popups.gameObject.AddComponent<UI_Popup>();
        RectTransform ventana = Estirar(Nodo("Ventana", popups));
        Imagen(ventana, new Color(0f, 0f, 0f, 0.72f));
        RectTransform caja = Fijar(Nodo("Caja", ventana), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 460f));
        Imagen(caja, PANEL_CLARO);
        TextMeshProUGUI tituloPopup = Texto("Titulo", caja, "Título", 38f);
        FranjaSuperior(tituloPopup.rectTransform, 22f, 60f, 20f, 20f);
        tituloPopup.fontStyle = FontStyles.Bold;
        TextMeshProUGUI mensajePopup = Texto("Mensaje", caja, "Mensaje", 25f, TextAlignmentOptions.Top);
        Estirar(mensajePopup.rectTransform, 0f, 0f, 1f, 1f, 34f, 110f, 34f, 100f);
        // Los dos botones van en una fila centrada: cuando la ventana es un
        // simple aviso y se oculta "Cancelar", "Aceptar" queda solo en el centro.
        RectTransform filaBotones = FranjaInferior(Nodo("Botones", caja), 24f, 66f, 20f, 20f);
        var apiladoBotones = filaBotones.gameObject.AddComponent<HorizontalLayoutGroup>();
        apiladoBotones.spacing = 20f;
        apiladoBotones.childAlignment = TextAnchor.MiddleCenter;
        apiladoBotones.childControlWidth = false;
        apiladoBotones.childControlHeight = false;
        apiladoBotones.childForceExpandWidth = false;
        apiladoBotones.childForceExpandHeight = false;

        Button botonCancelar = Boton("Boton_Cancelar", filaBotones, null, 26f, BOTON, "Cancelar");
        ((RectTransform)botonCancelar.transform).sizeDelta = new Vector2(290f, 66f);
        Button botonAceptar = Boton("Boton_Aceptar", filaBotones, null, 26f, ACENTO, "Aceptar");
        ((RectTransform)botonAceptar.transform).sizeDelta = new Vector2(290f, 66f);

        // ---------------------------------------------------------------- Cableado
        var pestanas = columnaDerecha.gameObject.AddComponent<UI_Pestanas>();
        AsignarLista(pestanas, "botones", new List<Object> { botonEdificios, botonMejoras, botonInfraestructura, botonFinanzas, botonLogros, botonEstadisticas, botonOpciones });
        AsignarLista(pestanas, "paneles", new List<Object>
        {
            zonaEdificios.gameObject, zonaMejoras.gameObject, zonaInfraestructura.gameObject, zonaFinanzas.gameObject,
            zonaLogros.gameObject, zonaEstadisticas.gameObject, zonaOpciones.gameObject
        });
        Asignar(pestanas, "colorActivo", ACENTO);
        Asignar(pestanas, "colorInactivo", BOTON);

        var hud = columnaIzquierda.gameObject.AddComponent<UI_HUD>();
        Asignar(hud, "contexto", contexto);
        Asignar(hud, "textoPorClick", textoPorClic);
        Asignar(hud, "textoBuffs", textoBuffs);
        AsignarLista(hud, "botonesCantidad", botonesCantidad);
        Asignar(hud, "colorCantidadActiva", ACENTO);
        Asignar(hud, "colorCantidadInactiva", BOTON);

        Asignar(scriptClick, "gestorEconomia", economia);
        Asignar(scriptClick, "prefabTextoFlotante", ComponenteDePrefab<UI_TextoFlotante>(RUTA_TEXTO_FLOTANTE));
        Asignar(scriptClick, "capaFlotantes", capaFlotantes);
        Asignar(scriptClick, "objetoAnimado", botonClick);

        Asignar(contexto, "economia", economia);
        Asignar(contexto, "guardado", guardado);
        Asignar(contexto, "mejoras", mejoras);
        Asignar(contexto, "prestigio", prestigio);
        Asignar(contexto, "gacha", gacha);
        Asignar(contexto, "eventos", eventos);
        Asignar(contexto, "logros", logros);
        Asignar(contexto, "estadisticas", estadisticas);
        Asignar(contexto, "offline", offline);
        Asignar(contexto, "opciones", opciones);
        Asignar(contexto, "sonido", sonido);
        Asignar(contexto, "partida", partida);

        Asignar(economia, "textAgonia", textoAgonia);
        Asignar(economia, "textProduccionTotal", textoProduccion);

        Asignar(guardado, "gestorEconomia", economia);
        AsignarLista(guardado, "sistemasGuardables", new List<Object> { mejoras, prestigio, gacha, logros, estadisticas, partida });

        Asignar(mejoras, "catalogo", AssetDatabase.LoadAssetAtPath<CatalogoMejoras>(RUTA_CATALOGO_MEJORAS));
        Asignar(prestigio, "configuracion", AssetDatabase.LoadAssetAtPath<ConfiguracionPrestigio>(RUTA_CONFIG_PRESTIGIO));
        Asignar(gacha, "catalogo", AssetDatabase.LoadAssetAtPath<CatalogoGacha>(RUTA_CATALOGO_GACHA));
        Asignar(logros, "catalogo", AssetDatabase.LoadAssetAtPath<CatalogoLogros>(RUTA_CATALOGO_LOGROS));
        Asignar(partida, "configuracion", AssetDatabase.LoadAssetAtPath<ConfiguracionPartida>(RUTA_CONFIG_PARTIDA));

        foreach (Object gestor in new Object[] { mejoras, prestigio, gacha, eventos, logros, estadisticas, offline, opciones, feedback, partida })
        {
            Asignar(gestor, "contexto", contexto);
        }

        Asignar(eventos, "prefabEvento", ComponenteDePrefab<UI_EventoClicable>(RUTA_EVENTO));
        Asignar(eventos, "zonaAparicion", capaEventos);

        Asignar(feedback, "toasts", toasts);
        Asignar(feedback, "popup", popup);

        var configuracionProgreso = CargarPrimero<ConfiguracionProgreso>("t:ConfiguracionProgreso");

        Asignar(generadorEdificios, "prefabTarjeta", AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_FILA_EDIFICIO));
        Asignar(generadorEdificios, "contenedor", contenedorEdificios);
        Asignar(generadorEdificios, "configuracionProgreso", configuracionProgreso);
        Asignar(generadorEdificios, "gestorEconomia", economia);
        AsignarLista(generadorEdificios, "datosEdificios", CargarTodos<DatosEdificio>("t:DatosEdificio"));

        Asignar(generadorInfraestructura, "prefabTarjeta", AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_FILA_INFRAESTRUCTURA));
        Asignar(generadorInfraestructura, "contenedor", contenedorInfraestructura);
        Asignar(generadorInfraestructura, "configuracionProgreso", configuracionProgreso);
        Asignar(generadorInfraestructura, "gestorEconomia", economia);
        AsignarLista(generadorInfraestructura, "datosInfraestructuras", CargarTodos<DatosInfraestructura>("t:DatosInfraestructura"));

        Asignar(panelMejorasProduccion, "prefabTarjetaMejora", AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_TARJETA_MEJORA_PRODUCCION));
        Asignar(panelMejorasProduccion, "contenedor", contenedorMejorasEdificio);
        Asignar(panelMejorasProduccion, "gestorEconomia", economia);

        Asignar(zonaObtenidas, "prefabIcono", AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_ICONO_OBTENIDA));
        Asignar(zonaObtenidas, "contenedor", contenedorObtenidas);
        Asignar(zonaObtenidas, "gestorEconomia", economia);

        var prefabTarjeta = ComponenteDePrefab<UI_TarjetaGenerica>(RUTA_TARJETA_GENERICA);

        Asignar(panelMejorasGenerales, "contexto", contexto);
        Asignar(panelMejorasGenerales, "prefabTarjeta", prefabTarjeta);
        Asignar(panelMejorasGenerales, "contenedor", contenedorMejorasGenerales);

        Asignar(panelFinanzas, "contexto", contexto);
        Asignar(panelFinanzas, "textoResumen", resumenFinanzas);
        Asignar(panelFinanzas, "textoUltimoCiclo", ultimoCicloFinanzas);
        Asignar(panelFinanzas, "botonPrestamo", botonPrestamo);
        Asignar(panelFinanzas, "textoBotonPrestamo", TextoDe(botonPrestamo));
        Asignar(panelFinanzas, "botonAmortizar", botonAmortizar);
        Asignar(panelFinanzas, "botonExpandir", botonExpandir);
        Asignar(panelFinanzas, "textoBotonExpandir", TextoDe(botonExpandir));
        Asignar(panelFinanzas, "botonAbdicar", botonAbdicar);
        Asignar(panelFinanzas, "popup", popup);
        Asignar(panelFinanzas, "prefabFila", ComponenteDePrefab<UI_FilaActivo>(RUTA_FILA_ACTIVO));
        Asignar(panelFinanzas, "contenedor", contenedorActivos);

        var uiPartida = objetoCanvas.AddComponent<UI_Partida>();
        Asignar(uiPartida, "contexto", contexto);
        Asignar(uiPartida, "popup", popup);
        Asignar(uiPartida, "toasts", toasts);
        Asignar(uiPartida, "textoCirculo", textoCirculo);
        Asignar(uiPartida, "textoTributo", textoTributo);
        Asignar(uiPartida, "textoNeto", textoNeto);
        Asignar(uiPartida, "botonPausa", botonPausa);
        Asignar(uiPartida, "textoBotonPausa", TextoDe(botonPausa));

        Asignar(panelLogros, "contexto", contexto);
        Asignar(panelLogros, "textoResumen", resumenLogros);
        Asignar(panelLogros, "prefabTarjeta", prefabTarjeta);
        Asignar(panelLogros, "contenedor", contenedorLogros);

        Asignar(panelEstadisticas, "contexto", contexto);
        Asignar(panelEstadisticas, "textoEstadisticas", textoEstadisticas);

        Asignar(panelOpciones, "contexto", contexto);
        Asignar(panelOpciones, "sliderVolumenMaestro", sliderMaestro);
        Asignar(panelOpciones, "sliderVolumenEfectos", sliderEfectos);
        Asignar(panelOpciones, "sliderVolumenMusica", sliderMusica);
        Asignar(panelOpciones, "togglePantallaCompleta", togglePantalla);
        Asignar(panelOpciones, "toggleNotacionCientifica", toggleNotacion);
        Asignar(panelOpciones, "botonIdioma", botonIdioma);
        Asignar(panelOpciones, "textoIdioma", TextoDe(botonIdioma));
        Asignar(panelOpciones, "botonGuardar", botonGuardar);
        Asignar(panelOpciones, "botonBorrarPartida", botonBorrar);
        Asignar(panelOpciones, "botonSalir", botonSalir);
        Asignar(panelOpciones, "popup", popup);
        Asignar(panelOpciones, "toasts", toasts);

        Asignar(popup, "raiz", ventana.gameObject);
        Asignar(popup, "textoTitulo", tituloPopup);
        Asignar(popup, "textoMensaje", mensajePopup);
        Asignar(popup, "botonAceptar", botonAceptar);
        Asignar(popup, "textoBotonAceptar", TextoDe(botonAceptar));
        Asignar(popup, "botonCancelar", botonCancelar);
        Asignar(popup, "textoBotonCancelar", TextoDe(botonCancelar));

        Asignar(toasts, "prefabAviso", AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_AVISO));
        Asignar(toasts, "contenedor", capaAvisos);
        Asignar(toasts, "maximoAvisos", 3);

        // ---------------------------------------------------------------- Guardar y registrar
        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena, RUTA_ESCENA);
        RegistrarEscenaEnLaBuild();

        Debug.Log("ConstructorCliker: escena construida en " + RUTA_ESCENA);
    }

    private static void CrearCamaraYEventos()
    {
        var objetoCamara = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" };
        var camara = objetoCamara.GetComponent<Camera>();
        camara.clearFlags = CameraClearFlags.SolidColor;
        camara.backgroundColor = FONDO;
        camara.orthographic = true;
        objetoCamara.transform.position = new Vector3(0f, 0f, -10f);

        // El proyecto usa el Input System nuevo. Su módulo de UI se busca por
        // nombre para que esta herramienta no dependa de ese paquete.
        var sistemaEventos = new GameObject("EventSystem", typeof(EventSystem));
        System.Type moduloNuevo = System.Type.GetType("UnityEngine.InputSystem.UI.InputSystemUIInputModule, Unity.InputSystem");
        sistemaEventos.AddComponent(moduloNuevo != null ? moduloNuevo : typeof(StandaloneInputModule));
    }

    /// <summary>Crea el objeto raíz de una pestaña, que ocupa toda la zona de contenido.</summary>
    private static RectTransform Zona(RectTransform zonas, string nombre)
    {
        RectTransform zona = Estirar(Nodo(nombre, zonas));
        Imagen(zona, PANEL, false);
        return zona;
    }

    /// <summary>Columna con título dentro de una zona. Devuelve el cuerpo, donde va la lista.</summary>
    private static RectTransform Columna(RectTransform zona, string nombre, float desdeX, float hastaX, string claveTitulo)
    {
        RectTransform columna = Estirar(Nodo(nombre, zona), desdeX, 0f, hastaX, 1f, 5f, 8f, 5f, 8f);
        return CuerpoConTitulo(columna, claveTitulo);
    }

    /// <summary>Pone un título arriba del panel y devuelve el rectángulo que queda debajo.</summary>
    private static RectTransform CuerpoConTitulo(RectTransform panel, string claveTitulo)
    {
        TextMeshProUGUI titulo = Texto("Titulo", panel, null, 24f, TextAlignmentOptions.Center, TEXTO, claveTitulo);
        FranjaSuperior(titulo.rectTransform, 0f, 40f);
        titulo.fontStyle = FontStyles.Bold;

        return Estirar(Nodo("Cuerpo", panel), 0f, 0f, 1f, 1f, 0f, 0f, 0f, 44f);
    }

    private static Button BotonDePestana(RectTransform botonera, string nombre, string claveLoc, int posicion)
    {
        Button boton = Boton(nombre, botonera, claveLoc, 26f, BOTON);
        Fijar((RectTransform)boton.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(10f + posicion * 218f, 0f), new Vector2(210f, 64f));
        return boton;
    }

    /// <summary>Botón de la Oficina, en una rejilla de 2 columnas pegada abajo.</summary>
    private static Button BotonDeOficina(RectTransform oficina, string nombre, string claveLoc, int columna, int fila)
    {
        const float ALTO = 92f;
        const float MARGEN = 10f;

        Button boton = Boton(nombre, oficina, claveLoc, 26f, BOTON);
        var rect = (RectTransform)boton.transform;

        rect.anchorMin = new Vector2(columna * 0.5f, 0f);
        rect.anchorMax = new Vector2((columna + 1) * 0.5f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.offsetMin = new Vector2(MARGEN, MARGEN + fila * (ALTO + MARGEN));
        rect.offsetMax = new Vector2(-MARGEN, MARGEN + fila * (ALTO + MARGEN) + ALTO);

        return boton;
    }

    private static RectTransform FilaDeOpciones(RectTransform columna, string nombre, string claveEtiqueta)
    {
        RectTransform fila = Nodo(nombre, columna);
        Imagen(fila, PANEL_CLARO, false);
        fila.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;

        TextMeshProUGUI etiqueta = Texto("Etiqueta", fila, null, 26f, TextAlignmentOptions.Left, TEXTO, claveEtiqueta);
        Estirar(etiqueta.rectTransform, 0f, 0f, 0.48f, 1f, 20f, 0f, 0f, 0f);

        return fila;
    }

    private static Slider FilaDeSlider(RectTransform columna, string nombre, string claveEtiqueta)
    {
        RectTransform fila = FilaDeOpciones(columna, nombre, claveEtiqueta);

        GameObject objeto = DefaultControls.CreateSlider(recursosUi);
        objeto.name = "Slider";
        PonerCapa(objeto, CAPA_UI);

        var rect = (RectTransform)objeto.transform;
        rect.SetParent(fila, false);
        Estirar(rect, 0.5f, 0.3f, 1f, 0.7f, 0f, 0f, 24f, 0f);

        var slider = objeto.GetComponent<Slider>();
        slider.minValue = 0f;
        slider.maxValue = 1f;
        slider.value = 1f;

        return slider;
    }

    private static Toggle FilaDeToggle(RectTransform columna, string nombre, string claveEtiqueta)
    {
        RectTransform fila = FilaDeOpciones(columna, nombre, claveEtiqueta);

        GameObject objeto = DefaultControls.CreateToggle(recursosUi);
        objeto.name = "Toggle";
        PonerCapa(objeto, CAPA_UI);

        // El control por defecto trae una etiqueta con el sistema de texto
        // antiguo: se quita, porque la etiqueta de la fila ya es un TMP.
        Transform etiquetaAntigua = objeto.transform.Find("Label");

        if (etiquetaAntigua != null)
        {
            Object.DestroyImmediate(etiquetaAntigua.gameObject);
        }

        var rect = (RectTransform)objeto.transform;
        rect.SetParent(fila, false);
        Fijar(rect, new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 10f), new Vector2(20f, 20f));
        rect.localScale = Vector3.one * 2f;

        return objeto.GetComponent<Toggle>();
    }

    private static Button FilaDeBoton(RectTransform columna, string nombre, string claveLoc, Color color)
    {
        Button boton = Boton(nombre, columna, claveLoc, 26f, color, "...");
        boton.gameObject.AddComponent<LayoutElement>().preferredHeight = 64f;
        return boton;
    }

    /// <summary>
    /// Deja la escena generada como la primera de la build. Base_Cliker (el
    /// prototipo original) se conserva en la lista pero desactivada, para que
    /// no entre en la build ni se pierda de vista.
    /// </summary>
    private static void RegistrarEscenaEnLaBuild()
    {
        var escenas = new List<EditorBuildSettingsScene> { new EditorBuildSettingsScene(RUTA_ESCENA, true) };

        foreach (EditorBuildSettingsScene existente in EditorBuildSettings.scenes)
        {
            if (existente.path != RUTA_ESCENA)
            {
                escenas.Add(new EditorBuildSettingsScene(existente.path, false));
            }
        }

        EditorBuildSettings.scenes = escenas.ToArray();
    }
}
