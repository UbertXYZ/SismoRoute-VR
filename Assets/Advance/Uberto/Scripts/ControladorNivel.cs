using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;

public class ControladorNivel : MonoBehaviour
{
    [System.Serializable]
    private class GrupoBloqueosPiso
    {
        public int clavePiso;
        public float alturaPiso;
        public PisoConfig piso;
        public List<BloqueoEscalera> bloqueos = new List<BloqueoEscalera>();
        public List<EscaleraConfig> escaleras = new List<EscaleraConfig>();
    }

    [Header("Pantalla de carga")]
    [SerializeField] private GameObject canvas;
    [SerializeField] private GameObject imagenCargando;
    [SerializeField, Min(0f)] private float esperaAntesDeDesvanecer = 3f;
    [SerializeField, Min(0.01f)] private float duracionDesvanecimiento = 1f;
    [HideInInspector, SerializeField] private List<GameObject> bloqueos = new List<GameObject>();
    [Header("Sismo")]
    [SerializeField] private ControladorInicio controladorInicio;
    [SerializeField] private Transform xrOrigin;
    [SerializeField] private Transform destinoSismo;
    [SerializeField] private Text cronometro;
    [SerializeField] private bool sismoActivo;
    [SerializeField, Min(0f)] private float intensidadTraslacion = 0.035f;
    [SerializeField, Min(0f)] private float intensidadRotacion = 0.8f;
    [SerializeField, Min(0.1f)] private float frecuenciaSismo = 8f;
    [Header("Focos y bloqueos por piso")]
    [SerializeField] private List<FocoConfig> focos = new List<FocoConfig>();
    [SerializeField] private List<GrupoBloqueosPiso> bloqueosPorPiso = new List<GrupoBloqueosPiso>();
    private readonly List<GameObject> bloqueosFuegoCentral = new List<GameObject>();

    private CanvasGroup grupoImagenCargando;
    private Vector3 desplazamientoSismoAplicado;
    private Quaternion rotacionSismoAplicada = Quaternion.identity;
    private bool temblorAplicado;
    private bool sismoIniciado;
    private float tiempoSismo;
    private float alturaNivelRecopilacion = 4.5f;

    public bool SismoActivo
    {
        get => sismoActivo;
        set => sismoActivo = value;
    }

    public bool SismoIniciado => sismoIniciado;
    public float TiempoSismo => tiempoSismo;

    private void Awake()
    {
        if (canvas == null)
        {
            GameObject encontrado = GameObject.Find("Canvas");
            if (encontrado != null)
                canvas = encontrado;
        }

        if (imagenCargando == null && canvas != null)
        {
            Transform encontrado = canvas.transform.Find("ImagenCargando");
            if (encontrado != null)
                imagenCargando = encontrado.gameObject;
        }

        if (xrOrigin == null)
        {
            GameObject encontrado = GameObject.Find("XR Origin (XR Rig)");
            if (encontrado != null)
                xrOrigin = encontrado.transform;
        }

        if (destinoSismo == null)
        {
            Transform encontrado = transform.Find("DestinoSismo");
            if (encontrado != null)
                destinoSismo = encontrado;
        }

        if (cronometro == null && canvas != null)
        {
            Transform encontrado = canvas.transform.Find("Cronometro");
            if (encontrado != null)
                cronometro = encontrado.GetComponent<Text>();
        }

        if (canvas != null)
            canvas.SetActive(true);

        if (imagenCargando != null)
        {
            imagenCargando.SetActive(true);
            grupoImagenCargando = imagenCargando.GetComponent<CanvasGroup>();
            if (grupoImagenCargando == null)
                grupoImagenCargando = imagenCargando.AddComponent<CanvasGroup>();

            grupoImagenCargando.alpha = 1f;
        }

        if (cronometro != null)
        {
            cronometro.text = "00:00";
            cronometro.gameObject.SetActive(true);
        }
    }

