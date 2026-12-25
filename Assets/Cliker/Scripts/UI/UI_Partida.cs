using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_Partida
///
/// Lo que la partida del roguelite muestra fuera del panel de finanzas:
/// - Tres líneas de resumen siempre visibles (Círculo y ciclo, Tributo
///   próximo, neto y deuda).
/// - El botón de pausa.
/// - El aviso de quiebra: pausa la partida y lo explica.
/// - La pantalla de fin de partida, con el resultado y el botón para
///   empezar una administración nueva.
/// </summary>
public class UI_Partida : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;
    [SerializeField] private UI_Popup popup;
    [SerializeField] private UI_Toasts toasts;

    [Header("Resumen siempre visible")]
    [SerializeField] private TMP_Text textoCirculo;
    [SerializeField] private TMP_Text textoTributo;
    [SerializeField] private TMP_Text textoNeto;

    [Header("Pausa")]
    [SerializeField] private Button botonPausa;
    [SerializeField] private TMP_Text textoBotonPausa;

    [SerializeField, Min(0.05f)] private float segundosEntreRefrescos = 0.2f;

    private float siguienteRefresco;
    private bool pantallaFinalMostrada;

    private Gestor_Partida Partida => contexto != null ? contexto.Partida : null;

    private void Start()
    {
        if (Partida == null)
        {
            Debug.LogError("UI_Partida: falta el contexto o no hay Gestor_Partida.", this);
            enabled = false;
            return;
        }

        if (botonPausa != null)
        {
            botonPausa.onClick.AddListener(() => Partida.Pausada = !Partida.Pausada);
        }

        Partida.OnCierreDeCiclo += AlCerrarCiclo;
        Partida.OnAvisoDeQuiebra += AlAvisarQuiebra;
        Partida.OnPartidaTerminada += AlTerminar;
        Partida.OnPartidaNueva += AlEmpezar;
        Partida.OnCirculoCambio += AlCambiarDeCirculo;
    }

    private void OnDestroy()
    {
        if (Partida == null)
        {
            return;
        }

        Partida.OnCierreDeCiclo -= AlCerrarCiclo;
        Partida.OnAvisoDeQuiebra -= AlAvisarQuiebra;
        Partida.OnPartidaTerminada -= AlTerminar;
        Partida.OnPartidaNueva -= AlEmpezar;
        Partida.OnCirculoCambio -= AlCambiarDeCirculo;
    }

    private void Update()
    {
        // Si el juego se abrió con una partida ya terminada, se muestra su resultado.
        if (!pantallaFinalMostrada && Partida.Terminada)
        {
            MostrarPantallaFinal(Partida.Motor.Resultado);
        }

        if (Time.unscaledTime < siguienteRefresco)
        {
            return;
        }

        siguienteRefresco = Time.unscaledTime + segundosEntreRefrescos;
        Refrescar();
    }

    private static string N(double valor)
    {
        return FormateadorNumeros.FormatearNumero(valor, 2);
    }

    private void Refrescar()
    {
        MotorPartida motor = Partida.Motor;

        if (textoCirculo != null)
        {
            textoCirculo.text = Loc.T("partida.linea_circulo", motor.Circulo + 1, motor.Ciclo, FormateadorNumeros.FormatearTiempo(motor.SegundosParaElCierre));
        }

        if (textoTributo != null)
        {
            bool alcanza = motor.ReservasProyectadasAlCierre >= 0d;
            string linea = Loc.T("partida.linea_tributo", N(motor.TributoProximo));
            textoTributo.text = alcanza ? linea : "<color=#FF6B5B>" + linea + "</color>";
        }

        if (textoNeto != null)
        {
            double neto = motor.NetoOperativoPorSegundo;
            string linea = Loc.T(neto < 0d ? "partida.linea_neto_negativo" : "partida.linea_neto", N(System.Math.Abs(neto)));

            if (motor.Deuda > 0d)
            {
                linea += "   " + Loc.T("partida.linea_deuda", N(motor.Deuda));
            }

            textoNeto.text = linea;
        }

        if (textoBotonPausa != null)
        {
            textoBotonPausa.text = Loc.T(Partida.Pausada ? "partida.reanudar" : "partida.pausar");
        }

        if (botonPausa != null)
        {
            botonPausa.interactable = !Partida.Terminada;
        }
    }

    private void AlCerrarCiclo()
    {
        if (toasts != null && !Partida.Motor.AvisoDeQuiebra)
        {
            toasts.Mostrar(Loc.T("partida.aviso_cierre", Partida.Motor.Ciclo - 1, N(Partida.Motor.Libro.EnCicloAnterior(CategoriaFinanzas.Tributo))));
        }
    }

    private void AlCambiarDeCirculo()
    {
        if (toasts != null)
        {
            toasts.Mostrar(Loc.T("partida.aviso_circulo", Partida.Motor.Circulo + 1));
        }
    }

    private void AlAvisarQuiebra()
    {
        if (popup == null)
        {
            return;
        }

        // Se detiene el tiempo para que el aviso deje margen real de reacción.
        Partida.Pausada = true;

        popup.Mostrar(
            Loc.T("partida.quiebra_titulo"),
            Loc.T("partida.quiebra_mensaje", N(Partida.Motor.Deuda), N(Partida.Motor.LimiteDeCredito)),
            Loc.T("partida.quiebra_aceptar"),
            () => Partida.Pausada = false,
            false);
    }

    private void AlTerminar(ResultadoPartida resultado)
    {
        MostrarPantallaFinal(resultado);
    }

    private void AlEmpezar()
    {
        pantallaFinalMostrada = false;
    }

    private void MostrarPantallaFinal(ResultadoPartida resultado)
    {
        pantallaFinalMostrada = true;

        if (popup == null)
        {
            return;
        }

        popup.Mostrar(
            Loc.T("partida.fin_titulo." + resultado.causa),
            Loc.T("partida.fin_mensaje",
                resultado.circuloAlcanzado,
                resultado.ciclosCompletados,
                FormateadorNumeros.FormatearTiempo(resultado.segundosJugados),
                N(resultado.tributoTotalPagado),
                resultado.legadoObtenido,
                Partida.Legado),
            Loc.T("partida.fin_aceptar"),
            () => Partida.NuevaPartida(),
            false);
    }
}
