using UnityEngine;
using Effet = Partie.Effet;

// Roulette hybride en entraînement : roue ralentie et tutoriel pas à pas (système commun : Tutoriel.cs).
// Une idée par écran, une seule fois par entraînement, au moment où la mécanique arrive :
//   but, rouge / noir / vert, cases dorées, mise et pari → viser → le zéro (2e lancer) →
//   série, quitte ou double (jetons, puis bonus) → l'effet gagné (un écran par effet), effets partout, remplacé ou prolongé →
//   la gomme qui efface ta case, la pichenette → la dette.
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

    // Mode entraînement supprimé : ces écrans ne s'affichent plus (textes repris par le tuto en bande, TutoBande.cs)
    static bool Entrainement => false;
    bool GommeFigee => gomme != null && gomme.Figee;
    // La 1re attaque est garantie (à partir du 2e lancer) pour que le joueur apprenne à la contrer
    bool PremiereAttaqueAFaire => !session.DejaVisite(CleAideAttaque);

    bool Tuto(string cle, string titre, string texte, params Picto[] pictos)
        => Entrainement && entrainement.tutoriel && Tutoriel.Etape("roue." + cle, titre, texte, pictos);

    static Picto T(string t) => Picto.Texte(t);
    static Picto T(string t, Color c) => Picto.Texte(t, c);
    static Picto Case(Color fond, string t) => new Picto { sorte = Picto.Sorte.Carte, texte = t, fond = fond, encre = fond.grayscale > 0.45f ? new Color(0.08f, 0.08f, 0.08f) : Color.white };
    Picto CaseRouge => Case(couleurRouge, $"x{gainCouleur}");
    Picto CaseNoire => Case(couleurNoir, $"x{gainCouleur}");
    static Picto CasePerdu => Case(couleurEfface, "X");

    void DebutEntrainement()
    {
        if (!Entrainement) return;
        Tuto("but", "LA ROULETTE", "Parie sur une <b>couleur</b>, puis <b>arrête la roue</b> dessus.\nIci, ce n'est pas la chance : c'est toi qui vises !",
             T("PARI", tutoCyan), Picto.Fleche, T("ROUE", tutoOr), Picto.Fleche, Picto.Jetons);
        Tuto("couleurs", "ROUGE, NOIR OU VERT", $"<b>Rouge</b> ou <b>noir</b> : ta mise <b>x{gainCouleur}</b>.\nLe <b>vert</b> (le zéro, tout fin) : ta mise <b>x{gainVert}</b> !",
             Case(couleurRouge, $"x{gainCouleur}"), Case(couleurNoir, $"x{gainCouleur}"), T(" "), Case(couleurVert, $"x{gainVert}"));
        Tuto("dorees", "LES CASES DORÉES", "Une case <b>dorée</b> : ta mise est <b>rendue</b>,\net tu gagnes un <b>bonus</b> sur toutes les machines.",
             Case(couleurOr, "+"), Picto.Fleche, Picto.Jetons, T("+", tutoCyan), T("BONUS", tutoVert));
        Tuto("mise", "MISE ET PARI", "<b>▲ ▼</b> : combien tu mises.   <b>◄ ►</b> : rouge, noir ou vert.\n<b>B1</b> : lance la roue.",
             Picto.Joystick("▲\n\n▼"), Picto.Jetons, T(" "), Picto.Joystick("◄   ►"), Case(couleurRouge, ""), Case(couleurNoir, ""), Case(couleurVert, ""), T(" "), Picto.Bouton(1));
    }

    // 1er lancer : comment viser ; 2e lancer : le zéro
    void TutoVise()
    {
        if (Tuto("vise", "VISE !", "<b>B1</b> arrête la roue <b>net</b>.\nLa case sous la <b>pointe</b>, tout en haut, décide.",
                 Picto.Bouton(1), Picto.Fleche, T("STOP", tutoOr))) return;
        Tuto("zero", "LE ZÉRO", $"Si tu n'as pas parié <b>vert</b>, le zéro te fait <b>perdre</b>.\nSi tu l'as parié... vise juste : <b>x{gainVert}</b> !",
             Case(couleurVert, "0"), Picto.Fleche, T($"x{gainVert}", tutoOr));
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
        if (!c.EstBonus)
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
        if (Tuto("partout", "UN EFFET PARTOUT", "Il dure quelques <b>secondes</b> et vaut sur les <b>3 machines</b>.\nLe compte à rebours est affiché en haut.",
                 Picto.Chrono, Picto.Fleche, T("x 3", tutoCyan)))
            Tuto("unseul", "UN SEUL EFFET À LA FOIS", "La roue reste ouverte : un <b>nouvel</b> effet <b>remplace</b> l'ancien,\nle <b>même</b> effet <b>se prolonge</b>.",
                 T("EFFET", tutoVert), T("+"), T("EFFET", tutoVert), Picto.Fleche, Picto.Chrono, T("+20 s", tutoOr));
    }

    // Juste avant qu'elle ne bouge ; la toute première attaque se fige au moment d'appuyer ("B3 !")
    void PreparerAttaqueEntrainement()
    {
        if (!Entrainement || gomme.Occupee || !session.GommePresente() || session.EffetTour == Effet.Museliere) return;
        Tuto("gomme", "LA GOMME ATTAQUE !", "Elle <b>tremble</b> et <b>rougit</b>...\npuis elle <b>efface</b> la case que tu vises : elle devient <b>PERDU</b>.",
             Picto.Gomme(0.3f), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, CaseRouge, Picto.Fleche, CasePerdu);
        Tuto("pichenette", "LA PICHENETTE : B3", "Appuie sur <b>B3</b> quand elle est bien rouge : tu la contres.\n<b>Trop tôt = raté !</b>",
             Picto.Gomme(1f), Picto.Fleche, Picto.Bouton(3), Picto.Fleche, T("PAF !", tutoCyan));
        if (session.PremiereVisite(CleAideAttaque)) gomme.figerPourAide = true;
    }

    void TutoEfface() =>
        Tuto("efface", "CASE EFFACÉE", "La case grise est maintenant <b>PERDU</b> : évite-la,\nvise une autre case de ta couleur ! Elle revient au prochain lancer.",
             CaseNoire, Picto.Fleche, CasePerdu);
}
