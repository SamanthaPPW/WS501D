using UnityEngine;

// Machine à sous en entraînement : rythme ralenti et tutoriel pas à pas (système commun : Tutoriel.cs).
// Une idée par écran, une seule fois par entraînement, au moment où la mécanique arrive :
//   but, cible, mise → arrêt des rouleaux → ce que rapportent 1/2/3 touches → quitte ou double →
//   la gomme (cible effacée) et la pichenette → série, chauffe, dette.
public partial class SlotMachine
{
    [Header("Entraînement : rythme ralenti, tutoriel pas à pas")]
    public ReglagesEntrainement entrainement = new ReglagesEntrainement();

    [System.Serializable]
    public class ReglagesEntrainement
    {
        public bool tutoriel = true;
        [Range(0.2f, 1f)] public float facteurVitesse = 0.6f;        // rouleaux et curseur du quitte ou double
        public float facteurAlerteGomme = 2f;                        // alerte de la gomme 2 fois plus longue
        [Range(0f, 1f)] public float facteurChanceAttaque = 0.5f;
        [Tooltip("Où mettre le bandeau ENTRAÎNEMENT : à droite, sous les barres du haut")]
        public Vector2 ancreBandeau = new Vector2(1f, 1f), positionBandeau = new Vector2(-12f, -134f);
    }

    static readonly Color tutoVert = new Color(0.49f, 1f, 0.6f), tutoCyan = new Color(0.37f, 0.89f, 1f);
    const string CleAideAttaque = "slot.aide.attaque";

    // Mode entraînement supprimé : ces écrans ne s'affichent plus (textes repris par le tuto en bande, TutoBande.cs)
    static bool Entrainement => false;
    bool GommeFigee => gomme != null && gomme.Figee;
    // La 1re attaque est garantie (après les tours de grâce) pour que le joueur apprenne à la contrer
    bool PremiereAttaqueAFaire => !session.DejaVisite(CleAideAttaque);

    bool Tuto(string cle, string titre, string texte, params Picto[] pictos)
        => Entrainement && entrainement.tutoriel && Tutoriel.Etape("slot." + cle, titre, texte, pictos);

    static Picto T(string t) => Picto.Texte(t);
    static Picto T(string t, Color c) => Picto.Texte(t, c);
    // Un symbole posé sur une case crème, comme sur les rouleaux
    static Picto S(string t) => Picto.Carte(t, new Color(0.84f, 0f, 0.48f));
    static Picto Autre => Picto.Carte("7", new Color(0.12f, 0.36f, 1f));

    void DebutEntrainement()
    {
        if (!Entrainement) return;
        Tuto("but", "LE BUT", "Choisis un symbole : c'est ta <b>CIBLE</b>.\nPuis arrête les 3 rouleaux dessus.",
             S("CER"), Picto.Fleche, S("CER"), S("CER"), S("CER"), Picto.Fleche, T("GAGNÉ", tutoVert));
        Tuto("cible", "CHOISIR LA CIBLE", $"<b>◄ ►</b> : change de cible. Le 7 est rare mais paie <b>x{gain3Touches[0]:0.#}</b>,\nle citron est partout mais paie <b>x{gain3Touches[gain3Touches.Length - 1]:0.#}</b>.",
             Picto.Joystick("◄   ►"), Picto.Fleche, Picto.Carte("7", Rouge), T($"x{gain3Touches[0]:0.#}", Or), T(" "), Picto.Carte("CIT", new Color(0.09f, 0.6f, 0f)), T($"x{gain3Touches[gain3Touches.Length - 1]:0.#}", Or));
        Tuto("mise", "LA MISE", "<b>▲ ▼</b> : combien tu mises.\n<b>B1</b> : lance les rouleaux.",
             Picto.Joystick("▲\n\n▼"), Picto.Fleche, Picto.Jetons, T(" "), Picto.Bouton(1));
    }

    void TutoArret() =>
        Tuto("arret", "ARRÊTE AU BON MOMENT", "<b>B1</b> arrête les rouleaux, un par un.\nAppuie quand ta cible passe sur la <b>ligne dorée</b>, au milieu.",
             S("CER"), Picto.Fleche, Picto.Bouton(1), Picto.Fleche, T("STOP", Or));

