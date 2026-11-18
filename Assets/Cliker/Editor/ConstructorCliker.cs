using System.Collections.Generic;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// ConstructorCliker
///
/// Herramienta de editor (menú "Cliker") que monta el juego a partir del
/// código: genera los assets de contenido, los prefabs de interfaz base y la
/// escena de juego ya cableada.
///
/// REGLA DE ORO: nunca pisa trabajo hecho a mano.
/// - Los datos y prefabs solo se crean si NO existen.
/// - La escena solo se crea si NO existe.
/// - Lo único que sobrescribe es "Avanzado > Regenerar TODO desde cero", que
///   pide confirmación y solo toca lo generado por esta herramienta (nunca
///   Fila_Edificio, Tarjeta_Mejora_Produccion, Icono_MejoraObtenida ni
///   Base_Cliker.unity).
///
/// La interfaz generada es una BASE con formas y colores planos, pensada
/// para sustituir su arte: cada pieza es un objeto o un prefab con nombre
/// claro, y los scripts solo dependen de las referencias del Inspector, no
/// de la jerarquía ni de los nombres.
///
/// Está partida en tres archivos: este (menú, utilidades y escena),
/// ConstructorCliker.Prefabs.cs y ConstructorCliker.Datos.cs.
/// </summary>
public static partial class ConstructorCliker
{
    private const string CARPETA_DATOS = "Assets/Cliker/Datos";
    private const string CARPETA_PREFABS = "Assets/Cliker/Prefabs/Ui";
    private const string CARPETA_ESCENAS = "Assets/Cliker/Escenas";

    /// <summary>Escena de juego generada.</summary>
    public const string RUTA_ESCENA = CARPETA_ESCENAS + "/Juego.unity";

    private const int CAPA_UI = 5;

    // ------------------------------------------------------------------ Paleta base (provisional)

    private static readonly Color FONDO = Hex("17110F");
    private static readonly Color PANEL = Hex("241A1C");
    private static readonly Color PANEL_CLARO = Hex("33262A");
    private static readonly Color BOTON = Hex("5A4038");
    private static readonly Color ACENTO = Hex("D9591F");
    private static readonly Color PELIGRO = Hex("8E2323");
    private static readonly Color TEXTO = Hex("F4EAE0");
    private static readonly Color TEXTO_TENUE = Hex("B7A6A0");
    private static readonly Color DESTACADO = Hex("FFC857");

    private static Sprite spritePanel;
    private static Sprite spriteCirculo;
    private static DefaultControls.Resources recursosUi;

    // ------------------------------------------------------------------ Menú

    [MenuItem("Cliker/Construir TODO (crea solo lo que falte)", priority = 0)]
    public static void ConstruirTodo()
    {
        Construir(false);
    }

    [MenuItem("Cliker/3. Construir escena de juego (solo si no existe)", priority = 12)]
    public static void ConstruirEscena()
    {
        CargarRecursos();
        ConstruirEscena(false);
    }

    [MenuItem("Cliker/Avanzado/Regenerar TODO desde cero (pisa lo generado)", priority = 100)]
    public static void RegenerarTodo()
    {
        bool confirmar = EditorUtility.DisplayDialog(
            "Regenerar TODO desde cero",
            "Se volverán a generar la escena Juego.unity, los prefabs base generados y los catálogos de Assets/Cliker/Datos.\n\n" +
            "Se PERDERÁN los cambios que hayas hecho a mano en ellos.\n\n" +
            "No se tocan Fila_Edificio, Tarjeta_Mejora_Produccion, Icono_MejoraObtenida ni Base_Cliker.unity.",
            "Regenerar", "Cancelar");

        if (confirmar)
        {
            Construir(true);
        }
    }

    /// <summary>Punto de entrada para Unity en modo lote: crea solo lo que falte.</summary>
    public static void ConstruirDesdeLote()
    {
        Construir(false);
    }

