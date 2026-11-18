using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_Infraestructura
///
/// Controla la interfaz visual de UNA tarjeta de categoría de
/// Infraestructura. Es el equivalente de UI_Productor para este sistema:
/// mismo patrón de descubrimiento (Oculto/Proximo/Desbloqueado), mismo
/// modelo de actualización dirigida por eventos en vez de por Update.
///
/// Esta tarjeta vive en el panel de COMPRA de Infraestructura (donde se ven
/// los tres estados), que es un panel distinto del que representa
/// visualmente los cambios en la escena del juego ("cambian las calles",
/// etc.) y también distinto de la zona de "Mejoras obtenidas" (que la
/// alimenta UI_ZonaMejorasObtenidas leyendo directamente la Infraestructura,
/// sin pasar por esta tarjeta).
///
/// Importante:
/// - Todos los valores económicos se leen como double, sin conversiones a float.
/// - El "requisito" y el "costo" son cosas distintas aquí: el requisito se
///   mide con la métrica propia de la categoría (edificios, producción,
///   Agonía histórica o actual, según toque), y el costo siempre se paga en
///   Agonía. Los textos deben dejar clara esa diferencia.
/// - Los textos NO se refrescan en cada Update: solo cuando Infraestructura
///   avisa mediante OnDatosCambiados. Update() solo revisa el botón de
///   compra, porque depende de la Agonía actual, que cambia continuamente.
/// </summary>
public class UI_Infraestructura : MonoBehaviour
{
    [Header("Referencias principales")]
    [Tooltip("Referencia a la Infraestructura que esta tarjeta representa.")]
    [SerializeField] private Infraestructura infraestructura;

    [Tooltip("Referencia al gestor central de economía.")]
    [SerializeField] private Gestor_Economia gestorEconomia;

    [Header("Textos de UI")]
    [Tooltip("Texto donde se mostrará el nombre de la categoría.")]
    [SerializeField] private TMP_Text textNombre;

    [Tooltip("Texto donde se mostrará el nivel actual, por ejemplo '3/10'.")]
    [SerializeField] private TMP_Text textNivel;

    [Tooltip("Texto donde se mostrará el requisito del siguiente nivel, en la métrica propia de esta categoría.")]
    [SerializeField] private TMP_Text textRequisito;

    [Tooltip("Texto donde se mostrará el costo en Agonía del siguiente nivel.")]
    [SerializeField] private TMP_Text textCosto;

    [Header("Botón de compra")]
    [Tooltip("Botón que compra el siguiente nivel de esta categoría.")]
    [SerializeField] private Button botonComprar;

    [Header("Descubrimiento progresivo")]
    [Tooltip("Objeto que cubre la tarjeta mientras la categoría está en estado Proximo. Debe tener una Image con Raycast Target activado para bloquear los botones de abajo.")]
    [SerializeField] private GameObject sellado;

    [Header("Depuración")]
    [Tooltip("Si está activo, imprime en consola el progreso calculado de esta categoría cada vez que se revisa. Temporal: se puede desactivar cuando ya no haga falta.")]
    [SerializeField] private bool depurarProgreso;

    /// <summary>
    /// Infraestructura que representa esta tarjeta. Expuesta para que
    /// GeneradorInfraestructura pueda consultar su métrica sin tener que
    /// emparejar listas por posición.
    /// </summary>
    public Infraestructura Infraestructura => infraestructura;

    /// <summary>Estado de progreso aplicado actualmente a esta tarjeta.</summary>
    private Productor.EstadoProgresoEdificio estadoActual = Productor.EstadoProgresoEdificio.Oculto;

    /// <summary>True cuando ya se configuró por código mediante Inicializar().</summary>
    private bool inicializadoPorCodigo;

    private string ultimoTextoNivel;
    private string ultimoTextoRequisito;
    private string ultimoTextoCosto;
    private bool ultimoEstadoBoton;

    private void Start()
    {
        if (inicializadoPorCodigo)
        {
            return;
        }

        VerificarReferencias();
        SuscribirseAInfraestructura();
        ActualizarNombre();
        ActualizarUICompleta();
        ActualizarEstadoBoton(true);
    }

    /// <summary>
    /// Update: solo revisa el botón de compra mientras la categoría está
    /// Desbloqueada. El resto de textos se actualiza por evento.
    /// </summary>
    private void Update()
    {
        if (estadoActual != Productor.EstadoProgresoEdificio.Desbloqueado)
        {
            return;
        }

        ActualizarEstadoBoton(false);
    }

