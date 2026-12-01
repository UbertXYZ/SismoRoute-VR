using System.Collections;
using UnityEngine;

public enum TipoBloqueoEscalera
{
    Roca,
    Fuego
}

public class EscaleraConfig : MonoBehaviour
{
    [Header("Escalera Configuracion")]
    public GameObject paredBajada;
    public GameObject bloqueoBajada;
    public bool conPared = false;
    public Transform puntoDeEvacuacion;
    [SerializeField] private SenalEvacuacionConfig senalEvacuacion;

    [Header("Bloqueos durante el sismo")]
    [SerializeField] private GameObject bloqueoRoca;
    [SerializeField] private GameObject bloqueoFuego;
    [SerializeField] private bool activableEnSismo;
    [SerializeField] private TipoBloqueoEscalera tipoBloqueo = TipoBloqueoEscalera.Roca;

    [System.NonSerialized] public EscaleraConfig escaleraSuperior;

    public bool ActivableEnSismo => activableEnSismo;
    public TipoBloqueoEscalera TipoBloqueo => tipoBloqueo;

    public Transform ObtenerPuntoDeEvacuacion()
    {
        if (puntoDeEvacuacion != null)
            return puntoDeEvacuacion;

        Transform[] hijos = GetComponentsInChildren<Transform>(true);
        foreach (Transform hijo in hijos)
        {
            if (hijo != transform && hijo.name == "PuntoDeEvacuacion")
            {
                puntoDeEvacuacion = hijo;
                break;
            }
        }

        return puntoDeEvacuacion;
    }

    public BloqueoEscalera ObtenerBloqueoEscalera()
    {
        CachearBloqueos();
        return bloqueoRoca != null ? bloqueoRoca.GetComponent<BloqueoEscalera>() : null;
    }

    public void Configurar(bool conPared)
    {
        this.conPared = conPared;

        if (paredBajada != null)
            paredBajada.SetActive(conPared);

        if (bloqueoBajada != null)
            bloqueoBajada.SetActive(!conPared);

        CachearBloqueos();
        DesactivarEfectoFuego();
        PrepararComponentesDeBloqueo();
    }

    public void Configurar(bool conPared, GameObject prefabSenalEvacuacion, int indiceMaterialSenal)
    {
        Configurar(conPared);

        if (senalEvacuacion == null)
            senalEvacuacion = GetComponentInChildren<SenalEvacuacionConfig>(true);

        // El prefab de escalera ya incluye la señal con su transform colocado.
        // Solo se instancia el prefab configurado si se usa una escalera que no la tenga.
        if (senalEvacuacion == null && prefabSenalEvacuacion != null)
        {
            GameObject instanciaSenal = Instantiate(prefabSenalEvacuacion, transform, false);
            instanciaSenal.name = prefabSenalEvacuacion.name;
            senalEvacuacion = instanciaSenal.GetComponent<SenalEvacuacionConfig>();
        }

        if (senalEvacuacion != null)
            senalEvacuacion.Configurar(indiceMaterialSenal, ObtenerPuntoDeEvacuacion());
    }

    public void ConfigurarBloqueoSismo(bool activable, TipoBloqueoEscalera tipo)
    {
        CachearBloqueos();
        activableEnSismo = activable;
        tipoBloqueo = tipo;
        escaleraSuperior = null;
        DesactivarEfectoFuego();
        PrepararComponentesDeBloqueo();

        BloqueoEscalera controlador = ObtenerBloqueoEscalera();
        if (controlador != null)
        {
            controlador.activarAlIniciar = false;
            controlador.RevocarActivacionPorSismo();
            controlador.enabled = activable;
        }
    }

    public void ActivarBloqueoSeleccionado()
    {
        if (!activableEnSismo)
            return;

        CachearBloqueos();
        if (bloqueoFuego != null)
        {
            bool activarFuego = tipoBloqueo == TipoBloqueoEscalera.Fuego;
            bloqueoFuego.SetActive(activarFuego);
            if (activarFuego)
            {
                FuegoAlto fuego = bloqueoFuego.GetComponent<FuegoAlto>();
                if (fuego != null)
                {
                    fuego.activarAlIniciar = false;
                    StartCoroutine(ActivarFuegoTrasInicializar(fuego));
                }
            }
        }

        if (tipoBloqueo == TipoBloqueoEscalera.Roca && escaleraSuperior != null)
            escaleraSuperior.CancelarBloqueoFuegoPorRoca();
    }

    public void CancelarBloqueoFuegoPorRoca()
    {
        if (!activableEnSismo || tipoBloqueo != TipoBloqueoEscalera.Fuego)
            return;

        activableEnSismo = false;
        DesactivarEfectoFuego();

        BloqueoEscalera controlador = ObtenerBloqueoEscalera();
        if (controlador != null)
            controlador.DesactivarPorCoberturaDeRoca();
    }

    private void CachearBloqueos()
    {
        Transform[] hijos = GetComponentsInChildren<Transform>(true);
        foreach (Transform hijo in hijos)
        {
            if (hijo == transform)
                continue;

            if (bloqueoRoca == null && hijo.name == "BloqueoRoca")
                bloqueoRoca = hijo.gameObject;
            else if (bloqueoFuego == null && hijo.name == "BloqueoFuego")
                bloqueoFuego = hijo.gameObject;
        }
    }

    private void PrepararComponentesDeBloqueo()
    {
        BloqueoEscalera controlador = bloqueoRoca != null
            ? bloqueoRoca.GetComponent<BloqueoEscalera>()
            : GetComponentInChildren<BloqueoEscalera>(true);

        if (controlador != null)
        {
            controlador.activarAlIniciar = false;
            controlador.RevocarActivacionPorSismo();
            controlador.enabled = false;
            if (controlador.colliderBloqueo != null)
                controlador.colliderBloqueo.enabled = false;
            if (controlador.obstaculoNavMesh != null)
                controlador.obstaculoNavMesh.enabled = false;
        }
    }

    private void DesactivarEfectoFuego()
    {
        if (bloqueoFuego == null)
            return;

        bloqueoFuego.SetActive(false);
    }

    private IEnumerator ActivarFuegoTrasInicializar(FuegoAlto fuego)
    {
        yield return null;
        if (fuego != null && fuego.isActiveAndEnabled)
        {
            fuego.activarAlIniciar = false;
            fuego.Activar();
        }
    }
}
