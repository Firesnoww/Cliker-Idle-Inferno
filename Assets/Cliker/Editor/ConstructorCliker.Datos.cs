using System.Collections.Generic;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Parte del constructor que genera los assets de CONTENIDO base: mejoras
/// generales, logros, aspectos del gacha y configuración de prestigio.
///
/// Los números de aquí son solo el punto de partida. Una vez generados los
/// assets, se editan en el Inspector (Assets/Cliker/Datos) y este código ya
/// no vuelve a tocarlos: solo crea los que falten.
///
/// Los nombres visibles NO están aquí: salen de textos.txt con las claves
/// mejora.<id>, logro.<id>, aspecto.<id> y prestigio.<id>.
/// </summary>
public static partial class ConstructorCliker
{
    private const string RUTA_CATALOGO_MEJORAS = CARPETA_DATOS + "/CatalogoMejoras.asset";
    private const string RUTA_CATALOGO_LOGROS = CARPETA_DATOS + "/CatalogoLogros.asset";
    private const string RUTA_CATALOGO_GACHA = CARPETA_DATOS + "/CatalogoGacha.asset";
    private const string RUTA_CONFIG_PRESTIGIO = CARPETA_DATOS + "/ConfiguracionPrestigio.asset";
    private const string RUTA_CONFIG_PARTIDA = CARPETA_DATOS + "/ConfiguracionPartida.asset";

    private const OperacionModificador PCT = OperacionModificador.PorcentajeAditivo;
    private const OperacionModificador MULT = OperacionModificador.Multiplicador;
    private const OperacionModificador PLANO = OperacionModificador.Plano;

    [MenuItem("Cliker/1. Generar datos base (solo los que falten)", priority = 10)]
    public static void GenerarDatos()
    {
        GenerarDatos(false);
    }

    private static void GenerarDatos(bool pisar)
    {
        AsegurarCarpeta(CARPETA_DATOS);

        CrearAsset<CatalogoMejoras>(RUTA_CATALOGO_MEJORAS, pisar, RellenarMejoras);
        CrearAsset<CatalogoLogros>(RUTA_CATALOGO_LOGROS, pisar, RellenarLogros);
        CrearAsset<CatalogoGacha>(RUTA_CATALOGO_GACHA, pisar, RellenarGacha);
        CrearAsset<ConfiguracionPrestigio>(RUTA_CONFIG_PRESTIGIO, pisar, RellenarPrestigio);
        CrearAsset<ConfiguracionPartida>(RUTA_CONFIG_PARTIDA, pisar, configuracion => configuracion.RestablecerCirculosPorDefecto());

        AssetDatabase.SaveAssets();
    }

    private static void CrearAsset<T>(string ruta, bool pisar, System.Action<T> rellenar) where T : ScriptableObject
    {
        T existente = AssetDatabase.LoadAssetAtPath<T>(ruta);

        if (existente != null && !pisar)
        {
            return;
        }

        if (existente != null)
        {
            // Se rellena el mismo asset en lugar de borrarlo y crearlo de
            // nuevo, para no romper las referencias que ya apunten a él.
            rellenar(existente);
            EditorUtility.SetDirty(existente);
            return;
        }

        T nuevo = ScriptableObject.CreateInstance<T>();
        rellenar(nuevo);
        AssetDatabase.CreateAsset(nuevo, ruta);
        Debug.Log("ConstructorCliker: creado " + ruta);
    }

    // ------------------------------------------------------------------ Mejoras generales

