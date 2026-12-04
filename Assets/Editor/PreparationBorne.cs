using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

// Préparation du jeu pour la borne Anatidae :
// - le prefab AnatidaeInterface dans chaque scène (bouton blanc / Échap, retour après 60 s, saisie du score) ;
// - le prefab AttractMode dans chaque scène (démonstration après 20 s sans entrée, délai réglable sur le prefab) ;
// - les réglages du build WebGL ;
// - la copie de thumbnail.png dans le build (Unity ne copie pas le thumbnail.png d'un template).
public class PreparationBorne : IPostprocessBuildWithReport
{
    public const string cheminPrefab = "Assets/Anatidae/Prefabs/AnatidaeInterface.prefab";
    public const string cheminPrefabAttract = "Assets/Prefabs/AttractMode.prefab";
    const string dossierTemplate = "Assets/WebGLTemplates/RageCasino";
    const string dossierBuild = "Builds/RageCasino";

    static readonly string[] scenesDuJeu =
    {
        "Assets/Scenes/Casino.unity",   // en premier : c'est la scène de démarrage
        "Assets/Scenes/Slot.unity",
        "Assets/Scenes/Roulette.unity",
        "Assets/Scenes/Blackjack.unity",
    };

    // Appelé par les générateurs de scènes (BuildCasinoScene, BuildSlotScene, BuildMiniJeuxScenes) avant la sauvegarde
    // (et l'attract mode, qui va avec : il s'appuie sur MenuManager et la saisie du score de l'interface)
    public static void AjouterInterfaceAnatidae(Scene scene)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(cheminPrefab);
        if (prefab == null) Debug.LogError("Prefab introuvable : " + cheminPrefab);
        else AjouterPrefab(scene, prefab);

        AjouterPrefab(scene, PrefabAttract());
    }

    static void AjouterPrefab(Scene scene, GameObject prefab)
    {
        foreach (GameObject racine in scene.GetRootGameObjects())
            if (PrefabUtility.GetCorrespondingObjectFromSource(racine) == prefab) return; // déjà là

        PrefabUtility.InstantiatePrefab(prefab, scene);
        EditorSceneManager.MarkSceneDirty(scene);
    }

    // Le prefab AttractMode, créé au premier besoin (sprites intégrés de Unity pour dessiner la gomme).
    // Le délai d'inactivité et la séquence se règlent ensuite dans son Inspector, pour toutes les scènes.
    public static GameObject PrefabAttract()
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(cheminPrefabAttract);
        if (prefab != null) return prefab;

        if (!AssetDatabase.IsValidFolder("Assets/Prefabs")) AssetDatabase.CreateFolder("Assets", "Prefabs");
        GameObject go = new GameObject("AttractMode");
        AttractMode attract = go.AddComponent<AttractMode>();
        attract.spriteRond = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
        attract.spriteArrondi = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        prefab = PrefabUtility.SaveAsPrefabAsset(go, cheminPrefabAttract);
        Object.DestroyImmediate(go);
        Debug.Log("Prefab créé : " + cheminPrefabAttract);
        return prefab;
    }

    [MenuItem("Tools/Borne/Ajouter AnatidaeInterface et AttractMode aux scènes du jeu")]
    public static void AjouterAuxScenes()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        foreach (string chemin in scenesDuJeu)
        {
            Scene scene = EditorSceneManager.OpenScene(chemin, OpenSceneMode.Single);
            AjouterInterfaceAnatidae(scene);
            EditorSceneManager.SaveScene(scene);
        }
        EditorSceneManager.OpenScene(scenesDuJeu[0], OpenSceneMode.Single);
        Debug.Log("AnatidaeInterface et AttractMode présents dans les " + scenesDuJeu.Length + " scènes du jeu.");
    }

    [MenuItem("Tools/Borne/Appliquer les réglages du build WebGL")]
    public static void AppliquerReglages()
    {
        PlayerSettings.productName = "Casi-NO!";   // nom affiché ; le dossier / identifiant des scores reste RageCasino
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.defaultWebScreenWidth = 1920;
        PlayerSettings.defaultWebScreenHeight = 1080;
        PlayerSettings.WebGL.template = "PROJECT:RageCasino";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;

        EditorBuildSettingsScene[] liste = new EditorBuildSettingsScene[scenesDuJeu.Length];
        for (int i = 0; i < scenesDuJeu.Length; i++) liste[i] = new EditorBuildSettingsScene(scenesDuJeu[i], true);
        EditorBuildSettings.scenes = liste;

        AssetDatabase.SaveAssets();
        Debug.Log("Réglages borne appliqués (Casi-NO!, Gzip + fallback, splash off, template RageCasino, 4 scènes).");
    }

    [MenuItem("Tools/Borne/Construire le build WebGL (Builds/RageCasino)")]
    public static void Construire()
    {
        AppliquerReglages();
        BuildReport rapport = BuildPipeline.BuildPlayer(new BuildPlayerOptions
        {
            scenes = scenesDuJeu,
            locationPathName = dossierBuild,
            target = BuildTarget.WebGL,
            options = BuildOptions.None,
        });
        Debug.Log($"Build WebGL : {rapport.summary.result}, {rapport.summary.totalErrors} erreur(s), " +
                  $"{rapport.summary.totalSize / (1024f * 1024f):0.0} Mo -> {Path.GetFullPath(dossierBuild)}");
        if (Application.isBatchMode && rapport.summary.result != BuildResult.Succeeded) EditorApplication.Exit(1);
    }

    // --- Après le build : thumbnail.png (le format attendu par la borne) ---

    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL) return;
        string source = Path.Combine(dossierTemplate, "thumbnail.png");
        string destination = Path.Combine(report.summary.outputPath, "thumbnail.png");
        if (File.Exists(source)) File.Copy(source, destination, true);
        else Debug.LogWarning("thumbnail.png introuvable dans " + dossierTemplate);
    }
}
