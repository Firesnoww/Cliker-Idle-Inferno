using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Lo que salió en UNA tirada del gacha.</summary>
public struct ResultadoTirada
{
    public DefinicionAspecto aspecto;

    /// <summary>True si es la primera copia de ese aspecto.</summary>
    public bool esNuevo;

    /// <summary>True si esta copia hizo subir de nivel al aspecto.</summary>
    public bool subioNivel;

    /// <summary>Nivel del aspecto después de la tirada.</summary>
    public int nivel;

    /// <summary>Óbolos devueltos porque el aspecto ya estaba al nivel máximo.</summary>
    public int obolosDevueltos;
}

/// <summary>
/// Gestor_Gacha
///
/// Gacha de ASPECTOS equipables:
/// - Se tira con óbolos (se ganan con logros, almas errantes y al renacer).
/// - Cada tirada da un aspecto al azar según la rareza. Hay garantías: tras
///   un número de tiradas sin Épico o sin Legendario, el siguiente es seguro.
/// - Las copias repetidas suben el nivel del aspecto; al nivel máximo, cada
///   copia sobrante se devuelve en óbolos.
/// - Un aspecto solo da sus efectos mientras está EQUIPADO, y hay un número
///   limitado de ranuras: elegir cuáles llevar es la decisión del jugador.
///
/// Todo el diseño (aspectos, probabilidades, garantías, niveles, ranuras)
/// sale de CatalogoGacha: se puede cambiar sin tocar este código.
///
/// El gacha entero sobrevive a los renacimientos.
/// </summary>
public class Gestor_Gacha : MonoBehaviour, IFuenteModificadores, IGuardable
{
    [Tooltip("Asset con los aspectos, probabilidades y reglas del gacha.")]
    [SerializeField] private CatalogoGacha catalogo;

    [SerializeField] private ContextoJuego contexto;

    private int obolos;
    private int tiradasTotales;
    private int tiradasSinEpico;
    private int tiradasSinLegendario;
    private readonly Dictionary<int, int> copiasPorAspecto = new Dictionary<int, int>();
    private readonly List<int> equipados = new List<int>();

    /// <summary>
    /// Generador de azar. Es un campo sustituible para que las pruebas
    /// puedan fijar una semilla y comprobar resultados exactos.
    /// </summary>
    private System.Random azar = new System.Random();

    /// <summary>Se dispara cuando cambian los óbolos, la colección o lo equipado.</summary>
    public event Action OnCambio;

    /// <summary>Se dispara tras una tanda de tiradas, con todo lo que salió.</summary>
    public event Action<IReadOnlyList<ResultadoTirada>> OnTirada;

    public event Action OnEstadoCambiado;

    public int Obolos => obolos;
    public int TiradasTotales => tiradasTotales;
    public int AspectosDistintos => copiasPorAspecto.Count;
    public CatalogoGacha Catalogo => catalogo;
    public IReadOnlyList<int> Equipados => equipados;

    /// <summary>Ranuras de equipo disponibles: las base más las de mejoras de prestigio.</summary>
    public int RanurasTotales
    {
        get
        {
            int extra = contexto != null && contexto.Economia != null
                ? (int)Math.Round(contexto.Economia.Modificadores.Plano(Estadistica.RanurasAspectos))
                : 0;

            return (catalogo != null ? catalogo.ranurasBase : 0) + Mathf.Max(0, extra);
        }
    }

    private void Start()
    {
        if (catalogo == null || contexto == null || contexto.Economia == null)
        {
            Debug.LogError("Gestor_Gacha: falta asignar el catálogo o el contexto.", this);
            enabled = false;
            return;
        }

        contexto.Economia.Modificadores.RegistrarFuente(this);
    }

    private void OnDestroy()
    {
        if (contexto != null && contexto.Economia != null)
        {
            contexto.Economia.Modificadores.QuitarFuente(this);
        }
    }

    /// <summary>Fija la semilla del azar. Solo para pruebas.</summary>
    public void EstablecerSemilla(int semilla)
    {
        azar = new System.Random(semilla);
    }

    /// <summary>Configura el gestor por código, sin escena. Solo para pruebas.</summary>
    public void InicializarParaPruebas(CatalogoGacha catalogoAsignado)
    {
        catalogo = catalogoAsignado;
    }

    public void AgregarObolos(int cantidad)
    {
        if (cantidad <= 0)
        {
            return;
        }

        obolos += cantidad;
        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();
    }

    public int ObtenerCopias(int idAspecto) => copiasPorAspecto.TryGetValue(idAspecto, out int copias) ? copias : 0;

    public int ObtenerNivel(int idAspecto) => catalogo != null ? catalogo.ObtenerNivel(ObtenerCopias(idAspecto)) : 0;

