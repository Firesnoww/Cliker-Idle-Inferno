using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// CatalogoGacha
///
/// Todos los datos de diseño del gacha en un solo asset: los aspectos que
/// pueden salir, las probabilidades por rareza, las garantías y cómo suben
/// de nivel. Cambiar cualquier número aquí cambia el gacha sin tocar código.
///
/// Solo contiene datos de diseño: qué aspectos tiene el jugador lo guarda
/// Gestor_Gacha.
/// </summary>
[CreateAssetMenu(fileName = "CatalogoGacha", menuName = "Idle Game/Catalogo Gacha")]
public class CatalogoGacha : ScriptableObject
{
    [Header("Tiradas")]
    [Tooltip("Óbolos que cuesta UNA tirada.")]
    public int costoTirada = 1;

    [Tooltip("Probabilidad de cada rareza, en el orden Común, Raro, Épico, Legendario. No hace falta que sumen 1: se reparten en proporción.")]
    public float[] probabilidades = { 0.60f, 0.28f, 0.10f, 0.02f };

    [Tooltip("Si pasan estas tiradas sin un Épico o superior, la siguiente lo es seguro. 0 = sin garantía.")]
    public int garantiaEpico = 10;

    [Tooltip("Si pasan estas tiradas sin un Legendario, la siguiente lo es seguro. 0 = sin garantía.")]
    public int garantiaLegendario = 60;

    [Header("Niveles de los aspectos")]
    [Tooltip("Copias totales necesarias para cada nivel. Con {1,2,4,8,16}: la 1ª copia da nivel 1, la 2ª nivel 2, la 4ª nivel 3...")]
    public int[] copiasPorNivel = { 1, 2, 4, 8, 16 };

    [Tooltip("Cuánto crece el efecto con cada nivel extra. 0.5 = cada nivel añade un 50% del efecto base (nivel 5 = x3).")]
    public double escalaPorNivel = 0.5d;

    [Tooltip("Óbolos que se devuelven por cada copia de un aspecto que ya está al nivel máximo.")]
    public int obolosPorCopiaSobrante = 1;

    [Header("Equipamiento")]
    [Tooltip("Aspectos que se pueden llevar equipados a la vez sin mejoras de prestigio.")]
    public int ranurasBase = 3;

    [Header("Aspectos")]
    public List<DefinicionAspecto> aspectos = new List<DefinicionAspecto>();

    /// <summary>Nivel máximo que puede alcanzar un aspecto.</summary>
    public int NivelMaximo => copiasPorNivel != null ? copiasPorNivel.Length : 0;

    /// <summary>Nivel que corresponde a una cantidad de copias (0 si no se tiene ninguna).</summary>
    public int ObtenerNivel(int copias)
    {
        int nivel = 0;

        if (copiasPorNivel == null)
        {
            return nivel;
        }

        for (int i = 0; i < copiasPorNivel.Length; i++)
        {
            if (copias >= copiasPorNivel[i])
            {
                nivel = i + 1;
            }
        }

        return nivel;
    }

    /// <summary>Copias necesarias para el nivel siguiente, o -1 si ya está al máximo.</summary>
    public int ObtenerCopiasParaSiguienteNivel(int copias)
    {
        int nivel = ObtenerNivel(copias);
        return nivel < NivelMaximo ? copiasPorNivel[nivel] : -1;
    }

    private void OnValidate()
    {
        var vistos = new HashSet<int>();

        foreach (DefinicionAspecto aspecto in aspectos)
        {
            if (aspecto != null && !vistos.Add(aspecto.id))
            {
                Debug.LogWarning("CatalogoGacha (" + name + "): el ID " + aspecto.id + " está repetido ('" + aspecto.nombre + "').", this);
            }
        }
    }
}
