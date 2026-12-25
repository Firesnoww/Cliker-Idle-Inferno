using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestor_Partida
///
/// Une el motor de la partida (MotorPartida, lógica pura) con el juego:
/// - Le hace avanzar el tiempo, salvo en pausa.
/// - Le presta la economía real (reservas, producción, mantenimiento).
/// - Aplica a cada edificio las reglas de la partida: ritmo, mantenimiento
///   y bloqueo por Círculo.
/// - Lleva el libro mayor escuchando cada entrada y salida de Agonía.
/// - Guarda la partida y el perfil permanente (Legado).
/// - Termina la partida y empieza la siguiente.
///
/// Con el juego cerrado no pasa nada: el reloj de partida solo avanza aquí,
/// en Update.
/// </summary>
[DefaultExecutionOrder(50)]
public class Gestor_Partida : MonoBehaviour, IGuardable, IEconomiaPartida
{
    [SerializeField] private ContextoJuego contexto;
    [SerializeField] private ConfiguracionPartida configuracion;

    private MotorPartida motor;
    private DatosPerfilGuardado perfil = new DatosPerfilGuardado();
    private bool pausada;
    private bool legadoYaSumado;
    private bool ignorandoMovimientos;
    private bool suscrito;

    private readonly List<Productor> ordenados = new List<Productor>();

    /// <summary>Cambios puntuales (compra, venta, préstamo, expansión, pausa). La interfaz se refresca con esto.</summary>
    public event Action OnCambio;

    public event Action OnCierreDeCiclo;
    public event Action OnAvisoDeQuiebra;
    public event Action OnCirculoCambio;
    public event Action<ResultadoPartida> OnPartidaTerminada;
    public event Action OnPartidaNueva;
    public event Action OnEstadoCambiado;

    public ConfiguracionPartida Configuracion => configuracion;

    public MotorPartida Motor
    {
        get
        {
            if (motor == null)
            {
                motor = new MotorPartida(this, configuracion != null ? configuracion.CrearParametros() : new ParametrosPartida());
                motor.OnCierreDeCiclo += AlCerrarCiclo;
                motor.OnCirculoCambio += AlCambiarDeCirculo;
                motor.OnFin += AlTerminar;
            }

            return motor;
        }
    }

    public bool Terminada => Motor.Estado == EstadoPartida.Terminada;

    public bool Pausada
    {
        get => pausada;
        set
        {
            if (pausada == value)
            {
                return;
            }

            pausada = value;
            AplicarBloqueosALaEconomia();
            OnCambio?.Invoke();
        }
    }

    public int Legado => perfil.legado;
    public int PartidasTerminadas => perfil.partidasTerminadas;
    public int MejorCirculo => perfil.mejorCirculo;
    public double ReembolsoPorVenta => configuracion != null ? configuracion.reembolsoPorVenta : 0.5d;

    private Gestor_Economia Economia => contexto != null ? contexto.Economia : null;

    // ------------------------------------------------------------------ ciclo de vida

    private void OnEnable()
    {
        Suscribir();
    }

    private void Start()
    {
        if (contexto == null || contexto.Economia == null || configuracion == null)
        {
            Debug.LogError("Gestor_Partida: falta asignar el contexto o la configuración.", this);
            enabled = false;
            return;
        }

        Suscribir();
        AplicarReglasAEdificios();
        AplicarBloqueosALaEconomia();
    }

    private void OnDisable()
    {
        if (!suscrito || Economia == null)
        {
            return;
        }

        Economia.OnMovimiento -= AlMoverseAgonia;
        Economia.OnProductoresRegistrados -= AplicarReglasAEdificios;
        suscrito = false;
    }

    private void Suscribir()
    {
        if (suscrito || Economia == null)
        {
            return;
        }

        Economia.OnMovimiento += AlMoverseAgonia;
        Economia.OnProductoresRegistrados += AplicarReglasAEdificios;
        suscrito = true;
    }

    private void Update()
    {
        if (pausada || Terminada)
        {
            return;
        }

        // Mismo tope que la producción: un tirón largo del sistema no debe
        // cobrar de golpe varios ciclos de gastos.
        Motor.Avanzar(Math.Min(Time.unscaledDeltaTime, 5f));
    }

    // ------------------------------------------------------------------ IEconomiaPartida

