using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Tutoriel du blackjack, en entraînement seulement (système commun : Tutoriel.cs).
// Pour quelqu'un qui n'a jamais joué : une idée par écran, phrases courtes, cartes dessinées en exemple.
// Jeu figé pendant chaque écran, B1 pour continuer. Chaque écran n'apparaît qu'une fois par entraînement,
// au moment où la mécanique arrive. Coupable : Inspector > entrainement > tutoriel.
//
//   A. Les règles (12 écrans), avant la toute première mise. Revoir à tout moment : ◄ sur l'écran de mise (Recap).
//   B. La 1re main est guidée : les totaux après la donne, un conseil à chaque décision, puis POURQUOI on a
//      gagné ou perdu. Rappel permanent de la valeur des cartes en bas à gauche (entrainement.rappelValeurs).
//   C. Les mécaniques de Casi-NO!, chacune quand elle arrive : mise, récap, carte, rester, chrono, avantages
//      (voir, doubler), provocation, pari, colère, attaque, pichenette, explosion, carte effacée, série,
//      cartes spéciales, chauffe, dette.
public partial class Blackjack
{
    static readonly Color tutoOr = new Color(0.95f, 0.80f, 0.30f), tutoRouge = new Color(1f, 0.35f, 0.35f),
                          tutoVert = new Color(0.49f, 1f, 0.6f), tutoCyan = new Color(0.37f, 0.89f, 1f),
                          tutoOrange = new Color(1f, 0.53f, 0f), tutoViolet = new Color(0.85f, 0.6f, 1f);

    bool TutoPossible => entrainement.tutoriel && Tutoriel.Actifs;   // dans la vraie partie (plus de mode entraînement)

    bool Tuto(string cle, string titre, string texte, params Picto[] pictos)
        => TutoPossible && Tutoriel.Etape("blackjack." + cle, titre, texte, pictos);

    static Picto C(string signe) => Picto.Carte(signe);
    static Picto T(string texte) => Picto.Texte(texte);
    static Picto T(string texte, Color c) => Picto.Texte(texte, c);

    // ---------- A. LES RÈGLES ----------

    struct Ecran
    {
        public string cle, titre, texte;
        public Picto[] pictos;
        public Ecran(string cle, string titre, string texte, params Picto[] pictos) { this.cle = cle; this.titre = titre; this.texte = texte; this.pictos = pictos; }
    }

    Ecran[] Regles() => new[]
    {
        new Ecran("regle.but", "LE BUT",
            "Fais un total <b>plus proche de 21</b> que le croupier.\n<b>Sans jamais dépasser 21.</b>",
            C("10"), T("+"), C("9"), T("="), T("19", tutoOr)),
        new Ecran("regle.chiffres", "LA VALEUR DES CARTES",
            "De 2 à 10, une carte vaut <b>son chiffre</b>.\nUn 2 vaut 2, un 10 vaut 10.",
            C("2"), T("= 2", tutoOr), T(" "), C("10"), T("= 10", tutoOr)),
        new Ecran("regle.figures", "LES FIGURES",
            "Valet (V), Dame (D) et Roi (R)\nvalent <b>10</b> chacun.",
            C("V"), C("D"), C("R"), T("="), T("10", tutoOr)),
        new Ecran("regle.as", "L'AS",
            "L'As vaut <b>1 ou 11</b>.\nLe jeu choisit tout seul ce qui t'arrange.",
            C("A"), T("="), T("1", tutoOr), T("ou"), T("11", tutoOr)),
        new Ecran("regle.as11", "L'AS : EXEMPLE",
            "A + 6 = <b>17</b>.\nIci, l'As vaut 11.",
            C("A"), T("+"), C("6"), T("="), T("17", tutoOr)),
        new Ecran("regle.as1", "L'AS : AUTRE EXEMPLE",
            "A + 6 + 9 = <b>16</b>.\nIci, l'As vaut 1 (avec 11, ça ferait 26 : trop !).",
            C("A"), T("+"), C("6"), T("+"), C("9"), T("="), T("16", tutoOr)),
        new Ecran("regle.total", "TON TOTAL",
            "Additionne tes cartes : 9 + 7 = <b>16</b>.\nTon total s'affiche à côté de tes cartes.",
            C("9"), T("+"), C("7"), T("="), T("16", tutoOr)),
        new Ecran("regle.saute", "SAUTÉ !",
            "Plus de 21 : tu <b>SAUTES</b> (« BUST »).\nTu perds tout de suite, même si le croupier saute après.",
            C("10"), T("+"), C("8"), T("+"), C("5"), T("="), T("23", tutoRouge)),
        new Ecran("regle.blackjack", "BLACKJACK !",
            "Un As + une carte qui vaut 10, avec tes <b>2 premières cartes</b>.\nLe meilleur coup : payé <b>x2,5</b>.",
            C("A"), T("+"), C("R"), T("="), T("21", tutoOr), T(" "), T("x2,5", tutoVert)),
        new Ecran("regle.croupier", "LE CROUPIER",
            "Une de ses cartes est <b>cachée</b>.\nIl joue <b>après toi</b>.",
            C("10"), Picto.CarteDos, T("="), T("10 + ?", tutoOr)),
        new Ecran("regle.croupier17", "LE CROUPIER TIRE",
            "Il tire <b>obligatoirement</b> jusqu'à avoir 17 ou plus.\nS'il dépasse 21, il saute : <b>tu gagnes</b>.",
            C("6"), T("+"), C("10"), T("="), T("16"), Picto.Fleche, C("+"), Picto.Fleche, T("17+", tutoOr)),
        new Ecran("regle.gagne", "QUI GAGNE ?",
            "Le plus proche de 21 gagne : ta mise <b>x2</b>.\nÉgalité : ta mise est <b>rendue</b>.",
            T("19", tutoVert), T("contre"), T("17", tutoRouge), Picto.Fleche, Picto.Jetons, T("x2", tutoVert)),
    };

