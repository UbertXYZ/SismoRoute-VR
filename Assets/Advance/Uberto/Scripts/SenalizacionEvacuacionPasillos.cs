using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Propaga los destinos por pasillos y habitaciones y configura sus señales.
/// </summary>
public static class SenalizacionEvacuacionPasillos
{
    private const float ToleranciaConexion = 0.25f;
    private const float ToleranciaAltura = 0.35f;
    private const float ToleranciaEmpateDistancia = 0.001f;
    private const float AlturaSenal = 1.8f;
    private const string PrefijoPuntoGenerado = "PuntoDeEvacuacion_Generado_";
    private const string PrefijoSenal = "SenalEvacuacion_";

    private struct LimitesPasillo
    {
        public float minX;
        public float maxX;
        public float minZ;
        public float maxZ;
        public float y;
    }

    private sealed class GrupoSenalesEmpatadas
    {
        public Transform primerPunto;
        public Transform segundoPunto;
        public readonly List<SenalEvacuacionConfig> senales = new List<SenalEvacuacionConfig>();
    }

    private sealed class NodoHabitacionSenalizacion
    {
        public HabitacionConfig habitacion;
        public readonly List<ParedConfig> paredes = new List<ParedConfig>();
        public readonly List<Transform> puntosDeEvacuacion = new List<Transform>();
        public readonly List<ParedConfig> paredesSenalizacion = new List<ParedConfig>();
    }

    public static void Generar(PisoConfig piso, Transform raizEdificio, GameObject prefabSenal)
    {
        if (piso == null || prefabSenal == null)
            return;

        List<PasilloConfig> pasillos = ObtenerPasillosDelPiso(piso);
        if (pasillos.Count == 0)
            return;

        LimpiarRegistros(pasillos);
        DesactivarSenalesAnteriores(piso);

        Dictionary<PasilloConfig, LimitesPasillo> limites = new Dictionary<PasilloConfig, LimitesPasillo>();
        foreach (PasilloConfig pasillo in pasillos)
            limites[pasillo] = CalcularLimites(piso.transform, pasillo);

        PasilloConfig veredaEntrada = piso.esPrimerPiso
            ? BuscarPasilloPorNombre(raizEdificio, "Vereda_Entrada_Este")
            : null;
        List<PasilloConfig> pasillosIniciales = ConfigurarPuntosIniciales(
            piso, veredaEntrada, pasillos, limites);
        PropagarPuntos(piso, pasillos, limites, pasillosIniciales);
        AsociarParedes(piso, pasillos);
        CrearSenales(piso, pasillos, prefabSenal);

        List<NodoHabitacionSenalizacion> habitaciones = CrearNodosHabitaciones(piso);
        PropagarPuntosPorHabitaciones(piso, pasillos, habitaciones, veredaEntrada);
        CrearSenalesHabitaciones(piso, habitaciones, prefabSenal);
    }

    private static List<PasilloConfig> ObtenerPasillosDelPiso(PisoConfig piso)
    {
        List<PasilloConfig> resultado = new List<PasilloConfig>();
        HashSet<PasilloConfig> unicos = new HashSet<PasilloConfig>();

        PasilloConfig[] delPiso = piso.GetComponentsInChildren<PasilloConfig>(true);
        foreach (PasilloConfig pasillo in delPiso)
        {
            if (pasillo != null && pasillo.name != "Vereda_Entrada_Este"
                && pasillo.gameObject.activeInHierarchy && EstaEnEstePiso(piso, pasillo)
                && unicos.Add(pasillo))
                resultado.Add(pasillo);
        }

        return resultado;
    }

    private static bool EstaEnEstePiso(PisoConfig piso, PasilloConfig pasillo)
    {
        float alturaLocal = piso.transform.InverseTransformPoint(pasillo.transform.position).y;
        return Mathf.Abs(alturaLocal) <= ToleranciaAltura;
    }

    private static PasilloConfig BuscarPasilloPorNombre(Transform raiz, string nombre)
    {
        if (raiz == null)
            return null;

        PasilloConfig[] encontrados = raiz.GetComponentsInChildren<PasilloConfig>(true);
        foreach (PasilloConfig pasillo in encontrados)
            if (pasillo != null && pasillo.name == nombre)
                return pasillo;

        return null;
    }

    private static void LimpiarRegistros(List<PasilloConfig> pasillos)
    {
        foreach (PasilloConfig pasillo in pasillos)
        {
            if (pasillo.PuntosDeEvacuacion == null)
                pasillo.PuntosDeEvacuacion = new List<Transform>();
            else
                pasillo.PuntosDeEvacuacion.Clear();

            if (pasillo.ParedesSenalizacion == null)
                pasillo.ParedesSenalizacion = new List<ParedConfig>();
            else
                pasillo.ParedesSenalizacion.Clear();

            for (int i = 0; i < pasillo.transform.childCount; i++)
            {
                Transform hijo = pasillo.transform.GetChild(i);
                if (hijo.name.StartsWith(PrefijoPuntoGenerado))
                    hijo.gameObject.SetActive(false);
            }
        }
    }

