using System.Collections.Generic;
using UnityEngine;

// Ce que les mini-jeux utilisent pendant qu'on joue : jetons, série, multiplicateur, gomme, chauffe, effets de la roue.
// Deux sortes de parties :
//   - GameSession        : la vraie partie (chrono, classements, borne, site), une seule à la fois, persistante ;
//   - PartieEntrainement : le mode entraînement, choisi dans le hub (temps illimité, jetons fictifs, rien n'est
//                          envoyé), persistant pour toute la salle jusqu'au retour au hub. Voir Tutoriel.cs.
// Un mini-jeu qui propose l'entraînement passe par Partie.Active / Partie.Obtenir() au lieu de GameSession.
public abstract class Partie : MonoBehaviour
{
    // La partie en cours : l'entraînement s'il y en a un, sinon la vraie partie (null s'il n'y a rien). Ne crée rien.
    public static Partie Active
    {
        get
        {
            if (PartieEntrainement.Instance != null) return PartieEntrainement.Instance;
            return GameSession.Instance;
        }
    }

    // Comme Active, mais démarre une vraie partie s'il n'y a rien (comportement historique de GameSession.Get()).
    public static Partie Obtenir()
    {
        if (PartieEntrainement.Instance != null) return PartieEntrainement.Instance;
        return GameSession.Get();
    }

    // L'entraînement n'est possible que si aucune vraie partie n'est en cours (voir CasinoCamera).
    public static bool VraiePartieEnCours => GameSession.Instance != null && GameSession.Instance.EnCours;

    [Header("Réglages communs")]
    public int multiplicateurMax = 5;
    public float usureParSabotage = 0.14f;  // taille perdue à chaque sabotage réussi (≈ 7 sabotages pour la finir)
    public float delaiNouvelleGomme = 25f;  // secondes avant qu'une gomme neuve arrive
    public float usureParPichenette = 0.05f; // elle s'abîme aussi en rebondissant (mais moins)
    public int colereMax = 6;
    public string sceneHub = "Casino";

    public virtual bool Entrainement => false;
    public abstract bool EnCours { get; }

    public int Jetons { get; protected set; }
    public int Serie { get; protected set; }                  // victoires d'affilée
    public int Multiplicateur => EffetTour == Effet.SerieBloquee ? 1 : Mathf.Min(1 + Serie, multiplicateurMax);
    public float TailleGomme { get; protected set; } = 1f;   // 1 = neuve, 0 = usée jusqu'au bout (disparue)
    public int GenerationGomme { get; protected set; }        // 0 = la première, chaque nouvelle est plus rapide
    public int ColereGomme { get; protected set; }            // +1 par pichenette reçue, retombe à 0 quand elle sabote
    // À ajouter à la chance d'attaque dans chaque jeu : plus elle est en colère, plus elle attaque
    public virtual float BonusChanceGomme => 0.06f * ColereGomme + (EffetTour == Effet.GommeEnragee ? 0.5f : 0f);
    float gommeDisparueA;

    // --- Statistiques (pour l'écran de fin ; mode d'emploi en tête de GameSession.cs) ---
    public int PichenettesReussies { get; private set; }
    public int ElementsEffaces { get; private set; }
    public int SerieMax { get; private set; }
    public int MeilleurGain { get; private set; }
    public int PirePerte { get; private set; }
    int jetonsAvantTour;
    bool tourOuvert;

    // Ce que le tour a rapporté ou coûté, tout compris : connu quand le suivant commence ou quand la partie finit
    protected void FermerTour()
    {
        if (!tourOuvert) return;
        tourOuvert = false;
        int net = Jetons - jetonsAvantTour;
        MeilleurGain = Mathf.Max(MeilleurGain, net);
        PirePerte = Mathf.Max(PirePerte, -net);
    }

    // Des jetons gagnés ou perdus hors d'un tour de jeu (ex. score effacé) : pas comptés dans le tour
    protected void HorsTour(int difference) => jetonsAvantTour += difference;
    public int ToursJoues { get; private set; }             // tous jeux confondus
    // Cran de mise retenu pour toute la partie et partagé entre les jeux (évite de la régler à chaque tour)
    public int IndexMise { get; set; } = 1;