    private static void RellenarMejoras(CatalogoMejoras catalogo)
    {
        catalogo.mejoras = new List<DefinicionMejora>();

        void Mejora(int id, double costo, MetricaJuego metrica, double valor, params Modificador[] efectos)
        {
            catalogo.mejoras.Add(new DefinicionMejora
            {
                id = id,
                nombre = "Mejora " + id,
                costo = costo,
                condicion = new Condicion(metrica, valor),
                efectos = efectos
            });
        }

        // Clic: cada una duplica el poder del clic.
        Mejora(1, 100, MetricaJuego.AgoniaHistoricaVida, 50, new Modificador(Estadistica.PoderClick, MULT, 2));
        Mejora(2, 1e3, MetricaJuego.AgoniaHistoricaVida, 500, new Modificador(Estadistica.PoderClick, MULT, 2));
        Mejora(3, 2.5e4, MetricaJuego.AgoniaHistoricaVida, 1e4, new Modificador(Estadistica.PoderClick, MULT, 2));
        Mejora(4, 1e6, MetricaJuego.AgoniaHistoricaVida, 5e5, new Modificador(Estadistica.PoderClick, MULT, 2));
        Mejora(5, 1e8, MetricaJuego.AgoniaHistoricaVida, 5e7, new Modificador(Estadistica.PoderClick, MULT, 2));
        Mejora(6, 1e11, MetricaJuego.AgoniaHistoricaVida, 5e10, new Modificador(Estadistica.PoderClick, MULT, 2));

        // Clic que escala con la producción: mantiene útil el clic en toda la partida.
        Mejora(11, 5e4, MetricaJuego.ProduccionPorSegundo, 100, new Modificador(Estadistica.ClickPorcentajeProduccion, PLANO, 0.01));
        Mejora(12, 5e6, MetricaJuego.ProduccionPorSegundo, 1e4, new Modificador(Estadistica.ClickPorcentajeProduccion, PLANO, 0.01));
        Mejora(13, 5e9, MetricaJuego.ProduccionPorSegundo, 1e7, new Modificador(Estadistica.ClickPorcentajeProduccion, PLANO, 0.01));
        Mejora(14, 5e13, MetricaJuego.ProduccionPorSegundo, 1e11, new Modificador(Estadistica.ClickPorcentajeProduccion, PLANO, 0.02));

        // Producción global: se revelan al acumular edificios.
        Mejora(21, 5e3, MetricaJuego.CantidadTotalEdificios, 25, new Modificador(Estadistica.ProduccionGlobal, MULT, 1.25));
        Mejora(22, 1e5, MetricaJuego.CantidadTotalEdificios, 60, new Modificador(Estadistica.ProduccionGlobal, MULT, 1.25));
        Mejora(23, 5e6, MetricaJuego.CantidadTotalEdificios, 120, new Modificador(Estadistica.ProduccionGlobal, MULT, 1.5));
        Mejora(24, 1e9, MetricaJuego.CantidadTotalEdificios, 200, new Modificador(Estadistica.ProduccionGlobal, MULT, 1.5));
        Mejora(25, 5e11, MetricaJuego.CantidadTotalEdificios, 300, new Modificador(Estadistica.ProduccionGlobal, MULT, 1.5));
        Mejora(26, 1e15, MetricaJuego.CantidadTotalEdificios, 450, new Modificador(Estadistica.ProduccionGlobal, MULT, 2));
        Mejora(27, 1e19, MetricaJuego.CantidadTotalEdificios, 650, new Modificador(Estadistica.ProduccionGlobal, MULT, 2));
        Mejora(28, 1e23, MetricaJuego.CantidadTotalEdificios, 900, new Modificador(Estadistica.ProduccionGlobal, MULT, 2));

        // Descuentos.
        Mejora(31, 2e5, MetricaJuego.CantidadTotalEdificios, 80, new Modificador(Estadistica.CostoEdificios, MULT, 0.95));
        Mejora(32, 1e10, MetricaJuego.CantidadTotalEdificios, 250, new Modificador(Estadistica.CostoEdificios, MULT, 0.95));
        Mejora(33, 1e8, MetricaJuego.MejorasLocales, 10, new Modificador(Estadistica.CostoMejoras, MULT, 0.9));

        // Almas errantes.
        Mejora(41, 1e6, MetricaJuego.EventosClicados, 3, new Modificador(Estadistica.FrecuenciaEventos, PCT, 0.25));
        Mejora(42, 1e9, MetricaJuego.EventosClicados, 15, new Modificador(Estadistica.DuracionEventos, PCT, 0.25));
        Mejora(43, 1e12, MetricaJuego.EventosClicados, 40, new Modificador(Estadistica.RecompensaEventos, PCT, 0.5));
    }

