using NUnit.Framework;
using UnityEngine;

/// <summary>
/// PruebasProgresoEdificios
///
/// Pruebas EditMode de la fórmula de progreso/aparición/desbloqueo de
/// Productor. Cubren exactamente las tablas numéricas de la corrección:
/// requisito 5.000, requisito 25.000, requisito 0, el descenso de progreso
/// antes del desbloqueo, y la permanencia después de desbloquear.
///
/// Cada prueba crea su propio Productor sobre un GameObject temporal y sus
/// propios ScriptableObject de datos, y los destruye en TearDown. No tocan
/// la escena real ni ningún archivo de guardado.
/// </summary>
public class PruebasProgresoEdificios
{
    private GameObject gameObjectProductor;
    private Productor productor;
    private DatosEdificio datosEdificio;
    private ConfiguracionProgreso configuracion;

    [SetUp]
    public void Preparar()
    {
        datosEdificio = ScriptableObject.CreateInstance<DatosEdificio>();
        datosEdificio.id = 999;
        datosEdificio.nombre = "EdificioDePrueba";
        datosEdificio.ordenProgresion = 1;
        datosEdificio.costoBase = 5000d;
        datosEdificio.produccionBase = 1d;
        datosEdificio.multiplicadorCosto = 1.15d;

        configuracion = ScriptableObject.CreateInstance<ConfiguracionProgreso>();
        configuracion.metasLocales = new[] { 10, 25, 50, 100, 150, 200, 250, 300, 350, 400, 450, 500, 550, 600, 650 };
        configuracion.multiplicadoresCostoLocal = new double[] { 12, 60, 300, 1500, 7500, 37500, 187500, 937500, 4687500, 23437500, 117187500, 585937500, 2929687500, 14648437500, 73242187500 };
        configuracion.porcentajeAparicionProximo = 0.8f;

        gameObjectProductor = new GameObject("ProductorDePrueba");
        productor = gameObjectProductor.AddComponent<Productor>();
        productor.Inicializar(datosEdificio, configuracion);
    }

    [TearDown]
    public void Limpiar()
    {
        Object.DestroyImmediate(gameObjectProductor);
        Object.DestroyImmediate(datosEdificio);
        Object.DestroyImmediate(configuracion);
    }

    // ---------------------------------------------------------------
    // Tabla: requisito 5.000, umbral 80%
    // ---------------------------------------------------------------