    private void Start()
    {
        sismoActivo = false;
        sismoIniciado = false;
        RecopilarFocosYBloqueos();
        EstablecerFocosNormales();
        DesactivarTodosLosBloqueos();

        if (imagenCargando != null && grupoImagenCargando != null)
            StartCoroutine(DesvanecerImagenCargando());
    }

    private void Update()
    {
        if (!sismoIniciado && controladorInicio != null && (int)controladorInicio.EstadoActual == 3)
        {
            IniciarSismo();
        }
        if (sismoActivo)
        {
            tiempoSismo += Time.deltaTime;
            ActualizarCronometro();
        }

        if (xrOrigin == null)
            return;

        RetirarTemblorAnterior();
        if (!sismoActivo)
            return;

        float tiempo = Time.time * frecuenciaSismo;
        Vector3 desplazamiento = new Vector3(
            RuidoCentrado(tiempo, 0.17f),
            RuidoCentrado(0.43f, tiempo),
            RuidoCentrado(tiempo, 7.31f)) * intensidadTraslacion;

        Vector3 angulos = new Vector3(
            RuidoCentrado(tiempo + 13.2f, 0.29f),
            RuidoCentrado(0.71f, tiempo + 4.8f),
            RuidoCentrado(tiempo + 27.4f, 0.53f)) * intensidadRotacion;

        desplazamientoSismoAplicado = desplazamiento;
        rotacionSismoAplicada = Quaternion.Euler(angulos);
        xrOrigin.localPosition += desplazamientoSismoAplicado;
        xrOrigin.localRotation = rotacionSismoAplicada * xrOrigin.localRotation;
        temblorAplicado = true;
    }

    public void IniciarSismo()
    {
        if (sismoIniciado)
            return;

        sismoIniciado = true;
        if (xrOrigin != null && destinoSismo != null)
        {
            RetirarTemblorAnterior();
            xrOrigin.SetPositionAndRotation(destinoSismo.position, destinoSismo.rotation);
            Physics.SyncTransforms();
        }
        else if (destinoSismo == null)
        {
            Debug.LogWarning("Asigna un DestinoSismo para teletransportar el XR Origin.", this);
        }

        RecopilarFocosYBloqueos();
        AveriarLaMitadDeFocos();
        ConfigurarBloqueosParaSismo();
        StartCoroutine(ActivarFuegosCentralesEnSismo());

        tiempoSismo = 0f;
        if (cronometro != null)
            cronometro.text = "00:00";

        sismoActivo = true;
    }

