using UnityEngine;
using UnityEngine.SceneManagement;

// La vraie partie : chrono, jetons, série de victoires, taille de la gomme (le jeu lui-même est dans Partie).
// Survit aux changements de scène (DontDestroyOnLoad). Une seule à la fois.
// Pas besoin de la poser dans une scène : GameSession.Get() la crée au premier appel
// (donc au lancement du premier mini-jeu, ce qui démarre le chrono).
// Après la fin : écran de fin quelques secondes, puis elle se détruit pour libérer la place au joueur suivant.
//
// ---- STATISTIQUES DE LA PARTIE (pour l'écran de fin) -------------------------------------------------------------
// Lisibles à tout moment, et jusqu'à la fin de l'écran de fin (ensuite GameSession.Instance redevient null) :
//
//   GameSession g = GameSession.Instance;      // null s'il n'y a pas de partie
//   g.Jetons               score (négatif = dette)
//   g.ToursJoues           tours joués, toutes machines confondues (hors roue)
//   g.PichenettesReussies  attaques de la gomme contrées
//   g.ElementsEffaces      attaques de la gomme réussies (carte, symbole, case de la roue, chiffre du score...)
//   g.SerieMax             plus longue série de victoires d'affilée
//   g.MeilleurGain         plus gros gain net en un tour (0 si jamais gagné)
//   g.PirePerte            plus grosse perte nette en un tour, en positif : 25 = 25 jetons perdus (0 si jamais perdu)
//   g.Rang()               place du score actuel dans le classement de la borne : 1 à 10,
//                          11 = hors du top 10 (la borne ne donne pas plus), 0 = classement inconnu (borne hors ligne)
//
//   MeilleurGain et PirePerte sont mis à jour quand le tour suivant commence, et une dernière fois à la fin de la partie.
//   Ne pas compter le nom qui vient d'être saisi : appeler Rang() AVANT la saisie, ensuite le score est dans la liste.
public class GameSession : Partie
{
    public const int HorsClassement = 11;

    public int Rang()
    {
        var liste = Anatidae.HighscoreManager.Highscores;
        if (!Anatidae.HighscoreManager.HasFetchedHighscores) return 0;
        int rang = 1;
        if (liste != null)
            foreach (var e in liste) if (e.score >= Jetons) rang++;   // à égalité, l'ancien score reste devant
        return Jetons < 0 || rang > 10 ? HorsClassement : rang;
    }

    public static GameSession Instance { get; private set; }

    [Header("Réglages de partie")]
    public int jetonsDepart = 100;
    public float dureePartie = 180f;        // entre 120 et 300 s
    public float dureeEcranFin = 6f;

    public float TempsRestant { get; private set; }
    bool enCours;

    // Le final : les dernières secondes de la vraie partie, jusqu'à sa fin (dernière main comprise). Jamais en entraînement.
    //   if (GameSession.EnFinal) ...
    // L'affichage et les sons sont dans FinalPartie.cs.
    public const float DureeFinal = 30f;
    public static bool EnFinal => Instance != null && Instance.enCours && Instance.TempsRestant <= DureeFinal;

    public override bool EnCours => enCours;
    public override float BonusChanceGomme => base.BonusChanceGomme + GameConfig.BonusChance;

    float finAffichee = -1f;
    int scoreFinal;
    GUIStyle style, styleGros;

    public static GameSession Get()
    {
        if (Instance == null)
        {
            // Un mini-jeu pas encore adapté à l'entraînement (GameSession.Get au lieu de Partie.Obtenir) :
            // le hub ne devrait pas y laisser entrer (CasinoCamera.scenesAvecEntrainement)
            if (PartieEntrainement.Actif)
                Debug.LogWarning("GameSession.Get() pendant l'entraînement : utiliser Partie.Obtenir() (voir Tutoriel.cs)");
            GameObject go = new GameObject("GameSession");
            go.AddComponent<GameSession>(); // Awake remplit Instance
        }
        return Instance;
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        DontDestroyOnLoad(gameObject);
        useGUILayout = false;   // OnGUI une fois de moins par image (pas de GUILayout ici)

        gameObject.AddComponent<Sons>();
        gameObject.AddComponent<FinalPartie>();
        GameConfig.Appliquer(this);   // réglages du site
#if UNITY_EDITOR
        // Tools > Partie de test
        float dureeTest = UnityEditor.SessionState.GetFloat(CleDureeTest, 0f);
        if (dureeTest > 0f) dureePartie = dureeTest;
#endif
        Jetons = jetonsDepart;
        TempsRestant = dureePartie;
        SiteStats.DebutPartie();   // site du jeu : une partie est lancée
        enCours = true;
    }

#if UNITY_EDITOR
    public const string CleDureeTest = "Casino.DureeTest";
#endif

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (!enCours)
        {
            // Écran de fin affiché quelques secondes, puis on libère pour le joueur suivant
            if (finAffichee >= 0f && Time.time - finAffichee > dureeEcranFin)
            {
                Instance = null;
                Destroy(gameObject);
            }
            return;
        }