    private static void DesactivarSenalesAnteriores(PisoConfig piso)
    {
        SenalEvacuacionConfig[] senales = piso.GetComponentsInChildren<SenalEvacuacionConfig>(true);
        foreach (SenalEvacuacionConfig senal in senales)
            if (senal != null && senal.name.StartsWith(PrefijoSenal))
                senal.gameObject.SetActive(false);
    }

    private static List<PasilloConfig> ConfigurarPuntosIniciales(
        PisoConfig piso,
        PasilloConfig vereda,
        List<PasilloConfig> pasillos,
        Dictionary<PasilloConfig, LimitesPasillo> limites)
    {
        List<PasilloConfig> iniciales = piso.esPrimerPiso
            ? new List<PasilloConfig>()
            : ObtenerPasillosXPrincipales(pasillos);

        if (piso.esPrimerPiso)
        {
            if (vereda == null || !vereda.gameObject.activeInHierarchy || !EstaEnEstePiso(piso, vereda))
            {
                Debug.LogWarning("No se encontró Vereda_Entrada_Este para iniciar la propagación de evacuación.", piso);
                return new List<PasilloConfig>();
            }
            LimitesPasillo limitesVereda = CalcularLimites(piso.transform, vereda);

            foreach (PasilloConfig pasilloX in pasillos)
            {
                if (!EsPasilloX(piso.transform, pasilloX))
                    continue;

                if (!TryObtenerPuntoConexion(piso.transform, limites[pasilloX], limitesVereda, out Vector3 posicion))
                    continue;

                Transform punto = ObtenerOCrearPunto(pasilloX,
                    PrefijoPuntoGenerado + "Inicial_VeredaEntradaEste", posicion);
                AgregarPuntoUnico(pasilloX, punto, piso.transform.up);
                iniciales.Add(pasilloX);
            }

            return iniciales.FindAll(p => p.PuntosDeEvacuacion.Count > 0);
        }

        EscaleraConfig[] escaleras = piso.GetComponentsInChildren<EscaleraConfig>(true);
        foreach (EscaleraConfig escalera in escaleras)
        {
            if (escalera == null)
                continue;

            Transform punto = escalera.ObtenerPuntoDeEvacuacion();
            if (punto == null)
                continue;

            PasilloConfig pasilloMasCercano = ObtenerPasilloXMasCercano(piso.transform, iniciales, limites, punto.position);
            if (pasilloMasCercano != null)
                AgregarPuntoUnico(pasilloMasCercano, punto, piso.transform.up);
        }

        return iniciales.FindAll(p => p.PuntosDeEvacuacion.Count > 0);
    }

    private static bool EsPasilloX(Transform referencia, PasilloConfig pasillo)
    {
        if (referencia == null || pasillo == null)
            return false;

        Vector3 ejeLargo = Vector3.ProjectOnPlane(pasillo.transform.forward, referencia.up).normalized;
        Vector3 ejeX = Vector3.ProjectOnPlane(referencia.right, referencia.up).normalized;
        return ejeLargo.sqrMagnitude > 0.5f && ejeX.sqrMagnitude > 0.5f
            && Mathf.Abs(Vector3.Dot(ejeLargo, ejeX)) >= 0.9f;
    }

    private static List<PasilloConfig> ObtenerPasillosXPrincipales(List<PasilloConfig> pasillos)
    {
        List<PasilloConfig> resultado = new List<PasilloConfig>(2);
        foreach (PasilloConfig pasillo in pasillos)
        {
            if (pasillo.name == "Pasillo_X_Inferior" || pasillo.name == "Pasillo_X_Superior")
                resultado.Add(pasillo);
        }
        return resultado;
    }

    private static PasilloConfig ObtenerPasilloXMasCercano(
        Transform referencia,
        List<PasilloConfig> pasillosX,
        Dictionary<PasilloConfig, LimitesPasillo> limites,
        Vector3 posicion)
    {
        PasilloConfig mejor = null;
        float distanciaMinima = float.PositiveInfinity;
        Vector3 puntoLocal = referencia.InverseTransformPoint(posicion);

        foreach (PasilloConfig pasillo in pasillosX)
        {
            if (pasillo == null || !limites.TryGetValue(pasillo, out LimitesPasillo rectangulo))
                continue;

            float x = Mathf.Clamp(puntoLocal.x, rectangulo.minX, rectangulo.maxX);
            float z = Mathf.Clamp(puntoLocal.z, rectangulo.minZ, rectangulo.maxZ);
            float dx = puntoLocal.x - x;
            float dz = puntoLocal.z - z;
            float distancia = dx * dx + dz * dz;
            if (distancia < distanciaMinima)
            {
                distanciaMinima = distancia;
                mejor = pasillo;
            }
        }

        return mejor;
    }