    private void OnDestroy()
    {
        if (infraestructura != null)
        {
            infraestructura.OnDatosCambiados -= ActualizarUICompleta;
        }

        Loc.OnIdiomaCambio -= AlCambiarIdioma;
    }

    private void AlCambiarIdioma()
    {
        ActualizarNombre();
        ActualizarUICompleta();
    }

    /// <summary>
    /// Configura esta tarjeta por código, para el caso en que se instancie
    /// dinámicamente desde un prefab (ver GeneradorInfraestructura).
    /// </summary>
    public void Inicializar(Infraestructura infraestructuraAsignada, Gestor_Economia gestorAsignado)
    {
        if (infraestructuraAsignada == null)
        {
            Debug.LogError("UI_Infraestructura.Inicializar: se intentó inicializar con una Infraestructura nula en " + gameObject.name, this);
            return;
        }

        infraestructura = infraestructuraAsignada;
        gestorEconomia = gestorAsignado;
        inicializadoPorCodigo = true;

        VerificarReferencias();
        SuscribirseAInfraestructura();
        ActualizarNombre();
        ActualizarUICompleta();
        ActualizarEstadoBoton(true);
    }

    private void SuscribirseAInfraestructura()
    {
        if (infraestructura != null)
        {
            infraestructura.OnDatosCambiados += ActualizarUICompleta;
        }

        Loc.OnIdiomaCambio += AlCambiarIdioma;
    }

    /// <summary>
    /// Recalcula el estado de progreso de esta tarjeta a partir del valor
    /// actual de la métrica propia de la categoría, y aplica el resultado
    /// visualmente. Mismo patrón que UI_Productor.ActualizarEstadoProgreso.
    ///
    /// Devuelve true cuando la categoría ya quedó Desbloqueada.
    /// </summary>
    public bool ActualizarEstadoProgreso(double valorMetrica)
    {
        if (infraestructura == null)
        {
            return true;
        }

        infraestructura.RevisarDesbloqueoPermanente(valorMetrica);
        estadoActual = infraestructura.ObtenerEstadoProgreso(valorMetrica);

        if (depurarProgreso)
        {
            RegistrarProgresoEnConsola(valorMetrica);
        }

        switch (estadoActual)
        {
            case Productor.EstadoProgresoEdificio.Oculto:
                gameObject.SetActive(false);
                return false;

            case Productor.EstadoProgresoEdificio.Proximo:
                gameObject.SetActive(true);

                if (sellado != null)
                {
                    sellado.SetActive(true);
                }

                if (botonComprar != null)
                {
                    botonComprar.interactable = false;
                }

                return false;

            case Productor.EstadoProgresoEdificio.Desbloqueado:
            default:
                gameObject.SetActive(true);

                if (sellado != null)
                {
                    sellado.SetActive(false);
                }

                ActualizarNombre();
                ActualizarUICompleta();
                ActualizarEstadoBoton(true);

                return true;
        }
    }

    private void RegistrarProgresoEnConsola(double valorMetrica)
    {
        double progresoNormalizado = infraestructura.ObtenerProgresoNormalizado(valorMetrica);

        Debug.Log(
            "[PROGRESO INFRAESTRUCTURA] ID: " + infraestructura.Id +
            " | Metrica: " + infraestructura.Metrica +
            " | Valor: " + valorMetrica.ToString("F2") +
            " | Requisito: " + infraestructura.ObtenerRequisitoDescubrimiento().ToString("F2") +
            " | Normalizado: " + progresoNormalizado.ToString("F4") +
            " | Estado: " + estadoActual,
            this);
    }

    private void ActualizarUICompleta()
    {
        ActualizarNivel();
        ActualizarRequisito();
        ActualizarCosto();
    }

    public void ActualizarNombre()
    {
        if (textNombre == null || infraestructura == null)
        {
            return;
        }

        textNombre.text = infraestructura.Nombre;
    }

    private void ActualizarNivel()
    {
        if (textNivel == null || infraestructura == null)
        {
            return;
        }

        string nuevoTexto = Loc.T("ui.nivel_de", infraestructura.NivelActual, infraestructura.CantidadNiveles);

        if (nuevoTexto == ultimoTextoNivel)
        {
            return;
        }

        textNivel.text = nuevoTexto;
        ultimoTextoNivel = nuevoTexto;
    }