    public bool EstaEquipado(int idAspecto) => equipados.Contains(idAspecto);

    public bool PuedeTirar(int tiradas) => catalogo != null && tiradas > 0 && obolos >= tiradas * catalogo.costoTirada && catalogo.aspectos.Count > 0;

    /// <summary>
    /// Hace 'tiradas' tiradas seguidas. Devuelve lo que salió, o una lista
    /// vacía si no había óbolos suficientes.
    ///
    /// En tandas de 10 o más se garantiza al menos un Raro o superior.
    /// </summary>
    public List<ResultadoTirada> Tirar(int tiradas)
    {
        var resultados = new List<ResultadoTirada>();

        if (!PuedeTirar(tiradas))
        {
            return resultados;
        }

        obolos -= tiradas * catalogo.costoTirada;

        bool salioRaroOSuperior = false;

        for (int i = 0; i < tiradas; i++)
        {
            Rareza rareza = SortearRareza();

            // Garantía de la tanda: si es la última y todo fue Común, se sube a Raro.
            if (tiradas >= 10 && i == tiradas - 1 && !salioRaroOSuperior && rareza == Rareza.Comun)
            {
                rareza = Rareza.Raro;
            }

            if (rareza >= Rareza.Raro)
            {
                salioRaroOSuperior = true;
            }

            DefinicionAspecto aspecto = SortearAspecto(rareza);

            if (aspecto == null)
            {
                continue;
            }

            tiradasTotales++;
            tiradasSinEpico = aspecto.rareza >= Rareza.Epico ? 0 : tiradasSinEpico + 1;
            tiradasSinLegendario = aspecto.rareza >= Rareza.Legendario ? 0 : tiradasSinLegendario + 1;

            resultados.Add(EntregarCopia(aspecto));
        }

        if (contexto != null && contexto.Economia != null)
        {
            contexto.Economia.Modificadores.MarcarSucio();
        }

        OnTirada?.Invoke(resultados);
        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();

        return resultados;
    }

    private ResultadoTirada EntregarCopia(DefinicionAspecto aspecto)
    {
        int copiasAntes = ObtenerCopias(aspecto.id);
        int nivelAntes = catalogo.ObtenerNivel(copiasAntes);

        var resultado = new ResultadoTirada { aspecto = aspecto, esNuevo = copiasAntes == 0 };

        if (nivelAntes >= catalogo.NivelMaximo)
        {
            // Ya está al máximo: la copia sobrante se devuelve en óbolos.
            resultado.obolosDevueltos = catalogo.obolosPorCopiaSobrante;
            resultado.nivel = nivelAntes;
            obolos += catalogo.obolosPorCopiaSobrante;
            return resultado;
        }

        copiasPorAspecto[aspecto.id] = copiasAntes + 1;

        resultado.nivel = catalogo.ObtenerNivel(copiasAntes + 1);
        resultado.subioNivel = resultado.nivel > nivelAntes && !resultado.esNuevo;

        return resultado;
    }

    private Rareza SortearRareza()
    {
        if (catalogo.garantiaLegendario > 0 && tiradasSinLegendario + 1 >= catalogo.garantiaLegendario)
        {
            return Rareza.Legendario;
        }

        float total = 0f;

        for (int i = 0; i < catalogo.probabilidades.Length && i < 4; i++)
        {
            total += Mathf.Max(0f, catalogo.probabilidades[i]);
        }

        Rareza rareza = Rareza.Comun;

        if (total > 0f)
        {
            double tirada = azar.NextDouble() * total;
            float acumulado = 0f;

            for (int i = 0; i < catalogo.probabilidades.Length && i < 4; i++)
            {
                acumulado += Mathf.Max(0f, catalogo.probabilidades[i]);

                if (tirada < acumulado)
                {
                    rareza = (Rareza)i;
                    break;
                }
            }
        }

        if (catalogo.garantiaEpico > 0 && tiradasSinEpico + 1 >= catalogo.garantiaEpico && rareza < Rareza.Epico)
        {
            rareza = Rareza.Epico;
        }

        return rareza;
    }

    /// <summary>
    /// Elige un aspecto al azar de la rareza pedida. Si el catálogo no tiene
    /// ninguno de esa rareza, baja a la anterior (y como último recurso,
    /// cualquiera), para que una tirada pagada nunca se quede sin premio.
    /// </summary>
    private DefinicionAspecto SortearAspecto(Rareza rareza)
    {
        var candidatos = new List<DefinicionAspecto>();

        for (int r = (int)rareza; r >= 0 && candidatos.Count == 0; r--)
        {
            foreach (DefinicionAspecto aspecto in catalogo.aspectos)
            {
                if (aspecto != null && (int)aspecto.rareza == r)
                {
                    candidatos.Add(aspecto);
                }
            }
        }

        if (candidatos.Count == 0)
        {
            foreach (DefinicionAspecto aspecto in catalogo.aspectos)
            {
                if (aspecto != null)
                {
                    candidatos.Add(aspecto);
                }
            }
        }

        return candidatos.Count > 0 ? candidatos[azar.Next(candidatos.Count)] : null;
    }