    private static void PropagarPuntos(
        PisoConfig piso,
        List<PasilloConfig> pasillos,
        Dictionary<PasilloConfig, LimitesPasillo> limites,
        List<PasilloConfig> iniciales)
    {
        Queue<PasilloConfig> cola = new Queue<PasilloConfig>();
        foreach (PasilloConfig inicial in iniciales)
            cola.Enqueue(inicial);

        HashSet<PasilloConfig> visitados = new HashSet<PasilloConfig>();
        while (cola.Count > 0)
        {
            PasilloConfig actual = cola.Dequeue();
            if (actual == null || !visitados.Add(actual))
                continue;

            foreach (PasilloConfig conectado in pasillos)
            {
                if (conectado == null || conectado == actual || visitados.Contains(conectado))
                    continue;

                if (!TryObtenerPuntoConexion(piso.transform, limites[actual], limites[conectado], out Vector3 posicion))
                    continue;

                string origen = ObtenerRutaRelativa(piso.transform, actual.transform);
                Transform punto = ObtenerOCrearPunto(conectado,
                    PrefijoPuntoGenerado + "Conexion_" + origen, posicion);
                AgregarPuntoUnico(conectado, punto, piso.transform.up);

                // Se marca al sacar de la cola. Si el pasillo ya estaba en cola,
                // recibe también este punto y su entrada duplicada se descarta al procesarlo.
                cola.Enqueue(conectado);
            }
        }
    }

    private static string ObtenerRutaRelativa(Transform raiz, Transform objetivo)
    {
        List<string> partes = new List<string>();
        Transform actual = objetivo;
        while (actual != null && actual != raiz)
        {
            partes.Insert(0, actual.name.Replace(" ", "_"));
            actual = actual.parent;
        }
        return string.Join("_", partes.ToArray());
    }

    private static bool TryObtenerPuntoConexion(
        Transform referencia,
        LimitesPasillo a,
        LimitesPasillo b,
        out Vector3 posicionMundo)
    {
        posicionMundo = Vector3.zero;
        if (Mathf.Abs(a.y - b.y) > ToleranciaAltura)
            return false;

        float solapeX = Mathf.Min(a.maxX, b.maxX) - Mathf.Max(a.minX, b.minX);
        float solapeZ = Mathf.Min(a.maxZ, b.maxZ) - Mathf.Max(a.minZ, b.minZ);
        if (solapeX < -ToleranciaConexion || solapeZ < -ToleranciaConexion)
            return false;
        if (solapeX <= 0.05f && solapeZ <= 0.05f)
            return false;

        float x = ObtenerCentroContacto(a.minX, a.maxX, b.minX, b.maxX);
        float z = ObtenerCentroContacto(a.minZ, a.maxZ, b.minZ, b.maxZ);
        float y = (a.y + b.y) * 0.5f;
        posicionMundo = referencia.TransformPoint(new Vector3(x, y, z));
        return true;
    }

    private static float ObtenerCentroContacto(float minA, float maxA, float minB, float maxB)
    {
        float inicio = Mathf.Max(minA, minB);
        float fin = Mathf.Min(maxA, maxB);
        if (inicio <= fin)
            return (inicio + fin) * 0.5f;
        return maxA < minB ? (maxA + minB) * 0.5f : (maxB + minA) * 0.5f;
    }

    private static LimitesPasillo CalcularLimites(Transform referencia, PasilloConfig pasillo)
    {
        Vector3 centro = referencia.InverseTransformPoint(pasillo.transform.position);
        Vector3 mitadAncho = referencia.InverseTransformVector(
            pasillo.transform.TransformVector(Vector3.right * (pasillo.ancho * 0.5f)));
        Vector3 mitadLargo = referencia.InverseTransformVector(
            pasillo.transform.TransformVector(Vector3.forward * (pasillo.largo * 0.5f)));
        float extensionX = Mathf.Abs(mitadAncho.x) + Mathf.Abs(mitadLargo.x);
        float extensionZ = Mathf.Abs(mitadAncho.z) + Mathf.Abs(mitadLargo.z);

        return new LimitesPasillo
        {
            minX = centro.x - extensionX,
            maxX = centro.x + extensionX,
            minZ = centro.z - extensionZ,
            maxZ = centro.z + extensionZ,
            y = centro.y
        };
    }

    private static Transform ObtenerOCrearPunto(PasilloConfig pasillo, string nombre, Vector3 posicionMundo)
    {
        Transform punto = pasillo.transform.Find(nombre);
        if (punto == null)
        {
            GameObject objeto = new GameObject(nombre);
            punto = objeto.transform;
            punto.SetParent(pasillo.transform, false);
        }

        punto.position = posicionMundo;
        punto.rotation = Quaternion.identity;
        punto.localScale = Vector3.one;
        punto.gameObject.SetActive(true);
        return punto;
    }

