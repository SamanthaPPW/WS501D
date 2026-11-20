using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Blackjack : le joueur décide vite, la gomme brouille (et parfois aide).
// 3 boutons + joystick (lu avec Manette : un cran par poussée).
//   INTRO    : la gomme se présente (1re visite de la partie). B1 = passer.
//   MISE     : Haut/Bas = pousser / reprendre un jeton de mise, Droite/Gauche = pari "la gomme attaque",
//              B1 = distribuer, B2 = quitter.
//   JOUEUR   : B1 = carte, B2 = rester, B3 = provoquer la gomme (hors attaque ; pendant une alerte,
//              B3 = pichenette, lue par la Gomme).
//              Avantages payants : Haut = voir la carte suivante, Bas = aide de la gomme (1 fois par main),
//              Droite = doubler (sur les 2 premières cartes).
//              Chrono de décision (démarre quand les cartes sont posées) : temps écoulé = on reste.
//   CROUPIER : tire jusqu'à 17.
//   RÉSULTAT : B1 = rejouer.
// Dette : on peut toujours miser, le solde peut devenir négatif. Seul le chrono de partie arrête le jeu.
// Colère (HumeurGomme) : elle monte avec le temps et les cartes, explose au dernier palier.
// Gains : victoire x2, blackjack x2.5, égalité remboursée (mise comprise), multiplicateur de série appliqué,
//         x2 de plus si une carte dorée est dans la main du joueur.
public class Blackjack : MonoBehaviour
{
    enum Etat { Intro, Mise, Distribution, Joueur, Croupier, Resultat }
    public enum Speciale { Aucune, Doree, Gomme, Miroir }

    [Header("Références 3D (remplies par Tools > Construire la scène Blackjack)")]
    public Transform ancreJoueur;       // les cartes du joueur s'alignent à partir d'ici
    public Transform ancreCroupier;
    public Transform paquetVisuel;      // les cartes partent d'ici
    public TMP_Text totalJoueur;
    public TMP_Text totalCroupier;
    public Gomme gomme;                 // le personnage en haut à droite (enfant de la caméra)
    public HumeurGomme humeur;          // sa colère (sur le même objet)
    public PileJetons pileMise;         // devant le joueur
    public PileJetons pileSolde;        // à gauche, plus grosse
    public PileJetons pilePari;         // pari annexe "la gomme attaque"
    public TMP_Text textePari;          // libellé de la zone de pari
    public Transform rackCroupier;      // d'où viennent / où partent les jetons de la maison
    public Transform cameraJeu;         // pour le tremblement (Camera.main si vide)

    [Header("Références interface : barre du haut")]
    public TMP_Text texteChronoPartie;
    public TMP_Text texteSolde;
    public TMP_Text texteMultiplicateur;
    public Image jaugeChauffe;          // largeur = chauffe (échelle X)
    public TMP_Text texteChauffe;       // "TABLE CHAUDE : ..." (change selon le niveau)
    public TMP_Text texteEffet;         // effet de la roue en cours

    [Header("Références interface : table")]
    public TMP_Text info;               // message de phase, au centre
    public TMP_Text aide;               // ligne d'aide, en bas
    public GameObject blocChrono;
    public TMP_Text texteChrono;
    public RectTransform barreChrono;   // largeur = temps restant (échelle X)
    public TMP_Text texteGain;          // grand texte qui grossit
    public Image flash;                 // flash plein écran
    public TMP_Text avantageSuivante;   // panneau AVANTAGES, une ligne par avantage
    public TMP_Text avantageAide;
    public TMP_Text avantageDoubler;

    [Header("Entrées (3 boutons + joystick ; B3 pichenette = champ de la Gomme)")]
    public string boutonCarte = "P1_B1";
    public string boutonRester = "P1_B2";
    public string boutonProvoquer = "P1_B3";   // même bouton que la pichenette (lue par la Gomme pendant une alerte)
    public string axeHorizontal = "P1_Horizontal";
    public string axeVertical = "P1_Vertical";
    [Range(0.1f, 0.9f)] public float zoneMorteJoystick = 0.5f;

    [Header("Intro (1re visite de la partie)")]
    public string[] phrasesIntro =
    {
        "Tiens... un nouveau joueur.",
        "On joue ? Je m'occupe de toi...",
        "Moi, j'efface ce que je veux.",
    };
    public float dureePhraseIntro = 2.5f;
    public string butDuJeu = "BUT : battre le croupier sans dépasser 21";
    public float dureeBut = 2.5f;

    [Header("La gomme se moque (phrases courtes, au hasard)")]
    [Range(0f, 1f)] public float chanceMoquerie = 0.4f;   // chance qu'elle commente une fin de main / la dette
    public string[] phrasesPerdu =
    {
        "Nul !", "T'as cru gagner ?", "Va jouer aux petits chevaux.", "Merci pour les jetons !",
        "Prévisible.", "Même le croupier a pitié.",
    };
    public string[] phrasesSaute = { "SAUTÉ ! Compte jusqu'à 21 !", "Plus de 21 ? Calculette ?", "Boum ! Tout seul !" };
    public string[] phrasesGagne = { "Pff. Coup de chance.", "Ça compte pas.", "Je boude.", "Ça va pas durer." };
    public string[] phrasesDette = { "Tu me dois des jetons.", "Dans le rouge... j'adore.", "Je note tout, tu sais." };
    public string[] phrasesProvoquee = { "Hé ! Tu me cherches ?", "Recommence pour voir.", "Tu vas le regretter." };
    public float intervalleRappelDette = 18f;   // secondes entre deux rappels (±30 %)
    public float dureePhraseMoquerie = 2.5f;

    [Header("Chauffe : libellés par niveau (seuils en crans de chaleur)")]
    public float seuilTiede = 2.5f, seuilChaude = 5f, seuilBrulante = 7.5f;
    public string libelleFroide = "TABLE FROIDE : tout est normal";
    public string libelleTiede = "TABLE TIÈDE : la gomme commence à s'échauffer";
    public string libelleChaude = "TABLE CHAUDE : la gomme attaque plus souvent et tu as moins de temps";
    public string libelleBrulante = "TABLE BRÛLANTE : attaques fréquentes, temps de décision minimum !";

    [Header("Rythme")]
    public float delaiEntreCartes = 0.4f;
    public float delaiCroupier = 0.9f;
    public float dureeMessageSpeciale = 1f;

    [Header("Mise en poussant les jetons (phase de mise)")]
    public int valeurJeton = 5;          // un cran de joystick = un jeton
    public int miseMax = 50;
    public int miseDepart = 10;          // mise proposée à l'arrivée d'un nouveau joueur

    [Header("Pari annexe : la gomme va attaquer pendant la main")]
    public int pariMax = 25;
    public int multiplicateurPari = 3;   // le pari rapporte x3 (mise du pari comprise) si elle attaque, même contrée
    public Color couleurPari = new Color(0.62f, 0.25f, 0.85f);

    [Header("Provoquer la gomme (B3 pendant ton tour, hors attaque)")]
    public bool uneProvocationParMain = true;
    public float delaiProvocation = 4f;  // en plus de la limite par main
    public int bonusProvocation = 10;    // si tu contres une attaque après l'avoir provoquée (1 fois par main)

    [Header("Le tic du croupier (carte cachée forte : 10, figure ou As)")]
    public bool ticActif = true;
    [Range(0f, 1f)] public float intensiteTic = 0.5f;
    public float intervalleTicMin = 2.5f, intervalleTicMax = 5f;

    [Header("Équilibrage")]
    [Range(0f, 1f)] public float chanceGommeBase = 0.25f;  // par carte tirée, + jusqu'à 0.3 selon la mise
    public bool retourAuCasinoApresTour = false;

    [Header("Chrono de décision")]
    public float tempsDecisionBase = 3f;
    public float tempsDecisionMin = 1.5f;
    public float reductionParCranChaleur = 0.15f;   // secondes perdues par cran de chauffe (10 crans = -1.5 s)

