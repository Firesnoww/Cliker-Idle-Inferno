using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_PanelGacha
///
/// Panel del gacha: los óbolos disponibles, los botones de tirar, el
/// resultado de la última tirada y la colección de aspectos con su botón de
/// equipar o quitar.
///
/// Los aspectos que el jugador todavía no ha conseguido aparecen ocultos
/// ("???") para que la colección muestre cuánto falta por descubrir.
///
/// No sortea ni guarda nada: todo lo hace Gestor_Gacha.
/// </summary>
public class UI_PanelGacha : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Header("Cabecera")]
    [Tooltip("Texto con los óbolos, las ranuras usadas y las garantías.")]
    [SerializeField] private TMP_Text textoResumen;

    [SerializeField] private Button botonTirarUna;
    [SerializeField] private Button botonTirarDiez;

    [Tooltip("Texto donde se lista lo que salió en la última tirada.")]
    [SerializeField] private TMP_Text textoResultado;

    [Header("Colección")]
    [SerializeField] private UI_TarjetaGenerica prefabTarjeta;
    [SerializeField] private RectTransform contenedor;

    [Header("Color de fondo de la tarjeta por rareza (Común, Raro, Épico, Legendario)")]
    [SerializeField] private Color[] coloresPorRareza =
    {
        new Color(0.30f, 0.30f, 0.32f, 1f),
        new Color(0.16f, 0.32f, 0.55f, 1f),
        new Color(0.42f, 0.20f, 0.58f, 1f),
        new Color(0.70f, 0.48f, 0.10f, 1f)
    };

    [Tooltip("Color de la tarjeta de un aspecto todavía no conseguido.")]
    [SerializeField] private Color colorSinDescubrir = new Color(0.12f, 0.12f, 0.13f, 1f);

    private const float SEGUNDOS_ENTRE_REFRESCOS = 0.2f;

    private readonly List<UI_TarjetaGenerica> tarjetas = new List<UI_TarjetaGenerica>();
    private bool hayQueReconstruir = true;
    private float tiempoHastaRefresco;
    private bool suscrito;

    /// <summary>True cuando ya se ha mostrado el resultado de alguna tirada en esta sesión.</summary>
    private bool hayResultado;

    private void Awake()
    {
        if (botonTirarUna != null)
        {
            botonTirarUna.onClick.AddListener(() => Tirar(1));
        }

        if (botonTirarDiez != null)
        {
            botonTirarDiez.onClick.AddListener(() => Tirar(10));
        }
    }

    private void OnEnable()
    {
        hayQueReconstruir = true;
        Loc.OnIdiomaCambio += PedirReconstruccion;
    }

    private void OnDisable()
    {
        Loc.OnIdiomaCambio -= PedirReconstruccion;
    }

    private void OnDestroy()
    {
        if (suscrito && contexto != null && contexto.Gacha != null)
        {
            contexto.Gacha.OnCambio -= PedirReconstruccion;
            contexto.Economia.Modificadores.OnCambio -= PedirReconstruccion;
        }
    }

    private void PedirReconstruccion()
    {
        hayQueReconstruir = true;
    }

    private void Update()
    {
        if (contexto == null || contexto.Gacha == null || contexto.Gacha.Catalogo == null || contexto.Economia == null)
        {
            return;
        }

        if (!suscrito)
        {
            suscrito = true;
            contexto.Gacha.OnCambio += PedirReconstruccion;

            // Las ranuras extra llegan como bonificación de prestigio.
            contexto.Economia.Modificadores.OnCambio += PedirReconstruccion;
        }

        if (hayQueReconstruir)
        {
            hayQueReconstruir = false;
            Reconstruir();
            tiempoHastaRefresco = 0f;
        }

        tiempoHastaRefresco -= Time.unscaledDeltaTime;

        if (tiempoHastaRefresco > 0f)
        {
            return;
        }

        tiempoHastaRefresco = SEGUNDOS_ENTRE_REFRESCOS;
        RefrescarCabecera();
    }

    private void RefrescarCabecera()
    {
        Gestor_Gacha gacha = contexto.Gacha;

        if (textoResumen != null)
        {
            string resumen = Loc.T("gacha.resumen", gacha.Obolos, gacha.Equipados.Count, gacha.RanurasTotales, gacha.AspectosDistintos, gacha.Catalogo.aspectos.Count);

            if (textoResumen.text != resumen)
            {
                textoResumen.text = resumen;
            }
        }

        if (botonTirarUna != null)
        {
            botonTirarUna.interactable = gacha.PuedeTirar(1);
        }

        if (botonTirarDiez != null)
        {
            botonTirarDiez.interactable = gacha.PuedeTirar(10);
        }
    }

    private void Tirar(int tiradas)
    {
        if (contexto == null || contexto.Gacha == null)
        {
            return;
        }

        List<ResultadoTirada> resultados = contexto.Gacha.Tirar(tiradas);

        if (textoResultado == null || resultados.Count == 0)
        {
            return;
        }

        var texto = new StringBuilder();

        foreach (ResultadoTirada resultado in resultados)
        {
            if (texto.Length > 0)
            {
                texto.Append('\n');
            }

            string nombre = Loc.TO("aspecto." + resultado.aspecto.id, resultado.aspecto.nombre);
            string rareza = Loc.T("rareza." + resultado.aspecto.rareza);
            string estado;

            if (resultado.obolosDevueltos > 0)
            {
                estado = Loc.T("gacha.resultado_devuelto", resultado.obolosDevueltos);
            }
            else if (resultado.esNuevo)
            {
                estado = Loc.T("gacha.resultado_nuevo");
            }
            else if (resultado.subioNivel)
            {
                estado = Loc.T("gacha.resultado_sube", resultado.nivel);
            }
            else
            {
                estado = Loc.T("gacha.resultado_copia");
            }

            texto.Append(Loc.T("gacha.resultado_linea", nombre, rareza, estado));
        }

        hayResultado = true;
        textoResultado.text = texto.ToString();
    }

    private void Reconstruir()
    {
        if (prefabTarjeta == null || contenedor == null)
        {
            return;
        }

        for (int i = 0; i < tarjetas.Count; i++)
        {
            if (tarjetas[i] != null)
            {
                Destroy(tarjetas[i].gameObject);
            }
        }

        tarjetas.Clear();

        if (!hayResultado && textoResultado != null)
        {
            textoResultado.text = Loc.T("gacha.resultado_vacio");
        }

        Gestor_Gacha gacha = contexto.Gacha;
        var ordenados = new List<DefinicionAspecto>(gacha.Catalogo.aspectos);

        // Primero los más raros; dentro de cada rareza, por ID.
        ordenados.Sort((a, b) => a.rareza != b.rareza ? b.rareza.CompareTo(a.rareza) : a.id.CompareTo(b.id));

        foreach (DefinicionAspecto aspecto in ordenados)
        {
            if (aspecto == null)
            {
                continue;
            }

            UI_TarjetaGenerica tarjeta = Instantiate(prefabTarjeta, contenedor);
            tarjeta.name = "Aspecto_" + aspecto.id;
            tarjetas.Add(tarjeta);

            int copias = gacha.ObtenerCopias(aspecto.id);
            string rareza = Loc.T("rareza." + aspecto.rareza);

            if (copias <= 0)
            {
                tarjeta.Configurar("???", rareza + " · " + Loc.T("pecado." + aspecto.pecado), Loc.T("gacha.sin_descubrir"), null, null);
                tarjeta.EstablecerColorFondo(colorSinDescubrir);
                continue;
            }

            int nivel = gacha.ObtenerNivel(aspecto.id);
            int siguiente = gacha.Catalogo.ObtenerCopiasParaSiguienteNivel(copias);
            bool equipado = gacha.EstaEquipado(aspecto.id);
            int idCapturado = aspecto.id;

            var efectos = new Modificador[aspecto.efectos != null ? aspecto.efectos.Length : 0];

            for (int i = 0; i < efectos.Length; i++)
            {
                efectos[i] = gacha.ObtenerEfectoANivel(aspecto.efectos[i], nivel);
            }

            string detalle = siguiente > 0
                ? Loc.T("gacha.nivel_copias", nivel, copias, siguiente)
                : Loc.T("gacha.nivel_maximo", nivel);

            if (equipado)
            {
                detalle = Loc.T("gacha.marca_equipado") + "  " + detalle;
            }

            tarjeta.Configurar(
                Loc.TO("aspecto." + aspecto.id, aspecto.nombre),
                rareza + " · " + Loc.T("pecado." + aspecto.pecado) + "\n" + DescriptorContenido.Describir(efectos),
                detalle,
                equipado ? Loc.T("gacha.quitar") : Loc.T("gacha.equipar"),
                () =>
                {
                    if (contexto.Gacha.EstaEquipado(idCapturado))
                    {
                        contexto.Gacha.Desequipar(idCapturado);
                    }
                    else
                    {
                        contexto.Gacha.Equipar(idCapturado);
                    }
                });

            tarjeta.EstablecerIcono(aspecto.icono);
            tarjeta.EstablecerInteractuable(equipado || gacha.Equipados.Count < gacha.RanurasTotales);

            int indiceColor = (int)aspecto.rareza;

            if (coloresPorRareza != null && indiceColor < coloresPorRareza.Length)
            {
                tarjeta.EstablecerColorFondo(coloresPorRareza[indiceColor]);
            }
        }
    }
}