    private static void AgregarPuntoUnico(PasilloConfig pasillo, Transform punto, Vector3 ejeArriba)
    {
        if (pasillo == null || punto == null)
            return;

        foreach (Transform existente in pasillo.PuntosDeEvacuacion)
        {
            if (existente == null)
                continue;

            if (existente == punto)
                return;

            Vector3 diferencia = Vector3.ProjectOnPlane(existente.position - punto.position, ejeArriba);
            if (diferencia.sqrMagnitude <= 0.0001f)
                return;
        }

        pasillo.PuntosDeEvacuacion.Add(punto);
    }

    private static void AsociarParedes(PisoConfig piso, List<PasilloConfig> pasillos)
    {
        ParedConfig[] paredes = piso.GetComponentsInChildren<ParedConfig>(true);
        foreach (PasilloConfig pasillo in pasillos)
        {
            foreach (ParedConfig pared in paredes)
            {
                if (pared == null || !pared.gameObject.activeInHierarchy
                    || (pared.cantidadPuertas != 0 && pared.cantidadPuertas != 2))
                    continue;

                if (ParedAdyacenteYParalela(pasillo, pared))
                    pasillo.ParedesSenalizacion.Add(pared);
            }
        }
    }

    private static bool ParedAdyacenteYParalela(PasilloConfig pasillo, ParedConfig pared)
    {
        Vector3 centro = pasillo.transform.InverseTransformPoint(pared.transform.position);
        Vector3 mitadLargoPared = pasillo.transform.InverseTransformVector(
            pared.transform.TransformVector(Vector3.right * (pared.largo * 0.5f)));
        Vector3 mitadGrosorPared = pasillo.transform.InverseTransformVector(
            pared.transform.TransformVector(Vector3.forward * (pared.grosor * 0.5f)));
        Vector3 ejeLargoPared = mitadLargoPared.normalized;

        // El eje longitudinal de ambos debe coincidir; la cercanía por sí sola no basta.
        if (Mathf.Abs(ejeLargoPared.z) < 0.9f)
            return false;

        float extensionLateral = Mathf.Abs(mitadLargoPared.x) + Mathf.Abs(mitadGrosorPared.x);
        float separacionLateral = Mathf.Abs(Mathf.Abs(centro.x) - pasillo.ancho * 0.5f) - extensionLateral;
        if (separacionLateral > ToleranciaConexion)
            return false;

        float extensionLongitudinal = Mathf.Abs(mitadLargoPared.z) + Mathf.Abs(mitadGrosorPared.z);
        if (Mathf.Abs(centro.z) > pasillo.largo * 0.5f + extensionLongitudinal + ToleranciaConexion)
            return false;

        float alturaPared = Mathf.Abs(pasillo.transform.InverseTransformVector(
            pared.transform.TransformVector(Vector3.up * pared.alto)).y);
        float basePared = centro.y;
        if (Mathf.Abs(basePared) > ToleranciaAltura || basePared + alturaPared < AlturaSenal
            || basePared > pasillo.altura)
            return false;

        return true;
    }

    private static List<NodoHabitacionSenalizacion> CrearNodosHabitaciones(PisoConfig piso)
    {
        List<NodoHabitacionSenalizacion> resultado = new List<NodoHabitacionSenalizacion>();
        HabitacionConfig[] encontradas = piso.GetComponentsInChildren<HabitacionConfig>(true);
        foreach (HabitacionConfig habitacion in encontradas)
        {
            if (habitacion == null || !habitacion.gameObject.activeInHierarchy)
                continue;

            float alturaLocal = piso.transform.InverseTransformPoint(habitacion.transform.position).y;
            if (Mathf.Abs(alturaLocal) > ToleranciaAltura)
                continue;

            NodoHabitacionSenalizacion nodo = new NodoHabitacionSenalizacion
            {
                habitacion = habitacion
            };
            AgregarParedHabitacion(nodo, habitacion.paredFrontal);
            AgregarParedHabitacion(nodo, habitacion.paredTrasera);
            AgregarParedHabitacion(nodo, habitacion.paredIzquierda);
            AgregarParedHabitacion(nodo, habitacion.paredDerecha);
            resultado.Add(nodo);
        }

        return resultado;
    }

    private static void AgregarParedHabitacion(NodoHabitacionSenalizacion nodo, Transform transformPared)
    {
        if (nodo == null || transformPared == null)
            return;

        ParedConfig pared = transformPared.GetComponent<ParedConfig>();
        if (pared != null && pared.gameObject.activeInHierarchy && !nodo.paredes.Contains(pared))
            nodo.paredes.Add(pared);
    }

