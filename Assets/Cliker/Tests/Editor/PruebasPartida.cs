using NUnit.Framework;
using UnityEngine;

/// <summary>
/// Pruebas de la lógica de una partida del roguelite: libro mayor, reloj de
/// ciclos, mantenimiento, Tributo, deuda, bancarrota, expansión, Legado y
/// guardado. Usan una economía de mentira para no depender de la escena.
/// </summary>
public class PruebasPartida
{
    /// <summary>Economía mínima controlada por la prueba.</summary>
    private class EconomiaFalsa : IEconomiaPartida
    {
        public double reservas;
        public double produccion;
        public double mantenimiento;
        public double activos;
        public int edificios;

        public double Reservas => reservas;
        public double ProduccionPorSegundo => produccion;
        public double MantenimientoPorSegundo => mantenimiento;
        public double ValorDeActivos => activos;
        public int TotalDeEdificios => edificios;

        public double Cobrar(double monto)
        {
            double pagado = System.Math.Min(monto, reservas);
            reservas -= pagado;
            return pagado;
        }

        public void Ingresar(double monto)
        {
            reservas += monto;
        }
    }

    private static ParametrosPartida Parametros()
    {
        return new ParametrosPartida
        {
            duracionDelCiclo = 100d,
            interesPorCiclo = 0.10d,
            limiteDeCreditoSobreActivos = 0.5d,
            legadoPorCirculo = 10,
            ciclosPorPuntoDeLegado = 4,
            legadoPorConquista = 50,
            circulos = new[]
            {
                new ParametrosCirculo { ultimoOrdenDeEdificio = 5, tasaDeTributoInicial = 0.10d, crecimientoDeTributoPorCiclo = 2d, costoDeExpansion = 1000d, edificiosRequeridos = 10 },
                new ParametrosCirculo { ultimoOrdenDeEdificio = 10, tasaDeTributoInicial = 0.20d, crecimientoDeTributoPorCiclo = 2d, costoDeExpansion = 5000d, edificiosRequeridos = 20 }
            }
        };
    }

    // ------------------------------------------------------------------ libro mayor

    [Test]
    public void LibroMayor_SeparaCicloActualAnteriorYTotal()
    {
        var libro = new LibroMayor();
        libro.Registrar(CategoriaFinanzas.Produccion, 100d);
        libro.Registrar(CategoriaFinanzas.Mantenimiento, 30d);
        libro.Registrar(CategoriaFinanzas.Compras, 500d);

        Assert.AreEqual(100d, libro.EnCicloActual(CategoriaFinanzas.Produccion));
        Assert.AreEqual(0d, libro.EnCicloAnterior(CategoriaFinanzas.Produccion));

        libro.CerrarCiclo();
        libro.Registrar(CategoriaFinanzas.Produccion, 7d);

        Assert.AreEqual(7d, libro.EnCicloActual(CategoriaFinanzas.Produccion));
        Assert.AreEqual(100d, libro.EnCicloAnterior(CategoriaFinanzas.Produccion));
        Assert.AreEqual(107d, libro.EnTotal(CategoriaFinanzas.Produccion));
        Assert.AreEqual(100d, libro.IngresosOperativosCicloAnterior(), "Las compras no son ingreso operativo");
        Assert.AreEqual(30d, libro.GastosOperativosCicloAnterior(), "Las compras son inversión, no gasto operativo");
    }

    [Test]
    public void LibroMayor_IgnoraMontosInvalidos()
    {
        var libro = new LibroMayor();
        libro.Registrar(CategoriaFinanzas.Tributo, -5d);
        libro.Registrar(CategoriaFinanzas.Tributo, double.NaN);
        libro.Registrar(CategoriaFinanzas.Tributo, double.PositiveInfinity);

        Assert.AreEqual(0d, libro.EnTotal(CategoriaFinanzas.Tributo));
    }

    // ------------------------------------------------------------------ tiempo, mantenimiento y Tributo