    public double Reservas => Economia != null ? Economia.Agonia : 0d;
    public double ProduccionPorSegundo => Economia != null ? Economia.ProduccionTotalPorSegundo : 0d;
    public int TotalDeEdificios => Economia != null ? Economia.ObtenerCantidadTotalEdificios() : 0;

    public double MantenimientoPorSegundo
    {
        get
        {
            double total = 0d;

            if (Economia != null)
            {
                IReadOnlyList<Productor> productores = Economia.ProductoresRegistrados;

                for (int i = 0; i < productores.Count; i++)
                {
                    total += productores[i].ObtenerMantenimientoPorSegundo();
                }
            }

            return total;
        }
    }

    public double ValorDeActivos
    {
        get
        {
            double total = 0d;

            if (Economia != null)
            {
                IReadOnlyList<Productor> productores = Economia.ProductoresRegistrados;

                for (int i = 0; i < productores.Count; i++)
                {
                    total += productores[i].ObtenerValorDeReventa(ReembolsoPorVenta);
                }
            }

            return total;
        }
    }

    /// <summary>El motor ya anota estos movimientos en el libro con su categoría: aquí no se duplican.</summary>
    public double Cobrar(double monto)
    {
        if (Economia == null)
        {
            return 0d;
        }

        ignorandoMovimientos = true;
        double cobrado = Economia.CobrarHasta(monto, CategoriaFinanzas.OtrosGastos);
        ignorandoMovimientos = false;
        return cobrado;
    }

    public void Ingresar(double monto)
    {
        if (Economia == null)
        {
            return;
        }

        ignorandoMovimientos = true;
        Economia.IngresarSinHistorico(monto, CategoriaFinanzas.OtrosIngresos);
        ignorandoMovimientos = false;
    }

    private void AlMoverseAgonia(CategoriaFinanzas categoria, double monto)
    {
        if (!ignorandoMovimientos)
        {
            Motor.Libro.Registrar(categoria, monto);
        }
    }

    // ------------------------------------------------------------------ decisiones del jugador

    public void AlternarSuspension(Productor productor)
    {
        if (productor == null || Terminada)
        {
            return;
        }

        productor.EstablecerSuspendido(!productor.Suspendido);
        Notificar();
    }

    /// <summary>Vende unidades de un edificio y devuelve la Agonía recuperada.</summary>
    public double Vender(Productor productor, int unidades)
    {
        if (productor == null || Terminada || Economia == null)
        {
            return 0d;
        }

        double recuperado = productor.VenderEdificios(unidades, ReembolsoPorVenta);

        if (recuperado > 0d)
        {
            Economia.IngresarSinHistorico(recuperado, CategoriaFinanzas.VentaDeActivos);
            Notificar();
        }

        return recuperado;
    }

    public double PedirPrestamo(double monto)
    {
        double concedido = Motor.PedirPrestamo(monto);

        if (concedido > 0d)
        {
            Notificar();
        }

        return concedido;
    }

    public double AmortizarTodo()
    {
        double pagado = Motor.Amortizar(double.MaxValue);

        if (pagado > 0d)
        {
            Notificar();
        }

        return pagado;
    }

    public bool Expandir()
    {
        if (!Motor.Expandir())
        {
            return false;
        }

        Notificar();
        return true;
    }

    public void Abdicar()
    {
        Motor.Abdicar();
    }

    /// <summary>Empieza una administración nueva. Solo vale con la anterior terminada.</summary>
    public void NuevaPartida()
    {
        if (!Terminada || Economia == null)
        {
            return;
        }

        Motor.Reiniciar();
        legadoYaSumado = false;
        pausada = false;
        AplicarBloqueosALaEconomia();

        // Reinicia Agonía, edificios, Infraestructura y mejoras, y avisa a
        // los sistemas que escuchan el reinicio (eventos, listas, guardado).
        Economia.ReiniciarPorPrestigio();

        AplicarReglasAEdificios();
        OnPartidaNueva?.Invoke();
        Notificar();
    }

    // ------------------------------------------------------------------ reglas sobre los edificios