    /// <summary>Equipa un aspecto que se posee, si queda una ranura libre.</summary>
    public bool Equipar(int idAspecto)
    {
        if (ObtenerCopias(idAspecto) <= 0 || equipados.Contains(idAspecto) || equipados.Count >= RanurasTotales)
        {
            return false;
        }

        equipados.Add(idAspecto);
        AvisarCambioDeEquipo();
        return true;
    }

    public bool Desequipar(int idAspecto)
    {
        if (!equipados.Remove(idAspecto))
        {
            return false;
        }

        AvisarCambioDeEquipo();
        return true;
    }

    private void AvisarCambioDeEquipo()
    {
        if (contexto != null && contexto.Economia != null)
        {
            contexto.Economia.Modificadores.MarcarSucio();
        }

        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();
    }

    /// <summary>
    /// Efecto de un aspecto a un nivel concreto. Cada nivel extra añade
    /// 'escalaPorNivel' del efecto base: con 0.5, un +10% pasa a +15% en
    /// nivel 2 y a +30% en nivel 5; un x2 pasa a x2.5 y a x4.
    /// </summary>
    public Modificador ObtenerEfectoANivel(Modificador efectoBase, int nivel)
    {
        double factor = 1d + (catalogo != null ? catalogo.escalaPorNivel : 0d) * Mathf.Max(0, nivel - 1);
        Modificador efecto = efectoBase;

        efecto.valor = efectoBase.operacion == OperacionModificador.Multiplicador
            ? 1d + (efectoBase.valor - 1d) * factor
            : efectoBase.valor * factor;

        return efecto;
    }

    public void AportarModificadores(SistemaModificadores sistema)
    {
        if (catalogo == null)
        {
            return;
        }

        foreach (DefinicionAspecto aspecto in catalogo.aspectos)
        {
            if (aspecto == null || aspecto.efectos == null || !equipados.Contains(aspecto.id))
            {
                continue;
            }

            int nivel = ObtenerNivel(aspecto.id);

            if (nivel <= 0)
            {
                continue;
            }

            for (int i = 0; i < aspecto.efectos.Length; i++)
            {
                sistema.Agregar(ObtenerEfectoANivel(aspecto.efectos[i], nivel));
            }
        }
    }

    public void CapturarEstado(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();

        datos.gacha.obolos = obolos;
        datos.gacha.tiradasTotales = tiradasTotales;
        datos.gacha.tiradasSinEpico = tiradasSinEpico;
        datos.gacha.tiradasSinLegendario = tiradasSinLegendario;

        datos.gacha.aspectos.Clear();

        foreach (KeyValuePair<int, int> par in copiasPorAspecto)
        {
            datos.gacha.aspectos.Add(new DatosAspectoGuardado { id = par.Key, copias = par.Value });
        }

        datos.gacha.equipados.Clear();
        datos.gacha.equipados.AddRange(equipados);
    }

    public void RestaurarEstado(DatosGuardadoJuego datos)
    {
        copiasPorAspecto.Clear();
        equipados.Clear();
        obolos = 0;
        tiradasTotales = 0;
        tiradasSinEpico = 0;
        tiradasSinLegendario = 0;

        if (datos == null || datos.gacha == null)
        {
            return;
        }

        obolos = Mathf.Max(0, datos.gacha.obolos);
        tiradasTotales = Mathf.Max(0, datos.gacha.tiradasTotales);
        tiradasSinEpico = Mathf.Max(0, datos.gacha.tiradasSinEpico);
        tiradasSinLegendario = Mathf.Max(0, datos.gacha.tiradasSinLegendario);

        if (datos.gacha.aspectos != null)
        {
            foreach (DatosAspectoGuardado aspecto in datos.gacha.aspectos)
            {
                if (aspecto != null && aspecto.copias > 0)
                {
                    copiasPorAspecto[aspecto.id] = aspecto.copias;
                }
            }
        }

        if (datos.gacha.equipados != null)
        {
            foreach (int id in datos.gacha.equipados)
            {
                if (copiasPorAspecto.ContainsKey(id) && !equipados.Contains(id))
                {
                    equipados.Add(id);
                }
            }
        }
    }
}
