using UnityEngine;

// Machine à sous : tutoriel pas à pas PENDANT la partie (système commun : Tutoriel.cs). B2 le passe en entier.
// Une idée par écran, une seule fois par partie, au moment où la mécanique arrive :
//   but, cible, mise → arrêt des rouleaux et la bombe → ce que rapportent 1/2/3 touches → le combo →
//   la gomme (elle sabote le tour) et la barre verte → plus de jetons = fin.
public partial class SlotMachine
{
    [Header("Tutoriel")]
    public ReglagesEntrainement entrainement = new ReglagesEntrainement();

    // (ancien nom gardé pour ne pas perdre le réglage de la scène ; seul "tutoriel" sert encore)
    [System.Serializable]
    public class ReglagesEntrainement
    {
        public bool tutoriel = true;
    }

    static readonly Color tutoVert = new Color(0.49f, 1f, 0.6f);
    const string CleAideAttaque = "slot.aide.attaque";

    // Le tutoriel de la machine à sous est la bande « TUTO MACHINE À SOUS » (TutoBande.cs, textes dans
    // Resources/Tuto/tutos.json). Ces écrans pas à pas ne s'affichent plus (gardés au cas où).
    bool TutoActif => false;
    // La 1re attaque est garantie (après les tours de grâce) pour que le joueur apprenne à la contrer
    bool PremiereAttaqueAFaire => !session.DejaVisite(CleAideAttaque);

    bool Tuto(string cle, string titre, string texte, params Picto[] pictos)
        => TutoActif && Tutoriel.Etape("slot." + cle, titre, texte, pictos);

    static Picto T(string t) => Picto.Texte(t);
    static Picto T(string t, Color c) => Picto.Texte(t, c);
    // Le dessin d'un fruit (une carte avec son nom s'il manque)
    static Picto F(string sym) => Picto.Symbole(Art.Image(CleImage(sym)), sym.Length > 3 ? sym.Substring(0, 3) : sym, new Color(0.84f, 0f, 0.2f));

    void DebutEntrainement()
    {
        if (!TutoActif) return;
        Tuto("but", "LE BUT", "Choisis un fruit : c'est ta <b>CIBLE</b>.\nPuis arrête les 3 rouleaux dessus.",
             F("CERISE"), Picto.Fleche, F("CERISE"), F("CERISE"), F("CERISE"), Picto.Fleche, T("GAGNÉ", tutoVert));
        Tuto("cible", "CHOISIR LA CIBLE", $"<b>◄ ►</b> : change de cible, elle s'affiche en haut. Le 7 est rare mais paie <b>x{gainFruits[0]:0.#}</b>,\nl'orange est partout mais paie <b>x{gainFruits[gainFruits.Length - 1]:0.#}</b> (tableau à gauche).",
             Picto.Joystick("◄   ►"), Picto.Fleche, F("7"), T($"x{gainFruits[0]:0.#}", Or), T(" "), F("ORANGE"), T($"x{gainFruits[gainFruits.Length - 1]:0.#}", Or));
        Tuto("mise", "LA MISE", "<b>▲ ▼</b> : combien tu mises (jamais plus que tes jetons).\n<b>B1</b> : lance les rouleaux.",
             Picto.Joystick("▲\n\n▼"), Picto.Fleche, Picto.Jetons, T(" "), Picto.Bouton(1));
    }

    void TutoArret()
    {
        Tuto("arret", "ARRÊTE AU BON MOMENT", "<b>B1</b> arrête les rouleaux, un par un.\nAppuie quand ta cible est <b>dans le cadre doré</b>, au milieu.",
             F("CERISE"), Picto.Fleche, Picto.Bouton(1), Picto.Fleche, T("STOP", Or));
        Tuto("bombe", "ATTENTION À LA BOMBE", "Elle est rare, mais si un rouleau s'arrête dessus :\n<b>BOUM, ta mise est perdue tout de suite.</b>",
             F(Bombe), Picto.Fleche, T("BOUM !", Rouge));
    }

    // Après une explosion (rien si l'écran de la bombe a déjà été vu)
    void TutoBombe() =>
        Tuto("bombe", "ATTENTION À LA BOMBE", "Un rouleau arrêté sur la bombe :\n<b>BOUM, ta mise est perdue tout de suite.</b>",
             F(Bombe), Picto.Fleche, T("BOUM !", Rouge));

    // Après le tout premier résultat
    void TutoTouches()
    {
        if (Tuto("touches", "COMBIEN DE TOUCHES ?", "Aucune cible : mise perdue.   <b>1</b> : tu récupères la <b>moitié</b>.\n<b>2</b> : ta mise est <b>remboursée</b> (le combo est gardé).",
                 T("1", Orange), Picto.Fleche, T("1/2", Orange), T(" "), T("2"), Picto.Fleche, T("x1")))
            Tuto("touches3", "3 TOUCHES : GAGNÉ !", "Les <b>3 rouleaux</b> sur ta cible : tu gagnes.\nPlus la cible est rare, plus ça paie.",
                 F("CERISE"), F("CERISE"), F("CERISE"), Picto.Fleche, T($"x{gainFruits[1]:0.#}", tutoVert));
    }

    // Après le premier gain
    void TutoCombo() =>
        Tuto("combo", "LE COMBO", $"Chaque gain d'affilée fait <b>monter tous les multiplicateurs</b> (jusqu'à x{facteurComboMax:0.#})...\nmais les rouleaux <b>accélèrent</b> (vitesse sous la machine). Perdre : retour au départ.",
             T("x1"), Picto.Fleche, T($"x{1f + bonusParCombo:0.#}", Orange), Picto.Fleche, T($"x{facteurComboMax:0.#}", Orange));

    // Juste avant la barre verte. Vrai = la 1re attaque de la partie : le curseur attendra dans le vert.
    bool TutoGomme()
    {
        if (!TutoActif) return false;
        Tuto("gomme", "LA GOMME ATTAQUE !", "Après ton <b>1er rouleau</b>, elle veut <b>saboter ton tour</b> :\nsi elle réussit, tu seras <b>au mieux remboursé</b>.",
             F("CERISE"), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, T("x1", Orange));
        Tuto("barre", "CONTRE-LA : B1 DANS LE VERT", $"Un curseur fait des allers-retours sur une barre.\nAppuie sur <b>B1</b> quand il est dans le <b>VERT</b>. Rien en {delaiGomme:0} s ou hors du vert = raté !",
             T("|", Color.white), T("[ ]", tutoVert), Picto.Fleche, Picto.Bouton(1), Picto.Fleche, T("PARÉ !", tutoVert));
        return session.PremiereVisite(CleAideAttaque);
    }

    void TutoCibleChangee() =>
        Tuto("changee", "LA GOMME T'A EU", "Au hasard, elle a <b>transformé ton 1er rouleau</b> ou <b>changé ta cible</b>.\nCe tour-ci rapporte <b>au mieux ta mise</b> : vise quand même !",
             Picto.Gomme(1f), Picto.Fleche, F("CERISE"), Picto.Fleche, F("ORANGE"), Picto.Fleche, T("x1", Orange));

    void TutoEntreDeuxTours()
    {
        if (!TutoActif) return;
        if (session.Jetons < mises[mises.Length - 1] * 2)
            Tuto("jetons", "ATTENTION AUX JETONS", "Tu ne peux miser que ce que tu as.\n<b>Plus assez pour la plus petite mise = la partie s'arrête.</b>",
                 Picto.Jetons, Picto.Fleche, T("0", Rouge), Picto.Fleche, T("FIN", Rouge));
    }
}
