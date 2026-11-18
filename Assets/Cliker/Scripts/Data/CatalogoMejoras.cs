using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// CatalogoMejoras
///
/// Lista de todas las mejoras GENERALES del juego (clic, producción global,
/// descuentos...), en un solo asset para editarlas todas desde un mismo
/// Inspector. Son distintas de las mejoras locales de cada edificio, que
/// siguen saliendo de ConfiguracionProgreso.
///
/// Solo contiene datos de diseño: qué mejoras ha comprado el jugador lo
/// guarda Gestor_Mejoras.
/// </summary>
[CreateAssetMenu(fileName = "CatalogoMejoras", menuName = "Idle Game/Catalogo Mejoras")]
public class CatalogoMejoras : ScriptableObject
{
    public List<DefinicionMejora> mejoras = new List<DefinicionMejora>();

    /// <summary>Avisa en el Inspector si hay dos mejoras con el mismo ID (compartirían guardado).</summary>
    private void OnValidate()
    {
        var vistos = new HashSet<int>();

        foreach (DefinicionMejora mejora in mejoras)
        {
            if (mejora != null && !vistos.Add(mejora.id))
            {
                Debug.LogWarning("CatalogoMejoras (" + name + "): el ID " + mejora.id + " está repetido ('" + mejora.nombre + "').", this);
            }
        }
    }
}
