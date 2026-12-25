using System;
using System.Collections.Generic;

/// <summary>
/// Estadísticas del juego que pueden recibir bonificaciones.
///
/// IMPORTANTE: los valores numéricos se guardan en los assets (catálogos de
/// mejoras, logros, gacha...). Añade estadísticas nuevas SIEMPRE AL FINAL y
/// nunca reordenes ni borres las existentes, o los assets apuntarán a otra.
/// </summary>
public enum Estadistica
{
    /// <summary>Producción de todos los edificios.</summary>
    ProduccionGlobal = 0,
    /// <summary>Producción de UN edificio (objetivoId = id del edificio).</summary>
    ProduccionEdificio = 1,
    /// <summary>Multiplicador de la Agonía por clic.</summary>
    PoderClick = 2,
    /// <summary>Agonía fija que se suma a cada clic (operación Plano).</summary>
    ClickPlano = 3,
    /// <summary>Fracción de la producción por segundo que se suma a cada clic (operación Plano, 0.01 = 1%).</summary>
    ClickPorcentajeProduccion = 4,
    /// <summary>Costo de los edificios (0.9 = 10% más baratos).</summary>
    CostoEdificios = 5,
    /// <summary>Costo de las mejoras locales y generales.</summary>
    CostoMejoras = 6,
    /// <summary>Almas obtenidas al renacer.</summary>
    GananciaAlmas = 7,
    /// <summary>Frecuencia de aparición de las almas errantes (2 = el doble de frecuentes).</summary>
    FrecuenciaEventos = 8,
    /// <summary>Duración de los efectos temporales de los eventos.</summary>
    DuracionEventos = 9,
    /// <summary>Tamaño de las recompensas instantáneas de los eventos.</summary>
    RecompensaEventos = 10,
    /// <summary>Fracción extra de producción mientras el juego está cerrado (operación Plano, 0.1 = +10 puntos).</summary>
    EficienciaOffline = 11,
    /// <summary>Horas extra de tope de producción con el juego cerrado (operación Plano).</summary>
    HorasOffline = 12,
    /// <summary>Ranuras extra para equipar aspectos (operación Plano).</summary>
    RanurasAspectos = 13,

    /// <summary>Multiplicador del mantenimiento de los edificios (roguelite).</summary>
    MantenimientoEdificios = 14
}

/// <summary>Cómo se combina un modificador con los demás de la misma estadística.</summary>
public enum OperacionModificador
{
    /// <summary>Se SUMA con los demás porcentajes: 0.05 = +5%. Dos de +50% dan +100% (x2).</summary>
    PorcentajeAditivo = 0,
    /// <summary>Se MULTIPLICA con todo lo demás: 2 = x2. Dos de x2 dan x4.</summary>
    Multiplicador = 1,
    /// <summary>Cantidad fija que se suma tal cual (para estadísticas que no son multiplicadores).</summary>
    Plano = 2
}

/// <summary>
/// Una bonificación concreta: "esta estadística, de esta forma, por este valor".
/// Es la pieza con la que se describen los efectos de mejoras, logros,
/// aspectos del gacha, prestigio y eventos en sus assets.
/// </summary>
[Serializable]
public struct Modificador
{
    public Estadistica estadistica;
    public OperacionModificador operacion;

    [UnityEngine.Tooltip("PorcentajeAditivo: 0.05 = +5%. Multiplicador: 2 = x2. Plano: cantidad fija.")]
    public double valor;

    [UnityEngine.Tooltip("Solo para ProduccionEdificio: id del edificio afectado. En el resto se ignora.")]
    public int objetivoId;

    public Modificador(Estadistica estadistica, OperacionModificador operacion, double valor, int objetivoId = 0)
    {
        this.estadistica = estadistica;
        this.operacion = operacion;
        this.valor = valor;
        this.objetivoId = objetivoId;
    }
}

/// <summary>
/// Cualquier sistema que aporte bonificaciones (infraestructura, mejoras,
/// logros, prestigio, gacha, eventos). Cuando el sistema de modificadores
/// necesita recalcular, llama a este método en cada fuente registrada y la
/// fuente responde llamando a SistemaModificadores.Agregar() por cada efecto.
/// </summary>
public interface IFuenteModificadores
{
    void AportarModificadores(SistemaModificadores sistema);
}

/// <summary>
/// SistemaModificadores
///
/// Punto ÚNICO donde se combinan todas las bonificaciones del juego. Ningún
/// sistema multiplica la producción por su cuenta: declara sus efectos como
/// Modificador y este sistema los combina con una sola fórmula:
///
///     multiplicador = (1 + suma de porcentajes aditivos) x producto de multiplicadores
///
/// Es una clase de C# normal (no un MonoBehaviour): la crea y la expone
/// Gestor_Economia, así que existe siempre, sin cablear nada en la escena, y
/// se puede probar en pruebas EditMode sin GameObjects.
///
/// Funciona con caché: las fuentes avisan con MarcarSucio() cuando algo suyo
/// cambia, y el recálculo real solo ocurre la siguiente vez que alguien
/// consulta un valor.
/// </summary>
public class SistemaModificadores
{
    private static readonly int CANTIDAD_ESTADISTICAS = Enum.GetValues(typeof(Estadistica)).Length;

    private readonly List<IFuenteModificadores> fuentes = new List<IFuenteModificadores>();