    [TestCase(0d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(1d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(500d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(2500d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(3999d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(4000d, Productor.EstadoProgresoEdificio.Proximo)]
    [TestCase(4999d, Productor.EstadoProgresoEdificio.Proximo)]
    [TestCase(5000d, Productor.EstadoProgresoEdificio.Desbloqueado)]
    [TestCase(6000d, Productor.EstadoProgresoEdificio.Desbloqueado)]
    public void Requisito5000_EstadoSegunAgoniaActual(double agoniaActual, Productor.EstadoProgresoEdificio esperado)
    {
        // Requisito 5000 ya viene configurado en Preparar().
        Assert.AreEqual(esperado, productor.ObtenerEstadoProgreso(agoniaActual));
    }

    [Test]
    public void Requisito5000_PorcentajesExactos()
    {
        Assert.AreEqual(0d, productor.ObtenerProgresoNormalizado(0d) * 100d, 0.0001, "0 de Agonía");
        Assert.AreEqual(0.02d, productor.ObtenerProgresoNormalizado(1d) * 100d, 0.001, "1 de Agonía");
        Assert.AreEqual(10d, productor.ObtenerProgresoNormalizado(500d) * 100d, 0.0001, "500 de Agonía");
        Assert.AreEqual(50d, productor.ObtenerProgresoNormalizado(2500d) * 100d, 0.0001, "2500 de Agonía");
        Assert.AreEqual(79.98d, productor.ObtenerProgresoNormalizado(3999d) * 100d, 0.001, "3999 de Agonía");
        Assert.AreEqual(80d, productor.ObtenerProgresoNormalizado(4000d) * 100d, 0.0001, "4000 de Agonía");
        Assert.AreEqual(99.98d, productor.ObtenerProgresoNormalizado(4999d) * 100d, 0.001, "4999 de Agonía");
        Assert.AreEqual(100d, productor.ObtenerProgresoNormalizado(5000d) * 100d, 0.0001, "5000 de Agonía");
    }

    // ---------------------------------------------------------------
    // Tabla: requisito 25.000, umbral 80%
    // ---------------------------------------------------------------

    [TestCase(1d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(5000d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(19999d, Productor.EstadoProgresoEdificio.Oculto)]
    [TestCase(20000d, Productor.EstadoProgresoEdificio.Proximo)]
    [TestCase(24999d, Productor.EstadoProgresoEdificio.Proximo)]
    [TestCase(25000d, Productor.EstadoProgresoEdificio.Desbloqueado)]
    public void Requisito25000_EstadoSegunAgoniaActual(double agoniaActual, Productor.EstadoProgresoEdificio esperado)
    {
        datosEdificio.costoBase = 25000d;

        Assert.AreEqual(esperado, productor.ObtenerEstadoProgreso(agoniaActual));
    }

    [Test]
    public void Requisito25000_PorcentajesExactos()
    {
        datosEdificio.costoBase = 25000d;

        Assert.AreEqual(0.004d, productor.ObtenerProgresoNormalizado(1d) * 100d, 0.001);
        Assert.AreEqual(20d, productor.ObtenerProgresoNormalizado(5000d) * 100d, 0.0001);
        Assert.AreEqual(79.996d, productor.ObtenerProgresoNormalizado(19999d) * 100d, 0.001);
        Assert.AreEqual(80d, productor.ObtenerProgresoNormalizado(20000d) * 100d, 0.0001);
        Assert.AreEqual(99.996d, productor.ObtenerProgresoNormalizado(24999d) * 100d, 0.001);
        Assert.AreEqual(100d, productor.ObtenerProgresoNormalizado(25000d) * 100d, 0.0001);
    }

    // ---------------------------------------------------------------
    // Requisito 0: siempre desbloqueado, sin dividir entre cero
    // ---------------------------------------------------------------

    [Test]
    public void Requisito0_SiempreDesbloqueadoSinDividirEntreCero()
    {
        datosEdificio.costoBase = 0d;

        Assert.AreEqual(Productor.EstadoProgresoEdificio.Desbloqueado, productor.ObtenerEstadoProgreso(0d));
        Assert.AreEqual(1d, productor.ObtenerProgresoNormalizado(0d));
        Assert.IsFalse(double.IsNaN(productor.ObtenerProgresoNormalizado(0d)));
        Assert.IsFalse(double.IsInfinity(productor.ObtenerProgresoNormalizado(0d)));
    }

    [Test]
    public void Requisito0_QuedaDesbloqueadoPermanenteAlRestaurar()
    {
        datosEdificio.costoBase = 0d;

        productor.RestaurarEstado(null);

        Assert.IsTrue(productor.Desbloqueado);
    }

    // ---------------------------------------------------------------
    // El progreso no se sale de [0, 1]
    // ---------------------------------------------------------------

    [Test]
    public void ProgresoNormalizado_NuncaSuperaUno()
    {
        Assert.AreEqual(1d, productor.ObtenerProgresoNormalizado(999999d));
    }

    [Test]
    public void ProgresoNormalizado_NuncaEsNegativo()
    {
        Assert.AreEqual(0d, productor.ObtenerProgresoNormalizado(-100d));
    }

    // ---------------------------------------------------------------
    // Descenso de progreso ANTES del desbloqueo (Prueba 15 del encargo)
    // ---------------------------------------------------------------

    [Test]
    public void AntesDeDesbloquear_ElProgresoBajaSiSeGastaAgonia()
    {
        // 4.500 de 5.000 -> Proximo al 90%.
        productor.RevisarDesbloqueoPermanente(4500d);
        Assert.AreEqual(Productor.EstadoProgresoEdificio.Proximo, productor.ObtenerEstadoProgreso(4500d));
        Assert.AreEqual(90d, productor.ObtenerProgresoNormalizado(4500d) * 100d, 0.0001);

        // Gasta 1.000: queda en 3.500 -> 70%, todavía no se había desbloqueado.
        productor.RevisarDesbloqueoPermanente(3500d);
        Assert.AreEqual(Productor.EstadoProgresoEdificio.Oculto, productor.ObtenerEstadoProgreso(3500d));
        Assert.AreEqual(70d, productor.ObtenerProgresoNormalizado(3500d) * 100d, 0.0001);
        Assert.IsFalse(productor.Desbloqueado);
    }

    // ---------------------------------------------------------------
    // Permanencia DESPUÉS del desbloqueo (Prueba 15 del encargo)
    // ---------------------------------------------------------------

    [Test]
    public void DespuesDeDesbloquear_PermaneceAunqueSeGasteToda()
    {
        // Alcanza el requisito exacto: queda desbloqueado para siempre.
        bool seDesbloqueoAhora = productor.RevisarDesbloqueoPermanente(5000d);
        Assert.IsTrue(seDesbloqueoAhora);
        Assert.IsTrue(productor.Desbloqueado);
        Assert.AreEqual(Productor.EstadoProgresoEdificio.Desbloqueado, productor.ObtenerEstadoProgreso(5000d));

        // Gasta 4.500, queda con 500. Debe seguir desbloqueado.
        productor.RevisarDesbloqueoPermanente(500d);
        Assert.AreEqual(Productor.EstadoProgresoEdificio.Desbloqueado, productor.ObtenerEstadoProgreso(500d));
        Assert.AreEqual(1d, productor.ObtenerProgresoNormalizado(500d), "El progreso de algo ya obtenido es siempre completo.");
    }

    [Test]
    public void RevisarDesbloqueoPermanente_NoHaceNadaSiYaEstabaDesbloqueado()
    {
        productor.RevisarDesbloqueoPermanente(5000d);

        bool segundaLlamada = productor.RevisarDesbloqueoPermanente(999999d);

        Assert.IsFalse(segundaLlamada, "No debe reportar un nuevo desbloqueo si ya estaba desbloqueado.");
    }

    // ---------------------------------------------------------------
    // Captura y restauración (round-trip con el guardado)
    // ---------------------------------------------------------------

    [Test]
    public void CapturarYRestaurarEstado_ConservaElDesbloqueoPermanente()
    {
        productor.RevisarDesbloqueoPermanente(5000d);

        DatosEdificioGuardado capturado = productor.CapturarEstado();

        Assert.IsTrue(capturado.desbloqueado);

        // Simula recargar la partida: un Productor nuevo restaurado desde
        // ese mismo estado capturado, con la Agonía actual ya baja de nuevo.
        var otroGameObject = new GameObject("OtroProductor");
        var otroProductor = otroGameObject.AddComponent<Productor>();
        otroProductor.Inicializar(datosEdificio, configuracion);
        otroProductor.RestaurarEstado(capturado);

        Assert.IsTrue(otroProductor.Desbloqueado);
        Assert.AreEqual(Productor.EstadoProgresoEdificio.Desbloqueado, otroProductor.ObtenerEstadoProgreso(0d),
            "Debe seguir desbloqueado aunque la Agonía actual cargada sea 0.");

        Object.DestroyImmediate(otroGameObject);
    }

    [Test]
    public void RestaurarEstado_ConCantidadPositivaYSinFlag_SeAutocorrigeADesbloqueado()
    {
        // Simula una entrada de guardado inconsistente (o migrada de la v1):
        // tiene unidades compradas pero el campo 'desbloqueado' llega en false.
        var estadoInconsistente = new DatosEdificioGuardado
        {
            idEdificio = 999,
            cantidad = 12,
            nivelMejoraProduccion = 0,
            desbloqueado = false
        };

        productor.RestaurarEstado(estadoInconsistente);

        Assert.IsTrue(productor.Desbloqueado, "Poseer unidades debe implicar estar desbloqueado, sin importar el flag guardado.");
    }

    [Test]
    public void RestaurarEstado_ConNivelDeMejoraPositivoYSinFlag_SeAutocorrigeADesbloqueado()
    {
        var estadoInconsistente = new DatosEdificioGuardado
        {
            idEdificio = 999,
            cantidad = 0,
            nivelMejoraProduccion = 2,
            desbloqueado = false
        };

        productor.RestaurarEstado(estadoInconsistente);

        Assert.IsTrue(productor.Desbloqueado);
    }

    [Test]
    public void RestaurarEstado_Nulo_EmpiezaOcultoYNoDesbloqueado()
    {
        productor.RestaurarEstado(null);

        Assert.IsFalse(productor.Desbloqueado);
        Assert.AreEqual(Productor.EstadoProgresoEdificio.Oculto, productor.ObtenerEstadoProgreso(0d));
    }

    // ---------------------------------------------------------------
    // Reinicio de depuración
    // ---------------------------------------------------------------

    [Test]
    public void ReiniciarDatos_LimpiaElDesbloqueoPermanente()
    {
        productor.RevisarDesbloqueoPermanente(5000d);
        Assert.IsTrue(productor.Desbloqueado);

        productor.ReiniciarDatos();

        Assert.IsFalse(productor.Desbloqueado);
        Assert.AreEqual(Productor.EstadoProgresoEdificio.Oculto, productor.ObtenerEstadoProgreso(0d));
    }

    [Test]
    public void ReiniciarDatos_ConRequisitoCero_QuedaDesbloqueadoDeNuevo()
    {
        datosEdificio.costoBase = 0d;
        productor.RevisarDesbloqueoPermanente(0d);

        productor.ReiniciarDatos();

        Assert.IsTrue(productor.Desbloqueado, "Un edificio sin requisito debe seguir desbloqueado tras un reinicio.");
    }

    // ---------------------------------------------------------------
    // Migración del JSON: versión 1 sin el campo 'desbloqueado'
    // ---------------------------------------------------------------

    [Test]
    public void MigracionV1AV2_EdificioComprado_QuedaDesbloqueado()
    {
        var datosV1 = new DatosGuardadoJuego
        {
            version = 1,
            economia = new DatosEconomiaGuardada { agonia = "500", agoniaHistorica = "9000" },
            edificios = new System.Collections.Generic.List<DatosEdificioGuardado>
            {
                new DatosEdificioGuardado { idEdificio = 1, cantidad = 12, nivelMejoraProduccion = 1 },
                new DatosEdificioGuardado { idEdificio = 2, cantidad = 0, nivelMejoraProduccion = 0 }
            }
        };

        bool exito = MigradorGuardado.LlevarAVersionActual(datosV1, out string error);

        Assert.IsTrue(exito, error);
        Assert.AreEqual(MigradorGuardado.VERSION_ACTUAL, datosV1.version);
        Assert.IsTrue(datosV1.BuscarEdificio(1).desbloqueado, "Un edificio con unidades debe migrar como desbloqueado.");
        Assert.IsFalse(datosV1.BuscarEdificio(2).desbloqueado, "Un edificio sin nada comprado no debe migrar como desbloqueado.");

        // Los demás datos no deben alterarse por la migración.
        Assert.AreEqual("500", datosV1.economia.agonia);
        Assert.AreEqual("9000", datosV1.economia.agoniaHistorica);
        Assert.AreEqual(12, datosV1.BuscarEdificio(1).cantidad);
        Assert.AreEqual(1, datosV1.BuscarEdificio(1).nivelMejoraProduccion);
    }

    [Test]
    public void VersionActual_NoSeToca()
    {
        var datosV2 = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        datosV2.edificios.Add(new DatosEdificioGuardado { idEdificio = 1, cantidad = 5, desbloqueado = true });

        bool exito = MigradorGuardado.LlevarAVersionActual(datosV2, out string error);

        Assert.IsTrue(exito, error);
        Assert.IsTrue(datosV2.BuscarEdificio(1).desbloqueado);
    }
}
