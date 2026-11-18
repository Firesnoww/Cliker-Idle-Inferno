using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// UI_PanelLogros
///
/// Lista de todos los logros del juego: los conseguidos resaltados y los
/// pendientes apagados, cada uno con lo que pide. La cabecera muestra
/// cuántos se llevan y el bono de producción que suman.
///
/// No concede nada: eso lo hace Gestor_Logros.
/// </summary>
public class UI_PanelLogros : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Tooltip("Texto de cabecera: logros conseguidos y bono total.")]
    [SerializeField] private TMP_Text textoResumen;

    [SerializeField] private UI_TarjetaGenerica prefabTarjeta;
    [SerializeField] private RectTransform contenedor;

    [SerializeField] private Color colorObtenido = new Color(0.55f, 0.38f, 0.10f, 1f);
    [SerializeField] private Color colorPendiente = new Color(0.16f, 0.15f, 0.16f, 1f);

    private readonly List<UI_TarjetaGenerica> tarjetas = new List<UI_TarjetaGenerica>();
    private bool hayQueReconstruir = true;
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
        if (suscrito && contexto != null && contexto.Logros != null)
        {
            contexto.Logros.OnCambio -= PedirReconstruccion;
        }
    }

    private void PedirReconstruccion()
    {
        hayQueReconstruir = true;
    }

    private void Update()
    {
        if (contexto == null || contexto.Logros == null || contexto.Logros.Catalogo == null)
        {
            return;
        }

        if (!suscrito)
        {
            suscrito = true;
            contexto.Logros.OnCambio += PedirReconstruccion;
        }

        if (hayQueReconstruir)
        {
            hayQueReconstruir = false;
            Reconstruir();
        }
    }

    private void Reconstruir()
    {
        Gestor_Logros logros = contexto.Logros;

        if (textoResumen != null)
        {
            textoResumen.text = Loc.T("logros.resumen",
                logros.CantidadObtenidos,
                logros.CantidadTotal,
                FormateadorNumeros.FormatearNumero(logros.CantidadObtenidos * logros.Catalogo.bonoProduccionPorLogro * 100d, 1));
        }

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

        foreach (DefinicionLogro logro in logros.Catalogo.logros)
        {
            if (logro == null)
            {
                continue;
            }

            bool obtenido = logros.EstaObtenido(logro.id);

            UI_TarjetaGenerica tarjeta = Instantiate(prefabTarjeta, contenedor);
            tarjeta.name = "Logro_" + logro.id;

            tarjeta.Configurar(
                Loc.TO("logro." + logro.id, logro.nombre),
                DescriptorContenido.Describir(logro.condicion),
                obtenido ? Loc.T("logros.conseguido") : null,
                null,
                null);

            tarjeta.EstablecerIcono(logro.icono);
            tarjeta.EstablecerColorFondo(obtenido ? colorObtenido : colorPendiente);
            tarjetas.Add(tarjeta);
        }
    }
}