    [Test]
    public void Mantenimiento_SeCobraDeFormaContinua()
    {
        var economia = new EconomiaFalsa { reservas = 1000d, produccion = 0d, mantenimiento = 2d };
        var motor = new MotorPartida(economia, Parametros());

        motor.Avanzar(10d);

        Assert.AreEqual(980d, economia.reservas, 1e-9);
        Assert.AreEqual(20d, motor.Libro.EnCicloActual(CategoriaFinanzas.Mantenimiento), 1e-9);
        Assert.AreEqual(1, motor.Ciclo, "Diez segundos no cierran un ciclo de cien");
        Assert.AreEqual(90d, motor.SegundosParaElCierre, 1e-9);
    }

    [Test]
    public void Tributo_SeCobraAlCierreSobreLaProduccionMaxima()
    {
        var economia = new EconomiaFalsa { reservas = 5000d, produccion = 10d };
        var motor = new MotorPartida(economia, Parametros());

        motor.Avanzar(1d);
        Assert.AreEqual(10d, motor.PicoDeProduccion);
        Assert.AreEqual(0.10d * 10d * 100d, motor.TributoProximo, 1e-9, "10 % de la producción máxima de un ciclo");

        // Suspender todo no rebaja el Tributo: se calcula sobre el máximo alcanzado.
        economia.produccion = 0d;
        motor.Avanzar(99d);

        Assert.AreEqual(2, motor.Ciclo);
        Assert.AreEqual(4900d, economia.reservas, 1e-9);
        Assert.AreEqual(100d, motor.Libro.EnCicloAnterior(CategoriaFinanzas.Tributo), 1e-9);
        Assert.AreEqual(0.20d, motor.TasaDeTributo, 1e-9, "La tasa crece en cada cierre dentro del Círculo");
    }

    [Test]
    public void Proyeccion_AvisaSiNoAlcanzaraParaElTributo()
    {
        var economia = new EconomiaFalsa { reservas = 10d, produccion = 10d, mantenimiento = 9.5d };
        var motor = new MotorPartida(economia, Parametros());

        motor.Avanzar(1d);

        Assert.AreEqual(0.5d, motor.NetoOperativoPorSegundo, 1e-9);
        Assert.Less(motor.ReservasProyectadasAlCierre, 0d, "Con tan poco neto no llegará a pagar el Tributo");
    }

    // ------------------------------------------------------------------ deuda y bancarrota

    [Test]
    public void LoQueNoSePuedePagar_PasaADeuda()
    {
        var economia = new EconomiaFalsa { reservas = 5d, mantenimiento = 1d, activos = 1000d };
        var motor = new MotorPartida(economia, Parametros());

        motor.Avanzar(20d);

        Assert.AreEqual(0d, economia.reservas, 1e-9);
        Assert.Greater(motor.Deuda, 15d - 1e-6, "Los 15 que faltaron son deuda");
        Assert.AreEqual(20d, motor.Libro.EnCicloActual(CategoriaFinanzas.Mantenimiento), 1e-9, "El gasto se anota entero aunque se financie");
        Assert.AreEqual(15d, motor.Libro.EnCicloActual(CategoriaFinanzas.Credito), 1e-9);
    }

    [Test]
    public void Deuda_AcumulaInteres()
    {
        var economia = new EconomiaFalsa { reservas = 0d, activos = 100000d };
        var motor = new MotorPartida(economia, Parametros());

        Assert.AreEqual(1000d, motor.PedirPrestamo(1000d));
        Assert.AreEqual(1000d, economia.reservas);

        motor.Avanzar(50d);

        Assert.Greater(motor.Deuda, 1049d, "Medio ciclo al 10 % por ciclo");
        Assert.Less(motor.Deuda, 1052d);
        Assert.Greater(motor.Libro.EnCicloActual(CategoriaFinanzas.Intereses), 49d);
    }

    [Test]
    public void Prestamo_NoSuperaElLimiteDeCredito()
    {
        var economia = new EconomiaFalsa { activos = 1000d };
        var motor = new MotorPartida(economia, Parametros());

        Assert.AreEqual(500d, motor.LimiteDeCredito);
        Assert.AreEqual(500d, motor.PedirPrestamo(9999d), "Solo se concede hasta el límite");
        Assert.AreEqual(0d, motor.PedirPrestamo(1d), "Sin crédito disponible no hay más préstamo");
        Assert.AreEqual(0d, motor.CreditoDisponible);
    }

