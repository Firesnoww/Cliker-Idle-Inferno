using System;

/// <summary>
/// Categorías del libro mayor. Las primeras son entradas de Agonía y el
/// resto salidas; el orden importa porque el guardado las indexa por número:
/// las nuevas se añaden al final de su bloque usando un valor libre.
/// </summary>
public enum CategoriaFinanzas
{
    // --- Entradas
    Produccion = 0,
    Clic = 1,
    Eventos = 2,
    VentaDeActivos = 3,
    Credito = 4,
    OtrosIngresos = 5,

    // --- Salidas
    Compras = 10,
    Mantenimiento = 11,
    Tributo = 12,
    Intereses = 13,
    PagoDeDeuda = 14,
    Expansion = 15,
    OtrosGastos = 16
}

/// <summary>
/// LibroMayor
///
/// Registro de todo lo que entra y sale durante una partida, agrupado por
/// categoría. Es la única fuente de datos del panel de finanzas: un sistema
/// nuevo solo tiene que registrar sus movimientos aquí para aparecer en él.
///
/// Lleva tres columnas: el ciclo en curso, el último ciclo cerrado (para
/// comparar) y el total de la partida.
///
/// No depende de Unity: se puede probar y simular sin el motor.
/// </summary>
public class LibroMayor
{
    public const int CANTIDAD_DE_CATEGORIAS = 17;

    private readonly double[] cicloActual = new double[CANTIDAD_DE_CATEGORIAS];
    private readonly double[] cicloAnterior = new double[CANTIDAD_DE_CATEGORIAS];
    private readonly double[] totalPartida = new double[CANTIDAD_DE_CATEGORIAS];

    public static bool EsEntrada(CategoriaFinanzas categoria)
    {
        return (int)categoria < 10;
    }

    /// <summary>
    /// True para lo que forma parte del funcionamiento normal del imperio.
    /// Quedan fuera las inversiones (compras, expansión) y la financiación
    /// (crédito, venta de activos, pago de deuda), que el panel muestra aparte.
    /// </summary>
    public static bool EsOperativa(CategoriaFinanzas categoria)
    {
        switch (categoria)
        {
            case CategoriaFinanzas.Produccion:
            case CategoriaFinanzas.Clic:
            case CategoriaFinanzas.Eventos:
            case CategoriaFinanzas.OtrosIngresos:
            case CategoriaFinanzas.Mantenimiento:
            case CategoriaFinanzas.Tributo:
            case CategoriaFinanzas.Intereses:
            case CategoriaFinanzas.OtrosGastos:
                return true;
            default:
                return false;
        }
    }

    public void Registrar(CategoriaFinanzas categoria, double monto)
    {
        if (monto <= 0d || double.IsNaN(monto) || double.IsInfinity(monto))
        {
            return;
        }

        int i = (int)categoria;
        cicloActual[i] += monto;
        totalPartida[i] += monto;
    }

    public double EnCicloActual(CategoriaFinanzas categoria)
    {
        return cicloActual[(int)categoria];
    }

    public double EnCicloAnterior(CategoriaFinanzas categoria)
    {
        return cicloAnterior[(int)categoria];
    }

    public double EnTotal(CategoriaFinanzas categoria)
    {
        return totalPartida[(int)categoria];
    }

    /// <summary>Suma de entradas operativas del último ciclo cerrado.</summary>
    public double IngresosOperativosCicloAnterior()
    {
        return SumarOperativas(cicloAnterior, true);
    }

    /// <summary>Suma de salidas operativas del último ciclo cerrado.</summary>
    public double GastosOperativosCicloAnterior()
    {
        return SumarOperativas(cicloAnterior, false);
    }

    /// <summary>Pasa el ciclo en curso a "ciclo anterior" y empieza uno limpio.</summary>
    public void CerrarCiclo()
    {
        Array.Copy(cicloActual, cicloAnterior, CANTIDAD_DE_CATEGORIAS);
        Array.Clear(cicloActual, 0, CANTIDAD_DE_CATEGORIAS);
    }

    public void Vaciar()
    {
        Array.Clear(cicloActual, 0, CANTIDAD_DE_CATEGORIAS);
        Array.Clear(cicloAnterior, 0, CANTIDAD_DE_CATEGORIAS);
        Array.Clear(totalPartida, 0, CANTIDAD_DE_CATEGORIAS);
    }

    public double[] CopiarCicloActual() { return (double[])cicloActual.Clone(); }
    public double[] CopiarCicloAnterior() { return (double[])cicloAnterior.Clone(); }
    public double[] CopiarTotal() { return (double[])totalPartida.Clone(); }

    public void Restaurar(double[] actual, double[] anterior, double[] total)
    {
        Volcar(actual, cicloActual);
        Volcar(anterior, cicloAnterior);
        Volcar(total, totalPartida);
    }

    private static void Volcar(double[] origen, double[] destino)
    {
        Array.Clear(destino, 0, destino.Length);

        if (origen == null)
        {
            return;
        }

        int n = Math.Min(origen.Length, destino.Length);

        for (int i = 0; i < n; i++)
        {
            double valor = origen[i];
            destino[i] = double.IsNaN(valor) || double.IsInfinity(valor) || valor < 0d ? 0d : valor;
        }
    }

    private static double SumarOperativas(double[] columna, bool entradas)
    {
        double suma = 0d;

        foreach (CategoriaFinanzas categoria in Enum.GetValues(typeof(CategoriaFinanzas)))
        {
            if (EsOperativa(categoria) && EsEntrada(categoria) == entradas)
            {
                suma += columna[(int)categoria];
            }
        }

        return suma;
    }
}
