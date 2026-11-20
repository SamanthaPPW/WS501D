using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;
using UnityEngine.UI;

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

    // Disposition : la caméra est décalée vers la droite (x = 1.6) pour que la table occupe la gauche de l'écran
    // et laisse une marge à droite (hors feutre) pour la gomme. Repères écran 1920x1080 :
    // 1 unité monde sur la table ≈ 123 px ; px_x ≈ 960 + (x - 1.6) * 123 ; px_y ≈ 540 + y * 123.
    // Disposition : table plus étroite et caméra un peu décalée, pour garder deux marges hors feutre :
    //   à gauche (≈ 400 px) le panneau AVANTAGES, à droite (≈ 310 px) la gomme debout au bord de la table.
    // Repères écran 1920x1080 : 1 unité monde sur la table ≈ 110 px ; px_x ≈ 960 + (x + 0.41) * 110 ; px_y ≈ 540 + y * 110.
    [MenuItem("Tools/Construire la scène Blackjack")]
    public static void ConstruireBlackjack()
    {
        Scene scene = NouvelleScene("Assets/Scenes/Blackjack.unity", "Blackjack", new Vector3(-0.41f, 0f, -8.4f));
        if (!scene.IsValid()) return;
        Camera cam = Camera.main;

        // --- Éclairage tamisé + spot sur la table ---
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
        Light spot = new GameObject("Spot table").AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.transform.position = new Vector3(0f, 3.5f, -6.5f);
        spot.transform.LookAt(new Vector3(0f, -0.3f, 0f));
        spot.range = 20f;
        spot.spotAngle = 62f;
        spot.intensity = 3.2f;
        spot.color = new Color(1f, 0.93f, 0.8f);
        spot.shadows = LightShadows.Soft;

        // --- Table : bord sombre, liseré doré, feutrine verte (de x -5.1 à 5.1) ---
        Cube("Mur", new Vector3(0f, 0f, 1.5f), new Vector3(34f, 18f, 0.2f), new Color(0.06f, 0.03f, 0.04f));
        Cube("Bord table", new Vector3(0f, 0f, 0.25f), new Vector3(11.2f, 7.8f, 0.3f), new Color(0.20f, 0.09f, 0.05f));
        Cube("Liseré", new Vector3(0f, 0f, 0.1f), new Vector3(10.4f, 7.0f, 0.1f), dore * 0.7f);
        Cube("Feutrine", new Vector3(0f, 0f, 0.05f), new Vector3(10.2f, 6.8f, 0.15f), new Color(0.04f, 0.36f, 0.16f));

        Blackjack b = new GameObject("Blackjack").AddComponent<Blackjack>();
        b.cameraJeu = cam.transform;
        b.ancreCroupier = new GameObject("Cartes croupier").transform;
        b.ancreCroupier.position = new Vector3(-3.0f, 2.0f, -0.08f);
        b.ancreJoueur = new GameObject("Cartes joueur").transform;
        b.ancreJoueur.position = new Vector3(-3.0f, -0.7f, -0.08f);

        // Paquet à droite, entre les deux mains
        b.paquetVisuel = Cube("Paquet", new Vector3(3.9f, -0.3f, -0.1f), new Vector3(1f, 1.4f, 0.12f), new Color(0.50f, 0.06f, 0.10f)).transform;
        Texte("Motif paquet", new Vector3(3.9f, -0.3f, -0.18f), new Vector2(0.9f, 1.2f), "♠♥\n♦♣", dore);

        b.totalCroupier = Texte("Total croupier", new Vector3(-4.3f, 2.0f, -0.05f), new Vector2(1.3f, 1.1f), "", creme);
        b.totalJoueur = Texte("Total joueur", new Vector3(-4.3f, -0.7f, -0.05f), new Vector2(1.3f, 1.1f), "", creme);

        // --- Jetons : rack du croupier en haut ; en bas : solde, mise, et zone de pari sur la gomme ---
        b.rackCroupier = ConstruireRack(new Vector3(0f, 3.0f, -0.12f));
        b.pileSolde = CreerPile("Pile solde", new Vector3(-4.7f, -3.3f, -0.25f), 5, 15, 5, true);
        b.pileMise = CreerPile("Pile mise", new Vector3(-1.3f, -3.3f, -0.25f), 5, 15, 3, true);
        b.pilePari = CreerPile("Pile pari", new Vector3(1.75f, -3.3f, -0.25f), 5, 10, 1, false);
        b.pilePari.couleurUnique = true;
        b.pilePari.couleurUniqueValeur = new Color(0.62f, 0.25f, 0.85f);
        b.textePari = ConstruireZonePari(new Vector3(2.9f, -2.75f, -0.03f), new Vector2(2.9f, 1.3f));

        // --- La gomme debout dans la marge droite, au bord de la table ---
        b.gomme = CreerGommePersonnage(out HumeurGomme humeur);
        b.humeur = humeur;

        // --- Interface 1920x1080 ---
        ConstruireHUDBlackjack(b);

        Sauver(scene, "Assets/Scenes/Blackjack.unity");
    }

    // Rack décoratif du croupier : un bac sombre avec des rouleaux de jetons couchés
    static Transform ConstruireRack(Vector3 position)
    {
        GameObject rack = Cube("Rack croupier", position, new Vector3(3.6f, 0.45f, 0.15f), noir);
        Color[] couleurs = { creme, new Color(0.80f, 0.12f, 0.12f), new Color(0.15f, 0.35f, 0.85f), new Color(0.10f, 0.55f, 0.25f), new Color(0.1f, 0.1f, 0.12f) };
        for (int i = 0; i < 8; i++)
        {
            GameObject r = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            Object.DestroyImmediate(r.GetComponent<Collider>());
            r.name = "Rouleau";
            r.transform.position = position + new Vector3(-1.4f + i * 0.4f, 0f, -0.12f);
            r.transform.rotation = Quaternion.Euler(90f, 0f, 0f);      // couché : on voit la tranche des jetons
            r.transform.localScale = new Vector3(0.34f, 0.08f, 0.34f);
            r.AddComponent<Couleur>().couleur = couleurs[i % couleurs.Length];
            r.transform.SetParent(rack.transform, true);
        }
        return rack.transform;
    }

    // Pile alignée à gauche : elle grandit vers la droite à partir de sa position
    static PileJetons CreerPile(string nom, Vector3 position, int unite, int parColonne, int colonnes, bool avecEtiquette)
    {
        PileJetons p = new GameObject(nom).AddComponent<PileJetons>();
        p.transform.position = position;
        p.unite = unite;
        p.jetonsParColonne = parColonne;
        p.colonnesMax = colonnes;
        p.alignerAGauche = true;
        if (avecEtiquette)
        {
            p.etiquette = Texte("Étiquette " + nom, position + new Vector3(0f, 0.3f, -0.3f), new Vector2(2.4f, 0.6f), "", creme);
            p.etiquette.fontSizeMax = 3.5f;
            p.etiquette.fontStyle = FontStyles.Bold;
        }
        return p;
    }

    // Zone du pari annexe : un cadre violet sur le feutre, la pile à gauche, le libellé à droite
    static TextMeshPro ConstruireZonePari(Vector3 centre, Vector2 taille)
    {
        Color violet = new Color(0.62f, 0.25f, 0.85f);
        float e = 0.05f;
        Cube("Zone pari (haut)", centre + new Vector3(0f, taille.y * 0.5f, 0f), new Vector3(taille.x, e, 0.02f), violet);
        Cube("Zone pari (bas)", centre - new Vector3(0f, taille.y * 0.5f, 0f), new Vector3(taille.x, e, 0.02f), violet);
        Cube("Zone pari (gauche)", centre - new Vector3(taille.x * 0.5f, 0f, 0f), new Vector3(e, taille.y, 0.02f), violet);
        Cube("Zone pari (droite)", centre + new Vector3(taille.x * 0.5f, 0f, 0f), new Vector3(e, taille.y, 0.02f), violet);
        TextMeshPro t = Texte("Libellé pari", centre + new Vector3(0.35f, 0f, -0.05f), new Vector2(2.0f, 1.0f), "", creme);
        t.fontSizeMax = 2.4f;
        return t;
    }

    // Gomme debout (plus haute que large), posée dans la scène au bord droit de la table, en entier.
    // Visage piloté par HumeurGomme : sourcils, yeux (s'ouvrent / se plissent), bouche (sourire → crispée → hurlement).
    // Sa bulle (BulleAdaptative) est juste au-dessus d'elle. AncrageEcran place chaque élément selon le format d'écran.
    // Sprites des créas : remplir Gomme.sprite + les 4 poses, puis désactiver le MeshRenderer du cube et "Visage".
    static Gomme CreerGommePersonnage(out HumeurGomme humeur)
    {
        Color blanc = new Color(0.97f, 0.97f, 0.95f), sombre = new Color(0.12f, 0.05f, 0.06f);

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Object.DestroyImmediate(go.GetComponent<Collider>());
        go.name = "Gomme";
        go.transform.localScale = new Vector3(1.0f, 1.7f, 0.6f);
        Ancrer(go.transform, new Vector2(0.919f, 0.23f), 7f);

        // Coordonnées locales au corps : le visage occupe le haut, la bande bleue le bas
        Transform visage = new GameObject("Visage").transform;
        visage.SetParent(go.transform, false);
        Piece("Bande", visage, new Vector3(0f, -0.28f, 0f), new Vector3(1.04f, 0.3f, 1.04f), 0f, new Color(0.2f, 0.35f, 0.85f));
        Transform[] sourcils = new Transform[2], yeux = new Transform[2];
        for (int s = -1; s <= 1; s += 2)
        {
            int i = (s + 1) / 2;
            yeux[i] = Piece("Oeil", visage, new Vector3(s * 0.2f, 0.22f, -0.52f), new Vector3(0.22f, 0.15f, 0.1f), 0f, blanc);
            Piece("Pupille", yeux[i], new Vector3(-s * 0.12f, -0.1f, -0.6f), new Vector3(0.5f, 0.55f, 0.5f), 0f, sombre);
            sourcils[i] = Piece("Sourcil", visage, new Vector3(s * 0.2f, 0.34f, -0.52f), new Vector3(0.3f, 0.04f, 0.1f), 0f, sombre);
        }
        Transform bouche = Piece("Bouche", visage, new Vector3(0f, 0.06f, -0.52f), new Vector3(0.38f, 0.035f, 0.1f), -14f, sombre);

        Gomme g = go.AddComponent<Gomme>();
        g.delaiMinEntrePhrases = 8f;        // elle parle moins (les attaques parlent toujours)
        humeur = go.AddComponent<HumeurGomme>();
        humeur.sourcils = sourcils;
        humeur.yeux = yeux;
        humeur.bouche = bouche;

        // Lumière pour qu'elle reste bien visible (le spot éclaire la table, pas la marge)
        Light l = new GameObject("Lumière gomme").AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 4f;
        l.intensity = 2f;
        Ancrer(l.transform, new Vector2(0.9f, 0.3f), 5.5f);

        // Bulle de dialogue juste au-dessus d'elle, qui s'adapte au texte
        TextMeshPro bulle = Texte("Bulle gomme", Vector3.zero, new Vector2(2f, 0.5f), "", sombre);
        Ancrer(bulle.transform, new Vector2(0.919f, 0.36f), 7f);
        bulle.fontStyle = FontStyles.Bold;
        BulleAdaptative ba = bulle.gameObject.AddComponent<BulleAdaptative>();
        ba.largeurMax = 2.1f;
        ba.taillePolice = 2.6f;
        ba.lignesMax = 2;
        ba.fond = Cube("Fond bulle", Vector3.zero, Vector3.one, creme).transform;
        ba.fond.SetParent(bulle.transform, false);
        ba.queue = Piece("Queue bulle", bulle.transform, Vector3.zero, new Vector3(0.22f, 0.22f, 0.02f), 45f, creme);
        g.bulle = bulle;
        return g;
    }

    static void Ancrer(Transform t, Vector2 pointEcran, float distance)
    {
        AncrageEcran a = t.gameObject.AddComponent<AncrageEcran>();
        a.pointEcran = pointEcran;
        a.distance = distance;
        a.Placer();
    }

    static Transform Piece(string nom, Transform parent, Vector3 pos, Vector3 taille, float angleZ, Color couleur)
    {
        GameObject p = Cube(nom, Vector3.zero, Vector3.one, couleur);
        p.transform.SetParent(parent, false);
        p.transform.localPosition = pos;
        p.transform.localScale = taille;
        p.transform.localRotation = Quaternion.Euler(0f, 0f, angleZ);
        return p.transform;
    }

    // Canvas en surimpression, référence 1920x1080 :
    //   en haut   : une barre (chrono | solde | multiplicateur) + jauge de chauffe épaisse et son explication ;
    //   au centre : message de phase et chrono de décision, entre les deux mains ;
    //   à gauche  : panneau AVANTAGES dans la marge, hors de la table ;
    //   en bas    : une ligne d'aide.
    static void ConstruireHUDBlackjack(Blackjack b)
    {
        GameObject cv = new GameObject("HUD Blackjack");
        Canvas canvas = cv.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = cv.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;
        Transform racine = cv.transform;
        Color clair = creme;

        // Flash plein écran (en premier : derrière le reste)
        b.flash = Panneau("Flash", racine, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, Vector2.zero, new Color(1f, 0.82f, 0.3f, 0f));

        // --- Barre du haut ---
        Image barre = Panneau("Barre du haut", racine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), Vector2.zero, new Vector2(0f, 70f), new Color(0.03f, 0.02f, 0.02f, 1f));
        b.texteChronoPartie = TexteUI("Chrono partie", barre.transform, new Vector2(0f, 0f), new Vector2(0.3f, 1f), Vector2.zero, new Vector2(-60f, 0f), 46, clair, TextAlignmentOptions.Left);
        b.texteSolde = TexteUI("Solde", barre.transform, new Vector2(0.3f, 0f), new Vector2(0.7f, 1f), Vector2.zero, Vector2.zero, 46, dore, TextAlignmentOptions.Center);
        b.texteMultiplicateur = TexteUI("Multiplicateur", barre.transform, new Vector2(0.7f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-60f, 0f), 46, clair, TextAlignmentOptions.Right);
        b.texteSolde.fontStyle = FontStyles.Bold;

        // Sous la barre : jauge de chauffe épaisse + explication qui change selon le niveau + effet de la roue
        Image sous = Panneau("Sous-barre", racine, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -70f), new Vector2(0f, 52f), new Color(0.06f, 0.04f, 0.04f, 1f));
        TexteUI("Titre chauffe", sous.transform, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(95f, 0f), new Vector2(150f, 0f), 26, clair, TextAlignmentOptions.Left).text = "<b>CHAUFFE</b>";
        Image fondJauge = Panneau("Fond jauge chauffe", sous.transform, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(175f, 0f), new Vector2(360f, 30f), new Color(0.18f, 0.18f, 0.18f, 1f));
        b.jaugeChauffe = Panneau("Jauge chauffe", fondJauge.transform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, new Color(0.4f, 0.85f, 0.4f));
        b.texteChauffe = TexteUI("Explication chauffe", sous.transform, new Vector2(0f, 0f), new Vector2(0.78f, 1f), new Vector2(285f, 0f), new Vector2(-590f, 0f), 26, clair, TextAlignmentOptions.Left);
        b.texteEffet = TexteUI("Effet roue", sous.transform, new Vector2(0.78f, 0f), new Vector2(1f, 1f), Vector2.zero, new Vector2(-40f, 0f), 22, clair, TextAlignmentOptions.Right);

        // --- Ligne d'aide en bas ---
        Image bandeau = Panneau("Bandeau aide", racine, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0.5f, 0f), Vector2.zero, new Vector2(0f, 64f), new Color(0.03f, 0.02f, 0.02f, 1f));
        b.aide = TexteUI("Aide", bandeau.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 32, clair, TextAlignmentOptions.Center);

        // --- Message de phase et chrono de décision, entre les deux mains (centre de la table ≈ x +45 px) ---
        b.info = TexteUI("Info", racine, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(45f, 105f), new Vector2(860f, 90f), 40, clair, TextAlignmentOptions.Center);
        Image pc = Panneau("Chrono décision", racine, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(45f, 40f), new Vector2(460f, 54f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        b.blocChrono = pc.gameObject;
        b.texteChrono = TexteUI("Temps", pc.transform, new Vector2(0f, 0f), new Vector2(0.3f, 1f), Vector2.zero, Vector2.zero, 36, Color.white, TextAlignmentOptions.Center);
        Image fondBarre = Panneau("Fond barre", pc.transform, new Vector2(0.3f, 0.5f), new Vector2(0.3f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 22f), new Color(0.18f, 0.18f, 0.18f, 1f));
        b.barreChrono = Panneau("Barre", fondBarre.transform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, dore).rectTransform;

        // --- Panneau AVANTAGES dans la marge gauche (le bord de la table est à ≈ 390 px) ---
        Image bordAv = Panneau("Avantages", racine, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 40f), new Vector2(360f, 300f), dore * 0.85f);
        Image pa = Panneau("Fond avantages", bordAv.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f), new Color(0.06f, 0.035f, 0.04f, 1f));
        TexteUI("Titre avantages", pa.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), new Vector2(-24f, 50f), 34, dore, TextAlignmentOptions.Center).text = "<b>AVANTAGES</b>";
        TexteUI("Sous-titre avantages", pa.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -70f), new Vector2(-24f, 30f), 24, clair, TextAlignmentOptions.Center).text = "joystick, pendant ton tour";
        b.avantageSuivante = LigneAvantage("Voir la suivante", pa.transform, -124f);
        b.avantageAide = LigneAvantage("Aide de la gomme", pa.transform, -186f);
        b.avantageDoubler = LigneAvantage("Doubler", pa.transform, -248f);

        // --- Grand texte de gain, au-dessus des mains ---
        b.texteGain = TexteUI("Gain", racine, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(45f, 105f), new Vector2(1000f, 220f), 140, dore, TextAlignmentOptions.Center);
        b.texteGain.fontStyle = FontStyles.Bold;
    }

    static TextMeshProUGUI LigneAvantage(string nom, Transform parent, float y)
    {
        return TexteUI(nom, parent, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, y), new Vector2(-30f, 56f), 32, creme, TextAlignmentOptions.Left);
    }

    // Image d'interface. Ancres égales : pos/taille en pixels de référence. Ancres étirées : taille = marge ajoutée.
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