    private void RecopilarFocosYBloqueos()
    {
        focos.Clear();
        FocoConfig[] focosEncontrados = FindObjectsByType<FocoConfig>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (FocoConfig foco in focosEncontrados)
        {
            if (foco != null && !focos.Contains(foco))
                focos.Add(foco);
        }

        bloqueosPorPiso.Clear();
        bloqueosFuegoCentral.Clear();
        alturaNivelRecopilacion = ObtenerAlturaNivel();
        Dictionary<int, GrupoBloqueosPiso> grupos = new Dictionary<int, GrupoBloqueosPiso>();
        HashSet<BloqueoEscalera> bloqueosIncluidos = new HashSet<BloqueoEscalera>();
        HashSet<EscaleraConfig> escalerasIncluidas = new HashSet<EscaleraConfig>();
        HashSet<GameObject> fuegosIncluidos = new HashSet<GameObject>();

        PCGPabellonUniversitario[] generadores = FindObjectsByType<PCGPabellonUniversitario>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (PCGPabellonUniversitario generador in generadores)
        {
            if (generador == null)
                continue;

            for (int indice = 0; indice < Mathf.Max(1, generador.numeroPisos); indice++)
            {
                float altura = generador.transform.position.y + indice * alturaNivelRecopilacion;
                int clave = CalcularClavePiso(altura);
                ObtenerOCrearGrupo(grupos, clave, altura, null);
            }
        }

        PisoConfig[] pisosEncontrados = FindObjectsByType<PisoConfig>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (PisoConfig piso in pisosEncontrados)
        {
            if (piso == null)
                continue;

            float altura = piso.transform.position.y;
            int clave = CalcularClavePiso(altura);
            GrupoBloqueosPiso grupo = ObtenerOCrearGrupo(grupos, clave, altura, piso);
            piso.PrepararBloqueosFuegoCentral();
            foreach (EscaleraConfig escalera in piso.ObtenerEscalerasConfig())
            {
                if (escalera == null || !escalerasIncluidas.Add(escalera))
                    continue;

                grupo.escaleras.Add(escalera);
                BloqueoEscalera bloqueo = escalera.ObtenerBloqueoEscalera();
                if (bloqueo != null && bloqueosIncluidos.Add(bloqueo))
                    grupo.bloqueos.Add(bloqueo);
            }

            foreach (GameObject fuego in piso.ObtenerBloqueosFuegoCentral())
            {
                if (fuego != null && fuegosIncluidos.Add(fuego))
                    bloqueosFuegoCentral.Add(fuego);
            }

            foreach (BloqueoEscalera bloqueo in piso.ObtenerBloqueosEscalera())
            {
                if (bloqueo != null && bloqueosIncluidos.Add(bloqueo))
                    grupo.bloqueos.Add(bloqueo);
            }
        }

        // Conserva la compatibilidad con raíces asignadas manualmente que sí están activas.
        foreach (GameObject raiz in bloqueos)
        {
            if (raiz == null || !raiz.activeInHierarchy)
                continue;

            BloqueoEscalera[] hijos = raiz.GetComponentsInChildren<BloqueoEscalera>(true);
            foreach (BloqueoEscalera bloqueo in hijos)
                AgregarBloqueoSinPiso(bloqueo, grupos, bloqueosIncluidos);
        }

        BloqueoEscalera[] bloqueosEncontrados = FindObjectsByType<BloqueoEscalera>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (BloqueoEscalera bloqueo in bloqueosEncontrados)
            AgregarBloqueoSinPiso(bloqueo, grupos, bloqueosIncluidos);

        foreach (GrupoBloqueosPiso grupo in grupos.Values)
        {
            grupo.bloqueos.Sort(CompararPosicionDeEscalera);
            grupo.escaleras.Sort(CompararEscaleras);
            bloqueosPorPiso.Add(grupo);
        }
        bloqueosPorPiso.Sort((a, b) => a.clavePiso.CompareTo(b.clavePiso));
    }

