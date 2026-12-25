using System;

public enum EstadoPartida
{
    EnCurso = 0,
    Terminada = 1
}

public enum CausaFin
{
    Ninguna = 0,
    Bancarrota = 1,
    Abdicacion = 2,
    Conquista = 3
}

/// <summary>Reglas de un Círculo del infierno (nivel de expansión del imperio).</summary>
[Serializable]
public class ParametrosCirculo
{
    /// <summary>Último edificio (por orden de progresión) que se puede comprar en este Círculo.</summary>
    public int ultimoOrdenDeEdificio = 5;

    /// <summary>Parte de la producción máxima de un ciclo que se paga como Tributo al entrar al Círculo.</summary>
    public double tasaDeTributoInicial = 0.10d;

    /// <summary>Por cuánto se multiplica esa tasa en cada cierre de ciclo dentro del Círculo.</summary>
    public double crecimientoDeTributoPorCiclo = 1.12d;

    /// <summary>Agonía que cuesta pasar al Círculo siguiente (o conquistar, si es el último).</summary>
    public double costoDeExpansion = 2520000d;

    /// <summary>Edificios totales necesarios para poder expandirse.</summary>
    public int edificiosRequeridos = 40;
}

/// <summary>Reglas numéricas de una partida. Todas son datos: salen de ConfiguracionPartida.</summary>
[Serializable]
public class ParametrosPartida
{
    public double duracionDelCiclo = 90d;
    public ParametrosCirculo[] circulos = new ParametrosCirculo[0];

    /// <summary>Interés que acumula la deuda en cada ciclo (0.10 = 10 %).</summary>
    public double interesPorCiclo = 0.10d;

    /// <summary>Límite de crédito, como parte del valor de reventa de los edificios.</summary>
    public double limiteDeCreditoSobreActivos = 0.5d;

    public int legadoPorCirculo = 10;
    public int ciclosPorPuntoDeLegado = 4;
    public int legadoPorConquista = 50;
}

/// <summary>
/// Lo que el motor de la partida necesita de la economía. En el juego lo
/// implementa Gestor_Partida; en las pruebas, una economía de mentira.
/// </summary>
public interface IEconomiaPartida
{
    double Reservas { get; }
    double ProduccionPorSegundo { get; }
    double MantenimientoPorSegundo { get; }

    /// <summary>Lo que se obtendría vendiendo todos los edificios.</summary>
    double ValorDeActivos { get; }

    int TotalDeEdificios { get; }

    /// <summary>Cobra hasta 'monto' de las reservas y devuelve lo realmente pagado.</summary>
    double Cobrar(double monto);

    /// <summary>Añade Agonía a las reservas sin contarla como ganancia de producción.</summary>
    void Ingresar(double monto);
}

/// <summary>Resumen de una partida terminada, para la pantalla final y el Legado.</summary>
public struct ResultadoPartida
{
    public CausaFin causa;
    public int ciclosCompletados;
    public int circuloAlcanzado;
    public double segundosJugados;
    public double tributoTotalPagado;
    public int legadoObtenido;
}

/// <summary>
/// MotorPartida
///
/// Lógica de una partida del roguelite, sin dependencia de Unity:
/// - Reloj de partida dividido en ciclos.
/// - Cobro continuo del mantenimiento e intereses de la deuda.
/// - Tributo en cada cierre de ciclo, que crece con el tiempo en el Círculo.
/// - Deuda: lo que no se puede pagar se convierte en deuda automáticamente.
/// - Bancarrota: la deuda supera el límite de crédito en dos cierres seguidos
///   (el primero es un aviso, así siempre hay un ciclo para reaccionar).
/// - Expansión por Círculos y conquista final.
/// - Puntuación de Legado según los hitos alcanzados.
///
/// Las reglas numéricas vienen de ParametrosPartida; aquí no hay constantes
/// de balance.
/// </summary>
public class MotorPartida
{
    private const double TOLERANCIA = 1e-9d;

    private readonly IEconomiaPartida economia;
    private ParametrosPartida parametros;

    public LibroMayor Libro { get; } = new LibroMayor();

    public EstadoPartida Estado { get; private set; }
    public CausaFin Causa { get; private set; }
    public ResultadoPartida Resultado { get; private set; }

    public double SegundosTotales { get; private set; }
    public double SegundosEnCiclo { get; private set; }

    /// <summary>Ciclo en curso, empezando en 1.</summary>
    public int Ciclo { get; private set; } = 1;

