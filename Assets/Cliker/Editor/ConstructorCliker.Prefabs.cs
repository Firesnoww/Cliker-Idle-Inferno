using TMPro;
using UnityEditor;
using UnityEditor.Events;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Parte del constructor que genera los PREFABS de interfaz base.
///
/// Cada prefab es una pieza visual independiente: para cambiar su aspecto se
/// edita el prefab (colores, imágenes, tamaños, posiciones) y todas sus
/// apariciones en el juego cambian a la vez. Los scripts solo usan las
/// referencias de su Inspector, así que se puede reorganizar el interior del
/// prefab libremente mientras esas referencias sigan asignadas.
///
/// Los tres prefabs hechos a mano (Fila_Edificio, Tarjeta_Mejora_Produccion
/// e Icono_MejoraObtenida) no se generan ni se sobrescriben nunca.
/// </summary>
public static partial class ConstructorCliker
{
    // Prefabs hechos a mano (solo se leen).
    private const string RUTA_FILA_EDIFICIO = CARPETA_PREFABS + "/Fila_Edificio.prefab";
    private const string RUTA_TARJETA_MEJORA_PRODUCCION = CARPETA_PREFABS + "/Tarjeta_Mejora_Produccion.prefab";
    private const string RUTA_ICONO_OBTENIDA = CARPETA_PREFABS + "/Icono_MejoraObtenida.prefab.prefab";

    // Prefabs generados.
    private const string RUTA_FILA_INFRAESTRUCTURA = CARPETA_PREFABS + "/Fila_Infraestructura.prefab";
    private const string RUTA_TARJETA_GENERICA = CARPETA_PREFABS + "/Tarjeta_Generica.prefab";
    private const string RUTA_TEXTO_FLOTANTE = CARPETA_PREFABS + "/Texto_Flotante.prefab";
    private const string RUTA_EVENTO = CARPETA_PREFABS + "/Evento_AlmaErrante.prefab";
    private const string RUTA_AVISO = CARPETA_PREFABS + "/Aviso.prefab";
    private const string RUTA_FILA_ACTIVO = CARPETA_PREFABS + "/Fila_Activo.prefab";

    /// <summary>Tamaño de la tarjeta genérica. Las rejillas que la usan toman de aquí su celda.</summary>
    private static readonly Vector2 TAMANO_TARJETA = new Vector2(420f, 150f);

    [MenuItem("Cliker/2. Generar prefabs base (solo los que falten)", priority = 11)]
    public static void GenerarPrefabs()
    {
        CargarRecursos();
        GenerarPrefabs(false);
    }

    private static void GenerarPrefabs(bool pisar)
    {
        AsegurarCarpeta(CARPETA_PREFABS);

        CrearPrefab(RUTA_FILA_INFRAESTRUCTURA, pisar, ConstruirFilaInfraestructura);
        CrearPrefab(RUTA_TARJETA_GENERICA, pisar, ConstruirTarjetaGenerica);
        CrearPrefab(RUTA_TEXTO_FLOTANTE, pisar, ConstruirTextoFlotante);
        CrearPrefab(RUTA_EVENTO, pisar, ConstruirEvento);
        CrearPrefab(RUTA_AVISO, pisar, ConstruirAviso);
        CrearPrefab(RUTA_FILA_ACTIVO, pisar, ConstruirFilaActivo);

        ConectarIconoDeFilaEdificio();
        AssetDatabase.SaveAssets();
    }

    private static void CrearPrefab(string ruta, bool pisar, System.Func<GameObject> construir)
    {
        if (!pisar && AssetDatabase.LoadAssetAtPath<GameObject>(ruta) != null)
        {
            return;
        }

        GameObject temporal = construir();
        PrefabUtility.SaveAsPrefabAsset(temporal, ruta);
        Object.DestroyImmediate(temporal);
        Debug.Log("ConstructorCliker: generado " + ruta);
    }