    /// <summary>Punto de entrada para Unity en modo lote: regenera todo lo generado, sin preguntar.</summary>
    public static void RegenerarDesdeLote()
    {
        Construir(true);
    }

    private static void Construir(bool pisar)
    {
        CargarRecursos();
        GenerarDatos(pisar);
        GenerarPrefabs(pisar);
        ConstruirEscena(pisar);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();

        // Los textos y las listas terminan de inicializarse un instante
        // DESPUÉS de crearse, y eso vuelve a marcar la escena recién guardada
        // como modificada. Se vuelve a guardar ahora y en la siguiente
        // actualización del editor, para que quede limpia de verdad.
        GuardarEscenaGeneradaSiQuedoSucia();
        actualizacionesTrasConstruir = 0;
        EditorApplication.update -= GuardarCuandoSeAsiente;
        EditorApplication.update += GuardarCuandoSeAsiente;

        Debug.Log("ConstructorCliker: construcción terminada (" + (pisar ? "regenerando lo generado" : "creando solo lo que faltaba") + ").");
    }

    private static int actualizacionesTrasConstruir;

    /// <summary>
    /// La interfaz tarda unas cuantas actualizaciones del editor en
    /// asentarse (textos, listas, barras de scroll). Se guarda un par de
    /// veces durante ese rato y después se deja de vigilar.
    /// </summary>
    private static void GuardarCuandoSeAsiente()
    {
        actualizacionesTrasConstruir++;

        if (actualizacionesTrasConstruir == 5 || actualizacionesTrasConstruir == 25)
        {
            GuardarEscenaGeneradaSiQuedoSucia();
        }

        if (actualizacionesTrasConstruir >= 25)
        {
            EditorApplication.update -= GuardarCuandoSeAsiente;
        }
    }

    /// <summary>
    /// Guarda la escena generada si es la que está abierta y quedó marcada
    /// como modificada justo tras construirla. Solo se llama desde la propia
    /// construcción: nunca guarda cambios hechos a mano más tarde.
    /// </summary>
    public static void GuardarEscenaGeneradaSiQuedoSucia()
    {
        UnityEngine.SceneManagement.Scene activa = UnityEngine.SceneManagement.SceneManager.GetActiveScene();

        if (activa.path != RUTA_ESCENA || EditorApplication.isPlayingOrWillChangePlaymode)
        {
            return;
        }

        Canvas.ForceUpdateCanvases();

        if (activa.isDirty)
        {
            EditorSceneManager.SaveScene(activa);
        }
    }

    private static void CargarRecursos()
    {
        spritePanel = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        spriteCirculo = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");

        recursosUi = new DefaultControls.Resources
        {
            standard = spritePanel,
            background = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Background.psd"),
            inputField = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/InputFieldBackground.psd"),
            knob = spriteCirculo,
            checkmark = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Checkmark.psd"),
            dropdown = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/DropdownArrow.psd"),
            mask = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UIMask.psd")
        };

        Loc.Recargar();
    }

    // ------------------------------------------------------------------ Utilidades de construcción de UI

    private static Color Hex(string hex)
    {
        ColorUtility.TryParseHtmlString("#" + hex, out Color color);
        return color;
    }

    /// <summary>Crea un objeto de UI vacío (solo RectTransform) como hijo de 'padre'.</summary>
    private static RectTransform Nodo(string nombre, Transform padre)
    {
        var objeto = new GameObject(nombre, typeof(RectTransform)) { layer = CAPA_UI };
        var rect = (RectTransform)objeto.transform;
        rect.SetParent(padre, false);
        return rect;
    }

    /// <summary>
    /// Estira un rectángulo dentro de su padre: las anclas van en fracciones
    /// (0 a 1) y los márgenes en píxeles del Canvas.
    /// </summary>
    private static RectTransform Estirar(RectTransform rect, float minX = 0f, float minY = 0f, float maxX = 1f, float maxY = 1f,
        float izquierda = 0f, float abajo = 0f, float derecha = 0f, float arriba = 0f)
    {
        rect.anchorMin = new Vector2(minX, minY);
        rect.anchorMax = new Vector2(maxX, maxY);
        rect.offsetMin = new Vector2(izquierda, abajo);
        rect.offsetMax = new Vector2(-derecha, -arriba);
        return rect;
    }

