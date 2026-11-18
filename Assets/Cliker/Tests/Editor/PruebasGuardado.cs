using System.Collections.Generic;
using System.IO;
using NUnit.Framework;
using UnityEngine;

/// <summary>
/// PruebasGuardado
///
/// Pruebas EditMode de la capa de persistencia.
///
/// Todas trabajan sobre una CARPETA TEMPORAL propia, creada antes de cada
/// prueba y borrada después. Nunca tocan Application.persistentDataPath, así
/// que ejecutarlas no puede dañar la partida real del desarrollador. Eso es
/// posible porque AlmacenGuardado recibe la carpeta por constructor.
///
/// No se prueba aquí Gestor_Guardado (es un MonoBehaviour y necesita escena):
/// lo que se prueba es toda la lógica que decide qué se escribe, qué se lee,
/// qué se repara y qué se migra, que es donde están los errores caros.
/// </summary>
public class PruebasGuardado
{
    private string carpetaTemporal;
    private AlmacenGuardado almacen;

    [SetUp]
    public void PrepararCarpetaTemporal()
    {
        carpetaTemporal = Path.Combine(Path.GetTempPath(), "ClikerPruebasGuardado_" + Path.GetRandomFileName());
        Directory.CreateDirectory(carpetaTemporal);
        almacen = new AlmacenGuardado(carpetaTemporal);
    }

    [TearDown]
    public void LimpiarCarpetaTemporal()
    {
        if (Directory.Exists(carpetaTemporal))
        {
            Directory.Delete(carpetaTemporal, true);
        }
    }

    /// <summary>Crea unos datos de ejemplo con progreso.</summary>
    private static DatosGuardadoJuego CrearDatosDeEjemplo()
    {
        DatosGuardadoJuego datos = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        datos.economia.agonia = ValorEconomico.ATexto(1250.5d);
        datos.economia.agoniaHistorica = ValorEconomico.ATexto(8430.25d);
        datos.edificios.Add(new DatosEdificioGuardado { idEdificio = 1, cantidad = 12, nivelMejoraProduccion = 1 });
        datos.edificios.Add(new DatosEdificioGuardado { idEdificio = 2, cantidad = 3, nivelMejoraProduccion = 0 });
        return datos;
    }

    // ---------------------------------------------------------------
    // Partida nueva y round-trip
    // ---------------------------------------------------------------

    [Test]
    public void SinArchivo_LaLecturaIndicaQueNoExiste()
    {
        DatosGuardadoJuego datos = almacen.Leer(out ResultadoLectura resultado, out _);

        Assert.IsNull(datos);
        Assert.AreEqual(ResultadoLectura.NoExiste, resultado);
        Assert.IsFalse(almacen.ExisteAlgunGuardado());
    }

    [Test]
    public void GuardarYCargar_DevuelveLosMismosDatos()
    {
        DatosGuardadoJuego original = CrearDatosDeEjemplo();

        Assert.IsTrue(almacen.Escribir(original, out string error), "No se pudo escribir: " + error);

        DatosGuardadoJuego leido = almacen.Leer(out ResultadoLectura resultado, out _);

        Assert.AreEqual(ResultadoLectura.Correcta, resultado);
        Assert.IsNotNull(leido);
        Assert.AreEqual(MigradorGuardado.VERSION_ACTUAL, leido.version);
        Assert.AreEqual(2, leido.edificios.Count);
        Assert.AreEqual(12, leido.BuscarEdificio(1).cantidad);
        Assert.AreEqual(1, leido.BuscarEdificio(1).nivelMejoraProduccion);
        Assert.AreEqual(3, leido.BuscarEdificio(2).cantidad);
    }

    // ---------------------------------------------------------------
    // Precisión de los valores económicos
    // ---------------------------------------------------------------