    // Après le tout premier résultat
    void TutoTouches()
    {
        if (Tuto("touches", "COMBIEN DE TOUCHES ?", "Aucune cible : mise perdue.   <b>1</b> : tu récupères la <b>moitié</b>.\n<b>2</b> : ta mise est <b>remboursée</b>.",
                 T("1", Orange), Picto.Fleche, T("1/2", Orange), T(" "), T("2"), Picto.Fleche, T("x1")))
            Tuto("touches3", "3 TOUCHES : GAGNÉ !", "Les <b>3 rouleaux</b> sur ta cible : tu gagnes.\nPlus la cible est rare, plus ça paie.",
                 S("CER"), S("CER"), S("CER"), Picto.Fleche, T($"x{gain3Touches[3]:0.#}", tutoVert));
    }

    void TutoDouble()
    {
        Tuto("serie", "LA SÉRIE", $"Gagner plusieurs fois d'affilée monte le multiplicateur\n(jusqu'à <b>x{multiplicateurMaxMachine}</b> ici). Perdre le remet à x1.",
             T("x1"), Picto.Fleche, T($"x{multiplicateurMaxMachine}", Orange));
        Tuto("double", "QUITTE OU DOUBLE", "<b>B1</b> : tente de <b>doubler</b> ton gain. Raté, tu perds tout !\n<b>B2</b> : prends tes jetons et arrête là.",
             Picto.Bouton(1), T("x2 ?", Or), T(" "), Picto.Bouton(2), Picto.Fleche, Picto.Jetons);
    }

    void TutoBarre() =>
        Tuto("barre", "VISE LE VERT", "Le curseur fait des allers-retours.\n<b>B1</b> quand il est dans la <b>zone verte</b>.",
             T("--"), T("VERT", tutoVert), T("--"), Picto.Fleche, Picto.Bouton(1));

    // Juste avant qu'elle ne bouge ; la toute première attaque se fige au moment d'appuyer ("B3 !")
    void PreparerAttaqueEntrainement()
    {
        if (!Entrainement || !session.GommePresente() || session.EffetTour == Partie.Effet.Museliere) return;
        Tuto("gomme", "LA GOMME ATTAQUE !", "Elle <b>tremble</b> et <b>rougit</b>...\npuis elle <b>efface ta cible</b> sur un rouleau.",
             Picto.Gomme(0.3f), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, S("CER"), Picto.Fleche, Picto.Carte("---"));
        Tuto("pichenette", "LA PICHENETTE : B3", "Appuie sur <b>B3</b> quand elle est bien rouge : tu la contres.\n<b>Trop tôt = raté !</b>",
             Picto.Gomme(1f), Picto.Fleche, Picto.Bouton(3), Picto.Fleche, T("PAF !", tutoCyan));
        if (session.PremiereVisite(CleAideAttaque)) gomme.figerPourAide = true;
    }

    void TutoEffacee() =>
        Tuto("effacee", "CIBLE EFFACÉE", "Ce rouleau n'a plus ta cible <b>pour ce tour</b>.\nElle revient au prochain lancer.",
             S("CER"), Picto.Fleche, Picto.Carte("---"));

    void TutoZoneEffacee() =>
        Tuto("zone", "ZONE EFFACÉE", "La gomme a effacé la <b>moitié</b> de la zone verte.\nVise encore mieux !",
             T("VERT", tutoVert), Picto.Fleche, T("V", tutoVert));

    void TutoEntreDeuxTours()
    {
        if (!Entrainement) return;
        if (session.Jetons < mises[indexMise])
            Tuto("dette", "LA DETTE", "Plus assez de jetons ? Tu peux <b>quand même miser</b>.\nTon solde passe sous zéro : c'est la dette.",
                 Picto.Jetons, Picto.Fleche, T("-25", Rouge));
        if (session.Chaleur(NomMachine) >= 4f)
            Tuto("chauffe", "LA MACHINE CHAUFFE", "Chaque tour la fait chauffer : les rouleaux <b>accélèrent</b>.\nVa jouer ailleurs, elle refroidit.",
                 Picto.Chauffe, Picto.Fleche, Autre, Autre, Autre);
    }
}
