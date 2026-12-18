using UnityEngine;

// Machine à sous en entraînement : rythme ralenti et tutoriel pas à pas (système commun : Tutoriel.cs).
// Une idée par écran, une seule fois par entraînement, au moment où la mécanique arrive :
//   but, cible, mise → arrêt des rouleaux → ce que rapportent 1/2/3 touches → le combo →
//   la gomme (elle change la cible) et la pichenette en rythme → plus de jetons = fin.
public partial class SlotMachine
{
    [Header("Entraînement : rythme ralenti, tutoriel pas à pas")]
    public ReglagesEntrainement entrainement = new ReglagesEntrainement();

    [System.Serializable]
    public class ReglagesEntrainement
    {
        public bool tutoriel = true;
        [Range(0.2f, 1f)] public float facteurVitesse = 0.6f;        // rouleaux
        public float facteurAlerteGomme = 1.6f;                      // barre de rythme plus lente
        [Range(0f, 1f)] public float facteurChanceAttaque = 0.5f;
        [Tooltip("Où mettre le bandeau ENTRAÎNEMENT : à droite, sous les barres du haut")]
        public Vector2 ancreBandeau = new Vector2(1f, 1f), positionBandeau = new Vector2(-12f, -134f);
    }

    static readonly Color tutoVert = new Color(0.49f, 1f, 0.6f), tutoCyan = new Color(0.37f, 0.89f, 1f);
    const string CleAideAttaque = "slot.aide.attaque";

    bool Entrainement => session != null && session.Entrainement;
    // La 1re attaque est garantie (après les tours de grâce) pour que le joueur apprenne à la contrer
    bool PremiereAttaqueAFaire => !session.DejaVisite(CleAideAttaque);

    bool Tuto(string cle, string titre, string texte, params Picto[] pictos)
        => Entrainement && entrainement.tutoriel && Tutoriel.Etape("slot." + cle, titre, texte, pictos);

    static Picto T(string t) => Picto.Texte(t);
    static Picto T(string t, Color c) => Picto.Texte(t, c);
    // Un symbole posé sur une case crème, comme sur les rouleaux
    // (le dessin de l'animal s'il existe : 7 = lion, BAR = chouette, CER = cochon, CIT = grenouille)
    static Picto S(string t) => Sym(t, new Color(0.84f, 0f, 0.48f));
    static Picto B(string t) => Sym(t, new Color(0.12f, 0.36f, 1f));
    static Picto Sym(string t, Color c)
    {
        string cle = t == "7" ? "sept" : t == "BAR" ? "bar" : t == "CER" ? "cerise" : t == "CIT" ? "citron" : "cloche";
        return Picto.Symbole(Art.Image("symboles/" + cle), t, c);
    }

    void DebutEntrainement()
    {
        if (!Entrainement) return;
        Tutoriel.PlacerBandeau(entrainement.ancreBandeau, entrainement.positionBandeau);
        Tuto("but", "LE BUT", "Choisis un symbole : c'est ta <b>CIBLE</b>.\nPuis arrête les 3 rouleaux dessus.",
             S("CER"), Picto.Fleche, S("CER"), S("CER"), S("CER"), Picto.Fleche, T("GAGNÉ", tutoVert));
        Tuto("cible", "CHOISIR LA CIBLE", $"<b>◄ ►</b> : change de cible, elle s'affiche en haut. Le lion est rare mais paie <b>x{gain3Touches[0]:0.#}</b>,\nla grenouille est partout mais paie <b>x{gain3Touches[gain3Touches.Length - 1]:0.#}</b> (tableau à gauche).",
             Picto.Joystick("◄   ►"), Picto.Fleche, Sym("7", Rouge), T($"x{gain3Touches[0]:0.#}", Or), T(" "), Sym("CIT", new Color(0.09f, 0.6f, 0f)), T($"x{gain3Touches[gain3Touches.Length - 1]:0.#}", Or));
        Tuto("mise", "LA MISE", "<b>▲ ▼</b> : combien tu mises (jamais plus que tes jetons).\n<b>B1</b> : lance les rouleaux.",
             Picto.Joystick("▲\n\n▼"), Picto.Fleche, Picto.Jetons, T(" "), Picto.Bouton(1));
    }