    private static void PropagarPuntosPorHabitaciones(
        PisoConfig piso,
        List<PasilloConfig> pasillos,
        List<NodoHabitacionSenalizacion> habitaciones,
        PasilloConfig veredaEntrada)
    {
        if (habitaciones == null || habitaciones.Count == 0)
            return;

        Queue<NodoHabitacionSenalizacion> cola = new Queue<NodoHabitacionSenalizacion>();
        foreach (NodoHabitacionSenalizacion nodo in habitaciones)
        {
            bool conectadaAlPasillo = false;

            // En el primer piso, las habitaciones con puerta hacia la vereda
            // entran como orígenes de la primera ronda de propagación.
            if (piso.esPrimerPiso && veredaEntrada != null
                && veredaEntrada.gameObject.activeInHierarchy && EstaEnEstePiso(piso, veredaEntrada))
            {
                foreach (ParedConfig pared in nodo.paredes)
                {
                    if (pared.cantidadPuertas <= 0 || !ParedAdyacenteYParalela(veredaEntrada, pared))
                        continue;

                    AgregarPuntosDePuerta(nodo.puntosDeEvacuacion, pared, piso.transform.up);
                    AgregarParedesLaterales(nodo, pared, piso.transform.up);
                    conectadaAlPasillo = true;
                }
            }

            foreach (ParedConfig pared in nodo.paredes)
            {
                if (pared.cantidadPuertas <= 0)
                    continue;

                foreach (PasilloConfig pasillo in pasillos)
                {
                    if (!ParedAdyacenteYParalela(pasillo, pared))
                        continue;

                    AgregarPuntosDePuerta(nodo.puntosDeEvacuacion, pared, piso.transform.up);
                    AgregarParedesLaterales(nodo, pared, piso.transform.up);
                    conectadaAlPasillo = true;
                }
            }

            if (conectadaAlPasillo && nodo.puntosDeEvacuacion.Count > 0)
                cola.Enqueue(nodo);
        }

        Dictionary<ParedConfig, List<NodoHabitacionSenalizacion>> habitacionesPorPared =
            new Dictionary<ParedConfig, List<NodoHabitacionSenalizacion>>();
        foreach (NodoHabitacionSenalizacion nodo in habitaciones)
        {
            foreach (ParedConfig pared in nodo.paredes)
            {
                if (pared.cantidadPuertas <= 0)
                    continue;

                if (!habitacionesPorPared.TryGetValue(pared, out List<NodoHabitacionSenalizacion> propietarias))
                {
                    propietarias = new List<NodoHabitacionSenalizacion>(2);
                    habitacionesPorPared.Add(pared, propietarias);
                }
                propietarias.Add(nodo);
            }
        }

        HashSet<NodoHabitacionSenalizacion> visitadas = new HashSet<NodoHabitacionSenalizacion>();
        while (cola.Count > 0)
        {
            NodoHabitacionSenalizacion actual = cola.Dequeue();
            if (actual == null || !visitadas.Add(actual))
                continue;

            foreach (ParedConfig pared in actual.paredes)
            {
                if (pared.cantidadPuertas <= 0
                    || !habitacionesPorPared.TryGetValue(pared, out List<NodoHabitacionSenalizacion> vecinas))
                    continue;

                foreach (NodoHabitacionSenalizacion vecina in vecinas)
                {
                    if (vecina == actual || visitadas.Contains(vecina))
                        continue;

                    // El punto de la puerta se registra en la habitación siguiente, no en la actual.
                    AgregarPuntosDePuerta(vecina.puntosDeEvacuacion, pared, piso.transform.up);
                    AgregarParedesLaterales(vecina, pared, piso.transform.up);
                    cola.Enqueue(vecina);
                }
            }
        }
    }

    private static void AgregarPuntosDePuerta(List<Transform> puntos, ParedConfig pared, Vector3 ejeArriba)
    {
        if (puntos == null || pared == null)
            return;

        if (pared.cantidadPuertas >= 1)
        {
            PuertaConfig puerta = ObtenerPuerta(pared, 1);
            if (puerta != null)
                AgregarPuntoUnico(puntos, puerta.transform, ejeArriba);
        }

        if (pared.cantidadPuertas >= 2)
        {
            PuertaConfig puerta = ObtenerPuerta(pared, 2);
            if (puerta != null)
                AgregarPuntoUnico(puntos, puerta.transform, ejeArriba);
        }
    }

    private static PuertaConfig ObtenerPuerta(ParedConfig pared, int indice)
    {
        PuertaConfig puerta = indice == 1 ? pared.puerta1 : pared.puerta2;
        if (puerta != null)
            return puerta;

        string nombre = indice == 1 ? "Puerta_1" : "Puerta_2";
        Transform transformPuerta = pared.transform.Find(nombre);
        if (transformPuerta == null && indice == 1)
            transformPuerta = pared.transform.Find("ParedPuerta");
        return transformPuerta != null ? transformPuerta.GetComponent<PuertaConfig>() : null;
    }

