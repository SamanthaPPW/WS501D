using System.IO;
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEditor.SceneManagement;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Préparation du jeu pour la borne Anatidae :
// - le prefab AnatidaeInterface dans chaque scène (bouton blanc / Échap, retour après 60 s, saisie du score) ;
// - le prefab AttractMode dans chaque scène (démonstration après 20 s sans entrée, délai réglable sur le prefab) ;
// - la lisibilité des écrans de score du prefab AnatidaeInterface (fond sombre, contraste fort, plus grand) ;
// - les réglages du build WebGL, dont le niveau de qualité "Borne" et le batching statique ;
// - la copie de thumbnail.png dans le build (Unity ne copie pas le thumbnail.png d'un template).
public class PreparationBorne : IPostprocessBuildWithReport
{
    public const string cheminPrefab = "Assets/Anatidae/Prefabs/AnatidaeInterface.prefab";
    public const string cheminPrefabAttract = "Assets/Prefabs/AttractMode.prefab";
    const string dossierTemplate = "Assets/WebGLTemplates/RageCasino";
    const string dossierBuild = "Builds/CasiNO";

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
        RendreScoresLisibles();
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
        PlayerSettings.productName = "Casi-NO!";   // nom affiché ; le dossier / identifiant des scores est CasiNO (= HighscoreManager.GameName)
        PlayerSettings.SplashScreen.show = false;
        PlayerSettings.defaultWebScreenWidth = 1920;
        PlayerSettings.defaultWebScreenHeight = 1080;
        PlayerSettings.WebGL.template = "PROJECT:RageCasino";
        PlayerSettings.WebGL.compressionFormat = WebGLCompressionFormat.Gzip;
        PlayerSettings.WebGL.decompressionFallback = true;
        BatchingWebGL(statique: true, dynamique: false);
        NiveauQualiteBorne();
        RendreScoresLisibles();

        EditorBuildSettingsScene[] liste = new EditorBuildSettingsScene[scenesDuJeu.Length];
        for (int i = 0; i < scenesDuJeu.Length; i++) liste[i] = new EditorBuildSettingsScene(scenesDuJeu[i], true);
        EditorBuildSettings.scenes = liste;

