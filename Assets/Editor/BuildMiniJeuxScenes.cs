using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Menus "Tools > Construire la scène Roulette" et "Tools > Construire la scène Blackjack" :
// recréent ces scènes en cubes et remplissent l'Inspector des scripts.
// (La machine à sous a son propre fichier : BuildSlotScene.cs)
public static class BuildMiniJeuxScenes
{
    static readonly Color bordeaux = new Color(0.48f, 0.04f, 0.04f);
    static readonly Color dore = new Color(0.95f, 0.80f, 0.30f);
    static readonly Color noir = new Color(0.12f, 0.05f, 0.06f);
    static readonly Color creme = new Color(0.95f, 0.91f, 0.85f);
    static readonly Color tapis = new Color(0.05f, 0.35f, 0.15f);

    [MenuItem("Tools/Construire la scène Roulette")]
    public static void ConstruireRoulette()
    {
        Scene scene = NouvelleScene("Assets/Scenes/Roulette.unity", "Roulette", new Vector3(0f, -0.3f, -10f));
        if (!scene.IsValid()) return;

        Cube("Mur", new Vector3(0f, 0f, 1.5f), new Vector3(24f, 14f, 0.2f), noir);
        Cube("Plateau", new Vector3(0f, 0.6f, 0.2f), new Vector3(6.4f, 6.4f, 0.2f), bordeaux);

        Roulette r = new GameObject("Roulette").AddComponent<Roulette>();
        GameObject centre = new GameObject("Centre cylindre");
        centre.transform.position = new Vector3(0f, 0.6f, 0f);
        r.centre = centre.transform;

        r.jauge = Cube("Jauge", new Vector3(0f, -3.2f, -0.3f), new Vector3(4f, 0.3f, 0.1f), dore).transform;
        Cube("Fond jauge", new Vector3(0f, -3.2f, -0.25f), new Vector3(4.1f, 0.4f, 0.05f), noir);
        r.info = Texte("Info", new Vector3(0f, -4.2f, -0.3f), new Vector2(9f, 1.2f), "", creme);
        r.gomme = CreerGomme(new Vector3(4.2f, -1.5f, -0.6f));

        Sauver(scene, "Assets/Scenes/Roulette.unity");
    }

    [MenuItem("Tools/Construire la scène Blackjack")]
    public static void ConstruireBlackjack()
    {
        Scene scene = NouvelleScene("Assets/Scenes/Blackjack.unity", "Blackjack", new Vector3(0f, -0.3f, -9f));
        if (!scene.IsValid()) return;

        Cube("Mur", new Vector3(0f, 0f, 1.5f), new Vector3(24f, 14f, 0.2f), noir);
        Cube("Table", new Vector3(0f, 0f, 0.2f), new Vector3(9f, 5.4f, 0.2f), tapis);

        Blackjack b = new GameObject("Blackjack").AddComponent<Blackjack>();
        b.ancreCroupier = new GameObject("Cartes croupier").transform;
        b.ancreCroupier.position = new Vector3(-3.2f, 1.3f, -0.1f);
        b.ancreJoueur = new GameObject("Cartes joueur").transform;
        b.ancreJoueur.position = new Vector3(-3.2f, -1.1f, -0.1f);

        b.totalCroupier = Texte("Total croupier", new Vector3(2.9f, 1.3f, -0.1f), new Vector2(2.6f, 0.6f), "", creme);
        b.totalJoueur = Texte("Total joueur", new Vector3(2.9f, -1.1f, -0.1f), new Vector2(2.6f, 0.6f), "", creme);
        b.info = Texte("Info", new Vector3(0f, -3.5f, -0.3f), new Vector2(9f, 1.2f), "", creme);
        b.gomme = CreerGomme(new Vector3(5.2f, 0f, -0.6f));

        Sauver(scene, "Assets/Scenes/Blackjack.unity");
    }

    // ---------- Outils ----------

    static Scene NouvelleScene(string chemin, string nom, Vector3 positionCamera)
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return default;
        if (System.IO.File.Exists(chemin) &&
            !EditorUtility.DisplayDialog("Scène " + nom, nom + ".unity existe déjà. La remplacer ?", "Remplacer", "Annuler"))
            return default;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);
        Camera cam = Camera.main;
        cam.transform.position = positionCamera;
        cam.transform.rotation = Quaternion.identity; // regarde vers +Z, droit devant
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = noir;
        return scene;
    }

    static void Sauver(Scene scene, string chemin)
    {
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, chemin);
        Debug.Log("Scène construite : " + chemin);
    }

    static Gomme CreerGomme(Vector3 position)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Gomme";
        go.transform.position = position;
        go.transform.localScale = new Vector3(0.9f, 0.45f, 0.5f);
        Gomme g = go.AddComponent<Gomme>();
        g.bulle = Texte("Bulle gomme", position + new Vector3(0f, 0.8f, 0f), new Vector2(2.4f, 0.7f), "", dore);
        return g;
    }

    static GameObject Cube(string nom, Vector3 position, Vector3 taille, Color couleur)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = nom;
        Object.DestroyImmediate(cube.GetComponent<Collider>());
        cube.transform.position = position;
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