    private static void AgregarParedesLaterales(
        NodoHabitacionSenalizacion nodo,
        ParedConfig paredPuerta,
        Vector3 ejeArriba)
    {
        if (nodo == null || paredPuerta == null)
            return;

        Vector3 ejePuerta = Vector3.ProjectOnPlane(paredPuerta.transform.right, ejeArriba).normalized;
        foreach (ParedConfig pared in nodo.paredes)
        {
            if (pared == paredPuerta)
                continue;

            Vector3 ejePared = Vector3.ProjectOnPlane(pared.transform.right, ejeArriba).normalized;
            if (Mathf.Abs(Vector3.Dot(ejePuerta, ejePared)) > 0.1f)
                continue;

            if (!nodo.paredesSenalizacion.Contains(pared))
                nodo.paredesSenalizacion.Add(pared);
        }
    }

    private static void AgregarPuntoUnico(List<Transform> puntos, Transform punto, Vector3 ejeArriba)
    {
        if (puntos == null || punto == null)
            return;

        foreach (Transform existente in puntos)
        {
            if (existente == null)
                continue;
            if (existente == punto)
                return;

            Vector3 diferencia = Vector3.ProjectOnPlane(existente.position - punto.position, ejeArriba);
            if (diferencia.sqrMagnitude <= 0.0001f)
                return;
        }

        puntos.Add(punto);
    }

    private static void CrearSenales(PisoConfig piso, List<PasilloConfig> pasillos, GameObject prefabSenal)
    {
        foreach (PasilloConfig pasillo in pasillos)
        {
            if (pasillo.PuntosDeEvacuacion.Count == 0)
                continue;

            List<GrupoSenalesEmpatadas> gruposEmpatados = new List<GrupoSenalesEmpatadas>();
            foreach (ParedConfig pared in pasillo.ParedesSenalizacion)
            {
                if (pared == null)
                    continue;

                Vector3 haciaPasillo = ObtenerDireccionHaciaPasillo(piso.transform, pasillo, pared);
                if (haciaPasillo.sqrMagnitude < 0.5f)
                    continue;

                string nombre = PrefijoSenal + pasillo.name + "_" + pared.name;
                SenalEvacuacionConfig configuracion = CrearSenalEnPared(
                    piso, pared, prefabSenal, nombre, haciaPasillo, pasillo.PuntosDeEvacuacion,
                    0f, out Transform primerDestino, out Transform segundoDestino,
                    out float distanciaPrimerDestino, out float distanciaSegundoDestino);
                if (configuracion == null || primerDestino == null)
                    continue;

                bool hayEmpate = segundoDestino != null
                    && Mathf.Abs(distanciaPrimerDestino - distanciaSegundoDestino) <= ToleranciaEmpateDistancia;
                if (hayEmpate)
                    AgregarSenalAlGrupo(gruposEmpatados, primerDestino, segundoDestino, configuracion);
            }

            DistribuirSenalesEmpatadas(gruposEmpatados, piso.transform.up);
        }
    }