    [Test]
    public void ValoresEconomicos_SobrevivenElRoundTripSinPerderPrecision()
    {
        // Cubre el rango real del juego: desde decimales pequeños hasta el
        // costo del último edificio, más los extremos del tipo double.
        double[] valores =
        {
            0d,
            1d,
            0.1d,
            1d / 3d,
            1500.75d,
            2.4e23d,
            1e100d,
            double.MaxValue
        };

        foreach (double valor in valores)
        {
            string texto = ValorEconomico.ATexto(valor);
            double recuperado = ValorEconomico.DesdeTexto(texto);

            Assert.AreEqual(valor, recuperado, "Se perdió precisión con el valor " + valor);
        }
    }

    [Test]
    public void ValoresEconomicos_GrandesSobrevivenAlArchivo()
    {
        DatosGuardadoJuego original = DatosGuardadoJuego.CrearPartidaNueva(MigradorGuardado.VERSION_ACTUAL);
        original.economia.agonia = ValorEconomico.ATexto(2.4e23d);
        original.economia.agoniaHistorica = ValorEconomico.ATexto(9.87654321e30d);

        Assert.IsTrue(almacen.Escribir(original, out _));

        DatosGuardadoJuego leido = almacen.Leer(out _, out _);

        Assert.AreEqual(2.4e23d, ValorEconomico.DesdeTexto(leido.economia.agonia));
        Assert.AreEqual(9.87654321e30d, ValorEconomico.DesdeTexto(leido.economia.agoniaHistorica));
    }

    [Test]
    public void ValoresNoFinitos_NoLleganAlArchivo()
    {
        Assert.AreEqual("0", ValorEconomico.ATexto(double.NaN));
        Assert.AreEqual("0", ValorEconomico.ATexto(double.PositiveInfinity));
        Assert.AreEqual("0", ValorEconomico.ATexto(double.NegativeInfinity));

        Assert.IsFalse(ValorEconomico.EsTextoValido("NaN"));
        Assert.IsFalse(ValorEconomico.EsTextoValido("Infinity"));
        Assert.IsFalse(ValorEconomico.EsTextoValido("-5"));
        Assert.IsFalse(ValorEconomico.EsTextoValido(""));
        Assert.IsFalse(ValorEconomico.EsTextoValido(null));
    }

    [Test]
    public void ValoresEconomicos_SeLeenIgualConSeparadorDeMiles()
    {
        // El formato de guardado siempre usa punto decimal. Esta prueba
        // protege contra que alguien reintroduzca una cultura local.
        Assert.AreEqual(1234.5d, ValorEconomico.DesdeTexto("1234.5"));
    }

    // ---------------------------------------------------------------
    // Integridad: respaldo y corrupción
    // ---------------------------------------------------------------

    [Test]
    public void SegundoGuardado_GeneraRespaldoDelAnterior()
    {
        DatosGuardadoJuego primero = CrearDatosDeEjemplo();
        Assert.IsTrue(almacen.Escribir(primero, out _));
        Assert.IsFalse(File.Exists(almacen.RutaRespaldo), "No debería existir respaldo tras el primer guardado.");

        DatosGuardadoJuego segundo = CrearDatosDeEjemplo();
        segundo.economia.agonia = ValorEconomico.ATexto(9999d);
        Assert.IsTrue(almacen.Escribir(segundo, out _));

        Assert.IsTrue(File.Exists(almacen.RutaRespaldo), "El segundo guardado debe dejar respaldo del primero.");
    }