    // --- Argent ---

    // Un nouveau tour peut-il commencer ? Faux une fois le chrono de la vraie partie écoulé, même si la
    // dernière main se termine encore (voir GameSession.TempsEcoule) : on finit la main, on n'en recommence pas.
    public virtual bool PeutCommencerTour => EnCours;

    public bool PeutMiser(int mise) => PeutCommencerTour && mise > 0 && Jetons >= mise;

    public bool Miser(int mise)
    {
        if (!PeutMiser(mise)) return false;
        DebuterTour(mise);
        return true;
    }

    // Comme Miser, mais accepte de passer sous zéro (dette). Utilisé par le blackjack.
    public bool MiserADette(int mise)
    {
        if (!PeutCommencerTour || mise <= 0) return false;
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
        FermerTour();
        jetonsAvantTour = Jetons;
        tourOuvert = true;
        Jetons -= mise;
        ToursJoues++;
    }

    // Petit coût hors mise (ex. décaler un rouleau)
    public bool Payer(int montant)
    {
        if (!EnCours || Jetons < montant) return false;
        Jetons -= montant;
        HorsTour(-montant);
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
        SerieMax = Mathf.Max(SerieMax, Serie);
        Sons.Jouer(Son.Gain);
        ApresVictoire();
    }

    protected virtual void ApresVictoire() { }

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
    // Il compte au moment où un tour se termine (gain, perte). Un seul effet à la fois (voir DonnerEffet).

    public enum Effet { Aucun, Jackpot, Taxe, SerieProtegee, SerieBloquee, Assurance, DoublePeine, Museliere, GommeEnragee }

    Effet effetActif;
    public float SecondesEffet { get; protected set; }   // temps restant de l'effet en cours

    // Noms gardés pour la compatibilité (blackjack) : tout est désormais calculé à partir du temps restant
    public Effet EffetTour => SecondesEffet > 0f ? effetActif : Effet.Aucun;        // effet actif maintenant
    public Effet EffetEnAttente => EffetTour;
    public int ToursEffet => Mathf.CeilToInt(SecondesEffet);                        // en SECONDES restantes
    // La roue reste jouable pendant un effet : un nouvel effet remplace l'ancien, le même effet se prolonge
    public void DonnerEffet(Effet e, float secondes)
    {
        if (e != Effet.Aucun && EffetTour == e) SecondesEffet += secondes;
        else
        {
            effetActif = e;
            SecondesEffet = secondes;
        }
    }

    // À appeler à chaque frame par la partie concrète : l'effet s'écoule en temps réel
    protected void EcoulerEffet(float dt)
    {
        if (SecondesEffet > 0f) SecondesEffet = Mathf.Max(0f, SecondesEffet - dt);
    }

    public static string NomEffet(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return "GAINS DOUBLÉS : chaque gain x2";   // pas "JACKPOT" : c'est la case x10 de la roue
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
    readonly Dictionary<string, Chauffe> chauffes = new Dictionary<string, Chauffe>();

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
        ElementsEffaces++;
        ColereGomme = 0;                // elle s'est défoulée
        Usure(usureParSabotage);
    }

    public void GommeContree()
    {
        PichenettesReussies++;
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

    // --- Première visite (ex. intro d'un mini-jeu, une seule fois par joueur / par entraînement) ---

    readonly HashSet<string> visites = new HashSet<string>();

    // Vrai la première fois seulement (pour cette partie)
    public bool PremiereVisite(string cle) => visites.Add(cle);
    // Sans la marquer : déjà vue ?
    public bool DejaVisite(string cle) => visites.Contains(cle);
    // Oublie les visites qui commencent par ce préfixe (ex. un chapitre de tutoriel rejoué remontre ses écrans)
    public void OublierVisites(string prefixe) => visites.RemoveWhere(k => k.StartsWith(prefixe, System.StringComparison.Ordinal));

    // La machine est remise à froid (ex. début d'un chapitre de tutoriel)
    public void Refroidir(string machine) => chauffes.Remove(machine);
}
