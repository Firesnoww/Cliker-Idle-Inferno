using System;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_PanelFinanzas
///
/// Pestaña de finanzas del roguelite. Muestra en todo momento:
/// - Reservas, producción, mantenimiento, intereses y neto por segundo.
/// - Círculo, ciclo, tiempo hasta el cierre, Tributo próximo y proyección.
/// - Deuda y límite de crédito.
/// - El desglose del último ciclo cerrado, por categoría.
/// - La lista de edificios con su producción y mantenimiento, para
///   suspenderlos o venderlos.
///
/// Y permite pedir crédito, pagar deuda, expandirse y abdicar.
///
/// Todo lo lee de Gestor_Partida y su libro mayor: no calcula economía.
/// </summary>
public class UI_PanelFinanzas : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Header("Textos")]
    [SerializeField] private TMP_Text textoResumen;
    [SerializeField] private TMP_Text textoUltimoCiclo;

    [Header("Acciones")]
    [SerializeField] private Button botonPrestamo;
    [SerializeField] private TMP_Text textoBotonPrestamo;
    [SerializeField] private Button botonAmortizar;
    [SerializeField] private Button botonExpandir;
    [SerializeField] private TMP_Text textoBotonExpandir;
    [SerializeField] private Button botonAbdicar;
    [SerializeField] private UI_Popup popup;

    [Header("Lista de activos")]
    [SerializeField] private UI_FilaActivo prefabFila;
    [SerializeField] private RectTransform contenedor;

    [Tooltip("Parte del límite de crédito que se pide con cada pulsación del botón de préstamo.")]
    [SerializeField, Range(0.05f, 1f)] private float fraccionDelPrestamo = 0.25f;

    [SerializeField, Min(0.05f)] private float segundosEntreRefrescos = 0.25f;

    private readonly List<UI_FilaActivo> filas = new List<UI_FilaActivo>();
    private readonly StringBuilder constructor = new StringBuilder(512);
    private float siguienteRefresco;

    private static readonly CategoriaFinanzas[] OrdenDelDesglose =
    {
        CategoriaFinanzas.Produccion, CategoriaFinanzas.Clic, CategoriaFinanzas.Eventos, CategoriaFinanzas.OtrosIngresos,
        CategoriaFinanzas.VentaDeActivos, CategoriaFinanzas.Credito,
        CategoriaFinanzas.Mantenimiento, CategoriaFinanzas.Tributo, CategoriaFinanzas.Intereses, CategoriaFinanzas.OtrosGastos,
        CategoriaFinanzas.Compras, CategoriaFinanzas.Expansion, CategoriaFinanzas.PagoDeDeuda
    };

    private Gestor_Partida Partida => contexto != null ? contexto.Partida : null;

    private void Start()
    {
        if (Partida == null)
        {
            Debug.LogError("UI_PanelFinanzas: falta el contexto o no hay Gestor_Partida.", this);
            enabled = false;
            return;
        }

        if (botonPrestamo != null) { botonPrestamo.onClick.AddListener(PedirPrestamo); }
        if (botonAmortizar != null) { botonAmortizar.onClick.AddListener(() => Partida.AmortizarTodo()); }
        if (botonExpandir != null) { botonExpandir.onClick.AddListener(ConfirmarExpansion); }
        if (botonAbdicar != null) { botonAbdicar.onClick.AddListener(ConfirmarAbdicacion); }

        Partida.OnCambio += Refrescar;
        Partida.OnCirculoCambio += Refrescar;
        Loc.OnIdiomaCambio += Refrescar;
    }

    private void OnDestroy()
    {
        if (Partida != null)
        {
            Partida.OnCambio -= Refrescar;
            Partida.OnCirculoCambio -= Refrescar;
        }

        Loc.OnIdiomaCambio -= Refrescar;
    }

    private void OnEnable()
    {
        siguienteRefresco = 0f;
    }

    private void Update()
    {
        if (Time.unscaledTime < siguienteRefresco)
        {
            return;
        }

        siguienteRefresco = Time.unscaledTime + segundosEntreRefrescos;
        Refrescar();
    }

    private void Refrescar()
    {
        if (Partida == null || !isActiveAndEnabled)
        {
            return;
        }

        EscribirResumen();
        EscribirUltimoCiclo();
        ActualizarBotones();
        ActualizarFilas();
    }

    // ------------------------------------------------------------------ textos

    private static string N(double valor)
    {
        return FormateadorNumeros.FormatearNumero(valor, 2);
    }

    private static string Porcentaje(double fraccion)
    {
        return (fraccion * 100d).ToString("0.#") + " %";
    }

    private void EscribirResumen()
    {
        if (textoResumen == null)
        {
            return;
        }

        MotorPartida motor = Partida.Motor;
        double produccion = Partida.ProduccionPorSegundo;
        double mantenimiento = Partida.MantenimientoPorSegundo;
        double intereses = motor.InteresPorSegundo;
        double neto = motor.NetoOperativoPorSegundo;
        double proyeccion = motor.ReservasProyectadasAlCierre;

        constructor.Length = 0;
        constructor.Append("<b>").Append(Loc.T("finanzas.reservas", N(Partida.Reservas))).Append("</b>\n");
        constructor.Append(Loc.T("finanzas.produccion", N(produccion))).Append('\n');
        constructor.Append(Loc.T("finanzas.mantenimiento", N(mantenimiento), produccion > 0d ? Porcentaje(mantenimiento / produccion) : "—")).Append('\n');

        if (intereses > 0d)
        {
            constructor.Append(Loc.T("finanzas.intereses", N(intereses))).Append('\n');
        }

        constructor.Append("<b>").Append(Loc.T(neto < 0d ? "finanzas.neto_negativo" : "finanzas.neto", N(Math.Abs(neto)))).Append("</b>\n\n");

        constructor.Append("<b>").Append(Loc.T("finanzas.circulo_ciclo", motor.Circulo + 1, motor.CantidadDeCirculos, motor.Ciclo)).Append("</b>\n");
        constructor.Append(Loc.T("finanzas.cierre_en", FormateadorNumeros.FormatearTiempo(motor.SegundosParaElCierre))).Append('\n');
        constructor.Append(Loc.T("finanzas.tributo", N(motor.TributoProximo), Porcentaje(motor.TasaDeTributo))).Append('\n');
        constructor.Append(proyeccion >= 0d
            ? Loc.T("finanzas.proyeccion_ok", N(proyeccion))
            : "<color=#FF6B5B>" + Loc.T("finanzas.proyeccion_mal", N(-proyeccion)) + "</color>").Append("\n\n");

        constructor.Append(Loc.T("finanzas.deuda", N(motor.Deuda), N(motor.LimiteDeCredito))).Append('\n');

        if (motor.AvisoDeQuiebra)
        {
            constructor.Append("<color=#FF6B5B><b>").Append(Loc.T("finanzas.aviso_quiebra")).Append("</b></color>\n");
        }

        constructor.Append('\n').Append(Loc.T("finanzas.legado", Partida.Legado));

        textoResumen.text = constructor.ToString();
    }

    private void EscribirUltimoCiclo()
    {
        if (textoUltimoCiclo == null)
        {
            return;
        }

        LibroMayor libro = Partida.Motor.Libro;

        constructor.Length = 0;
        constructor.Append("<b>").Append(Loc.T("finanzas.ultimo_ciclo")).Append("</b>\n");

        bool hayAlgo = false;

        for (int i = 0; i < OrdenDelDesglose.Length; i++)
        {
            CategoriaFinanzas categoria = OrdenDelDesglose[i];
            double monto = libro.EnCicloAnterior(categoria);

            if (monto <= 0d)
            {
                continue;
            }

            hayAlgo = true;
            constructor.Append(LibroMayor.EsEntrada(categoria) ? "+ " : "− ")
                       .Append(Loc.T("finanzas.categoria." + categoria))
                       .Append(": ").Append(N(monto)).Append('\n');
        }

        if (!hayAlgo)
        {
            constructor.Append(Loc.T("finanzas.sin_ciclo_cerrado"));
        }

        textoUltimoCiclo.text = constructor.ToString();
    }

    private void ActualizarBotones()
    {
        MotorPartida motor = Partida.Motor;
        bool enCurso = !Partida.Terminada;

        if (botonPrestamo != null)
        {
            botonPrestamo.interactable = enCurso && motor.CreditoDisponible > 0d;
        }

        if (textoBotonPrestamo != null)
        {
            textoBotonPrestamo.text = Loc.T("finanzas.pedir_prestamo", N(MontoDelPrestamo()));
        }

        if (botonAmortizar != null)
        {
            botonAmortizar.interactable = enCurso && motor.Deuda > 0d && Partida.Reservas > 0d;
        }

        if (botonExpandir != null)
        {
            botonExpandir.interactable = motor.PuedeExpandir;
        }

        if (textoBotonExpandir != null)
        {
            textoBotonExpandir.text = Loc.T(motor.EsUltimoCirculo ? "finanzas.conquistar" : "finanzas.expandir",
                N(motor.CostoDeExpansion), Partida.TotalDeEdificios, motor.EdificiosParaExpandir);
        }

        if (botonAbdicar != null)
        {
            botonAbdicar.interactable = enCurso;
        }
    }

    // ------------------------------------------------------------------ lista de activos

    private void ActualizarFilas()
    {
        if (prefabFila == null || contenedor == null || contexto.Economia == null)
        {
            return;
        }

        IReadOnlyList<Productor> productores = contexto.Economia.ProductoresRegistrados;
        int usadas = 0;

        for (int i = 0; i < productores.Count; i++)
        {
            Productor productor = productores[i];

            if (productor.CantidadEdificios <= 0)
            {
                continue;
            }

            if (usadas >= filas.Count)
            {
                filas.Add(Instantiate(prefabFila, contenedor));
            }

            UI_FilaActivo fila = filas[usadas];

            if (!fila.gameObject.activeSelf)
            {
                fila.gameObject.SetActive(true);
            }

            if (fila.Productor != productor)
            {
                fila.Configurar(productor, Partida);
            }
            else
            {
                fila.Refrescar();
            }

            usadas++;
        }

        for (int i = usadas; i < filas.Count; i++)
        {
            if (filas[i].gameObject.activeSelf)
            {
                filas[i].gameObject.SetActive(false);
            }
        }
    }

    // ------------------------------------------------------------------ acciones

    private double MontoDelPrestamo()
    {
        MotorPartida motor = Partida.Motor;
        return Math.Min(motor.CreditoDisponible, motor.LimiteDeCredito * fraccionDelPrestamo);
    }

    private void PedirPrestamo()
    {
        Partida.PedirPrestamo(MontoDelPrestamo());
    }

    private void ConfirmarExpansion()
    {
        MotorPartida motor = Partida.Motor;

        if (!motor.PuedeExpandir)
        {
            return;
        }

        if (popup == null)
        {
            Partida.Expandir();
            return;
        }

        bool conquista = motor.EsUltimoCirculo;

        popup.Mostrar(
            Loc.T(conquista ? "finanzas.conquistar_titulo" : "finanzas.expandir_titulo"),
            Loc.T(conquista ? "finanzas.conquistar_mensaje" : "finanzas.expandir_mensaje", N(motor.CostoDeExpansion)),
            Loc.T("ui.aceptar"),
            () => Partida.Expandir(),
            true);
    }

    private void ConfirmarAbdicacion()
    {
        if (popup == null)
        {
            Partida.Abdicar();
            return;
        }

        popup.Mostrar(Loc.T("finanzas.abdicar_titulo"), Loc.T("finanzas.abdicar_mensaje"), Loc.T("finanzas.abdicar"), () => Partida.Abdicar(), true);
    }
}