    // ------------------------------------------------------------------ Logros

    private static void RellenarLogros(CatalogoLogros catalogo)
    {
        catalogo.bonoProduccionPorLogro = 0.01d;
        catalogo.obolosPorLogro = 1;
        catalogo.logros = new List<DefinicionLogro>();

        void Serie(int primerId, MetricaJuego metrica, params double[] valores)
        {
            for (int i = 0; i < valores.Length; i++)
            {
                catalogo.logros.Add(new DefinicionLogro
                {
                    id = primerId + i,
                    nombre = "Logro " + (primerId + i),
                    condicion = new Condicion(metrica, valores[i])
                });
            }
        }

        Serie(1, MetricaJuego.AgoniaTodasLasVidas, 100, 1e4, 1e6, 1e9, 1e12, 1e16, 1e20, 1e24);
        Serie(11, MetricaJuego.ProduccionPorSegundo, 10, 1e3, 1e6, 1e9, 1e12);
        Serie(21, MetricaJuego.CantidadTotalEdificios, 1, 50, 150, 400, 800, 1500);
        Serie(31, MetricaJuego.TiposDeEdificio, 5, 12, 21);
        Serie(41, MetricaJuego.ClicsTotales, 100, 1000, 10000, 100000);
        Serie(51, MetricaJuego.EventosClicados, 1, 25, 100);
        Serie(61, MetricaJuego.VecesPrestigio, 1, 5, 20);
        Serie(64, MetricaJuego.AlmasTotales, 100, 10000);
        Serie(71, MetricaJuego.TiradasGacha, 1, 100);
        Serie(73, MetricaJuego.AspectosDistintos, 7, 28);
        Serie(81, MetricaJuego.MejorasLocales, 10);
        Serie(82, MetricaJuego.NivelesInfraestructura, 25);
        Serie(83, MetricaJuego.MejorasLocales, 100);
        Serie(91, MetricaJuego.HorasJugadas, 1, 10, 50);
    }

    // ------------------------------------------------------------------ Gacha

    private static void RellenarGacha(CatalogoGacha catalogo)
    {
        catalogo.costoTirada = 1;
        catalogo.probabilidades = new[] { 0.60f, 0.28f, 0.10f, 0.02f };
        catalogo.garantiaEpico = 10;
        catalogo.garantiaLegendario = 60;
        catalogo.copiasPorNivel = new[] { 1, 2, 4, 8, 16 };
        catalogo.escalaPorNivel = 0.5d;
        catalogo.obolosPorCopiaSobrante = 1;
        catalogo.ranurasBase = 3;
        catalogo.aspectos = new List<DefinicionAspecto>();

        // Cada pecado tiene 4 aspectos (uno por rareza) con el mismo tipo de
        // efecto, cada vez más fuerte. El id es: decena del pecado + rareza.
        void Grupo(int primerId, Pecado pecado, System.Func<int, Modificador[]> efectosPorRareza)
        {
            for (int rareza = 0; rareza < 4; rareza++)
            {
                catalogo.aspectos.Add(new DefinicionAspecto
                {
                    id = primerId + rareza,
                    nombre = "Aspecto " + (primerId + rareza),
                    pecado = pecado,
                    rareza = (Rareza)rareza,
                    efectos = efectosPorRareza(rareza)
                });
            }
        }

        double[] soberbia = { 0.05, 0.10, 0.20, 0.40 };
        double[] avaricia = { 0.98, 0.96, 0.93, 0.88 };
        double[] lujuria = { 0.10, 0.20, 0.35, 0.60 };
        double[] envidia = { 0.10, 0.20, 0.35, 0.60 };
        double[] gula = { 1.10, 1.25, 1.50, 2.00 };
        double[] ira = { 1.5, 2, 3, 5 };
        double[] perezaEficiencia = { 0.05, 0.10, 0.15, 0.25 };
        double[] perezaHoras = { 1, 2, 4, 8 };

        // Soberbia: más almas al renacer.
        Grupo(1, Pecado.Soberbia, r => new[] { new Modificador(Estadistica.GananciaAlmas, PCT, soberbia[r]) });

        // Avaricia: edificios más baratos.
        Grupo(11, Pecado.Avaricia, r => new[] { new Modificador(Estadistica.CostoEdificios, MULT, avaricia[r]) });

        // Lujuria: los efectos de las almas errantes duran más (y el legendario mejora sus botines).
        Grupo(21, Pecado.Lujuria, r => r < 3
            ? new[] { new Modificador(Estadistica.DuracionEventos, PCT, lujuria[r]) }
            : new[] { new Modificador(Estadistica.DuracionEventos, PCT, lujuria[r]), new Modificador(Estadistica.RecompensaEventos, PCT, 0.5) });

        // Envidia: aparecen más almas errantes.
        Grupo(31, Pecado.Envidia, r => new[] { new Modificador(Estadistica.FrecuenciaEventos, PCT, envidia[r]) });

        // Gula: más producción global.
        Grupo(41, Pecado.Gula, r => new[] { new Modificador(Estadistica.ProduccionGlobal, MULT, gula[r]) });

        // Ira: clic más fuerte (y el legendario lo hace escalar con la producción).
        Grupo(51, Pecado.Ira, r => r < 3
            ? new[] { new Modificador(Estadistica.PoderClick, MULT, ira[r]) }
            : new[] { new Modificador(Estadistica.PoderClick, MULT, ira[r]), new Modificador(Estadistica.ClickPorcentajeProduccion, PLANO, 0.01) });

        // Pereza: más producción y más horas con el juego cerrado.
        Grupo(61, Pecado.Pereza, r => new[]
        {
            new Modificador(Estadistica.EficienciaOffline, PLANO, perezaEficiencia[r]),
            new Modificador(Estadistica.HorasOffline, PLANO, perezaHoras[r])
        });
    }

