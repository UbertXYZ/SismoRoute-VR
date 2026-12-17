using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using static UtilEditorJosue;

// Menu: SismoRoute > Josue > ESCENARIO COMPLETO.
// Prepara la escena del juego con TODO lo del equipo funcionando a la vez, para la demo:
//   edificio + sismo + escaleras que se derrumban (Uberto), TV/alarma (Jheeremy),
//   bloqueos aleatorios de fuego y rocas, fuegos apagables, extintores de cerca y senales (Josue).
//
// Trabaja sobre una COPIA en Assets/Advance/Josue/Escenas, asi que no toca la escena de Uberto.
public static class EscenarioCompletoJosue
{
    const string EscenaOriginal = "Assets/Advance/Uberto/Prueba01.unity";
    const string Carpeta = Raiz + "/Escenas";
    const string EscenaDemo = Carpeta + "/EscenarioCompleto.unity";

    [MenuItem("SismoRoute/Josue/ESCENARIO COMPLETO/1 - Crear escenario de demo (copia de Prueba01)")]
    public static void Crear()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EscenaOriginal) == null)
        {
            EditorUtility.DisplayDialog("Escenario completo", "No se encontro " + EscenaOriginal + ".\nHaz pull de main.", "OK");
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EscenaDemo) != null &&
            !EditorUtility.DisplayDialog("Escenario completo",
                "Ya existe " + EscenaDemo + ".\n¿Rehacerlo desde la escena actual de Uberto?", "Rehacer", "Solo abrirlo"))
        {
            EditorSceneManager.OpenScene(EscenaDemo);
            Preparar();
            return;
        }

        AsegurarCarpeta(Carpeta);
        AssetDatabase.DeleteAsset(EscenaDemo);
        AssetDatabase.CopyAsset(EscenaOriginal, EscenaDemo);
        EditorSceneManager.OpenScene(EscenaDemo);
        Preparar();
    }

    [MenuItem("SismoRoute/Josue/ESCENARIO COMPLETO/2 - Preparar la escena abierta")]
    public static void Preparar()
    {
        var escena = EditorSceneManager.GetActiveScene();
        if (!escena.path.StartsWith(Raiz + "/"))
        {
            EditorUtility.DisplayDialog("Escenario completo",
                "Esta escena no esta en Assets/Advance/Josue.\n\nPara no modificar las escenas de tus companeros, usa primero\n" +
                "'1 - Crear escenario de demo', que trabaja sobre una copia.", "OK");
            return;
        }

        int senales = 0;
        // 1) Integrador: fuegos apagables + extintores solo de cerca (tambien en Play).
        var integrador = Object.FindFirstObjectByType<IntegradorEscenarioJosue>();
        if (integrador == null)
        {
            var go = new GameObject("SismoRoute_Josue");
            Undo.RegisterCreatedObjectUndo(go, "Integrador Josue");
            integrador = go.AddComponent<IntegradorEscenarioJosue>();
        }

        // 2) Generador de bloqueos aleatorios (fuego y rocas) por piso.
        var gen = Object.FindFirstObjectByType<GeneradorBloqueosAleatorios>();
        if (gen == null)
        {
            gen = integrador.gameObject.AddComponent<GeneradorBloqueosAleatorios>();
            gen.prefabFuego = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Advance/Jheeremy/Prefabs/fuego.prefab");
            gen.prefabRocas = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Advance/Jheeremy/Prefabs/bloqueo.prefab");
            if (gen.prefabFuego == null || gen.prefabRocas == null)
                Debug.LogWarning("[Josue] No se encontraron los prefabs de fuego/bloqueo de Jheeremy; asignalos a mano en el generador.");
        }

        // 3) Senales informativas junto a cada gabinete de extintor y en las salidas.
        senales = ColocarSenales();

        EditorSceneManager.MarkSceneDirty(escena);
        EditorSceneManager.SaveScene(escena);

        int fuegos = Object.FindObjectsByType<FuegoAlto>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int extintores = Object.FindObjectsByType<ExtintorJosue>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;
        int escaleras = Object.FindObjectsByType<BloqueoEscalera>(FindObjectsInactive.Include, FindObjectsSortMode.None).Length;

        Debug.Log("[Josue] ESCENARIO LISTO en " + escena.path +
                  "\n   fuegos en la escena: " + fuegos + " (seran apagables al dar Play)" +
                  "\n   extintores: " + extintores + " (solo se agarran de cerca)" +
                  "\n   escaleras que pueden derrumbarse: " + escaleras +
                  "\n   senales informativas colocadas: " + senales +
                  "\n   bloqueos aleatorios: se sortean al dar Play" +
                  "\n-> Dale Play. F8 inicia el sismo, F7 activa los bloqueos, F6 los vuelve a sortear.");
    }

    // Pone una senal de Extintor junto a cada gabinete y una de Salida en cada punto de encuentro.
    static int ColocarSenales()
    {
        int puestas = 0;
        var yaPuestas = new List<Vector3>();
        foreach (var t in Object.FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.name.StartsWith("Senal_") && (t.name.EndsWith("_Pared") || t.name.EndsWith("_Poste")))
                yaPuestas.Add(t.position);

        var senalExtintor = AssetDatabase.LoadAssetAtPath<GameObject>(
            GeneradorSenalesJosue.RutaPrefab(GeneradorSenalesJosue.Forma.Extintor, true));
        var senalSalida = AssetDatabase.LoadAssetAtPath<GameObject>(
            GeneradorSenalesJosue.RutaPrefab(GeneradorSenalesJosue.Forma.Salida, false));
        if (senalExtintor == null || senalSalida == null)
        {
            Debug.LogWarning("[Josue] Faltan los prefabs de senales. Crealos con SismoRoute > Josue > Senales > 1.");
            return 0;
        }

        var raiz = new GameObject("SenalesJosue").transform;
        Undo.RegisterCreatedObjectUndo(raiz.gameObject, "Senales Josue");

        // Una senal de "EXTINTOR" encima de cada gabinete.
        foreach (var caja in Object.FindObjectsByType<CajaExtintor>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            Vector3 pos = caja.transform.position + caja.transform.up * 1.95f;
            if (YaHay(yaPuestas, pos)) continue;
            var s = (GameObject)PrefabUtility.InstantiatePrefab(senalExtintor, raiz.gameObject.scene);
            s.transform.SetParent(raiz, true);
            s.transform.SetPositionAndRotation(pos, caja.transform.rotation);
            yaPuestas.Add(pos);
            puestas++;
        }

        // Una senal de "SALIDA" con poste en cada punto de encuentro.
        foreach (var fin in Object.FindObjectsByType<FinNivel>(FindObjectsSortMode.None))
        {
            Vector3 pos = fin.transform.position;
            if (YaHay(yaPuestas, pos)) continue;
            var s = (GameObject)PrefabUtility.InstantiatePrefab(senalSalida, raiz.gameObject.scene);
            s.transform.SetParent(raiz, true);
            s.transform.position = pos;
            // Mira hacia el edificio (el centro del mapa).
            Vector3 hacia = new Vector3(0f, pos.y, 0f) - pos; hacia.y = 0f;
            if (hacia.sqrMagnitude > 0.01f) s.transform.rotation = Quaternion.LookRotation(-hacia.normalized);
            yaPuestas.Add(pos);
            puestas++;
        }
        return puestas;
    }

    static bool YaHay(List<Vector3> puestas, Vector3 pos)
    {
        foreach (var p in puestas) if ((p - pos).sqrMagnitude < 1f) return true;
        return false;
    }

    [MenuItem("SismoRoute/Josue/ESCENARIO COMPLETO/3 - Poner este escenario en Build Settings")]
    public static void PonerEnBuild()
    {
        if (AssetDatabase.LoadAssetAtPath<SceneAsset>(EscenaDemo) == null)
        {
            EditorUtility.DisplayDialog("Build Settings", "Primero crea el escenario con la opcion 1.", "OK");
            return;
        }
        var lista = new List<EditorBuildSettingsScene>(EditorBuildSettings.scenes);
        foreach (var e in lista) if (e.path == EscenaDemo) { Debug.Log("[Josue] El escenario ya estaba en Build Settings."); return; }
        lista.Insert(0, new EditorBuildSettingsScene(EscenaDemo, true));
        EditorBuildSettings.scenes = lista.ToArray();
        Debug.Log("[Josue] " + EscenaDemo + " agregado como primera escena en Build Settings (File > Build Settings).");
    }
}
