using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit.Filtering;
using UnityEngine.XR.Interaction.Toolkit.Interactables;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

// Impide agarrar el objeto DE LEJOS: solo se puede tomar con la mano cerca.
//
// Por que hace falta: el rig de XRI 3.x usa NearFarInteractor, que tambien agarra a distancia
// con el rayo. Este filtro mide cuanto hay entre la mano y el objeto, y rechaza la seleccion
// (y el resaltado) cuando esta mas lejos de 'distanciaMaxima'.
//
// Se pone en el MISMO objeto que tiene el XR Grab Interactable (el prefab Extintor ya lo trae).
[RequireComponent(typeof(XRBaseInteractable))]
[DisallowMultipleComponent]
public class AgarreSoloDeCercaJosue : MonoBehaviour, IXRSelectFilter, IXRHoverFilter
{
    [Tooltip("Distancia maxima (m) entre la mano y el objeto para poder agarrarlo. El brazo estirado es ~0.6 m.")]
    [Min(0.05f)] public float distanciaMaxima = 0.35f;

    [Tooltip("Tambien impide que se resalte/apunte de lejos (asi no parece agarrable desde la otra punta).")]
    public bool bloquearTambienElResaltado = true;

    [Tooltip("Medir hasta el borde del objeto (su collider) en vez de hasta su centro. Recomendado.")]
    public bool medirHastaElBorde = true;

    // Los filtros se consultan mientras el componente este activo.
    public bool canProcess => isActiveAndEnabled;

    XRBaseInteractable _interactable;
    Collider[] _colliders;

    void Awake()
    {
        _interactable = GetComponent<XRBaseInteractable>();
        _colliders = GetComponentsInChildren<Collider>(true);
    }

    void OnEnable()
    {
        _interactable.selectFilters.Add(this);
        _interactable.hoverFilters.Add(this);
    }

    void OnDisable()
    {
        _interactable.selectFilters.Remove(this);
        _interactable.hoverFilters.Remove(this);
    }

    // ¿Puede ESTE interactor (mano) agarrarlo ahora?
    public bool Process(IXRSelectInteractor interactor, IXRSelectInteractable interactable)
    {
        // Si ya lo tiene agarrado, no se lo quitamos (evita que se suelte solo mientras lo mueve).
        if (interactable.interactorsSelecting.Contains(interactor)) return true;
        return EstaCerca(interactor);
    }

    // Lo mismo para el resaltado: de lejos ni siquiera se marca como agarrable.
    public bool Process(IXRHoverInteractor interactor, IXRHoverInteractable interactable)
    {
        if (!bloquearTambienElResaltado) return true;
        return EstaCerca(interactor);
    }

    bool EstaCerca(IXRInteractor interactor)
    {
        if (interactor == null) return false;

        Transform mano = interactor.GetAttachTransform(_interactable);
        if (mano == null) mano = interactor.transform;
        if (mano == null) return false;

        return Distancia(mano.position) <= distanciaMaxima;
    }

    // Distancia de la mano al objeto: hasta el punto mas cercano de sus colliders, o hasta el centro.
    float Distancia(Vector3 posicionMano)
    {
        if (!medirHastaElBorde || _colliders == null || _colliders.Length == 0)
            return Vector3.Distance(posicionMano, transform.position);

        float mejor = float.MaxValue;
        foreach (var c in _colliders)
        {
            if (c == null || !c.enabled || c.isTrigger) continue;
            // ClosestPoint solo funciona bien en colliders convexos; los primitivos del extintor lo son.
            Vector3 p = c.ClosestPoint(posicionMano);
            float d = Vector3.Distance(posicionMano, p);
            if (d < mejor) mejor = d;
        }
        return mejor == float.MaxValue ? Vector3.Distance(posicionMano, transform.position) : mejor;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(0.2f, 0.9f, 1f, 0.9f);
        Gizmos.DrawWireSphere(transform.position + Vector3.up * 0.3f, distanciaMaxima);
    }
}
