using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================================================
//  ENTRAÎNEMENT ET TUTORIEL : l'interface commune à tous les mini-jeux (blackjack, machine à sous, roue)
// =====================================================================================================
//
// Le mode entraînement est choisi dans le HUB (cube ENTRAÎNEMENT, voir CasinoCamera). Il vaut pour toute la
// salle et tous les mini-jeux jusqu'au retour au hub (B2 dans la salle) :
//   - aucune GameSession : pas de chrono de partie, jetons fictifs, rien n'est envoyé (borne, site) ;
//   - une PartieEntrainement persistante (DontDestroyOnLoad) qui remplace la GameSession ;
//   - une ambiance bleutée et un bandeau "ENTRAÎNEMENT" posés tout seuls dans chaque scène (AmbianceEntrainement).
//
// ---- 1. Lire la partie et savoir si on est en entraînement -------------------------------------------
//
//   Partie partie = Partie.Obtenir();       // au Start du mini-jeu, À LA PLACE de GameSession.Get() :
//                                           // l'entraînement s'il est actif, sinon la vraie partie (créée si besoin)
//   bool ent = Tutoriel.EnEntrainement;     // ou partie.Entrainement
//
//   Partie a tout ce qu'il faut : Jetons, Miser / MiserADette / Payer / Encaisser, Victoire / Defaite,
//   Multiplicateur, GainAvecEffets, Chauffer / Chaleur, la gomme (TailleGomme, GommeAAgi...), EnCours.
//   Ce qui n'existe qu'en vraie partie (TempsRestant, attaque du score...) : tester "partie is GameSession g".
//   Les trois mini-jeux sont adaptés. Pour un nouveau : ajouter sa scène dans CasinoCamera.scenesAvecEntrainement
//   (générateur BuildCasinoScene), sinon le hub refuse d'y entrer en entraînement.
//
// ---- 2. Ajouter des étapes de tutoriel -----------------------------------------------------------------
//
//   Tutoriel.Etape("slot.levier", "LE LEVIER", "Appuie pour lancer les rouleaux.",
//                  Picto.Bouton(1), Picto.Fleche, Picto.Texte("7 7 7"));
//
//   - N'affiche rien hors entraînement, ni si les tutoriels sont coupés (CasinoCamera > Réglages entraînement),
//     ni si cette clé a déjà été montrée pendant cet entraînement : on peut l'appeler sans précaution,
//     au moment exact où la mécanique arrive. Renvoie vrai si l'étape va être montrée.
//   - Le jeu est FIGÉ (Time.timeScale = 0) tant que l'étape est affichée, et les entrées sont bloquées
//     (AttractMode.EntreesBloquees est vrai : le tester avant de lire les boutons, comme pour l'attract mode).
//     B1 ferme l'étape ; le B1 qui la ferme n'arrive pas au jeu. Plusieurs étapes appelées ensemble
//     s'enchaînent dans l'ordre.
//   - Dans une coroutine, "yield return Tutoriel.Attendre();" attend que toutes les étapes soient fermées.
//   - Pictogrammes : Picto.Bouton(1|2|3), Picto.Joystick("▲"), Picto.Carte("A"), Picto.CarteEffacee,
//     Picto.CarteSpeciale(couleur, "★"), Picto.Gomme(colere 0..1), Picto.Jetons, Picto.Chrono, Picto.Chauffe,
//     Picto.Texte("21"), Picto.Fleche ("→").
//   - Tutoriel.DejaVu("cle") : vrai si l'étape a déjà été montrée (pour les enchaîner sur plusieurs tours).
//   - Tutoriel.Revoir(titre, texte, pictos...) : montre un écran même déjà vu (récapitulatif à la demande,
//     conseil qui dépend de la situation). Seulement en entraînement.
//
// ---- 3. Divers ---------------------------------------------------------------------------------------------
//
//   Tutoriel.Message("Texte", 2f)            : petit message en bas de l'écran (tous modes, sans figer le jeu).
//   Tutoriel.PlacerBandeau(ancre, position)  : déplace le bandeau "ENTRAÎNEMENT" s'il cache le HUD du mini-jeu
//                                              (ancre en 0..1 sur l'écran, position en pixels de 1920x1080).
//
// L'affichage est construit au premier appel, dans la scène courante (aucune référence à remplir).
public class Tutoriel : MonoBehaviour
{
    // ---------- API statique ----------