    [Test]
    public void Amortizar_PagaLoQueAlcance()
    {
        var economia = new EconomiaFalsa { activos = 10000d };
        var motor = new MotorPartida(economia, Parametros());
        motor.PedirPrestamo(1000d);
        economia.reservas = 400d;

        Assert.AreEqual(400d, motor.Amortizar(double.MaxValue));
        Assert.AreEqual(600d, motor.Deuda, 1e-9);
        Assert.AreEqual(0d, economia.reservas);

        economia.reservas = 5000d;
        Assert.AreEqual(600d, motor.Amortizar(double.MaxValue));
        Assert.AreEqual(0d, motor.Deuda);
        Assert.AreEqual(4400d, economia.reservas);
    }

    [Test]
    public void Bancarrota_LlegaTrasUnAvisoYNoAntes()
    {
        // Sin activos no hay crédito: cualquier deuda supera el límite.
        var economia = new EconomiaFalsa { reservas = 0d, produccion = 10d, activos = 0d };
        var motor = new MotorPartida(economia, Parametros());
        bool terminada = false;
        motor.OnFin += _ => terminada = true;

        economia.produccion = 0d;
        motor.Avanzar(1d);
        economia.produccion = 10d;
        motor.Avanzar(1d);
        economia.produccion = 0d;

        motor.Avanzar(98d);
        Assert.AreEqual(EstadoPartida.EnCurso, motor.Estado, "El primer cierre con deuda excesiva solo avisa");
        Assert.IsTrue(motor.AvisoDeQuiebra);
        Assert.IsFalse(terminada);

        motor.Avanzar(100d);
        Assert.AreEqual(EstadoPartida.Terminada, motor.Estado);
        Assert.AreEqual(CausaFin.Bancarrota, motor.Causa);
        Assert.IsTrue(terminada);
        Assert.AreEqual(2, motor.Resultado.ciclosCompletados);
    }

    [Test]
    public void AvisoDeQuiebra_SeRetiraSiSeCorrigeATiempo()
    {
        var economia = new EconomiaFalsa { reservas = 0d, produccion = 10d, activos = 0d };
        var motor = new MotorPartida(economia, Parametros());

        motor.Avanzar(100d);
        Assert.IsTrue(motor.AvisoDeQuiebra);

        // El jugador reacciona: consigue reservas y paga la deuda.
        economia.reservas = 1e6d;
        motor.Amortizar(double.MaxValue);
        motor.Avanzar(100d);

        Assert.IsFalse(motor.AvisoDeQuiebra);
        Assert.AreEqual(EstadoPartida.EnCurso, motor.Estado);
    }

    [Test]
    public void PartidaTerminada_YaNoAvanzaNiPresta()
    {
        var economia = new EconomiaFalsa { reservas = 100d, mantenimiento = 1d, activos = 1000d };
        var motor = new MotorPartida(economia, Parametros());

        motor.Abdicar();
        motor.Avanzar(50d);

        Assert.AreEqual(CausaFin.Abdicacion, motor.Causa);
        Assert.AreEqual(100d, economia.reservas, "Una partida terminada no cobra nada");
        Assert.AreEqual(0d, motor.PedirPrestamo(100d));
    }

    // ------------------------------------------------------------------ expansión y Legado

    [Test]
    public void Expandir_ExigeEdificiosYAgonia()
    {
        var economia = new EconomiaFalsa { reservas = 999d, edificios = 10 };
        var motor = new MotorPartida(economia, Parametros());

        Assert.IsFalse(motor.PuedeExpandir, "Falta Agonía");
        economia.reservas = 1000d;
        economia.edificios = 9;
        Assert.IsFalse(motor.PuedeExpandir, "Faltan edificios");
        economia.edificios = 10;
        Assert.IsTrue(motor.PuedeExpandir);
    }

