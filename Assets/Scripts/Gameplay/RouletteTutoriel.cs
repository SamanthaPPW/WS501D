using UnityEngine;
using Effet = Partie.Effet;

// Roue mixte en entraînement : roue ralentie et tutoriel pas à pas (système commun : Tutoriel.cs).
// Une idée par écran, une seule fois par entraînement, au moment où la mécanique arrive :
//   but, cases de jetons, cases d'effets, mise → viser → les cases fines (2e lancer) →
//   série, quitte ou double (jetons, puis bonus) → l'effet gagné (un écran par effet), effets partout, roue fermée →
//   la gomme qui efface le Jackpot, la pichenette → la dette.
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
        => entrainement.tutoriel && Tutoriel.Actifs && Tutoriel.Etape("roue." + cle, titre, texte, pictos);   // dans la vraie partie

    static Picto T(string t) => Picto.Texte(t);
    static Picto T(string t, Color c) => Picto.Texte(t, c);

    void DebutEntrainement()
    {
        if (!entrainement.tutoriel || !Tutoriel.Actifs) return;
        Tutoriel.PlacerBandeau(entrainement.ancreBandeau, entrainement.positionBandeau);
        Tuto("but", "LA ROUE", "Arrête-la : tu gagnes des <b>jetons</b>,\nou un <b>effet</b> sur <b>toutes les machines</b>.",
             T("ROUE", tutoOr), Picto.Fleche, Picto.Jetons, T("ou", tutoCyan), T("EFFET", tutoVert));
        Tuto("jetons", "CASES DE JETONS", "<b>Dorée</b> : ta mise est multipliée.\n<b>Noire</b> : ta mise est <b>perdue</b>.",
             Picto.CarteSpeciale(couleurGain, "x2"), Picto.CarteSpeciale(couleurGrosGain, "x3"), Picto.CarteSpeciale(couleurJackpot, "x10"), T(" "), CartePerdu);
        Tuto("effets", "CASES D'EFFETS", "<b>Verte</b> : un bonus, et ta mise est <b>rendue</b>.\n<b>Rouge</b> : un malus, et ta mise est <b>perdue</b>.",
             Picto.CarteSpeciale(tutoVert, "+"), T("BONUS", tutoVert), T(" "), Picto.CarteSpeciale(tutoRouge, "-"), T("MALUS", tutoRouge));
        Tuto("mise", "LA MISE", "<b>▲ ▼</b> : combien tu mises.\n<b>B1</b> : lance la roue.",
             Picto.Joystick("▲\n\n▼"), Picto.Fleche, Picto.Jetons, T(" "), Picto.Bouton(1));
    }

    static Picto CartePerdu => new Picto { sorte = Picto.Sorte.Carte, texte = "0", fond = couleurPerdu, encre = Color.white };

    // 1er lancer : comment viser ; 2e lancer : quoi viser
    void TutoVise()
    {
        if (Tuto("vise", "VISE !", "<b>B1</b> arrête la roue <b>net</b>.\nTu gagnes la case sous la <b>pointe</b>, tout en haut.",
                 Picto.Bouton(1), Picto.Fleche, T("STOP", tutoOr))) return;
        Tuto("fines", "VISE LES CASES FINES", "Plus une case est <b>fine</b>, plus elle paie.\nLa plus fine de toutes : le <b>JACKPOT x10</b> !",
             Picto.CarteSpeciale(couleurGain, "x2"), Picto.Fleche, Picto.CarteSpeciale(couleurGrosGain, "x3"), Picto.Fleche, Picto.CarteSpeciale(couleurJackpot, "x10"));
    }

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
             Picto.CarteSpeciale(bonus ? tutoVert : tutoRouge, bonus ? "+" : "-"), T(bonus ? "BONUS" : "MALUS", bonus ? tutoVert : tutoRouge));
    }

    // Au 1er gain de jetons, puis au 1er bonus : ce n'est pas la même chose qui double
    void TutoDouble(CaseRoue c)
    {
        if (c.EstGain)
        {
            Tuto("serie", "LA SÉRIE", "Gagne plusieurs fois d'affilée : tes gains sont\n<b>multipliés</b> (x2, x3...). Perdre remet à x1.",
                 T("x1"), Picto.Fleche, T("x2"), Picto.Fleche, T("x3", tutoOr));
            Tuto("double.jetons", "QUITTE OU DOUBLE", "<b>B2</b> : prends tes jetons.\n<b>B1</b> : <b>double</b> ton gain... ou perds tout !",
                 Picto.Bouton(2), Picto.Jetons, T(" "), Picto.Bouton(1), T("x2 ?", tutoOr));
        }
        else
            Tuto("double.effet", "DOUBLER UN BONUS", $"<b>B2</b> : garde ton bonus ({secondesDeBase:0} s) et ta mise.\n<b>B1</b> : tente <b>{secondesDeBase * 2:0} s</b>. Raté, il devient un malus !",
                 Picto.Bouton(2), T($"{secondesDeBase:0} s", tutoVert), T(" "), Picto.Bouton(1), T($"{secondesDeBase * 2:0} s ?", tutoOr));
    }

    void TutoEntreDeuxLancers()
    {
        if (session.Jetons < mises[indexMise])
            Tuto("dette", "LA DETTE", "Plus assez de jetons ? Tu peux <b>quand même miser</b>.\nTon solde passe sous zéro : c'est la dette.",
                 Picto.Jetons, Picto.Fleche, T("-25", tutoRouge));
    }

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
        Tuto("gomme", "LA GOMME ATTAQUE !", "Elle <b>tremble</b> et <b>rougit</b>...\net le <b>JACKPOT x10</b> devient <b>PERDU</b>.",
             Picto.Gomme(0.3f), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, Picto.CarteSpeciale(couleurJackpot, "x10"), Picto.Fleche, CartePerdu);
        Tuto("pichenette", "LA PICHENETTE : B3", "Appuie sur <b>B3</b> quand elle est bien rouge : tu la contres.\n<b>Trop tôt = raté !</b>",
             Picto.Gomme(1f), Picto.Fleche, Picto.Bouton(3), Picto.Fleche, T("PAF !", tutoCyan));
        if (session.PremiereVisite(CleAideAttaque)) gomme.figerPourAide = true;
    }

    void TutoEfface() =>
        Tuto("efface", "JACKPOT EFFACÉ", "La case grise est maintenant <b>PERDU</b> : évite-la !\nLe Jackpot revient au prochain lancer.",
             Picto.CarteSpeciale(couleurJackpot, "x10"), Picto.Fleche, CartePerdu);
}
