using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestor_Mejoras
///
/// Gestiona las mejoras GENERALES (las de CatalogoMejoras): cuáles están a
/// la vista, cuáles se han comprado y qué bonificaciones dan.
///
/// - Una mejora se REVELA cuando se cumple su condición y ya no vuelve a
///   ocultarse en esa vida aunque el número baje.
/// - Se compra una sola vez con Agonía.
/// - Se pierde al renacer (junto con edificios e Infraestructura): por eso
///   escucha Gestor_Economia.OnReinicio.
///
/// Las mejoras locales de cada edificio NO pasan por aquí: siguen en Productor.
/// </summary>
public class Gestor_Mejoras : MonoBehaviour, IFuenteModificadores, IGuardable
{
    [Tooltip("Asset con todas las mejoras generales del juego.")]
    [SerializeField] private CatalogoMejoras catalogo;

    [SerializeField] private ContextoJuego contexto;

    /// <summary>Cada cuántos segundos se revisa si alguna mejora nueva debe revelarse.</summary>
    private const float SEGUNDOS_ENTRE_REVISIONES = 0.5f;

    private readonly HashSet<int> compradas = new HashSet<int>();
    private readonly HashSet<int> reveladas = new HashSet<int>();
    private float tiempoHastaRevision;

    /// <summary>Se dispara cuando cambia qué mejoras están reveladas o compradas.</summary>
    public event Action OnCambio;

    /// <summary>Se dispara al comprar una mejora (para sonido y avisos).</summary>
    public event Action<DefinicionMejora> OnMejoraComprada;

    public event Action OnEstadoCambiado;

    public int CantidadCompradas => compradas.Count;

    public IReadOnlyList<DefinicionMejora> Catalogo => catalogo != null ? catalogo.mejoras : (IReadOnlyList<DefinicionMejora>)Array.Empty<DefinicionMejora>();

    private void Start()
    {
        if (catalogo == null || contexto == null || contexto.Economia == null)
        {
            Debug.LogError("Gestor_Mejoras: falta asignar el catálogo o el contexto.", this);
            enabled = false;
            return;
        }

        contexto.Economia.Modificadores.RegistrarFuente(this);
        contexto.Economia.OnReinicio += AlReiniciarVida;

        RevisarReveladas();
    }

    private void OnDestroy()
    {
        if (contexto != null && contexto.Economia != null)
        {
            contexto.Economia.Modificadores.QuitarFuente(this);
            contexto.Economia.OnReinicio -= AlReiniciarVida;
        }
    }

    private void Update()
    {
        tiempoHastaRevision -= Time.unscaledDeltaTime;

        if (tiempoHastaRevision <= 0f)
        {
            tiempoHastaRevision = SEGUNDOS_ENTRE_REVISIONES;
            RevisarReveladas();
        }
    }

    public bool EstaComprada(int id) => compradas.Contains(id);

    /// <summary>True si la mejora está a la vista y todavía sin comprar.</summary>
    public bool EstaDisponible(DefinicionMejora mejora)
    {
        return mejora != null && reveladas.Contains(mejora.id) && !compradas.Contains(mejora.id);
    }

    /// <summary>Costo en Agonía de una mejora, con los descuentos activos.</summary>
    public double ObtenerCosto(DefinicionMejora mejora)
    {
        if (mejora == null || contexto == null || contexto.Economia == null)
        {
            return double.PositiveInfinity;
        }

        return Math.Ceiling(mejora.costo * contexto.Economia.Modificadores.Multiplicador(Estadistica.CostoMejoras));
    }

    /// <summary>Intenta comprar una mejora. Devuelve true solo si se compró.</summary>
    public bool Comprar(DefinicionMejora mejora)
    {
        if (!EstaDisponible(mejora))
        {
            return false;
        }

        if (!contexto.Economia.GastarAgonia(ObtenerCosto(mejora)))
        {
            return false;
        }

        compradas.Add(mejora.id);
        contexto.Economia.Modificadores.MarcarSucio();

        OnMejoraComprada?.Invoke(mejora);
        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();

        return true;
    }

    public void AportarModificadores(SistemaModificadores sistema)
    {
        if (catalogo == null)
        {
            return;
        }

        foreach (DefinicionMejora mejora in catalogo.mejoras)
        {
            if (mejora == null || mejora.efectos == null || !compradas.Contains(mejora.id))
            {
                continue;
            }

            for (int i = 0; i < mejora.efectos.Length; i++)
            {
                sistema.Agregar(mejora.efectos[i]);
            }
        }
    }

    private void RevisarReveladas()
    {
        bool cambio = false;

        foreach (DefinicionMejora mejora in catalogo.mejoras)
        {
            if (mejora == null || reveladas.Contains(mejora.id))
            {
                continue;
            }

            // Una mejora ya comprada (partida cargada) está revelada por definición.
            if (compradas.Contains(mejora.id) || contexto.Cumple(mejora.condicion))
            {
                reveladas.Add(mejora.id);
                cambio = true;
            }
        }

        if (cambio)
        {
            OnCambio?.Invoke();
        }
    }

    private void AlReiniciarVida()
    {
        compradas.Clear();
        reveladas.Clear();
        contexto.Economia.Modificadores.MarcarSucio();

        RevisarReveladas();
        OnCambio?.Invoke();
        OnEstadoCambiado?.Invoke();
    }

    public void CapturarEstado(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();
        datos.mejorasCompradas.Clear();
        datos.mejorasCompradas.AddRange(compradas);
        datos.mejorasCompradas.Sort();
    }

    public void RestaurarEstado(DatosGuardadoJuego datos)
    {
        compradas.Clear();
        reveladas.Clear();

        if (datos == null || datos.mejorasCompradas == null)
        {
            return;
        }

        for (int i = 0; i < datos.mejorasCompradas.Count; i++)
        {
            compradas.Add(datos.mejorasCompradas[i]);
        }
    }
}
