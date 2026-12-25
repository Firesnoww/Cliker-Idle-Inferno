using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Gestor_Offline
///
/// Calcula, una sola vez al arrancar, la Agonía producida mientras el juego
/// estuvo CERRADO, a partir de la fecha del último guardado.
///
/// Reglas:
/// - Solo cuenta hasta un tope de horas (ampliable con mejoras).
/// - Solo se entrega una parte de la producción (la "eficiencia", también
///   mejorable), para que jugar con el juego abierto siga valiendo más.
/// - Si el reloj del equipo va hacia atrás respecto al guardado, no se
///   entrega nada (no hay tiempo negativo).
/// - Las ausencias muy cortas no muestran aviso.
///
/// Espera a que los edificios estén generados y restaurados antes de
/// calcular, porque hasta entonces la producción por segundo vale 0.
/// </summary>
public class Gestor_Offline : MonoBehaviour
{
    [SerializeField] private ContextoJuego contexto;

    [Tooltip("Horas máximas de ausencia que cuentan, sin mejoras.")]
    [SerializeField, Min(0f)] private double horasMaximasBase = 4d;

    [Tooltip("Fracción de la producción que se entrega estando cerrado, sin mejoras (0.5 = 50%).")]
    [SerializeField, Range(0f, 1f)] private double eficienciaBase = 0.5d;

    [Tooltip("Ausencias más cortas que esto no se cuentan ni se avisan.")]
    [SerializeField, Min(0f)] private double segundosMinimos = 60d;

    /// <summary>
    /// Se dispara si se entregó Agonía por el tiempo cerrado: segundos
    /// contados y Agonía ganada. La interfaz muestra con esto el aviso
    /// "Mientras no estabas...".
    /// </summary>
    public event Action<double, double> OnProgresoOffline;

    /// <summary>Horas de ausencia que cuentan ahora mismo, con mejoras.</summary>
    public double HorasMaximas => horasMaximasBase + (contexto != null && contexto.Economia != null ? contexto.Economia.Modificadores.Plano(Estadistica.HorasOffline) : 0d);

    /// <summary>Fracción de la producción que se entrega estando cerrado, con mejoras (máximo 1).</summary>
    public double Eficiencia => Math.Min(1d, eficienciaBase + (contexto != null && contexto.Economia != null ? contexto.Economia.Modificadores.Plano(Estadistica.EficienciaOffline) : 0d));

    private IEnumerator Start()
    {
        if (contexto == null || contexto.Economia == null || contexto.Guardado == null)
        {
            Debug.LogError("Gestor_Offline: falta asignar el contexto.", this);
            yield break;
        }

        // En el roguelite la partida se congela al cerrar el juego: ni
        // ingresos ni gastos mientras no se juega.
        if (contexto.Partida != null)
        {
            yield break;
        }

        // Los edificios se generan en el Start de GeneradorEdificios y las
        // bonificaciones se registran en el Start de cada gestor: se esperan
        // unos frames para calcular con la producción real.
        for (int i = 0; i < 3; i++)
        {
            yield return null;
        }

        double segundos = CalcularSegundosContables(contexto.Guardado.FechaUltimoGuardadoUtc, DateTime.UtcNow, HorasMaximas * 3600d);

        if (segundos < segundosMinimos)
        {
            yield break;
        }

        double ganado = contexto.Economia.AgregarProduccionDeTiempo(segundos, Eficiencia);

        if (ganado > 0d)
        {
            OnProgresoOffline?.Invoke(segundos, ganado);
        }
    }

    /// <summary>
    /// Segundos de ausencia que cuentan, entre 0 y el tope. Es estático y sin
    /// dependencias para poder probarlo con fechas inventadas.
    /// </summary>
    public static double CalcularSegundosContables(DateTime? ultimoGuardadoUtc, DateTime ahoraUtc, double topeSegundos)
    {
        if (!ultimoGuardadoUtc.HasValue || topeSegundos <= 0d)
        {
            return 0d;
        }

        double segundos = (ahoraUtc - ultimoGuardadoUtc.Value).TotalSeconds;

        if (double.IsNaN(segundos) || segundos <= 0d)
        {
            return 0d;
        }

        return Math.Min(segundos, topeSegundos);
    }
}
