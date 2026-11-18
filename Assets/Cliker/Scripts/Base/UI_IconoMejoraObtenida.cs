using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// UI_IconoMejoraObtenida
///
/// Representa, dentro de la zona de "Mejoras obtenidas", UN solo nivel ya
/// comprado de CUALQUIER fuente que implemente IFuenteDeNivelesObtenidos
/// (mejoras locales de un edificio, niveles de una categoría de
/// Infraestructura, o lo que se añada en el futuro con la misma forma).
///
/// Su responsabilidad es mínima a propósito: no calcula nada, no compra
/// nada, no escucha eventos por su cuenta. Solo guarda de qué fuente y de
/// qué nivel se trata, y expone un lugar técnico (una Image) donde más
/// adelante se podrá mostrar un icono real por mejora.
///
/// Importante:
/// - Esta tarjeta NO decide si debe existir: UI_ZonaMejorasObtenidas es quien
///   decide cuándo instanciarla y cuándo destruirla.
/// - El campo Icono queda vacío/placeholder a propósito: todavía no hay un
///   sprite por mejora definido en el diseño.
/// - El texto de depuración es opcional: si no se asigna, simplemente no se
///   muestra nada ahí.
/// </summary>
public class UI_IconoMejoraObtenida : MonoBehaviour
{
    [Header("Referencias internas (técnicas, no estéticas)")]
    [Tooltip("Imagen del icono de esta mejora obtenida. Por ahora queda como placeholder: todavía no existe un sprite específico por mejora.")]
    [SerializeField] private Image imagenIcono;

    [Tooltip("Texto opcional para verificar durante las pruebas a qué fuente y nivel corresponde este icono. Puede dejarse sin asignar.")]
    [SerializeField] private TMP_Text textoDepuracion;

    /// <summary>
    /// Fuente dueña de este nivel obtenido (un Productor o una Infraestructura).
    /// </summary>
    public IFuenteDeNivelesObtenidos Fuente { get; private set; }

    /// <summary>
    /// Nivel que representa este icono (1 = primer nivel obtenido de esa
    /// fuente, 2 = el segundo, y así sucesivamente).
    /// </summary>
    public int Nivel { get; private set; }

    /// <summary>
    /// Configura este icono para representar un nivel concreto de una fuente
    /// concreta. Se llama una sola vez, inmediatamente después de instanciar
    /// el prefab: un icono nunca cambia de fuente ni de nivel durante su
    /// vida, porque UI_ZonaMejorasObtenidas destruye y vuelve a crear en vez
    /// de reutilizar cuando algo cambia.
    /// </summary>
    public void Inicializar(IFuenteDeNivelesObtenidos fuenteAsignada, int nivel)
    {
        Fuente = fuenteAsignada;
        Nivel = nivel;

        if (textoDepuracion != null)
        {
            string nombre = fuenteAsignada != null ? fuenteAsignada.NombreMostrado : "?";
            textoDepuracion.text = nombre + " · " + nivel;
        }
    }
}
