using UnityEngine;
using UnityEngine.SceneManagement;

// La vraie partie : chrono, jetons, série de victoires, taille de la gomme (le jeu lui-même est dans Partie).
// Survit aux changements de scène (DontDestroyOnLoad). Une seule à la fois.
// Pas besoin de la poser dans une scène : GameSession.Get() la crée au premier appel
// (donc au lancement du premier mini-jeu, ce qui démarre le chrono).
// Après la fin : écran de fin quelques secondes, puis elle se détruit pour libérer la place au joueur suivant.
public class GameSession : Partie
{
    public static GameSession Instance { get; private set; }

    [Header("Réglages de partie")]
    public int jetonsDepart = 100;
    public float dureePartie = 180f;        // entre 120 et 300 s
    public float dureeEcranFin = 6f;

    public float TempsRestant { get; private set; }
    bool enCours;
    public override bool EnCours => enCours;
    public override float BonusChanceGomme => base.BonusChanceGomme + GameConfig.BonusChance;

    float finAffichee = -1f;
    int scoreFinal;
    GUIStyle style, styleGros;

    public static GameSession Get()
    {
        if (Instance == null)
        {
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

        gameObject.AddComponent<Sons>();
        GameConfig.Appliquer(this);   // réglages du site
        Jetons = jetonsDepart;
        TempsRestant = dureePartie;
        SiteStats.DebutPartie();   // site du jeu : une partie est lancée
        enCours = true;
    }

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

        TempsRestant -= Time.deltaTime;
        EcoulerEffet(Time.deltaTime);
        if (TempsRestant <= 0f) Terminer();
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
        if (scoreDejaAttaque || Jetons < seuilAttaqueScore || Random.value > chanceAttaqueScore) return;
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

    void EffacerUnChiffre()
    {
        string avant = Jetons.ToString();
        if (avant.Length < 2) return;
        string apres = avant.Remove(Random.Range(0, avant.Length), 1).TrimStart('0');
        Jetons = apres.Length == 0 ? 0 : int.Parse(apres);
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
            Color c = s <= 15 ? Color.red : creme;
            style.normal.textColor = c;
            GUI.Label(new Rect(20, 10, 300, 40), $"{s / 60}:{s % 60:00}", style);

            // Effet de la roue en cours ou à venir
            Effet affiche = ToursEffet > 0 ? EffetEnAttente : EffetTour;
            if (affiche != Effet.Aucun)
            {
                style.normal.textColor = EstBonus(affiche) ? new Color(0.4f, 1f, 0.4f) : new Color(1f, 0.35f, 0.35f);
                string tours = $"  ({ToursEffet} s)";
                GUI.Label(new Rect(20, 50, Screen.width, 40), NomEffet(affiche) + tours, style);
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
