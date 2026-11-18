using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// UI_PanelMejorasGenerales
///
/// Lista de las mejoras GENERALES disponibles (las de CatalogoMejoras):
/// muestra las que ya se revelaron y todavía no se han comprado, de la más
/// barata a la más cara, usando el prefab de tarjeta genérica.
///
/// Es el equivalente de UI_PanelMejorasProduccion, que sigue ocupándose de
/// las mejoras locales de cada edificio.
///
/// La lista solo se reconstruye cuando cambia qué mejoras hay (evento de
/// Gestor_Mejoras) o el idioma. Cada pocos décimas de segundo solo se revisa
/// si cada botón debe estar activo, porque depende de la Agonía actual.
/// </summary>
public class UI_PanelMejorasGenerales : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Tooltip("Prefab de tarjeta genérica con el que se crea cada mejora.")]
    [SerializeField] private UI_TarjetaGenerica prefabTarjeta;

    [Tooltip("Contenedor de la lista (el Content del ScrollRect).")]
    [SerializeField] private RectTransform contenedor;

    private const float SEGUNDOS_ENTRE_REFRESCOS = 0.15f;

    private readonly List<KeyValuePair<DefinicionMejora, UI_TarjetaGenerica>> tarjetas = new List<KeyValuePair<DefinicionMejora, UI_TarjetaGenerica>>();
    private bool hayQueReconstruir = true;
    private float tiempoHastaRefresco;
    private bool suscrito;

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
        if (suscrito && contexto != null && contexto.Mejoras != null)
        {
            contexto.Mejoras.OnCambio -= PedirReconstruccion;
            contexto.Economia.Modificadores.OnCambio -= PedirReconstruccion;
        }
    }

    private void PedirReconstruccion()
    {
        hayQueReconstruir = true;
    }

    private void Update()
    {
        if (contexto == null || contexto.Mejoras == null || contexto.Economia == null || prefabTarjeta == null || contenedor == null)
        {
            return;
        }

        if (!suscrito)
        {
            suscrito = true;
            contexto.Mejoras.OnCambio += PedirReconstruccion;

            // Un descuento en mejoras cambia el costo que muestran las tarjetas.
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

        for (int i = 0; i < tarjetas.Count; i++)
        {
            tarjetas[i].Value.EstablecerInteractuable(contexto.Economia.PuedeComprar(contexto.Mejoras.ObtenerCosto(tarjetas[i].Key)));
        }
    }

    private void Reconstruir()
    {
        for (int i = 0; i < tarjetas.Count; i++)
        {
            if (tarjetas[i].Value != null)
            {
                Destroy(tarjetas[i].Value.gameObject);
            }
        }

        tarjetas.Clear();

        var disponibles = new List<DefinicionMejora>();

        foreach (DefinicionMejora mejora in contexto.Mejoras.Catalogo)
        {
            if (contexto.Mejoras.EstaDisponible(mejora))
            {
                disponibles.Add(mejora);
            }
        }

        disponibles.Sort((a, b) => a.costo.CompareTo(b.costo));

        foreach (DefinicionMejora mejora in disponibles)
        {
            DefinicionMejora capturada = mejora;
            UI_TarjetaGenerica tarjeta = Instantiate(prefabTarjeta, contenedor);
            tarjeta.name = "Mejora_" + mejora.id;

            tarjeta.Configurar(
                Loc.TO("mejora." + mejora.id, mejora.nombre),
                DescriptorContenido.Describir(mejora.efectos),
                null,
                Loc.T("ui.comprar_por", FormateadorNumeros.FormatearNumero(contexto.Mejoras.ObtenerCosto(mejora), 2)),
                () => contexto.Mejoras.Comprar(capturada));

            tarjeta.EstablecerIcono(mejora.icono);
            tarjetas.Add(new KeyValuePair<DefinicionMejora, UI_TarjetaGenerica>(mejora, tarjeta));
        }
    }
}
