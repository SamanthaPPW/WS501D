using UnityEngine;
using Effet = Partie.Effet;

// Roue des bonus en entraînement : roue ralentie et tutoriel pas à pas (système commun : Tutoriel.cs).
// Une idée par écran, une seule fois par entraînement, au moment où la mécanique arrive :
//   but, bonus / malus, lancer → viser → l'effet gagné (un écran par effet) → quitte ou double →
//   effets sur toutes les machines, roue fermée → la gomme qui efface le Jackpot, la pichenette.
public partial class Roulette
{
    [Header("Entraînement : rythme ralenti, tutoriel pas à pas")]
    public ReglagesEntrainement entrainement = new ReglagesEntrainement();

    [System.Serializable]
    public class ReglagesEntrainement
    {
        public bool tutoriel = true;
        [Range(0.2f, 1f)] public float facteurVitesse = 0.6f;        // vitesse de la roue (n'accélère plus à chaque lancer)
        public float facteurAlerteGomme = 2f;                        // alerte de la gomme 2 fois plus longue
        [Range(0f, 1f)] public float facteurChanceAttaque = 0.5f;
        [Tooltip("Où mettre le bandeau ENTRAÎNEMENT : à droite, sous les barres du haut")]
        public Vector2 ancreBandeau = new Vector2(1f, 1f), positionBandeau = new Vector2(-12f, -134f);
    }

    static readonly Color tutoOr = new Color(0.95f, 0.80f, 0.30f), tutoRouge = new Color(1f, 0.35f, 0.35f),
                          tutoVert = new Color(0.49f, 1f, 0.6f), tutoCyan = new Color(0.37f, 0.89f, 1f);
    const string CleAideAttaque = "roue.aide.attaque";

    bool Entrainement => session != null && session.Entrainement;
    bool GommeFigee => gomme != null && gomme.Figee;
    // La 1re attaque est garantie (à partir du 2e lancer) pour que le joueur apprenne à la contrer
    bool PremiereAttaqueAFaire => !session.DejaVisite(CleAideAttaque);

    bool Tuto(string cle, string titre, string texte, params Picto[] pictos)
        => Entrainement && entrainement.tutoriel && Tutoriel.Etape("roue." + cle, titre, texte, pictos);

    static Picto T(string t) => Picto.Texte(t);
    static Picto T(string t, Color c) => Picto.Texte(t, c);

    void DebutEntrainement()
    {
        if (!Entrainement) return;
        Tutoriel.PlacerBandeau(entrainement.ancreBandeau, entrainement.positionBandeau);
        Tuto("but", "LA ROUE", "Ici on ne gagne pas de jetons : on gagne un <b>EFFET</b>\nqui change les règles sur <b>toutes les machines</b>.",
             T("ROUE", tutoOr), Picto.Fleche, T("EFFET", tutoCyan));
        Tuto("cases", "BONUS OU MALUS", "Case <b>dorée</b> : bonus.   Case <b>rouge</b> : malus.\nLa plus fine est la meilleure : le <b>JACKPOT</b>.",
             Picto.CarteSpeciale(couleurBonus, "+"), T("BONUS", tutoVert), T(" "), Picto.CarteSpeciale(tutoRouge, "-"), T("MALUS", tutoRouge));
        Tuto("lancer", "LANCER", $"Un lancer coûte <b>{prix} jetons</b>.\n<b>B1</b> : la roue part.",
             Picto.Jetons, T($"-{prix}", tutoRouge), Picto.Fleche, Picto.Bouton(1));
    }

    // Jetons fictifs épuisés : on en redonne (la roue, elle, n'accepte pas la dette)
    void RechargerSiBesoin()
    {
        if (session is PartieEntrainement p && p.Jetons < prix)
        {
            p.RechargerJetons();
            Tutoriel.Message("Jetons fictifs rechargés !", 2f);
        }
    }

    void TutoVise() =>
        Tuto("vise", "VISE !", "<b>B1</b> arrête la roue <b>net</b>.\nTu gagnes la case sous la <b>pointe</b>, tout en haut.",
             Picto.Bouton(1), Picto.Fleche, T("STOP", tutoOr));