    [Test]
    public void ArchivoPrincipalCorrupto_SeRecuperaDesdeElRespaldo()
    {
        // Dos guardados para que exista respaldo.
        Assert.IsTrue(almacen.Escribir(CrearDatosDeEjemplo(), out _));

        DatosGuardadoJuego segundo = CrearDatosDeEjemplo();
        segundo.economia.agonia = ValorEconomico.ATexto(777d);
        Assert.IsTrue(almacen.Escribir(segundo, out _));

        // Se rompe el principal a propósito.
        File.WriteAllText(almacen.RutaPrincipal, "{ esto no es json valido");

        DatosGuardadoJuego leido = almacen.Leer(out ResultadoLectura resultado, out string aviso);

        Assert.AreEqual(ResultadoLectura.RecuperadaDeRespaldo, resultado);
        Assert.IsNotNull(leido);
        Assert.IsNotNull(aviso);
        Assert.IsTrue(File.Exists(almacen.RutaCorrupto), "El archivo ilegible debe conservarse para poder revisarlo.");
    }

    [Test]
    public void PrincipalYRespaldoCorruptos_SeInformaSinLanzarExcepcion()
    {
        Assert.IsTrue(almacen.Escribir(CrearDatosDeEjemplo(), out _));
        Assert.IsTrue(almacen.Escribir(CrearDatosDeEjemplo(), out _));

        File.WriteAllText(almacen.RutaPrincipal, "roto");
        File.WriteAllText(almacen.RutaRespaldo, "tambien roto");

        DatosGuardadoJuego leido = almacen.Leer(out ResultadoLectura resultado, out _);

        Assert.AreEqual(ResultadoLectura.Corrupta, resultado);
        Assert.IsNull(leido);
    }

    [Test]
    public void ArchivoSinVersion_SeConsideraInvalido()
    {
        File.WriteAllText(almacen.RutaPrincipal, "{\"economia\":{\"agonia\":\"5\"}}");

        DatosGuardadoJuego leido = almacen.Leer(out ResultadoLectura resultado, out _);

        Assert.AreEqual(ResultadoLectura.Corrupta, resultado);
        Assert.IsNull(leido);
    }

    [Test]
    public void EscrituraCorrecta_NoDejaArchivoTemporal()
    {
        Assert.IsTrue(almacen.Escribir(CrearDatosDeEjemplo(), out _));
        Assert.IsFalse(File.Exists(almacen.RutaTemporal));
    }

    [Test]
    public void BorrarTodo_EliminaLosArchivosDeGuardado()
    {
        Assert.IsTrue(almacen.Escribir(CrearDatosDeEjemplo(), out _));
        Assert.IsTrue(almacen.Escribir(CrearDatosDeEjemplo(), out _));

        Assert.IsTrue(almacen.BorrarTodo(out _));

        Assert.IsFalse(File.Exists(almacen.RutaPrincipal));
        Assert.IsFalse(File.Exists(almacen.RutaRespaldo));
        Assert.IsFalse(almacen.ExisteAlgunGuardado());
    }

    // ---------------------------------------------------------------
    // Validación y reparación
    // ---------------------------------------------------------------

    [Test]
    public void ValidarNulo_DevuelveFalse()
    {
        Assert.IsFalse(ValidadorGuardado.Validar(null, 15, out List<string> avisos));
        Assert.IsNotEmpty(avisos);
    }