    /// <summary>Coloca un rectángulo de tamaño fijo respecto a un punto de su padre.</summary>
    private static RectTransform Fijar(RectTransform rect, Vector2 ancla, Vector2 pivote, Vector2 posicion, Vector2 tamano)
    {
        rect.anchorMin = rect.anchorMax = ancla;
        rect.pivot = pivote;
        rect.anchoredPosition = posicion;
        rect.sizeDelta = tamano;
        return rect;
    }

    /// <summary>Franja horizontal de alto fijo pegada a la parte superior del padre.</summary>
    private static RectTransform FranjaSuperior(RectTransform rect, float distanciaArriba, float alto, float margenIzquierdo = 0f, float margenDerecho = 0f)
    {
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = new Vector2(1f, 1f);
        rect.pivot = new Vector2(0.5f, 1f);
        rect.offsetMin = new Vector2(margenIzquierdo, -(distanciaArriba + alto));
        rect.offsetMax = new Vector2(-margenDerecho, -distanciaArriba);
        return rect;
    }

    /// <summary>Franja horizontal de alto fijo pegada a la parte inferior del padre.</summary>
    private static RectTransform FranjaInferior(RectTransform rect, float distanciaAbajo, float alto, float margenIzquierdo = 0f, float margenDerecho = 0f)
    {
        rect.anchorMin = new Vector2(0f, 0f);
        rect.anchorMax = new Vector2(1f, 0f);
        rect.pivot = new Vector2(0.5f, 0f);
        rect.offsetMin = new Vector2(margenIzquierdo, distanciaAbajo);
        rect.offsetMax = new Vector2(-margenDerecho, distanciaAbajo + alto);
        return rect;
    }

    private static Image Imagen(RectTransform rect, Color color, bool bloqueaClics = true, Sprite sprite = null)
    {
        var imagen = rect.gameObject.AddComponent<Image>();
        imagen.sprite = sprite != null ? sprite : spritePanel;
        imagen.type = sprite == null || sprite == spritePanel ? Image.Type.Sliced : Image.Type.Simple;
        imagen.color = color;
        imagen.raycastTarget = bloqueaClics;
        return imagen;
    }

    /// <summary>
    /// Crea un texto que ocupa todo su padre. Con 'claveLoc' se le añade
    /// UI_TextoLocalizado para que salga en el idioma activo.
    /// </summary>
    private static TextMeshProUGUI Texto(string nombre, Transform padre, string contenido, float tamano,
        TextAlignmentOptions alineacion = TextAlignmentOptions.Center, Color? color = null, string claveLoc = null)
    {
        RectTransform rect = Estirar(Nodo(nombre, padre));
        var texto = rect.gameObject.AddComponent<TextMeshProUGUI>();

        texto.text = claveLoc != null ? Loc.T(claveLoc) : contenido;
        texto.fontSize = tamano;
        texto.alignment = alineacion;
        texto.color = color ?? TEXTO;
        texto.raycastTarget = false;
        texto.textWrappingMode = TextWrappingModes.Normal;
        texto.overflowMode = TextOverflowModes.Ellipsis;

        if (claveLoc != null)
        {
            Asignar(rect.gameObject.AddComponent<UI_TextoLocalizado>(), "clave", claveLoc);
        }

        return texto;
    }