    // Explique l'effet obtenu (un écran par effet, la 1re fois)
    void TutoEffet(Effet e)
    {
        string t;
        switch (e)
        {
            case Effet.Jackpot: t = "Tous tes gains sont <b>doublés</b>."; break;
            case Effet.Taxe: t = "La gomme prend la <b>moitié</b> de tes gains."; break;
            case Effet.SerieProtegee: t = "Perdre ne casse <b>pas</b> ta série :\nton multiplicateur est gardé."; break;
            case Effet.SerieBloquee: t = "Ton multiplicateur est <b>bloqué à x1</b>."; break;
            case Effet.Assurance: t = "Si tu perds, la <b>moitié</b> de ta mise est rendue."; break;
            case Effet.DoublePeine: t = "Si tu perds, tu perds <b>2 fois</b> ta mise."; break;
            case Effet.Museliere: t = "La gomme <b>n'attaque plus</b>."; break;
            case Effet.GommeEnragee: t = "La gomme attaque <b>tout le temps</b>.\nPrépare B3 !"; break;
            default: return;
        }
        bool bonus = Partie.EstBonus(e);
        string nom = Partie.NomEffet(e);
        int i = nom.IndexOf(" :");
        Tuto("effet." + e, i > 0 ? nom.Substring(0, i) : nom, t,
             Picto.CarteSpeciale(bonus ? couleurBonus : tutoRouge, bonus ? "+" : "-"), T(bonus ? "BONUS" : "MALUS", bonus ? tutoVert : tutoRouge));
    }

    void TutoDouble() =>
        Tuto("double", "QUITTE OU DOUBLE", $"<b>B2</b> : garde ton bonus ({secondesDeBase:0} s).\n<b>B1</b> : tente <b>{secondesDeBase * 2:0} s</b>. Raté, il devient un malus !",
             Picto.Bouton(2), T($"{secondesDeBase:0} s", tutoVert), T(" "), Picto.Bouton(1), T($"{secondesDeBase * 2:0} s ?", tutoOr));

    void TutoViseDouble() =>
        Tuto("visedouble", "VISE LE x2", "Une seule case <b>x2</b>, et la roue va plus vite.\n<b>B1</b> pour l'arrêter dessus.",
             Picto.Bouton(1), Picto.Fleche, T("x2", tutoOr));

    void TutoPartout()
    {
        if (Tuto("partout", "UN EFFET PARTOUT", "Il dure quelques <b>secondes</b> et vaut sur les <b>3 machines</b>.\nLe compte à rebours est affiché à gauche.",
                 Picto.Chrono, Picto.Fleche, T("x 3", tutoCyan)))
            Tuto("fermee", "LA ROUE SE FERME", "Un seul effet à la fois : la roue rouvre quand il est fini.\n<b>B2</b> : va en profiter sur une autre machine !",
                 Picto.Bouton(2), Picto.Fleche, Picto.Jetons);
    }

    // Juste avant qu'elle ne bouge ; la toute première attaque se fige au moment d'appuyer ("B3 !")
    void PreparerAttaqueEntrainement()
    {
        if (!Entrainement || gomme.Occupee || !session.GommePresente() || session.EffetTour == Effet.Museliere) return;
        Tuto("gomme", "LA GOMME ATTAQUE !", "Elle <b>tremble</b> et <b>rougit</b>...\npuis elle <b>efface le JACKPOT</b> : il devient une Taxe.",
             Picto.Gomme(0.3f), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, T("TAXE", tutoRouge));
        Tuto("pichenette", "LA PICHENETTE : B3", "Appuie sur <b>B3</b> quand elle est bien rouge : tu la contres.\n<b>Trop tôt = raté !</b>",
             Picto.Gomme(1f), Picto.Fleche, Picto.Bouton(3), Picto.Fleche, T("PAF !", tutoCyan));
        if (session.PremiereVisite(CleAideAttaque)) gomme.figerPourAide = true;
    }

    void TutoEfface() =>
        Tuto("efface", "JACKPOT EFFACÉ", "La case grise « <b>---</b> » est maintenant une <b>Taxe</b>.\nÉvite-la ! Le Jackpot revient au prochain lancer.",
             Picto.CarteSpeciale(couleurBonus, "J"), Picto.Fleche, Picto.Carte("---"));
}