    [Test]
    public void SeccionesFaltantes_SeInicializanSinRomper()
    {
        var datos = new DatosGuardadoJuego { version = MigradorGuardado.VERSION_ACTUAL };

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out List<string> avisos));

        Assert.IsNotNull(datos.economia);
        Assert.IsNotNull(datos.edificios);
        Assert.IsNotEmpty(avisos, "Reparar en silencio esconde el problema: debe avisar.");
    }

    [Test]
    public void CantidadNegativa_SeCorrigeACero()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        datos.edificios[0].cantidad = -50;

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out List<string> avisos));

        Assert.AreEqual(0, datos.BuscarEdificio(1).cantidad);
        Assert.IsNotEmpty(avisos);
    }

    [Test]
    public void NivelDeMejoraFueraDeRango_SeRecortaAlMaximo()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        datos.edificios[0].nivelMejoraProduccion = 999;

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out _));

        Assert.AreEqual(15, datos.BuscarEdificio(1).nivelMejoraProduccion);
    }

    [Test]
    public void AgoniaInvalida_SeCorrigeACero()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        datos.economia.agonia = "no soy un numero";

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out _));

        Assert.AreEqual(0d, ValorEconomico.DesdeTexto(datos.economia.agonia));
    }

    [Test]
    public void AgoniaHistoricaMenorQueLaDisponible_SeAjusta()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        datos.economia.agonia = ValorEconomico.ATexto(500d);
        datos.economia.agoniaHistorica = ValorEconomico.ATexto(100d);

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out List<string> avisos));

        Assert.AreEqual(500d, ValorEconomico.DesdeTexto(datos.economia.agoniaHistorica));
        Assert.IsNotEmpty(avisos);
    }

    [Test]
    public void EdificiosDuplicados_SeConservaElPrimero()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        datos.edificios.Add(new DatosEdificioGuardado { idEdificio = 1, cantidad = 999, nivelMejoraProduccion = 9 });

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out List<string> avisos));

        Assert.AreEqual(2, datos.edificios.Count);
        Assert.AreEqual(12, datos.BuscarEdificio(1).cantidad, "Debe conservarse la primera entrada, no la duplicada.");
        Assert.IsNotEmpty(avisos);
    }

    [Test]
    public void EntradaNulaEnLaLista_SeElimina()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        datos.edificios.Add(null);

        Assert.IsTrue(ValidadorGuardado.Validar(datos, 15, out _));

        Assert.AreEqual(2, datos.edificios.Count);
    }

    [Test]
    public void EdificioNuevoAusenteDelGuardado_SeConsultaComoNulo()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();

        // El edificio 22 todavía no existía cuando se guardó la partida.
        Assert.IsNull(datos.BuscarEdificio(22), "Un edificio ausente debe dar null para empezar en cero.");
    }

    // ---------------------------------------------------------------
    // Versionado
    // ---------------------------------------------------------------

    [Test]
    public void VersionActual_NoNecesitaMigracion()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();

        Assert.IsTrue(MigradorGuardado.LlevarAVersionActual(datos, out string error), error);
        Assert.AreEqual(MigradorGuardado.VERSION_ACTUAL, datos.version);
    }

    [Test]
    public void VersionFutura_SeRechazaParaNoDestruirProgreso()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        datos.version = MigradorGuardado.VERSION_ACTUAL + 5;

        Assert.IsFalse(MigradorGuardado.LlevarAVersionActual(datos, out string error),
            "Un guardado de una versión más nueva no debe cargarse ni sobrescribirse.");
        Assert.IsNotNull(error);
    }

    // ---------------------------------------------------------------
    // Estructura del archivo
    // ---------------------------------------------------------------

    [Test]
    public void ArchivoGuardado_EsJsonLegibleConLosCamposEsperados()
    {
        Assert.IsTrue(almacen.Escribir(CrearDatosDeEjemplo(), out _));

        string contenido = File.ReadAllText(almacen.RutaPrincipal);

        Assert.IsTrue(contenido.Contains("\"version\""));
        Assert.IsTrue(contenido.Contains("\"fechaGuardadoUtc\""));
        Assert.IsTrue(contenido.Contains("\"economia\""));
        Assert.IsTrue(contenido.Contains("\"edificios\""));
        Assert.IsTrue(contenido.Contains("\"idEdificio\""));
    }

    [Test]
    public void FechaDeGuardado_SeGuardaYSeVuelveALeerIgual()
    {
        DatosGuardadoJuego datos = CrearDatosDeEjemplo();
        string fecha = System.DateTime.UtcNow.ToString("o", System.Globalization.CultureInfo.InvariantCulture);
        datos.fechaGuardadoUtc = fecha;

        Assert.IsTrue(almacen.Escribir(datos, out _));
        DatosGuardadoJuego leido = almacen.Leer(out _, out _);

        Assert.AreEqual(fecha, leido.fechaGuardadoUtc);
    }
}