    /// <summary>Índice del Círculo actual, empezando en 0.</summary>
    public int Circulo { get; private set; }

    public int CiclosEnCirculo { get; private set; }
    public double Deuda { get; private set; }
    public double PicoDeProduccion { get; private set; }
    public double TributoTotalPagado { get; private set; }

    /// <summary>True si en el último cierre la deuda superaba el límite: el siguiente cierre así es bancarrota.</summary>
    public bool AvisoDeQuiebra { get; private set; }

    public event Action OnCierreDeCiclo;
    public event Action OnCirculoCambio;
    public event Action<ResultadoPartida> OnFin;

    public MotorPartida(IEconomiaPartida economia, ParametrosPartida parametros)
    {
        this.economia = economia;
        this.parametros = parametros ?? new ParametrosPartida();
    }

    public ParametrosPartida Parametros => parametros;

    public void EstablecerParametros(ParametrosPartida nuevos)
    {
        parametros = nuevos ?? new ParametrosPartida();
    }

    // ------------------------------------------------------------------ consultas

    public int CantidadDeCirculos => parametros.circulos != null ? parametros.circulos.Length : 0;
    public bool EsUltimoCirculo => Circulo >= CantidadDeCirculos - 1;
    public double DuracionDelCiclo => Math.Max(1d, parametros.duracionDelCiclo);
    public double SegundosParaElCierre => Math.Max(0d, DuracionDelCiclo - SegundosEnCiclo);

    public ParametrosCirculo CirculoActual
    {
        get
        {
            if (CantidadDeCirculos == 0)
            {
                return null;
            }

            return parametros.circulos[Math.Min(Math.Max(Circulo, 0), CantidadDeCirculos - 1)];
        }
    }

    /// <summary>Parte de la producción máxima de un ciclo que se pagará en el próximo cierre.</summary>
    public double TasaDeTributo
    {
        get
        {
            ParametrosCirculo c = CirculoActual;
            return c == null ? 0d : c.tasaDeTributoInicial * Math.Pow(c.crecimientoDeTributoPorCiclo, CiclosEnCirculo);
        }
    }

    /// <summary>
    /// Tributo del próximo cierre. Se calcula sobre la producción MÁXIMA
    /// alcanzada en la partida, no sobre la actual: suspender edificios no
    /// lo rebaja.
    /// </summary>
    public double TributoProximo => TasaDeTributo * Math.Max(PicoDeProduccion, economia.ProduccionPorSegundo) * DuracionDelCiclo;

    public double LimiteDeCredito => Math.Max(0d, parametros.limiteDeCreditoSobreActivos * economia.ValorDeActivos);
    public double CreditoDisponible => Math.Max(0d, LimiteDeCredito - Deuda);
    public double InteresPorSegundo => Deuda * parametros.interesPorCiclo / DuracionDelCiclo;

    /// <summary>Producción menos mantenimiento e intereses, por segundo.</summary>
    public double NetoOperativoPorSegundo => economia.ProduccionPorSegundo - economia.MantenimientoPorSegundo - InteresPorSegundo;

    /// <summary>
    /// Reservas que quedarían tras el próximo cierre si nada cambia. Si es
    /// negativo, ese importe pasaría a ser deuda.
    /// </summary>
    public double ReservasProyectadasAlCierre => economia.Reservas + NetoOperativoPorSegundo * SegundosParaElCierre - TributoProximo;

    public double CostoDeExpansion => CirculoActual != null ? CirculoActual.costoDeExpansion : 0d;
    public int EdificiosParaExpandir => CirculoActual != null ? CirculoActual.edificiosRequeridos : 0;

    public bool PuedeExpandir => Estado == EstadoPartida.EnCurso &&
                                 CirculoActual != null &&
                                 economia.TotalDeEdificios >= EdificiosParaExpandir &&
                                 economia.Reservas + TOLERANCIA >= CostoDeExpansion;

    // ------------------------------------------------------------------ avance del tiempo

