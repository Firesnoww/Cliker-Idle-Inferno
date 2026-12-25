using System;
using System.Collections.Generic;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Pruebas EditMode de los sistemas añadidos sobre la base: modificadores,
/// compra múltiple, prestigio, gacha, progreso offline, traducción y la
/// versión 4 del guardado. No necesitan escena: cada prueba construye en
/// memoria solo lo que usa.
/// </summary>
public class PruebasSistemas
{
    private readonly List<UnityEngine.Object> creados = new List<UnityEngine.Object>();

    [TearDown]
    public void Limpiar()
    {
        foreach (UnityEngine.Object objeto in creados)
        {
            if (objeto != null)
            {
                UnityEngine.Object.DestroyImmediate(objeto);
            }
        }

        creados.Clear();
        FormateadorNumeros.NotacionCientifica = false;
        Loc.EstablecerIdioma("es");
    }

    private class FuenteFija : IFuenteModificadores
    {
        public readonly List<Modificador> efectos = new List<Modificador>();

        public void AportarModificadores(SistemaModificadores sistema)
        {
            foreach (Modificador efecto in efectos)
            {
                sistema.Agregar(efecto);
            }
        }
    }

    private Productor CrearProductor(int id = 1, double costoBase = 10d, double produccionBase = 1d)
    {
        var datos = ScriptableObject.CreateInstance<DatosEdificio>();
        datos.id = id;
        datos.nombre = "Prueba";
        datos.costoBase = costoBase;
        datos.produccionBase = produccionBase;
        datos.multiplicadorCosto = 1.15d;

        var configuracion = ScriptableObject.CreateInstance<ConfiguracionProgreso>();
        configuracion.metasLocales = new[] { 10, 25 };
        configuracion.multiplicadoresCostoLocal = new double[] { 12d, 60d };

        var objeto = new GameObject("ProductorDePrueba");
        var productor = objeto.AddComponent<Productor>();
        productor.Inicializar(datos, configuracion);

        creados.Add(datos);
        creados.Add(configuracion);
        creados.Add(objeto);

        return productor;
    }

    // ------------------------------------------------------------------ Modificadores

    [Test]
    public void Modificadores_SinFuentes_ValenUnoYCero()
    {
        var sistema = new SistemaModificadores();

        Assert.AreEqual(1d, sistema.Multiplicador(Estadistica.ProduccionGlobal));
        Assert.AreEqual(1d, sistema.Multiplicador(Estadistica.ProduccionEdificio, 7));
        Assert.AreEqual(0d, sistema.Plano(Estadistica.ClickPlano));
    }

