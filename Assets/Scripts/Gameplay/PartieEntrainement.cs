using UnityEngine;

// Le mode entraînement : temps illimité, jetons fictifs, aucun envoi (classements, borne, site).
// Ce n'est PAS une GameSession : pas de chrono de partie, pas d'attaque du score, pas d'écran de fin.
//
// Choisi dans le HUB (cube ENTRAÎNEMENT, voir CasinoCamera) et valable pour toute la salle et tous les mini-jeux :
// l'objet est persistant (DontDestroyOnLoad) et ne disparaît qu'au retour au hub (B2 dans la salle → Arreter()).
// Impossible de le démarrer pendant une vraie partie (CasinoCamera le refuse).
// Il porte aussi l'ambiance bleutée et le bandeau "ENTRAÎNEMENT" (AmbianceEntrainement), et les sons.
//
// Côté mini-jeu : Partie.Obtenir() rend cette partie quand elle existe ; Tutoriel.cs documente le reste
// (savoir si on est en entraînement, ajouter des étapes de tutoriel).
public class PartieEntrainement : Partie
{
    [System.Serializable]
    public class Reglages
    {
        public int jetonsFictifs = 500;
        [Tooltip("Étapes de tutoriel des mini-jeux (chaque mini-jeu peut aussi couper les siennes)")]
        public bool tutoriels = true;

        [Header("Ambiance (toutes les scènes, tant que l'entraînement dure)")]
        public Color teinte = new Color(0.35f, 0.62f, 1f);
        [Tooltip("0 = lumières d'origine, 1 = entièrement de la teinte")]
        [Range(0f, 1f)] public float forceTeinte = 0.7f;
        [Range(0f, 1f)] public float forceFond = 0.5f;      // couleur de fond de la caméra et lumière ambiante
        public float epaisseurCadre = 8f;                   // liseré de la teinte autour de l'écran (0 = aucun)

        [Header("Bandeau")]
        public string texteBandeau = "ENTRAÎNEMENT";
        public Color couleurTexteBandeau = new Color(0.37f, 0.89f, 1f);
    }

    public static PartieEntrainement Instance { get; private set; }
    public static bool Actif => Instance != null;

    public Reglages reglages = new Reglages();

    public override bool Entrainement => true;
    public override bool EnCours => true;   // temps illimité : l'entraînement ne se termine qu'au retour au hub

    public static PartieEntrainement Demarrer(Reglages r)
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("PartieEntrainement");
        DontDestroyOnLoad(go);
        PartieEntrainement p = go.AddComponent<PartieEntrainement>();
        p.reglages = r ?? new Reglages();
        p.Jetons = p.reglages.jetonsFictifs;
        go.AddComponent<AmbianceEntrainement>();   // après les réglages
        return p;
    }

    public static PartieEntrainement Demarrer(int jetonsFictifs) => Demarrer(new Reglages { jetonsFictifs = jetonsFictifs });

    // Fin de l'entraînement (retour au hub) : l'ambiance d'origine revient
    public static void Arreter()
    {
        if (Instance == null) return;
        PartieEntrainement p = Instance;
        Instance = null;   // tout de suite : Partie.Active ne la rend plus
        Destroy(p.gameObject);
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        // Les sons sont portés par la partie : sans GameSession, l'entraînement a les siens
        gameObject.AddComponent<Sons>();
    }

    // Jetons fictifs épuisés : on remet la réserve de départ
    public void RechargerJetons() => Jetons = reglages.jetonsFictifs;

    // Début d'un chapitre de tutoriel (Tutoriel.MenuChapitres) : jetons de départ, série à zéro, gomme neuve
    // et calme, plus d'effet de la roue, machine froide. Les chapitres cochés et les visites sont gardés.
    public void RepartirAZero(string machine)
    {
        Jetons = reglages.jetonsFictifs;
        Serie = 0;
        TailleGomme = 1f;
        GenerationGomme = 0;
        ColereGomme = 0;
        SecondesEffet = 0f;
        if (!string.IsNullOrEmpty(machine)) Refroidir(machine);
    }

    void Update()
    {
        EcoulerEffet(Time.deltaTime);   // les effets de la roue durent aussi en secondes à l'entraînement
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