    [Test]
    public void Expandir_CambiaDeCirculoYReiniciaLaTasa()
    {
        var economia = new EconomiaFalsa { reservas = 1e6d, produccion = 1d, edificios = 50 };
        var motor = new MotorPartida(economia, Parametros());
        int cambios = 0;
        motor.OnCirculoCambio += () => cambios++;

        motor.Avanzar(200d);
        Assert.AreEqual(0.40d, motor.TasaDeTributo, 1e-9, "Dos cierres en el primer Círculo: 0.10 x 2 x 2");

        double antes = economia.reservas;
        Assert.IsTrue(motor.Expandir());

        Assert.AreEqual(1, motor.Circulo);
        Assert.AreEqual(1, cambios);
        Assert.AreEqual(antes - 1000d, economia.reservas, 1e-6);
        Assert.AreEqual(0.20d, motor.TasaDeTributo, 1e-9, "La tasa vuelve a empezar, desde la del Círculo nuevo");
        Assert.AreEqual(10, motor.Parametros.circulos[1].ultimoOrdenDeEdificio);
    }

    [Test]
    public void ExpandirEnElUltimoCirculo_EsConquistaYDaLegado()
    {
        var economia = new EconomiaFalsa { reservas = 1e9d, edificios = 100 };
        var motor = new MotorPartida(economia, Parametros());

        Assert.IsTrue(motor.Expandir());
        motor.Avanzar(800d);
        Assert.IsTrue(motor.EsUltimoCirculo);
        Assert.IsTrue(motor.Expandir());

        Assert.AreEqual(EstadoPartida.Terminada, motor.Estado);
        Assert.AreEqual(CausaFin.Conquista, motor.Causa);
        Assert.AreEqual(2, motor.Resultado.circuloAlcanzado);
        Assert.AreEqual(10 + 8 / 4 + 50, motor.Resultado.legadoObtenido, "Un Círculo conquistado, ocho ciclos y la conquista");
    }

    [Test]
    public void Legado_DependeDeLosHitosNoDeComoAcaba()
    {
        var economia = new EconomiaFalsa { reservas = 1e9d, edificios = 100 };
        var abdica = new MotorPartida(economia, Parametros());
        abdica.Expandir();
        abdica.Avanzar(400d);
        abdica.Abdicar();

        var economiaPobre = new EconomiaFalsa { reservas = 1e9d, edificios = 100, produccion = 1d };
        var quiebra = new MotorPartida(economiaPobre, Parametros());
        quiebra.Expandir();
        quiebra.Avanzar(200d);
        economiaPobre.reservas = 0d;
        quiebra.Avanzar(200d);

        Assert.AreEqual(CausaFin.Bancarrota, quiebra.Causa);
        Assert.AreEqual(abdica.Resultado.legadoObtenido, quiebra.Resultado.legadoObtenido, "Mismo Círculo y mismos ciclos: mismo Legado, quiebre o abdique");
    }

    // ------------------------------------------------------------------ guardado

    [Test]
    public void Guardado_ConservaElEstadoDeLaPartida()
    {
        var economia = new EconomiaFalsa { reservas = 1e6d, produccion = 3d, mantenimiento = 1d, activos = 1e5d, edificios = 50 };
        var motor = new MotorPartida(economia, Parametros());
        motor.Avanzar(130d);
        motor.Expandir();
        motor.PedirPrestamo(777d);
        motor.Avanzar(40d);

        var datos = new DatosPartidaGuardada();
        motor.Capturar(datos);

        var otro = new MotorPartida(new EconomiaFalsa(), Parametros());
        otro.Restaurar(JsonUtility.FromJson<DatosPartidaGuardada>(JsonUtility.ToJson(datos)));

        Assert.AreEqual(motor.Ciclo, otro.Ciclo);
        Assert.AreEqual(motor.Circulo, otro.Circulo);
        Assert.AreEqual(motor.CiclosEnCirculo, otro.CiclosEnCirculo);
        Assert.AreEqual(motor.SegundosEnCiclo, otro.SegundosEnCiclo, 1e-9);
        Assert.AreEqual(motor.SegundosTotales, otro.SegundosTotales, 1e-9);
        Assert.AreEqual(motor.Deuda, otro.Deuda, 1e-9);
        Assert.AreEqual(motor.PicoDeProduccion, otro.PicoDeProduccion, 1e-9);
        Assert.AreEqual(motor.Libro.EnTotal(CategoriaFinanzas.Tributo), otro.Libro.EnTotal(CategoriaFinanzas.Tributo), 1e-9);
        Assert.AreEqual(motor.Libro.EnCicloAnterior(CategoriaFinanzas.Mantenimiento), otro.Libro.EnCicloAnterior(CategoriaFinanzas.Mantenimiento), 1e-9);
        Assert.AreEqual(EstadoPartida.EnCurso, otro.Estado);
    }

