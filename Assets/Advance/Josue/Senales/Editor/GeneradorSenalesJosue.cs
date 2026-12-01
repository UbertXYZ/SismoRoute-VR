using UnityEditor;
using UnityEngine;
using static UtilEditorJosue;

// Menu: SismoRoute > Josue > Senales. Crea los prefabs de las 5 senales oficiales usando las imagenes de
// Assets/Advance/Josue/Senales/Texturas (Senal_<Nombre>.png), en dos versiones:
//   Senal_<Nombre>_Pared : solo el cartel (para pegar en una pared). Pivote = centro del cartel.
//   Senal_<Nombre>_Poste : cartel + poste (para clavar en el suelo). Pivote = pie del poste.
// El frente (la imagen) mira hacia el lado -Z: la flecha azul del gizmo debe apuntar HACIA la pared.
public static class GeneradorSenalesJosue
{
    const string Base = Raiz + "/Senales";
    const string Mats = Base + "/Materiales";
    const string Texturas = Base + "/Texturas";
    const string Prefabs = Base + "/Prefabs";
    const float AlturaPoste = 2.0f;   // altura del centro del cartel en la version con poste
    const float AltoCartel = 0.5f;    // alto del cartel en metros (el ancho sale de la proporcion de la imagen)
    const float GrosorBorde = 0.03f;  // cuanto sobresale el contorno luminoso por cada lado

    // Brillo de la emision. Mas de 1 = luminoso; con Bloom activado ademas produce halo.
    const float intensidadBorde = 3.5f;
    const float intensidadCartel = 1.3f;

    public enum Forma { Botiquin, Extintor, RiesgoElectrico, ZonaSeguraSismos, Salida }

    [MenuItem("SismoRoute/Josue/Senales/1 - Crear prefabs de senales")]
    public static void CrearTodas()
    {
        int n = 0;
        foreach (Forma f in System.Enum.GetValues(typeof(Forma)))
        {
            if (Crear(f, true) != null) n++;
            if (Crear(f, false) != null) n++;
        }
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
        Debug.Log("[Josue] " + n + " prefabs de senales creados en " + Prefabs + " (arrastralos a la escena o usa SismoRoute > Josue > Colocar prefab seleccionado...).");
    }

    public static string RutaPrefab(Forma f, bool pared) => Prefabs + "/Senal_" + f + (pared ? "_Pared" : "_Poste") + ".prefab";
    static string RutaTextura(Forma f) => Texturas + "/Senal_" + f + ".png";

    // Color del contorno luminoso de cada senal (el mismo de la imagen).
    static Color ColorDe(Forma f)
    {
        switch (f)
        {
            case Forma.Botiquin:
            case Forma.Extintor: return new Color(1f, 0.12f, 0.12f);          // rojo
            case Forma.RiesgoElectrico: return new Color(1f, 0.85f, 0.05f);   // amarillo
            default: return new Color(0.15f, 1f, 0.45f);                      // verde
        }
    }

    // El cartel emite su propia imagen: se lee aunque el pasillo este a oscuras.
    static Material MaterialDe(Forma f, Texture2D tex) =>
        CrearMatEmisivo(Mats, "Senal_" + f, Color.white, intensidadCartel, tex);

    static GameObject Crear(Forma forma, bool pared)
    {
        string rutaTex = RutaTextura(forma);
        AssetDatabase.ImportAsset(rutaTex, ImportAssetOptions.ForceSynchronousImport);
        var tex = AssetDatabase.LoadAssetAtPath<Texture2D>(rutaTex);
        if (tex == null)
        {
            Debug.LogError("[Josue] Falta la imagen " + rutaTex + "; no se crea la senal " + forma + ".");
            return null;
        }

        float ancho = AltoCartel * tex.width / tex.height;
        var raiz = new GameObject("Senal_" + forma + (pared ? "_Pared" : "_Poste"));
        float y = pared ? 0f : AlturaPoste;

        if (!pared)
            Pieza(PrimitiveType.Cylinder, "Poste", raiz.transform, new Vector3(0, y / 2f, 0.04f),
                  new Vector3(0.05f, y / 2f, 0.05f), CrearMat(Mats, "SenalGris", new Color(0.35f, 0.35f, 0.35f)), null, true);

        // Contorno luminoso: un cubo un poco mas grande, justo detras del cartel, con material emisivo.
        // Sobresale 'GrosorBorde' por cada lado y se ve brillante aunque el pasillo este oscuro.
        var matBorde = CrearMatEmisivo(Mats, "SenalBorde_" + forma, ColorDe(forma), intensidadBorde);
        Pieza(PrimitiveType.Cube, "ContornoLuminoso", raiz.transform, new Vector3(0, y, 0.008f),
              new Vector3(ancho + GrosorBorde * 2f, AltoCartel + GrosorBorde * 2f, 0.012f), matBorde);

        // La imagen queda en la cara -Z (el frente). Se gira 180 grados sobre Z (el eje de frente) porque
        // el cubo la mostraba boca abajo; asi se ve derecha y el frente sigue siendo -Z.
        Pieza(PrimitiveType.Cube, "Cartel", raiz.transform, new Vector3(0, y, 0), new Vector3(ancho, AltoCartel, 0.02f),
              MaterialDe(forma, tex), new Vector3(0f, 0f, 180f));
        return GuardarPrefab(raiz, RutaPrefab(forma, pared));
    }
}