    [Header("Avantages payants")]
    public int coutVoirSuivante = 3;                 // joystick haut
    public float dureeVoirSuivante = 1.5f;
    public int coutAideGomme = 5;                    // joystick bas : révèle la carte cachée, 1 fois par main
    public Color couleurFlashAchat = new Color(1f, 0.85f, 0.4f, 0.25f);

    [Header("La gomme dans les deux sens")]
    [Range(0f, 1f)] public float chanceEffacerCroupier = 0.3f;  // au lieu d'une carte du joueur

    [Header("Explosion (dernier palier de colère)")]
    public float multiplicateurTremblementExplosion = 2.5f;
    public int miettesExplosion = 30;
    public Color couleurFlashExplosion = new Color(1f, 0.1f, 0.1f, 0.55f);

    [Header("Cartes spéciales (chance par carte du paquet)")]
    [Range(0f, 0.3f)] public float chanceDoree = 0.04f;
    [Range(0f, 0.3f)] public float chanceCarteGomme = 0.04f;
    [Range(0f, 0.3f)] public float chanceMiroir = 0.03f;
    public int multiplicateurDoree = 2;

    [Header("Cartes (aspect)")]
    public Vector3 tailleCarte = new Vector3(1f, 1.4f, 0.04f);
    public float ecartCartes = 1.05f;
    public float dureeGlisse = 0.25f;
    public float dureeRetournement = 0.2f;
    public string[] symboles = { "♥", "♦", "♣", "♠" };   // si un carré s'affiche, remplacer par C/K/T/P
    public Color couleurFace = new Color(0.96f, 0.93f, 0.84f);
    public Color couleurDos = new Color(0.50f, 0.06f, 0.10f);
    public Color couleurEffacee = new Color(0.78f, 0.76f, 0.72f);
    public Color couleurDoree = new Color(1f, 0.80f, 0.25f);
    public Color couleurCarteGomme = new Color(1f, 0.62f, 0.76f);
    public Color couleurMiroir = new Color(0.62f, 0.86f, 1f);

    [Header("Juice")]
    public float dureeTremblement = 0.3f;
    public float forceTremblement = 0.12f;
    public Color couleurEclair = new Color(1f, 0.35f, 0.65f);
    public Color couleurEclairAide = new Color(0.4f, 1f, 0.55f);
    public Color couleurEclairMiroir = new Color(0.5f, 0.85f, 1f);
    public Color couleurFlash = new Color(1f, 0.82f, 0.3f, 0.65f);
    public Color couleurJetonsMaison = new Color(0.95f, 0.80f, 0.30f);

    class Carte
    {
        public int rang;                // 1 = As, 11 = Valet, 12 = Dame, 13 = Roi
        public int couleur;             // 0 cœur, 1 carreau (rouges), 2 trèfle, 3 pique (noires)
        public Speciale speciale;
        public bool cachee;             // face cachée (2e carte du croupier)
        public bool revelee;            // cachée mais montrée par l'aide de la gomme
        public bool effacee;            // effacée par la gomme : compte toujours, s'affiche "?"
        public bool montree;            // l'animation a atteint la face (avant : on voit le dos)
        public GameObject go;
        public Renderer rend;
        public TextMeshPro texte;
        public Renderer cadre;          // liseré coloré des cartes spéciales
        public int Valeur => rang > 10 ? 10 : rang;
        public string Nom => rang == 1 ? "A" : rang == 11 ? "V" : rang == 12 ? "D" : rang == 13 ? "R" : rang.ToString();
        public bool Visible => !cachee || revelee;
    }

    const string NomMachine = "Blackjack";

    Etat etat = Etat.Mise;
    int miseChoisie, pariChoisi, misePlacee, miseSurTable, pariSurTable;
    bool aDouble, aideUtilisee, occupe, apercuEnCours, introPassee, reexplosionALaCarte;
    bool provoqueeCetteMain, bonusProvocationDonne, attaqueCetteMain;
    float prochaineProvocation, bloqueAttaqueJusqua, prochainTic;
    // Mise et pari retenus d'une visite à l'autre, pour le même joueur (GameSession)
    static int memoMise = -1, memoPari;
    static GameSession memoSession;
    float chronoRestant, chronoTotal;
    List<Carte> paquet = new List<Carte>();
    List<Carte> mainJoueur = new List<Carte>(), mainCroupier = new List<Carte>();
    List<GameObject> objetsCartes = new List<GameObject>();
    Manette manette;
    GameSession session;
    Vector3 positionCamera;
    Material materielEclair;
    Coroutine routineGain, routineFlash;
    float prochainRappelDette;
    int cranChauffeVu = -1;

    bool GommeOccupee => gomme != null && gomme.Occupee;
    bool EnMain => etat == Etat.Distribution || etat == Etat.Joueur || etat == Etat.Croupier;

    void Start()
    {
        session = GameSession.Get();
        session.masquerHUD = true;      // la barre du haut est dessinée ici
        manette = new Manette(axeHorizontal, axeVertical, zoneMorteJoystick);
        if (memoSession != session) { memoSession = session; memoMise = miseDepart; memoPari = 0; }
        miseChoisie = Mathf.Clamp(memoMise, 0, miseMax);
        pariChoisi = Mathf.Clamp(memoPari, 0, pariMax);
        if (pileMise != null) pileMise.unite = valeurJeton;   // 1 jeton dessiné = 1 jeton poussé
        if (pilePari != null) pilePari.unite = valeurJeton;
        if (cameraJeu == null && Camera.main != null) cameraJeu = Camera.main.transform;
        if (cameraJeu != null) positionCamera = cameraJeu.position;
        if (humeur == null && gomme != null) humeur = gomme.GetComponent<HumeurGomme>();
        materielEclair = new Material(Shader.Find("Sprites/Default"));
        if (texteGain != null) texteGain.gameObject.SetActive(false);
        if (flash != null) flash.color = Transparent(couleurFlash);
        if (blocChrono != null) blocChrono.SetActive(false);
        AfficherTotaux();

        if (session.PremiereVisite(NomMachine)) StartCoroutine(Intro());
        else EntrerMise();
    }

    void OnDestroy()
    {
        if (GameSession.Instance != null) GameSession.Instance.masquerHUD = false;
    }

    void Update()
    {
        MettreAJourBarreHaut();
        if (!session.EnCours) return;

        Vector2Int pas = manette.Pas();   // lu à chaque frame pour suivre le relâchement du joystick
        switch (etat)
        {
            case Etat.Intro: if (Input.GetButtonDown(boutonCarte)) introPassee = true; break;
            case Etat.Mise: UpdateMise(pas); break;
            case Etat.Joueur: UpdateJoueur(pas); break;
            case Etat.Resultat: if (Input.GetButtonDown(boutonCarte)) Rejouer(); break;
        }
        if (etat != Etat.Joueur && blocChrono != null && blocChrono.activeSelf) blocChrono.SetActive(false);

        // Colère : elle monte pendant la main ; au dernier palier, elle explose dès qu'elle peut
        if (humeur != null)
        {
            humeur.Accumuler(EnMain);
            bool peutExploser = (etat == Etat.Joueur && !occupe) || etat == Etat.Croupier;
            if (humeur.Furieuse && !reexplosionALaCarte && peutExploser && !GommeOccupee && mainJoueur.Count > 0
                && Time.time >= bloqueAttaqueJusqua)
                LancerAttaque(null, true);
        }
        if (EnMain && GommeOccupee) attaqueCetteMain = true;   // pour le pari (contrée ou non)
        MettreAJourTic();

        RappelDette();
        MettreAJourPiles();
        MettreAJourAvantages();
        string ligne = LigneAide();
        if (aide != null && aide.text != ligne) aide.text = ligne;
    }

    // ---------- INTRO ----------

    IEnumerator Intro()
    {
        etat = Etat.Intro;
        info.text = "";
        foreach (string p in phrasesIntro)
        {
            if (gomme != null) gomme.Parler(p, dureePhraseIntro, true);
            for (float t = 0f; t < dureePhraseIntro && !introPassee; t += Time.deltaTime) yield return null;
            if (introPassee) break;
        }
        if (!introPassee)
        {
            info.text = $"<color=#F2CC4E>{butDuJeu}</color>";
            for (float t = 0f; t < dureeBut && !introPassee; t += Time.deltaTime) yield return null;
        }
        if (gomme != null && introPassee) gomme.Parler("", 0.05f, true);   // on coupe la bulle
        EntrerMise();
    }

