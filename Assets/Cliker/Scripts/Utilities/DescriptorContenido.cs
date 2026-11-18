using System.Collections.Generic;
using System.Globalization;
using System.Text;

/// <summary>
/// DescriptorContenido
///
/// Escribe en texto, y en el idioma activo, lo que hace una bonificación
/// ("Producción global +10%") o lo que pide una condición ("Consigue 100
/// edificios"). Gracias a esto las mejoras, logros y aspectos NO necesitan
/// una descripción escrita a mano: se genera de sus propios datos, así que
/// cambiar un número en el asset cambia también el texto.
///
/// Las plantillas viven en textos.txt con las claves "est.<Estadistica>" y
/// "metrica.<MetricaJuego>".
/// </summary>
public static class DescriptorContenido
{
    /// <summary>Describe una bonificación, por ejemplo "Producción global +10%".</summary>
    public static string Describir(Modificador modificador)
    {
        string magnitud;

        switch (modificador.operacion)
        {
            case OperacionModificador.PorcentajeAditivo:
                magnitud = (modificador.valor >= 0d ? "+" : "-") + Porcentaje(System.Math.Abs(modificador.valor));
                break;

            case OperacionModificador.Multiplicador:
                magnitud = modificador.valor >= 1d
                    ? "x" + Numero(modificador.valor)
                    : "-" + Porcentaje(1d - modificador.valor);
                break;

            default:
                magnitud = "+" + (EsFraccion(modificador.estadistica) ? Porcentaje(modificador.valor) : Numero(modificador.valor));
                break;
        }

        string edificio = modificador.estadistica == Estadistica.ProduccionEdificio
            ? Loc.TO("edificio." + modificador.objetivoId, "#" + modificador.objetivoId)
            : string.Empty;

        return Loc.T("est." + modificador.estadistica, magnitud, edificio);
    }

    /// <summary>Describe varias bonificaciones, una por línea.</summary>
    public static string Describir(IList<Modificador> efectos)
    {
        if (efectos == null || efectos.Count == 0)
        {
            return string.Empty;
        }

        var texto = new StringBuilder();

        for (int i = 0; i < efectos.Count; i++)
        {
            if (i > 0)
            {
                texto.Append('\n');
            }

            texto.Append(Describir(efectos[i]));
        }

        return texto.ToString();
    }

    /// <summary>Describe una condición, por ejemplo "Ten 100 edificios en total".</summary>
    public static string Describir(Condicion condicion)
    {
        // Los requisitos son números redondos: "10K" se lee mejor que "10.0K".
        string valor = condicion.metrica == MetricaJuego.HorasJugadas
            ? Numero(condicion.valor)
            : FormateadorNumeros.FormatearNumero(condicion.valor, 1).Replace(".0", string.Empty);

        string edificio = condicion.metrica == MetricaJuego.CantidadDeEdificio
            ? Loc.TO("edificio." + condicion.objetivoId, "#" + condicion.objetivoId)
            : string.Empty;

        return Loc.T("metrica." + condicion.metrica, valor, edificio);
    }

    /// <summary>Las estadísticas de operación Plano cuyo valor es una fracción (0.01 = 1%) y no una cantidad.</summary>
    private static bool EsFraccion(Estadistica estadistica)
    {
        return estadistica == Estadistica.ClickPorcentajeProduccion || estadistica == Estadistica.EficienciaOffline;
    }

    private static string Porcentaje(double fraccion)
    {
        return (fraccion * 100d).ToString("0.##", CultureInfo.InvariantCulture) + "%";
    }

    private static string Numero(double valor)
    {
        return valor.ToString("0.##", CultureInfo.InvariantCulture);
    }
}