    /// <summary>Hace avanzar la partida 'segundos' de tiempo de partida.</summary>
    public void Avanzar(double segundos)
    {
        if (Estado != EstadoPartida.EnCurso || segundos <= 0d || double.IsNaN(segundos))
        {
            return;
        }

        double produccion = economia.ProduccionPorSegundo;

        if (produccion > PicoDeProduccion)
        {
            PicoDeProduccion = produccion;
        }

        PagarObligacion(economia.MantenimientoPorSegundo * segundos, CategoriaFinanzas.Mantenimiento);

        if (Deuda > 0d)
        {
            double interes = InteresPorSegundo * segundos;
            Deuda += interes;
            Libro.Registrar(CategoriaFinanzas.Intereses, interes);
        }

        SegundosTotales += segundos;
        SegundosEnCiclo += segundos;

        while (SegundosEnCiclo >= DuracionDelCiclo && Estado == EstadoPartida.EnCurso)
        {
            SegundosEnCiclo -= DuracionDelCiclo;
            CerrarCiclo();
        }
    }

    private void CerrarCiclo()
    {
        double tributo = TributoProximo;
        double pagado = PagarObligacion(tributo, CategoriaFinanzas.Tributo);
        TributoTotalPagado += pagado;

        Ciclo++;
        CiclosEnCirculo++;

        if (Deuda > LimiteDeCredito + TOLERANCIA)
        {
            if (AvisoDeQuiebra)
            {
                Libro.CerrarCiclo();
                Terminar(CausaFin.Bancarrota);
                return;
            }

            AvisoDeQuiebra = true;
        }
        else
        {
            AvisoDeQuiebra = false;
        }

        Libro.CerrarCiclo();
        OnCierreDeCiclo?.Invoke();
    }

    /// <summary>
    /// Cobra una obligación. Lo que no alcance a pagarse con las reservas se
    /// convierte en deuda. Devuelve lo pagado en efectivo.
    /// </summary>
    private double PagarObligacion(double monto, CategoriaFinanzas categoria)
    {
        if (monto <= 0d)
        {
            return 0d;
        }

        double pagado = Math.Min(monto, Math.Max(0d, economia.Cobrar(monto)));
        double falta = monto - pagado;

        Libro.Registrar(categoria, monto);

        if (falta > TOLERANCIA)
        {
            Deuda += falta;
            Libro.Registrar(CategoriaFinanzas.Credito, falta);
        }

        return pagado;
    }

    // ------------------------------------------------------------------ decisiones del jugador

    /// <summary>Pide un préstamo, hasta el crédito disponible. Devuelve lo concedido.</summary>
    public double PedirPrestamo(double monto)
    {
        if (Estado != EstadoPartida.EnCurso)
        {
            return 0d;
        }

        double concedido = Math.Min(monto, CreditoDisponible);

        if (concedido <= TOLERANCIA)
        {
            return 0d;
        }

        Deuda += concedido;
        economia.Ingresar(concedido);
        Libro.Registrar(CategoriaFinanzas.Credito, concedido);
        return concedido;
    }

    /// <summary>Paga deuda con las reservas. Devuelve lo pagado.</summary>
    public double Amortizar(double monto)
    {
        if (Estado != EstadoPartida.EnCurso || Deuda <= 0d)
        {
            return 0d;
        }

        double objetivo = Math.Min(Math.Min(monto, Deuda), economia.Reservas);

        if (objetivo <= TOLERANCIA)
        {
            return 0d;
        }

        double pagado = Math.Min(objetivo, Math.Max(0d, economia.Cobrar(objetivo)));
        Deuda = Math.Max(0d, Deuda - pagado);

        if (Deuda < TOLERANCIA)
        {
            Deuda = 0d;
        }

        Libro.Registrar(CategoriaFinanzas.PagoDeDeuda, pagado);
        return pagado;
    }

    /// <summary>
    /// Pasa al Círculo siguiente. En el último Círculo, expandirse es
    /// conquistar el infierno y termina la partida con victoria.
    /// </summary>
    public bool Expandir()
    {
        if (!PuedeExpandir)
        {
            return false;
        }

        double costo = CostoDeExpansion;
        double pagado = economia.Cobrar(costo);
        Libro.Registrar(CategoriaFinanzas.Expansion, pagado);

        if (EsUltimoCirculo)
        {
            Terminar(CausaFin.Conquista);
            return true;
        }

        Circulo++;
        CiclosEnCirculo = 0;
        OnCirculoCambio?.Invoke();
        return true;
    }

    /// <summary>Termina la partida por decisión del jugador.</summary>
    public void Abdicar()
    {
        if (Estado == EstadoPartida.EnCurso)
        {
            Terminar(CausaFin.Abdicacion);
        }
    }