    // ---------- MISE ----------

    void EntrerMise()
    {
        etat = Etat.Mise;
        miseSurTable = pariSurTable = 0;
        info.text = "Pousse tes jetons sur la table";
    }

    void UpdateMise(Vector2Int pas)
    {
        // Haut / bas : un jeton glisse du solde vers la mise (ou revient)
        if (pas.y > 0 && miseChoisie + valeurJeton <= miseMax) { miseChoisie += valeurJeton; JetonVole(SommetSolde, SommetMise, CouleurSolde); }
        else if (pas.y < 0 && miseChoisie > 0) { JetonVole(SommetMise, SommetSolde, pileMise != null ? pileMise.CouleurHaut : Color.white); miseChoisie -= valeurJeton; }
        // Droite / gauche : pari annexe sur la gomme
        else if (pas.x > 0 && pariChoisi + valeurJeton <= pariMax) { pariChoisi += valeurJeton; JetonVole(SommetSolde, SommetPari, couleurPari); }
        else if (pas.x < 0 && pariChoisi > 0) { JetonVole(SommetPari, SommetSolde, couleurPari); pariChoisi -= valeurJeton; }
        miseChoisie = Mathf.Max(0, miseChoisie);
        pariChoisi = Mathf.Max(0, pariChoisi);
        memoMise = miseChoisie;
        memoPari = pariChoisi;

        if (Input.GetButtonDown(boutonRester)) { Retour(); return; }
        if (Input.GetButtonDown(boutonCarte))
        {
            if (miseChoisie <= 0) { info.text = "<color=#FF8800>Pousse au moins un jeton (joystick haut)</color>"; return; }
            // Dette autorisée : on mise même sans les jetons
            if (!session.MiserADette(miseChoisie)) return;
            if (pariChoisi > 0) session.PayerADette(pariChoisi);
            misePlacee = miseSurTable = miseChoisie;
            pariSurTable = pariChoisi;
            aDouble = aideUtilisee = provoqueeCetteMain = bonusProvocationDonne = attaqueCetteMain = false;
            prochainTic = Time.time + Random.Range(intervalleTicMin, intervalleTicMax);
            session.Chauffer(NomMachine);
            StartCoroutine(Distribuer());
        }
    }

    IEnumerator Distribuer()
    {
        etat = Etat.Distribution;
        info.text = session.Jetons < 0 ? "Distribution... <color=#FF6060>(à crédit)</color>" : "Distribution...";
        NouveauPaquet();
        // Une carte à la fois, avec une pause entre chaque
        Tirer(mainJoueur, ancreJoueur, false); yield return new WaitForSeconds(delaiEntreCartes);
        Tirer(mainCroupier, ancreCroupier, false); yield return new WaitForSeconds(delaiEntreCartes);
        Tirer(mainJoueur, ancreJoueur, false); yield return new WaitForSeconds(delaiEntreCartes);
        Tirer(mainCroupier, ancreCroupier, true);
        yield return new WaitForSeconds(dureeGlisse + dureeRetournement);
        AfficherTotaux();

        // Spéciales de la donne (seulement côté joueur : celles du croupier sont retirées à la donne)
        foreach (Carte c in new List<Carte>(mainJoueur)) yield return ResoudreSpeciale(c);
        while (GommeOccupee) yield return null;

        if (Total(mainJoueur) == 21) { StartCoroutine(TourCroupier()); yield break; } // blackjack d'entrée
        DebutDecision();
    }

    // ---------- JOUEUR ----------

    float TempsDecision() =>
        Mathf.Max(tempsDecisionMin, tempsDecisionBase - reductionParCranChaleur * session.Chaleur(NomMachine));

    // Le chrono ne démarre qu'ici : toutes les cartes sont posées
    void DebutDecision()
    {
        etat = Etat.Joueur;
        chronoTotal = chronoRestant = TempsDecision();
        info.text = "<color=#7CFF9A>À toi de jouer !</color>";
    }

    void UpdateJoueur(Vector2Int pas)
    {
        bool pause = occupe || GommeOccupee;    // chrono figé pendant une attaque (et les animations de spéciales)
        AfficherChrono(pause);
        if (pause) return;                      // pendant une attaque, seule la pichenette (B3) compte

        chronoRestant -= Time.deltaTime;
        if (chronoRestant <= 0f)
        {
            info.text = "<color=#FF8800>Trop lent ! Tu restes.</color>";
            StartCoroutine(TourCroupier());
            return;
        }

        if (Input.GetButtonDown(boutonCarte)) StartCoroutine(TirerJoueur(false));
        else if (Input.GetButtonDown(boutonRester)) StartCoroutine(TourCroupier());
        else if (Input.GetButtonDown(boutonProvoquer)) Provoquer();
        else if (pas.y > 0) VoirSuivante();
        else if (pas.y < 0) AideGomme();
        else if (pas.x > 0) Doubler();
    }

    void AfficherChrono(bool pause)
    {
        if (blocChrono == null) return;
        if (!blocChrono.activeSelf) blocChrono.SetActive(true);
        float k = Mathf.Clamp01(chronoRestant / Mathf.Max(0.01f, chronoTotal));
        if (barreChrono != null) barreChrono.localScale = new Vector3(k, 1f, 1f);
        if (texteChrono != null)
        {
            texteChrono.text = pause ? "<color=#AAAAAA>PAUSE</color>" : $"{Mathf.Max(0f, chronoRestant):0.0} s";
            texteChrono.color = !pause && chronoRestant < 1f ? new Color(1f, 0.3f, 0.3f) : Color.white;
        }
    }

    IEnumerator TirerJoueur(bool apresDouble)
    {
        occupe = true;
        info.text = "";
        Carte c = Tirer(mainJoueur, ancreJoueur, false);
        yield return new WaitForSeconds(dureeGlisse + dureeRetournement);   // on laisse voir la carte
        AfficherTotaux();
        yield return ResoudreSpeciale(c);
        if (c.speciale != Speciale.Gomme) ReactionGommeCarte(c);
        while (GommeOccupee) yield return null;
        occupe = false;

        int t = Total(mainJoueur);
        if (t > 21) { StartCoroutine(Fin(0, "SAUTÉ ! (" + t + ")", false, true)); yield break; }
        if (t == 21 || apresDouble) { StartCoroutine(TourCroupier()); yield break; }
        DebutDecision();
    }

    // ---------- AVANTAGES PAYANTS ----------

    bool VoirDispo => etat == Etat.Joueur && !occupe && !GommeOccupee && !apercuEnCours && paquet.Count > 0;
    bool AideDispo => etat == Etat.Joueur && !occupe && !GommeOccupee && !aideUtilisee && gomme != null
                      && session.TailleGomme > 0f && mainCroupier.Exists(k => k.cachee && !k.revelee);
    bool DoublerDispo => etat == Etat.Joueur && !occupe && !GommeOccupee && mainJoueur.Count == 2 && !aDouble;

    void VoirSuivante()
    {
        if (!VoirDispo) return;
        Acheter(avantageSuivante, coutVoirSuivante);
        StartCoroutine(Apercu(paquet[paquet.Count - 1]));
        chronoTotal = chronoRestant = TempsDecision();   // le temps de digérer l'info
    }

    void AideGomme()
    {
        if (!AideDispo) return;
        if (!session.GommePresente()) { info.text = "La gomme n'est pas là..."; return; }
        Carte cachee = mainCroupier.Find(k => k.cachee && !k.revelee);
        aideUtilisee = true;
        Acheter(avantageAide, coutAideGomme);
        cachee.revelee = true;
        StartCoroutine(Eclair(gomme.transform.position, cachee.go.transform.position, couleurEclairAide));
        StartCoroutine(Retourner(cachee));
        gomme.Parler("Psst... regarde ça.", 2f, true);
        AfficherTotaux();
        chronoTotal = chronoRestant = TempsDecision();
    }