    /// <summary>Crea un botón con fondo y un texto hijo. Devuelve el Button; su texto es el hijo "Texto".</summary>
    private static Button Boton(string nombre, Transform padre, string claveLoc, float tamanoTexto = 26f, Color? color = null, string textoFijo = null)
    {
        RectTransform rect = Nodo(nombre, padre);
        Image fondo = Imagen(rect, color ?? BOTON);

        var boton = rect.gameObject.AddComponent<Button>();
        boton.targetGraphic = fondo;

        // El fondo se oscurece un poco en reposo para que se note al pasar
        // el ratón, y bastante al estar desactivado.
        ColorBlock colores = boton.colors;
        colores.normalColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        colores.highlightedColor = Color.white;
        colores.pressedColor = new Color(0.65f, 0.65f, 0.65f, 1f);
        colores.selectedColor = new Color(0.88f, 0.88f, 0.88f, 1f);
        colores.disabledColor = new Color(0.4f, 0.4f, 0.4f, 0.55f);
        boton.colors = colores;

        Texto("Texto", rect, textoFijo ?? string.Empty, tamanoTexto, TextAlignmentOptions.Center, TEXTO, claveLoc);
        return boton;
    }

    private static TMP_Text TextoDe(Button boton)
    {
        return boton.GetComponentInChildren<TMP_Text>(true);
    }

    /// <summary>
    /// Crea una lista con scroll vertical que ocupa todo su padre y devuelve
    /// su contenedor (el Content), donde se instancian las tarjetas.
    /// </summary>
    private static RectTransform ListaConScroll(string nombre, RectTransform padre)
    {
        GameObject raiz = DefaultControls.CreateScrollView(recursosUi);
        raiz.name = nombre;
        PonerCapa(raiz, CAPA_UI);

        var rect = (RectTransform)raiz.transform;
        rect.SetParent(padre, false);
        Estirar(rect);

        var scroll = raiz.GetComponent<ScrollRect>();
        scroll.horizontal = false;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 45f;

        // Barra siempre visible: el modo "ocultar si no hace falta" activa y
        // desactiva la barra él solo también en el editor, y eso marcaba la
        // escena como modificada cada vez que se abría.
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.Permanent;

        if (scroll.horizontalScrollbar != null)
        {
            Object.DestroyImmediate(scroll.horizontalScrollbar.gameObject);
            scroll.horizontalScrollbar = null;
        }

        raiz.GetComponent<Image>().color = PANEL;

        // Barra de scroll discreta, y hueco reservado para ella a la derecha
        // del área visible para que nunca tape el contenido.
        const float ANCHO_BARRA = 12f;
        Scrollbar barra = scroll.verticalScrollbar;

        if (barra != null)
        {
            var rectBarra = (RectTransform)barra.transform;
            rectBarra.sizeDelta = new Vector2(ANCHO_BARRA, rectBarra.sizeDelta.y);
            barra.GetComponent<Image>().color = FONDO;

            if (barra.handleRect != null)
            {
                barra.handleRect.GetComponent<Image>().color = BOTON;
            }
        }

        if (scroll.viewport != null)
        {
            scroll.viewport.offsetMax = new Vector2(-(ANCHO_BARRA + 4f), 0f);
        }

        RectTransform contenido = scroll.content;
        contenido.name = "Contenedor";
        contenido.anchorMin = new Vector2(0f, 1f);
        contenido.anchorMax = new Vector2(1f, 1f);
        contenido.pivot = new Vector2(0.5f, 1f);
        contenido.sizeDelta = Vector2.zero;

        return contenido;
    }