    public static bool EnEntrainement => PartieEntrainement.Instance != null;
    public static Partie PartieEnCours => Partie.Active;

    // Une étape est affichée (le jeu est figé)
    public static bool Ouvert => instance != null && instance.courante != null;
    // Le jeu doit ignorer ses entrées : étape affichée, ou B1 qui l'a fermée pas encore relâché
    public static bool BloqueEntrees => instance != null && (instance.courante != null || instance.attendRelache);

    // Les tutoriels s'affichent dans la partie en cours (plus de mode entraînement) ; B2 pendant une étape
    // les passe jusqu'à la fin de la partie.
    const string CleCoupe = "tuto.coupe";
    public static bool Actifs
    {
        get
        {
            Partie p = Partie.Active;
            if (p == null || p.DejaVisite(CleCoupe)) return false;
            return !(p is PartieEntrainement e) || e.reglages.tutoriels;
        }
    }

    public static bool Etape(string cle, string titre, string texte, params Picto[] pictos)
    {
        Partie p = Partie.Active;
        if (!Actifs) return false;
        if (!p.PremiereVisite("tuto." + cle)) return false;
        Tutoriel t = Obtenir();
        t.file.Enqueue(new Donnees { titre = titre, texte = texte, pictos = pictos });
        if (t.courante == null) t.Ouvrir(t.file.Dequeue());   // figé tout de suite, pas à l'image suivante
        return true;
    }

    // Réaffiche un écran même déjà vu (récapitulatif demandé par le joueur, conseil qui dépend de la situation).
    // Seulement en entraînement, même si les étapes automatiques sont coupées.
    public static void Revoir(string titre, string texte, params Picto[] pictos)
    {
        if (Partie.Active == null) return;
        Tutoriel t = Obtenir();
        t.file.Enqueue(new Donnees { titre = titre, texte = texte, pictos = pictos });
        if (t.courante == null) t.Ouvrir(t.file.Dequeue());
    }

    public static bool DejaVu(string cle) => Partie.Active != null && Partie.Active.DejaVisite("tuto." + cle);

    public static IEnumerator Attendre()
    {
        while (instance != null && (instance.courante != null || instance.file.Count > 0)) yield return null;
    }

    public static void Message(string texte, float duree = 2f) => Obtenir().AfficherMessage(texte, duree);

    public static void PlacerBandeau(Vector2 ancre, Vector2 position) => AmbianceEntrainement.PlacerBandeau(ancre, position);

    // ---------- Réglages d'affichage (l'objet est créé en jeu : valeurs par défaut) ----------

    public string bouton = "P1_B1";
    public string boutonPasser = "P1_B2";     // passe tout le tutoriel de la partie
    public float delaiAvantB1 = 0.45f;       // évite de fermer l'étape avec un appui déjà en cours
    public int ordreCanvas = 800;            // sous l'attract mode (900), au-dessus du jeu
    public Color couleurCadre = new Color(0.37f, 0.89f, 1f);
    public Color couleurFond = new Color(0.05f, 0.07f, 0.12f, 0.97f);
    public Color couleurTitre = new Color(0.95f, 0.80f, 0.30f);
    public Color couleurTexte = new Color(0.95f, 0.91f, 0.85f);

    class Donnees { public string titre, texte; public Picto[] pictos; }

    static Tutoriel instance;
    readonly Queue<Donnees> file = new Queue<Donnees>();
    Donnees courante;
    bool attendRelache, fige;
    float ouverteA, echelleAvant = 1f;

    GameObject racine, voile, panneau, blocMessage;
    TextMeshProUGUI txtTitre, txtTexte, txtMessage;
    RectTransform rangee, rtB1;
    Coroutine routineMessage;

    static Tutoriel Obtenir()
    {
        if (instance == null) new GameObject("Tutoriel").AddComponent<Tutoriel>();   // dans la scène courante
        return instance;
    }

    void Awake()
    {
        instance = this;
        Construire();
    }

    void OnDestroy()
    {
        if (fige) Time.timeScale = echelleAvant > 0f ? echelleAvant : 1f;   // jamais de jeu figé après un changement de scène
        if (instance == this) instance = null;
    }