    void TutoArret() =>
        Tuto("arret", "ARRÊTE AU BON MOMENT", "<b>B1</b> arrête les rouleaux, un par un.\nAppuie quand ta cible est <b>dans le cadre doré</b>, au milieu.",
             S("CER"), Picto.Fleche, Picto.Bouton(1), Picto.Fleche, T("STOP", Or));

    // Après le tout premier résultat
    void TutoTouches()
    {
        if (Tuto("touches", "COMBIEN DE TOUCHES ?", "Aucune cible : mise perdue.   <b>1</b> : tu récupères la <b>moitié</b>.\n<b>2</b> : ta mise est <b>remboursée</b> (le combo est gardé).",
                 T("1", Orange), Picto.Fleche, T("1/2", Orange), T(" "), T("2"), Picto.Fleche, T("x1")))
            Tuto("touches3", "3 TOUCHES : GAGNÉ !", "Les <b>3 rouleaux</b> sur ta cible : tu gagnes.\nPlus la cible est rare, plus ça paie.",
                 S("CER"), S("CER"), S("CER"), Picto.Fleche, T($"x{gain3Touches[3]:0.#}", tutoVert));
    }

    // Après le premier gain
    void TutoCombo() =>
        Tuto("combo", "LE COMBO", $"Chaque gain d'affilée fait <b>monter tous les multiplicateurs</b> (jusqu'à x{facteurComboMax:0.#})...\nmais les rouleaux <b>accélèrent</b> et la gomme attaque plus. Perdre : retour au départ.",
             T("x1"), Picto.Fleche, T($"x{1f + bonusParCombo:0.#}", Orange), Picto.Fleche, T($"x{facteurComboMax:0.#}", Orange), T(" "), Picto.Gomme(1f));

    // Juste avant la barre de rythme. Vrai = la 1re attaque de l'entraînement : le marqueur attendra B3 dans le cercle.
    bool TutoGomme()
    {
        if (!Entrainement) return false;
        Tuto("gomme", "LA GOMME ATTAQUE !", "Après ton <b>1er rouleau</b>, elle veut <b>changer ta cible</b>\npour les 2 derniers.",
             S("CER"), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, B("BAR"));
        Tuto("pichenette", "LA PICHENETTE : B3", "À côté d'elle, un marqueur <b>monte</b> vers le <b>cercle</b>.\nAppuie sur <b>B3</b> quand il est dedans. <b>Trop tôt ou trop tard = raté !</b>",
             T("→ →", tutoCyan), T("( )", Or), Picto.Fleche, Picto.Bouton(3), Picto.Fleche, T("PARÉ !", tutoVert));
        return session.PremiereVisite(CleAideAttaque);
    }

    void TutoCibleChangee() =>
        Tuto("changee", "CIBLE CHANGÉE", "Ton 1er rouleau compte toujours. Vise la <b>nouvelle cible</b> sur les 2 derniers :\n3 touches, payées au <b>multiplicateur de la nouvelle cible</b> !",
             S("CER"), Picto.Fleche, B("BAR"), B("BAR"), Picto.Fleche, T("GAGNÉ", tutoVert));

    void TutoEntreDeuxTours()
    {
        if (!Entrainement) return;
        if (session.Jetons < mises[mises.Length - 1] * 2)
            Tuto("jetons", "ATTENTION AUX JETONS", "Tu ne peux miser que ce que tu as.\n<b>Plus assez pour la plus petite mise = la partie s'arrête.</b>",
                 Picto.Jetons, Picto.Fleche, T("0", Rouge), Picto.Fleche, T("FIN", Rouge));
    }
}