    /// <summary>Índice del edificio (0 = el primero) entre todos los de la partida, por orden de progresión.</summary>
    private void AplicarReglasAEdificios()
    {
        if (Economia == null || configuracion == null)
        {
            return;
        }

        ordenados.Clear();
        ordenados.AddRange(Economia.ProductoresRegistrados);
        ordenados.Sort((a, b) => a.OrdenProgresion.CompareTo(b.OrdenProgresion));

        ParametrosCirculo circulo = Motor.CirculoActual;
        int ultimoPermitido = circulo != null ? circulo.ultimoOrdenDeEdificio : int.MaxValue;
        int ultimoIndice = Math.Max(1, ordenados.Count - 1);

        for (int i = 0; i < ordenados.Count; i++)
        {
            double t = i / (double)ultimoIndice;
            double mantenimiento = configuracion.mantenimientoPrimerEdificio + (configuracion.mantenimientoUltimoEdificio - configuracion.mantenimientoPrimerEdificio) * t;
            double factor = configuracion.ritmoDeProduccion * Math.Pow(configuracion.aceleracionPorEdificio, i);

            ordenados[i].EstablecerReglasDePartida(
                i + 1 > ultimoPermitido,
                factor,
                mantenimiento,
                configuracion.crecimientoMantenimientoPorMejora,
                configuracion.mantenimientoSuspendido);
        }
    }

    private void AplicarBloqueosALaEconomia()
    {
        if (Economia == null)
        {
            return;
        }

        Economia.ProduccionDetenida = pausada || Terminada;
        Economia.OperacionesBloqueadas = Terminada;
    }

    // ------------------------------------------------------------------ reacciones al motor

    private void AlCerrarCiclo()
    {
        OnCierreDeCiclo?.Invoke();

        if (Motor.AvisoDeQuiebra)
        {
            OnAvisoDeQuiebra?.Invoke();
        }

        Notificar();
    }

    private void AlCambiarDeCirculo()
    {
        AplicarReglasAEdificios();
        OnCirculoCambio?.Invoke();
    }

    private void AlTerminar(ResultadoPartida resultado)
    {
        SumarLegado(resultado);
        AplicarBloqueosALaEconomia();
        OnPartidaTerminada?.Invoke(resultado);
        Notificar();
    }

    private void SumarLegado(ResultadoPartida resultado)
    {
        if (legadoYaSumado)
        {
            return;
        }

        legadoYaSumado = true;
        perfil.legado += resultado.legadoObtenido;
        perfil.legadoHistorico += resultado.legadoObtenido;
        perfil.partidasTerminadas++;
        perfil.mejorCirculo = Math.Max(perfil.mejorCirculo, resultado.circuloAlcanzado);

        if (resultado.causa == CausaFin.Bancarrota)
        {
            perfil.bancarrotas++;
        }
        else if (resultado.causa == CausaFin.Conquista)
        {
            perfil.conquistas++;
        }
    }

    private void Notificar()
    {
        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();
    }

    // ------------------------------------------------------------------ guardado

    public void CapturarEstado(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();

        Motor.Capturar(datos.partida);
        datos.partida.legadoYaSumado = legadoYaSumado;

        datos.perfil.legado = perfil.legado;
        datos.perfil.legadoHistorico = perfil.legadoHistorico;
        datos.perfil.partidasTerminadas = perfil.partidasTerminadas;
        datos.perfil.bancarrotas = perfil.bancarrotas;
        datos.perfil.conquistas = perfil.conquistas;
        datos.perfil.mejorCirculo = perfil.mejorCirculo;
    }

    public void RestaurarEstado(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();

        perfil = new DatosPerfilGuardado
        {
            legado = Math.Max(0, datos.perfil.legado),
            legadoHistorico = Math.Max(0, datos.perfil.legadoHistorico),
            partidasTerminadas = Math.Max(0, datos.perfil.partidasTerminadas),
            bancarrotas = Math.Max(0, datos.perfil.bancarrotas),
            conquistas = Math.Max(0, datos.perfil.conquistas),
            mejorCirculo = Math.Max(0, datos.perfil.mejorCirculo)
        };

        Motor.Restaurar(datos.partida);
        legadoYaSumado = datos.partida.legadoYaSumado;
        pausada = false;

        // Si el juego se cerró justo al terminar, el Legado pudo quedar sin sumar.
        if (Terminada)
        {
            SumarLegado(Motor.Resultado);
        }

        AplicarBloqueosALaEconomia();
    }
}
