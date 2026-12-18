using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using TMPro;

// Scène de la roulette hybride (rouge / noir / zéro vert + cases dorées de bonus), dans le style du blackjack
// (lumière tamisée + spot, cadre doré, HUD 1920x1080). Appelé par le menu "Tools > Construire la scène Roulette" (BuildMiniJeuxScenes).
// La roue elle-même (37 cases, anneau doré, pointeur) est créée par Roulette.cs au lancement ; ses cases et leurs tailles
// sont dans l'Inspector de l'objet "Roulette" (une régénération remet les valeurs par défaut de Roulette.cs).
// À droite de la roue : le tapis des paris (ROUGE, NOIR, VERT), dont le cadre du pari choisi s'allume.
public static class BuildRouletteScene
{
    const string cheminScene = "Assets/Scenes/Roulette.unity";

    static readonly Color bordeaux = new Color(0.48f, 0.04f, 0.04f);
    static readonly Color dore = new Color(0.95f, 0.80f, 0.30f);
    static readonly Color creme = new Color(0.95f, 0.91f, 0.85f);
    static readonly Color fondUI = new Color(0.03f, 0.02f, 0.02f, 1f);

    public static void Construire()
    {
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        if (System.IO.File.Exists(cheminScene) &&
            !EditorUtility.DisplayDialog("Scène Roulette", "Roulette.unity existe déjà. La remplacer ?", "Remplacer", "Annuler"))
            return;

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        Camera cam = Camera.main;
        cam.transform.position = new Vector3(0f, 0.1f, -9.5f);
        cam.transform.rotation = Quaternion.identity;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.04f, 0.02f, 0.03f);

        // --- Éclairage tamisé + spot sur la roue (comme la table du blackjack) ---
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
        Light spot = new GameObject("Spot roue").AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.transform.position = new Vector3(0f, 3.5f, -7f);
        spot.transform.LookAt(new Vector3(0f, 0.3f, 0f));
        spot.range = 22f;
        spot.spotAngle = 60f;
        spot.intensity = 3.2f;
        spot.color = new Color(1f, 0.93f, 0.8f);
        spot.shadows = LightShadows.None;   // coûteuses sur la borne (voir Allegement.cs)

        // --- Décor : mur sombre, plateau bordeaux dans un cadre doré ---
        Cube("Mur", new Vector3(0f, 0f, 1.5f), new Vector3(34f, 18f, 0.2f), new Color(0.06f, 0.03f, 0.04f));
        Cube("Cadre doré", new Vector3(0f, 0.3f, 0.3f), new Vector3(7.4f, 7.4f, 0.2f), dore * 0.7f);
        Cube("Plateau", new Vector3(0f, 0.3f, 0.2f), new Vector3(7.1f, 7.1f, 0.2f), bordeaux);

        Roulette r = new GameObject("Roulette").AddComponent<Roulette>();
        GameObject centre = new GameObject("Centre roue");
        centre.transform.position = new Vector3(0f, 0.3f, 0f);
        r.centre = centre.transform;

        // --- La mise : une tablette à gauche de la roue, avec sa pile de jetons ---
        Cube("Tablette (bord)", new Vector3(-5.2f, -3.3f, -0.4f), new Vector3(2.4f, 0.12f, 1f), dore * 0.7f);
        Cube("Tablette", new Vector3(-5.2f, -3.23f, -0.4f), new Vector3(2.2f, 0.06f, 0.9f), bordeaux);
        r.pileMise = CreerPileMise(new Vector3(-5.2f, -3.2f, -0.4f));

        // --- Le tapis des paris, à droite de la roue : ROUGE, NOIR, VERT (de haut en bas, comme Gauche / Droite) ---
        CreerTapis(r, new Vector3(5.3f, 2.7f, -0.4f));

        // --- La gomme, posée à droite de la roue, avec sa bulle ---
        r.gomme = CreerGomme(new Vector3(4.6f, -1.6f, -0.6f));

        // --- Interface 1920x1080, comme le blackjack ---
        r.hud = ConstruireHUD(cam, out TextMeshProUGUI aide);
        r.info = aide;