    private static void CrearSenalesHabitaciones(
        PisoConfig piso,
        List<NodoHabitacionSenalizacion> habitaciones,
        GameObject prefabSenal)
    {
        foreach (NodoHabitacionSenalizacion nodo in habitaciones)
        {
            if (nodo == null || nodo.puntosDeEvacuacion.Count == 0
                || nodo.paredesSenalizacion.Count == 0)
                continue;

            List<GrupoSenalesEmpatadas> gruposEmpatados = new List<GrupoSenalesEmpatadas>();
            bool separarParedUnica = false;
            ParedConfig paredUnica = null;
            Vector3 direccionHabitacionUnica = Vector3.zero;

            if (nodo.paredesSenalizacion.Count == 1)
            {
                paredUnica = nodo.paredesSenalizacion[0];
                direccionHabitacionUnica = ObtenerDireccionHaciaHabitacion(
                    piso.transform, nodo.habitacion, paredUnica);
                Vector3 posicionCentro = ObtenerPosicionSenalEnPared(
                    paredUnica, direccionHabitacionUnica, 0f);
                ObtenerDosPuntosMasCercanos(posicionCentro, nodo.puntosDeEvacuacion,
                    piso.transform.up, out Transform primero, out Transform segundo,
                    out float distanciaPrimera, out float distanciaSegunda);
                separarParedUnica = primero != null && segundo != null
                    && Mathf.Abs(distanciaPrimera - distanciaSegunda) <= ToleranciaEmpateDistancia;
            }

            if (separarParedUnica)
            {
                // En una única pared se separan las señales 2 m a cada lado del centro.
                SenalEvacuacionConfig senalIzquierda = CrearSenalEnPared(
                    piso, paredUnica, prefabSenal,
                    PrefijoSenal + "Habitacion_" + nodo.habitacion.name + "_" + paredUnica.name + "_Izquierda",
                    direccionHabitacionUnica, nodo.puntosDeEvacuacion, -2f,
                    out Transform destinoIzquierda, out Transform segundoDestinoIzquierda,
                    out float distanciaIzquierda, out float segundaDistanciaIzquierda);
                SenalEvacuacionConfig senalDerecha = CrearSenalEnPared(
                    piso, paredUnica, prefabSenal,
                    PrefijoSenal + "Habitacion_" + nodo.habitacion.name + "_" + paredUnica.name + "_Derecha",
                    direccionHabitacionUnica, nodo.puntosDeEvacuacion, 2f,
                    out Transform destinoDerecha, out Transform segundoDestinoDerecha,
                    out float distanciaDerecha, out float segundaDistanciaDerecha);

                if (senalIzquierda != null && destinoIzquierda != null && segundoDestinoIzquierda != null
                    && Mathf.Abs(distanciaIzquierda - segundaDistanciaIzquierda) <= ToleranciaEmpateDistancia)
                    AgregarSenalAlGrupo(gruposEmpatados, destinoIzquierda, segundoDestinoIzquierda, senalIzquierda);
                if (senalDerecha != null && destinoDerecha != null && segundoDestinoDerecha != null
                    && Mathf.Abs(distanciaDerecha - segundaDistanciaDerecha) <= ToleranciaEmpateDistancia)
                    AgregarSenalAlGrupo(gruposEmpatados, destinoDerecha, segundoDestinoDerecha, senalDerecha);

                DistribuirSenalesEmpatadas(gruposEmpatados, piso.transform.up);
                continue;
            }

            foreach (ParedConfig pared in nodo.paredesSenalizacion)
            {
                if (pared == null)
                    continue;

                Vector3 haciaHabitacion = ObtenerDireccionHaciaHabitacion(
                    piso.transform, nodo.habitacion, pared);
                if (haciaHabitacion.sqrMagnitude < 0.5f)
                    continue;

                string nombre = PrefijoSenal + "Habitacion_" + nodo.habitacion.name + "_" + pared.name;
                SenalEvacuacionConfig configuracion = CrearSenalEnPared(
                    piso, pared, prefabSenal, nombre, haciaHabitacion,
                    nodo.puntosDeEvacuacion, 0f, out Transform primerDestino,
                    out Transform segundoDestino, out float distanciaPrimerDestino,
                    out float distanciaSegundoDestino);
                if (configuracion == null || primerDestino == null)
                    continue;

                bool hayEmpate = segundoDestino != null
                    && Mathf.Abs(distanciaPrimerDestino - distanciaSegundoDestino) <= ToleranciaEmpateDistancia;
                if (hayEmpate)
                    AgregarSenalAlGrupo(gruposEmpatados, primerDestino, segundoDestino, configuracion);
            }

            DistribuirSenalesEmpatadas(gruposEmpatados, piso.transform.up);
        }
    }

    private static SenalEvacuacionConfig CrearSenalEnPared(
        PisoConfig piso,
        ParedConfig pared,
        GameObject prefabSenal,
        string nombre,
        Vector3 direccionVista,
        List<Transform> puntos,
        float desplazamientoLargo,
        out Transform primerDestino,
        out Transform segundoDestino,
        out float distanciaPrimerDestino,
        out float distanciaSegundoDestino)
    {
        primerDestino = null;
        segundoDestino = null;
        distanciaPrimerDestino = float.PositiveInfinity;
        distanciaSegundoDestino = float.PositiveInfinity;
        if (piso == null || pared == null || prefabSenal == null || puntos == null
            || direccionVista.sqrMagnitude < 0.5f)
            return null;

        Transform existente = pared.transform.Find(nombre);
        GameObject instancia = existente != null
            ? existente.gameObject
            : Object.Instantiate(prefabSenal, pared.transform, false);
        instancia.name = nombre;
        instancia.SetActive(true);
        instancia.transform.SetPositionAndRotation(
            ObtenerPosicionSenalEnPared(pared, direccionVista, desplazamientoLargo),
            Quaternion.LookRotation(direccionVista.normalized, piso.transform.up));

        SenalEvacuacionConfig configuracion = instancia.GetComponent<SenalEvacuacionConfig>();
        if (configuracion == null)
            configuracion = instancia.GetComponentInChildren<SenalEvacuacionConfig>(true);
        if (configuracion == null)
            return null;

        ObtenerDosPuntosMasCercanos(instancia.transform.position, puntos, piso.transform.up,
            out primerDestino, out segundoDestino,
            out distanciaPrimerDestino, out distanciaSegundoDestino);
        if (primerDestino == null)
            return configuracion;

        int indiceMaterial = ObtenerIndiceFlecha(instancia.transform, primerDestino, piso.transform.up);
        configuracion.Configurar(indiceMaterial, primerDestino);
        return configuracion;
    }