    void Doubler()
    {
        if (!DoublerDispo) return;
        int cout = misePlacee;
        Acheter(avantageDoubler, 0);     // effet visuel seulement : les jetons vont sur la mise, pas au croupier
        session.PayerADette(cout);       // peut endetter
        JetonsVolent(SommetSolde, SommetMise, cout, CouleurSolde);
        misePlacee *= 2;
        miseSurTable = misePlacee;
        aDouble = true;
        info.text = "<color=#FF8800>DOUBLÉ !</color> Une seule carte.";
        StartCoroutine(TirerJoueur(true));
    }

    // Paie (dette permise), fait partir les jetons vers le croupier, fait pulser la ligne, petit flash
    void Acheter(TMP_Text ligne, int cout)
    {
        if (cout > 0)
        {
            session.PayerADette(cout);
            JetonsVolent(SommetSolde, SommetRack, cout, CouleurSolde);
        }
        if (ligne != null) StartCoroutine(Pulsation(ligne));
        LancerFlash(couleurFlashAchat);
    }

    void MettreAJourAvantages()
    {
        Ligne(avantageSuivante, $"▲ Carte suivante <color=#F2CC4E>({coutVoirSuivante})</color>", VoirDispo);
        Ligne(avantageAide, $"▼ Aide gomme <color=#F2CC4E>({coutAideGomme})</color>", AideDispo);
        int prixDouble = etat == Etat.Mise ? miseChoisie : misePlacee;
        Ligne(avantageDoubler, $"► Doubler <color=#F2CC4E>(+{prixDouble})</color>", DoublerDispo);
    }

    // Allumé : texte blanc, flèche cyan, prix doré. Indisponible : tout en gris moyen, lisible.
    static void Ligne(TMP_Text t, string texte, bool dispo)
    {
        if (t == null) return;
        string s = dispo ? "<color=#5FE3FF>" + texte.Substring(0, 1) + "</color>" + texte.Substring(1)
                         : "<color=#8C8C8C>" + StripCouleurs(texte) + "</color>";
        if (t.text != s) t.text = s;
        Color c = dispo ? Color.white : new Color(0.55f, 0.55f, 0.55f);
        if (t.color != c) t.color = c;
    }

    static string StripCouleurs(string s) => s.Replace("<color=#F2CC4E>", "").Replace("</color>", "");

