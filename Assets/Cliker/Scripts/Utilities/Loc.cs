using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Loc
///
/// Traducción de todos los textos del juego. Cada texto tiene una CLAVE y una
/// versión por idioma, y todos viven en un único archivo:
///
///     Assets/Cliker/Resources/Localizacion/textos.txt
///
/// Formato de cada línea:   clave|texto en español|text in English
/// Las líneas vacías o que empiezan por # se ignoran. Para un salto de línea
/// dentro de un texto se escribe \n. Los huecos {0}, {1}... se rellenan con
/// los valores que pase el código.
///
/// Para cambiar un nombre o una frase NO hay que tocar código: basta con
/// editar ese archivo. Para añadir un idioma, se añade una columna más y su
/// código en IDIOMAS.
///
/// Si una clave no existe se devuelve la propia clave, para que el fallo se
/// vea en pantalla en lugar de dejar un hueco en blanco.
/// </summary>
public static class Loc
{
    /// <summary>Códigos de idioma, en el mismo orden que las columnas del archivo.</summary>
    public static readonly string[] IDIOMAS = { "es", "en" };

    private const string RUTA_RECURSO = "Localizacion/textos";

    private static Dictionary<string, string[]> tabla;
    private static int indiceIdioma = -1;

    /// <summary>Se dispara al cambiar de idioma, para que la interfaz reescriba sus textos.</summary>
    public static event Action OnIdiomaCambio;

    /// <summary>Código del idioma activo ("es", "en").</summary>
    public static string Idioma
    {
        get
        {
            AsegurarCarga();
            return IDIOMAS[indiceIdioma];
        }
    }

    /// <summary>Cambia el idioma activo. Un código desconocido se ignora.</summary>
    public static void EstablecerIdioma(string codigo)
    {
        AsegurarCarga();

        int indice = Array.IndexOf(IDIOMAS, codigo);

        if (indice < 0 || indice == indiceIdioma)
        {
            return;
        }

        indiceIdioma = indice;
        OnIdiomaCambio?.Invoke();
    }

    /// <summary>Idioma con el que debe arrancar una instalación nueva: español si el sistema está en español, inglés en el resto.</summary>
    public static string IdiomaDelSistema()
    {
        return Application.systemLanguage == SystemLanguage.Spanish ? "es" : "en";
    }

    /// <summary>Indica si existe una clave. Útil para textos opcionales (nombres de contenido).</summary>
    public static bool Existe(string clave)
    {
        AsegurarCarga();
        return clave != null && tabla.ContainsKey(clave);
    }

    /// <summary>Devuelve el texto de una clave en el idioma activo.</summary>
    public static string T(string clave)
    {
        AsegurarCarga();

        if (clave == null || !tabla.TryGetValue(clave, out string[] textos))
        {
            return clave ?? string.Empty;
        }

        string texto = indiceIdioma < textos.Length ? textos[indiceIdioma] : null;

        // Si falta la traducción a este idioma, se usa la primera columna
        // (español) antes que dejar el texto vacío.
        return string.IsNullOrEmpty(texto) ? textos[0] : texto;
    }

    /// <summary>Devuelve el texto de una clave rellenando sus huecos {0}, {1}...</summary>
    public static string T(string clave, params object[] valores)
    {
        string plantilla = T(clave);

        try
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, plantilla, valores);
        }
        catch (FormatException)
        {
            // Una plantilla mal escrita en el archivo no debe romper el juego.
            return plantilla;
        }
    }

    /// <summary>
    /// Devuelve el texto de una clave si existe y, si no, el texto alternativo.
    /// Lo usa el contenido (edificios, mejoras, logros, aspectos): su nombre
    /// sale del archivo de textos y, si ahí no está, del propio asset.
    /// </summary>
    public static string TO(string clave, string alternativa)
    {
        return Existe(clave) ? T(clave) : alternativa;
    }

    /// <summary>Vuelve a leer el archivo de textos. Solo hace falta en pruebas o herramientas de editor.</summary>
    public static void Recargar()
    {
        tabla = null;
        AsegurarCarga();
    }

    private static void AsegurarCarga()
    {
        if (tabla != null)
        {
            return;
        }

        tabla = new Dictionary<string, string[]>();

        if (indiceIdioma < 0)
        {
            indiceIdioma = Mathf.Max(0, Array.IndexOf(IDIOMAS, IdiomaDelSistema()));
        }

        TextAsset archivo = Resources.Load<TextAsset>(RUTA_RECURSO);

        if (archivo == null)
        {
            Debug.LogError("Loc: no se encontró el archivo de textos en Resources/" + RUTA_RECURSO + ". Se mostrarán las claves.");
            return;
        }

        string[] lineas = archivo.text.Split('\n');

        for (int i = 0; i < lineas.Length; i++)
        {
            string linea = lineas[i].Trim('\r', ' ', '﻿');

            if (linea.Length == 0 || linea[0] == '#')
            {
                continue;
            }

            string[] partes = linea.Split('|');

            if (partes.Length < 2)
            {
                continue;
            }

            var textos = new string[partes.Length - 1];

            for (int j = 1; j < partes.Length; j++)
            {
                textos[j - 1] = partes[j].Replace("\\n", "\n");
            }

            tabla[partes[0].Trim()] = textos;
        }
    }
}