    [Test]
    public void Guardado_UnaPartidaTerminadaSigueTerminada()
    {
        var economia = new EconomiaFalsa { reservas = 1e6d, edificios = 50 };
        var motor = new MotorPartida(economia, Parametros());
        motor.Expandir();
        motor.Abdicar();

        var datos = new DatosPartidaGuardada();
        motor.Capturar(datos);

        var otro = new MotorPartida(new EconomiaFalsa(), Parametros());
        otro.Restaurar(datos);

        Assert.AreEqual(EstadoPartida.Terminada, otro.Estado);
        Assert.AreEqual(CausaFin.Abdicacion, otro.Causa);
        Assert.AreEqual(motor.Resultado.legadoObtenido, otro.Resultado.legadoObtenido);
    }

    [Test]
    public void Reiniciar_DejaUnaPartidaLimpia()
    {
        var economia = new EconomiaFalsa { reservas = 1e6d, produccion = 5d, edificios = 50, activos = 1e5d };
        var motor = new MotorPartida(economia, Parametros());
        motor.Avanzar(250d);
        motor.Expandir();
        motor.PedirPrestamo(100d);
        motor.Abdicar();

        motor.Reiniciar();

        Assert.AreEqual(EstadoPartida.EnCurso, motor.Estado);
        Assert.AreEqual(1, motor.Ciclo);
        Assert.AreEqual(0, motor.Circulo);
        Assert.AreEqual(0d, motor.Deuda);
        Assert.AreEqual(0d, motor.PicoDeProduccion);
        Assert.AreEqual(0d, motor.Libro.EnTotal(CategoriaFinanzas.Tributo));
    }

    [Test]
    public void Migracion_DeV4AV5EmpiezaUnaAdministracionNuevaYConservaEstadisticas()
    {
        var datos = DatosGuardadoJuego.CrearPartidaNueva(4);
        datos.economia.agonia = "123456";
        datos.edificios.Add(new DatosEdificioGuardado { idEdificio = 1, cantidad = 50 });
        datos.prestigio.almasTotales = "40";
        datos.logros.Add(3);
        datos.estadisticas.clicsTotales = 999;
        datos.partida = null;
        datos.perfil = null;

        Assert.IsTrue(MigradorGuardado.LlevarAVersionActual(datos, out string error), error);

        Assert.AreEqual(MigradorGuardado.VERSION_ACTUAL, datos.version);
        Assert.AreEqual(0, datos.edificios.Count, "La partida idle no se convierte en una del roguelite");
        Assert.AreEqual(0d, ValorEconomico.DesdeTexto(datos.economia.agonia));
        Assert.AreEqual(0d, ValorEconomico.DesdeTexto(datos.prestigio.almasTotales), "Los bonos permanentes del idle no pasan");
        Assert.AreEqual(0, datos.logros.Count);
        Assert.AreEqual(999, datos.estadisticas.clicsTotales, "Las estadísticas se conservan");
        Assert.IsNotNull(datos.partida);
        Assert.IsNotNull(datos.perfil);
        Assert.AreEqual(1, datos.partida.ciclo);
    }

    // ------------------------------------------------------------------ edificios