    /// <summary>
    /// Fila de una categoría de Infraestructura. Mismo ancho que
    /// Fila_Edificio para que ambas listas se vean alineadas.
    /// </summary>
    private static GameObject ConstruirFilaInfraestructura()
    {
        RectTransform raiz = Nodo("Fila_Infraestructura", null);
        raiz.sizeDelta = new Vector2(913f, 130f);
        Imagen(raiz, PANEL_CLARO);

        var logica = raiz.gameObject.AddComponent<Infraestructura>();
        var ui = raiz.gameObject.AddComponent<UI_Infraestructura>();

        TextMeshProUGUI nombre = Texto("Nombre", raiz, "Infraestructura", 30f, TextAlignmentOptions.Left);
        Estirar(nombre.rectTransform, 0f, 0.52f, 0.62f, 1f, 20f, 0f, 0f, 8f);

        TextMeshProUGUI nivel = Texto("Nivel", raiz, "Nivel 0/10", 24f, TextAlignmentOptions.Right, TEXTO_TENUE);
        Estirar(nivel.rectTransform, 0.62f, 0.52f, 1f, 1f, 0f, 0f, 20f, 8f);

        TextMeshProUGUI requisito = Texto("Requisito", raiz, "Requiere...", 20f, TextAlignmentOptions.Left, TEXTO_TENUE);
        Estirar(requisito.rectTransform, 0f, 0f, 0.56f, 0.52f, 20f, 10f, 0f, 0f);

        TextMeshProUGUI costo = Texto("Costo", raiz, "Costo: 0", 22f, TextAlignmentOptions.Right, DESTACADO);
        Estirar(costo.rectTransform, 0.56f, 0f, 0.78f, 0.52f, 0f, 10f, 10f, 0f);

        Button comprar = Boton("Boton_Comprar", raiz, "ui.comprar", 22f, ACENTO);
        Estirar((RectTransform)comprar.transform, 0.80f, 0.10f, 0.98f, 0.50f);

        // Cubre la fila mientras la categoría está "Próxima". Su Image debe
        // bloquear clics para que no se pueda pulsar el botón de debajo.
        RectTransform sellado = Estirar(Nodo("Sellado", raiz));
        Imagen(sellado, new Color(0.04f, 0.03f, 0.03f, 0.94f));
        Texto("Texto", sellado, "? ? ?", 40f, TextAlignmentOptions.Center, TEXTO_TENUE);

        Asignar(ui, "infraestructura", logica);
        Asignar(ui, "textNombre", nombre);
        Asignar(ui, "textNivel", nivel);
        Asignar(ui, "textRequisito", requisito);
        Asignar(ui, "textCosto", costo);
        Asignar(ui, "botonComprar", comprar);
        Asignar(ui, "sellado", sellado.gameObject);

        UnityEventTools.AddPersistentListener(comprar.onClick, ui.ComprarDesdeBoton);

        return raiz.gameObject;
    }

    /// <summary>
    /// Tarjeta de uso general: mejoras generales, mejoras de prestigio,
    /// aspectos del gacha y logros.
    /// </summary>
    private static GameObject ConstruirTarjetaGenerica()
    {
        RectTransform raiz = Nodo("Tarjeta_Generica", null);
        raiz.sizeDelta = TAMANO_TARJETA;
        Image fondo = Imagen(raiz, PANEL_CLARO);

        var tarjeta = raiz.gameObject.AddComponent<UI_TarjetaGenerica>();

        RectTransform icono = Fijar(Nodo("Icono", raiz), new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(10f, -10f), new Vector2(60f, 60f));
        Image imagenIcono = Imagen(icono, new Color(1f, 1f, 1f, 0.18f), false);

        TextMeshProUGUI titulo = Texto("Titulo", raiz, "Título", 22f, TextAlignmentOptions.TopLeft);
        FranjaSuperior(titulo.rectTransform, 8f, 30f, 80f, 10f);
        titulo.fontStyle = FontStyles.Bold;

        TextMeshProUGUI descripcion = Texto("Descripcion", raiz, "Descripción", 17f, TextAlignmentOptions.TopLeft, TEXTO_TENUE);
        Estirar(descripcion.rectTransform, 0f, 0f, 1f, 1f, 80f, 50f, 10f, 40f);

        TextMeshProUGUI detalle = Texto("Detalle", raiz, "Detalle", 16f, TextAlignmentOptions.BottomLeft, DESTACADO);
        FranjaInferior(detalle.rectTransform, 8f, 36f, 12f, 210f);

        Button boton = Boton("Boton", raiz, null, 18f, ACENTO, "Comprar");
        Fijar((RectTransform)boton.transform, new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-8f, 8f), new Vector2(196f, 38f));

        Asignar(tarjeta, "textoTitulo", titulo);
        Asignar(tarjeta, "textoDescripcion", descripcion);
        Asignar(tarjeta, "textoDetalle", detalle);
        Asignar(tarjeta, "textoBoton", TextoDe(boton));
        Asignar(tarjeta, "boton", boton);
        Asignar(tarjeta, "icono", imagenIcono);
        Asignar(tarjeta, "fondo", fondo);

