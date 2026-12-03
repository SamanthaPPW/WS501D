using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Menu "Tools > Construire la scène Slot" :
// recrée la scène Slot en cubes (machine, 3 rouleaux, gomme, barre du quitte ou double)
// et remplit l'Inspector de SlotMachine. Les créas remplaceront les cubes au fur et à mesure.
public static class BuildSlotScene
{
    const string cheminScene = "Assets/Scenes/Slot.unity";

    [MenuItem("Tools/Construire la scène Slot")]
    public static void Construire()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (System.IO.File.Exists(cheminScene) &&
            !EditorUtility.DisplayDialog("Scène Slot", "Slot.unity existe déjà. La remplacer ?", "Remplacer", "Annuler"))
            return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        Camera cam = Camera.main;
        cam.transform.position = new Vector3(0f, 0.2f, -7.5f);
        cam.transform.rotation = Quaternion.LookRotation(new Vector3(0f, 0.2f, 0f) - cam.transform.position);
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.12f, 0.05f, 0.18f);

        // Fond et machine
        Cube("Mur", null, new Vector3(0f, 0f, 1.5f), new Vector3(20f, 12f, 0.2f), new Color(0.2f, 0.08f, 0.3f));
        Cube("Machine", null, new Vector3(0f, 0f, 0f), new Vector3(4.2f, 3.4f, 1f), new Color(0.6f, 0.05f, 0.1f));
        Texte("Titre", new Vector3(0f, 1.45f, -0.55f), new Vector2(4f, 0.45f), "MACHINE À SOUS", Color.yellow);

        // 3 rouleaux : un cadre blanc + un texte de 3 lignes
        GameObject machineGo = new GameObject("SlotMachine");
        SlotMachine slot = machineGo.AddComponent<SlotMachine>();
        for (int r = 0; r < 3; r++)
        {
            float x = (r - 1) * 1.25f;
            GameObject cadre = Cube("Rouleau " + (r + 1), null, new Vector3(x, 0.2f, -0.55f), new Vector3(1.1f, 2f, 0.1f), Color.white);
            slot.cadres[r] = cadre.GetComponent<Renderer>();
            slot.rouleaux[r] = Texte("Texte rouleau " + (r + 1), new Vector3(x, 0.2f, -0.62f), new Vector2(1.05f, 1.9f), "7\n7\n7", Color.black);
        }
        // Ligne gagnante
        Cube("Ligne gagnante", null, new Vector3(0f, 0.2f, -0.61f), new Vector3(3.9f, 0.03f, 0.01f), Color.red);

        slot.info = Texte("Info", new Vector3(0f, -2.3f, -0.6f), new Vector2(7f, 1.1f), "", Color.white);

        // La gomme, posée à droite de la machine, avec sa bulle
        GameObject gommeGo = Cube("Gomme", null, new Vector3(3.1f, -1.2f, -0.8f), new Vector3(0.9f, 0.45f, 0.5f), new Color(1f, 0.65f, 0.78f));
        Object.DestroyImmediate(gommeGo.GetComponent<Couleur>()); // la gomme gère sa couleur elle-même
        Gomme gomme = gommeGo.AddComponent<Gomme>();
        gomme.bulle = Texte("Bulle gomme", new Vector3(3.1f, -0.4f, -0.8f), new Vector2(2.4f, 0.7f), "", Color.white);
        slot.gomme = gomme;

        // Barre du quitte ou double (cachée par défaut)
        GameObject barre = Cube("Barre double", null, new Vector3(0f, 2.3f, -0.6f), new Vector3(4f, 0.25f, 0.1f), new Color(0.3f, 0.3f, 0.3f));
        GameObject zone = Cube("Zone verte", barre.transform, Vector3.zero, Vector3.one, new Color(0.1f, 0.9f, 0.2f));
        zone.transform.localPosition = new Vector3(0f, 0f, -0.55f);
        zone.transform.localScale = new Vector3(0.3f, 1.2f, 0.1f);
        GameObject curseur = Cube("Curseur", barre.transform, Vector3.zero, Vector3.one, Color.white);
        curseur.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        curseur.transform.localScale = new Vector3(0.02f, 2f, 1.5f);
        slot.barreDouble = barre.transform;
        slot.zoneDouble = zone.transform;
        slot.curseurDouble = curseur.transform;

        PreparationBorne.AjouterInterfaceAnatidae(scene);   // bouton blanc, retour après 60 s, saisie du score
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, cheminScene);
        Debug.Log("Scène Slot construite : " + cheminScene);
    }

    static GameObject Cube(string nom, Transform parent, Vector3 position, Vector3 taille, Color couleur)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = nom;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        if (parent != null) cube.transform.SetParent(parent, false);
        cube.transform.localPosition = position;
        cube.transform.localScale = taille;
        cube.AddComponent<Couleur>().couleur = couleur;
        return cube;
    }

    static TextMeshPro Texte(string nom, Vector3 position, Vector2 taille, string contenu, Color couleur)
    {
        GameObject go = new GameObject(nom);
        go.transform.position = position;
        TextMeshPro t = go.AddComponent<TextMeshPro>();
        t.text = contenu;
        t.rectTransform.sizeDelta = taille;
        t.alignment = TextAlignmentOptions.Center;
        t.color = couleur;
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.5f;
        t.fontSizeMax = 6f;
        t.richText = true;
        return t;
    }
}