    /// <summary>Hace que el contenedor apile a sus hijos en vertical, respetando el tamaño de cada uno.</summary>
    private static void ApilarEnVertical(RectTransform contenedor, float espacio = 8f, int margen = 10)
    {
        var grupo = contenedor.gameObject.AddComponent<VerticalLayoutGroup>();
        grupo.spacing = espacio;
        grupo.padding = new RectOffset(margen, margen, margen, margen);
        grupo.childAlignment = TextAnchor.UpperCenter;
        grupo.childControlWidth = false;
        grupo.childControlHeight = false;
        grupo.childForceExpandWidth = false;
        grupo.childForceExpandHeight = false;

        contenedor.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    /// <summary>Hace que el contenedor coloque a sus hijos en rejilla, todos con el tamaño de celda indicado.</summary>
    private static void ColocarEnRejilla(RectTransform contenedor, Vector2 celda, float espacio = 10f, int margen = 10)
    {
        var rejilla = contenedor.gameObject.AddComponent<GridLayoutGroup>();
        rejilla.cellSize = celda;
        rejilla.spacing = new Vector2(espacio, espacio);
        rejilla.padding = new RectOffset(margen, margen, margen, margen);
        rejilla.childAlignment = TextAnchor.UpperCenter;

        contenedor.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;
    }

    private static void PonerCapa(GameObject objeto, int capa)
    {
        objeto.layer = capa;

        foreach (Transform hijo in objeto.transform)
        {
            PonerCapa(hijo.gameObject, capa);
        }
    }

    /// <summary>Asigna un campo serializado ([SerializeField]) por su nombre.</summary>
    private static void Asignar(Object componente, string campo, object valor)
    {
        var serializado = new SerializedObject(componente);
        SerializedProperty propiedad = serializado.FindProperty(campo);

        if (propiedad == null)
        {
            Debug.LogError("ConstructorCliker: " + componente.GetType().Name + " no tiene el campo '" + campo + "'.");
            return;
        }

        switch (valor)
        {
            case Object referencia: propiedad.objectReferenceValue = referencia; break;
            case string texto: propiedad.stringValue = texto; break;
            case int entero: propiedad.intValue = entero; break;
            case float real: propiedad.floatValue = real; break;
            case bool logico: propiedad.boolValue = logico; break;
            case Color color: propiedad.colorValue = color; break;
            case null: propiedad.objectReferenceValue = null; break;
            default: Debug.LogError("ConstructorCliker: tipo no soportado para '" + campo + "'."); break;
        }

        serializado.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>Asigna un campo serializado que es una lista o arreglo de referencias.</summary>
    private static void AsignarLista(Object componente, string campo, IList<Object> valores)
    {
        var serializado = new SerializedObject(componente);
        SerializedProperty propiedad = serializado.FindProperty(campo);

        if (propiedad == null || !propiedad.isArray)
        {
            Debug.LogError("ConstructorCliker: " + componente.GetType().Name + " no tiene la lista '" + campo + "'.");
            return;
        }

        propiedad.arraySize = valores.Count;

        for (int i = 0; i < valores.Count; i++)
        {
            propiedad.GetArrayElementAtIndex(i).objectReferenceValue = valores[i];
        }

        serializado.ApplyModifiedPropertiesWithoutUndo();
    }

    private static T CargarPrimero<T>(string filtro) where T : Object
    {
        string[] guids = AssetDatabase.FindAssets(filtro, new[] { "Assets/Cliker" });
        return guids.Length > 0 ? AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guids[0])) : null;
    }

    private static List<Object> CargarTodos<T>(string filtro) where T : Object
    {
        var lista = new List<Object>();

        foreach (string guid in AssetDatabase.FindAssets(filtro, new[] { "Assets/Cliker" }))
        {
            T asset = AssetDatabase.LoadAssetAtPath<T>(AssetDatabase.GUIDToAssetPath(guid));

            if (asset != null)
            {
                lista.Add(asset);
            }
        }

        return lista;
    }

    private static T ComponenteDePrefab<T>(string ruta) where T : Component
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(ruta);

        if (prefab == null)
        {
            Debug.LogError("ConstructorCliker: no se encontró el prefab " + ruta);
            return null;
        }

        T componente = prefab.GetComponent<T>();

        if (componente == null)
        {
            Debug.LogError("ConstructorCliker: el prefab " + ruta + " no tiene el componente " + typeof(T).Name + ".");
        }

        return componente;
    }

    private static T Gestor<T>(Transform padre, string nombre) where T : Component
    {
        var objeto = new GameObject(nombre);
        objeto.transform.SetParent(padre, false);
        return objeto.AddComponent<T>();
    }
}
