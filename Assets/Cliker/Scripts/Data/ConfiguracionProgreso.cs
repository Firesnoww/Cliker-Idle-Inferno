using UnityEngine;
using UnityEngine.Serialization;

/// <summary>
/// ConfiguracionProgreso
///
/// ScriptableObject que guarda las tablas fijas de progresión
/// que usa la versión base del juego actual.
///
/// En esta etapa lo dejamos enfocado SOLO en:
/// - metas de desbloqueo de la mejora local del edificio
/// - multiplicadores de costo de la mejora local del edificio
///
/// Más adelante este script se puede ampliar con:
/// - infraestructura
/// - mejoras globales
/// - gachapón
/// - prestigio
///
/// Pero por ahora lo dejamos limpio y enfocado.
///
/// Importante:
/// - Este asset contiene SOLO datos fijos de diseño.
/// - Aquí NO se guarda progreso del jugador.
/// </summary>
[CreateAssetMenu(fileName = "ConfiguracionProgreso", menuName = "Idle Game/Configuracion Progreso")]
public class ConfiguracionProgreso : ScriptableObject
{
    [Header("Mejoras locales del edificio")]
    [Tooltip("Cantidad de edificios necesaria para desbloquear cada nivel de mejora local. Debe tener la misma longitud que la tabla de multiplicadores.")]
    public int[] metasLocales;

    [Tooltip("Multiplicadores del costo base del edificio para calcular el costo de cada mejora local. Debe tener la misma longitud que la tabla de metas.")]
    public double[] multiplicadoresCostoLocal;

    [Header("Progresión y desbloqueo de edificios")]
    [FormerlySerializedAs("porcentajeDescubrimientoSellado")]
    [Tooltip("Porcentaje del costo base de un edificio (escala 0 a 1, NUNCA 0 a 100) a partir del cual su tarjeta aparece como PRÓXIMA en la lista, antes de poder comprarse. Ejemplo: 0.8 = la tarjeta aparece como próxima al alcanzar el 80% del costo base en Agonía ACTUAL, y se desbloquea permanentemente al llegar al 100%.")]
    [Range(0f, 1f)]
    public float porcentajeAparicionProximo = 0.8f;

    /// <summary>
    /// El mismo porcentaje, listo para compararse con valores double.
    ///
    /// Un float 0.8 convertido directamente a double vale 0.800000011920929,
    /// así que un edificio EXACTAMENTE al 80% quedaba por debajo del umbral y
    /// no aparecía. Redondear a 6 decimales elimina ese ruido de conversión.
    /// </summary>
    public double UmbralAparicionProximo => System.Math.Round((double)porcentajeAparicionProximo, 6);

    /// <summary>
    /// Validación de diseño que corre al editar el asset en el Inspector.
    ///
    /// El número de mejoras locales disponibles es el mínimo entre las dos
    /// tablas, así que una diferencia de longitud hace desaparecer mejoras
    /// en silencio. Este aviso lo hace visible de inmediato.
    ///
    /// También comprueba que las metas y los costos crezcan siempre, porque
    /// una curva no monótona significa que un nivel cuesta menos que el anterior.
    /// </summary>
    private void OnValidate()
    {
        if (metasLocales == null || multiplicadoresCostoLocal == null)
        {
            return;
        }

        if (metasLocales.Length != multiplicadoresCostoLocal.Length)
        {
            Debug.LogWarning(
                "ConfiguracionProgreso (" + name + "): metasLocales tiene " + metasLocales.Length +
                " valores y multiplicadoresCostoLocal tiene " + multiplicadoresCostoLocal.Length +
                ". Solo se usarán las primeras " + Mathf.Min(metasLocales.Length, multiplicadoresCostoLocal.Length) +
                " mejoras locales.", this);
        }

        for (int i = 1; i < metasLocales.Length; i++)
        {
            if (metasLocales[i] <= metasLocales[i - 1])
            {
                Debug.LogWarning(
                    "ConfiguracionProgreso (" + name + "): la meta del nivel " + (i + 1) +
                    " (" + metasLocales[i] + ") no es mayor que la del nivel " + i +
                    " (" + metasLocales[i - 1] + ").", this);
            }
        }

        for (int i = 1; i < multiplicadoresCostoLocal.Length; i++)
        {
            if (multiplicadoresCostoLocal[i] <= multiplicadoresCostoLocal[i - 1])
            {
                Debug.LogWarning(
                    "ConfiguracionProgreso (" + name + "): el multiplicador de costo del nivel " + (i + 1) +
                    " (" + multiplicadoresCostoLocal[i] + ") no es mayor que el del nivel " + i +
                    " (" + multiplicadoresCostoLocal[i - 1] + ").", this);
            }
        }
    }
}
