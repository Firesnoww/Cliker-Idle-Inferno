using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_FilaActivo
///
/// Una fila de la lista de activos del panel de finanzas: un edificio con
/// lo que produce, lo que cuesta mantener y los botones para suspenderlo o
/// vender una unidad.
///
/// Es el script del prefab Fila_Activo. Solo depende de las referencias de
/// su Inspector: el arte del prefab se puede cambiar libremente.
/// </summary>
public class UI_FilaActivo : MonoBehaviour
{
    [SerializeField] private TMP_Text textoNombre;
    [SerializeField] private TMP_Text textoDetalle;
    [SerializeField] private Button botonSuspender;
    [SerializeField] private TMP_Text textoBotonSuspender;
    [SerializeField] private Button botonVender;
    [SerializeField] private TMP_Text textoBotonVender;
    [SerializeField] private Image fondo;

    [Tooltip("Color del fondo cuando el edificio está suspendido.")]
    [SerializeField] private Color colorSuspendido = new Color(0.28f, 0.2f, 0.12f, 1f);

    private Productor productor;
    private Gestor_Partida partida;
    private Color colorNormal;
    private bool colorLeido;

    public Productor Productor => productor;

    public void Configurar(Productor productorAsignado, Gestor_Partida partidaAsignada)
    {
        productor = productorAsignado;
        partida = partidaAsignada;

        if (fondo != null && !colorLeido)
        {
            colorNormal = fondo.color;
            colorLeido = true;
        }

        if (botonSuspender != null)
        {
            botonSuspender.onClick.RemoveAllListeners();
            botonSuspender.onClick.AddListener(() => partida.AlternarSuspension(productor));
        }

        if (botonVender != null)
        {
            botonVender.onClick.RemoveAllListeners();
            botonVender.onClick.AddListener(() => partida.Vender(productor, 1));
        }

        Refrescar();
    }

    public void Refrescar()
    {
        if (productor == null || partida == null)
        {
            return;
        }

        double produccion = productor.ObtenerProduccionTotal();
        double mantenimiento = productor.ObtenerMantenimientoPorSegundo();
        double neto = produccion - mantenimiento;

        if (textoNombre != null)
        {
            textoNombre.text = productor.Nombre + "  ×" + productor.CantidadEdificios;
        }

        if (textoDetalle != null)
        {
            textoDetalle.text = productor.Suspendido
                ? Loc.T("finanzas.fila_suspendido", FormateadorNumeros.FormatearNumero(mantenimiento, 1))
                : Loc.T("finanzas.fila_detalle",
                    FormateadorNumeros.FormatearNumero(produccion, 1),
                    FormateadorNumeros.FormatearNumero(mantenimiento, 1),
                    (neto < 0d ? "-" : "+") + FormateadorNumeros.FormatearNumero(System.Math.Abs(neto), 1));
        }

        if (textoBotonSuspender != null)
        {
            textoBotonSuspender.text = Loc.T(productor.Suspendido ? "finanzas.reanudar" : "finanzas.suspender");
        }

        if (textoBotonVender != null)
        {
            textoBotonVender.text = Loc.T("finanzas.vender_una", FormateadorNumeros.FormatearNumero(productor.ObtenerReembolsoDe(1, partida.ReembolsoPorVenta), 1));
        }

        if (botonVender != null)
        {
            botonVender.interactable = productor.CantidadEdificios > 0 && !partida.Terminada;
        }

        if (botonSuspender != null)
        {
            botonSuspender.interactable = !partida.Terminada;
        }

        if (fondo != null && colorLeido)
        {
            fondo.color = productor.Suspendido ? colorSuspendido : colorNormal;
        }
    }
}
