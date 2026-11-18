using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// CatalogoLogros
///
/// Lista de todos los logros del juego y lo que da cada uno al conseguirse.
/// Solo contiene datos de diseño: cuáles ha conseguido el jugador lo guarda
/// Gestor_Logros.
/// </summary>
[CreateAssetMenu(fileName = "CatalogoLogros", menuName = "Idle Game/Catalogo Logros")]
public class CatalogoLogros : ScriptableObject
{
    [Tooltip("Producción global que suma CADA logro conseguido, en escala 0 a 1 (0.01 = +1%).")]
    public double bonoProduccionPorLogro = 0.01d;

    [Tooltip("Óbolos (tiradas de gacha) que regala cada logro al conseguirse.")]
    public int obolosPorLogro = 1;

    public List<DefinicionLogro> logros = new List<DefinicionLogro>();

    private void OnValidate()
    {
        var vistos = new HashSet<int>();

        foreach (DefinicionLogro logro in logros)
        {
            if (logro != null && !vistos.Add(logro.id))
            {
                Debug.LogWarning("CatalogoLogros (" + name + "): el ID " + logro.id + " está repetido ('" + logro.nombre + "').", this);
            }
        }
    }
}