    [Test]
    public void Edificio_MantenimientoSuspensionYVenta()
    {
        var datos = ScriptableObject.CreateInstance<DatosEdificio>();
        datos.id = 7;
        datos.nombre = "Prueba";
        datos.ordenProgresion = 1;
        datos.costoBase = 100d;
        datos.produccionBase = 10d;
        datos.multiplicadorCosto = 1.15d;

        var configuracion = ScriptableObject.CreateInstance<ConfiguracionProgreso>();
        configuracion.metasLocales = new[] { 10, 25 };
        configuracion.multiplicadoresCostoLocal = new double[] { 12, 60 };
        var objeto = new GameObject("ProductorDePartida");
        var productor = objeto.AddComponent<Productor>();
        productor.Inicializar(datos, configuracion);

        try
        {
            productor.ComprarEdificios(4);
            Assert.AreEqual(0d, productor.ObtenerMantenimientoPorSegundo(), "Sin reglas de partida no hay mantenimiento (modo clásico)");

            productor.EstablecerReglasDePartida(false, 2d, 0.25d, 1.5d, 0.2d);

            Assert.AreEqual(4 * 10d * 2d, productor.ObtenerProduccionTotal(), 1e-9, "El factor de partida multiplica la producción");
            Assert.AreEqual(4 * 10d * 2d * 0.25d, productor.ObtenerMantenimientoPorSegundo(), 1e-9);

            productor.EstablecerSuspendido(true);
            Assert.AreEqual(0d, productor.ObtenerProduccionTotal(), "Suspendido no produce");
            Assert.AreEqual(4 * 10d * 2d * 0.25d * 0.2d, productor.ObtenerMantenimientoPorSegundo(), 1e-9, "Suspendido paga solo una parte");
            productor.EstablecerSuspendido(false);

            double costoDeLasCuatro = 100d * (System.Math.Pow(1.15d, 4) - 1d) / 0.15d;
            Assert.AreEqual(costoDeLasCuatro * 0.5d, productor.ObtenerValorDeReventa(0.5d), 1e-6);

            double ultima = 100d * System.Math.Pow(1.15d, 3);
            Assert.AreEqual(ultima * 0.5d, productor.VenderEdificios(1, 0.5d), 1e-6, "Se vende primero la última unidad, la más cara");
            Assert.AreEqual(3, productor.CantidadEdificios);
            Assert.AreEqual(0d, productor.VenderEdificios(0, 0.5d));
            productor.VenderEdificios(99, 0.5d);
            Assert.AreEqual(0, productor.CantidadEdificios, "No se puede vender más de lo que hay");

            productor.EstablecerReglasDePartida(true, 2d, 0.25d, 1.5d, 0.2d);
            Assert.AreEqual(Productor.EstadoProgresoEdificio.Oculto, productor.ObtenerEstadoProgreso(1e9d), "Un edificio de un Círculo no alcanzado no aparece");
            Assert.IsFalse(productor.RevisarDesbloqueoPermanente(1e9d));

            DatosEdificioGuardado guardado = productor.CapturarEstado();
            productor.EstablecerSuspendido(true);
            Assert.IsTrue(productor.CapturarEstado().suspendido);
            productor.RestaurarEstado(guardado);
            Assert.IsFalse(productor.Suspendido);
        }
        finally
        {
            Object.DestroyImmediate(objeto);
            Object.DestroyImmediate(datos);
            Object.DestroyImmediate(configuracion);
        }
    }

    [Test]
    public void ConfiguracionPartida_GeneraParametrosCoherentes()
    {
        var configuracion = ScriptableObject.CreateInstance<ConfiguracionPartida>();

        try
        {
            ParametrosPartida parametros = configuracion.CrearParametros();

            Assert.Greater(parametros.circulos.Length, 1);
            Assert.AreEqual(21, parametros.circulos[parametros.circulos.Length - 1].ultimoOrdenDeEdificio, "El último Círculo abre todos los edificios");

            for (int i = 1; i < parametros.circulos.Length; i++)
            {
                Assert.Greater(parametros.circulos[i].ultimoOrdenDeEdificio, parametros.circulos[i - 1].ultimoOrdenDeEdificio);
                Assert.Greater(parametros.circulos[i].costoDeExpansion, parametros.circulos[i - 1].costoDeExpansion);
                Assert.GreaterOrEqual(parametros.circulos[i].edificiosRequeridos, parametros.circulos[i - 1].edificiosRequeridos);
            }
        }
        finally
        {
            Object.DestroyImmediate(configuracion);
        }
    }
}
