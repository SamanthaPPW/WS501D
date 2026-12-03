using UnityEngine;
using UnityEngine.SceneManagement;

// La partie en cours : chrono, jetons, série de victoires, taille de la gomme.
// Survit aux changements de scène (DontDestroyOnLoad).
// Pas besoin de la poser dans une scène : GameSession.Get() la crée au premier appel
// (donc au lancement du premier mini-jeu, ce qui démarre le chrono).
public class GameSession : MonoBehaviour
{
    public static GameSession Instance { get; private set; }

    [Header("Réglages de partie")]
    public int jetonsDepart = 100;
    public float dureePartie = 180f;        // entre 120 et 300 s
    public int multiplicateurMax = 5;
    public float usureParSabotage = 0.14f;  // taille perdue à chaque sabotage réussi (≈ 7 sabotages pour la finir)
    public float delaiNouvelleGomme = 25f;  // secondes avant qu'une gomme neuve arrive
    public float usureParPichenette = 0.05f; // elle s'abîme aussi en rebondissant (mais moins)
    public int colereMax = 6;
    public string sceneHub = "Casino";
    public float dureeEcranFin = 6f;

    public int Jetons { get; private set; }
    public float TempsRestant { get; private set; }
    public int Serie { get; private set; }                  // victoires d'affilée
    public int Multiplicateur => EffetTour == Effet.SerieBloquee ? 1 : Mathf.Min(1 + Serie, multiplicateurMax);
    public float TailleGomme { get; private set; } = 1f;   // 1 = neuve, 0 = usée jusqu'au bout (disparue)
    public int GenerationGomme { get; private set; }        // 0 = la première, chaque nouvelle est plus rapide
    public int ColereGomme { get; private set; }            // +1 par pichenette reçue, retombe à 0 quand elle sabote
    // À ajouter à la chance d'attaque dans chaque jeu : plus elle est en colère, plus elle attaque
    public float BonusChanceGomme => 0.06f * ColereGomme + (EffetTour == Effet.GommeEnragee ? 0.5f : 0f) + GameConfig.BonusChance;
    float gommeDisparueA;
    public int ToursJoues { get; private set; }             // tous jeux confondus
    public bool EnCours { get; private set; }
    // Cran de mise retenu pour toute la partie et partagé entre les jeux (évite de la régler à chaque tour)
    public int IndexMise { get; set; } = 1;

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
        EnCours = true;
    }

    void Update()
    {
        if (!EnCours)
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
        if (SecondesEffet > 0f) SecondesEffet = Mathf.Max(0f, SecondesEffet - Time.deltaTime);
        if (TempsRestant <= 0f) Terminer();
    }

    // --- Argent ---

    public bool PeutMiser(int mise) => EnCours && mise > 0 && Jetons >= mise;

    public bool Miser(int mise)
    {
        if (!PeutMiser(mise)) return false;
        DebuterTour(mise);
        return true;
    }

    // Comme Miser, mais accepte de passer sous zéro (dette). Utilisé par le blackjack.
    public bool MiserADette(int mise)
    {
        if (!EnCours || mise <= 0) return false;
        DebuterTour(mise);
        return true;
    }

    // Petit coût hors mise qui peut endetter (ex. options du blackjack)
    public bool PayerADette(int montant)
    {
        if (!EnCours || montant < 0) return false;
        Jetons -= montant;
        return true;
    }

    void DebuterTour(int mise)
    {
        Jetons -= mise;
        ToursJoues++;
    }

    // Petit coût hors mise (ex. décaler un rouleau)
    public bool Payer(int montant)
    {
        if (!EnCours || Jetons < montant) return false;
        Jetons -= montant;
        return true;
    }

    // Ajoute des jetons tels quels (le multiplicateur est appliqué par le mini-jeu avant)
    public void Encaisser(int montant)
    {
        if (!EnCours) return;
        Jetons += montant;
    }

    public void Victoire()
    {
        Serie++;
        Sons.Jouer(Son.Gain);
        TenterAttaqueScore();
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

    // misePerdue : sert à l'Assurance (remboursée à moitié) et à la Double peine (perdue une 2e fois)
    public void Defaite(int misePerdue = 0)
    {
        if (EffetTour != Effet.SerieProtegee) Serie = 0;
        if (EffetTour == Effet.Assurance) Jetons += misePerdue / 2;
        // La dette est permise : la double peine peut faire passer sous zéro
        // (avant : Mathf.Min(Jetons, ...) qui, avec un solde négatif, aurait AJOUTÉ des jetons)
        if (EffetTour == Effet.DoublePeine) Jetons -= misePerdue;
        Sons.Jouer(Son.Perte);
        // Plus de fin de partie à 0 jeton : seul le chrono arrête la partie
    }

    // --- Effets de la roue des bonus ---
    // La roue donne UN effet pour un certain nombre de SECONDES (temps réel, sur toutes les machines).
    // Il compte au moment où un tour se termine (gain, perte). Tant qu'il dure, la roue est fermée.

    public enum Effet { Aucun, Jackpot, Taxe, SerieProtegee, SerieBloquee, Assurance, DoublePeine, Museliere, GommeEnragee }

    Effet effetActif;
    public float SecondesEffet { get; private set; }     // temps restant de l'effet en cours

    // Noms gardés pour la compatibilité (blackjack) : tout est désormais calculé à partir du temps restant
    public Effet EffetTour => SecondesEffet > 0f ? effetActif : Effet.Aucun;        // effet actif maintenant
    public Effet EffetEnAttente => EffetTour;
    public int ToursEffet => Mathf.CeilToInt(SecondesEffet);                        // en SECONDES restantes
    public bool RoueOuverte => SecondesEffet <= 0f;

    public void DonnerEffet(Effet e, float secondes)
    {
        effetActif = e;
        SecondesEffet = secondes;
    }

    public static string NomEffet(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return "JACKPOT : gains x2";
            case Effet.Taxe: return "TAXE : la gomme prend la moitié des gains";
            case Effet.SerieProtegee: return "SÉRIE PROTÉGÉE : perdre ne casse pas la série";
            case Effet.SerieBloquee: return "SÉRIE BLOQUÉE : multiplicateur figé à x1";
            case Effet.Assurance: return "ASSURANCE : moitié de la mise rendue si tu perds";
            case Effet.DoublePeine: return "DOUBLE PEINE : tu perds 2 fois ta mise";
            case Effet.Museliere: return "MUSELIÈRE : la gomme n'attaque plus";
            case Effet.GommeEnragee: return "GOMME ENRAGÉE : elle attaque tout le temps";
            default: return "";
        }
    }

    public static bool EstBonus(Effet e) =>
        e == Effet.Jackpot || e == Effet.SerieProtegee || e == Effet.Assurance || e == Effet.Museliere;

    public static Effet Miroir(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return Effet.Taxe;
            case Effet.SerieProtegee: return Effet.SerieBloquee;
            case Effet.Assurance: return Effet.DoublePeine;
            case Effet.Museliere: return Effet.GommeEnragee;
            default: return e;
        }
    }

    // À appliquer à chaque gain (après le multiplicateur)
    public int GainAvecEffets(int gain)
    {
        if (EffetTour == Effet.Jackpot) return gain * 2;
        if (EffetTour == Effet.Taxe) return gain / 2;
        return gain;
    }

    // --- Chauffe des machines ---
    // Chaque tour joué sur une machine la fait chauffer (elle devient plus dure).
    // Elle refroidit toute seule avec le temps, même quand on n'est pas devant.

    [Header("Chauffe des machines")]
    public float chauffeParTour = 1f;
    public float refroidissementParSeconde = 0.05f;   // -1 cran toutes les 20 s
    public float chauffeMax = 10f;

    struct Chauffe { public float valeur, temps; }
    readonly System.Collections.Generic.Dictionary<string, Chauffe> chauffes =
        new System.Collections.Generic.Dictionary<string, Chauffe>();

    public float Chaleur(string machine)
    {
        if (!chauffes.TryGetValue(machine, out Chauffe c)) return 0f;
        return Mathf.Max(0f, c.valeur - (Time.time - c.temps) * refroidissementParSeconde);
    }

    public void Chauffer(string machine)
    {
        float v = Mathf.Min(chauffeMax, Chaleur(machine) + chauffeParTour);
        chauffes[machine] = new Chauffe { valeur = v, temps = Time.time };
    }

    // Ligne à afficher dans le jeu : "Chauffe : ######...." en couleur
    public string TexteChaleur(string machine)
    {
        int n = Mathf.RoundToInt(Chaleur(machine));
        if (n == 0) return "<color=#88CC88>Machine froide</color>";
        string couleur = n < 4 ? "#F2CC4E" : n < 7 ? "#FF8800" : "#FF2020";
        return $"<color={couleur}>Chauffe : {new string('#', n)}{new string('.', (int)chauffeMax - n)}</color>";
    }

    // --- Gomme ---

    public void GommeAAgi()
    {
        ColereGomme = 0;                // elle s'est défoulée
        Usure(usureParSabotage);
    }

    public void GommeContree()
    {
        ColereGomme = Mathf.Min(colereMax, ColereGomme + 1);
        Usure(usureParPichenette);
    }

    void Usure(float quantite)
    {
        TailleGomme -= quantite;
        if (TailleGomme <= 0.1f)
        {
            TailleGomme = 0f;           // usée : elle disparaît
            gommeDisparueA = Time.time;
        }
    }

    // Vrai si une gomme est là. Si elle a disparu depuis assez longtemps, une neuve arrive.
    public bool GommePresente()
    {
        if (TailleGomme > 0f) return true;
        if (Time.time - gommeDisparueA < delaiNouvelleGomme) return false;
        TailleGomme = 1f;
        GenerationGomme++;
        ColereGomme = 0;
        return true;
    }


    // --- Fin ---

    public void Terminer()
    {
        if (!EnCours) return;
        EnCours = false;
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

    // Attend le HighscoreManager du hub (celui du mini-jeu disparaît avec sa scène), puis propose la saisie
    System.Collections.IEnumerator ProposerHighscore(int score)
    {
        if (score < 0) yield break;   // scores négatifs (dette) : pas de saisie pour l'instant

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

        if (Anatidae.HighscoreManager.IsHighscore(score))
            Anatidae.HighscoreManager.ShowHighscoreInput(score);
    }

    // Bug B2 : un mini-jeu qui trouve une session terminée renvoie au hub
    int frameRetourHub = -10;
    public void RetourHubSiTerminee()
    {
        if (EnCours || SceneManager.GetActiveScene().name == sceneHub) return;
        if (Time.frameCount - frameRetourHub < 2) return;   // chargement déjà demandé (ex. par Terminer)
        frameRetourHub = Time.frameCount;
        SceneManager.LoadScene(sceneHub);
    }

    // --- Première visite (ex. intro d'un mini-jeu, une seule fois par joueur) ---

    readonly System.Collections.Generic.HashSet<string> visites = new System.Collections.Generic.HashSet<string>();

    // Vrai la première fois seulement (pour ce joueur / cette partie)
    public bool PremiereVisite(string cle) => visites.Add(cle);

    // --- HUD provisoire (à remplacer par l'UI des créas) ---

    // Vrai quand le mini-jeu affiche lui-même chrono, solde et multiplicateur (le blackjack). Faux par défaut.
    [System.NonSerialized] public bool masquerHUD;

    void OnGUI()
    {
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.white;
            styleGros = new GUIStyle(style) { fontSize = 64, alignment = TextAnchor.MiddleCenter };
        }

        if (EnCours && masquerHUD)
        {
            // Le mini-jeu dessine son propre HUD : on ne garde que le flash du score effacé
            if (Time.time < finFlash)
            {
                styleGros.normal.textColor = Color.red;
                GUI.Label(new Rect(0, 100, Screen.width, 100), "SCORE EFFACÉ !  " + flash, styleGros);
                styleGros.normal.textColor = Color.white;
            }
        }
        else if (EnCours)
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