        TempsRestant = Mathf.Max(0f, TempsRestant - Time.deltaTime);
        EcoulerEffet(Time.deltaTime);
        if (TempsRestant > 0f) return;

        // Bug B6 : chrono écoulé pendant une main (ou une attaque de la gomme). On ne coupe plus :
        // la main en cours se termine (le joueur décide encore, le croupier joue, la mise est réglée),
        // aucune nouvelle main ne peut commencer (PeutCommencerTour), puis la partie se termine.
        if (!TempsEcoule)
        {
            TempsEcoule = true;
            prolongation = attenteApresMain = 0f;
            prolongee = FinRetenue;
        }
        prolongation += Time.deltaTime;
        if (FinRetenue && prolongation < prolongationMax)
        {
            prolongee = true;
            attenteApresMain = 0f;
            return;
        }
        attenteApresMain += Time.deltaTime;
        // Pas de main en cours au moment où le chrono tombe : fin immédiate, comme avant.
        // Sinon on laisse voir le résultat de la dernière main un court instant.
        if (!prolongee || attenteApresMain >= delaiApresDerniereMain || prolongation >= prolongationMax) Terminer();
    }

    // --- Fin du chrono pendant une main (bug B6) ---

    [Header("Fin du chrono pendant une main")]
    [Tooltip("Secondes pendant lesquelles le résultat de la dernière main reste visible avant l'écran de fin")]
    public float delaiApresDerniereMain = 2f;
    [Tooltip("Sécurité : au-delà de ce temps après la fin du chrono, la partie se termine quoi qu'il arrive")]
    public float prolongationMax = 30f;

    // Vrai dès que le chrono est à 0 : plus de nouvelle main, seule la main en cours se termine
    public bool TempsEcoule { get; private set; }
    public override bool PeutCommencerTour => enCours && !TempsEcoule;
    float prolongation, attenteApresMain;
    bool prolongee;

    // Un mini-jeu retient la fin tant qu'une main (ou une attaque de la gomme) est en cours.
    // Statique comme hudsExternes : un objet détruit avec sa scène ne retient plus rien.
    static readonly System.Collections.Generic.HashSet<Object> retenues = new System.Collections.Generic.HashSet<Object>();
    public static void RetenirFin(Object qui, bool retenir)
    {
        if (retenir) retenues.Add(qui); else retenues.Remove(qui);
    }
    static bool FinRetenue
    {
        get
        {
            retenues.RemoveWhere(o => o == null);
            return retenues.Count > 0;
        }
    }

    // --- Le gros pic de rage : la gomme efface un chiffre du score ---
    // Rare : seulement au-dessus d'un seuil, juste après une victoire, une seule fois par partie.

    [Header("Attaque du score")]
    public int seuilAttaqueScore = 250;
    [Range(0f, 1f)] public float chanceAttaqueScore = 0.2f;
    public float facteurAlerteScore = 1.6f;   // alerte plus longue : c'est énorme, ça doit rester contrable

    bool scoreDejaAttaque;
    string flash;
    float finFlash;

    protected override void ApresVictoire() => TenterAttaqueScore();

    void TenterAttaqueScore()
    {
        // Chrono écoulé : la dernière main se termine, mais pas de nouvelle attaque du score
        if (TempsEcoule || scoreDejaAttaque || Jetons < seuilAttaqueScore || Random.value > chanceAttaqueScore) return;
        if (!GommePresente()) return;
        const string annonce = "Il est joli, ton score...";

        // Machine à sous / roue : Gomme ; blackjack : GommeBlackjack (muette, l'annonce n'est pas affichée)
        Gomme g = FindAnyObjectByType<Gomme>();
        if (g != null)
        {
            if (g.Occupee) return;
            scoreDejaAttaque = true;
            g.Attaquer(EffacerUnChiffre, null, annonce, facteurAlerteScore, true); // lecture avant l'annonce (Tristan)
            return;
        }
        GommeBlackjack gb = FindAnyObjectByType<GommeBlackjack>();
        if (gb == null || gb.Occupee) return;
        scoreDejaAttaque = true;
        gb.Attaquer(EffacerUnChiffre, null, annonce, facteurAlerteScore);
    }

    // Bug B4 : le premier chiffre n'est jamais retiré, donc pas de zéro en tête et jamais 0
    // (1 250 → 250 → 0 avant ; maintenant 1 250 → 250 est impossible : 150, 120 ou 125).
    void EffacerUnChiffre()
    {
        string avant = Jetons.ToString();
        int signe = Jetons < 0 ? 1 : 0;              // garde le "-" d'un score négatif (en principe jamais attaqué)
        string chiffres = avant.Substring(signe);
        if (chiffres.Length < 2) return;
        int i = Random.Range(1, chiffres.Length);    // jamais l'indice 0 (le premier chiffre)
        int jetonsAvant = Jetons;
        Jetons = int.Parse(avant.Substring(0, signe) + chiffres.Remove(i, 1));
        HorsTour(Jetons - jetonsAvant);
        Serie = 0;
        flash = $"{avant}  ->  {Jetons}";
        finFlash = Time.time + 3f;
    }

    // --- Fin ---

    public void Terminer()
    {
        if (!enCours) return;
        enCours = false;
        TempsRestant = 0f;
        FermerTour();   // statistiques du dernier tour
        scoreFinal = Jetons;
        SiteStats.FinPartie(scoreFinal, Jetons <= 0);   // site du jeu : partie terminée
        finAffichee = Time.time;

        CasinoCamera.machineDeRetour = -1; // le joueur suivant repart du hub
        if (SceneManager.GetActiveScene().name != sceneHub)
        {
            frameRetourHub = Time.frameCount;
            SceneManager.LoadScene(sceneHub);
        }

        // Saisie du nom (3 lettres), une fois le hub chargé
        StartCoroutine(ProposerHighscore(scoreFinal));
    }

    // Attend le HighscoreManager du hub (celui du mini-jeu disparaît avec sa scène), puis propose la saisie.
    // Score négatif (dette) : saisie proposée aussi ; le nom part alors au classement des pires (ClassementPires),
    // jamais dans celui de la borne (voir HighscoreManager.SetHighscore).
    System.Collections.IEnumerator ProposerHighscore(int score)
    {
        float limite = Time.realtimeSinceStartup + 5f;
        while (SceneManager.GetActiveScene().name != sceneHub ||
               Anatidae.HighscoreManager.Instance == null ||
               Anatidae.HighscoreManager.Instance.gameObject.scene != SceneManager.GetActiveScene())
        {
            if (Time.realtimeSinceStartup > limite) yield break;   // pas de kit Anatidae dans le hub
            yield return null;
        }

        if (!Anatidae.HighscoreManager.HasFetchedHighscores)
            yield return Anatidae.HighscoreManager.FetchHighscores();

        // Hors borne (serveur localhost:3000 absent, ex. dans l'éditeur) : pas de classement, on n'insiste pas
        if (!Anatidae.HighscoreManager.HasFetchedHighscores) yield break;

        if (score < 0 || Anatidae.HighscoreManager.IsHighscore(score))
            Anatidae.HighscoreManager.ShowHighscoreInput(score);
    }

    // Bug B2 : un mini-jeu qui trouve une session terminée renvoie au hub
    int frameRetourHub = -10;
    public void RetourHubSiTerminee()
    {
        if (enCours || SceneManager.GetActiveScene().name == sceneHub) return;
        if (Time.frameCount - frameRetourHub < 2) return;   // chargement déjà demandé (ex. par Terminer)
        frameRetourHub = Time.frameCount;
        SceneManager.LoadScene(sceneHub);
    }

    // --- HUD provisoire (à remplacer par l'UI des créas) ---

    // Mini-jeux qui affichent eux-mêmes chrono, solde et multiplicateur (le blackjack) : tant qu'il y en a un
    // dans la scène, le HUD provisoire ne dessine que le flash du score effacé.
    // Statique (et non porté par la session) : ne dépend ni de l'ordre Start / OnDestroy entre deux scènes,
    // ni de la session que le mini-jeu a trouvée en arrivant (sinon HUD dessiné deux fois, superposé).
    static readonly System.Collections.Generic.HashSet<Object> hudsExternes = new System.Collections.Generic.HashSet<Object>();
    public static void HudExterne(Object qui, bool present)
    {
        if (present) hudsExternes.Add(qui); else hudsExternes.Remove(qui);
    }
    static bool MasquerHUD
    {
        get
        {
            hudsExternes.RemoveWhere(o => o == null);
            return hudsExternes.Count > 0;
        }
    }

    void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.white;
            styleGros = new GUIStyle(style) { fontSize = 64, alignment = TextAnchor.MiddleCenter };
        }

        if (enCours && MasquerHUD)
        {
            // Le mini-jeu dessine son propre HUD : on ne garde que le flash du score effacé
            if (Time.time < finFlash)
            {
                styleGros.normal.textColor = Color.red;
                GUI.Label(new Rect(0, 100, Screen.width, 100), "SCORE EFFACÉ !  " + flash, styleGros);
                styleGros.normal.textColor = Color.white;
            }
        }
        else if (enCours)
        {
            int s = Mathf.CeilToInt(TempsRestant);
            Color creme = new Color(0.95f, 0.91f, 0.85f), dore = GameConfig.CouleurAccent(new Color(0.95f, 0.80f, 0.30f));
            Color c = s <= DureeFinal ? Color.red : creme;
            style.normal.textColor = c;
            // Final : le chrono grossit et pulse (depuis son coin, la ligne du dessous se décale)
            bool final = EnFinal;
            Matrix4x4 matrice = GUI.matrix;
            if (final) GUIUtility.ScaleAroundPivot(Vector2.one * (FinalPartie.EchelleChrono * 1.4f), new Vector2(24, 14));
            GUI.Label(new Rect(final ? 24 : 20, final ? 14 : 10, 300, 40), $"{s / 60}:{s % 60:00}", style);
            GUI.matrix = matrice;

            // Effet de la roue en cours ou à venir
            Effet affiche = ToursEffet > 0 ? EffetEnAttente : EffetTour;
            if (affiche != Effet.Aucun)
            {
                style.normal.textColor = EstBonus(affiche) ? new Color(0.4f, 1f, 0.4f) : new Color(1f, 0.35f, 0.35f);
                string tours = $"  ({ToursEffet} s)";
                GUI.Label(new Rect(20, final ? 100 : 50, Screen.width, 40), NomEffet(affiche) + tours, style);
            }
            style.normal.textColor = Jetons < 0 ? new Color(1f, 0.2f, 0.2f) : dore;   // en rouge quand on est endetté
            GUI.Label(new Rect(Screen.width / 2f - 150, 10, 300, 40), $"{Jetons} jetons", style);
            style.normal.textColor = Multiplicateur > 1 ? new Color(1f, 0.5f, 0f) : creme;
            GUI.Label(new Rect(Screen.width - 160, 10, 150, 40), $"x{Multiplicateur}", style);

            if (Time.time < finFlash)
            {
                styleGros.normal.textColor = Color.red;
                GUI.Label(new Rect(0, 100, Screen.width, 100), "SCORE EFFACÉ !  " + flash, styleGros);
                styleGros.normal.textColor = Color.white;
            }
        }
        else if (finAffichee >= 0f && !(Anatidae.HighscoreManager.IsHighscoreInputScreenShown))
        {
            GUI.Label(new Rect(0, Screen.height / 2f - 80, Screen.width, 160),
                      scoreFinal < 0 ? $"TEMPS ÉCOULÉ... ENDETTÉ !\nScore : {scoreFinal}" : $"TEMPS ÉCOULÉ\nScore : {scoreFinal}", styleGros);
        }
    }
}