        return raiz.gameObject;
    }

    /// <summary>Fila de la lista de activos del panel de finanzas: un edificio con sus botones de suspender y vender.</summary>
    private static GameObject ConstruirFilaActivo()
    {
        RectTransform raiz = Nodo("Fila_Activo", null);
        raiz.sizeDelta = new Vector2(740f, 92f);
        Image fondo = Imagen(raiz, PANEL_CLARO);

        var fila = raiz.gameObject.AddComponent<UI_FilaActivo>();

        TextMeshProUGUI nombre = Texto("Nombre", raiz, "Edificio ×0", 23f, TextAlignmentOptions.Left);
        Estirar(nombre.rectTransform, 0f, 0.5f, 0.58f, 1f, 16f, 0f, 0f, 6f);
        nombre.fontStyle = FontStyles.Bold;

        TextMeshProUGUI detalle = Texto("Detalle", raiz, "Produce 0/s", 16f, TextAlignmentOptions.Left, TEXTO_TENUE);
        Estirar(detalle.rectTransform, 0f, 0f, 0.58f, 0.5f, 16f, 6f, 0f, 0f);

        Button suspender = Boton("Boton_Suspender", raiz, null, 18f, BOTON, "Suspender");
        Estirar((RectTransform)suspender.transform, 0.59f, 0.14f, 0.775f, 0.86f);

        Button vender = Boton("Boton_Vender", raiz, null, 17f, PELIGRO, "Vender 1");
        Estirar((RectTransform)vender.transform, 0.785f, 0.14f, 0.985f, 0.86f);

        Asignar(fila, "textoNombre", nombre);
        Asignar(fila, "textoDetalle", detalle);
        Asignar(fila, "botonSuspender", suspender);
        Asignar(fila, "textoBotonSuspender", TextoDe(suspender));
        Asignar(fila, "botonVender", vender);
        Asignar(fila, "textoBotonVender", TextoDe(vender));
        Asignar(fila, "fondo", fondo);

        return raiz.gameObject;
    }

    /// <summary>Número que sale flotando en cada clic.</summary>
    private static GameObject ConstruirTextoFlotante()
    {
        RectTransform raiz = Nodo("Texto_Flotante", null);
        Fijar(raiz, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(260f, 60f));

        var texto = raiz.gameObject.AddComponent<TextMeshProUGUI>();
        texto.text = "+1";
        texto.fontSize = 38f;
        texto.fontStyle = FontStyles.Bold;
        texto.alignment = TextAlignmentOptions.Center;
        texto.color = DESTACADO;
        texto.raycastTarget = false;

        Asignar(raiz.gameObject.AddComponent<UI_TextoFlotante>(), "texto", texto);

        return raiz.gameObject;
    }

    /// <summary>Alma errante: el botón que aparece de vez en cuando con una recompensa.</summary>
    private static GameObject ConstruirEvento()
    {
        RectTransform raiz = Nodo("Evento_AlmaErrante", null);
        raiz.sizeDelta = new Vector2(140f, 140f);

        Image fondo = Imagen(raiz, new Color(0.45f, 0.90f, 1f, 1f), true, spriteCirculo);

        var boton = raiz.gameObject.AddComponent<Button>();
        boton.targetGraphic = fondo;

        var grupo = raiz.gameObject.AddComponent<CanvasGroup>();
        Asignar(raiz.gameObject.AddComponent<UI_EventoClicable>(), "grupo", grupo);

        Texto("Texto", raiz, "ALMA", 30f, TextAlignmentOptions.Center, FONDO).fontStyle = FontStyles.Bold;

        return raiz.gameObject;
    }

    /// <summary>Aviso breve que se apila en la esquina de la pantalla.</summary>
    private static GameObject ConstruirAviso()
    {
        RectTransform raiz = Nodo("Aviso", null);
        raiz.sizeDelta = new Vector2(460f, 64f);
        Imagen(raiz, new Color(0.05f, 0.04f, 0.04f, 0.92f), false);

        raiz.gameObject.AddComponent<CanvasGroup>();

        var elemento = raiz.gameObject.AddComponent<LayoutElement>();
        elemento.preferredHeight = 64f;

        TextMeshProUGUI texto = Texto("Texto", raiz, "Aviso", 22f, TextAlignmentOptions.MidlineLeft, DESTACADO);
        Estirar(texto.rectTransform, 0f, 0f, 1f, 1f, 16f, 4f, 16f, 4f);

        return raiz.gameObject;
    }

    /// <summary>
    /// Fila_Edificio es un prefab hecho a mano y no se regenera, pero su
    /// script ganó un campo nuevo (imagenIcono). Si está sin asignar y el
    /// prefab tiene un hijo directo llamado "Image", se le conecta: es lo
    /// único que esta herramienta cambia en ese prefab.
    /// </summary>
    private static void ConectarIconoDeFilaEdificio()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(RUTA_FILA_EDIFICIO) == null)
        {
            return;
        }

        GameObject contenido = PrefabUtility.LoadPrefabContents(RUTA_FILA_EDIFICIO);

        try
        {
            var ui = contenido.GetComponent<UI_Productor>();
            Transform hijo = contenido.transform.Find("Image");

            if (ui == null || hijo == null || hijo.GetComponent<Image>() == null)
            {
                return;
            }

            var serializado = new SerializedObject(ui);
            SerializedProperty propiedad = serializado.FindProperty("imagenIcono");

            if (propiedad == null || propiedad.objectReferenceValue != null)
            {
                return;
            }

            propiedad.objectReferenceValue = hijo.GetComponent<Image>();
            serializado.ApplyModifiedPropertiesWithoutUndo();

            PrefabUtility.SaveAsPrefabAsset(contenido, RUTA_FILA_EDIFICIO);
            Debug.Log("ConstructorCliker: se conectó 'imagenIcono' en Fila_Edificio (hijo 'Image').");
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(contenido);
        }
    }
}