        PreparationBorne.AjouterInterfaceAnatidae(scene);   // bouton blanc, retour après 60 s, saisie du score
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, cheminScene);
        Debug.Log("Scène construite : " + cheminScene);
    }

    static HUDCasino ConstruireHUD(Camera cam, out TextMeshProUGUI aide)
    {
        GameObject cv = new GameObject("HUD Roue");
        Canvas canvas = cv.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = cv.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        Transform racine = cv.transform;

        HUDCasino h = cv.AddComponent<HUDCasino>();
        h.nomMachine = "Roulette";
        h.cameraJeu = cam.transform;

        // Flash plein écran (en premier : derrière le reste)
        h.flash = Panneau("Flash", racine, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 0.82f, 0.3f, 0f));

        // --- Barre du haut : chrono, solde, multiplicateur ---
        Image barre = Panneau("Barre du haut", racine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 70f), fondUI);
        h.texteChronoPartie = TexteUI("Chrono partie", barre.transform, new Vector2(0f, 0f), new Vector2(0.3f, 1f), Vector2.zero, new Vector2(-60f, 0f), 46, creme, TextAlignmentOptions.Left);
        h.texteSolde = TexteUI("Solde", barre.transform, new Vector2(0.3f, 0f), new Vector2(0.7f, 1f), Vector2.zero, Vector2.zero, 46, dore, TextAlignmentOptions.Center);
        h.texteSolde.fontStyle = FontStyles.Bold;
        h.texteMultiplicateur = TexteUI("Multiplicateur", barre.transform, new Vector2(0.7f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-60f, 0f), 46, creme, TextAlignmentOptions.Right);

        // --- Sous la barre : chauffe + effet en cours ---
        Image sous = Panneau("Sous-barre", racine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(0f, 52f), new Color(0.06f, 0.04f, 0.04f, 1f));
        TexteUI("Titre chauffe", sous.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(95f, 0f), new Vector2(150f, 0f), 26, creme, TextAlignmentOptions.Left).text = "<b>CHAUFFE</b>";
        Image fondJauge = Panneau("Fond jauge chauffe", sous.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(175f, 0f), new Vector2(360f, 30f), new Color(0.18f, 0.18f, 0.18f, 1f));
        h.jaugeChauffe = Panneau("Jauge chauffe", fondJauge.transform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.4f, 0.85f, 0.4f));
        h.texteChauffe = TexteUI("Explication chauffe", sous.transform, new Vector2(0f, 0f), new Vector2(0.6f, 1f), new Vector2(285f, 0f), new Vector2(-590f, 0f), 26, creme, TextAlignmentOptions.Left);
        h.texteEffet = TexteUI("Effet roue", sous.transform, new Vector2(0.6f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-40f, 0f), 24, creme, TextAlignmentOptions.Right);

        // --- Panneau à gauche : mise choisie, ou effet en cours et son compte à rebours ---
        Image bord = Panneau("Panneau effet", racine, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(40f, 40f), new Vector2(320f, 300f), dore * 0.85f);
        Image fond = Panneau("Fond panneau", bord.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f), new Color(0.06f, 0.035f, 0.04f, 1f));
        h.panneau = TexteUI("Texte panneau", fond.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-20f, -20f), 40, creme, TextAlignmentOptions.Center);

        // --- Bandeau du bas : consignes ---
        Image bandeau = Panneau("Bandeau aide", racine, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 110f), fondUI);
        aide = TexteUI("Aide", bandeau.transform, Vector2.zero, Vector2.one, Vector2.zero, new Vector2(-40f, 0f), 34, creme, TextAlignmentOptions.Center);

        // --- Résultat : étoile (2 carrés tournés) + bandeau sombre + UN mot géant, et le chiffre en dessous ---
        RectTransform res = new GameObject("Résultat", typeof(RectTransform)).GetComponent<RectTransform>();
        res.SetParent(racine, false);
        res.anchorMin = res.anchorMax = new Vector2(0.5f, 0.5f);
        res.anchoredPosition = new Vector2(0f, 40f);
        res.sizeDelta = new Vector2(1100f, 520f);
        h.blocResultat = res;
        h.eclatResultat = new Image[2];
        for (int i = 0; i < 2; i++)
        {
            h.eclatResultat[i] = Panneau("Éclat " + (i + 1), res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(430f, 430f), dore);
            h.eclatResultat[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
        }
        Panneau("Bandeau mot", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1000f, 200f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        h.motResultat = TexteUI("Mot", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(980f, 200f), 170, dore, TextAlignmentOptions.Center);
        h.motResultat.fontStyle = FontStyles.Bold;
        h.motResultat.enableAutoSizing = true;
        h.motResultat.fontSizeMin = 60f;
        h.motResultat.fontSizeMax = 170f;
        Image bandeauChiffre = Panneau("Bandeau chiffre", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(520f, 96f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        h.chiffreResultat = TexteUI("Chiffre", bandeauChiffre.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 64, dore, TextAlignmentOptions.Center);
        h.chiffreResultat.fontStyle = FontStyles.Bold;
        res.gameObject.SetActive(false);
        return h;
    }

    // ---------- Outils ----------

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

    // Même pile que le blackjack, plus petite : 25 jetons de mise = 9 jetons dessinés
    static PileJetons CreerPileMise(Vector3 position)
    {
        PileJetons p = new GameObject("Pile mise").AddComponent<PileJetons>();
        p.transform.position = position;
        p.unite = 3;
        p.jetonsParColonne = 12;
        p.colonnesMax = 3;
        p.alignerAGauche = false;
        p.margeEtiquette = 0.5f;
        p.etiquette = Texte("Étiquette mise", position + new Vector3(0f, 0.5f, 0f), new Vector2(2.6f, 0.7f), "", creme);
        p.etiquette.fontSizeMax = 4f;
        p.etiquette.fontStyle = FontStyles.Bold;
        return p;
    }

    // Trois cases de pari : un cadre (repeint par Roulette.cs : doré quand le pari est choisi), le fond de sa couleur, le nom et le gain
    static void CreerTapis(Roulette r, Vector3 haut)
    {
        Color[] fonds = { new Color(0.72f, 0.04f, 0.06f), new Color(0.05f, 0.05f, 0.06f), new Color(0.02f, 0.55f, 0.2f) };
        string[] noms = { "Rouge", "Noir", "Vert" };
        r.cadresPari = new Renderer[3];
        r.textesPari = new TMP_Text[3];
        for (int i = 0; i < 3; i++)
        {
            Vector3 p = haut + new Vector3(0f, -1.05f * i, 0f);
            r.cadresPari[i] = Cube("Cadre pari " + noms[i], p + new Vector3(0f, 0f, 0.05f), new Vector3(2.3f, 0.9f, 0.1f), new Color(0.25f, 0.2f, 0.12f)).GetComponent<Renderer>();
            Cube("Pari " + noms[i], p, new Vector3(2.05f, 0.7f, 0.1f), fonds[i]);
            TextMeshPro t = Texte("Texte pari " + noms[i], p + new Vector3(0f, 0f, -0.07f), new Vector2(1.9f, 0.65f), noms[i].ToUpper(), creme);
            t.fontStyle = FontStyles.Bold;
            t.fontSizeMax = 4f;
            r.textesPari[i] = t;
        }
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
