using System;

/// <summary>
/// IFuenteDeNivelesObtenidos
///
/// Contrato mínimo que necesita UI_ZonaMejorasObtenidas para representar,
/// con un icono por nivel, el progreso de "algo que se compra nivel a
/// nivel". Lo implementan Productor (mejoras locales de un edificio) e
/// Infraestructura (niveles de una categoría global), que no comparten
/// ninguna otra relación entre sí.
///
/// Existe para que la zona de iconos obtenidos no tenga que conocer ni
/// Productor ni Infraestructura como tipos concretos, y así no haya que
/// duplicar esa lógica de sincronización cuando aparezca un tercer sistema
/// con la misma forma (por ejemplo, mejoras del futuro Gachapón).
/// </summary>
public interface IFuenteDeNivelesObtenidos
{
    /// <summary>Nombre a mostrar junto al icono (por ejemplo, en el nombre del GameObject generado).</summary>
    string NombreMostrado { get; }

    /// <summary>Posición para ordenar los iconos junto a los de otras fuentes.</summary>
    int OrdenParaListado { get; }

    /// <summary>Nivel actualmente obtenido. La cantidad de iconos siempre coincide con este número.</summary>
    int NivelObtenidoActual { get; }

    /// <summary>Se dispara cuando el nivel obtenido puede haber cambiado.</summary>
    event Action OnDatosCambiados;
}