    // ------------------------------------------------------------------ Prestigio

    private static void RellenarPrestigio(ConfiguracionPrestigio configuracion)
    {
        // Valores elegidos con Tools/simular_balance.py.
        configuracion.agoniaPorPrimeraAlma = 1e8d;
        configuracion.exponente = 0.3d;
        configuracion.bonoProduccionPorAlma = 0.02d;
        configuracion.obolosPorRenacer = 5;
        configuracion.mejoras = new List<DefinicionMejoraPrestigio>();

        void Mejora(int id, double costoBase, double multiplicadorCosto, int nivelMaximo, Modificador efecto)
        {
            configuracion.mejoras.Add(new DefinicionMejoraPrestigio
            {
                id = id,
                nombre = "Mejora de prestigio " + id,
                costoBase = costoBase,
                multiplicadorCosto = multiplicadorCosto,
                nivelMaximo = nivelMaximo,
                efecto = efecto
            });
        }

        Mejora(1, 1, 1.6, 20, new Modificador(Estadistica.ProduccionGlobal, MULT, 1.15));
        Mejora(2, 5, 6, 4, new Modificador(Estadistica.RanurasAspectos, PLANO, 1));
        Mejora(3, 2, 1.8, 10, new Modificador(Estadistica.HorasOffline, PLANO, 2));
        Mejora(4, 3, 2, 10, new Modificador(Estadistica.EficienciaOffline, PLANO, 0.05));
        Mejora(5, 3, 2, 10, new Modificador(Estadistica.FrecuenciaEventos, PCT, 0.10));
        Mejora(6, 4, 2.2, 10, new Modificador(Estadistica.CostoEdificios, MULT, 0.98));
        Mejora(7, 1, 1.7, 20, new Modificador(Estadistica.PoderClick, PCT, 0.5));
        Mejora(8, 10, 2, 20, new Modificador(Estadistica.GananciaAlmas, PCT, 0.05));
    }

    private static void AsegurarCarpeta(string ruta)
    {
        if (AssetDatabase.IsValidFolder(ruta))
        {
            return;
        }

        string padre = System.IO.Path.GetDirectoryName(ruta).Replace('\\', '/');
        AsegurarCarpeta(padre);
        AssetDatabase.CreateFolder(padre, System.IO.Path.GetFileName(ruta));
    }
}
