using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Gestor_Logros
///
/// Concede los logros de CatalogoLogros cuando se cumple su condición.
///
/// - Cada logro se concede una sola vez y no se pierde nunca (ni al renacer).
/// - Cada logro conseguido suma un pequeño porcentaje a la producción global
///   y regala óbolos para el gacha (ambos valores salen del catálogo).
/// - Las condiciones se revisan una vez por segundo, no cada frame, y solo
///   las de logros todavía sin conseguir.
/// </summary>
public class Gestor_Logros : MonoBehaviour, IFuenteModificadores, IGuardable
{
    [Tooltip("Asset con todos los logros del juego.")]
    [SerializeField] private CatalogoLogros catalogo;

    [SerializeField] private ContextoJuego contexto;

    private const float SEGUNDOS_ENTRE_REVISIONES = 1f;

    private readonly HashSet<int> obtenidos = new HashSet<int>();
    private float tiempoHastaRevision = SEGUNDOS_ENTRE_REVISIONES;

    /// <summary>Se dispara al conseguir un logro (para el aviso en pantalla y el sonido).</summary>
    public event Action<DefinicionLogro> OnLogroObtenido;

    public event Action OnCambio;
    public event Action OnEstadoCambiado;

    public int CantidadObtenidos => obtenidos.Count;
    public int CantidadTotal => catalogo != null ? catalogo.logros.Count : 0;
    public CatalogoLogros Catalogo => catalogo;

    public bool EstaObtenido(int id) => obtenidos.Contains(id);

    private void Start()
    {
        if (catalogo == null || contexto == null || contexto.Economia == null)
        {
            Debug.LogError("Gestor_Logros: falta asignar el catálogo o el contexto.", this);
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

    private void Update()
    {
        tiempoHastaRevision -= Time.unscaledDeltaTime;

        if (tiempoHastaRevision > 0f)
        {
            return;
        }

        tiempoHastaRevision = SEGUNDOS_ENTRE_REVISIONES;
        Revisar();
    }

    /// <summary>Revisa todos los logros pendientes y concede los que ya se cumplan.</summary>
    public void Revisar()
    {
        foreach (DefinicionLogro logro in catalogo.logros)
        {
            if (logro == null || obtenidos.Contains(logro.id) || !contexto.Cumple(logro.condicion))
            {
                continue;
            }

            obtenidos.Add(logro.id);
            contexto.Economia.Modificadores.MarcarSucio();

            if (contexto.Gacha != null)
            {
                contexto.Gacha.AgregarObolos(catalogo.obolosPorLogro);
            }

            OnLogroObtenido?.Invoke(logro);
            OnCambio?.Invoke();
            OnEstadoCambiado?.Invoke();
        }
    }

    public void AportarModificadores(SistemaModificadores sistema)
    {
        // En el roguelite lo permanente abre opciones, no da poder: el
        // bono de producción por logro solo vale en el modo clásico.
        if (contexto != null && contexto.Partida != null)
        {
            return;
        }

        if (catalogo != null && obtenidos.Count > 0)
        {
            sistema.Agregar(
                new Modificador(Estadistica.ProduccionGlobal, OperacionModificador.PorcentajeAditivo, catalogo.bonoProduccionPorLogro),
                obtenidos.Count);
        }
    }

    public void CapturarEstado(DatosGuardadoJuego datos)
    {
        datos.AsegurarSecciones();
        datos.logros.Clear();
        datos.logros.AddRange(obtenidos);
        datos.logros.Sort();
    }

    public void RestaurarEstado(DatosGuardadoJuego datos)
    {
        obtenidos.Clear();

        if (datos == null || datos.logros == null)
        {
            return;
        }

        for (int i = 0; i < datos.logros.Count; i++)
        {
            obtenidos.Add(datos.logros[i]);
        }
    }
}