    void Update()
    {
        float t = Time.unscaledTime;
        if (courante == null)
        {
            if (file.Count > 0) { Ouvrir(file.Dequeue()); return; }
            if (attendRelache && !Input.GetButton(bouton) && !Input.GetButton(boutonPasser)) attendRelache = false;
            return;
        }

        // B1 qui pulse
        rtB1.localScale = Vector3.one * (1f + 0.12f * Mathf.Abs(Mathf.Sin(t * 4f)));
        // Arrivée du panneau (temps réel : le jeu est figé)
        float k = Mathf.Clamp01((t - ouverteA) / 0.22f);
        panneau.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, 1f - (1f - k) * (1f - k));

        bool demo = AttractMode.DemoAffichee;   // la démonstration passe par-dessus : B1 ne compte pas
        if (!demo && t - ouverteA >= delaiAvantB1 && Input.GetButtonDown(boutonPasser))
        {
            // B2 : plus aucun tutoriel jusqu'à la fin de la partie (le B2 n'arrive pas au jeu)
            Sons.Jouer(Son.Clac);
            if (Partie.Active != null) Partie.Active.PremiereVisite(CleCoupe);
            file.Clear();
            courante = null;
            attendRelache = true;
            Fermer();
            return;
        }
        if (!demo && t - ouverteA >= delaiAvantB1 && Input.GetButtonDown(bouton))
        {
            Sons.Jouer(Son.Clac);
            courante = null;
            attendRelache = true;   // le B1 qui ferme n'arrive pas au jeu
            if (file.Count > 0) Ouvrir(file.Dequeue());
            else Fermer();
        }
    }

    void Ouvrir(Donnees d)
    {
        courante = d;
        if (!fige)
        {
            echelleAvant = Time.timeScale;
            Time.timeScale = 0f;
            fige = true;
        }
        ouverteA = Time.unscaledTime;
        txtTitre.text = d.titre ?? "";
        txtTexte.text = d.texte ?? "";
        for (int i = rangee.childCount - 1; i >= 0; i--) Destroy(rangee.GetChild(i).gameObject);
        if (d.pictos != null)
            foreach (Picto p in d.pictos) Dessiner(p, rangee);
        racine.SetActive(true);
        voile.SetActive(true);
        panneau.SetActive(true);
        Sons.Jouer(Son.Claque);
    }

    void Fermer()
    {
        voile.SetActive(false);
        panneau.SetActive(false);
        if (fige) { Time.timeScale = echelleAvant > 0f ? echelleAvant : 1f; fige = false; }
    }

    void AfficherMessage(string texte, float duree)
    {
        if (routineMessage != null) StopCoroutine(routineMessage);
        routineMessage = StartCoroutine(RoutineMessage(texte, duree));
    }

    IEnumerator RoutineMessage(string texte, float duree)
    {
        racine.SetActive(true);
        txtMessage.text = texte;
        blocMessage.SetActive(true);
        Transform tr = blocMessage.transform;
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime) { tr.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.08f, t / 0.18f); yield return null; }
        tr.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(duree);
        blocMessage.SetActive(false);
        routineMessage = null;
    }

    // ---------- Construction ----------

    void Construire()
    {
        racine = new GameObject("Tutoriel (affichage)", typeof(RectTransform));
        racine.transform.SetParent(transform, false);
        Canvas canvas = racine.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = ordreCanvas;
        CanvasScaler scaler = racine.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Transform r = racine.transform;

        // Voile léger : on voit le jeu figé derrière
        voile = Ui.Plein("Voile", r, new Color(0f, 0f, 0f, 0.45f)).gameObject;

        RectTransform p = Ui.Groupe("Panneau", r, new Vector2(0f, 40f), new Vector2(1180f, 560f));
        panneau = p.gameObject;
        Ui.Forme("Cadre", p, Vector2.zero, p.sizeDelta, couleurCadre, Ui.Arrondi);
        Ui.Forme("Fond", p, Vector2.zero, p.sizeDelta - new Vector2(12f, 12f), couleurFond, Ui.Arrondi);
        txtTitre = Ui.Texte("Titre", p, new Vector2(0f, 205f), new Vector2(1100f, 100f), "", 76f, couleurTitre);
        rangee = Ui.Groupe("Pictos", p, new Vector2(0f, 45f), new Vector2(1100f, 190f));
        HorizontalLayoutGroup h = rangee.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 26f;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        txtTexte = Ui.Texte("Texte", p, new Vector2(-60f, -150f), new Vector2(940f, 170f), "", 46f, couleurTexte);
        txtTexte.fontStyle = FontStyles.Normal;
        rtB1 = Ui.Groupe("Continuer", p, new Vector2(500f, -205f), new Vector2(110f, 110f));
        Picto.DessinerBouton(rtB1, 1, 96f);
        Ui.Texte("Passer", p, new Vector2(-400f, -235f), new Vector2(360f, 44f), "B2 : passer le tuto", 28f, new Color(couleurTexte.r, couleurTexte.g, couleurTexte.b, 0.6f));

        // Message court (Tutoriel.Message), en bas
        RectTransform m = Ui.Groupe("Message", r, new Vector2(0f, -360f), new Vector2(1300f, 110f));
        blocMessage = m.gameObject;
        Ui.Forme("Cadre", m, Vector2.zero, m.sizeDelta, new Color(1f, 0.45f, 0.45f), Ui.Arrondi);
        Ui.Forme("Fond", m, Vector2.zero, m.sizeDelta - new Vector2(10f, 10f), new Color(0.08f, 0.03f, 0.04f, 0.96f), Ui.Arrondi);
        txtMessage = Ui.Texte("Texte", m, Vector2.zero, m.sizeDelta - new Vector2(40f, 20f), "", 50f, Color.white);

        voile.SetActive(false);
        panneau.SetActive(false);
        blocMessage.SetActive(false);
    }

    static void Dessiner(Picto p, RectTransform parent)
    {
        RectTransform g = Ui.Groupe(p.sorte.ToString(), parent, Vector2.zero, new Vector2(p.Largeur, 170f));
        p.Dessiner(g);
    }
}