    // ◄ sur l'écran de mise : toutes les règles, même déjà vues
    void Recap()
    {
        Sons.Jouer(Son.Clac);
        Tutoriel.Revoir("RÉCAP DES RÈGLES", "Les règles du blackjack, un écran à la fois.\n<b>B1</b> pour passer à la suivante.",
                        C("A"), T("+"), C("R"), T("="), T("21", tutoOr));
        foreach (Ecran e in Regles()) Tutoriel.Revoir(e.titre, e.texte, e.pictos);
    }

    // ---------- C. MISE, PARI ----------

    int misesTuto;

    void TutoMise()
    {
        if (!TutoPossible) return;
        misesTuto++;
        if (misesTuto == 1 && !Tutoriel.DejaVu("blackjack.mise"))
        {
            foreach (Ecran e in Regles()) Tuto(e.cle, e.titre, e.texte, e.pictos);
            Tuto("mise", "LA MISE",
                 "<b>▲</b> : pousse un jeton sur la table.   <b>▼</b> : reprends-le.\n<b>B1</b> : valider ta mise.",
                 Picto.Joystick("▲\n\n▼"), Picto.Fleche, Picto.Jetons, T(" "), Picto.Bouton(1));
            Tuto("recap", "REVOIR LES RÈGLES",
                 "Sur cet écran de mise, <b>◄</b> réaffiche les règles.\nQuand tu veux, autant de fois que tu veux.",
                 Picto.Joystick("◄"), Picto.Fleche, C("A"), C("R"), T("?", tutoCyan));
            return;
        }
        // Entre deux mains : la dette (le reste arrive pendant la main)
        if (Tutoriel.DejaVu("blackjack.mise"))
            Tuto("dette", "LA DETTE",
                 "Plus assez de jetons ? Tu peux <b>quand même miser</b>.\nTon solde passe sous zéro : c'est la dette.",
                 Picto.Jetons, Picto.Fleche, T("-25", tutoRouge));
    }

    void TutoPari()
    {
        Tuto("pari", "LE PARI « JE LA CONTRE »",
             "Parie que tu vas <b>contrer</b> la gomme pendant la main.\n<b>◄ ►</b> : le montant (0 = pas de pari), <b>B1</b> : valider.",
             Picto.Joystick("◄   ►"), Picto.Jetons, Picto.Fleche, Picto.Gomme(1f), Picto.Bouton(3));
        Tuto("pari.resultat", "LE PARI : RÉSULTAT",
             $"Tu la contres : pari <b>x{multiplicateurPari}</b>.   Elle efface une carte : perdu.\nElle n'attaque pas : ton pari est rendu.",
             Picto.Bouton(3), Picto.Fleche, T($"x{multiplicateurPari}", tutoViolet), T(" "), Picto.CarteEffacee, Picto.Fleche, T("perdu", tutoRouge));
    }

    // ---------- C. DÉCISIONS ----------

