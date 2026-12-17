using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Menu "Tools > Construire la scène Slot" :
// recrée la scène Slot dans le même style que le blackjack (lumière tamisée + spot, cadre doré,
// HUD 1920x1080 avec barre du haut, chauffe, bandeau d'aide, gros mot de résultat et flash)
// et remplit l'Inspector de SlotMachine. Les créas remplaceront les cubes au fur et à mesure.
public static class BuildSlotScene
{
    const string cheminScene = "Assets/Scenes/Slot.unity";

    static readonly Color bordeaux = new Color(0.48f, 0.04f, 0.04f);
    static readonly Color dore = new Color(0.95f, 0.80f, 0.30f);
    static readonly Color creme = new Color(0.95f, 0.91f, 0.85f);
    static readonly Color fondUI = new Color(0.03f, 0.02f, 0.02f, 1f);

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
        cam.backgroundColor = new Color(0.04f, 0.02f, 0.03f);

        // --- Éclairage tamisé + spot sur la machine (comme la table du blackjack) ---
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.08f, 0.09f);
        GameObject soleil = GameObject.Find("Directional Light");
        if (soleil != null)
        {
            Light l = soleil.GetComponent<Light>();
            l.intensity = 0.25f;
            l.color = new Color(1f, 0.85f, 0.7f);
            soleil.transform.rotation = Quaternion.Euler(40f, -20f, 0f);
        }
        Light spot = new GameObject("Spot machine").AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.transform.position = new Vector3(0f, 3.5f, -6f);
        spot.transform.LookAt(new Vector3(0f, 0.2f, 0f));
        spot.range = 20f;
        spot.spotAngle = 55f;
        spot.intensity = 3.2f;
        spot.color = new Color(1f, 0.93f, 0.8f);
        spot.shadows = LightShadows.None;   // coûteuses sur la borne (voir Allegement.cs)

        // --- Décor : mur sombre, machine bordeaux dans un cadre doré ---
        Cube("Mur", null, new Vector3(0f, 0f, 1.5f), new Vector3(34f, 18f, 0.2f), new Color(0.06f, 0.03f, 0.04f));
        Cube("Cadre doré", null, new Vector3(0f, 0.1f, 0.05f), new Vector3(4.7f, 3.9f, 1.1f), dore * 0.7f);
        Cube("Machine", null, new Vector3(0f, 0.1f, 0f), new Vector3(4.4f, 3.6f, 1.2f), bordeaux);
        Cube("Fond rouleaux", null, new Vector3(0f, 0.2f, -0.63f), new Vector3(3.9f, 2.2f, 0.05f), new Color(0.06f, 0.03f, 0.04f));
        Texte("Titre", new Vector3(0f, 1.6f, -0.63f), new Vector2(4f, 0.45f), "<b>MACHINE À SOUS</b>", dore);

        // --- 3 rouleaux : un cadre crème + le texte qui défile ---
        GameObject machineGo = new GameObject("SlotMachine");
        SlotMachine slot = machineGo.AddComponent<SlotMachine>();
        for (int r = 0; r < 3; r++)
        {
            float x = (r - 1) * 1.25f;
            GameObject cadre = Cube("Rouleau " + (r + 1), null, new Vector3(x, 0.2f, -0.68f), new Vector3(1.1f, 2f, 0.05f), creme);
            slot.cadres[r] = cadre.GetComponent<Renderer>();
            slot.rouleaux[r] = Texte("Texte rouleau " + (r + 1), new Vector3(x, 0.2f, -0.73f), new Vector2(1.05f, 1.9f), "", Color.black);
        }
        // Ligne gagnante, dorée
        Cube("Ligne gagnante", null, new Vector3(0f, 0.2f, -0.715f), new Vector3(3.9f, 0.035f, 0.01f), dore);

        // --- La gomme, posée à droite de la machine, avec sa bulle ---
        GameObject gommeGo = Cube("Gomme", null, new Vector3(3.1f, -1.2f, -0.8f), new Vector3(0.9f, 0.45f, 0.5f), new Color(1f, 0.65f, 0.78f));
        Object.DestroyImmediate(gommeGo.GetComponent<Couleur>()); // la gomme gère sa couleur elle-même
        Gomme gomme = gommeGo.AddComponent<Gomme>();
        gomme.bulle = Texte("Bulle gomme", new Vector3(3.1f, -0.4f, -0.8f), new Vector2(2.4f, 0.7f), "", dore);
        slot.gomme = gomme;

        // --- Barre du quitte ou double (cachée par défaut) ---
        GameObject barre = Cube("Barre double", null, new Vector3(0f, 2.45f, -0.6f), new Vector3(4f, 0.25f, 0.1f), new Color(0.12f, 0.06f, 0.07f));
        GameObject zone = Cube("Zone verte", barre.transform, Vector3.zero, Vector3.one, new Color(0.1f, 0.9f, 0.2f));
        zone.transform.localPosition = new Vector3(0f, 0f, -0.55f);
        zone.transform.localScale = new Vector3(0.3f, 1.2f, 0.1f);
        GameObject curseur = Cube("Curseur", barre.transform, Vector3.zero, Vector3.one, creme);
        curseur.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        curseur.transform.localScale = new Vector3(0.02f, 2f, 1.5f);
        slot.barreDouble = barre.transform;
        slot.zoneDouble = zone.transform;
        slot.curseurDouble = curseur.transform;

        slot.cameraJeu = cam.transform;

        // --- Interface 1920x1080, comme le blackjack ---
        ConstruireHUD(slot);

        PreparationBorne.AjouterInterfaceAnatidae(scene);   // bouton blanc, retour après 60 s, saisie du score, attract mode
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, cheminScene);
        Debug.Log("Scène Slot construite : " + cheminScene);
    }

    static void ConstruireHUD(SlotMachine s)
    {
        GameObject cv = new GameObject("HUD Machine à sous");
        Canvas canvas = cv.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = cv.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        Transform racine = cv.transform;

        // Flash plein écran (en premier : derrière le reste)
        s.flash = Panneau("Flash", racine, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 0.82f, 0.3f, 0f));

        // --- Barre du haut : chrono, solde, multiplicateur ---
        Image barre = Panneau("Barre du haut", racine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 70f), fondUI);
        s.texteChronoPartie = TexteUI("Chrono partie", barre.transform, new Vector2(0f, 0f), new Vector2(0.3f, 1f), Vector2.zero, new Vector2(-60f, 0f), 46, creme, TextAlignmentOptions.Left);
        s.texteSolde = TexteUI("Solde", barre.transform, new Vector2(0.3f, 0f), new Vector2(0.7f, 1f), Vector2.zero, Vector2.zero, 46, dore, TextAlignmentOptions.Center);
        s.texteSolde.fontStyle = FontStyles.Bold;
        s.texteMultiplicateur = TexteUI("Multiplicateur", barre.transform, new Vector2(0.7f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-60f, 0f), 46, creme, TextAlignmentOptions.Right);

        // --- Sous la barre : jauge de chauffe + explication + effet de la roue ---
        Image sous = Panneau("Sous-barre", racine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(0f, 52f), new Color(0.06f, 0.04f, 0.04f, 1f));
        TexteUI("Titre chauffe", sous.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(95f, 0f), new Vector2(150f, 0f), 26, creme, TextAlignmentOptions.Left).text = "<b>CHAUFFE</b>";
        Image fondJauge = Panneau("Fond jauge chauffe", sous.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(175f, 0f), new Vector2(360f, 30f), new Color(0.18f, 0.18f, 0.18f, 1f));
        s.jaugeChauffe = Panneau("Jauge chauffe", fondJauge.transform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.4f, 0.85f, 0.4f));
        s.texteChauffe = TexteUI("Explication chauffe", sous.transform, new Vector2(0f, 0f), new Vector2(0.6f, 1f), new Vector2(285f, 0f), new Vector2(-590f, 0f), 26, creme, TextAlignmentOptions.Left);
        s.texteEffet = TexteUI("Effet roue", sous.transform, new Vector2(0.6f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-40f, 0f), 24, creme, TextAlignmentOptions.Right);


        // --- Objectif en titre, juste sous les barres : ce qu'il faut faire MAINTENANT ---
        Image bandeauObjectif = Panneau("Bandeau objectif", racine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -122f), new Vector2(0f, 84f), new Color(0.03f, 0.02f, 0.02f, 0.75f));
        s.texteObjectif = TexteUI("Objectif", bandeauObjectif.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-40f, 0f), 56, dore, TextAlignmentOptions.Center);
        s.texteObjectif.fontStyle = FontStyles.Bold;

        // --- Panneau CIBLE dans la marge gauche (cadre doré) ---
        Image bord = Panneau("Cible", racine, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 40f), new Vector2(300f, 260f), dore * 0.85f);
        Image fondCible = Panneau("Fond cible", bord.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f), new Color(0.06f, 0.035f, 0.04f, 1f));
        s.texteCible = TexteUI("Texte cible", fondCible.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20f, -20f), 40, creme, TextAlignmentOptions.Center);

        // --- Bandeau du bas : consignes (2 lignes) ---
        // Bandeau des boutons plus grand et plus visible : fond bordeaux, liseré doré, texte plus gros
        Image bandeau = Panneau("Bandeau aide", racine, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 150f), new Color(0.30f, 0.03f, 0.05f, 1f));
        Panneau("Liseré", bandeau.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 5f), dore);
        TextMeshProUGUI aide = TexteUI("Aide", bandeau.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-40f, -10f), 40, creme, TextAlignmentOptions.Center);
        s.info = aide;
        aide.rectTransform.offsetMin = new Vector2(30f, 0f);      // le texte à gauche, les boutons à droite
        aide.rectTransform.offsetMax = new Vector2(-590f, -10f);
        s.boutons = CreerPanneauBoutons(bandeau.transform);

        // --- Résultat : étoile (2 carrés tournés) + bandeau sombre + UN mot géant, et le chiffre en dessous ---
        RectTransform res = new GameObject("Résultat", typeof(RectTransform)).GetComponent<RectTransform>();
        res.SetParent(racine, false);
        res.anchorMin = res.anchorMax = new Vector2(0.5f, 0.5f);
        res.anchoredPosition = new Vector2(0f, 40f);
        res.sizeDelta = new Vector2(1100f, 520f);
        s.blocResultat = res;
        s.eclatResultat = new Image[2];
        for (int i = 0; i < 2; i++)
        {
            s.eclatResultat[i] = Panneau("Éclat " + (i + 1), res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(430f, 430f), dore);
            s.eclatResultat[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
        }
        Panneau("Bandeau mot", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1000f, 200f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        s.motResultat = TexteUI("Mot", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(980f, 200f), 170, dore, TextAlignmentOptions.Center);
        s.motResultat.fontStyle = FontStyles.Bold;
        s.motResultat.enableAutoSizing = true;
        s.motResultat.fontSizeMin = 60f;
        s.motResultat.fontSizeMax = 170f;
        Image bandeauChiffre = Panneau("Bandeau chiffre", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(360f, 96f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        s.chiffreResultat = TexteUI("Chiffre", bandeauChiffre.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 76, dore, TextAlignmentOptions.Center);
        s.chiffreResultat.fontStyle = FontStyles.Bold;
        res.gameObject.SetActive(false);
    }

    // ---------- Outils ----------

    // Image d'interface. Ancres égales : pos/taille en pixels de référence. Ancres étirées : taille = marge ajoutée.
    // Les 6 boutons de la borne (2 rangées de 3), à droite du bandeau du bas : chaque case porte son action
    static PanneauBoutons CreerPanneauBoutons(Transform bandeau)
    {
        RectTransform zone = new GameObject("Boutons de la borne", typeof(RectTransform)).GetComponent<RectTransform>();
        zone.SetParent(bandeau, false);
        zone.anchorMin = zone.anchorMax = new Vector2(1f, 0.5f);
        zone.pivot = new Vector2(1f, 0.5f);
        zone.anchoredPosition = new Vector2(-30f, -3f);
        zone.sizeDelta = new Vector2(3 * 180f - 10f, 2 * 62f - 8f);
        PanneauBoutons p = zone.gameObject.AddComponent<PanneauBoutons>();
        Sprite arrondi = AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");
        for (int i = 0; i < 6; i++)
        {
            Image f = Panneau("B" + (i + 1), zone, new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(0f, 1f),
                              new Vector2((i % 3) * 180f, -(i / 3) * 62f), new Vector2(170f, 54f), new Color(1f, 1f, 1f, 0.1f));
            if (arrondi != null) { f.sprite = arrondi; f.type = Image.Type.Sliced; }
            p.fonds[i] = f;
            TextMeshProUGUI t = TexteUI("Action", f.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-10f, -6f), 26, Color.black, TextAlignmentOptions.Center);
            t.fontStyle = FontStyles.Bold;
            t.enableAutoSizing = true;
            t.fontSizeMin = 14f;
            t.fontSizeMax = 26f;
            p.textes[i] = t;
        }
        return p;
    }

    static Image Panneau(string nom, Transform parent, Vector2 ancreMin, Vector2 ancreMax, Vector2 pivot, Vector2 pos, Vector2 taille, Color couleur)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = ancreMin;
        rt.anchorMax = ancreMax;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
        Image img = go.AddComponent<Image>();
        img.color = couleur;
        img.raycastTarget = false;
        return img;
    }

    static TextMeshProUGUI TexteUI(string nom, Transform parent, Vector2 ancreMin, Vector2 ancreMax, Vector2 pos, Vector2 taille, float taillePolice, Color couleur, TextAlignmentOptions alignement)
    {
        GameObject go = new GameObject(nom, typeof(RectTransform));
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = ancreMin;
        rt.anchorMax = ancreMax;
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
        TextMeshProUGUI t = go.AddComponent<TextMeshProUGUI>();
        t.fontSize = taillePolice;
        t.color = couleur;
        t.alignment = alignement;
        t.richText = true;
        t.raycastTarget = false;
        return t;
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
