using UnityEngine;

/// <summary>
/// DatosInfraestructura
///
/// ScriptableObject que define los datos fijos de diseño de UNA categoría de
/// Infraestructura (por ejemplo: Transporte, Calles, Capacidad Operativa,
/// Expansión, Logística).
///
/// Igual que DatosEdificio, este asset contiene SOLO datos fijos: nunca el
/// nivel comprado por el jugador, que vive en el componente runtime
/// Infraestructura y se guarda mediante el sistema de guardado.
///
/// La Infraestructura es un sistema de mejoras GLOBALES, separado de las
/// mejoras locales de cada edificio: aplica un porcentaje a la producción
/// total del juego, no a un edificio concreto.
///
/// Fórmulas (mismo patrón que DatosEdificio, por consistencia):
/// requisito(nivel) = requisitoBase * multiplicadorRequisito ^ nivel
/// costo(nivel)      = costoBase * multiplicadorCosto ^ nivel
/// (con 'nivel' en base 0: el requisito/costo del primer nivel usa nivel=0)
/// </summary>
[CreateAssetMenu(fileName = "NuevaInfraestructura", menuName = "Idle Game/Datos Infraestructura")]
public class DatosInfraestructura : ScriptableObject
{
    /// <summary>
    /// Estadística del juego contra la que se compara el requisito de cada
    /// nivel de esta categoría. Cada categoría usa la que tenga más sentido
    /// temáticamente (Transporte con producción, Calles con cantidad de
    /// edificios, etc.).
    /// </summary>
    public enum MetricaRequisito
    {
        CantidadTotalEdificios,
        ProduccionActualPorSegundo,
        AgoniaHistorica,
        AgoniaActual
    }

    [Header("Identidad")]
    [Tooltip("ID único de esta categoría de Infraestructura. No debe repetirse: es la clave con la que se guarda su progreso.")]
    public int id;

    [Tooltip("Nombre visible de la categoría, por ejemplo 'Transporte' o 'Calles'.")]
    public string nombre;

    [Tooltip("Posición de esta categoría dentro de la lista de Infraestructura. Determina el orden de las tarjetas y de sus iconos obtenidos.")]
    public int ordenProgresion;

    [Header("Métrica de requisito")]
    [Tooltip("Qué estadística del juego determina cuándo se puede comprar el siguiente nivel de esta categoría.")]
    public MetricaRequisito metrica;

    [Header("Progresión de requisito (para descubrir y desbloquear niveles)")]
    [Tooltip("Valor de la métrica necesario para el primer nivel.")]
    public double requisitoBase;

    [Tooltip("Cuánto se multiplica el requisito en cada nivel siguiente. Ejemplo: 1.8 = cada nivel pide 1.8x el anterior.")]
    public double multiplicadorRequisito = 1.5d;

    [Header("Progresión de costo (Agonía que se paga al comprar)")]
    [Tooltip("Costo en Agonía del primer nivel.")]
    public double costoBase;

    [Tooltip("Cuánto se multiplica el costo en cada nivel siguiente.")]
    public double multiplicadorCosto = 2d;

    [Header("Efecto y límite")]
    [Tooltip("Cantidad máxima de niveles que tiene esta categoría.")]
    public int cantidadNiveles = 10;

    [Tooltip("Bonificación de producción global que aporta CADA nivel comprado de esta categoría, en escala 0 a 1 (0.05 = +5%). Se suma entre todas las categorías y todos sus niveles.")]
    [Range(0f, 1f)]
    public float efectoProduccionPorNivel = 0.05f;
}