// Un pictogramme d'étape de tutoriel (formes simples, comme les icônes des commandes du blackjack)
public struct Picto
{
    public enum Sorte { Bouton, Joystick, Carte, Gomme, Jetons, Chrono, Chauffe, Texte }
    public Sorte sorte;
    public string texte;
    public Color fond, encre;
    public float valeur;
    public Sprite image;   // dessin de la créa à la place de la carte (symboles de la machine à sous)

    static readonly Color creme = new Color(0.95f, 0.91f, 0.85f), cyan = new Color(0.37f, 0.89f, 1f);
    static readonly Color[] couleursBoutons = { new Color(0.20f, 0.75f, 0.30f), new Color(0.85f, 0.20f, 0.20f), new Color(0.20f, 0.45f, 0.90f) };

    public static Picto Bouton(int n) => new Picto { sorte = Sorte.Bouton, valeur = Mathf.Clamp(n, 1, 3) };
    public static Picto Joystick(string fleches) => new Picto { sorte = Sorte.Joystick, texte = fleches };
    public static Picto Carte(string signe) => new Picto { sorte = Sorte.Carte, texte = signe, fond = creme, encre = new Color(0.08f, 0.08f, 0.08f) };
    public static Picto Carte(string signe, Color encre) => new Picto { sorte = Sorte.Carte, texte = signe, fond = creme, encre = encre };
    // Un dessin de la créa (ex. symbole de la machine à sous) ; sans dessin, une carte avec le texte de secours
    public static Picto Symbole(Sprite s, string secours, Color encre) =>
        s != null ? new Picto { sorte = Sorte.Carte, image = s } : Carte(secours, encre);
    public static Picto CarteEffacee => new Picto { sorte = Sorte.Carte, texte = "", fond = new Color(0.55f, 0.55f, 0.57f), encre = Color.black };   // vierge et grisée
    public static Picto CarteDos => new Picto { sorte = Sorte.Carte, texte = "?", fond = new Color(0.50f, 0.06f, 0.10f), encre = new Color(0.95f, 0.80f, 0.30f) };
    public static Picto CarteSpeciale(Color fond, string signe) => new Picto { sorte = Sorte.Carte, texte = signe, fond = fond, encre = new Color(0.08f, 0.08f, 0.08f) };
    public static Picto Gomme(float colere = 0f) => new Picto { sorte = Sorte.Gomme, valeur = Mathf.Clamp01(colere) };
    public static Picto Jetons => new Picto { sorte = Sorte.Jetons };
    public static Picto Chrono => new Picto { sorte = Sorte.Chrono };
    public static Picto Chauffe => new Picto { sorte = Sorte.Chauffe };
    public static Picto Texte(string t) => new Picto { sorte = Sorte.Texte, texte = t, encre = creme };
    public static Picto Texte(string t, Color c) => new Picto { sorte = Sorte.Texte, texte = t, encre = c };
    public static Picto Fleche => Texte("→", cyan);