    // Une décision après l'autre : carte / rester / chrono, puis les avantages, puis la provocation.
    // Pendant la main guidée, un conseil adapté à chaque décision.
    void TutoDecision()
    {
        if (!TutoPossible) return;
        bool montre = false;
        if (Tuto("carte", "TIRER UNE CARTE", "<b>B1</b> : tu prends une carte de plus.\nElle s'ajoute à ton total.",
                 Picto.Bouton(1), Picto.Fleche, C("+")))
        {
            Tuto("rester", "RESTER", "<b>B2</b> : tu t'arrêtes là.\nC'est au tour du croupier.",
                 Picto.Bouton(2), Picto.Fleche, C("="));
            Tuto("chrono", "LE CHRONO", "Décide avant la fin du temps.\nTrop lent : <b>tu restes</b> automatiquement.",
                 Picto.Chrono, Picto.Fleche, C("="));
            montre = true;
        }
        else
        {
            if (VoirDispo)
                montre |= Tuto("voir", "VOIR LA CARTE SUIVANTE",
                    $"<b>▲</b> : regarde la prochaine carte avant de décider.\nCoût : {CoutVoirSuivante(misePlacee)} jetons ({Mathf.RoundToInt(coutVoirSuivantePartMise * 100f)} % de ta mise).",
                    Picto.Joystick("▲"), Picto.Fleche, Picto.CarteDos, Picto.Fleche, C("8"));
            if (DoublerDispo)
                montre |= Tuto("doubler", "DOUBLER",
                    "<b>►</b> : ta mise est doublée (<b>x2</b>), et tu reçois <b>UNE seule</b> carte de plus.\nPuis le croupier joue. Seulement sur tes 2 premières cartes.",
                    Picto.Joystick("►"), Picto.Fleche, Picto.Jetons, T("x2", tutoOrange), T("+"), T("1 carte", tutoCyan));
            if (!montre && PeutProvoquer)
                Tuto("provocation", "PROVOQUER LA GOMME",
                     $"<b>B3</b> quand elle n'attaque pas : tu l'énerves.\nContre ensuite son attaque : bonus <b>+{bonusProvocation}</b> !",
                     Picto.Bouton(3), Picto.Fleche, Picto.Gomme(0.6f), Picto.Fleche, T($"+{bonusProvocation}", new Color(1f, 0.62f, 0.85f)));
        }
        if (mainGuidee) ConseilDecision();
    }

    // ---------- B. LA 1re MAIN GUIDÉE ----------

    bool mainGuidee;

    void DebuterMainGuidee() => mainGuidee = TutoPossible && session.PremiereVisite("blackjack.mainGuidee");

    // Après la donne : ce que disent les totaux
    void TutoTotaux()
    {
        if (!mainGuidee) return;
        List<Picto> p = PictosMain(mainJoueur);
        int t = Total(mainJoueur);
        p.Add(T("="));
        p.Add(T(t.ToString(), tutoOr));
        string texte = mainJoueur.Exists(k => k.effacee) ? $"Toi : <b>{t}</b>. La carte effacée (grise) ne compte plus.\nTon total s'affiche à côté de tes cartes."
                     : AsCompte11(mainJoueur) ? $"Toi : <b>{t}</b>. Ton As compte 11 ici.\nTon total s'affiche à côté de tes cartes."
                     : $"Toi : <b>{t}</b>.\nTon total s'affiche à côté de tes cartes.";
        Tutoriel.Revoir("TES CARTES", texte, p.ToArray());

        int v = Total(mainCroupier);   // seulement la carte visible
        List<Picto> pc = PictosMain(mainCroupier);
        pc.Add(T("="));
        pc.Add(T($"{v} + ?", tutoOr));
        Tutoriel.Revoir("LES CARTES DU CROUPIER", $"Croupier : <b>{v} + ?</b>\nSa 2e carte reste cachée jusqu'à son tour.", pc.ToArray());
    }

    // À chaque décision de la main guidée : un conseil simple selon la situation
    void ConseilDecision()
    {
        int t = Total(mainJoueur);
        Carte visible = mainCroupier.Count > 0 ? mainCroupier[0] : null;
        int v = Total(mainCroupier);
        string ligne1;
        if (t <= 11) ligne1 = $"<b>{t}</b> : aucune carte ne peut te faire dépasser 21. <b>Tire</b> (B1) !";
        else if (AsCompte11(mainJoueur) && t <= 17) ligne1 = $"<b>{t}</b> avec un As qui compte 11 : tirer est sans danger, l'As redeviendra 1 si besoin.";
        else if (t <= 16) ligne1 = $"<b>{t}</b> : tu peux tirer, le risque de sauter est <b>moyen</b>.";
        else ligne1 = $"<b>{t}</b> : <b>reste</b> (B2), tu risques de dépasser 21.";
        string ligne2 = visible == null || visible.effacee ? ""
                      : v >= 7 ? $"\n<size=85%>Le croupier montre {v} : il a souvent une <b>bonne main</b>.</size>"
                      : $"\n<size=85%>Le croupier montre {v} : il risque de <b>sauter</b>.</size>";

        List<Picto> p = mainJoueur.Count <= 4 ? PictosMain(mainJoueur) : new List<Picto>();
        p.Add(T("="));
        p.Add(T(t.ToString(), tutoOr));
        p.Add(T("contre"));
        p.Add(T(v.ToString(), tutoRouge));
        Tutoriel.Revoir("CONSEIL", ligne1 + ligne2, p.ToArray());
    }