    [Test]
    public void Modificadores_PorcentajesSeSumanYMultiplicadoresSeMultiplican()
    {
        var sistema = new SistemaModificadores();
        var fuente = new FuenteFija();

        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.PorcentajeAditivo, 0.5d));
        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.PorcentajeAditivo, 0.5d));
        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, 2d));
        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, 3d));
        sistema.RegistrarFuente(fuente);

        // (1 + 0.5 + 0.5) x 2 x 3 = 12
        Assert.AreEqual(12d, sistema.Multiplicador(Estadistica.ProduccionGlobal), 1e-9);
    }

    [Test]
    public void Modificadores_PorEdificio_SoloAfectanASuEdificio()
    {
        var sistema = new SistemaModificadores();
        var fuente = new FuenteFija();

        fuente.efectos.Add(new Modificador(Estadistica.ProduccionEdificio, OperacionModificador.Multiplicador, 4d, 3));
        sistema.RegistrarFuente(fuente);

        Assert.AreEqual(4d, sistema.Multiplicador(Estadistica.ProduccionEdificio, 3), 1e-9);
        Assert.AreEqual(1d, sistema.Multiplicador(Estadistica.ProduccionEdificio, 4), 1e-9);
    }

    [Test]
    public void Modificadores_Niveles_RepitenElEfecto()
    {
        var sistema = new SistemaModificadores();
        sistema.RegistrarFuente(new FuenteDeNiveles());

        Assert.AreEqual(1.15d, sistema.Multiplicador(Estadistica.ProduccionGlobal), 1e-9, "+5% con 3 niveles debe dar +15%");
        Assert.AreEqual(8d, sistema.Multiplicador(Estadistica.PoderClick), 1e-9, "x2 con 3 niveles debe dar x8");
        Assert.AreEqual(6d, sistema.Plano(Estadistica.HorasOffline), 1e-9, "+2 con 3 niveles debe dar +6");
    }

    private class FuenteDeNiveles : IFuenteModificadores
    {
        public void AportarModificadores(SistemaModificadores sistema)
        {
            sistema.Agregar(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.PorcentajeAditivo, 0.05d), 3);
            sistema.Agregar(new Modificador(Estadistica.PoderClick, OperacionModificador.Multiplicador, 2d), 3);
            sistema.Agregar(new Modificador(Estadistica.HorasOffline, OperacionModificador.Plano, 2d), 3);
        }
    }

    [Test]
    public void Modificadores_CambioEnUnaFuente_SeReflejaTrasMarcarSucio()
    {
        var sistema = new SistemaModificadores();
        var fuente = new FuenteFija();
        int avisos = 0;

        sistema.RegistrarFuente(fuente);
        sistema.OnCambio += () => avisos++;

        Assert.AreEqual(1d, sistema.Multiplicador(Estadistica.CostoEdificios));

        fuente.efectos.Add(new Modificador(Estadistica.CostoEdificios, OperacionModificador.Multiplicador, 0.9d));
        sistema.MarcarSucio();

        Assert.AreEqual(1, avisos);
        Assert.AreEqual(0.9d, sistema.Multiplicador(Estadistica.CostoEdificios), 1e-9);

        sistema.QuitarFuente(fuente);
        Assert.AreEqual(1d, sistema.Multiplicador(Estadistica.CostoEdificios), 1e-9);
    }

    [Test]
    public void Modificadores_ValoresInvalidos_SeIgnoran()
    {
        var sistema = new SistemaModificadores();
        var fuente = new FuenteFija();

        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, double.NaN));
        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, 0d));
        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.PorcentajeAditivo, double.PositiveInfinity));
        sistema.RegistrarFuente(fuente);

        Assert.AreEqual(1d, sistema.Multiplicador(Estadistica.ProduccionGlobal));
    }

    // ------------------------------------------------------------------ Productor: compra múltiple y bonificaciones

    [Test]
    public void CostoDeVarios_CoincideConSumarUnoAUno()
    {
        Productor productor = CrearProductor();
        double suma = 0d;

        for (int i = 0; i < 25; i++)
        {
            suma += 10d * Math.Pow(1.15d, i);
        }

        // El lote se redondea una vez hacia arriba; la suma exacta no.
        Assert.AreEqual(Math.Ceiling(suma), productor.ObtenerCostoDeVarios(25), 1d);
        Assert.AreEqual(productor.ObtenerCostoActual(), productor.ObtenerCostoDeVarios(1));
    }

    [Test]
    public void MaximoComprable_EsElMayorLoteQueSePuedePagar()
    {
        Productor productor = CrearProductor();
        productor.ComprarEdificios(7);

        foreach (double agonia in new[] { 0d, 5d, 26.6d, 27d, 1000d, 123456d, 9.9e12d })
        {
            int maximo = productor.ObtenerMaximoComprable(agonia);

            if (maximo > 0)
            {
                Assert.LessOrEqual(productor.ObtenerCostoDeVarios(maximo), agonia, "Con " + agonia + " se dijo " + maximo + " pero no alcanza");
            }

            Assert.Greater(productor.ObtenerCostoDeVarios(maximo + 1), agonia, "Con " + agonia + " cabía una unidad más que " + maximo);
        }
    }

    [Test]
    public void Productor_AplicaBonificacionesDeProduccionYDescuento()
    {
        Productor productor = CrearProductor(id: 5, costoBase: 100d, produccionBase: 10d);
        var sistema = new SistemaModificadores();
        var fuente = new FuenteFija();

        fuente.efectos.Add(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, 3d));
        fuente.efectos.Add(new Modificador(Estadistica.ProduccionEdificio, OperacionModificador.Multiplicador, 2d, 5));
        fuente.efectos.Add(new Modificador(Estadistica.CostoEdificios, OperacionModificador.Multiplicador, 0.5d));
        sistema.RegistrarFuente(fuente);

        Assert.AreEqual(10d, productor.ObtenerProduccionPorUnidad(), 1e-9, "Sin sistema de modificadores no hay bonificación");

        productor.EstablecerModificadores(sistema);
        productor.ComprarEdificios(2);

        Assert.AreEqual(60d, productor.ObtenerProduccionPorUnidad(), 1e-9);
        Assert.AreEqual(120d, productor.ObtenerProduccionTotal(), 1e-9);
        Assert.AreEqual(Math.Ceiling(100d * 1.15d * 1.15d * 0.5d), productor.ObtenerCostoActual());
    }

    // ------------------------------------------------------------------ Prestigio

    [Test]
    public void Prestigio_FormulaDeAlmas()
    {
        var configuracion = ScriptableObject.CreateInstance<ConfiguracionPrestigio>();
        creados.Add(configuracion);

        configuracion.agoniaPorPrimeraAlma = 1e8d;
        configuracion.exponente = 0.5d;

        Assert.AreEqual(0d, configuracion.CalcularAlmasAlcanzables(9.9e7d, 1d), "Por debajo del umbral no hay almas");
        Assert.AreEqual(1d, configuracion.CalcularAlmasAlcanzables(1e8d, 1d));
        Assert.AreEqual(10d, configuracion.CalcularAlmasAlcanzables(1e10d, 1d));
        Assert.AreEqual(20d, configuracion.CalcularAlmasAlcanzables(1e10d, 2d), "El multiplicador de ganancia duplica las almas");

        // La inversa devuelve la Agonía que da exactamente esas almas.
        double necesaria = configuracion.CalcularAgoniaParaAlmas(10d, 1d);
        Assert.AreEqual(1e10d, necesaria, 1d);
    }

    [Test]
    public void Prestigio_CostoDeMejoraCreceConElNivel()
    {
        var mejora = new DefinicionMejoraPrestigio { costoBase = 5d, multiplicadorCosto = 6d };

        Assert.AreEqual(5d, mejora.ObtenerCosto(0));
        Assert.AreEqual(30d, mejora.ObtenerCosto(1));
        Assert.AreEqual(180d, mejora.ObtenerCosto(2));
    }

    // ------------------------------------------------------------------ Gacha

    private Gestor_Gacha CrearGacha(out CatalogoGacha catalogo, float[] probabilidades = null)
    {
        catalogo = ScriptableObject.CreateInstance<CatalogoGacha>();
        catalogo.probabilidades = probabilidades ?? new[] { 0.60f, 0.28f, 0.10f, 0.02f };
        catalogo.aspectos = new List<DefinicionAspecto>();

        for (int rareza = 0; rareza < 4; rareza++)
        {
            for (int i = 0; i < 2; i++)
            {
                catalogo.aspectos.Add(new DefinicionAspecto
                {
                    id = rareza * 10 + i,
                    nombre = "A" + rareza + i,
                    rareza = (Rareza)rareza,
                    efectos = new[] { new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.Multiplicador, 2d) }
                });
            }
        }

        var objeto = new GameObject("GachaDePrueba");
        var gacha = objeto.AddComponent<Gestor_Gacha>();
        gacha.InicializarParaPruebas(catalogo);
        gacha.EstablecerSemilla(12345);

        creados.Add(catalogo);
        creados.Add(objeto);

        return gacha;
    }

    [Test]
    public void Gacha_SinObolos_NoTira()
    {
        Gestor_Gacha gacha = CrearGacha(out _);

        Assert.IsFalse(gacha.PuedeTirar(1));
        Assert.AreEqual(0, gacha.Tirar(1).Count);
        Assert.AreEqual(0, gacha.TiradasTotales);
    }

    [Test]
    public void Gacha_Tirar_GastaObolosYEntregaAspectos()
    {
        Gestor_Gacha gacha = CrearGacha(out _);
        gacha.AgregarObolos(5);

        List<ResultadoTirada> resultados = gacha.Tirar(3);

        Assert.AreEqual(3, resultados.Count);
        Assert.AreEqual(3, gacha.TiradasTotales);
        Assert.GreaterOrEqual(gacha.Obolos, 2);
        Assert.Greater(gacha.AspectosDistintos, 0);
    }

    [Test]
    public void Gacha_GarantiaDeEpico_SeCumpleAunConProbabilidadCero()
    {
        // Solo puede salir Común por probabilidad: lo demás tiene que venir de las garantías.
        Gestor_Gacha gacha = CrearGacha(out CatalogoGacha catalogo, new[] { 1f, 0f, 0f, 0f });
        catalogo.garantiaEpico = 10;
        catalogo.garantiaLegendario = 0;
        gacha.AgregarObolos(9);

        foreach (ResultadoTirada resultado in gacha.Tirar(9))
        {
            Assert.AreEqual(Rareza.Comun, resultado.aspecto.rareza);
        }

        gacha.AgregarObolos(1);
        Assert.AreEqual(Rareza.Epico, gacha.Tirar(1)[0].aspecto.rareza, "La décima tirada sin Épico debe ser Épico");
    }

    [Test]
    public void Gacha_GarantiaDeLegendario_SeCumple()
    {
        Gestor_Gacha gacha = CrearGacha(out CatalogoGacha catalogo, new[] { 1f, 0f, 0f, 0f });
        catalogo.garantiaEpico = 0;
        catalogo.garantiaLegendario = 5;
        gacha.AgregarObolos(5);

        List<ResultadoTirada> resultados = gacha.Tirar(5);

        Assert.AreEqual(Rareza.Legendario, resultados[4].aspecto.rareza);
    }

    [Test]
    public void Gacha_TandaDeDiez_GarantizaUnRaroOSuperior()
    {
        Gestor_Gacha gacha = CrearGacha(out CatalogoGacha catalogo, new[] { 1f, 0f, 0f, 0f });
        catalogo.garantiaEpico = 0;
        catalogo.garantiaLegendario = 0;
        gacha.AgregarObolos(10);

        List<ResultadoTirada> resultados = gacha.Tirar(10);

        Assert.AreEqual(10, resultados.Count);
        Assert.IsTrue(resultados.Exists(r => r.aspecto.rareza >= Rareza.Raro));
    }

    [Test]
    public void Gacha_CopiasSubenDeNivelYLasSobrantesDevuelvenObolos()
    {
        // Un único aspecto en el catálogo: todas las tiradas son copias suyas.
        Gestor_Gacha gacha = CrearGacha(out CatalogoGacha catalogo, new[] { 1f, 0f, 0f, 0f });
        catalogo.garantiaEpico = 0;
        catalogo.garantiaLegendario = 0;
        catalogo.aspectos.RemoveRange(1, catalogo.aspectos.Count - 1);
        catalogo.copiasPorNivel = new[] { 1, 2, 4 };
        catalogo.obolosPorCopiaSobrante = 1;

        int id = catalogo.aspectos[0].id;
        gacha.AgregarObolos(4);

        List<ResultadoTirada> resultados = gacha.Tirar(4);

        Assert.IsTrue(resultados[0].esNuevo);
        Assert.AreEqual(1, resultados[0].nivel);
        Assert.IsTrue(resultados[1].subioNivel);
        Assert.AreEqual(2, resultados[1].nivel);
        Assert.IsFalse(resultados[2].subioNivel, "La tercera copia aún no llega al nivel 3");
        Assert.AreEqual(3, resultados[3].nivel);
        Assert.AreEqual(3, gacha.ObtenerNivel(id));
        Assert.AreEqual(0, gacha.Obolos);

        gacha.AgregarObolos(1);
        ResultadoTirada sobrante = gacha.Tirar(1)[0];

        Assert.AreEqual(1, sobrante.obolosDevueltos);
        Assert.AreEqual(1, gacha.Obolos, "La copia sobrante debe devolver el óbolo");
        Assert.AreEqual(4, gacha.ObtenerCopias(id), "Las copias no crecen por encima del nivel máximo");
    }

    [Test]
    public void Gacha_Equipar_RespetaRanurasYPosesion()
    {
        Gestor_Gacha gacha = CrearGacha(out CatalogoGacha catalogo);
        catalogo.ranurasBase = 2;

        Assert.IsFalse(gacha.Equipar(0), "No se puede equipar lo que no se tiene");

        var datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        datos.gacha.aspectos.Add(new DatosAspectoGuardado { id = 0, copias = 1 });
        datos.gacha.aspectos.Add(new DatosAspectoGuardado { id = 1, copias = 1 });
        datos.gacha.aspectos.Add(new DatosAspectoGuardado { id = 10, copias = 1 });
        gacha.RestaurarEstado(datos);

        Assert.IsTrue(gacha.Equipar(0));
        Assert.IsFalse(gacha.Equipar(0), "No se equipa dos veces el mismo");
        Assert.IsTrue(gacha.Equipar(1));
        Assert.IsFalse(gacha.Equipar(10), "No quedan ranuras");
        Assert.IsTrue(gacha.Desequipar(0));
        Assert.IsTrue(gacha.Equipar(10));
    }

    [Test]
    public void Gacha_SoloLosEquipadosDanEfecto_YEscalanConElNivel()
    {
        Gestor_Gacha gacha = CrearGacha(out CatalogoGacha catalogo);
        catalogo.escalaPorNivel = 0.5d;

        var datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        datos.gacha.aspectos.Add(new DatosAspectoGuardado { id = 0, copias = 4 });
        gacha.RestaurarEstado(datos);

        var sistema = new SistemaModificadores();
        sistema.RegistrarFuente(gacha);

        Assert.AreEqual(1d, sistema.Multiplicador(Estadistica.ProduccionGlobal), 1e-9, "Sin equipar no da nada");

        gacha.Equipar(0);
        sistema.MarcarSucio();

        // x2 a nivel 3 (4 copias) con escala 0.5: 1 + (2 - 1) * (1 + 0.5 * 2) = x3
        Assert.AreEqual(3, gacha.ObtenerNivel(0));
        Assert.AreEqual(3d, sistema.Multiplicador(Estadistica.ProduccionGlobal), 1e-9);
    }

    [Test]
    public void Gacha_GuardarYRestaurar_ConservaTodo()
    {
        Gestor_Gacha gacha = CrearGacha(out _);
        gacha.AgregarObolos(30);
        gacha.Tirar(10);

        int primerId = -1;

        for (int id = 0; id < 40 && primerId < 0; id++)
        {
            if (gacha.ObtenerCopias(id) > 0)
            {
                primerId = id;
            }
        }

        Assert.GreaterOrEqual(primerId, 0);
        gacha.Equipar(primerId);

        var datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        gacha.CapturarEstado(datos);

        Gestor_Gacha otro = CrearGacha(out _);
        otro.RestaurarEstado(datos);

        Assert.AreEqual(gacha.Obolos, otro.Obolos);
        Assert.AreEqual(gacha.TiradasTotales, otro.TiradasTotales);
        Assert.AreEqual(gacha.AspectosDistintos, otro.AspectosDistintos);
        Assert.AreEqual(gacha.ObtenerCopias(primerId), otro.ObtenerCopias(primerId));
        Assert.IsTrue(otro.EstaEquipado(primerId));
    }

    // ------------------------------------------------------------------ Progreso offline

    [Test]
    public void Offline_SegundosContables()
    {
        var ahora = new DateTime(2026, 11, 17, 12, 0, 0, DateTimeKind.Utc);

        Assert.AreEqual(0d, Gestor_Offline.CalcularSegundosContables(null, ahora, 3600d), "Partida nueva: nada que contar");
        Assert.AreEqual(600d, Gestor_Offline.CalcularSegundosContables(ahora.AddMinutes(-10), ahora, 3600d));
        Assert.AreEqual(3600d, Gestor_Offline.CalcularSegundosContables(ahora.AddDays(-3), ahora, 3600d), "Se aplica el tope");
        Assert.AreEqual(0d, Gestor_Offline.CalcularSegundosContables(ahora.AddHours(2), ahora, 3600d), "Reloj hacia atrás: no hay tiempo negativo");
        Assert.AreEqual(0d, Gestor_Offline.CalcularSegundosContables(ahora.AddMinutes(-10), ahora, 0d));
    }

    // ------------------------------------------------------------------ Guardado versión 4

    [Test]
    public void MigracionV3AV4_ConservaLaAgoniaComoTotalDeTodasLasVidas()
    {
        var datos = new DatosGuardadoJuego
        {
            version = 3,
            economia = new DatosEconomiaGuardada { agonia = "120", agoniaHistorica = "5000" },
            edificios = new List<DatosEdificioGuardado>(),
            infraestructuras = new List<DatosInfraestructuraGuardado>()
        };

        Assert.IsTrue(MigradorGuardado.LlevarAVersionActual(datos, out string error), error);

        Assert.AreEqual(MigradorGuardado.VERSION_ACTUAL, datos.version);
        // Desde el formato 5 (roguelite) la partida idle antigua no se convierte:
        // se empieza una administración nueva.
        Assert.AreEqual(0d, ValorEconomico.DesdeTexto(datos.economia.agoniaTodasLasVidas));
        Assert.IsNotNull(datos.partida);
        Assert.IsNotNull(datos.perfil);
        Assert.IsNotNull(datos.prestigio);
        Assert.IsNotNull(datos.gacha.aspectos);
        Assert.IsNotNull(datos.logros);
        Assert.IsNotNull(datos.estadisticas);
        Assert.IsNotNull(datos.mejorasCompradas);
    }

    [Test]
    public void ValidadorV4_ReparaIncoherencias()
    {
        var datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);

        datos.gacha.obolos = -5;
        datos.gacha.aspectos.Add(new DatosAspectoGuardado { id = 1, copias = 2 });
        datos.gacha.equipados.Add(1);
        datos.gacha.equipados.Add(99);
        datos.prestigio.almasTotales = "10";
        datos.prestigio.almasDisponibles = "50";
        datos.logros.AddRange(new[] { 3, 3, 4 });

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out List<string> avisos));

        Assert.AreEqual(0, datos.gacha.obolos);
        CollectionAssert.AreEqual(new[] { 1 }, datos.gacha.equipados, "Se desequipa lo que no se posee");
        Assert.AreEqual(10d, ValorEconomico.DesdeTexto(datos.prestigio.almasDisponibles), "No puede haber más almas disponibles que totales");
        CollectionAssert.AreEqual(new[] { 3, 4 }, datos.logros);
        Assert.Greater(avisos.Count, 0);
    }

    [Test]
    public void GuardadoV4_SobreviveAlArchivo()
    {
        string carpeta = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "cliker_pruebas_" + Guid.NewGuid().ToString("N"));

        try
        {
            var almacen = new AlmacenGuardado(carpeta);
            var datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);

            datos.economia.agoniaTodasLasVidas = ValorEconomico.ATexto(1.5e30d);
            datos.prestigio.almasTotales = ValorEconomico.ATexto(1234d);
            datos.prestigio.vecesPrestigio = 7;
            datos.prestigio.mejoras.Add(new DatosNivelGuardado { id = 2, nivel = 3 });
            datos.gacha.obolos = 9;
            datos.gacha.aspectos.Add(new DatosAspectoGuardado { id = 41, copias = 5 });
            datos.gacha.equipados.Add(41);
            datos.logros.Add(21);
            datos.mejorasCompradas.Add(11);
            datos.estadisticas.clicsTotales = 5000000000L;
            datos.estadisticas.segundosJugados = 12345.5d;

            Assert.IsTrue(almacen.Escribir(datos, out string error), error);

            DatosGuardadoJuego leidos = almacen.Leer(out ResultadoLectura resultado, out _);

            Assert.AreEqual(ResultadoLectura.Correcta, resultado);
            Assert.AreEqual(1.5e30d, ValorEconomico.DesdeTexto(leidos.economia.agoniaTodasLasVidas));
            Assert.AreEqual(1234d, ValorEconomico.DesdeTexto(leidos.prestigio.almasTotales));
            Assert.AreEqual(7, leidos.prestigio.vecesPrestigio);
            Assert.AreEqual(3, leidos.prestigio.mejoras[0].nivel);
            Assert.AreEqual(9, leidos.gacha.obolos);
            Assert.AreEqual(5, leidos.gacha.aspectos[0].copias);
            Assert.AreEqual(41, leidos.gacha.equipados[0]);
            Assert.AreEqual(21, leidos.logros[0]);
            Assert.AreEqual(11, leidos.mejorasCompradas[0]);
            Assert.AreEqual(5000000000L, leidos.estadisticas.clicsTotales);
            Assert.AreEqual(12345.5d, leidos.estadisticas.segundosJugados, 1e-6);
        }
        finally
        {
            if (System.IO.Directory.Exists(carpeta))
            {
                System.IO.Directory.Delete(carpeta, true);
            }
        }
    }

    // ------------------------------------------------------------------ Textos

    [Test]
    public void Loc_DevuelveElTextoDelIdiomaActivo()
    {
        Loc.Recargar();

        Loc.EstablecerIdioma("es");
        Assert.AreEqual("Costo: 12", Loc.T("ui.costo", 12));

        Loc.EstablecerIdioma("en");
        Assert.AreEqual("Cost: 12", Loc.T("ui.costo", 12));
    }

    [Test]
    public void Loc_ClaveInexistente_DevuelveLaClaveOLaAlternativa()
    {
        Assert.AreEqual("clave.que.no.existe", Loc.T("clave.que.no.existe"));
        Assert.AreEqual("Respaldo", Loc.TO("clave.que.no.existe", "Respaldo"));
        Assert.IsFalse(Loc.Existe("clave.que.no.existe"));
    }

    [Test]
    public void Descriptor_EscribeBonificacionesYCondiciones()
    {
        Loc.EstablecerIdioma("es");

        Assert.AreEqual("Producción global +10%", DescriptorContenido.Describir(new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.PorcentajeAditivo, 0.10d)));
        Assert.AreEqual("Poder del clic x2", DescriptorContenido.Describir(new Modificador(Estadistica.PoderClick, OperacionModificador.Multiplicador, 2d)));
        Assert.AreEqual("Costo de edificios -5%", DescriptorContenido.Describir(new Modificador(Estadistica.CostoEdificios, OperacionModificador.Multiplicador, 0.95d)));
        Assert.AreEqual("+1 ranura de aspecto", DescriptorContenido.Describir(new Modificador(Estadistica.RanurasAspectos, OperacionModificador.Plano, 1d)));
        Assert.AreEqual("Ten 50 edificios en total", DescriptorContenido.Describir(new Condicion(MetricaJuego.CantidadTotalEdificios, 50d)));
    }

    [Test]
    public void Formateador_TiempoYNotacionCientifica()
    {
        Assert.AreEqual("45s", FormateadorNumeros.FormatearTiempo(45d));
        Assert.AreEqual("3m 20s", FormateadorNumeros.FormatearTiempo(200d));
        Assert.AreEqual("2h 05m", FormateadorNumeros.FormatearTiempo(7500d));
        Assert.AreEqual("3d 4h", FormateadorNumeros.FormatearTiempo(3 * 86400d + 4 * 3600d + 59d));

        Assert.AreEqual("1.50M", FormateadorNumeros.FormatearNumero(1.5e6d, 2));

        FormateadorNumeros.NotacionCientifica = true;
        Assert.AreEqual("1.50e+6", FormateadorNumeros.FormatearNumero(1.5e6d, 2));
        Assert.AreEqual("950", FormateadorNumeros.FormatearNumero(950d, 2), "Los números pequeños no cambian");
    }

    // ------------------------------------------------------------------ Contenido generado

    /// <summary>
    /// Comprueba los catálogos reales del proyecto: IDs sin repetir y un
    /// nombre en textos.txt para cada uno. Detecta el error más fácil de
    /// cometer al añadir contenido (olvidar su texto o repetir un ID).
    /// </summary>
    [Test]
    public void Catalogos_IdsUnicosYConNombre()
    {
        var mejoras = AssetDatabase.LoadAssetAtPath<CatalogoMejoras>("Assets/Cliker/Datos/CatalogoMejoras.asset");
        var logros = AssetDatabase.LoadAssetAtPath<CatalogoLogros>("Assets/Cliker/Datos/CatalogoLogros.asset");
        var gacha = AssetDatabase.LoadAssetAtPath<CatalogoGacha>("Assets/Cliker/Datos/CatalogoGacha.asset");
        var prestigio = AssetDatabase.LoadAssetAtPath<ConfiguracionPrestigio>("Assets/Cliker/Datos/ConfiguracionPrestigio.asset");

        if (mejoras == null || logros == null || gacha == null || prestigio == null)
        {
            Assert.Ignore("Los catálogos todavía no se han generado (menú Cliker > Construir TODO).");
        }

        Loc.Recargar();

        ComprobarIds("mejora", mejoras.mejoras.ConvertAll(m => m.id));
        ComprobarIds("logro", logros.logros.ConvertAll(l => l.id));
        ComprobarIds("aspecto", gacha.aspectos.ConvertAll(a => a.id));
        ComprobarIds("prestigio", prestigio.mejoras.ConvertAll(m => m.id));

        Assert.Greater(mejoras.mejoras.Count, 0);
        Assert.Greater(logros.logros.Count, 0);
        Assert.Greater(gacha.aspectos.Count, 0);
    }

    private static void ComprobarIds(string prefijo, List<int> ids)
    {
        var vistos = new HashSet<int>();

        foreach (int id in ids)
        {
            Assert.IsTrue(vistos.Add(id), "ID repetido en " + prefijo + ": " + id);
            Assert.IsTrue(Loc.Existe(prefijo + "." + id), "Falta el texto '" + prefijo + "." + id + "' en textos.txt");
        }
    }
}
