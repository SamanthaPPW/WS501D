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

        // --- Éclairage tamisé, UNE seule lumière temps réel (performance sur la borne, sans carte graphique) ---
        // Avant : directionnelle + spot à ombres douces + 2 lumières ponctuelles (gomme, croupier) = chaque objet
        // redessiné une fois par lumière. Maintenant : la directionnelle vient d'où venait le spot (devant, en hauteur),
        // le "pool" du spot est un halo inverse (bords assombris), la gomme et le croupier brillent un peu (émissif).
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat;
        RenderSettings.ambientLight = new Color(0.10f, 0.08f, 0.09f);
        GameObject soleil = GameObject.Find("Directional Light");
        if (soleil != null)
        {
            Light l = soleil.GetComponent<Light>();
            soleil.name = "Lumière table";
            l.intensity = IntensiteLumiereTable;
            l.color = new Color(1f, 0.91f, 0.77f);
            soleil.transform.position = new Vector3(0f, 3.5f, -6.5f);
            soleil.transform.LookAt(new Vector3(0f, -0.3f, 0f));   // la direction de l'ancien spot
            l.shadows = LightShadows.None;   // les cartes et jetons sont presque à plat : ombres invisibles, coût réel
            l.renderMode = LightRenderMode.ForcePixel;
        }
        HaloSpot();

        // --- Table : bord sombre, liseré doré, feutrine verte (de x -5.1 à 5.1) ---
        // Décor fixe marqué "static" : Unity fusionne ces meshes au build (batching statique)
        Statique(Cube("Mur", new Vector3(0f, 0f, 1.5f), new Vector3(34f, 18f, 0.2f), new Color(0.06f, 0.03f, 0.04f)));
        Statique(Cube("Bord table", new Vector3(0f, 0f, 0.25f), new Vector3(11.2f, 7.8f, 0.3f), new Color(0.20f, 0.09f, 0.05f)));
        Statique(Cube("Liseré", new Vector3(0f, 0f, 0.1f), new Vector3(10.4f, 7.0f, 0.1f), dore * 0.7f));
        Statique(Cube("Feutrine", new Vector3(0f, 0f, 0.05f), new Vector3(10.2f, 6.8f, 0.15f), new Color(0.04f, 0.36f, 0.16f)));

        Blackjack b = new GameObject("Blackjack").AddComponent<Blackjack>();
        b.cameraJeu = cam.transform;
        // Cartes du croupier un peu plus bas qu'avant, pour laisser le haut de la table au croupier lui-même
        b.ancreCroupier = new GameObject("Cartes croupier").transform;
        b.ancreCroupier.position = new Vector3(-3.0f, 1.5f, -0.08f);
        b.ancreJoueur = new GameObject("Cartes joueur").transform;
        b.ancreJoueur.position = new Vector3(-3.0f, -0.7f, -0.08f);

        // Paquet à droite, entre les deux mains
        b.paquetVisuel = Statique(Cube("Paquet", new Vector3(3.9f, -0.3f, -0.1f), new Vector3(1f, 1.4f, 0.12f), new Color(0.50f, 0.06f, 0.10f))).transform;
        Texte("Motif paquet", new Vector3(3.9f, -0.3f, -0.18f), new Vector2(0.9f, 1.2f), "♠♥\n♦♣", dore);

        b.totalCroupier = Texte("Total croupier", new Vector3(-4.3f, 1.5f, -0.05f), new Vector2(1.3f, 1.1f), "", creme);
        b.totalJoueur = Texte("Total joueur", new Vector3(-4.3f, -0.7f, -0.05f), new Vector2(1.3f, 1.1f), "", creme);

        // --- Le croupier derrière la table, face au joueur ; son rack de jetons juste devant lui ---
        b.croupier = CreerCroupier(new Vector3(0f, 0f, 0f));

        // --- Jetons : rack du croupier en haut ; en bas : solde et mise (le pari sur la gomme est une notification) ---
        b.rackCroupier = ConstruireRack(new Vector3(0f, 2.45f, -0.3f));   // devant son buste, sous ses mains
        Ombre("Ombre rack", null, new Vector3(0f, 2.05f, -0.03f), new Vector2(4.4f, 0.9f));   // ombre factice (plus d'ombres temps réel)
        foreach (Transform t in b.rackCroupier.GetComponentsInChildren<Transform>()) Statique(t.gameObject);
        b.pileSolde = CreerPile("Pile solde", new Vector3(-4.7f, -3.3f, -0.25f), 5, 15, 5, true);
        b.pileMise = CreerPile("Pile mise", new Vector3(-1.3f, -3.3f, -0.25f), 5, 15, 3, true);

        // --- La gomme debout dans la marge droite, au bord de la table (muette : pas de bulle) ---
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
        p.ombre = Ombre("Ombre " + nom, p.transform, Vector3.zero, Vector2.one).transform;   // placée par PileJetons
        if (avecEtiquette)
        {
            p.etiquette = Texte("Étiquette " + nom, position + new Vector3(0f, 0.3f, -0.3f), new Vector2(2.4f, 0.6f), "", creme);
            p.etiquette.fontSizeMax = 3.5f;
            p.etiquette.fontStyle = FontStyles.Bold;
        }
        return p;
    }


    // Gomme debout (plus haute que large), posée dans la scène au bord droit de la table, en entier.
    // Visage piloté par HumeurGomme : sourcils, yeux (s'ouvrent / se plissent), bouche (sourire → crispée → hurlement),
    // rire quand elle efface, grimace quand on la contre. Elle est muette : aucune bulle, que des sons.
    // AncrageEcran la place selon le format d'écran.
    // Sprites des créas : remplir GommeBlackjack.sprite + les 4 poses, puis désactiver le MeshRenderer du cube et "Visage".
    static GommeBlackjack CreerGommePersonnage(out HumeurGomme humeur)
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

        GommeBlackjack g = go.AddComponent<GommeBlackjack>();
        g.muette = true;                    // au blackjack elle ne parle pas
        humeur = go.AddComponent<HumeurGomme>();
        humeur.sourcils = sourcils;
        humeur.yeux = yeux;
        humeur.bouche = bouche;

        // Elle reste bien visible dans la marge (hors de la zone éclairée) : avant, une lumière ponctuelle l'éclairait ;
        // maintenant son corps et son visage brillent un peu (émissif) et un halo chaud éclaire le bord de table derrière elle.
        g.lueur = LueurGomme;
        foreach (Couleur c in visage.GetComponentsInChildren<Couleur>()) c.lueur = LueurGomme;
        Halo halo = new GameObject("Halo gomme").AddComponent<Halo>();
        halo.couleur = new Color(1f, 0.88f, 0.75f, 0.08f);
        halo.rayonInterieur = 0.05f;
        halo.ordre = -10;   // dessiné avant les textes 3D transparents (sinon il passerait par-dessus)
        halo.transform.localScale = new Vector3(5f, 5f, 1f);
        Ancrer(halo.transform, new Vector2(0.915f, 0.27f), 8.3f);   // juste devant le bord de la table, derrière elle
        Halo ombre = Ombre("Ombre gomme", null, Vector3.zero, new Vector2(1.3f, 2.2f));
        Ancrer(ombre.transform, new Vector2(0.885f, 0.2f), 8.3f);
        return g;
    }

    // Croupier placeholder (cubes) derrière la table, face au joueur : buste en veste noire, plastron blanc,
    // nœud papillon, tête avec visière verte, gants blancs posés sur le rack. Il ne parle pas : Croupier.Faire(geste).
    // Les pièces animées (tête, mains) sont des objets vides à l'échelle 1 : les rotations ne déforment rien.
    // Créas : remplir Croupier.sprite + poses (une par geste) ou Croupier.animateur, puis désactiver "Corps placeholder".
    static Croupier CreerCroupier(Vector3 origine)
    {
        Color veste = new Color(0.08f, 0.07f, 0.08f), peau = new Color(0.96f, 0.80f, 0.66f), blanc = new Color(0.97f, 0.97f, 0.95f);
        Color sombre = new Color(0.12f, 0.05f, 0.06f), rouge = new Color(0.75f, 0.08f, 0.10f), visiere = new Color(0.10f, 0.55f, 0.30f);

        GameObject racine = new GameObject("Croupier");
        racine.transform.position = origine;
        Croupier c = racine.AddComponent<Croupier>();
        Transform placeholder = new GameObject("Corps placeholder").transform;
        placeholder.SetParent(racine.transform, false);

        Transform corps = Vide("Corps", placeholder, origine + new Vector3(0f, 2.8f, -0.05f));
        Piece("Veste", corps, Vector3.zero, new Vector3(1.5f, 0.75f, 0.3f), 0f, veste);
        Piece("Plastron", corps, new Vector3(0f, 0.05f, -0.17f), new Vector3(0.32f, 0.62f, 0.05f), 0f, blanc);
        Piece("Noeud papillon", corps, new Vector3(0f, 0.3f, -0.21f), new Vector3(0.28f, 0.11f, 0.05f), 0f, rouge);

        Transform tete = Vide("Tête", placeholder, origine + new Vector3(0f, 3.22f, -0.1f));
        Piece("Crâne", tete, Vector3.zero, new Vector3(0.58f, 0.58f, 0.4f), 0f, peau);
        Piece("Cheveux", tete, new Vector3(0f, 0.26f, 0f), new Vector3(0.62f, 0.1f, 0.44f), 0f, sombre);
        Piece("Visière", tete, new Vector3(0f, 0.25f, -0.2f), new Vector3(0.7f, 0.05f, 0.22f), 0f, visiere);
        Piece("Nez", tete, new Vector3(0f, -0.02f, -0.23f), new Vector3(0.07f, 0.1f, 0.05f), 0f, Color.Lerp(peau, rouge, 0.25f));
        Transform[] yeux = new Transform[2], sourcils = new Transform[2];
        for (int s = -1; s <= 1; s += 2)
        {
            int i = (s + 1) / 2;
            yeux[i] = Piece("Oeil", tete, new Vector3(s * 0.13f, 0.07f, -0.22f), new Vector3(0.09f, 0.09f, 0.04f), 0f, sombre);
            sourcils[i] = Piece("Sourcil", tete, new Vector3(s * 0.13f, 0.16f, -0.22f), new Vector3(0.15f, 0.03f, 0.04f), 0f, sombre);
        }
        Transform bouche = Piece("Bouche", tete, new Vector3(0f, -0.14f, -0.22f), new Vector3(0.2f, 0.035f, 0.04f), 0f, sombre);

        // Gants blancs posés sur le rack (devant lui). Piece : position locale au placeholder
        Transform mainG = Piece("Main gauche", placeholder, new Vector3(-0.8f, 2.62f, -0.6f), new Vector3(0.3f, 0.22f, 0.12f), 0f, blanc);
        Transform mainD = Piece("Main droite", placeholder, new Vector3(0.8f, 2.62f, -0.6f), new Vector3(0.3f, 0.22f, 0.12f), 0f, blanc);

        c.corps = corps;
        c.tete = tete;
        c.mainGauche = mainG;
        c.mainDroite = mainD;
        c.yeux = yeux;
        c.sourcils = sourcils;
        c.bouche = bouche;
        c.pointJetons = Vide("Point jetons", racine.transform, origine + new Vector3(0f, 2.7f, -0.3f));

        // Emplacement du sprite des créas (vide pour l'instant : le placeholder en cubes reste visible)
        SpriteRenderer sr = new GameObject("Sprite croupier (créas)").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(racine.transform, false);
        sr.transform.position = origine + new Vector3(0f, 3.0f, -0.4f);
        c.sprite = sr;

        // Avant : une petite lumière ponctuelle de face. Maintenant : ses pièces brillent un peu (émissif)
        foreach (Couleur k in placeholder.GetComponentsInChildren<Couleur>()) k.lueur = LueurCroupier;
        return c;
    }

    // Réglages de la lumière unique du blackjack (remplace spot + 2 lumières ponctuelles)
    const float IntensiteLumiereTable = 0.8f;
    const float LueurGomme = 0f;      // la lumière de la table l'éclaire déjà assez (0.3 : trop vive)
    const float LueurCroupier = 0.1f;

    // Le "pool" de lumière de l'ancien spot : un halo inverse posé juste devant le feutre, qui assombrit
    // le mur, le bord de la table et les marges (les cartes, jetons et personnages sont devant lui : non touchés)
    static void HaloSpot()
    {
        Halo h = new GameObject("Halo spot (zone éclairée)").AddComponent<Halo>();
        h.inverse = true;
        h.couleur = new Color(0f, 0f, 0f, 0.85f);
        h.rayonInterieur = 0.12f;
        h.rayonExterieur = 0.62f;
        h.ordre = -20;      // dessiné avant tous les autres transparents (textes 3D, halo de la gomme)
        // Centré vers le haut de la table : c'est là que le spot (devant, en hauteur) éclairait le plus
        h.transform.position = new Vector3(0f, 1.3f, -0.03f);   // juste devant le feutre (face avant à z = -0.025)
        h.transform.localScale = new Vector3(26f, 22f, 1f);

        // Le point le plus éclairé du spot, en haut du feutre (devant le croupier) : une lueur claire posée sur le feutre
        Halo chaud = new GameObject("Halo spot (point chaud)").AddComponent<Halo>();
        chaud.couleur = new Color(1f, 0.97f, 0.88f, 0.22f);
        chaud.rayonInterieur = 0.05f;
        chaud.ordre = -18;
        chaud.transform.position = new Vector3(0f, 1.9f, -0.03f);
        chaud.transform.localScale = new Vector3(10f, 8f, 1f);
    }

    // Ombre factice : une tache sombre et floue posée juste devant le feutre (un seul quad, aucune passe d'ombre)
    static Halo Ombre(string nom, Transform parent, Vector3 position, Vector2 taille)
    {
        Halo h = new GameObject(nom).AddComponent<Halo>();
        h.couleur = new Color(0f, 0f, 0f, 0.5f);
        h.rayonInterieur = 0.25f;
        h.ordre = -15;      // après le halo du spot, avant les textes 3D
        if (parent != null) h.transform.SetParent(parent, false);
        h.transform.position = parent != null ? parent.position : position;
        h.transform.localScale = new Vector3(taille.x, taille.y, 1f);
        return h;
    }

    static GameObject Statique(GameObject go)
    {
        GameObjectUtility.SetStaticEditorFlags(go, StaticEditorFlags.BatchingStatic);
        return go;
    }

    static Transform Vide(string nom, Transform parent, Vector3 positionMonde)
    {
        Transform t = new GameObject(nom).transform;
        t.SetParent(parent, false);
        t.position = positionMonde;
        return t;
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
    //   au centre : chrono de décision entre les deux mains ; en fin de main, UN mot géant (sur une étoile) ;
    //   à gauche  : panneau AVANTAGES dans la marge, hors de la table ; au-dessus, le rappel du pari (icône gomme) ;
    //   en bas    : une ligne d'aide ;
    //   par-dessus : le titre (même bloc que le résultat), l'écran titre (JOUER / ENTRAÎNEMENT), les commandes
    //                en icônes, la notification de pari ; à droite, le bandeau et les aides de l'entraînement.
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

        // --- Chrono de décision, entre les deux mains (centre de la table ≈ x +45 px). Plus de message de phase :
        //     c'est le croupier qui annonce, par gestes ---
        Image pc = Panneau("Chrono décision", racine, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(45f, 40f), new Vector2(460f, 54f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        b.blocChrono = pc.gameObject;
        b.texteChrono = TexteUI("Temps", pc.transform, new Vector2(0f, 0f), new Vector2(0.3f, 1f), Vector2.zero, Vector2.zero, 36, Color.white, TextAlignmentOptions.Center);
        Image fondBarre = Panneau("Fond barre", pc.transform, new Vector2(0.3f, 0.5f), new Vector2(0.3f, 0.5f), new Vector2(0f, 0.5f), Vector2.zero, new Vector2(300f, 22f), new Color(0.18f, 0.18f, 0.18f, 1f));
        b.barreChrono = Panneau("Barre", fondBarre.transform, Vector2.zero, Vector2.one, new Vector2(0f, 0.5f), Vector2.zero, Vector2.zero, dore).rectTransform;

        // --- Panneau AVANTAGES dans la marge gauche (le bord de la table est à ≈ 390 px) ---
        Image bordAv = Panneau("Avantages", racine, new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 40f), new Vector2(360f, 240f), dore * 0.85f);
        Image pa = Panneau("Fond avantages", bordAv.transform, Vector2.zero, Vector2.one, new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(-8f, -8f), new Color(0.06f, 0.035f, 0.04f, 1f));
        TexteUI("Titre avantages", pa.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -34f), new Vector2(-24f, 50f), 34, dore, TextAlignmentOptions.Center).text = "<b>AVANTAGES</b>";
        TexteUI("Sous-titre avantages", pa.transform, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, -70f), new Vector2(-24f, 30f), 24, clair, TextAlignmentOptions.Center).text = "joystick, pendant ton tour";
        b.avantageSuivante = LigneAvantage("Voir la suivante", pa.transform, -124f);
        b.avantageDoubler = LigneAvantage("Doubler", pa.transform, -186f);

        // --- Petit chiffre qui surgit (bonus de provocation), au-dessus des mains ---
        b.texteGain = TexteUI("Gain", racine, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(45f, 105f), new Vector2(1000f, 220f), 140, dore, TextAlignmentOptions.Center);
        b.texteGain.fontStyle = FontStyles.Bold;

        // --- Résultat : étoile (2 carrés tournés) + bandeau sombre + UN mot géant, et le chiffre en dessous ---
        RectTransform res = new GameObject("Résultat", typeof(RectTransform)).GetComponent<RectTransform>();
        res.SetParent(racine, false);
        res.anchorMin = res.anchorMax = new Vector2(0.5f, 0.5f);
        res.anchoredPosition = new Vector2(45f, 60f);
        res.sizeDelta = new Vector2(1100f, 520f);
        b.blocResultat = res;
        b.eclatResultat = new Image[2];
        for (int i = 0; i < 2; i++)
        {
            b.eclatResultat[i] = Panneau("Éclat " + (i + 1), res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(430f, 430f), dore);
            b.eclatResultat[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, i * 45f);
        }
        Panneau("Bandeau mot", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(1000f, 200f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        b.motResultat = TexteUI("Mot", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 20f), new Vector2(980f, 200f), 170, dore, TextAlignmentOptions.Center);
        b.motResultat.fontStyle = FontStyles.Bold;
        b.motResultat.enableAutoSizing = true;
        b.motResultat.fontSizeMin = 60f;
        b.motResultat.fontSizeMax = 170f;
        // Le chiffre est l'enfant de son bandeau : le Blackjack masque le bandeau quand il n'y a pas de chiffre
        Image bandeauChiffre = Panneau("Bandeau chiffre", res, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -150f), new Vector2(360f, 96f), new Color(0.03f, 0.02f, 0.02f, 0.85f));
        b.chiffreResultat = TexteUI("Chiffre", bandeauChiffre.transform, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero, 76, dore, TextAlignmentOptions.Center);
        b.chiffreResultat.fontStyle = FontStyles.Bold;
        res.gameObject.SetActive(false);

        ConstruireRappelPari(b, racine);
        ConstruireEntrainement(b, racine);
        ConstruireMenuTitre(b, racine);
        ConstruireCommandes(b, racine);
        ConstruireNotifPari(b, racine);
        ConstruireAide(b, racine);
    }

    // ---------- Icônes d'interface (placeholders : les créas pourront remplacer les Image par des sprites) ----------

    static readonly Color violetPari = new Color(0.62f, 0.25f, 0.85f);
    static readonly Color couleurB1 = new Color(0.20f, 0.75f, 0.30f), couleurB2 = new Color(0.85f, 0.20f, 0.20f), couleurB3 = new Color(0.20f, 0.45f, 0.90f);

    static Sprite SpriteRond => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/Knob.psd");
    static Sprite SpriteArrondi => AssetDatabase.GetBuiltinExtraResource<Sprite>("UI/Skin/UISprite.psd");

    static RectTransform Groupe(string nom, Transform parent, Vector2 pos, Vector2 taille)
    {
        RectTransform r = new GameObject(nom, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = new Vector2(0.5f, 0.5f);
        r.anchoredPosition = pos;
        r.sizeDelta = taille;
        return r;
    }

    static Image Forme(string nom, Transform parent, Vector2 pos, Vector2 taille, Color couleur, Sprite sprite = null, float angle = 0f)
    {
        Image i = Panneau(nom, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, taille, couleur);
        if (sprite != null) { i.sprite = sprite; i.type = sprite == SpriteArrondi ? Image.Type.Sliced : Image.Type.Simple; }
        i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        return i;
    }

    static TextMeshProUGUI Etiquette(string nom, Transform parent, Vector2 pos, Vector2 taille, string texte, float police, Color couleur)
    {
        TextMeshProUGUI t = TexteUI(nom, parent, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, taille, police, couleur, TextAlignmentOptions.Center);
        t.text = texte;
        t.fontStyle = FontStyles.Bold;
        t.enableAutoSizing = true;          // ne déborde jamais de sa case
        t.fontSizeMax = police;
        t.fontSizeMin = police * 0.4f;
        return t;
    }

    // Cadre arrondi : bord coloré + fond sombre
    static RectTransform Cadre(string nom, Transform parent, Vector2 pos, Vector2 taille, Color bord)
    {
        Image b = Forme(nom, parent, pos, taille, bord, SpriteArrondi);
        Forme("Fond", b.transform, Vector2.zero, taille - new Vector2(10f, 10f), new Color(0.06f, 0.035f, 0.04f, 0.96f), SpriteArrondi);
        return b.rectTransform;
    }

    // La gomme en petit : corps rose, bande bleue, yeux, sourcils narquois, sourire en coin
    static RectTransform IconeGomme(string nom, Transform parent, Vector2 pos, float h)
    {
        Color rose = new Color(1f, 0.65f, 0.78f), sombre = new Color(0.12f, 0.05f, 0.06f);
        RectTransform g = Groupe(nom, parent, pos, new Vector2(h * 0.62f, h));
        Forme("Corps", g, Vector2.zero, new Vector2(h * 0.62f, h), rose, SpriteArrondi);
        Forme("Bande", g, new Vector2(0f, -h * 0.3f), new Vector2(h * 0.64f, h * 0.2f), new Color(0.2f, 0.35f, 0.85f));
        for (int s = -1; s <= 1; s += 2)
        {
            Forme("Oeil", g, new Vector2(s * h * 0.13f, h * 0.17f), Vector2.one * h * 0.17f, Color.white, SpriteRond);
            Forme("Pupille", g, new Vector2(s * h * 0.13f - h * 0.025f, h * 0.15f), Vector2.one * h * 0.08f, sombre, SpriteRond);
            Forme("Sourcil", g, new Vector2(s * h * 0.13f, h * 0.31f), new Vector2(h * 0.2f, h * 0.035f), sombre, null, s * -14f);
        }
        Forme("Bouche", g, new Vector2(0f, h * 0.01f), new Vector2(h * 0.26f, h * 0.04f), sombre, null, -12f);
        return g;
    }

    // Bouton de la borne : rond coloré + son nom
    static RectTransform IconeBouton(string nom, Transform parent, Vector2 pos, float d, string libelle, Color couleur)
    {
        RectTransform g = Groupe(nom, parent, pos, Vector2.one * d);
        Forme("Bord", g, Vector2.zero, Vector2.one * d, Color.Lerp(couleur, Color.black, 0.45f), SpriteRond);
        Forme("Dessus", g, new Vector2(0f, d * 0.04f), Vector2.one * d * 0.84f, couleur, SpriteRond);
        Etiquette("Nom", g, new Vector2(0f, d * 0.04f), Vector2.one * d, libelle, d * 0.36f, Color.white);
        return g;
    }

    // Joystick : socle rond, manche incliné dans la direction, flèches autour
    static RectTransform IconeJoystick(string nom, Transform parent, Vector2 pos, float d, string fleches)
    {
        RectTransform g = Groupe(nom, parent, pos, Vector2.one * d);
        Forme("Socle", g, new Vector2(0f, -d * 0.25f), new Vector2(d * 0.8f, d * 0.3f), new Color(0.25f, 0.25f, 0.28f), SpriteRond);
        Forme("Manche", g, new Vector2(0f, -d * 0.05f), new Vector2(d * 0.1f, d * 0.4f), new Color(0.55f, 0.55f, 0.6f));
        Forme("Boule", g, new Vector2(0f, d * 0.18f), Vector2.one * d * 0.34f, couleurB2, SpriteRond);
        Etiquette("Flèches", g, new Vector2(0f, d * 0.18f), Vector2.one * d * 1.25f, fleches, d * 0.26f, new Color(0.37f, 0.89f, 1f));
        return g;
    }

    static RectTransform IconeCarte(string nom, Transform parent, Vector2 pos, float h, string contenu, Color fond, Color encre)
    {
        RectTransform g = Groupe(nom, parent, pos, new Vector2(h * 0.7f, h));
        Forme("Carte", g, Vector2.zero, new Vector2(h * 0.7f, h), fond, SpriteArrondi);
        Etiquette("Signe", g, Vector2.zero, new Vector2(h * 0.7f, h), contenu, h * 0.5f, encre);
        return g;
    }

    static RectTransform IconeJetons(string nom, Transform parent, Vector2 pos, float d)
    {
        RectTransform g = Groupe(nom, parent, pos, Vector2.one * d);
        Color[] c = { new Color(0.80f, 0.12f, 0.12f), new Color(0.15f, 0.35f, 0.85f), new Color(0.10f, 0.55f, 0.25f) };
        for (int i = 0; i < 3; i++)
        {
            Forme("Jeton", g, new Vector2(0f, -d * 0.3f + i * d * 0.22f), new Vector2(d * 0.8f, d * 0.3f), Color.Lerp(c[i], Color.black, 0.3f), SpriteRond);
            Forme("Dessus", g, new Vector2(0f, -d * 0.27f + i * d * 0.22f), new Vector2(d * 0.8f, d * 0.26f), c[i], SpriteRond);
        }
        return g;
    }

    static RectTransform Eclat(string nom, Transform parent, Vector2 pos, float taille, Color couleur, out Image[] carres)
    {
        RectTransform g = Groupe(nom, parent, pos, Vector2.one * taille);
        carres = new Image[2];
        for (int i = 0; i < 2; i++) carres[i] = Forme("Carré " + (i + 1), g, Vector2.zero, Vector2.one * taille, i == 0 ? couleur : Color.Lerp(couleur, Color.black, 0.35f), null, i * 45f);
        return g;
    }

    // Rappel du pari pendant la main : petite gomme + montant, en haut à gauche (au-dessus du panneau AVANTAGES)
    static void ConstruireRappelPari(Blackjack b, Transform racine)
    {
        // Assez large pour « PARI REMBOURSÉ » en fin de main (voir Blackjack.largeurRappelPari)
        RectTransform r = Groupe("Rappel pari", racine, Vector2.zero, new Vector2(b.largeurRappelPari, 110f));
        r.anchorMin = r.anchorMax = new Vector2(0f, 1f);
        r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(16f, -140f);
        RectTransform c = Cadre("Cadre", r, Vector2.zero, r.sizeDelta, violetPari);
        IconeGomme("Gomme", c, new Vector2(-r.sizeDelta.x / 2f + 50f, 0f), 84f);
        b.texteRappelPari = Etiquette("Montant", c, new Vector2(50f, 0f), new Vector2(r.sizeDelta.x - 120f, 90f), "", 56f, new Color(0.85f, 0.6f, 1f));
        b.rappelPari = r;
        r.gameObject.SetActive(false);
    }

    // Commandes en icônes (1re visite) : deux colonnes "commande → effet", et B1 qui pulse pour jouer.
    // Un seul mot par ligne, aucune phrase.
    static void ConstruireCommandes(Blackjack b, Transform racine)
    {
        RectTransform p = Groupe("Commandes", racine, new Vector2(45f, 30f), new Vector2(1240f, 660f));
        RectTransform c = Cadre("Cadre", p, Vector2.zero, p.sizeDelta, dore * 0.85f);
        float[] ys = { 205f, 85f, -35f, -155f };
        Ligne(c, -310f, ys[0], IconeJoystick("Joystick", c, Vector2.zero, 100f, "▲\n\n▼"), IconeJetons("Jetons", c, Vector2.zero, 80f), "MISE");
        Ligne(c, -310f, ys[1], IconeJoystick("Joystick", c, Vector2.zero, 100f, "◄   ►"), IconeGomme("Gomme", c, Vector2.zero, 90f), "PARI");
        Ligne(c, -310f, ys[2], IconeBouton("B1", c, Vector2.zero, 90f, "B1", couleurB1), IconeCarte("Carte", c, Vector2.zero, 90f, "+", creme, new Color(0.08f, 0.08f, 0.08f)), "CARTE");
        Ligne(c, -310f, ys[3], IconeBouton("B2", c, Vector2.zero, 90f, "B2", couleurB2), IconeCarte("Carte", c, Vector2.zero, 90f, "=", creme, new Color(0.08f, 0.08f, 0.08f)), "RESTER");
        Ligne(c, 310f, ys[0], IconeBouton("B3", c, Vector2.zero, 90f, "B3", couleurB3), IconeGomme("Gomme", c, Vector2.zero, 90f), "PICHENETTE");
        Ligne(c, 310f, ys[1], IconeJoystick("Joystick", c, Vector2.zero, 100f, "▲"), IconeCarte("Carte", c, Vector2.zero, 90f, "?", new Color(0.50f, 0.06f, 0.10f), dore), "VOIR");
        Ligne(c, 310f, ys[2], IconeJoystick("Joystick", c, Vector2.zero, 100f, "►"), IconeCarte("Carte", c, Vector2.zero, 90f, "x2", creme, new Color(0.85f, 0.45f, 0f)), "DOUBLER");

        // En bas : B1 (qui pulse) → ►
        RectTransform go = Groupe("Continuer", c, new Vector2(0f, -262f), new Vector2(260f, 110f));
        IconeBouton("B1", go, new Vector2(-55f, 0f), 100f, "B1", couleurB1);
        Etiquette("Jouer", go, new Vector2(65f, 0f), new Vector2(100f, 100f), "►", 80f, couleurB1);
        b.boutonContinuer = go;
        b.blocCommandes = p;
        p.gameObject.SetActive(false);
    }

    // Écran titre, après "BLACKJACK" : deux choix en icônes. B1 → JOUER (jetons), B3 → ENTRAÎNEMENT (la gomme).
    // ENTRAÎNEMENT a son CanvasGroup : le Blackjack le grise pendant une partie. Un message bref en dessous.
    static void ConstruireMenuTitre(Blackjack b, Transform racine)
    {
        RectTransform p = Groupe("Écran titre", racine, new Vector2(45f, 30f), new Vector2(1100f, 560f));
        RectTransform c = Cadre("Cadre", p, Vector2.zero, p.sizeDelta, dore * 0.85f);

        RectTransform jouer = Groupe("Jouer", c, new Vector2(-265f, 40f), new Vector2(440f, 360f));
        Cadre("Cadre", jouer, Vector2.zero, jouer.sizeDelta, couleurB1);
        IconeJetons("Jetons", jouer, new Vector2(0f, 80f), 130f);
        Etiquette("Mot", jouer, new Vector2(0f, -40f), new Vector2(400f, 90f), "JOUER", 70f, creme);
        b.boutonJouer = IconeBouton("B1", jouer, new Vector2(0f, -140f), 100f, "B1", couleurB1);

        RectTransform ent = Groupe("Entraînement", c, new Vector2(265f, 40f), new Vector2(440f, 360f));
        Cadre("Cadre", ent, Vector2.zero, ent.sizeDelta, couleurB3);
        IconeGomme("Gomme", ent, new Vector2(0f, 80f), 140f);
        Etiquette("Mot", ent, new Vector2(0f, -40f), new Vector2(400f, 90f), "ENTRAÎNEMENT", 60f, creme);
        IconeBouton("B3", ent, new Vector2(0f, -140f), 100f, "B3", couleurB3);
        b.choixEntrainement = ent.gameObject.AddComponent<CanvasGroup>();

        b.messageMenu = Etiquette("Message", c, new Vector2(0f, -205f), new Vector2(1000f, 70f), "", 40f, new Color(1f, 0.45f, 0.45f));
        b.blocMenu = p;
        p.gameObject.SetActive(false);
    }

    // Entraînement : bandeau permanent dans la marge droite, en haut (hors de la table)
    static void ConstruireEntrainement(Blackjack b, Transform racine)
    {
        RectTransform r = Groupe("Bandeau entraînement", racine, Vector2.zero, new Vector2(290f, 70f));
        r.anchorMin = r.anchorMax = new Vector2(1f, 1f);
        r.pivot = new Vector2(1f, 1f);
        r.anchoredPosition = new Vector2(-12f, -134f);
        RectTransform c = Cadre("Cadre", r, Vector2.zero, r.sizeDelta, couleurB3);
        Etiquette("Mot", c, Vector2.zero, new Vector2(270f, 60f), "ENTRAÎNEMENT", 40f, new Color(0.37f, 0.89f, 1f));
        b.bandeauEntrainement = r;
        r.gameObject.SetActive(false);
    }

    // Aide de l'entraînement (une à la fois) : dans la marge droite, au-dessus de la gomme
    static void ConstruireAide(Blackjack b, Transform racine)
    {
        RectTransform r = Groupe("Aide entraînement", racine, Vector2.zero, new Vector2(296f, 250f));
        r.anchorMin = r.anchorMax = new Vector2(1f, 0.5f);
        r.pivot = new Vector2(1f, 0.5f);
        r.anchoredPosition = new Vector2(-10f, 60f);
        RectTransform c = Cadre("Cadre", r, Vector2.zero, r.sizeDelta, dore);
        b.texteAide = Etiquette("Texte", c, Vector2.zero, new Vector2(270f, 225f), "", 64f, creme);
        b.blocAide = r;
        r.gameObject.SetActive(false);
    }

    // Une ligne de commandes : [commande] → [effet] MOT (les icônes sont déplacées à leur place)
    static void Ligne(Transform parent, float x, float y, RectTransform commande, RectTransform effet, string mot)
    {
        commande.anchoredPosition = new Vector2(x - 200f, y);
        Etiquette("Flèche", parent, new Vector2(x - 115f, y), new Vector2(60f, 80f), "→", 54f, creme);
        effet.anchoredPosition = new Vector2(x - 40f, y);
        TextMeshProUGUI t = Etiquette("Mot " + mot, parent, new Vector2(x + 140f, y), new Vector2(260f, 80f), mot, 40f, creme);
        t.alignment = TextAlignmentOptions.Left;
    }

    // Notification du pari « je vais la contrer » : elle glisse avant la distribution. Étoile + gomme, "TU LA CONTRES ?", ◄ montant ►, B1.
    static void ConstruireNotifPari(Blackjack b, Transform racine)
    {
        RectTransform n = Groupe("Notification pari", racine, new Vector2(45f, 40f), new Vector2(1120f, 330f));
        RectTransform c = Cadre("Cadre", n, Vector2.zero, n.sizeDelta, violetPari);
        Eclat("Éclat", c, new Vector2(-400f, 0f), 250f, violetPari, out Image[] carres);
        b.eclatNotifPari = carres;
        IconeGomme("Gomme", c, new Vector2(-400f, 0f), 210f);
        b.motNotifPari = Etiquette("Mot", c, new Vector2(-50f, 0f), new Vector2(420f, 160f), b.texteNotifPari, 110f, creme);
        Etiquette("Flèche gauche", c, new Vector2(180f, 0f), new Vector2(80f, 120f), "◄", 80f, new Color(0.37f, 0.89f, 1f));
        b.montantNotifPari = Etiquette("Montant", c, new Vector2(310f, 0f), new Vector2(180f, 160f), "0", 120f, new Color(0.85f, 0.6f, 1f));
        Etiquette("Flèche droite", c, new Vector2(440f, 0f), new Vector2(80f, 120f), "►", 80f, new Color(0.37f, 0.89f, 1f));
        IconeBouton("B1", c, new Vector2(470f, -112f), 80f, "B1", couleurB1);
        b.notifPari = n;
        n.gameObject.SetActive(false);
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
        PreparationBorne.AjouterInterfaceAnatidae(scene);   // bouton blanc, retour après 60 s, saisie du score, attract mode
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