    public float Largeur
    {
        get
        {
            switch (sorte)
            {
                case Sorte.Carte: return 112f;
                case Sorte.Gomme: return 110f;
                case Sorte.Chrono: case Sorte.Chauffe: return 260f;
                case Sorte.Texte: return Mathf.Max(70f, 46f * (texte ?? "").Length);
                default: return 150f;
            }
        }
    }

    public void Dessiner(RectTransform g)
    {
        switch (sorte)
        {
            case Sorte.Bouton: DessinerBouton(g, (int)valeur, 130f); break;
            case Sorte.Joystick:
                Ui.Forme("Socle", g, new Vector2(0f, -38f), new Vector2(120f, 45f), new Color(0.25f, 0.25f, 0.28f), Ui.Rond);
                Ui.Forme("Manche", g, new Vector2(0f, -8f), new Vector2(15f, 60f), new Color(0.55f, 0.55f, 0.6f), null);
                Ui.Forme("Boule", g, new Vector2(0f, 27f), Vector2.one * 52f, couleursBoutons[1], Ui.Rond);
                Ui.Texte("Flèches", g, new Vector2(0f, 27f), new Vector2(150f, 150f), texte, 40f, cyan);
                break;
            case Sorte.Carte:
                if (image != null) { Ui.Forme("Dessin", g, Vector2.zero, new Vector2(110f, 110f), Color.white, image).preserveAspect = true; break; }
                Ui.Forme("Carte", g, Vector2.zero, new Vector2(105f, 150f), fond, Ui.Arrondi);
                if (!string.IsNullOrEmpty(texte)) Ui.Texte("Signe", g, Vector2.zero, new Vector2(100f, 140f), texte, 70f, encre);
                break;
            case Sorte.Gomme: DessinerGomme(g, 150f, valeur); break;
            case Sorte.Jetons:
                Color[] c = { new Color(0.80f, 0.12f, 0.12f), new Color(0.15f, 0.35f, 0.85f), new Color(0.10f, 0.55f, 0.25f) };
                for (int i = 0; i < 3; i++)
                {
                    Ui.Forme("Jeton", g, new Vector2(0f, -36f + i * 26f), new Vector2(100f, 38f), Color.Lerp(c[i], Color.black, 0.3f), Ui.Rond);
                    Ui.Forme("Dessus", g, new Vector2(0f, -32f + i * 26f), new Vector2(100f, 32f), c[i], Ui.Rond);
                }
                break;
            case Sorte.Chrono:
                Ui.Forme("Fond", g, Vector2.zero, new Vector2(250f, 64f), new Color(0.03f, 0.02f, 0.02f, 0.9f), Ui.Arrondi);
                Ui.Texte("Temps", g, new Vector2(-75f, 0f), new Vector2(90f, 56f), "3 s", 34f, Color.white);
                Ui.Forme("Barre fond", g, new Vector2(45f, 0f), new Vector2(140f, 22f), new Color(0.18f, 0.18f, 0.18f), null);
                Ui.Forme("Barre", g, new Vector2(10f, 0f), new Vector2(70f, 22f), new Color(0.95f, 0.80f, 0.30f), null);
                break;
            case Sorte.Chauffe:
                Ui.Forme("Fond", g, Vector2.zero, new Vector2(250f, 44f), new Color(0.18f, 0.18f, 0.18f), null);
                for (int i = 0; i < 5; i++)
                    Ui.Forme("Cran", g, new Vector2(-100f + i * 50f, 0f), new Vector2(44f, 36f),
                             Color.Lerp(new Color(0.4f, 0.85f, 0.4f), new Color(1f, 0.15f, 0.1f), i / 4f), null);
                Ui.Forme("Flamme", g, new Vector2(100f, 40f), new Vector2(26f, 34f), new Color(1f, 0.55f, 0.1f), null, 45f);
                break;
            default:
                Ui.Texte("Texte", g, Vector2.zero, new Vector2(Largeur, 150f), texte, 96f, encre);
                break;
        }
    }