    // Fin de la main guidée : pourquoi on a gagné ou perdu ; puis la série à la 1re victoire
    void TutoFinDeMain(int gainBrut, bool blackjack, bool saute)
    {
        if (mainGuidee)
        {
            mainGuidee = false;
            int j = Total(mainJoueur), cr = Total(mainCroupier);
            bool bjCroupier = EstBlackjack(mainCroupier);
            string titre, texte;
            Color cj = tutoOr, cc = tutoOr;
            if (saute) { titre = "TU AS SAUTÉ"; texte = $"<b>{j}</b> : tu as dépassé 21.\nPerdu tout de suite, même si le croupier aurait sauté."; cj = tutoRouge; }
            else if (blackjack) { titre = "BLACKJACK !"; texte = "As + une carte à 10, avec tes 2 premières cartes.\nPayé <b>x2,5</b> !"; cj = tutoVert; }
            else if (cr > 21) { titre = "LE CROUPIER A SAUTÉ"; texte = $"Le croupier a <b>{cr}</b> : il a dépassé 21.\n<b>Tu gagnes !</b>"; cj = tutoVert; cc = tutoRouge; }
            else if (bjCroupier && gainBrut < misePlacee) { titre = "BLACKJACK DU CROUPIER"; texte = "Il a fait As + 10 avec ses 2 premières cartes.\nIl bat tous les autres 21."; cc = tutoVert; cj = tutoRouge; }
            else if (j > cr) { titre = "TU GAGNES"; texte = $"<b>{j}</b> contre <b>{cr}</b> : tu es plus proche de 21.\nTa mise est payée <b>x2</b>."; cj = tutoVert; cc = tutoRouge; }
            else if (j == cr) { titre = "ÉGALITÉ"; texte = $"<b>{j}</b> contre <b>{cr}</b> : égalité.\nTa mise t'est <b>rendue</b>."; }
            else { titre = "TU PERDS"; texte = $"<b>{j}</b> contre <b>{cr}</b> : le croupier est plus proche de 21.\nTa mise est perdue."; cj = tutoRouge; cc = tutoVert; }
            Tutoriel.Revoir(titre, texte, T("Toi"), T(j.ToString(), cj), T("contre"), T(cr.ToString(), cc), T("Croupier"));
        }
        if (gainBrut > misePlacee)
            Tuto("serie", "LA SÉRIE",
                 $"Chaque victoire d'affilée augmente le multiplicateur, jusqu'à <b>x{session.multiplicateurMax}</b>.\nIl multiplie ton gain. Une défaite le remet à x1.",
                 T("x1"), Picto.Fleche, T("x2", tutoOrange), Picto.Fleche, T("x3", tutoOrange), Picto.Fleche, T($"x{session.multiplicateurMax}", tutoOrange));
    }

    List<Picto> PictosMain(List<Carte> main)
    {
        List<Picto> l = new List<Picto>();
        foreach (Carte c in main)
            l.Add(c.cachee ? Picto.CarteDos : c.effacee ? Picto.CarteEffacee
                  : Picto.Carte(c.Nom, c.couleur < 2 ? new Color(0.8f, 0.1f, 0.1f) : new Color(0.08f, 0.08f, 0.08f)));
        return l;
    }

    // Un As de la main compte-t-il 11 (main « souple ») ?
    bool AsCompte11(List<Carte> main)
    {
        int brut = 0; bool As = false;
        foreach (Carte c in main) { if (!c.Visible || c.effacee) continue; brut += c.Valeur; As |= c.rang == 1; }
        return As && brut + 10 <= 21;
    }

