using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestor_Feedback
///
/// Traduce lo que pasa en el juego a respuesta para el jugador: sonidos,
/// avisos en pantalla y la ventana de "Mientras no estabas...".
///
/// Existe para que NINGÚN sistema de juego conozca el audio ni la interfaz:
/// la economía, los logros o el gacha solo disparan sus eventos, y este
/// componente es el único que los escucha para darles sonido y texto. Quitar
/// este objeto de la escena deja el juego funcionando igual, solo que mudo.
/// </summary>
public class Gestor_Feedback : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Tooltip("Avisos breves en pantalla. Opcional.")]
    [SerializeField] private UI_Toasts toasts;

    [Tooltip("Ventana emergente, para el resumen de progreso con el juego cerrado. Opcional.")]
    [SerializeField] private UI_Popup popup;

    private void Start()
    {
        if (contexto == null)
        {
            Debug.LogError("Gestor_Feedback: falta asignar el contexto.", this);
            return;
        }

        if (contexto.Economia != null)
        {
            contexto.Economia.OnClickManual += AlHacerClic;
            contexto.Economia.OnCompraRealizada += AlComprar;
        }

        if (contexto.Mejoras != null) { contexto.Mejoras.OnMejoraComprada += AlComprarMejora; }
        if (contexto.Logros != null) { contexto.Logros.OnLogroObtenido += AlObtenerLogro; }
        if (contexto.Eventos != null) { contexto.Eventos.OnEventoResuelto += AlResolverEvento; }
        if (contexto.Gacha != null) { contexto.Gacha.OnTirada += AlTirarGacha; }
        if (contexto.Prestigio != null) { contexto.Prestigio.OnRenacer += AlRenacer; }
        if (contexto.Offline != null) { contexto.Offline.OnProgresoOffline += AlVolverDeAusencia; }
        if (contexto.Guardado != null) { contexto.Guardado.OnGuardadoCompletado += AlGuardar; }
    }

    private void OnDestroy()
    {
        if (contexto == null)
        {
            return;
        }

        if (contexto.Economia != null)
        {
            contexto.Economia.OnClickManual -= AlHacerClic;
            contexto.Economia.OnCompraRealizada -= AlComprar;
        }

        if (contexto.Mejoras != null) { contexto.Mejoras.OnMejoraComprada -= AlComprarMejora; }
        if (contexto.Logros != null) { contexto.Logros.OnLogroObtenido -= AlObtenerLogro; }
        if (contexto.Eventos != null) { contexto.Eventos.OnEventoResuelto -= AlResolverEvento; }
        if (contexto.Gacha != null) { contexto.Gacha.OnTirada -= AlTirarGacha; }
        if (contexto.Prestigio != null) { contexto.Prestigio.OnRenacer -= AlRenacer; }
        if (contexto.Offline != null) { contexto.Offline.OnProgresoOffline -= AlVolverDeAusencia; }
        if (contexto.Guardado != null) { contexto.Guardado.OnGuardadoCompletado -= AlGuardar; }
    }

    private void Sonar(Sonido sonido)
    {
        if (contexto.Sonido != null)
        {
            contexto.Sonido.Reproducir(sonido);
        }
    }

    private void Avisar(string mensaje)
    {
        if (toasts != null)
        {
            toasts.Mostrar(mensaje);
        }
    }

    private void AlHacerClic(double agonia) => Sonar(Sonido.Click);

    private void AlComprar() => Sonar(Sonido.Compra);

    private void AlComprarMejora(DefinicionMejora mejora) => Sonar(Sonido.Mejora);

    private void AlObtenerLogro(DefinicionLogro logro)
    {
        Sonar(Sonido.Logro);
        Avisar(Loc.T("aviso.logro", Loc.TO("logro." + logro.id, logro.nombre)));
    }

    private void AlResolverEvento(TipoEvento tipo, double cantidad)
    {
        Sonar(Sonido.Evento);

        string valor = tipo == TipoEvento.Botin
            ? FormateadorNumeros.FormatearNumero(cantidad, 2)
            : tipo == TipoEvento.Obolo
                ? ((int)cantidad).ToString()
                : FormateadorNumeros.FormatearTiempo(cantidad);

        Avisar(Loc.T("evento." + tipo + ".aviso", valor));
    }

    private void AlTirarGacha(IReadOnlyList<ResultadoTirada> resultados) => Sonar(Sonido.Gacha);

    private void AlRenacer(double almasGanadas)
    {
        Sonar(Sonido.Renacer);
        Avisar(Loc.T("aviso.renacer", FormateadorNumeros.FormatearNumero(almasGanadas, 1)));
    }

    private void AlVolverDeAusencia(double segundos, double agoniaGanada)
    {
        if (popup == null)
        {
            Avisar(Loc.T("offline.aviso_corto", FormateadorNumeros.FormatearNumero(agoniaGanada, 2)));
            return;
        }

        popup.Mostrar(
            Loc.T("offline.titulo"),
            Loc.T("offline.mensaje", FormateadorNumeros.FormatearTiempo(segundos), FormateadorNumeros.FormatearNumero(agoniaGanada, 2)),
            Loc.T("ui.aceptar"),
            null,
            false);
    }

    private void AlGuardar(bool exito)
    {
        // Los autoguardados correctos no se anuncian (ocurren cada minuto);
        // un fallo sí, porque el jugador debe saber que no se está guardando.
        if (!exito)
        {
            Sonar(Sonido.Error);
            Avisar(Loc.T("aviso.guardado_error"));
        }
    }
}