        AssetDatabase.SaveAssets();
        Debug.Log("Réglages borne appliqués (Casi-NO!, Gzip + fallback, splash off, template RageCasino, 4 scènes, " +
                  "qualité WebGL \"" + NomQualiteBorne + "\", batching statique, écrans de score lisibles).");
    }

    [MenuItem("Tools/Borne/Construire le build WebGL (Builds/CasiNO)")]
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

    // --- Performance sur la borne (i5-7200U, sans carte graphique, Firefox ESR, 1920x1080) ---

    public const string NomQualiteBorne = QualiteBorne.Nom;

    // Niveau de qualité dédié, utilisé par défaut en WebGL : 1 lumière par pixel, ombres dures, 1 cascade, distance courte.
    // (Avant : "High" en WebGL, 2 lumières par pixel, ombres douces, 2 cascades, distance 40.)
    [MenuItem("Tools/Borne/Créer le niveau de qualité Borne (WebGL)")]
    public static void NiveauQualiteBorne()
    {
        Object asset = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/QualitySettings.asset")[0];
        SerializedObject so = new SerializedObject(asset);
        SerializedProperty niveaux = so.FindProperty("m_QualitySettings");
        int index = -1;
        for (int i = 0; i < niveaux.arraySize; i++)
            if (niveaux.GetArrayElementAtIndex(i).FindPropertyRelative("name").stringValue == NomQualiteBorne) index = i;
        if (index < 0)
        {
            // Copie du niveau "Medium" (index 2), placée à la fin, puis réglée
            int source = Mathf.Min(2, niveaux.arraySize - 1);
            niveaux.InsertArrayElementAtIndex(source);
            niveaux.MoveArrayElement(source + 1, niveaux.arraySize - 1);
            index = niveaux.arraySize - 1;
        }
        SerializedProperty n = niveaux.GetArrayElementAtIndex(index);
        n.FindPropertyRelative("name").stringValue = NomQualiteBorne;
        Regler(n, "pixelLightCount", 1);
        Regler(n, "shadows", (int)ShadowQuality.HardOnly);
        Regler(n, "shadowResolution", (int)ShadowResolution.Medium);
        Regler(n, "shadowProjection", (int)ShadowProjection.StableFit);
        Regler(n, "shadowCascades", 1);
        Regler(n, "shadowDistance", 20f);
        Regler(n, "antiAliasing", 0);
        Regler(n, "softParticles", false);
        Regler(n, "realtimeReflectionProbes", false);
        Regler(n, "anisotropicTextures", (int)AnisotropicFiltering.Disable);
        Regler(n, "skinWeights", 2);
        Regler(n, "vSyncCount", 1);
        Regler(n, "particleRaycastBudget", 64);
        so.ApplyModifiedPropertiesWithoutUndo();

        // Niveau par défaut en WebGL
        so.Update();
        SerializedProperty parPlateforme = so.FindProperty("m_PerPlatformDefaultQuality");
        for (int i = 0; i < parPlateforme.arraySize; i++)
        {
            SerializedProperty e = parPlateforme.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("first").stringValue == "WebGL") e.FindPropertyRelative("second").intValue = index;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
        AssetDatabase.SaveAssets();
    }

    static void Regler(SerializedProperty niveau, string nom, int valeur)
    {
        SerializedProperty p = niveau.FindPropertyRelative(nom);
        if (p == null) { Debug.LogWarning("Qualité : réglage introuvable " + nom); return; }
        if (p.propertyType == SerializedPropertyType.Boolean) p.boolValue = valeur != 0; else p.intValue = valeur;
    }
    static void Regler(SerializedProperty niveau, string nom, float valeur)
    {
        SerializedProperty p = niveau.FindPropertyRelative(nom);
        if (p == null) { Debug.LogWarning("Qualité : réglage introuvable " + nom); return; }
        p.floatValue = valeur;
    }
    static void Regler(SerializedProperty niveau, string nom, bool valeur) => Regler(niveau, nom, valeur ? 1 : 0);

    // Batching statique (décor marqué static par les générateurs de scènes) ; le dynamique reste coupé :
    // le GPU instancing des matériaux de la Palette fait mieux, sans recalculer les meshes sur le processeur.
    static void BatchingWebGL(bool statique, bool dynamique)
    {
        Object reglages = Unsupported.GetSerializedAssetInterfaceSingleton("PlayerSettings");
        if (reglages == null) { Debug.LogWarning("PlayerSettings introuvables : batching non réglé"); return; }
        SerializedObject so = new SerializedObject(reglages);
        SerializedProperty liste = so.FindProperty("m_BuildTargetBatching");
        bool trouve = false;
        for (int i = 0; i < liste.arraySize; i++)
        {
            SerializedProperty e = liste.GetArrayElementAtIndex(i);
            if (e.FindPropertyRelative("m_BuildTarget").stringValue != "WebGL") continue;
            Regler(e, "m_StaticBatching", statique);
            Regler(e, "m_DynamicBatching", dynamique);
            trouve = true;
        }
        if (!trouve) Debug.LogWarning("Batching WebGL introuvable dans PlayerSettings");
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // --- Lisibilité des écrans de score (prefab AnatidaeInterface) ---
    // Sur la borne, la saisie du nom était blanche sur fond blanc. Ici : voile sombre plein écran derrière la saisie,
    // panneaux sombres opaques bordés d'or, titres dorés, textes blancs, le tout 1,5 fois plus grand (lisible à distance
    // sur l'écran 1920x1080). Les animations Fadein / Fadeout ne touchent qu'à l'alpha : les couleurs sont conservées.
    // Idempotent : appelé par les générateurs de scènes (AjouterInterfaceAnatidae) et par "Appliquer les réglages".
    static readonly Color fondPanneau = new Color(0.07f, 0.04f, 0.06f, 1f);
    static readonly Color fondCadre = new Color(0.14f, 0.09f, 0.11f, 1f);
    static readonly Color or = new Color(1f, 0.82f, 0.3f, 1f);
    static readonly Color blanc = new Color(1f, 1f, 1f, 1f);
    static readonly Color creme = new Color(0.95f, 0.91f, 0.85f, 1f);
    const float EchelleScores = 1.5f;
    const string NomVoile = "Voile sombre (lisibilité)";

    [MenuItem("Tools/Borne/Rendre les écrans de score lisibles (AnatidaeInterface)")]
    public static void RendreScoresLisibles()
    {
        GameObject racine = PrefabUtility.LoadPrefabContents(cheminPrefab);
        if (racine == null) { Debug.LogError("Prefab introuvable : " + cheminPrefab); return; }
        try
        {
            // Saisie du nom (aussi l'écran "Record de dette !!!" : même objet, seul le titre change)
            Transform saisie = racine.transform.Find("Highscore Input");
            if (saisie != null)
            {
                Voile(saisie);
                Transform panneau = saisie.Find("Panel");
                if (panneau != null)
                {
                    Panneau(panneau, fondPanneau);
                    Texte(panneau.Find("Title"), or, true);
                    Texte(panneau.Find("Score"), blanc, true);
                    Texte(panneau.Find("Nametag"), creme, false);
                    Texte(panneau.Find("Name"), blanc, true);
                    Image cadreLettres = Img(panneau.Find("Viewport"));
                    if (cadreLettres != null) cadreLettres.color = new Color(0f, 0f, 0f, cadreLettres.color.a);
                    Image curseur = Img(panneau.Find("Panel"));   // la case de la lettre choisie
                    if (curseur != null) curseur.color = new Color(or.r, or.g, or.b, curseur.color.a);
                    foreach (TMP_Text t in panneau.Find("Viewport") != null ? panneau.Find("Viewport").GetComponentsInChildren<TMP_Text>(true) : new TMP_Text[0])
                        t.color = new Color(1f, 1f, 1f, t.color.a);
                    // "Record de dette !!!" est plus long que "Nouveau record !!!" : une ligne, taille ajustée à la largeur
                    TMP_Text titre = Tmp(panneau.Find("Title"));
                    if (titre != null)
                    {
                        titre.rectTransform.sizeDelta = new Vector2(470f, titre.rectTransform.sizeDelta.y);
                        titre.textWrappingMode = TextWrappingModes.NoWrap;
                        titre.enableAutoSizing = true;
                        titre.fontSizeMax = 48f;
                        titre.fontSizeMin = 30f;
                    }
                }
            }

            // Tableau des highscores
            Transform ecran = racine.transform.Find("Highscore/HighscoreScreen/Panel");
            if (ecran != null)
            {
                Panneau(ecran, fondPanneau);
                Texte(ecran.Find("Title"), or, true);
                Image vue = Img(ecran.Find("Viewport"));
                if (vue != null) { vue.sprite = null; vue.type = Image.Type.Simple; vue.color = fondCadre; }   // sert aussi de masque : reste opaque
                TMP_Text titreTableau = Tmp(ecran.Find("Title"));
                if (titreTableau != null)
                {
                    titreTableau.rectTransform.sizeDelta = new Vector2(340f, titreTableau.rectTransform.sizeDelta.y);
                    titreTableau.textWrappingMode = TextWrappingModes.NoWrap;   // "Highscores" sur une ligne, même en gras
                }
                foreach (TMP_Text t in ecran.GetComponentsInChildren<TMP_Text>(true))
                    if (t.name != "Title") t.color = blanc;
            }
            PrefabUtility.SaveAsPrefabAsset(racine, cheminPrefab);
        }
        finally { PrefabUtility.UnloadPrefabContents(racine); }

        // Lignes du tableau (prefab HighscoreEntry) : blanc, nom en crème
        const string cheminEntree = "Assets/Anatidae/Prefabs/HighscoreEntry.prefab";
        GameObject entree = PrefabUtility.LoadPrefabContents(cheminEntree);
        if (entree != null)
        {
            try
            {
                foreach (TMP_Text t in entree.GetComponentsInChildren<TMP_Text>(true)) t.color = t.name == "Score" ? or : blanc;
                PrefabUtility.SaveAsPrefabAsset(entree, cheminEntree);
            }
            finally { PrefabUtility.UnloadPrefabContents(entree); }
        }
    }

    // Voile noir plein écran derrière la saisie (premier enfant : dessiné en dessous du panneau)
    static void Voile(Transform saisie)
    {
        Transform voile = saisie.Find(NomVoile);
        if (voile == null)
        {
            voile = new GameObject(NomVoile, typeof(RectTransform), typeof(CanvasRenderer), typeof(Image)).transform;
            voile.SetParent(saisie, false);
        }
        voile.SetAsFirstSibling();
        RectTransform rt = (RectTransform)voile;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = new Vector2(4000f, 3000f);   // "Highscore Input" n'a pas de taille : on déborde largement de l'écran
        Image im = voile.GetComponent<Image>();
        im.color = new Color(0f, 0f, 0f, 0.85f);
        im.raycastTarget = false;
    }

    static void Panneau(Transform t, Color couleur)
    {
        Image im = Img(t);
        if (im == null) return;
        // Le sprite d'origine (UISprite) est semi-transparent : le décor du jeu se voyait à travers. Rectangle plein.
        im.sprite = null;
        im.type = Image.Type.Simple;
        im.color = new Color(couleur.r, couleur.g, couleur.b, im.color.a);
        t.localScale = Vector3.one * EchelleScores;
        Outline bord = t.GetComponent<Outline>();
        if (bord == null) bord = t.gameObject.AddComponent<Outline>();
        bord.effectColor = or;
        bord.effectDistance = new Vector2(4f, -4f);
    }

    static void Texte(Transform t, Color couleur, bool gras)
    {
        TMP_Text tmp = Tmp(t);
        if (tmp == null) return;
        tmp.color = new Color(couleur.r, couleur.g, couleur.b, tmp.color.a);
        if (gras) tmp.fontStyle |= FontStyles.Bold;
    }

    static Image Img(Transform t) => t != null ? t.GetComponent<Image>() : null;
    static TMP_Text Tmp(Transform t) => t != null ? t.GetComponent<TMP_Text>() : null;

    // --- Après le build : thumbnail.png (le format attendu par la borne) ---

    public int callbackOrder => 0;

    public void OnPostprocessBuild(BuildReport report)
    {
        if (report.summary.platform != BuildTarget.WebGL) return;
        string source = Path.Combine(dossierTemplate, "thumbnail.png");
        string destination = Path.Combine(report.summary.outputPath, "thumbnail.png");
        if (File.Exists(source)) File.Copy(source, destination, true);
        else Debug.LogWarning("thumbnail.png introuvable dans " + dossierTemplate);

        // Adresse et clé du site, modifiables dans le build sans recompiler (Docs/CONFIG_SITE.md)
        string config = Path.Combine(report.summary.outputPath, SiteConfig.Fichier);
        if (File.Exists(SiteConfig.CheminEditeur)) File.Copy(SiteConfig.CheminEditeur, config, true);
        Debug.Log("Site du jeu : vérifier l'adresse et la clé dans " + Path.GetFullPath(config));
    }
}