    // La jauge de chauffe flambe : elle grossit, passe à l'orange, et des flammes montent
    IEnumerator EffetChauffe()
    {
        RectTransform fond = jaugeChauffe.rectTransform.parent as RectTransform;
        List<RectTransform> flammes = new List<RectTransform>();
        for (int i = 0; i < 10; i++)
        {
            GameObject g = new GameObject("Flamme", typeof(RectTransform));
            RectTransform rt = g.GetComponent<RectTransform>();
            rt.SetParent(fond, false);
            rt.anchorMin = rt.anchorMax = new Vector2(Random.Range(0.05f, 0.95f), 0.5f);
            rt.sizeDelta = new Vector2(Random.Range(10f, 18f), Random.Range(14f, 24f));
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            Image im = g.AddComponent<Image>();
            im.color = Random.value < 0.5f ? new Color(1f, 0.55f, 0.1f) : new Color(1f, 0.85f, 0.2f);
            im.raycastTarget = false;
            flammes.Add(rt);
        }
        Sons.Jouer(Son.Alerte);
        float d = 0.7f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            float k = t / d;
            if (fond != null) fond.localScale = new Vector3(1f, 1f + 0.5f * Mathf.Sin(k * Mathf.PI), 1f);
            foreach (RectTransform f in flammes)
            {
                f.anchoredPosition += new Vector2(0f, 90f * Time.deltaTime);
                f.localScale = Vector3.one * (1f - k);
            }
            yield return null;
        }
        if (fond != null) fond.localScale = Vector3.one;
        foreach (RectTransform f in flammes) Destroy(f.gameObject);
    }

    // ---------- GOMME ----------

    // Après une carte tirée par le joueur : explosion si elle est furieuse, sinon attaque au hasard,
    // sinon elle s'énerve un peu plus
    void ReactionGommeCarte(Carte c)
    {
        if (humeur != null && humeur.Furieuse) { LancerAttaque(c, true); return; }
        float chance = chanceGommeBase + 0.3f * Mathf.Clamp01(misePlacee / (float)Mathf.Max(1, miseMax)) + 0.07f * session.Chaleur(NomMachine)
                       + session.BonusChanceGomme + (humeur != null ? humeur.BonusChance : 0f);
        if (Random.value < chance) LancerAttaque(c, false);
        else if (humeur != null) humeur.CarteTiree();
    }

    void LancerAttaque(Carte cibleJoueur, bool explosion)
    {
        if (gomme == null || gomme.Occupee) return;
        reexplosionALaCarte = false;
        string annonce = explosion && humeur != null ? humeur.PhraseFurieuse : null;
        float facteur = explosion && humeur != null ? humeur.facteurAlerteExplosion : 1f;
        gomme.Attaquer(
            () => { Effacer(cibleJoueur, explosion); if (humeur != null) humeur.Calmer(); },
            () =>
            {
                if (humeur != null) humeur.Monter();         // une pichenette l'énerve
                if (explosion) reexplosionALaCarte = true;   // furieuse : elle réexplosera à la carte suivante
                if (provoqueeCetteMain && !bonusProvocationDonne && bonusProvocation > 0)
                {
                    bonusProvocationDonne = true;
                    session.Encaisser(bonusProvocation);
                    JetonsVolent(SommetRack, SommetSolde, bonusProvocation, couleurJetonsMaison);
                    MontrerGain($"+{bonusProvocation}", new Color(1f, 0.62f, 0.85f));
                    info.text = $"<color=#FF9EC2><b>PROVOCATION RÉUSSIE !</b> +{bonusProvocation}</color>";
                }
            },
            annonce, facteur);
    }

    // Appelé au moment où elle frappe : une carte du joueur, ou parfois une du croupier
    void Effacer(Carte cibleJoueur, bool explosion)
    {
        Carte cible = null;
        List<Carte> croupier = mainCroupier.FindAll(k => k.Visible && !k.effacee);
        if (croupier.Count > 0 && Random.value < chanceEffacerCroupier)
            cible = croupier[Random.Range(0, croupier.Count)];
        else if (cibleJoueur != null && mainJoueur.Contains(cibleJoueur) && !cibleJoueur.effacee)
            cible = cibleJoueur;
        else
        {
            List<Carte> joueur = mainJoueur.FindAll(k => !k.effacee);
            if (joueur.Count > 0) cible = joueur[Random.Range(0, joueur.Count)];
        }

        if (explosion)
        {
            // Effet plus gros : tremblement fort, flash rouge, "gros son" (3 sons superposés)
            StartCoroutine(Tremblement(multiplicateurTremblementExplosion, 1.6f));
            LancerFlash(couleurFlashExplosion);
            Sons.Jouer(Son.Perte);
            Sons.Jouer(Son.Alerte);
            info.text = "<color=#FF3030><b>ELLE EXPLOSE !</b></color>";
        }
        if (cible == null || cible.go == null) return;

        cible.effacee = true;
        Vector3 pos = cible.go.transform.position;
        StartCoroutine(Eclair(gomme.transform.position, pos, couleurEclair));
        StartCoroutine(Miettes(pos, gomme.couleurNormale, explosion ? miettesExplosion : 10));
        StartCoroutine(Coup(cible));
        if (!explosion) StartCoroutine(Tremblement(1f, 1f));
        AfficherCarte(cible);
        AfficherTotaux();
    }

    // ---------- CARTES SPÉCIALES ----------

    IEnumerator ResoudreSpeciale(Carte c)
    {
        switch (c.speciale)
        {
            case Speciale.Doree:
                if (!mainJoueur.Contains(c)) break;
                info.text = $"<color=#F2CC4E>CARTE DORÉE : gain x{multiplicateurDoree} si tu gagnes !</color>";
                yield return new WaitForSeconds(dureeMessageSpeciale);
                break;
            case Speciale.Gomme:
                info.text = "<color=#FF9EC2>CARTE GOMME !</color>";
                LancerAttaque(mainJoueur.Contains(c) ? c : null, false);
                while (GommeOccupee) yield return null;
                break;
            case Speciale.Miroir:
                yield return Miroir(c);
                break;
        }
    }

    // Échange une carte du joueur avec une carte visible du croupier
    IEnumerator Miroir(Carte miroir)
    {
        List<Carte> js = mainJoueur.FindAll(k => k != miroir);
        List<Carte> cs = mainCroupier.FindAll(k => k != miroir && k.Visible);
        if (js.Count == 0 || cs.Count == 0) yield break;

        info.text = "<color=#9FDBFF>MIROIR !</color> Une carte change de camp...";
        Carte a = js[Random.Range(0, js.Count)], b = cs[Random.Range(0, cs.Count)];
        StartCoroutine(Eclair(a.go.transform.position, b.go.transform.position, couleurEclairMiroir));
        (a.rang, b.rang) = (b.rang, a.rang);
        (a.couleur, b.couleur) = (b.couleur, a.couleur);
        (a.effacee, b.effacee) = (b.effacee, a.effacee);
        (a.speciale, b.speciale) = (b.speciale, a.speciale);
        StartCoroutine(Retourner(a));
        yield return Retourner(b);
        AfficherTotaux();
        yield return new WaitForSeconds(dureeMessageSpeciale);
    }

    // ---------- CROUPIER ----------

    IEnumerator TourCroupier()
    {
        etat = Etat.Croupier;
        while (GommeOccupee || occupe) yield return null;
        if (!info.text.Contains("Trop lent")) info.text = "Le croupier joue...";

        Carte cachee = mainCroupier[1];
        bool dejaVue = cachee.revelee;
        cachee.cachee = false;
        cachee.revelee = false;
        if (dejaVue) AfficherCarte(cachee); else yield return Retourner(cachee);
        AfficherTotaux();
        yield return new WaitForSeconds(delaiCroupier);
        info.text = "Le croupier joue...";

        bool bjJoueur = Total(mainJoueur) == 21 && mainJoueur.Count == 2;
        while (true)
        {
            while (GommeOccupee) yield return null;
            if (Total(mainCroupier) >= 17 || bjJoueur || Total(mainJoueur) > 21) break;
            Carte c = Tirer(mainCroupier, ancreCroupier, false);
            yield return new WaitForSeconds(dureeGlisse + dureeRetournement);
            AfficherTotaux();
            yield return ResoudreSpeciale(c);      // carte gomme / miroir valent aussi côté croupier
            if (humeur != null && humeur.Furieuse && !GommeOccupee) LancerAttaque(null, true);
            else if (humeur != null) humeur.CarteTiree();
            while (GommeOccupee) yield return null;
            yield return new WaitForSeconds(delaiCroupier);
        }

        int j = Total(mainJoueur), cr = Total(mainCroupier);
        bool bjCroupier = cr == 21 && mainCroupier.Count == 2;

        if (j > 21) yield return Fin(0, $"Tu sautes ! ({j})", false, true);
        else if (bjJoueur && bjCroupier) yield return Fin(misePlacee, "Deux blackjacks.");
        else if (bjJoueur) yield return Fin(misePlacee * 5 / 2, "BLACKJACK !", true);
        else if (cr > 21) yield return Fin(misePlacee * 2, "Le croupier saute !");
        else if (j > cr) yield return Fin(misePlacee * 2, $"{j} contre {cr}");
        else if (j == cr && !bjCroupier) yield return Fin(misePlacee, $"{j} partout.");
        else yield return Fin(0, $"{j} contre {cr}");
    }

    // gainBrut : ce que la table rend (mise comprise). 0 = perdu.
    IEnumerator Fin(int gainBrut, string message, bool blackjack = false, bool saute = false)
    {
        etat = Etat.Resultat;
        while (GommeOccupee) yield return null;

        // On montre tout à la fin, cartes effacées et cachées comprises
        foreach (Carte k in mainJoueur) Devoiler(k);
        foreach (Carte k in mainCroupier) Devoiler(k);
        AfficherTotaux();
        string lignePari = ReglerPari();   // réglé à part, avant la victoire (qui peut déclencher une autre attaque)

        if (gainBrut > misePlacee)
        {
            int gain = session.GainAvecEffets(gainBrut * session.Multiplicateur);
            bool doree = mainJoueur.Exists(k => k.speciale == Speciale.Doree);
            if (doree) gain *= multiplicateurDoree;
            session.Encaisser(gain);
            session.Victoire();
            info.text = $"<color=#7CFF9A><b>GAGNÉ !</b></color>  {message}"
                        + (doree ? $"\n<color=#F2CC4E>Carte dorée : x{multiplicateurDoree} !</color>" : "");
            MontrerGain($"+{gain}", new Color(1f, 0.82f, 0.3f));
            if (blackjack) LancerFlash(couleurFlash);
            Moquer(phrasesGagne);        // elle râle / boude
            // Les jetons de la maison arrivent, puis la mise revient au joueur
            JetonsVolent(SommetRack, SommetSolde, gain - misePlacee, couleurJetonsMaison);
            JetonsVolent(SommetMise, SommetSolde, misePlacee, CouleurSolde, 0.3f);
        }
        else if (gainBrut == misePlacee)
        {
            session.Encaisser(gainBrut);
            info.text = $"<b>ÉGALITÉ</b>  {message}\n<size=70%>Mise remboursée.</size>";
            JetonsVolent(SommetMise, SommetSolde, misePlacee, CouleurSolde);
        }
        else
        {
            info.text = $"<color=#FF6060><b>PERDU</b></color>  {message}";
            session.Defaite(misePlacee);
            MontrerGain($"-{misePlacee}", new Color(1f, 0.3f, 0.3f));
            JetonsVolent(SommetMise, SommetRack, misePlacee, CouleurSolde);   // la pile part chez le croupier
            Moquer(saute ? phrasesSaute : phrasesPerdu);
        }
        miseSurTable = 0;
        info.text += lignePari;

        // On attend que le joueur appuie sur B1 (voir Update)
        if (retourAuCasinoApresTour) { yield return new WaitForSeconds(2f); if (session.EnCours) Retour(); }
    }

    void Moquer(string[] phrases)
    {
        if (gomme == null || phrases == null || phrases.Length == 0 || session.TailleGomme <= 0f) return;
        if (Random.value > chanceMoquerie) return;
        gomme.Parler(phrases[Random.Range(0, phrases.Length)], dureePhraseMoquerie);
        prochainRappelDette = Time.time + intervalleRappelDette;   // pas de rappel de dette juste après
    }

    // De temps en temps, elle rappelle au joueur qu'il est endetté (seulement si elle se tait)
    void RappelDette()
    {
        if (session.Jetons >= 0 || gomme == null || GommeOccupee || etat == Etat.Intro) return;
        if (Time.time < prochainRappelDette) return;
        prochainRappelDette = Time.time + intervalleRappelDette * Random.Range(0.7f, 1.3f);
        if (gomme.bulle != null && !string.IsNullOrEmpty(gomme.bulle.text)) return;
        Moquer(phrasesDette);
        prochainRappelDette = Time.time + intervalleRappelDette * Random.Range(0.7f, 1.3f);
    }

    void Rejouer()
    {
        foreach (GameObject g in objetsCartes) if (g != null) Destroy(g);
        objetsCartes.Clear();
        mainJoueur.Clear();
        mainCroupier.Clear();
        AfficherTotaux();
        EntrerMise();
    }

    void Devoiler(Carte k)
    {
        bool changeait = k.effacee || (k.cachee && !k.revelee);
        k.effacee = k.cachee = k.revelee = false;
        if (changeait) StartCoroutine(Retourner(k)); else AfficherCarte(k);
    }

    void Retour()
    {
        etat = Etat.Resultat;
        SceneManager.LoadScene(session.sceneHub);
    }

    // ---------- Affichage permanent ----------

    string LigneAide()
    {
        if (GommeOccupee) return "<color=#FF5050><b>B3 : PICHENETTE !</b></color>";
        switch (etat)
        {
            case Etat.Intro: return "B1 : passer";
            case Etat.Mise: return "▲▼ jetons de mise   ·   ◄► pari gomme   ·   B1 distribuer   ·   B2 quitter";
            case Etat.Joueur:
                string b3 = PeutProvoquer ? "B3 provoquer la gomme" : "<color=#8C8C8C>B3 (déjà provoquée)</color>";
                return $"B1 carte   ·   B2 rester   ·   {b3}   ·   joystick : avantages (à gauche)";
            case Etat.Resultat: return "B1 : rejouer";
            default: return "<color=#AAAAAA>B3 : pichenette si elle attaque</color>";
        }
    }

    void MettreAJourBarreHaut()
    {
        GameSession s = GameSession.Instance;
        if (s == null) return;
        if (texteChronoPartie != null)
        {
            int sec = Mathf.CeilToInt(s.TempsRestant);
            texteChronoPartie.text = $"{sec / 60}:{sec % 60:00}";
            texteChronoPartie.color = sec <= 15 ? new Color(1f, 0.25f, 0.25f) : new Color(0.95f, 0.91f, 0.85f);
        }
        if (texteSolde != null)
        {
            texteSolde.text = $"{s.Jetons} jetons";
            texteSolde.color = s.Jetons < 0 ? new Color(1f, 0.25f, 0.25f) : new Color(0.95f, 0.80f, 0.30f);
        }
        if (texteMultiplicateur != null)
        {
            texteMultiplicateur.text = $"x{s.Multiplicateur}";
            texteMultiplicateur.color = s.Multiplicateur > 1 ? new Color(1f, 0.5f, 0f) : new Color(0.95f, 0.91f, 0.85f);
        }
        float chaleur = s.Chaleur(NomMachine);
        if (jaugeChauffe != null)
        {
            float k = Mathf.Clamp01(chaleur / Mathf.Max(1f, s.chauffeMax));
            jaugeChauffe.rectTransform.localScale = new Vector3(k, 1f, 1f);
            jaugeChauffe.color = Color.Lerp(new Color(0.4f, 0.85f, 0.4f), new Color(1f, 0.15f, 0.1f), k);
        }
        if (texteChauffe != null)
        {
            string l = chaleur >= seuilBrulante ? $"<color=#FF3A1A>{libelleBrulante}</color>"
                     : chaleur >= seuilChaude ? $"<color=#FF8A2A>{libelleChaude}</color>"
                     : chaleur >= seuilTiede ? $"<color=#F2CC4E>{libelleTiede}</color>"
                     : $"<color=#8FE08F>{libelleFroide}</color>";
            if (texteChauffe.text != l) texteChauffe.text = l;
        }
        // Un cran de plus : la jauge flambe
        int cran = Mathf.FloorToInt(chaleur);
        if (cranChauffeVu >= 0 && cran > cranChauffeVu && jaugeChauffe != null) StartCoroutine(EffetChauffe());
        cranChauffeVu = cran;
        if (texteEffet != null)
        {
            GameSession.Effet e = s.ToursEffet > 0 ? s.EffetEnAttente : s.EffetTour;
            string couleur = GameSession.EstBonus(e) ? "#66FF66" : "#FF5A5A";
            texteEffet.text = e == GameSession.Effet.Aucun ? "" : $"<color={couleur}>{GameSession.NomEffet(e)}</color>";
        }
    }

    void MettreAJourPiles()
    {
        bool enMise = etat == Etat.Mise || etat == Etat.Intro;
        int mise = enMise ? miseChoisie : miseSurTable;
        int pari = enMise ? pariChoisi : pariSurTable;
        // En phase de mise, les jetons poussés ont quitté la pile de solde
        int solde = session.Jetons - (enMise ? miseChoisie + pariChoisi : 0);
        if (pileSolde != null) pileSolde.Afficher(solde, solde < 0 ? $"DETTE {solde}" : $"SOLDE {solde}");
        if (pileMise != null)
        {
            string credit = enMise && solde < 0 ? "\n<size=70%><color=#FF5050>à crédit</color></size>" : "";
            pileMise.Afficher(mise, mise == 0 ? "" : $"MISE {mise}" + (aDouble && !enMise ? " <color=#FF8800>x2</color>" : "") + credit);
        }
        if (pilePari != null) pilePari.Afficher(pari, "");
        if (textePari != null && etat != Etat.Resultat)
        {
            string t = pari > 0
                ? $"<b>PARI : LA GOMME ATTAQUE</b>\n<color=#D98CFF>{pari} → {pari * multiplicateurPari} si elle attaque</color>"
                : $"<b>PARI : LA GOMME ATTAQUE</b>\n<color=#AAAAAA>◄► pour parier (x{multiplicateurPari})</color>";
            if (textePari.text != t) textePari.text = t;
        }
    }

    // Pari annexe réglé en fin de main, indépendamment du blackjack
    string ReglerPari()
    {
        if (pariSurTable <= 0) return "";
        int p = pariSurTable;
        pariSurTable = 0;
        if (attaqueCetteMain)
        {
            int g = p * multiplicateurPari;
            session.Encaisser(g);
            JetonsVolent(SommetRack, SommetPari, g - p, couleurPari);
            JetonsVolent(SommetPari, SommetSolde, g, couleurPari, 0.5f);
            if (textePari != null) textePari.text = $"<b>PARI GAGNÉ !</b>\n<color=#7CFF9A>+{g} : elle a attaqué</color>";
            return $"\n<color=#D98CFF>Pari gomme gagné : +{g}</color>";
        }
        JetonsVolent(SommetPari, SommetRack, p, couleurPari);
        if (textePari != null) textePari.text = $"<b>PARI PERDU</b>\n<color=#FF6060>-{p} : elle n'a pas attaqué</color>";
        return $"\n<color=#AAAAAA>Pari gomme perdu (-{p})</color>";
    }

    // ---------- Provocation ----------

    bool PeutProvoquer => gomme != null && session.TailleGomme > 0f && Time.time >= prochaineProvocation
                          && !(uneProvocationParMain && provoqueeCetteMain);

    // Petite pichenette hors attaque : elle monte d'un palier. Contrer ensuite une attaque = bonus.
    void Provoquer()
    {
        if (!PeutProvoquer) return;
        provoqueeCetteMain = true;
        prochaineProvocation = Time.time + delaiProvocation;
        bloqueAttaqueJusqua = Time.time + 1f;   // pas d'explosion dans la foulée (B3 serait compté "trop tôt")
        Sons.Jouer(Son.Pichenette);
        // Sa réplique d'abord (forcée : réaction visible), puis elle monte d'un palier
        if (phrasesProvoquee.Length > 0) gomme.Parler(phrasesProvoquee[Random.Range(0, phrasesProvoquee.Length)], 1.8f, true);
        if (humeur != null) { humeur.Monter(); humeur.Sursaut(); }
        info.text = $"<color=#FF9EC2>Tu la provoques !</color> Contre sa prochaine attaque : +{bonusProvocation}";
    }

    // ---------- Le tic du croupier ----------

    // Carte cachée forte (10, figure ou As) : de temps en temps, elle frémit et accroche la lumière
    void MettreAJourTic()
    {
        if (!ticActif || intensiteTic <= 0f || mainCroupier.Count < 2) return;
        if (etat != Etat.Joueur && etat != Etat.Distribution) return;
        Carte c = mainCroupier[1];
        if (!c.cachee || c.revelee || !c.montree || c.go == null || !(c.rang == 1 || c.rang >= 10)) return;
        if (Time.time < prochainTic) return;
        prochainTic = Time.time + Random.Range(intervalleTicMin, intervalleTicMax);
        StartCoroutine(Tic(c));
    }

    IEnumerator Tic(Carte c)
    {
        float d = 0.3f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            if (c.go == null || !c.cachee || c.revelee) yield break;
            float k = t / d;
            c.go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 6f) * 3f * intensiteTic * (1f - k));
            c.rend.material.color = Color.Lerp(couleurDos, Color.white, 0.3f * intensiteTic * Mathf.Sin(k * Mathf.PI));
            yield return null;
        }
        if (c.go == null) yield break;
        c.go.transform.localRotation = Quaternion.identity;
        AfficherCarte(c);
    }

    // ---------- Paquet et cartes ----------

    void NouveauPaquet()
    {
        paquet.Clear();
        for (int couleur = 0; couleur < 4; couleur++)
            for (int r = 1; r <= 13; r++)
                paquet.Add(new Carte { rang = r, couleur = couleur, speciale = TirerSpeciale() });
        for (int i = paquet.Count - 1; i > 0; i--)
        {
            int k = Random.Range(0, i + 1);
            (paquet[i], paquet[k]) = (paquet[k], paquet[i]);
        }
    }

    Speciale TirerSpeciale()
    {
        float r = Random.value;
        if (r < chanceDoree) return Speciale.Doree;
        if (r < chanceDoree + chanceCarteGomme) return Speciale.Gomme;
        if (r < chanceDoree + chanceCarteGomme + chanceMiroir) return Speciale.Miroir;
        return Speciale.Aucune;
    }

    Carte Tirer(List<Carte> main, Transform ancre, bool cachee)
    {
        if (paquet.Count == 0) NouveauPaquet();
        Carte c = paquet[paquet.Count - 1];
        paquet.RemoveAt(paquet.Count - 1);
        c.cachee = cachee;
        if (main == mainCroupier && etat == Etat.Distribution) c.speciale = Speciale.Aucune; // donne du croupier : sobre

        Vector3 depart = paquetVisuel != null ? paquetVisuel.position + new Vector3(0f, 0f, -0.15f) : ancre.position;
        CreerVisuel(c, ancre, depart);
        objetsCartes.Add(c.go);
        main.Add(c);
        AfficherCarte(c);
        StartCoroutine(Glisser(c, new Vector3((main.Count - 1) * ecartCartes, 0f, 0f)));
        Sons.Jouer(Son.Clac);
        return c;
    }

    void CreerVisuel(Carte c, Transform parent, Vector3 positionMonde)
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.name = "Carte";
        go.transform.SetParent(parent, false);
        go.transform.position = positionMonde;
        go.transform.localScale = tailleCarte;
        c.go = go;
        c.rend = go.GetComponent<Renderer>();
        c.montree = false;

        // Liseré des cartes spéciales : un cube un peu plus grand, juste derrière
        GameObject cadre = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(cadre.GetComponent<Collider>());
        cadre.name = "Liseré";
        cadre.transform.SetParent(go.transform, false);
        cadre.transform.localPosition = new Vector3(0f, 0f, 0.4f);
        cadre.transform.localScale = new Vector3(1.1f, 1.08f, 0.5f);
        c.cadre = cadre.GetComponent<Renderer>();

        GameObject t = new GameObject("Valeur");
        t.transform.SetParent(go.transform, false);
        t.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        t.transform.localScale = new Vector3(1f / tailleCarte.x, 1f / tailleCarte.y, 1f);
        c.texte = t.AddComponent<TextMeshPro>();
        c.texte.alignment = TextAlignmentOptions.Center;
        c.texte.rectTransform.sizeDelta = new Vector2(tailleCarte.x * 0.9f, tailleCarte.y * 0.9f);
        c.texte.enableAutoSizing = true;
        c.texte.fontSizeMin = 0.5f;
        c.texte.fontSizeMax = 8f;
        c.texte.richText = true;
    }

    void AfficherCarte(Carte c)
    {
        if (c.go == null) return;
        bool dos = !c.montree || (c.cachee && !c.revelee);
        c.cadre.enabled = false;
        if (dos)
        {
            c.rend.material.color = couleurDos;
            c.texte.text = "<color=#F2CC4E><size=70%>♠♥\n♦♣</size></color>";
            return;
        }
        if (c.effacee)
        {
            c.rend.material.color = couleurEffacee;
            c.texte.text = "<color=#7A7A7A><b>?</b></color>";
            return;
        }

        Color fond = couleurFace;
        string etiquette = "";
        switch (c.speciale)
        {
            case Speciale.Doree: fond = Color.Lerp(couleurFace, couleurDoree, 0.45f); etiquette = "<color=#9A6A00>OR</color>"; break;
            case Speciale.Gomme: fond = Color.Lerp(couleurFace, couleurCarteGomme, 0.45f); etiquette = "<color=#B0306A>GOMME</color>"; break;
            case Speciale.Miroir: fond = Color.Lerp(couleurFace, couleurMiroir, 0.45f); etiquette = "<color=#1E6A9A>MIROIR</color>"; break;
        }
        if (c.speciale != Speciale.Aucune)
        {
            c.cadre.enabled = true;
            c.cadre.material.color = c.speciale == Speciale.Doree ? couleurDoree
                                   : c.speciale == Speciale.Gomme ? couleurCarteGomme : couleurMiroir;
        }
        c.rend.material.color = fond;
        string encre = c.couleur < 2 ? "#C81E1E" : "#141414";   // rouge pour cœur/carreau, noir sinon
        string haut = etiquette != "" ? $"<size=35%>{etiquette}</size>\n" : "";
        c.texte.text = $"{haut}<color={encre}><b>{c.Nom}</b>\n<size=70%>{Symbole(c)}</size></color>";
    }

    string Symbole(Carte c) => symboles != null && c.couleur < symboles.Length ? symboles[c.couleur] : "";

    // Total "blackjack" des cartes connues : les As valent 11 tant qu'on ne dépasse pas 21.
    // Les cartes effacées comptent (on ne voit juste plus leur valeur).
    int Total(List<Carte> main)
    {
        int total = 0, as_ = 0;
        foreach (Carte c in main)
        {
            if (!c.Visible) continue;
            total += c.Valeur;
            if (c.rang == 1) as_++;
        }
        while (as_ > 0 && total + 10 <= 21) { total += 10; as_--; }
        return total;
    }

    void AfficherTotaux()
    {
        totalJoueur.text = TexteTotal(mainJoueur, "TOI");
        totalCroupier.text = TexteTotal(mainCroupier, "CROUPIER");
    }

    string TexteTotal(List<Carte> main, string nom)
    {
        if (main.Count == 0) return "";
        bool brouille = main.Exists(k => k.effacee && k.Visible);
        bool partiel = main.Exists(k => !k.Visible);
        string v = brouille ? "<color=#FF9EC2>?</color>" : Total(main).ToString();
        if (partiel && !brouille) v += " <size=60%>+ ?</size>";
        return $"<size=55%>{nom}</size>\n<b>{v}</b>";
    }

    // ---------- Jetons volants ----------

    Vector3 SommetSolde => pileSolde != null ? pileSolde.Sommet : transform.position;
    Vector3 SommetMise => pileMise != null ? pileMise.Sommet : transform.position;
    Vector3 SommetRack => rackCroupier != null ? rackCroupier.position : transform.position;
    Vector3 SommetPari => pilePari != null ? pilePari.Sommet : transform.position;

    // Un seul jeton, rapide (mise poussée à la main), avec son
    void JetonVole(Vector3 de, Vector3 vers, Color couleur)
    {
        Sons.Jouer(Son.Clac);
        StartCoroutine(PileJetons.Envoyer(de, vers, 1, couleur, 0.25f));
    }
    Color CouleurSolde => pileSolde != null ? pileSolde.CouleurHaut : Color.white;

    // Nombre de jetons volants : de 1 à 12 selon le montant
    void JetonsVolent(Vector3 de, Vector3 vers, int montant, Color couleur, float retard = 0f)
    {
        if (montant <= 0) return;
        int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(montant) * 1.5f), 1, 12);
        StartCoroutine(VolDiffere(de, vers, n, couleur, retard));
    }

    IEnumerator VolDiffere(Vector3 de, Vector3 vers, int n, Color couleur, float retard)
    {
        if (retard > 0f) yield return new WaitForSeconds(retard);
        Sons.Jouer(Son.Clac);
        yield return PileJetons.Envoyer(de, vers, n, couleur);
    }

    // ---------- Animations ----------

    // La carte glisse depuis le paquet en petit arc, puis se retourne (sauf si elle est cachée)
    IEnumerator Glisser(Carte c, Vector3 cibleLocale)
    {
        Transform tr = c.go.transform;
        Vector3 depart = tr.localPosition;
        for (float t = 0f; t < dureeGlisse; t += Time.deltaTime)
        {
            if (c.go == null) yield break;
            float k = Mathf.SmoothStep(0f, 1f, t / dureeGlisse);
            tr.localPosition = Vector3.Lerp(depart, cibleLocale, k) + new Vector3(0f, 0f, -0.4f * Mathf.Sin(k * Mathf.PI));
            tr.localRotation = Quaternion.Euler(0f, 0f, (1f - k) * 25f);
            yield return null;
        }
        if (c.go == null) yield break;
        tr.localPosition = cibleLocale;
        tr.localRotation = Quaternion.identity;
        if (c.cachee && !c.revelee) { c.montree = true; AfficherCarte(c); }
        else yield return Retourner(c);
    }

    // Faux retournement : la carte s'aplatit, change de face, se redéploie
    IEnumerator Retourner(Carte c)
    {
        if (c.go == null) yield break;
        Transform tr = c.go.transform;
        float demi = dureeRetournement * 0.5f;
        for (float t = 0f; t < demi; t += Time.deltaTime)
        {
            if (c.go == null) yield break;
            tr.localScale = new Vector3(tailleCarte.x * (1f - t / demi), tailleCarte.y, tailleCarte.z);
            yield return null;
        }
        c.montree = true;
        AfficherCarte(c);
        for (float t = 0f; t < demi; t += Time.deltaTime)
        {
            if (c.go == null) yield break;
            tr.localScale = new Vector3(tailleCarte.x * (t / demi), tailleCarte.y, tailleCarte.z);
            yield return null;
        }
        if (c.go != null) tr.localScale = tailleCarte;
    }

    // Petit sursaut de la carte touchée
    IEnumerator Coup(Carte c)
    {
        float d = 0.25f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            if (c.go == null) yield break;
            c.go.transform.localScale = tailleCarte * (1f + 0.25f * Mathf.Sin(t / d * Mathf.PI));
            yield return null;
        }
        if (c.go != null) c.go.transform.localScale = tailleCarte;
    }

    // Aperçu de la prochaine carte, au-dessus du paquet
    IEnumerator Apercu(Carte prochaine)
    {
        apercuEnCours = true;
        Carte vue = new Carte { rang = prochaine.rang, couleur = prochaine.couleur, speciale = prochaine.speciale };
        Vector3 origine = paquetVisuel != null ? paquetVisuel.position : ancreJoueur.position;
        CreerVisuel(vue, null, origine + new Vector3(0f, 0f, -0.2f));   // sans parent : le paquet est un cube mis à l'échelle
        vue.go.name = "Aperçu carte suivante";
        AfficherCarte(vue);
        Vector3 depart = vue.go.transform.position, cible = depart + new Vector3(-1.3f, 0.3f, -0.3f);
        for (float t = 0f; t < 0.2f; t += Time.deltaTime)
        {
            vue.go.transform.position = Vector3.Lerp(depart, cible, t / 0.2f);
            yield return null;
        }
        vue.go.transform.position = cible;
        yield return Retourner(vue);
        yield return new WaitForSeconds(dureeVoirSuivante);
        Destroy(vue.go);
        apercuEnCours = false;
    }

    // La ligne d'avantage achetée grossit un instant
    IEnumerator Pulsation(TMP_Text t)
    {
        Transform tr = t.transform;
        float d = 0.35f;
        for (float k = 0f; k < d; k += Time.deltaTime)
        {
            tr.localScale = Vector3.one * (1f + 0.25f * Mathf.Sin(k / d * Mathf.PI));
            yield return null;
        }
        tr.localScale = Vector3.one;
    }

    // Éclair en zigzag de a vers b (d'où vient le "?")
    IEnumerator Eclair(Vector3 a, Vector3 b, Color couleur)
    {
        GameObject g = new GameObject("Éclair");
        LineRenderer lr = g.AddComponent<LineRenderer>();
        lr.material = materielEclair;
        lr.useWorldSpace = true;
        lr.positionCount = 12;
        lr.startWidth = 0.09f;
        lr.endWidth = 0.04f;
        float d = 0.45f, prochainZig = 0f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            if (t >= prochainZig)       // le zigzag change souvent : ça grésille
            {
                prochainZig = t + 0.05f;
                for (int i = 0; i < lr.positionCount; i++)
                {
                    float k = i / (float)(lr.positionCount - 1);
                    Vector3 p = Vector3.Lerp(a, b, k);
                    if (i > 0 && i < lr.positionCount - 1) p += (Vector3)(Random.insideUnitCircle * 0.25f);
                    lr.SetPosition(i, p);
                }
            }
            Color c = couleur; c.a = 1f - t / d;
            lr.startColor = Color.Lerp(Color.white, c, 0.3f);
            lr.endColor = c;
            yield return null;
        }
        Destroy(g);
    }

    // Miettes de gomme qui giclent de la carte effacée
    IEnumerator Miettes(Vector3 pos, Color couleur, int n)
    {
        Transform[] m = new Transform[n];
        Vector3[] v = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = "Miette";
            g.transform.position = pos + new Vector3(0f, 0f, -0.1f);
            g.transform.localScale = Vector3.one * Random.Range(0.05f, 0.11f);
            g.GetComponent<Renderer>().material.color = couleur;
            m[i] = g.transform;
            v[i] = new Vector3(Random.Range(-2.5f, 2.5f), Random.Range(0.5f, 3f), Random.Range(-1.5f, -0.3f));
        }
        float d = 0.6f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            for (int i = 0; i < n; i++)
            {
                v[i] += Vector3.down * 9f * Time.deltaTime;
                m[i].position += v[i] * Time.deltaTime;
                m[i].localScale *= 0.97f;
            }
            yield return null;
        }
        foreach (Transform tr in m) Destroy(tr.gameObject);
    }

    IEnumerator Tremblement(float multForce, float multDuree)
    {
        if (cameraJeu == null) yield break;
        float d = dureeTremblement * multDuree, f = forceTremblement * multForce;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            cameraJeu.position = positionCamera + Random.insideUnitSphere * f * (1f - t / d);
            yield return null;
        }
        cameraJeu.position = positionCamera;
    }

    // Texte de gain : il surgit en grossissant, puis s'efface
    void MontrerGain(string texte, Color couleur)
    {
        if (texteGain == null) return;
        if (routineGain != null) StopCoroutine(routineGain);
        routineGain = StartCoroutine(RoutineGain(texte, couleur));
    }

    IEnumerator RoutineGain(string texte, Color couleur)
    {
        texteGain.gameObject.SetActive(true);
        texteGain.text = texte;
        texteGain.color = couleur;
        Transform tr = texteGain.transform;
        for (float t = 0f; t < 0.25f; t += Time.deltaTime) { tr.localScale = Vector3.one * Mathf.Lerp(0.2f, 1.4f, t / 0.25f); yield return null; }
        for (float t = 0f; t < 0.15f; t += Time.deltaTime) { tr.localScale = Vector3.one * Mathf.Lerp(1.4f, 1f, t / 0.15f); yield return null; }
        tr.localScale = Vector3.one;
        yield return new WaitForSeconds(1.2f);
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            Color c = couleur; c.a = 1f - t / 0.4f; texteGain.color = c;
            yield return null;
        }
        texteGain.gameObject.SetActive(false);
        routineGain = null;
    }

    void LancerFlash(Color couleur)
    {
        if (flash == null) return;
        if (routineFlash != null) StopCoroutine(routineFlash);
        routineFlash = StartCoroutine(Flash(couleur));
    }

    IEnumerator Flash(Color couleur)
    {
        float d = 0.7f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            Color c = couleur; c.a = couleur.a * (1f - t / d);
            flash.color = c;
            yield return null;
        }
        flash.color = Transparent(couleur);
        routineFlash = null;
    }

    static Color Transparent(Color c) => new Color(c.r, c.g, c.b, 0f);
}
