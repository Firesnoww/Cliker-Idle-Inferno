using TMPro;
using UnityEngine;

/// <summary>
/// UI_TextoLocalizado
///
/// Se pone en cualquier texto FIJO de la interfaz (el título de un panel, la
/// etiqueta de un botón) para que salga en el idioma activo. Solo hay que
/// escribir en 'clave' la clave del texto en textos.txt.
///
/// Los textos que cambian con el juego (costos, cantidades...) no usan este
/// componente: los escribe el script de su panel.
/// </summary>
[RequireComponent(typeof(TMP_Text))]
public class UI_TextoLocalizado : MonoBehaviour
{
    [Tooltip("Clave del texto en Resources/Localizacion/textos.txt.")]
    [SerializeField] private string clave;

    private TMP_Text texto;

    private void OnEnable()
    {
        Loc.OnIdiomaCambio += Actualizar;
        Actualizar();
    }

    private void OnDisable()
    {
        Loc.OnIdiomaCambio -= Actualizar;
    }

    /// <summary>Cambia la clave por código y reescribe el texto.</summary>
    public void EstablecerClave(string nuevaClave)
    {
        clave = nuevaClave;
        Actualizar();
    }

    private void Actualizar()
    {
        if (string.IsNullOrEmpty(clave))
        {
            return;
        }

        if (texto == null)
        {
            texto = GetComponent<TMP_Text>();
        }

        texto.text = Loc.T(clave);
    }
}