    private static Vector3 ObtenerPosicionSenalEnPared(
        ParedConfig pared,
        Vector3 direccionVista,
        float desplazamientoLargo)
    {
        Vector3 normalizada = direccionVista.normalized;
        Vector3 mitadGrosorPared = pared.transform.TransformVector(
            new Vector3(0f, 0f, pared.grosor * 0.5f));
        float desplazamientoFueraPared = Mathf.Abs(
            Vector3.Dot(mitadGrosorPared, normalizada)) + 0.025f;
        return pared.transform.TransformPoint(new Vector3(0f, AlturaSenal, 0f))
            + pared.transform.right.normalized * desplazamientoLargo
            + normalizada * desplazamientoFueraPared;
    }

    private static Vector3 ObtenerDireccionHaciaHabitacion(
        Transform referencia,
        HabitacionConfig habitacion,
        ParedConfig pared)
    {
        if (referencia == null || habitacion == null || pared == null)
            return Vector3.zero;

        return Vector3.ProjectOnPlane(
            habitacion.transform.position - pared.transform.position,
            referencia.up).normalized;
    }

    private static Vector3 ObtenerDireccionHaciaPasillo(Transform referencia, PasilloConfig pasillo, ParedConfig pared)
    {
        Vector3 normal = Vector3.ProjectOnPlane(pasillo.transform.right, referencia.up).normalized;
        Vector3 desdePared = Vector3.ProjectOnPlane(
            pasillo.transform.position - pared.transform.position, referencia.up);
        float lado = Vector3.Dot(desdePared, normal);
        if (Mathf.Abs(lado) < 0.001f)
        {
            Vector3 paredEnPasillo = pasillo.transform.InverseTransformPoint(pared.transform.position);
            return paredEnPasillo.x >= 0f ? -normal : normal;
        }
        return lado > 0f ? normal : -normal;
    }

    private static void ObtenerDosPuntosMasCercanos(
        Vector3 posicion,
        List<Transform> puntos,
        Vector3 ejeArriba,
        out Transform primerPunto,
        out Transform segundoPunto,
        out float primeraDistancia,
        out float segundaDistancia)
    {
        primerPunto = null;
        segundoPunto = null;
        primeraDistancia = float.PositiveInfinity;
        segundaDistancia = float.PositiveInfinity;

        foreach (Transform punto in puntos)
        {
            if (punto == null)
                continue;

            Vector3 diferencia = Vector3.ProjectOnPlane(punto.position - posicion, ejeArriba);
            float distancia = diferencia.magnitude;
            if (distancia < primeraDistancia)
            {
                segundaDistancia = primeraDistancia;
                segundoPunto = primerPunto;
                primeraDistancia = distancia;
                primerPunto = punto;
            }
            else if (distancia < segundaDistancia)
            {
                segundaDistancia = distancia;
                segundoPunto = punto;
            }
        }
    }

    private static void AgregarSenalAlGrupo(
        List<GrupoSenalesEmpatadas> grupos,
        Transform primerPunto,
        Transform segundoPunto,
        SenalEvacuacionConfig senal)
    {
        GrupoSenalesEmpatadas grupo = null;
        foreach (GrupoSenalesEmpatadas existente in grupos)
        {
            if (existente.primerPunto == primerPunto && existente.segundoPunto == segundoPunto)
            {
                grupo = existente;
                break;
            }
        }

        if (grupo == null)
        {
            grupo = new GrupoSenalesEmpatadas
            {
                primerPunto = primerPunto,
                segundoPunto = segundoPunto
            };
            grupos.Add(grupo);
        }

        grupo.senales.Add(senal);
    }

    private static void DistribuirSenalesEmpatadas(
        List<GrupoSenalesEmpatadas> grupos,
        Vector3 ejeArriba)
    {
        foreach (GrupoSenalesEmpatadas grupo in grupos)
        {
            if (grupo == null || grupo.senales.Count == 0)
                continue;

            int cantidadParaPrimerPunto = (grupo.senales.Count + 1) / 2;
            for (int i = 0; i < grupo.senales.Count; i++)
            {
                SenalEvacuacionConfig senal = grupo.senales[i];
                if (senal == null)
                    continue;

                Transform destino = i < cantidadParaPrimerPunto
                    ? grupo.primerPunto
                    : grupo.segundoPunto;
                int indiceMaterial = ObtenerIndiceFlecha(senal.transform, destino, ejeArriba);
                senal.Configurar(indiceMaterial, destino);
            }
        }
    }

    private static int ObtenerIndiceFlecha(Transform senal, Transform destino, Vector3 ejeArriba)
    {
        if (senal == null || destino == null)
            return 0;

        Vector3 direccionAlDestino = Vector3.ProjectOnPlane(destino.position - senal.position, ejeArriba);
        // La orientación del prefab alinea la gráfica de las flechas con este eje.
        Vector3 derechaVisible = Vector3.Cross(senal.forward, ejeArriba).normalized;
        return Vector3.Dot(direccionAlDestino, derechaVisible) >= 0f ? 0 : 1;
    }
}