    private float ObtenerAlturaNivel()
    {
        PCGPabellonUniversitario[] generadores = FindObjectsByType<PCGPabellonUniversitario>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (PCGPabellonUniversitario generador in generadores)
        {
            if (generador != null)
                return Mathf.Max(0.1f, generador.alturaPisos + generador.grosorPisos);
        }

        PisoConfig[] pisosEncontrados = FindObjectsByType<PisoConfig>(
            FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        foreach (PisoConfig piso in pisosEncontrados)
        {
            if (piso != null && piso.alturaNivel > 0.1f)
                return piso.alturaNivel;
        }
        return 4.5f;
    }

    private int CalcularClavePiso(float altura)
    {
        return Mathf.RoundToInt(altura / Mathf.Max(0.1f, alturaNivelRecopilacion));
    }

    private static GrupoBloqueosPiso ObtenerOCrearGrupo(
        Dictionary<int, GrupoBloqueosPiso> grupos, int clave, float altura, PisoConfig piso)
    {
        if (!grupos.TryGetValue(clave, out GrupoBloqueosPiso grupo))
        {
            grupo = new GrupoBloqueosPiso
            {
                clavePiso = clave,
                alturaPiso = altura,
                piso = piso
            };
            grupos.Add(clave, grupo);
        }
        else if (grupo.piso == null && piso != null)
        {
            grupo.piso = piso;
        }
        return grupo;
    }

    private void AgregarBloqueoSinPiso(
        BloqueoEscalera bloqueo,
        Dictionary<int, GrupoBloqueosPiso> grupos,
        HashSet<BloqueoEscalera> bloqueosIncluidos)
    {
        if (bloqueo == null || !bloqueo.gameObject.activeInHierarchy || !bloqueosIncluidos.Add(bloqueo))
            return;

        float altura = bloqueo.transform.position.y;
        int clave = CalcularClavePiso(altura);
        GrupoBloqueosPiso grupo = ObtenerOCrearGrupo(grupos, clave, altura, null);
        grupo.bloqueos.Add(bloqueo);
        EscaleraConfig escalera = bloqueo.GetComponentInParent<EscaleraConfig>();
        if (escalera != null && !grupo.escaleras.Contains(escalera))
            grupo.escaleras.Add(escalera);
    }

    private void EstablecerFocosNormales()
    {
        foreach (FocoConfig foco in focos)
        {
            if (foco != null)
                foco.EstablecerNormal();
        }
    }

    private void AveriarLaMitadDeFocos()
    {
        if (focos.Count == 0)
            return;

        EstablecerFocosNormales();
        for (int i = focos.Count - 1; i > 0; i--)
        {
            int indiceAleatorio = Random.Range(0, i + 1);
            (focos[i], focos[indiceAleatorio]) = (focos[indiceAleatorio], focos[i]);
        }

        int cantidadAveriada = Mathf.CeilToInt(focos.Count / 2f);
        for (int i = 0; i < cantidadAveriada; i++)
        {
            if (focos[i] != null)
                focos[i].EstablecerAveriado();
        }
    }

    private void DesactivarTodosLosBloqueos()
    {
        foreach (GameObject fuego in bloqueosFuegoCentral)
        {
            if (fuego != null)
                fuego.SetActive(false);
        }

        foreach (GrupoBloqueosPiso grupo in bloqueosPorPiso)
        {
            foreach (EscaleraConfig escalera in grupo.escaleras)
            {
                if (escalera != null)
                    escalera.ConfigurarBloqueoSismo(false, TipoBloqueoEscalera.Roca);
            }

            foreach (BloqueoEscalera bloqueo in grupo.bloqueos)
                DesactivarBloqueo(bloqueo);
        }
    }

    private void ConfigurarBloqueosParaSismo()
    {
        DesactivarTodosLosBloqueos();

        int indicePisoSuperior = ObtenerIndicePisoSuperiorConEscaleras();
        if (indicePisoSuperior < 1)
            return;

        int cantidadEscaleras = bloqueosPorPiso[indicePisoSuperior].escaleras.Count;
        if (cantidadEscaleras != 2 && cantidadEscaleras != 4)
            return;

        if (cantidadEscaleras == 2)
        {
            ConfigurarEscalerasDeDos(indicePisoSuperior);
            return;
        }

        ConfigurarEscalerasDeCuatro(indicePisoSuperior);
    }

    private IEnumerator ActivarFuegosCentralesEnSismo()
    {
        foreach (GameObject objeto in bloqueosFuegoCentral)
        {
            if (objeto == null)
                continue;

            FuegoAlto fuego = objeto.GetComponent<FuegoAlto>();
            if (fuego != null)
                fuego.activarAlIniciar = false;
            objeto.SetActive(true);
        }

        // Permite que Start de los prefabs de fuego inicialice sus colliders y luz
        // antes de lanzar la secuencia de partículas y bloqueo de ruta.
        yield return null;

        foreach (GameObject objeto in bloqueosFuegoCentral)
        {
            if (objeto == null || !objeto.activeInHierarchy)
                continue;

            FuegoAlto fuego = objeto.GetComponent<FuegoAlto>();
            if (fuego == null)
                continue;

            fuego.activarAlIniciar = false;
            fuego.Activar();
        }
    }

    private int ObtenerIndicePisoSuperiorConEscaleras()
    {
        for (int i = bloqueosPorPiso.Count - 1; i >= 0; i--)
        {
            if (bloqueosPorPiso[i].escaleras.Count > 0)
                return i;
        }
        return -1;
    }

    private void ConfigurarEscalerasDeDos(int indicePisoSuperior)
    {
        int indiceSeleccionado = Random.Range(0, 2);
        for (int indicePiso = indicePisoSuperior; indicePiso >= 1; indicePiso--)
        {
            List<EscaleraConfig> escaleras = bloqueosPorPiso[indicePiso].escaleras;
            if (escaleras.Count < 2)
                continue;

            EscaleraConfig seleccionada = escaleras[indiceSeleccionado];
            TipoBloqueoEscalera tipo = indicePiso == indicePisoSuperior
                ? TipoBloqueoEscalera.Roca
                : DeterminarTipoBloqueoInferior(indicePiso, seleccionada);
            PrepararEscaleraActivable(seleccionada, tipo);
            indiceSeleccionado = 1 - indiceSeleccionado;
        }
    }

    private void ConfigurarEscalerasDeCuatro(int indicePisoSuperior)
    {
        for (int indicePiso = indicePisoSuperior; indicePiso >= 1; indicePiso--)
        {
            List<EscaleraConfig> escaleras = bloqueosPorPiso[indicePiso].escaleras;
            if (escaleras.Count < 4)
                continue;

            List<int> indices = new List<int> { 0, 1, 2, 3 };
            for (int i = indices.Count - 1; i > 0; i--)
            {
                int aleatorio = Random.Range(0, i + 1);
                (indices[i], indices[aleatorio]) = (indices[aleatorio], indices[i]);
            }

            HashSet<int> seleccionados = new HashSet<int> { indices[0], indices[1] };
            foreach (int indice in seleccionados)
            {
                EscaleraConfig escalera = escaleras[indice];
                TipoBloqueoEscalera tipo = indicePiso == indicePisoSuperior
                    ? TipoBloqueoEscalera.Roca
                    : DeterminarTipoBloqueoInferior(indicePiso, escalera);
                PrepararEscaleraActivable(escalera, tipo);
            }
        }
    }

    private TipoBloqueoEscalera DeterminarTipoBloqueoInferior(
        int indicePiso, EscaleraConfig escalera)
    {
        EscaleraConfig superior = BuscarEscaleraSuperior(indicePiso, escalera.name);
        if (indicePiso > 0 && superior != null && superior.ActivableEnSismo
            && superior.TipoBloqueo == TipoBloqueoEscalera.Roca)
            return TipoBloqueoEscalera.Fuego;

        return TipoBloqueoEscalera.Roca;
    }

    private EscaleraConfig BuscarEscaleraSuperior(int indicePiso, string nombre)
    {
        if (indicePiso + 1 >= bloqueosPorPiso.Count)
            return null;

        foreach (EscaleraConfig escalera in bloqueosPorPiso[indicePiso + 1].escaleras)
        {
            if (escalera != null && string.Equals(escalera.name, nombre, System.StringComparison.Ordinal))
                return escalera;
        }
        return null;
    }

    private void PrepararEscaleraActivable(EscaleraConfig escalera, TipoBloqueoEscalera tipo)
    {
        if (escalera == null)
            return;

        escalera.ConfigurarBloqueoSismo(true, tipo);
        int indicePiso = bloqueosPorPiso.FindIndex(grupo => grupo.escaleras.Contains(escalera));
        escalera.escaleraSuperior = indicePiso >= 0
            ? BuscarEscaleraSuperior(indicePiso, escalera.name)
            : null;

        BloqueoEscalera bloqueo = escalera.ObtenerBloqueoEscalera();
        if (bloqueo != null && bloqueo.gameObject.activeInHierarchy)
            PermitirActivacionBloqueo(bloqueo);
    }

    private static void PermitirActivacionBloqueo(BloqueoEscalera bloqueo)
    {
        if (bloqueo == null)
            return;

        bloqueo.activarAlIniciar = false;
        bloqueo.PermitirActivacionPorSismo();
        bloqueo.enabled = true;
    }

    private static void DesactivarBloqueo(BloqueoEscalera bloqueo)
    {
        if (bloqueo == null)
            return;

        bloqueo.activarAlIniciar = false;
        bloqueo.RevocarActivacionPorSismo();
        if (bloqueo.colliderBloqueo != null)
            bloqueo.colliderBloqueo.enabled = false;
        if (bloqueo.obstaculoNavMesh != null)
            bloqueo.obstaculoNavMesh.enabled = false;
        bloqueo.enabled = false;
    }

    private static int CompararPosicionDeEscalera(BloqueoEscalera a, BloqueoEscalera b)
    {
        string nombreA = NombreEscalera(a);
        string nombreB = NombreEscalera(b);
        int comparacion = string.CompareOrdinal(nombreA, nombreB);
        if (comparacion != 0)
            return comparacion;

        int comparacionX = a.transform.position.x.CompareTo(b.transform.position.x);
        return comparacionX != 0
            ? comparacionX
            : a.transform.position.z.CompareTo(b.transform.position.z);
    }

    private static int CompararEscaleras(EscaleraConfig a, EscaleraConfig b)
    {
        return string.CompareOrdinal(a != null ? a.name : string.Empty, b != null ? b.name : string.Empty);
    }

    private static string NombreEscalera(BloqueoEscalera bloqueo)
    {
        if (bloqueo == null)
            return string.Empty;

        EscaleraConfig escalera = bloqueo.GetComponentInParent<EscaleraConfig>();
        return escalera != null ? escalera.name : bloqueo.transform.root.name;
    }

    private void ActualizarCronometro()
    {
        if (cronometro == null)
            return;

        int segundosTotales = Mathf.FloorToInt(tiempoSismo);
        cronometro.text = string.Format("{0:00}:{1:00}", segundosTotales / 60, segundosTotales % 60);
    }

    private IEnumerator DesvanecerImagenCargando()
    {
        yield return new WaitForSecondsRealtime(esperaAntesDeDesvanecer);

        float tiempoTranscurrido = 0f;
        while (tiempoTranscurrido < duracionDesvanecimiento)
        {
            tiempoTranscurrido += Time.unscaledDeltaTime;
            grupoImagenCargando.alpha = Mathf.Lerp(1f, 0f, tiempoTranscurrido / duracionDesvanecimiento);
            yield return null;
        }

        grupoImagenCargando.alpha = 0f;
        imagenCargando.SetActive(false);
    }

    private void RetirarTemblorAnterior()
    {
        if (!temblorAplicado)
            return;

        xrOrigin.localPosition -= desplazamientoSismoAplicado;
        xrOrigin.localRotation = Quaternion.Inverse(rotacionSismoAplicada) * xrOrigin.localRotation;
        desplazamientoSismoAplicado = Vector3.zero;
        rotacionSismoAplicada = Quaternion.identity;
        temblorAplicado = false;
    }

    private static float RuidoCentrado(float x, float y)
    {
        return (Mathf.PerlinNoise(x, y) - 0.5f) * 2f;
    }

    private void OnDisable()
    {
        if (xrOrigin != null)
            RetirarTemblorAnterior();
    }

    private void OnValidate()
    {
        esperaAntesDeDesvanecer = Mathf.Max(0f, esperaAntesDeDesvanecer);
        duracionDesvanecimiento = Mathf.Max(0.01f, duracionDesvanecimiento);
        intensidadTraslacion = Mathf.Max(0f, intensidadTraslacion);
        intensidadRotacion = Mathf.Max(0f, intensidadRotacion);
        frecuenciaSismo = Mathf.Max(0.1f, frecuenciaSismo);
    }
}