    private readonly double[] sumaPorcentajes = new double[CANTIDAD_ESTADISTICAS];
    private readonly double[] productoMultiplicadores = new double[CANTIDAD_ESTADISTICAS];
    private readonly double[] sumaPlanos = new double[CANTIDAD_ESTADISTICAS];

    /// <summary>Acumulados de ProduccionEdificio, separados por id de edificio.</summary>
    private readonly Dictionary<int, double> porcentajesPorEdificio = new Dictionary<int, double>();
    private readonly Dictionary<int, double> multiplicadoresPorEdificio = new Dictionary<int, double>();

    private bool sucio = true;
    private bool recalculando;

    /// <summary>
    /// Se dispara cuando alguna fuente avisa de que sus bonificaciones
    /// cambiaron. La interfaz lo usa para volver a leer producciones y costos.
    /// </summary>
    public event Action OnCambio;

    /// <summary>Registra una fuente de bonificaciones. Registrar dos veces la misma no la duplica.</summary>
    public void RegistrarFuente(IFuenteModificadores fuente)
    {
        if (fuente == null || fuentes.Contains(fuente))
        {
            return;
        }

        fuentes.Add(fuente);
        MarcarSucio();
    }

    /// <summary>Quita una fuente (por ejemplo, al destruirse su componente).</summary>
    public void QuitarFuente(IFuenteModificadores fuente)
    {
        if (fuentes.Remove(fuente))
        {
            MarcarSucio();
        }
    }

    /// <summary>
    /// Avisa de que las bonificaciones de alguna fuente cambiaron. No
    /// recalcula nada aquí: solo invalida la caché y notifica.
    /// </summary>
    public void MarcarSucio()
    {
        sucio = true;

        if (!recalculando)
        {
            OnCambio?.Invoke();
        }
    }

    /// <summary>
    /// Añade un efecto al acumulado. Solo deben llamarlo las fuentes, desde
    /// AportarModificadores().
    ///
    /// 'niveles' repite el efecto: un +5% con 3 niveles suma +15%; un x2 con
    /// 3 niveles multiplica x8. Acepta decimales para escalados suaves.
    /// </summary>
    public void Agregar(Modificador modificador, double niveles = 1d)
    {
        if (niveles <= 0d || double.IsNaN(modificador.valor) || double.IsInfinity(modificador.valor))
        {
            return;
        }

        int indice = (int)modificador.estadistica;

        if (indice < 0 || indice >= CANTIDAD_ESTADISTICAS)
        {
            return;
        }

        bool esPorEdificio = modificador.estadistica == Estadistica.ProduccionEdificio;

        switch (modificador.operacion)
        {
            case OperacionModificador.PorcentajeAditivo:
                if (esPorEdificio)
                {
                    porcentajesPorEdificio.TryGetValue(modificador.objetivoId, out double previo);
                    porcentajesPorEdificio[modificador.objetivoId] = previo + modificador.valor * niveles;
                }
                else
                {
                    sumaPorcentajes[indice] += modificador.valor * niveles;
                }
                break;

            case OperacionModificador.Multiplicador:
                if (modificador.valor <= 0d)
                {
                    return;
                }

                double factor = Math.Pow(modificador.valor, niveles);

                if (esPorEdificio)
                {
                    if (!multiplicadoresPorEdificio.TryGetValue(modificador.objetivoId, out double previoMult))
                    {
                        previoMult = 1d;
                    }

                    multiplicadoresPorEdificio[modificador.objetivoId] = previoMult * factor;
                }
                else
                {
                    productoMultiplicadores[indice] *= factor;
                }
                break;

            case OperacionModificador.Plano:
                sumaPlanos[indice] += modificador.valor * niveles;
                break;
        }
    }

    /// <summary>
    /// Multiplicador total de una estadística: (1 + porcentajes) x multiplicadores.
    /// Sin bonificaciones devuelve 1. Nunca devuelve un valor negativo.
    ///
    /// Para ProduccionEdificio hay que indicar el id del edificio.
    /// </summary>
    public double Multiplicador(Estadistica estadistica, int objetivoId = 0)
    {
        RecalcularSiHaceFalta();

        double porcentaje;
        double producto;

        if (estadistica == Estadistica.ProduccionEdificio)
        {
            porcentajesPorEdificio.TryGetValue(objetivoId, out porcentaje);

            if (!multiplicadoresPorEdificio.TryGetValue(objetivoId, out producto))
            {
                producto = 1d;
            }
        }
        else
        {
            porcentaje = sumaPorcentajes[(int)estadistica];
            producto = productoMultiplicadores[(int)estadistica];
        }

        return Math.Max(0d, (1d + porcentaje) * producto);
    }

    /// <summary>Suma de los efectos de operación Plano de una estadística. Sin efectos devuelve 0.</summary>
    public double Plano(Estadistica estadistica)
    {
        RecalcularSiHaceFalta();
        return sumaPlanos[(int)estadistica];
    }

    private void RecalcularSiHaceFalta()
    {
        if (!sucio || recalculando)
        {
            return;
        }

        recalculando = true;

        try
        {
            for (int i = 0; i < CANTIDAD_ESTADISTICAS; i++)
            {
                sumaPorcentajes[i] = 0d;
                productoMultiplicadores[i] = 1d;
                sumaPlanos[i] = 0d;
            }

            porcentajesPorEdificio.Clear();
            multiplicadoresPorEdificio.Clear();

            for (int i = 0; i < fuentes.Count; i++)
            {
                fuentes[i]?.AportarModificadores(this);
            }

            sucio = false;
        }
        finally
        {
            recalculando = false;
        }
    }
}
