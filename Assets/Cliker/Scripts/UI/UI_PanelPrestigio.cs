using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_PanelPrestigio
///
/// Panel de prestigio: cuántas almas tiene el jugador, qué bono le dan,
/// cuántas ganaría si renaciera ahora, el botón de Renacer (con
/// confirmación) y la tienda de mejoras permanentes que se compran con almas.
///
/// No calcula nada: todo lo lee de Gestor_Prestigio.
/// </summary>
public class UI_PanelPrestigio : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Header("Resumen")]
    [Tooltip("Texto con las almas, el bono actual y lo que se ganaría al renacer.")]
    [SerializeField] private TMP_Text textoResumen;

    [SerializeField] private Button botonRenacer;
    [SerializeField] private TMP_Text textoBotonRenacer;

    [Tooltip("Ventana de confirmación. Si se deja vacía, renacer no pide confirmación.")]
    [SerializeField] private UI_Popup popup;

    [Header("Mejoras permanentes")]
    [SerializeField] private UI_TarjetaGenerica prefabTarjeta;
    [SerializeField] private RectTransform contenedor;

    private const float SEGUNDOS_ENTRE_REFRESCOS = 0.2f;

    private readonly List<KeyValuePair<DefinicionMejoraPrestigio, UI_TarjetaGenerica>> tarjetas = new List<KeyValuePair<DefinicionMejoraPrestigio, UI_TarjetaGenerica>>();
    private bool hayQueReconstruir = true;
    private float tiempoHastaRefresco;
    private bool suscrito;

    private void Awake()
    {
        if (botonRenacer != null)
        {
            botonRenacer.onClick.AddListener(PedirRenacer);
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
        if (suscrito && contexto != null && contexto.Prestigio != null)
        {
            contexto.Prestigio.OnCambio -= PedirReconstruccion;
        }
    }

    private void PedirReconstruccion()
    {
        hayQueReconstruir = true;
    }

    private void Update()
    {
        if (contexto == null || contexto.Prestigio == null || contexto.Prestigio.Configuracion == null)
        {
            return;
        }

        if (!suscrito)
        {
            suscrito = true;
            contexto.Prestigio.OnCambio += PedirReconstruccion;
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
        RefrescarResumen();

        for (int i = 0; i < tarjetas.Count; i++)
        {
            DefinicionMejoraPrestigio mejora = tarjetas[i].Key;
            tarjetas[i].Value.EstablecerInteractuable(!contexto.Prestigio.EstaAlMaximo(mejora) && contexto.Prestigio.AlmasDisponibles >= contexto.Prestigio.ObtenerCosto(mejora));
        }
    }

    private void RefrescarResumen()
    {
        Gestor_Prestigio prestigio = contexto.Prestigio;
        double ganables = prestigio.ObtenerAlmasGanables();

        if (textoResumen != null)
        {
            string resumen = Loc.T("prestigio.resumen",
                FormateadorNumeros.FormatearNumero(prestigio.AlmasDisponibles, 1),
                FormateadorNumeros.FormatearNumero(prestigio.AlmasTotales, 1),
                FormateadorNumeros.FormatearNumero((prestigio.MultiplicadorPorAlmas - 1d) * 100d, 1),
                prestigio.VecesPrestigio,
                FormateadorNumeros.FormatearNumero(ganables, 1),
                FormateadorNumeros.FormatearNumero(prestigio.ObtenerAgoniaParaSiguienteAlma(), 2));

            if (textoResumen.text != resumen)
            {
                textoResumen.text = resumen;
            }
        }

        if (botonRenacer != null)
        {
            botonRenacer.interactable = ganables >= 1d;
        }

        if (textoBotonRenacer != null)
        {
            string etiqueta = ganables >= 1d
                ? Loc.T("prestigio.boton_renacer", FormateadorNumeros.FormatearNumero(ganables, 1))
                : Loc.T("prestigio.boton_renacer_bloqueado");

            if (textoBotonRenacer.text != etiqueta)
            {
                textoBotonRenacer.text = etiqueta;
            }
        }
    }

    private void PedirRenacer()
    {
        if (contexto == null || contexto.Prestigio == null || !contexto.Prestigio.PuedeRenacer())
        {
            return;
        }

        if (popup == null)
        {
            contexto.Prestigio.Renacer();
            return;
        }

        popup.Mostrar(
            Loc.T("prestigio.confirmar_titulo"),
            Loc.T("prestigio.confirmar_mensaje", FormateadorNumeros.FormatearNumero(contexto.Prestigio.ObtenerAlmasGanables(), 1)),
            Loc.T("prestigio.confirmar_aceptar"),
            () => contexto.Prestigio.Renacer(),
            true);
    }

    private void Reconstruir()
    {
        if (prefabTarjeta == null || contenedor == null)
        {
            return;
        }

        for (int i = 0; i < tarjetas.Count; i++)
        {
            if (tarjetas[i].Value != null)
            {
                Destroy(tarjetas[i].Value.gameObject);
            }
        }

        tarjetas.Clear();

        foreach (DefinicionMejoraPrestigio mejora in contexto.Prestigio.Configuracion.mejoras)
        {
            if (mejora == null)
            {
                continue;
            }

            DefinicionMejoraPrestigio capturada = mejora;
            int nivel = contexto.Prestigio.ObtenerNivel(mejora);
            bool alMaximo = contexto.Prestigio.EstaAlMaximo(mejora);

            UI_TarjetaGenerica tarjeta = Instantiate(prefabTarjeta, contenedor);
            tarjeta.name = "MejoraPrestigio_" + mejora.id;

            tarjeta.Configurar(
                Loc.TO("prestigio." + mejora.id, mejora.nombre),
                Loc.T("prestigio.por_nivel", DescriptorContenido.Describir(mejora.efecto)),
                Loc.T("ui.nivel_de", nivel, mejora.nivelMaximo),
                alMaximo ? Loc.T("ui.maximo") : Loc.T("prestigio.comprar_por", FormateadorNumeros.FormatearNumero(contexto.Prestigio.ObtenerCosto(mejora), 1)),
                () => contexto.Prestigio.ComprarMejora(capturada));

            tarjeta.EstablecerIcono(mejora.icono);
            tarjetas.Add(new KeyValuePair<DefinicionMejoraPrestigio, UI_TarjetaGenerica>(mejora, tarjeta));
        }
    }
}