    public static void DessinerBouton(RectTransform g, int n, float d)
    {
        Color c = couleursBoutons[Mathf.Clamp(n, 1, 3) - 1];
        Ui.Forme("Bord", g, Vector2.zero, Vector2.one * d, Color.Lerp(c, Color.black, 0.45f), Ui.Rond);
        Ui.Forme("Dessus", g, new Vector2(0f, d * 0.04f), Vector2.one * d * 0.84f, c, Ui.Rond);
        Ui.Texte("Nom", g, new Vector2(0f, d * 0.04f), Vector2.one * d, "B" + n, d * 0.36f, Color.white);
    }

    static void DessinerGomme(RectTransform g, float h, float colere)
    {
        Color rose = new Color(1f, 0.65f, 0.78f), sombre = new Color(0.12f, 0.05f, 0.06f);
        Ui.Forme("Corps", g, Vector2.zero, new Vector2(h * 0.62f, h), Color.Lerp(rose, new Color(1f, 0.15f, 0.15f), colere), Ui.Arrondi);
        Ui.Forme("Bande", g, new Vector2(0f, -h * 0.3f), new Vector2(h * 0.64f, h * 0.2f), new Color(0.2f, 0.35f, 0.85f), null);
        for (int s = -1; s <= 1; s += 2)
        {
            Ui.Forme("Oeil", g, new Vector2(s * h * 0.13f, h * 0.17f), Vector2.one * h * 0.17f, Color.white, Ui.Rond);
            Ui.Forme("Pupille", g, new Vector2(s * h * 0.13f - h * 0.025f, h * 0.15f), Vector2.one * h * 0.08f, sombre, Ui.Rond);
            Ui.Forme("Sourcil", g, new Vector2(s * h * 0.13f, h * 0.31f), new Vector2(h * 0.2f, h * 0.035f), sombre, null,
                     s * Mathf.Lerp(-14f, 28f, colere));
        }
        Ui.Forme("Bouche", g, new Vector2(0f, h * 0.01f), new Vector2(h * 0.26f, h * Mathf.Lerp(0.04f, 0.1f, colere)), sombre, null, Mathf.Lerp(-12f, 0f, colere));
    }
}

// Petits outils d'interface construite en jeu (tutoriel, bandeau d'entraînement)
public static class Ui
{
    // Sprites intégrés de Unity, transmis par l'attract mode (présent dans chaque scène) ; sinon formes carrées
    public static Sprite Rond => AttractMode.SpriteRondPartage;
    public static Sprite Arrondi => AttractMode.SpriteArrondiPartage;

    public static RectTransform Groupe(string nom, Transform parent, Vector2 pos, Vector2 taille)
    {
        RectTransform rt = new GameObject(nom, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
        return rt;
    }

    public static Image Forme(string nom, Transform parent, Vector2 pos, Vector2 taille, Color couleur, Sprite sprite, float angle = 0f)
    {
        Image i = Groupe(nom, parent, pos, taille).gameObject.AddComponent<Image>();
        i.color = couleur;
        i.raycastTarget = false;
        if (sprite != null)
        {
            i.sprite = sprite;
            i.type = sprite == Arrondi ? Image.Type.Sliced : Image.Type.Simple;
        }
        i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        return i;
    }

    public static Image Plein(string nom, Transform parent, Color couleur)
    {
        Image i = Forme(nom, parent, Vector2.zero, Vector2.zero, couleur, null);
        i.rectTransform.anchorMin = Vector2.zero;
        i.rectTransform.anchorMax = Vector2.one;
        return i;
    }

    public static TextMeshProUGUI Texte(string nom, Transform parent, Vector2 pos, Vector2 taille, string contenu, float police, Color couleur)
    {
        TextMeshProUGUI t = Groupe(nom, parent, pos, taille).gameObject.AddComponent<TextMeshProUGUI>();
        if (AttractMode.PolicePartagee != null) t.font = AttractMode.PolicePartagee;
        t.text = contenu;
        t.fontSize = police;
        t.enableAutoSizing = true;   // ne déborde jamais de sa case
        t.fontSizeMax = police;
        t.fontSizeMin = police * 0.4f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = couleur;
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }
}