    private void ActualizarRequisito()
    {
        if (textRequisito == null || infraestructura == null)
        {
            return;
        }

        string nuevoTexto;

        if (infraestructura.TieneNivelMaximo())
        {
            nuevoTexto = Loc.T("ui.nivel_maximo_alcanzado");
        }
        else
        {
            double requisito = infraestructura.ObtenerRequisitoSiguienteNivel();
            nuevoTexto = Loc.T("infra.requiere." + infraestructura.Metrica, FormateadorNumeros.FormatearNumero(requisito, 2));
        }

        if (nuevoTexto == ultimoTextoRequisito)
        {
            return;
        }

        textRequisito.text = nuevoTexto;
        ultimoTextoRequisito = nuevoTexto;
    }

    private void ActualizarCosto()
    {
        if (textCosto == null || infraestructura == null)
        {
            return;
        }

        string nuevoTexto = infraestructura.TieneNivelMaximo()
            ? "-"
            : Loc.T("ui.costo", FormateadorNumeros.FormatearNumero(infraestructura.ObtenerCostoSiguienteNivel(), 2));

        if (nuevoTexto == ultimoTextoCosto)
        {
            return;
        }

        textCosto.text = nuevoTexto;
        ultimoTextoCosto = nuevoTexto;
    }

    /// <summary>
    /// Activa o desactiva el botón de compra según si el requisito de
    /// métrica del siguiente nivel ya se cumple y si alcanza la Agonía.
    /// </summary>
    private void ActualizarEstadoBoton(bool forzar)
    {
        if (botonComprar == null || infraestructura == null || gestorEconomia == null)
        {
            return;
        }

        if (infraestructura.TieneNivelMaximo())
        {
            if (forzar || ultimoEstadoBoton)
            {
                botonComprar.interactable = false;
                ultimoEstadoBoton = false;
            }

            return;
        }

        double valorMetrica = gestorEconomia.ObtenerValorDeMetrica(infraestructura.Metrica);
        double costoSiguienteNivel = infraestructura.ObtenerCostoSiguienteNivel();

        bool puedeComprar = infraestructura.PuedeComprarSiguienteNivel(valorMetrica) && gestorEconomia.PuedeComprar(costoSiguienteNivel);

        if (!forzar && puedeComprar == ultimoEstadoBoton)
        {
            return;
        }

        botonComprar.interactable = puedeComprar;
        ultimoEstadoBoton = puedeComprar;
    }

    /// <summary>
    /// Método público para el botón de compra. Le pide a Gestor_Economia que
    /// compre el siguiente nivel de esta categoría.
    /// </summary>
    public void ComprarDesdeBoton()
    {
        if (gestorEconomia == null)
        {
            Debug.LogError("UI_Infraestructura: no hay Gestor_Economia asignado.", this);
            return;
        }

        if (infraestructura == null)
        {
            Debug.LogError("UI_Infraestructura: no hay Infraestructura asignada.", this);
            return;
        }

        gestorEconomia.ComprarNivelInfraestructura(infraestructura);
    }

    private void VerificarReferencias()
    {
        if (infraestructura == null)
        {
            Debug.LogWarning("UI_Infraestructura: no se asignó una Infraestructura en el objeto " + gameObject.name, this);
        }

        if (gestorEconomia == null)
        {
            Debug.LogWarning("UI_Infraestructura: no se asignó Gestor_Economia en el objeto " + gameObject.name, this);
        }

        if (textNombre == null)
        {
            Debug.LogWarning("UI_Infraestructura: falta asignar textNombre en " + gameObject.name, this);
        }

        if (textNivel == null)
        {
            Debug.LogWarning("UI_Infraestructura: falta asignar textNivel en " + gameObject.name, this);
        }

        if (textRequisito == null)
        {
            Debug.LogWarning("UI_Infraestructura: falta asignar textRequisito en " + gameObject.name, this);
        }

        if (textCosto == null)
        {
            Debug.LogWarning("UI_Infraestructura: falta asignar textCosto en " + gameObject.name, this);
        }

        if (botonComprar == null)
        {
            Debug.LogWarning("UI_Infraestructura: falta asignar botonComprar en " + gameObject.name, this);
        }

        if (sellado == null)
        {
            Debug.LogWarning("UI_Infraestructura: falta asignar el objeto 'Sellado' en " + gameObject.name + ". La tarjeta no podrá mostrarse cubierta durante el estado Proximo.", this);
        }
    }
}