    private void Terminar(CausaFin causa)
    {
        Estado = EstadoPartida.Terminada;
        Causa = causa;

        int ciclosCompletados = Math.Max(0, Ciclo - 1);
        int legado = Circulo * parametros.legadoPorCirculo;

        if (parametros.ciclosPorPuntoDeLegado > 0)
        {
            legado += ciclosCompletados / parametros.ciclosPorPuntoDeLegado;
        }

        if (causa == CausaFin.Conquista)
        {
            legado += parametros.legadoPorConquista;
        }

        Resultado = new ResultadoPartida
        {
            causa = causa,
            ciclosCompletados = ciclosCompletados,
            circuloAlcanzado = Circulo + 1,
            segundosJugados = SegundosTotales,
            tributoTotalPagado = TributoTotalPagado,
            legadoObtenido = Math.Max(0, legado)
        };

        OnFin?.Invoke(Resultado);
    }

    // ------------------------------------------------------------------ ciclo de vida y guardado

    /// <summary>Deja el motor listo para una partida nueva.</summary>
    public void Reiniciar()
    {
        Estado = EstadoPartida.EnCurso;
        Causa = CausaFin.Ninguna;
        Resultado = default(ResultadoPartida);
        SegundosTotales = 0d;
        SegundosEnCiclo = 0d;
        Ciclo = 1;
        Circulo = 0;
        CiclosEnCirculo = 0;
        Deuda = 0d;
        PicoDeProduccion = 0d;
        TributoTotalPagado = 0d;
        AvisoDeQuiebra = false;
        Libro.Vaciar();
    }

    public void Capturar(DatosPartidaGuardada datos)
    {
        datos.terminada = Estado == EstadoPartida.Terminada;
        datos.causaFin = (int)Causa;
        datos.segundosTotales = SegundosTotales;
        datos.segundosEnCiclo = SegundosEnCiclo;
        datos.ciclo = Ciclo;
        datos.circulo = Circulo;
        datos.ciclosEnCirculo = CiclosEnCirculo;
        datos.deuda = ValorEconomico.ATexto(Deuda);
        datos.picoDeProduccion = ValorEconomico.ATexto(PicoDeProduccion);
        datos.tributoTotalPagado = ValorEconomico.ATexto(TributoTotalPagado);
        datos.avisoDeQuiebra = AvisoDeQuiebra;
        datos.legadoDelResultado = Resultado.legadoObtenido;
        datos.libroCicloActual = Libro.CopiarCicloActual();
        datos.libroCicloAnterior = Libro.CopiarCicloAnterior();
        datos.libroTotal = Libro.CopiarTotal();
    }

    public void Restaurar(DatosPartidaGuardada datos)
    {
        Reiniciar();

        if (datos == null)
        {
            return;
        }

        SegundosTotales = Sanear(datos.segundosTotales);
        SegundosEnCiclo = Math.Min(Sanear(datos.segundosEnCiclo), DuracionDelCiclo);
        Ciclo = Math.Max(1, datos.ciclo);
        Circulo = Math.Min(Math.Max(0, datos.circulo), Math.Max(0, CantidadDeCirculos - 1));
        CiclosEnCirculo = Math.Max(0, datos.ciclosEnCirculo);
        Deuda = Sanear(ValorEconomico.DesdeTexto(datos.deuda));
        PicoDeProduccion = Sanear(ValorEconomico.DesdeTexto(datos.picoDeProduccion));
        TributoTotalPagado = Sanear(ValorEconomico.DesdeTexto(datos.tributoTotalPagado));
        AvisoDeQuiebra = datos.avisoDeQuiebra;
        Libro.Restaurar(datos.libroCicloActual, datos.libroCicloAnterior, datos.libroTotal);

        if (datos.terminada)
        {
            Estado = EstadoPartida.Terminada;
            Causa = (CausaFin)Math.Min(Math.Max(datos.causaFin, 0), 3);
            Resultado = new ResultadoPartida
            {
                causa = Causa,
                ciclosCompletados = Math.Max(0, Ciclo - 1),
                circuloAlcanzado = Circulo + 1,
                segundosJugados = SegundosTotales,
                tributoTotalPagado = TributoTotalPagado,
                legadoObtenido = Math.Max(0, datos.legadoDelResultado)
            };
        }
    }

    private static double Sanear(double valor)
    {
        return double.IsNaN(valor) || double.IsInfinity(valor) || valor < 0d ? 0d : valor;
    }
}