    // Rappel permanent, discret, en bas à gauche (entraînement)
    void CreerRappelValeurs()
    {
        if (!Entrainement || !entrainement.rappelValeurs || aide == null || aide.canvas == null) return;
        TextMeshProUGUI t = Ui.Texte("Rappel valeur des cartes", aide.canvas.transform, Vector2.zero, new Vector2(380f, 84f),
            "<color=#F2CC4E>A</color> = 1 ou 11\n<color=#F2CC4E>V D R</color> = 10   ·   2 à 10 = chiffre", 28f, new Color(0.85f, 0.85f, 0.85f, 0.8f));
        if (aide.font != null) t.font = aide.font;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = rt.pivot = Vector2.zero;
        rt.anchoredPosition = new Vector2(16f, 74f);   // au-dessus de la ligne d'aide
        t.alignment = TextAlignmentOptions.BottomLeft;
        t.fontStyle = FontStyles.Normal;
    }

    // ---------- C. LA GOMME ----------

    bool tutoColereFait, tutoChauffeFait;   // appelées à chaque image : une seule tentative

    void TutoColere()
    {
        if (tutoColereFait || !TutoPossible) return;
        tutoColereFait = true;
        Tuto("colere", "ELLE S'ÉNERVE", "Regarde son <b>visage</b>.\nPlus elle est en colère, plus elle attaque souvent.",
             Picto.Gomme(0f), Picto.Fleche, Picto.Gomme(0.5f), Picto.Fleche, Picto.Gomme(1f));
    }

    void TutoAttaque(bool explosion)
    {
        if (!TutoPossible) return;
        TutoColere();
        Tuto("attaque", "ELLE ATTAQUE !", "Elle <b>tremble</b> et <b>rougit</b>...\npuis elle efface la carte qui te fait le plus de mal.",
             Picto.Gomme(0.3f), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, Picto.CarteEffacee);
        Tuto("pichenette", "CONTRE-LA : B3", "Appuie sur <b>B3</b> quand elle est bien rouge.\n<b>Trop tôt = raté</b> : attends la 2e moitié de l'alerte !",
             Picto.Gomme(1f), Picto.Fleche, Picto.Bouton(3), Picto.Fleche, T("PAF !", tutoCyan));
        if (explosion)
            Tuto("explosion", "ELLE EXPLOSE !", "Au maximum de sa colère, elle explose et attaque.\nMême réponse : <b>B3</b> au bon moment.",
                 Picto.Gomme(1f), T("!!!", tutoRouge), Picto.Fleche, Picto.Bouton(3));
    }

    void TutoEffacee() =>
        Tuto("effacee", "CARTE EFFACÉE", "La carte effacée <b>ne compte plus</b> : ton total baisse.\n<size=85%>Elle reste sur la table, grise, pour que tu voies ce qui s'est passé.</size>",
             C("10"), C("7"), T("17"), Picto.Fleche, C("10"), Picto.CarteEffacee, T("="), T("10", tutoRouge));

    // ---------- C. CARTES SPÉCIALES, CHAUFFE ----------

    void TutoSpeciale(Speciale sp)
    {
        switch (sp)
        {
            case Speciale.Doree:
                Tuto("doree", "CARTE DORÉE", "Une carte dorée dans ta main :\nsi tu gagnes, ton gain est <b>doublé</b>.",
                     Picto.CarteSpeciale(couleurDoree, "A"), Picto.Fleche, T($"x{multiplicateurDoree}", couleurDoree));
                break;
            case Speciale.Gomme:
                Tuto("cartegomme", "CARTE GOMME", "Elle appelle la gomme :\nelle <b>attaque tout de suite</b>. Prépare B3 !",
                     Picto.CarteSpeciale(couleurCarteGomme, "!"), Picto.Fleche, Picto.Gomme(1f), Picto.Fleche, Picto.Bouton(3));
                break;
            case Speciale.Miroir:
                Tuto("miroir", "CARTE MIROIR", "Elle <b>échange</b> une de tes cartes\navec une carte visible du croupier.",
                     C("5"), T("◄►", couleurMiroir), C("R"), T(" "), Picto.CarteSpeciale(couleurMiroir, "M"));
                break;
        }
    }

    void TutoChauffe()
    {
        if (tutoChauffeFait || !TutoPossible) return;
        tutoChauffeFait = true;
        Tuto("chauffe", "LA TABLE CHAUFFE", "Chaque main jouée ici fait chauffer la table.\nPlus elle est chaude, plus la gomme attaque.",
             Picto.Chauffe, Picto.Fleche, Picto.Gomme(0.7f));
        Tuto("chauffe.temps", "MOINS DE TEMPS", "En vraie partie, une table chaude te laisse aussi <b>moins de temps</b>.\nVa jouer ailleurs : elle refroidit.",
             Picto.Chauffe, Picto.Fleche, Picto.Chrono);
    }
}
