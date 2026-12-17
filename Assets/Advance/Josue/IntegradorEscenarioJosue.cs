using System.Collections;
using System.Text;
using UnityEngine;

// Pon este componente UNA VEZ en cualquier escena del juego (por ejemplo en un objeto vacio
// llamado "SismoRoute_Josue") y deja lista toda la parte de Josue, sin tocar las escenas
// ni los prefabs de los companeros:
//
//   1. Hace APAGABLES todos los fuegos de la escena (los de Jheeremy y los que cree el generador),
//      para que el extintor sirva de verdad.
//   2. Se asegura de que todos los extintores solo se puedan agarrar de cerca.
//   3. Avisa por consola de lo que encontro, para comprobar en la demo que todo esta activo.
//
// Es util porque la escena principal del edificio trae los fuegos y los extintores ya colocados,
// pero sin estos anadidos.
[DisallowMultipleComponent]
public class IntegradorEscenarioJosue : MonoBehaviour
{
    [Header("Que activar")]
    [Tooltip("Agrega FuegoApagable a cada fuego de la escena que no lo tenga.")]
    public bool hacerLosFuegosApagables = true;
    [Tooltip("Agrega el filtro de 'solo se agarra de cerca' a cada extintor que no lo tenga.")]
    public bool extintoresSoloDeCerca = true;
    [Tooltip("Distancia maxima (m) de la mano al extintor.")]
    [Min(0.05f)] public float distanciaDeAgarre = 0.35f;

    [Header("Fuegos que aparecen despues")]
    [Tooltip("Vuelve a revisar cada X segundos, por si se crean fuegos durante la partida. 0 = no revisar.")]
    [Min(0f)] public float revisarCada = 3f;

    [Header("Informe")]
    [Tooltip("Escribe en la consola un resumen al empezar (util para la demo).")]
    public bool mostrarResumen = true;

    int _fuegos, _extintores;

    void Awake()
    {
        Integrar();
        if (mostrarResumen) Debug.Log(Resumen());
    }

    void OnEnable()
    {
        if (revisarCada > 0f) StartCoroutine(Revisar());
    }

    IEnumerator Revisar()
    {
        var espera = new WaitForSeconds(revisarCada);
        while (true)
        {
            yield return espera;
            Integrar();
        }
    }

    // Recorre la escena y completa lo que falte. Es seguro llamarlo varias veces.
    public void Integrar()
    {
        if (hacerLosFuegosApagables)
        {
            foreach (var f in FindObjectsByType<FuegoAlto>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (f == null || f.GetComponent<FuegoApagable>() != null) continue;
                f.gameObject.AddComponent<FuegoApagable>();
                _fuegos++;
            }
        }

        if (extintoresSoloDeCerca)
        {
            foreach (var e in FindObjectsByType<ExtintorJosue>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (e == null) continue;
                var filtro = e.GetComponent<AgarreSoloDeCercaJosue>();
                if (filtro == null) { filtro = e.gameObject.AddComponent<AgarreSoloDeCercaJosue>(); _extintores++; }
                filtro.distanciaMaxima = distanciaDeAgarre;
            }
        }
    }

    public string Resumen()
    {
        var s = new StringBuilder();
        s.Append("[SismoRoute Josue] escenario integrado -> ");
        s.Append("fuegos apagables: ").Append(FindObjectsByType<FuegoApagable>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        s.Append(" (").Append(_fuegos).Append(" activados aqui)");
        s.Append(" | extintores: ").Append(FindObjectsByType<ExtintorJosue>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length);
        s.Append(" (").Append(_extintores).Append(" ajustados a 'solo de cerca')");
        var gen = FindFirstObjectByType<GeneradorBloqueosAleatorios>();
        s.Append(" | generador de bloqueos: ").Append(gen != null ? "SI" : "no hay");
        return s.ToString();
    }

    void OnGUI()
    {
        if (!mostrarResumen || !Application.isEditor) return;
        GUI.Label(new Rect(10, Screen.height - 130, 900, 20), Resumen());
    }
}
