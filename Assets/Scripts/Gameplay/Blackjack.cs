using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.Serialization;
using UnityEngine.UI;

// Blackjack : le joueur décide vite, la gomme brouille (elle n'aide jamais).
// 3 boutons + joystick (lu avec Manette : un cran par poussée).
// Personne ne parle : le croupier annonce les phases par des gestes, la gomme s'exprime par son visage
// et des sons. Les résultats sont des retours visuels et sonores immédiats, avec au plus UN mot géant
// au centre ("GAGNÉ", "PERDU", "BUST", "ÉGALITÉ", "21 !") qui reste jusqu'à B1.
//   TITRE     : "BLACKJACK" claque au centre à chaque entrée dans la scène, puis disparaît.
//               Le mode est décidé dans le hub (cube JOUER ou ENTRAÎNEMENT) : la scène prend Partie.Obtenir(),
//               l'entraînement s'il est actif, sinon la vraie partie (créée ici si besoin : le chrono démarre).
//   COMMANDES : 1re visite de la vraie partie seulement : les commandes en icônes. B1 = jouer.
//               (À l'entraînement, le tutoriel pas à pas les remplace.)
//   MISE      : Haut/Bas = pousser / reprendre un jeton de mise, B1 = valider, B2 = quitter.
//   PARI      : notification qui glisse : "TU LA CONTRES ?" sur la gomme. Gauche/Droite = montant (0 = pas de pari),
//               B1 = valider ; elle repart en glissant et la distribution commence.
//               Pendant la main, une petite icône de la gomme rappelle le pari (+X / -X à la fin).
//   JOUEUR    : B1 = carte, B2 = rester, B3 = provoquer la gomme (hors attaque ; pendant une alerte,
//               B3 = pichenette, lue par la Gomme).
//               Avantages payants : Haut = voir la carte suivante, Droite = doubler (sur les 2 premières cartes).
//              Chrono de décision (démarre quand les cartes sont posées) : temps écoulé = on reste.
//   CROUPIER : tire jusqu'à 17.
//   RÉSULTAT : B1 = rejouer.
// Dette : on peut toujours miser, le solde peut devenir négatif. Seul le chrono de partie arrête le jeu.
// ENTRAÎNEMENT : temps illimité, jetons fictifs, rien n'est envoyé ; tout est plus lent (voir ReglagesEntrainement),
//   ambiance et bandeau communs (AmbianceEntrainement). Tutoriel pas à pas pour débutant (BlackjackTutoriel.cs) :
//   les règles avant la 1re mise, la 1re main guidée, puis chaque mécanique quand elle arrive ; "B3 !" au bon moment
//   de la 1re attaque. Coupable : entrainement.tutoriel. ◄ sur l'écran de mise = revoir les règles.
//   Le tutoriel est découpé en CHAPITRES au choix (menu à l'entrée de la scène, voir BlackjackTutoriel.cs) :
//   chacun n'active que ses mécaniques. B2 sur l'écran de mise = retour au menu des chapitres (sans tutoriel :
//   retour à la salle) ; B2 dans le menu = retour à la salle.
// Colère (HumeurGomme) : elle monte avec le temps et les cartes, explose au dernier palier.
// Carte effacée : elle NE COMPTE PLUS (retirée du total, joueur comme croupier ; les As restants sont recalculés).
// Elle reste sur la table, vierge et grisée ; le total reste visible et descend en s'animant ("-7").
// Une main de 2 cartes dont une est effacée n'est jamais un blackjack.
// La gomme est méchante (effacementMalin) : chez le joueur, la carte qui fait le PLUS baisser son total, mais jamais
// une qui le sauverait d'un dépassement ; chez le croupier, celle qui l'avantage le plus (lui éviter de sauter).
// Sans cible possible, elle n'attaque pas.
// Gains : victoire x2, blackjack x2.5, égalité remboursée (mise comprise). Le multiplicateur de série,
//         les effets de la roue et le x2 de la carte dorée s'appliquent au GAIN NET seulement (la mise est
//         rendue telle quelle) : mise 10, victoire, x3 → 10 + 10 x 3 = 40 (avant : 20 x 3 = 60).
// Pari sur la gomme, « je vais la contrer » : gagné si elle attaque pendant la main et qu'on la contre,
//   perdu si elle réussit une attaque (carte effacée, ou B3 trop tôt / oublié), remboursé si elle n'attaque pas.
// Fin du chrono pendant une main : la main se termine (GameSession.RetenirFin), puis la partie.
public partial class Blackjack : MonoBehaviour   // tutoriel de l'entraînement : BlackjackTutoriel.cs
{
    enum Etat { Titre, Commandes, Chapitres, Mise, Pari, Distribution, Joueur, Croupier, Resultat }
    public enum Speciale { Aucune, Doree, Gomme, Miroir }

    [Header("Références 3D (remplies par Tools > Construire la scène Blackjack)")]
    public Transform ancreJoueur;       // les cartes du joueur s'alignent à partir d'ici
    public Transform ancreCroupier;
    public Transform paquetVisuel;      // les cartes partent d'ici
    public TMP_Text totalJoueur;
    public TMP_Text totalCroupier;
    public GommeBlackjack gomme;        // le personnage dans la marge droite (muette)
    [Tooltip("Décor de la gomme (halo, ombre) : caché avec elle dans les chapitres sans gomme")]
    public GameObject[] decorGomme;
    public Croupier croupier;           // derrière la table, face au joueur : il annonce par gestes
    public HumeurGomme humeur;          // sa colère (sur le même objet)
    public PileJetons pileMise;         // devant le joueur
    public PileJetons pileSolde;        // à gauche, plus grosse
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
    public TMP_Text aide;               // ligne d'aide (commandes), en bas
    public GameObject blocChrono;
    public TMP_Text texteChrono;
    public RectTransform barreChrono;   // largeur = temps restant (échelle X)
    public TMP_Text texteGain;          // petit chiffre qui surgit puis s'efface (ex. bonus de provocation)
    public Image flash;                 // flash plein écran

    [Header("Résultat : un seul mot géant au centre, jusqu'à B1")]
    public RectTransform blocResultat;  // racine (masquée hors résultat)
    public Image[] eclatResultat;       // l'icône en étoile derrière le mot (carrés tournés)
    public TMP_Text motResultat;        // "GAGNÉ", "PERDU", "BUST", "ÉGALITÉ", "21 !"
    public TMP_Text chiffreResultat;    // le gain ou la perte, sous le mot ("+40")
    public string motGagne = "GAGNÉ", motPerdu = "PERDU", motBust = "BUST", motEgalite = "ÉGALITÉ", motBlackjack = "21 !";
    public Color couleurGagne = new Color(1f, 0.82f, 0.3f);
    public Color couleurPerdu = new Color(0.9f, 0.12f, 0.12f);
    public Color couleurEgalite = new Color(0.75f, 0.75f, 0.78f);
    public Color couleurFlashPerdu = new Color(1f, 0.1f, 0.1f, 0.55f);
    public Color couleurFlashEgalite = new Color(0.85f, 0.85f, 0.9f, 0.4f);
    public TMP_Text avantageSuivante;   // panneau AVANTAGES, une ligne par avantage
    public TMP_Text avantageDoubler;

    [Header("Entrée dans la scène : titre (à chaque entrée) et commandes en icônes (1re visite)")]
    public string motTitre = "BLACKJACK";
    public float dureeTitre = 1.1f;      // temps où le titre reste affiché
    public RectTransform blocCommandes;  // les commandes en icônes (masqué hors 1re visite)
    public RectTransform boutonContinuer; // l'icône B1 qui pulse en bas des commandes

    [Header("Entraînement : rythme ralenti, tutoriel pas à pas, aide \"B3 !\" de la 1re attaque")]
    public RectTransform blocAide;           // l'aide "B3 !" de la 1re attaque
    public TMP_Text texteAide;
    public ReglagesEntrainement entrainement = new ReglagesEntrainement();

    [System.Serializable]
    public class ReglagesEntrainement
    {
        [Tooltip("Tutoriel pas à pas du blackjack (le mode entraînement lui-même est choisi dans le hub)")]
        public bool tutoriel = true;
        [Tooltip("Petit rappel permanent de la valeur des cartes (A = 1 ou 11, V D R = 10), en bas à gauche")]
        public bool rappelValeurs = true;
        public float tempsDecision = 6f;                    // fixe (la chauffe ne le réduit pas)
        public float facteurAlerteGomme = 2f;               // alerte de la gomme 2 fois plus longue
        [Range(0f, 1f)] public float facteurChanceAttaque = 0.5f;   // chance d'attaque par carte multipliée par ça
        public float facteurDistribution = 1.6f;            // cartes et croupier plus lents
        public string aideAttaque = "B3 !";
        [Tooltip("Cadre d'objectif des chapitres : marge gauche, sous le panneau AVANTAGES")]
        public Vector2 ancreObjectif = new Vector2(0f, 0.5f), positionObjectif = new Vector2(14f, -200f), tailleObjectif = new Vector2(360f, 170f);
        [Tooltip("Où mettre le bandeau ENTRAÎNEMENT commun : marge droite, sous les barres du haut")]
        public Vector2 ancreBandeau = new Vector2(1f, 1f), positionBandeau = new Vector2(-12f, -134f);
    }

    [Header("Pari sur la gomme : notification avant la distribution, rappel pendant la main")]
    public RectTransform notifPari;      // glisse depuis la droite, repart vers la gauche
    public Image[] eclatNotifPari;       // étoile derrière l'icône de la gomme
    public TMP_Text montantNotifPari;
    public RectTransform rappelPari;     // petite icône de la gomme dans un coin, pendant la main
    public TMP_Text texteRappelPari;

    [Header("Entrées (3 boutons + joystick ; B3 pichenette = champ de la Gomme)")]
    public string boutonCarte = "P1_B1";
    public string boutonRester = "P1_B2";
    public string boutonProvoquer = "P1_B3";   // même bouton que la pichenette (lue par la Gomme pendant une alerte)
    public string axeHorizontal = "P1_Horizontal";
    public string axeVertical = "P1_Vertical";
    [Range(0.1f, 0.9f)] public float zoneMorteJoystick = 0.5f;


    [Header("Chauffe : libellés par niveau (seuils en crans de chaleur)")]
    public float seuilTiede = 2.5f, seuilChaude = 5f, seuilBrulante = 7.5f;
    public string libelleFroide = "TABLE FROIDE : tout est normal";
    public string libelleTiede = "TABLE TIÈDE : la gomme commence à s'échauffer";
    public string libelleChaude = "TABLE CHAUDE : la gomme attaque plus souvent et tu as moins de temps";
    public string libelleBrulante = "TABLE BRÛLANTE : attaques fréquentes, temps de décision minimum !";

    [Header("Rythme")]
    public float delaiEntreCartes = 0.4f;
    public float delaiCroupier = 0.9f;
    public float dureeMessageSpeciale = 1f;   // pause pour voir l'effet d'une carte spéciale

    [Header("Mise en poussant les jetons (phase de mise)")]
    public int valeurJeton = 5;          // un cran de joystick = un jeton
    public int miseMax = 50;
    public int miseDepart = 10;          // mise proposée à l'arrivée d'un nouveau joueur

    [Header("Pari annexe « je vais la contrer » : gagné si on la contre pendant la main")]
    public int pariMax = 25;
    [Tooltip("Gagné (elle attaque et on la contre) : le pari rapporte ce multiple, mise du pari comprise. "
           + "Perdu si elle réussit une attaque pendant la main. Remboursé si elle n'attaque pas.")]
    public int multiplicateurPari = 3;
    [Tooltip("Mot de la notification de pari (remplace « PARI ? » de la scène)")]
    public string texteNotifPari = "TU LA\nCONTRES ?";
    public TMP_Text motNotifPari;        // le mot de la notification (cherché sous notifPari s'il est vide)
    [Tooltip("Largeur du rappel du pari (coin haut gauche), pour lire « PARI REMBOURSÉ »")]
    public float largeurRappelPari = 380f;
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
    [Tooltip("Plafond de la chance d'attaque par carte (bug B5 : sans plafond, elle dépassait 1)")]
    [Range(0f, 1f)] public float chanceGommeMax = 0.9f;
    [Tooltip("Vrai : multiplicateur de série, effets de la roue et carte dorée ne multiplient que le gain net (la mise est rendue telle quelle). Faux : ancien calcul, mise comprise.")]
    public bool multiplicateurSurGainNet = true;
    public bool retourAuCasinoApresTour = false;

    [Header("Chrono de décision")]
    public float tempsDecisionBase = 3f;
    public float tempsDecisionMin = 1.5f;
    public float reductionParCranChaleur = 0.15f;   // secondes perdues par cran de chauffe (10 crans = -1.5 s)

    [Header("Avantages payants")]
    [Tooltip("Voir la carte suivante (joystick haut) : coût = cette part de la mise, arrondie")]
    [Range(0f, 1f)] public float coutVoirSuivantePartMise = 0.3f;
    [Tooltip("Coût minimum de « voir la carte suivante »")]
    [FormerlySerializedAs("coutVoirSuivante")] public int coutVoirSuivanteMin = 3;
    public float dureeVoirSuivante = 1.5f;
    public Color couleurFlashAchat = new Color(1f, 0.85f, 0.4f, 0.25f);

    [Header("La gomme dans les deux sens")]
    [Tooltip("Effacement au hasard seulement (effacementMalin décoché) : chance de viser le croupier")]
    [Range(0f, 1f)] public float chanceEffacerCroupier = 0.3f;  // au lieu d'une carte du joueur
    [Tooltip("Vrai : chez le joueur, la carte qui fait le plus baisser son total ; chez le croupier, seulement pour "
           + "lui éviter de sauter (la carte qui lui laisse le meilleur total). Faux : une carte au hasard. "
           + "Dans les deux cas, jamais une carte qui sauverait le joueur d'un dépassement.")]
    public bool effacementMalin = true;
    [Tooltip("Durée de l'animation du total qui descend après un effacement")]
    public float dureeBaisseTotal = 0.7f;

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
    public Color couleurCarteEffacee = new Color(0.55f, 0.55f, 0.57f);   // carte vierge et grisée : ne compte plus
    public Color couleurDoree = new Color(1f, 0.80f, 0.25f);
    public Color couleurCarteGomme = new Color(1f, 0.62f, 0.76f);
    public Color couleurMiroir = new Color(0.62f, 0.86f, 1f);

    [Header("Juice")]
    public float dureeTremblement = 0.3f;
    public float forceTremblement = 0.12f;
    public Color couleurEclair = new Color(1f, 0.35f, 0.65f);
    public Color couleurConfettiVert = new Color(0.4f, 1f, 0.55f);
    public Color couleurEclairMiroir = new Color(0.5f, 0.85f, 1f);
    public Color couleurFlash = new Color(1f, 0.82f, 0.3f, 0.65f);
    public Color couleurJetonsMaison = new Color(0.95f, 0.80f, 0.30f);

    class Carte
    {
        public int rang;                // 1 = As, 11 = Valet, 12 = Dame, 13 = Roi
        public int couleur;             // 0 cœur, 1 carreau (rouges), 2 trèfle, 3 pique (noires)
        public Speciale speciale;
        public bool cachee;             // face cachée (2e carte du croupier)
        public bool effacee;            // effacée par la gomme : ne compte plus, reste vierge et grisée
        public bool montree;            // l'animation a atteint la face (avant : on voit le dos)
        public GameObject go;
        public Renderer rend;
        public TextMeshPro texte;
        public Renderer cadre;          // liseré coloré des cartes spéciales
        public int Valeur => rang > 10 ? 10 : rang;
        public string Nom => rang == 1 ? "A" : rang == 11 ? "V" : rang == 12 ? "D" : rang == 13 ? "R" : rang.ToString();
        public bool Visible => !cachee;
    }

    const string NomMachine = "Blackjack";

    Etat etat = Etat.Titre;
    int miseChoisie, pariChoisi, misePlacee, miseSurTable, pariSurTable;
    bool aDouble, occupe, apercuEnCours, commandesVues, notifEnMouvement, reexplosionALaCarte;
    bool provoqueeCetteMain, bonusProvocationDonne;
    bool contreeCetteMain, subieCetteMain;   // pari : au moins une pichenette réussie / une attaque réussie par elle
    bool mainARegler;   // de la mise payée au règlement : retient la fin de partie si le chrono tombe (bug B6)
    float prochaineProvocation, bloqueAttaqueJusqua, prochainTic;
    // Mise et pari retenus d'une visite à l'autre, pour le même joueur (GameSession)
    static int memoMise = -1, memoPari;
    static Partie memoSession;
    float chronoRestant, chronoTotal;
    List<Carte> paquet = new List<Carte>();
    List<Carte> mainJoueur = new List<Carte>(), mainCroupier = new List<Carte>();
    List<Carte> cartesSurTable = new List<Carte>();   // leurs visuels retournent dans la réserve à chaque main
    // Réserves (pools) créées au chargement : cartes, miettes / confettis, éclairs, flammes de la jauge.
    // Avant, chaque main créait et détruisait des dizaines d'objets (CreatePrimitive / Destroy).
    Reserve reserveCartes, reserveMiettes, reserveEclairs, reserveFlammes;
    public int cartesPrechauffees = 16;     // deux mains bien remplies + l'aperçu
    public int miettesPrechauffees = 130;   // confettis du blackjack : 3 salves x 5 couleurs x 8, toutes en l'air ensemble
    Manette manette;
    Partie session;      // la partie choisie dans le hub (Partie.Obtenir au Start) : vraie partie ou entraînement
    bool Entrainement => session != null && session.Entrainement;
    float Lent => Entrainement ? Mathf.Max(0.1f, entrainement.facteurDistribution) : 1f;
    float DelaiEntreCartes => delaiEntreCartes * Lent;
    float DelaiCroupier => delaiCroupier * Lent;
    float DureeGlisse => dureeGlisse * Lent;
    Vector3 positionCamera;
    Material materielEclair;
    Coroutine routineGain, routineFlash, routineResultat, routineEclatNotif, routineAide;
    int cranChauffeVu = -1;

    bool GommeOccupee => gomme != null && gomme.Occupee;
    bool EnMain => etat == Etat.Distribution || etat == Etat.Joueur || etat == Etat.Croupier;

    void Start()
    {
        // Le mode a été choisi dans le hub : l'entraînement s'il est actif, sinon la vraie partie (créée si besoin)
        UtiliserPartie(Partie.Obtenir());
        if (Entrainement)
        {
            Tutoriel.PlacerBandeau(entrainement.ancreBandeau, entrainement.positionBandeau);
            if (EnChapitres) Tutoriel.PlacerObjectif(entrainement.ancreObjectif, entrainement.positionObjectif, entrainement.tailleObjectif);
        }
        CreerRappelValeurs();
        manette = new Manette(axeHorizontal, axeVertical, zoneMorteJoystick);
        if (pileMise != null) pileMise.unite = valeurJeton;   // 1 jeton dessiné = 1 jeton poussé
        if (cameraJeu == null && Camera.main != null) cameraJeu = Camera.main.transform;
        if (cameraJeu != null) positionCamera = cameraJeu.position;
        if (humeur == null && gomme != null) humeur = gomme.GetComponent<HumeurGomme>();
        // Scène construite avant le champ decorGomme : on retrouve le décor par son nom (générateur)
        if (decorGomme == null || decorGomme.Length == 0) decorGomme = new[] { GameObject.Find("Halo gomme"), GameObject.Find("Ombre gomme") };
        materielEclair = new Material(Shader.Find("Sprites/Default"));
        CreerReserves();
        if (texteGain != null) texteGain.gameObject.SetActive(false);
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);
        if (blocCommandes != null) blocCommandes.gameObject.SetActive(false);
        if (blocAide != null) blocAide.gameObject.SetActive(false);
        if (gomme != null) { gomme.AFige += AideAttaque; gomme.ADefige += MasquerAide; }
        PreparerAffichagePari();
        if (notifPari != null) notifPari.gameObject.SetActive(false);
        if (rappelPari != null) rappelPari.gameObject.SetActive(false);
        if (gomme != null) gomme.muette = true;   // au blackjack, elle ne parle jamais
        if (flash != null) flash.color = Transparent(couleurFlash);
        if (blocChrono != null) blocChrono.SetActive(false);
        AfficherTotaux();
        StartCoroutine(Entree());
    }

    // La partie choisie (vraie ou entraînement) : mise et pari retenus pour ce joueur
    void UtiliserPartie(Partie p)
    {
        session = p;
        if (memoSession != session) { memoSession = session; memoMise = miseDepart; memoPari = 0; }
        miseChoisie = Mathf.Clamp(memoMise, 0, miseMax);
        pariChoisi = Mathf.Clamp(memoPari, 0, pariMax);
    }

    // La barre du haut est dessinée ici : le HUD provisoire de GameSession se cache tant que le blackjack est là
    void OnEnable() => GameSession.HudExterne(this, true);
    void OnDisable()
    {
        GameSession.HudExterne(this, false);
        GameSession.RetenirFin(this, false);
    }

    void OnDestroy()
    {
        if (gomme != null) { gomme.AFige -= AideAttaque; gomme.ADefige -= MasquerAide; }
    }

    void Update()
    {
        MettreAJourBarreHaut();
        if (session is GameSession g && !g.EnCours) { g.RetourHubSiTerminee(); return; }   // bug B2

        Vector2Int pas = manette.Pas();   // lu à chaque frame pour suivre le relâchement du joystick
        // Démonstration (attract mode) affichée, ou l'entrée qui l'a arrêtée pas encore relâchée : aucune action
        bool entreesBloquees = AttractMode.EntreesBloquees;
        if (session == null) return;
        if (!entreesBloquees) switch (etat)
        {
            case Etat.Commandes: if (Input.GetButtonDown(boutonCarte)) commandesVues = true; break;
            case Etat.Mise: UpdateMise(pas); break;
            case Etat.Pari: UpdatePari(pas); break;
            case Etat.Joueur: UpdateJoueur(pas); break;
            case Etat.Resultat: if (!chapitreReussi && Input.GetButtonDown(boutonCarte)) Rejouer(); break;   // chapitre réussi : retour au menu
        }
        if (etat != Etat.Joueur && blocChrono != null && blocChrono.activeSelf) blocChrono.SetActive(false);

        // Colère : elle monte pendant la main ; au dernier palier, elle explose dès qu'elle peut
        if (humeur != null && AvecGomme)
        {
            humeur.Accumuler(EnMain);
            bool peutExploser = (etat == Etat.Joueur && !occupe) || etat == Etat.Croupier;
            if (humeur.Furieuse && !reexplosionALaCarte && peutExploser && !GommeOccupee && mainJoueur.Count > 0
                && Time.time >= bloqueAttaqueJusqua)
                LancerAttaque(null, true);
        }
        // Chrono de la partie écoulé : la fin attend la main en cours et l'attaque de la gomme (bug B6)
        if (session is GameSession) GameSession.RetenirFin(this, mainARegler || GommeOccupee);
        MettreAJourTic();
        // Tutoriel : la colère se voit sur son visage (dès qu'elle monte d'un palier)
        if (humeur != null && AvecGomme && humeur.Palier >= 1 && session.TailleGomme > 0f) TutoColere();

        MettreAJourPiles();
        MettreAJourAvantages();
        MettreAJourAide();
    }

    // La ligne d'aide n'est recomposée que si ce dont elle dépend a changé (avant : une chaîne neuve à chaque image)
    int cleAide = int.MinValue;
    void MettreAJourAide()
    {
        if (aide == null) return;
        int cle = (int)etat | (GommeOccupee ? 1 << 5 : 0) | (Entrainement ? 1 << 6 : 0)
                  | (etat == Etat.Joueur && PeutProvoquer ? 1 << 8 : 0) | ((chapitre + 1) << 9);
        if (cle == cleAide) return;
        cleAide = cle;
        Ecrire(aide, LigneAide());
    }

    // ---------- ENTRÉE : TITRE + COMMANDES ----------

    // Le titre claque à chaque entrée ; les commandes (en icônes) seulement à la 1re visite de la vraie partie
    // (à l'entraînement, le tutoriel pas à pas les remplace)
    IEnumerator Entree()
    {
        etat = Etat.Titre;
        Geste(Croupier.Geste.Saluer);
        AfficherResultat(motTitre, couleurGagne, "", true);   // même étoile qui claque que l'écran PERDU
        yield return new WaitForSeconds(0.22f);                // au moment où il atteint sa taille max
        Sons.Jouer(Son.Claque);
        StartCoroutine(Tremblement(1.6f, 1f));
        LancerFlash(couleurFlashAchat);
        yield return new WaitForSeconds(dureeTitre);
        yield return RetirerResultat();

        // Entraînement avec tutoriel : le menu des chapitres (BlackjackTutoriel.cs)
        if (EnChapitres) { OuvrirMenuChapitres(); yield break; }

        bool premiereVisite = session.PremiereVisite(NomMachine);
        if (premiereVisite && blocCommandes != null && !Entrainement)
        {
            etat = Etat.Commandes;
            commandesVues = false;
            if (humeur != null && session.TailleGomme > 0f) { humeur.Exprimer(HumeurGomme.Expression.Rire, 1f); Sons.Jouer(Son.Rire); }
            yield return Surgir(blocCommandes, 1.15f);
            Sons.Jouer(Son.Clac);
            while (!commandesVues)
            {
                if (boutonContinuer != null) boutonContinuer.localScale = Vector3.one * (1f + 0.12f * Mathf.Abs(Mathf.Sin(Time.time * 4f)));
                yield return null;
            }
            Sons.Jouer(Son.Clac);
            yield return Disparaitre(blocCommandes);
        }
        EntrerMise();
    }

    // ---------- AIDES DE L'ENTRAÎNEMENT ----------
    // "B3 !" au moment exact de la 1re attaque (la gomme se fige, voir GommeBlackjack.figerPourAide).
    // Tout le reste est expliqué par le tutoriel pas à pas (plus bas : TUTORIEL).

    // Une aide courte au centre. duree <= 0 : reste jusqu'à MasquerAide()
    void MontrerAide(string texte, float duree)
    {
        if (blocAide == null || texteAide == null) return;
        if (routineAide != null) StopCoroutine(routineAide);
        routineAide = StartCoroutine(RoutineAide(texte, duree));
    }

    IEnumerator RoutineAide(string texte, float duree)
    {
        texteAide.text = texte;
        Sons.Jouer(Son.Claque);
        yield return Surgir(blocAide, 1.25f);
        if (duree <= 0f) { routineAide = null; yield break; }
        yield return new WaitForSeconds(duree);
        yield return Disparaitre(blocAide);
        routineAide = null;
    }

    void MasquerAide()
    {
        if (blocAide == null || !blocAide.gameObject.activeSelf) return;
        if (routineAide != null) StopCoroutine(routineAide);
        routineAide = StartCoroutine(Disparaitre(blocAide));
    }

    // 1re attaque de l'entraînement : la gomme s'est figée au bon moment, on attend B3
    void AideAttaque() => MontrerAide($"<size=150%>{entrainement.aideAttaque}</size>", 0f);

    // Pop d'entrée (de tout petit à un peu trop grand, puis taille normale)
    IEnumerator Surgir(RectTransform r, float pic)
    {
        r.gameObject.SetActive(true);
        for (float t = 0f; t < 0.2f; t += Time.deltaTime) { r.localScale = Vector3.one * Mathf.Lerp(0.1f, pic, t / 0.2f); yield return null; }
        for (float t = 0f; t < 0.12f; t += Time.deltaTime) { r.localScale = Vector3.one * Mathf.Lerp(pic, 1f, t / 0.12f); yield return null; }
        r.localScale = Vector3.one;
    }

    // Petit gonflement puis il rétrécit jusqu'à disparaître
    IEnumerator Disparaitre(RectTransform r)
    {
        for (float t = 0f; t < 0.08f; t += Time.deltaTime) { r.localScale = Vector3.one * Mathf.Lerp(1f, 1.1f, t / 0.08f); yield return null; }
        for (float t = 0f; t < 0.16f; t += Time.deltaTime) { r.localScale = Vector3.one * Mathf.Lerp(1.1f, 0f, t / 0.16f); yield return null; }
        r.gameObject.SetActive(false);
        r.localScale = Vector3.one;
    }

    void Geste(Croupier.Geste g) { if (croupier != null) croupier.Faire(g); }

    // ---------- MISE ----------

    void EntrerMise()
    {
        etat = Etat.Mise;
        miseSurTable = pariSurTable = 0;
        Geste(Croupier.Geste.Inviter);   // mains ouvertes vers le joueur : à vous de miser
        TutoMise();   // 1re fois : les règles du blackjack, puis la mise
    }

    bool PariPossible => AvecGomme && session.TailleGomme > 0f;

    void UpdateMise(Vector2Int pas)
    {
        // Haut / bas : un jeton glisse du solde vers la mise (ou revient)
        if (pas.y != 0 && !AvecMise) { Refus(); pas.y = 0; }   // chapitre 1 : mise fixe
        if (pas.y > 0 && miseChoisie + valeurJeton <= miseMax) { miseChoisie += valeurJeton; JetonVole(SommetSolde, SommetMise, CouleurSolde); }
        else if (pas.y < 0 && miseChoisie > 0) { JetonVole(SommetMise, SommetSolde, pileMise != null ? pileMise.CouleurHaut : Color.white); miseChoisie -= valeurJeton; }
        else if (pas.x < 0 && Entrainement) { Recap(); return; }   // ◄ : revoir les règles (le ▼ reprend un jeton)
        miseChoisie = Mathf.Max(0, miseChoisie);
        memoMise = miseChoisie;

        if (Input.GetButtonDown(boutonRester)) { if (chapitre >= 0) OuvrirMenuChapitres(); else Retour(); return; }
        if (Input.GetButtonDown(boutonCarte))
        {
            if (miseChoisie <= 0) { Refus(); return; }   // pas de mise : non de la tête
            if (PariPossible && notifPari != null) EntrerPari();
            else { pariChoisi = 0; LancerMain(); }       // gomme absente : pas de pari
        }
    }

    // ---------- PARI (notification) ----------

    void EntrerPari()
    {
        etat = Etat.Pari;
        TutoPari();
        pariChoisi = Mathf.Clamp(memoPari, 0, pariMax);
        AfficherMontantPari();
        StartCoroutine(GlisserNotifPari(true));
    }

    void UpdatePari(Vector2Int pas)
    {
        if (notifEnMouvement) return;
        int avant = pariChoisi;
        if (pas.x > 0) pariChoisi = Mathf.Min(pariMax, pariChoisi + valeurJeton);
        else if (pas.x < 0) pariChoisi = Mathf.Max(0, pariChoisi - valeurJeton);
        if (pariChoisi != avant)
        {
            memoPari = pariChoisi;
            AfficherMontantPari();
            Sons.Jouer(Son.Clac);
            if (montantNotifPari != null) StartCoroutine(Pulsation(montantNotifPari));
        }
        else if (pas.x != 0) Sons.Jouer(Son.Refus);   // déjà au minimum / maximum

        if (Input.GetButtonDown(boutonCarte)) StartCoroutine(ValiderPari());
    }

    void AfficherMontantPari()
    {
        if (montantNotifPari == null) return;
        montantNotifPari.text = pariChoisi.ToString();
        montantNotifPari.color = pariChoisi > 0 ? new Color(0.85f, 0.6f, 1f) : new Color(0.55f, 0.55f, 0.55f);
    }

    IEnumerator ValiderPari()
    {
        if (montantNotifPari != null) StartCoroutine(Pulsation(montantNotifPari));
        Sons.Jouer(pariChoisi > 0 ? Son.Claque : Son.Clac);
        yield return GlisserNotifPari(false);
        LancerMain();
    }

    // Entrée : elle arrive de la droite et dépasse un peu avant de se caler (claque + petit tremblement).
    // Sortie : elle repart vers la gauche en accélérant.
    IEnumerator GlisserNotifPari(bool entree)
    {
        notifEnMouvement = true;
        Vector2 centre = notifPari.anchoredPosition;
        if (entree)
        {
            centre = PositionNotif;
            notifPari.gameObject.SetActive(true);
            notifPari.localScale = Vector3.one;
            if (routineEclatNotif != null) StopCoroutine(routineEclatNotif);
            routineEclatNotif = StartCoroutine(TournerEclat(eclatNotifPari, notifPari));
            Vector2 depart = centre + new Vector2(1500f, 0f);
            Sons.Jouer(Son.Clac);
            for (float t = 0f; t < 0.3f; t += Time.deltaTime)
            {
                notifPari.anchoredPosition = Vector2.LerpUnclamped(depart, centre, DepasserPuisCaler(t / 0.3f));
                yield return null;
            }
            notifPari.anchoredPosition = centre;
            Sons.Jouer(Son.Claque);
            StartCoroutine(Tremblement(0.7f, 0.6f));
            if (humeur != null) humeur.Exprimer(HumeurGomme.Expression.Rire, 0.6f);
        }
        else
        {
            Vector2 arrivee = centre - new Vector2(1500f, 0f);
            for (float t = 0f; t < 0.25f; t += Time.deltaTime)
            {
                float k = t / 0.25f;
                notifPari.anchoredPosition = Vector2.Lerp(centre, arrivee, k * k);
                yield return null;
            }
            notifPari.gameObject.SetActive(false);
            notifPari.anchoredPosition = centre;
            if (routineEclatNotif != null) StopCoroutine(routineEclatNotif);
            routineEclatNotif = null;
        }
        notifEnMouvement = false;
    }

    Vector2 positionNotif;
    bool positionNotifLue;
    Vector2 PositionNotif
    {
        get
        {
            if (!positionNotifLue) { positionNotif = notifPari.anchoredPosition; positionNotifLue = true; }
            return positionNotif;
        }
    }

    // 0 → 1 en dépassant un peu la cible, puis retour (easeOutBack)
    static float DepasserPuisCaler(float k)
    {
        k = Mathf.Clamp01(k) - 1f;
        const float s = 1.9f;
        return 1f + k * k * ((s + 1f) * k + s);
    }

    IEnumerator TournerEclat(Image[] eclat, RectTransform tant)
    {
        while (tant != null && tant.gameObject.activeSelf)
        {
            if (eclat != null)
                for (int i = 0; i < eclat.Length; i++)
                    if (eclat[i] != null) eclat[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, Time.time * 30f + i * 45f);
            yield return null;
        }
    }

    // Mise (et pari) payés, la main commence
    void LancerMain()
    {
        // Dette autorisée : on mise même sans les jetons
        // Refusé aussi quand le chrono de la partie est écoulé (plus de nouvelle main)
        if (!session.MiserADette(miseChoisie)) { etat = Etat.Mise; Refus(); return; }
        mainARegler = true;
        if (session is GameSession) GameSession.RetenirFin(this, true);   // tout de suite, sans attendre Update
        if (pariChoisi > 0) session.PayerADette(pariChoisi);
        misePlacee = miseSurTable = miseChoisie;
        pariSurTable = pariChoisi;
        aDouble = provoqueeCetteMain = bonusProvocationDonne = contreeCetteMain = subieCetteMain = false;
        DebuterMainGuidee();
        mainsChapitre++;
        prochainTic = Time.time + Random.Range(intervalleTicMin, intervalleTicMax);
        if (AvecSpeciales) session.Chauffer(NomMachine);   // la chauffe n'arrive qu'au chapitre 4
        AfficherRappelPari();
        StartCoroutine(Distribuer());
    }

    // Rappel du pari pendant la main : petite icône de la gomme + montant, dans un coin
    void AfficherRappelPari()
    {
        if (rappelPari == null) return;
        if (pariSurTable <= 0) { rappelPari.gameObject.SetActive(false); return; }
        if (texteRappelPari != null) { texteRappelPari.text = pariSurTable.ToString(); texteRappelPari.color = new Color(0.85f, 0.6f, 1f); }
        StartCoroutine(Surgir(rappelPari, 1.3f));
    }

    IEnumerator Distribuer()
    {
        etat = Etat.Distribution;
        Geste(Croupier.Geste.Distribuer);
        NouveauPaquet();
        // Une carte à la fois, avec une pause entre chaque
        Tirer(mainJoueur, ancreJoueur, false); yield return new WaitForSeconds(DelaiEntreCartes);
        Tirer(mainCroupier, ancreCroupier, false); yield return new WaitForSeconds(DelaiEntreCartes);
        Tirer(mainJoueur, ancreJoueur, false); yield return new WaitForSeconds(DelaiEntreCartes);
        Tirer(mainCroupier, ancreCroupier, true);
        yield return new WaitForSeconds(DureeGlisse + dureeRetournement);
        AfficherTotaux();

        // Spéciales de la donne (seulement côté joueur : celles du croupier sont retirées à la donne)
        foreach (Carte c in new List<Carte>(mainJoueur)) yield return ResoudreSpeciale(c);
        while (GommeOccupee) yield return null;

        TutoTotaux();   // main guidée (1re main de l'entraînement) : les totaux affichés
        // Blackjack d'entrée
        if (EstBlackjack(mainJoueur)) { StartCoroutine(TourCroupier()); yield break; }
        DebutDecision();
    }

    // ---------- JOUEUR ----------

    float TempsDecision() => Entrainement ? entrainement.tempsDecision
        : Mathf.Max(tempsDecisionMin, tempsDecisionBase - reductionParCranChaleur * Chaleur);

    // Le chrono ne démarre qu'ici : toutes les cartes sont posées
    void DebutDecision()
    {
        etat = Etat.Joueur;
        chronoTotal = chronoRestant = TempsDecision();
        Geste(Croupier.Geste.ATonTour);   // il désigne le joueur ; le chrono apparaît
        TutoDecision();
    }

    void UpdateJoueur(Vector2Int pas)
    {
        bool pause = occupe || GommeOccupee;    // chrono figé pendant une attaque (et les animations de spéciales)
        if (AvecChrono) AfficherChrono(pause);
        else if (blocChrono != null && blocChrono.activeSelf) blocChrono.SetActive(false);   // chapitres 1 à 3 : pas de chrono
        if (pause) return;                      // pendant une attaque, seule la pichenette (B3) compte

        if (AvecChrono) chronoRestant -= Time.deltaTime;
        if (AvecChrono && chronoRestant <= 0f)
        {
            // Trop lent : main levée du croupier, buzz, le chrono tremble ; on reste
            Geste(Croupier.Geste.Stop);
            Sons.Jouer(Son.Refus);
            if (blocChrono != null) StartCoroutine(Secouer(blocChrono.transform, 0.4f, 12f));
            StartCoroutine(TourCroupier());
            return;
        }

        if (Input.GetButtonDown(boutonCarte)) StartCoroutine(TirerJoueur(false));
        else if (Input.GetButtonDown(boutonRester)) StartCoroutine(TourCroupier());
        else if (Input.GetButtonDown(boutonProvoquer)) Provoquer();
        else if (pas.y > 0) VoirSuivante();
        else if (pas.x > 0) Doubler();          // joystick bas / gauche : rien
    }

    int dixiemesAffiches = int.MinValue;

    void AfficherChrono(bool pause)
    {
        if (blocChrono == null) return;
        if (!blocChrono.activeSelf) blocChrono.SetActive(true);
        float k = Mathf.Clamp01(chronoRestant / Mathf.Max(0.01f, chronoTotal));
        if (barreChrono != null && barreChrono.localScale.x != k) barreChrono.localScale = new Vector3(k, 1f, 1f);
        if (texteChrono != null)
        {
            // Le texte ne change qu'au dixième de seconde : on ne le réécrit qu'à ce moment-là
            int dixiemes = pause ? -1 : Mathf.RoundToInt(Mathf.Max(0f, chronoRestant) * 10f);
            if (dixiemes != dixiemesAffiches)
            {
                dixiemesAffiches = dixiemes;
                texteChrono.text = pause ? "<color=#AAAAAA>PAUSE</color>" : $"{dixiemes / 10f:0.0} s";
            }
            Color c = !pause && chronoRestant < 1f ? new Color(1f, 0.3f, 0.3f) : Color.white;
            if (texteChrono.color != c) texteChrono.color = c;
        }
    }

    IEnumerator TirerJoueur(bool apresDouble)
    {
        occupe = true;
        Geste(Croupier.Geste.Distribuer);
        Carte c = Tirer(mainJoueur, ancreJoueur, false);
        yield return new WaitForSeconds(DureeGlisse + dureeRetournement);   // on laisse voir la carte
        AfficherTotaux();
        yield return ResoudreSpeciale(c);
        if (c.speciale != Speciale.Gomme) ReactionGommeCarte(c);
        while (GommeOccupee) yield return null;
        occupe = false;

        int t = Total(mainJoueur);
        if (t > 21) { StartCoroutine(Fin(0, false, true)); yield break; }
        // À 21 on reste tout seul
        if (t == 21 || apresDouble) { StartCoroutine(TourCroupier()); yield break; }
        DebutDecision();
    }

    // ---------- AVANTAGES PAYANTS ----------

    bool VoirDispo => AvecMise && etat == Etat.Joueur && !occupe && !GommeOccupee && !apercuEnCours && paquet.Count > 0;
    bool DoublerDispo => AvecMise && etat == Etat.Joueur && !occupe && !GommeOccupee && mainJoueur.Count == 2 && !aDouble;

    void VoirSuivante()
    {
        if (!VoirDispo) return;
        Acheter(avantageSuivante, CoutVoirSuivante(misePlacee));
        StartCoroutine(Apercu(paquet[paquet.Count - 1]));
        chronoTotal = chronoRestant = TempsDecision();   // le temps de digérer l'info
        ProgresChapitre(Progres.Voir);
    }

    // Proportionnel à la mise (avant : 3 jetons quelle que soit la mise)
    int CoutVoirSuivante(int mise) => Mathf.Max(coutVoirSuivanteMin, Mathf.RoundToInt(coutVoirSuivantePartMise * mise));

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
        ProgresChapitre(Progres.Doubler);
        if (pileMise != null && pileMise.etiquette != null) StartCoroutine(Pulsation(pileMise.etiquette));   // "MISE 20 x2"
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

    int cleAvantages = int.MinValue;

    void MettreAJourAvantages()
    {
        // Les deux lignes ne sont reconstruites (chaînes, mise en page TMP) que si quelque chose a changé
        int prixDouble = etat == Etat.Mise ? miseChoisie : misePlacee;
        int prixVoir = CoutVoirSuivante(prixDouble);
        int cle = (VoirDispo ? 1 : 0) | (DoublerDispo ? 2 : 0) | ((prixDouble & 0x3FF) << 2) | ((prixVoir & 0x3FF) << 12);
        if (cle == cleAvantages) return;
        cleAvantages = cle;
        Ligne(avantageSuivante, $"▲ Carte suivante <color=#F2CC4E>({prixVoir})</color>", VoirDispo);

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
            if (reserveFlammes == null) reserveFlammes = new Reserve(() => CreerFlamme(fond), fond);
            RectTransform rt = reserveFlammes.Prendre().GetComponent<RectTransform>();
            rt.SetParent(fond, false);
            rt.localScale = Vector3.one;
            rt.anchorMin = rt.anchorMax = new Vector2(Random.Range(0.05f, 0.95f), 0.5f);
            rt.sizeDelta = new Vector2(Random.Range(10f, 18f), Random.Range(14f, 24f));
            rt.anchoredPosition = Vector2.zero;
            rt.localRotation = Quaternion.Euler(0f, 0f, 45f);
            rt.GetComponent<Image>().color = Random.value < 0.5f ? new Color(1f, 0.55f, 0.1f) : new Color(1f, 0.85f, 0.2f);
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
        foreach (RectTransform f in flammes) reserveFlammes.Rendre(f.gameObject);
    }

    static GameObject CreerFlamme(Transform fond)
    {
        GameObject g = new GameObject("Flamme", typeof(RectTransform));
        g.transform.SetParent(fond, false);
        Image im = g.AddComponent<Image>();
        im.raycastTarget = false;
        return g;
    }

    // ---------- GOMME ----------

    // Après une carte tirée par le joueur : explosion si elle est furieuse, sinon attaque au hasard,
    // sinon elle s'énerve un peu plus
    void ReactionGommeCarte(Carte c)
    {
        if (!AvecGomme) return;   // chapitres 1 et 2 : pas de gomme
        if (humeur != null && humeur.Furieuse) { LancerAttaque(c, true); return; }
        float chance = chanceGommeBase + 0.3f * Mathf.Clamp01(misePlacee / (float)Mathf.Max(1, miseMax)) + 0.07f * Chaleur
                       + session.BonusChanceGomme + (humeur != null ? humeur.BonusChance : 0f);
        chance = Mathf.Min(chance, chanceGommeMax);   // bug B5 : plafond
        if (Entrainement) chance *= entrainement.facteurChanceAttaque;
        // Chapitre de la gomme : elle attaque à la 1re carte, puis souvent (il faut la contrer pour finir)
        if (chapitre == ChapGomme) chance = attaquesChapitre == 0 ? 1f : Mathf.Max(chance, 0.6f);
        if (Random.value < chance) LancerAttaque(c, false);
        else if (humeur != null) humeur.CarteTiree();
    }

    void LancerAttaque(Carte cibleJoueur, bool explosion)
    {
        if (!AvecGomme || gomme.Occupee) return;
        // Rien à effacer qui ne sauverait pas le joueur d'un dépassement : elle n'attaque pas
        if (ChoisirCible(cibleJoueur) == null)
        {
            bloqueAttaqueJusqua = Time.time + 0.5f;   // l'explosion ne réessaie pas à chaque image
            return;
        }
        // Tutoriel, avant qu'elle ne bouge (si elle peut vraiment attaquer)
        if (session.TailleGomme > 0f && session.EffetTour != Partie.Effet.Museliere) TutoAttaque(explosion);
        reexplosionALaCarte = false;
        float facteur = explosion && humeur != null ? humeur.facteurAlerteExplosion : 1f;
        if (Entrainement)
        {
            facteur *= entrainement.facteurAlerteGomme;
            // 1re attaque : elle se figera au moment de la pichenette, avec "B3 !" (une fois au chapitre de la gomme,
            // ou une fois par entraînement sans chapitres)
            if (chapitre == ChapGomme ? attaquesChapitre == 0 && TutoPossible : chapitre < 0 && session.PremiereVisite("aide.attaque"))
                gomme.figerPourAide = true;
        }
        attaquesChapitre++;
        gomme.Attaquer(
            () =>
            {
                subieCetteMain = true;     // pari perdu (même si aucune carte n'a pu être effacée)
                Effacer(cibleJoueur, explosion);
                if (humeur != null) humeur.Calmer();
            },
            () =>
            {
                contreeCetteMain = true;   // pari gagné, sauf si elle réussit une autre attaque
                ProgresChapitre(Progres.Contre);
                if (humeur != null) humeur.Monter();         // une pichenette l'énerve
                if (explosion) reexplosionALaCarte = true;   // furieuse : elle réexplosera à la carte suivante
                if (provoqueeCetteMain && !bonusProvocationDonne && bonusProvocation > 0)
                {
                    bonusProvocationDonne = true;
                    session.Encaisser(bonusProvocation);
                    JetonsVolent(SommetRack, SommetSolde, bonusProvocation, couleurJetonsMaison);
                    MontrerGain($"+{bonusProvocation}", new Color(1f, 0.62f, 0.85f));
                    LancerFlash(new Color(1f, 0.62f, 0.85f, 0.35f));
                }
            },
            null, facteur);   // aucune annonce : elle ne parle plus, l'explosion se voit et s'entend
    }

    // Appelé au moment où elle frappe : une carte du joueur, ou une du croupier (voir ChoisirCible)
    void Effacer(Carte cibleJoueur, bool explosion)
    {
        Carte cible = ChoisirCible(cibleJoueur);

        if (explosion)
        {
            // Effet plus gros : tremblement fort, flash rouge, "gros son" (3 sons superposés)
            StartCoroutine(Tremblement(multiplicateurTremblementExplosion, 1.6f));
            LancerFlash(couleurFlashExplosion);
            Sons.Jouer(Son.Explosion);
            Sons.Jouer(Son.Grogne);
        }
        if (cible == null || cible.go == null) return;

        bool chezJoueur = mainJoueur.Contains(cible);
        List<Carte> main = chezJoueur ? mainJoueur : mainCroupier;
        int avant = Total(main);
        cible.effacee = true;
        BaisserTotal(chezJoueur, avant, Total(main));   // le total descend en s'animant
        if (chezJoueur) TutoEffacee();
        Vector3 pos = cible.go.transform.position;
        StartCoroutine(Eclair(gomme.transform.position, pos, couleurEclair));
        StartCoroutine(Miettes(pos, gomme.couleurNormale, explosion ? miettesExplosion : 10));
        StartCoroutine(Coup(cible));
        if (!explosion) StartCoroutine(Tremblement(1f, 1f));
        AfficherCarte(cible);
    }

    // ---------- Quelle carte effacer ----------

    // Total de la main si cette carte ne comptait plus
    int TotalSans(List<Carte> main, Carte sans)
    {
        bool e = sans.effacee;
        sans.effacee = true;
        int t = Total(main);
        sans.effacee = e;
        return t;
    }

    // Jamais une carte qui ferait passer le joueur de "plus de 21" à "21 ou moins"
    bool SauveraitLeJoueur(Carte c) => Total(mainJoueur) > 21 && TotalSans(mainJoueur, c) <= 21;

    // null : rien à effacer (elle n'attaque pas)
    Carte ChoisirCible(Carte cibleJoueur)
    {
        List<Carte> joueur = mainJoueur.FindAll(k => !k.effacee && k.Visible && !SauveraitLeJoueur(k));
        List<Carte> croupier = mainCroupier.FindAll(k => !k.effacee && k.Visible);

        if (!effacementMalin)
        {
            // Au hasard (comme avant), sauf une carte qui sauverait le joueur
            if (croupier.Count > 0 && (joueur.Count == 0 || Random.value < chanceEffacerCroupier))
                return croupier[Random.Range(0, croupier.Count)];
            if (cibleJoueur != null && joueur.Contains(cibleJoueur)) return cibleJoueur;
            return joueur.Count > 0 ? joueur[Random.Range(0, joueur.Count)] : null;
        }

        // Croupier : seulement quand ça l'avantage, c'est-à-dire quand ça lui évite de sauter
        // (effacer une de ses cartes sinon ferait baisser son total : ce serait aider le joueur)
        Carte pourCroupier = MeilleureCroupier(croupier);
        if (pourCroupier != null && Total(mainCroupier) > 21 && TotalSans(mainCroupier, pourCroupier) <= 21) return pourCroupier;

        // Joueur : la carte dont la disparition fait le plus baisser son total
        Carte pire = null;
        int baisseMax = int.MinValue, avant = Total(mainJoueur);
        foreach (Carte c in joueur)
        {
            int baisse = avant - TotalSans(mainJoueur, c);
            if (baisse > baisseMax) { baisseMax = baisse; pire = c; }
        }
        return pire;
    }

    // Croupier : le meilleur total qui lui reste (21 ou moins, le plus haut ; s'il saute quoi qu'il arrive, le plus bas)
    Carte MeilleureCroupier(List<Carte> candidates)
    {
        Carte meilleure = null;
        int score = int.MinValue;
        foreach (Carte c in candidates)
        {
            int t = TotalSans(mainCroupier, c);
            int s = t <= 21 ? t : -t;
            if (s > score) { score = s; meilleure = c; }
        }
        return meilleure;
    }

    // ---------- Total qui descend après un effacement ----------

    int baisseJoueur, baisseCroupier;                    // ce que l'effacement vient de retirer (affiché "-7")
    float valeurAnimJoueur = -1f, valeurAnimCroupier = -1f; // < 0 : pas d'animation, on affiche le vrai total
    Coroutine routineBaisseJoueur, routineBaisseCroupier;

    void BaisserTotal(bool joueur, int avant, int apres)
    {
        if (apres >= avant) { AfficherTotaux(); return; }
        if (joueur) { if (routineBaisseJoueur != null) StopCoroutine(routineBaisseJoueur); routineBaisseJoueur = StartCoroutine(RoutineBaisse(true, avant, apres)); }
        else { if (routineBaisseCroupier != null) StopCoroutine(routineBaisseCroupier); routineBaisseCroupier = StartCoroutine(RoutineBaisse(false, avant, apres)); }
    }

    IEnumerator RoutineBaisse(bool joueur, int avant, int apres)
    {
        if (joueur) baisseJoueur = avant - apres; else baisseCroupier = avant - apres;
        TMP_Text t = joueur ? totalJoueur : totalCroupier;
        if (t != null) StartCoroutine(Pulsation(t));
        float d = Mathf.Max(0.05f, dureeBaisseTotal);
        for (float k = 0f; k < d; k += Time.deltaTime)
        {
            float v = Mathf.Lerp(avant, apres, k / d);
            if (joueur) valeurAnimJoueur = v; else valeurAnimCroupier = v;
            AfficherTotaux();
            yield return null;
        }
        if (joueur) valeurAnimJoueur = -1f; else valeurAnimCroupier = -1f;
        AfficherTotaux();
        yield return new WaitForSeconds(1.2f);   // le "-7" reste un peu, puis disparaît
        if (joueur) { baisseJoueur = 0; routineBaisseJoueur = null; } else { baisseCroupier = 0; routineBaisseCroupier = null; }
        AfficherTotaux();
    }

    // ---------- CARTES SPÉCIALES ----------

    IEnumerator ResoudreSpeciale(Carte c)
    {
        TutoSpeciale(c.speciale);
        if (c.speciale != Speciale.Aucune && specialesVues.Add(c.speciale)) ProgresChapitre(Progres.Speciale);
        switch (c.speciale)
        {
            case Speciale.Doree:
                if (!mainJoueur.Contains(c) || c.go == null) break;
                // Elle brille : paillettes dorées, sursaut, petit flash doré
                StartCoroutine(Miettes(c.go.transform.position, couleurDoree, 16));
                StartCoroutine(Coup(c));
                LancerFlash(couleurFlashAchat);
                yield return new WaitForSeconds(dureeMessageSpeciale);
                break;
            case Speciale.Gomme:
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
        Geste(Croupier.Geste.Jouer);

        Carte cachee = mainCroupier[1];
        cachee.cachee = false;
        yield return Retourner(cachee);
        AfficherTotaux();
        TutoTourCroupier();
        yield return new WaitForSeconds(DelaiCroupier);

        bool bjJoueur = EstBlackjack(mainJoueur);
        while (true)
        {
            while (GommeOccupee) yield return null;
            if (Total(mainCroupier) >= 17 || bjJoueur || Total(mainJoueur) > 21) break;
            Carte c = Tirer(mainCroupier, ancreCroupier, false);
            yield return new WaitForSeconds(DureeGlisse + dureeRetournement);
            AfficherTotaux();
            yield return ResoudreSpeciale(c);      // carte gomme / miroir valent aussi côté croupier
            if (humeur != null && AvecGomme && humeur.Furieuse && !GommeOccupee) LancerAttaque(null, true);
            else if (humeur != null && AvecGomme) humeur.CarteTiree();
            while (GommeOccupee) yield return null;
            yield return new WaitForSeconds(DelaiCroupier);
        }

        int j = Total(mainJoueur), cr = Total(mainCroupier);
        bool bjCroupier = EstBlackjack(mainCroupier);

        if (j > 21) yield return Fin(0, false, true);
        else if (bjJoueur && bjCroupier) yield return Fin(misePlacee);
        else if (bjJoueur) yield return Fin(misePlacee * 5 / 2, true);
        else if (cr > 21) yield return Fin(misePlacee * 2);
        else if (j > cr) yield return Fin(misePlacee * 2);
        else if (j == cr && !bjCroupier) yield return Fin(misePlacee);
        else yield return Fin(0);
    }

    // gainBrut : ce que la table rend (mise comprise). 0 = perdu.
    // Aucun message : flash, jetons, son, geste du croupier, et UN mot géant qui reste jusqu'à B1.
    IEnumerator Fin(int gainBrut, bool blackjack = false, bool saute = false)
    {
        etat = Etat.Resultat;
        while (GommeOccupee) yield return null;

        // On retourne la carte cachée du croupier (les cartes effacées restent vierges : elles ne comptent plus)
        foreach (Carte k in mainJoueur) Devoiler(k);
        foreach (Carte k in mainCroupier) Devoiler(k);
        AfficherTotaux();
        ReglerPari();   // réglé à part, avant la victoire (qui peut déclencher une autre attaque)

        if (gainBrut > misePlacee)
        {
            bool doree = mainJoueur.Exists(k => k.speciale == Speciale.Doree);
            int gain;   // ce que la table rend, mise comprise
            if (multiplicateurSurGainNet)
            {
                // La mise revient telle quelle ; seul le gain net est multiplié (série, roue, carte dorée)
                int net = session.GainAvecEffets((gainBrut - misePlacee) * Multiplicateur);
                if (doree) net *= multiplicateurDoree;
                gain = misePlacee + net;
            }
            else
            {
                gain = session.GainAvecEffets(gainBrut * Multiplicateur);   // ancien calcul (mise comprise)
                if (doree) gain *= multiplicateurDoree;
            }
            session.Encaisser(gain);
            session.Victoire();          // son de victoire
            // Le chiffre affiché est le bénéfice de la main (la perte affiche déjà -mise)
            string chiffre = $"+{gain - misePlacee}" + (doree ? $" <size=60%>x{multiplicateurDoree}</size>" : "");
            if (blackjack)
            {
                Geste(Croupier.Geste.Blackjack);
                AfficherResultat(motBlackjack, couleurGagne, chiffre, true);
                StartCoroutine(EffetBlackjack());
            }
            else
            {
                Geste(Croupier.Geste.Paie);
                AfficherResultat(motGagne, couleurGagne, chiffre, false);
                LancerFlash(couleurFlash);   // grand flash doré
            }
            // Les jetons de la maison volent vers le joueur, puis la mise lui revient
            JetonsVolent(SommetRack, SommetSolde, gain - misePlacee, couleurJetonsMaison);
            JetonsVolent(SommetMise, SommetSolde, misePlacee, CouleurSolde, 0.3f);
        }
        else if (gainBrut == misePlacee)
        {
            session.Encaisser(gainBrut);
            Sons.Jouer(Son.Egalite);
            Geste(Croupier.Geste.Egalite);
            AfficherResultat(motEgalite, couleurEgalite, "", false);
            LancerFlash(couleurFlashEgalite);
            JetonsVolent(SommetMise, SommetSolde, misePlacee, CouleurSolde);   // les jetons reviennent
        }
        else
        {
            session.Defaite(misePlacee);  // son de défaite
            LancerFlash(couleurFlashPerdu);
            if (saute)
            {
                // Les cartes du joueur tremblent puis s'effondrent ; grosse icône BUST
                Sons.Jouer(Son.Bust);
                Geste(Croupier.Geste.Bust);
                AfficherResultat(motBust, couleurPerdu, $"-{misePlacee}", true);
                StartCoroutine(Effondrer(new List<Carte>(mainJoueur)));
            }
            else
            {
                Geste(Croupier.Geste.Ramasse);
                AfficherResultat(motPerdu, couleurPerdu, $"-{misePlacee}", false);
            }
            // La mise est aspirée vers le croupier
            StartCoroutine(Aspirer(SommetMise, croupier != null ? croupier.PointJetons : SommetRack, misePlacee, CouleurSolde));
        }
        miseSurTable = 0;
        mainARegler = false;   // main réglée : si le chrono est écoulé, la partie peut se terminer

        TutoFinDeMain(gainBrut, blackjack, saute);   // main guidée : pourquoi gagné / perdu ; puis série, dette...
        if (gainBrut > misePlacee) ProgresChapitre(Progres.Victoire);
        VerifierChapitre();   // objectif atteint : CHAPITRE TERMINÉ, puis retour au menu

        // On attend que le joueur appuie sur B1 (voir Update)
        if (retourAuCasinoApresTour) { yield return new WaitForSeconds(2f); if (session.EnCours) Retour(); }
    }

    void Rejouer()
    {
        NettoyerTable();
        EntrerMise();
    }

    // Les cartes retournent dans la réserve, plus de résultat ni d'animation de total
    void NettoyerTable()
    {
        foreach (Carte c in cartesSurTable) RendreCarte(c);
        cartesSurTable.Clear();
        mainJoueur.Clear();
        mainCroupier.Clear();
        // Plus d'animation de total en cours
        if (routineBaisseJoueur != null) StopCoroutine(routineBaisseJoueur);
        if (routineBaisseCroupier != null) StopCoroutine(routineBaisseCroupier);
        routineBaisseJoueur = routineBaisseCroupier = null;
        baisseJoueur = baisseCroupier = 0;
        valeurAnimJoueur = valeurAnimCroupier = -1f;
        MasquerResultat();
        if (rappelPari != null) rappelPari.gameObject.SetActive(false);
        AfficherTotaux();
    }

    // Mauvaise demande (pas de mise, gomme absente...) : non de la tête + buzz
    void Refus()
    {
        Geste(Croupier.Geste.Refuser);
        Sons.Jouer(Son.Refus);
    }

    void Devoiler(Carte k)
    {
        bool changeait = k.cachee;
        k.cachee = false;
        if (changeait) StartCoroutine(Retourner(k)); else AfficherCarte(k);
    }

    // Retour à la salle (B2 sur l'écran de mise). L'entraînement continue dans la salle (il s'arrête au hub).
    void Retour()
    {
        etat = Etat.Resultat;
        SceneManager.LoadScene(session != null ? session.sceneHub : "Casino");
    }

    // ---------- Affichage permanent ----------

    string LigneAide()
    {
        if (GommeOccupee) return "<color=#FF5050><b>B3 : PICHENETTE !</b></color>";
        switch (etat)
        {
            case Etat.Titre: return "";
            case Etat.Commandes: return "B1 : jouer";
            case Etat.Chapitres: return "";
            case Etat.Mise:
                string b2 = chapitre >= 0 ? "B2 menu des chapitres" : Entrainement ? "B2 retour à la salle" : "B2 quitter";
                if (!AvecMise) return $"B1 distribuer <color=#8C8C8C>(mise fixe : {miseChoisie})</color>   ·   ◄ revoir les règles   ·   {b2}";
                return Entrainement ? $"▲▼ jetons de mise   ·   B1 valider   ·   ◄ revoir les règles   ·   {b2}"
                                    : $"▲▼ jetons de mise   ·   B1 valider   ·   {b2}";
            case Etat.Pari: return $"◄► pari : tu la CONTRES pendant la main ? x{multiplicateurPari}   <color=#8C8C8C>elle efface = perdu · pas d'attaque = remboursé</color>   ·   B1 valider";
            case Etat.Joueur:
                if (!AvecGomme) return AvecMise ? "B1 carte   ·   B2 rester   ·   joystick : avantages (à gauche)" : "B1 carte   ·   B2 rester";
                string b3 = PeutProvoquer ? "B3 provoquer la gomme" : "<color=#8C8C8C>B3 (déjà provoquée)</color>";
                return $"B1 carte   ·   B2 rester   ·   {b3}   ·   joystick : avantages (à gauche)";
            case Etat.Resultat: return "B1 : rejouer";
            default: return AvecGomme ? "<color=#AAAAAA>B3 : pichenette si elle attaque</color>" : "";
        }
    }

    int secAffichee = int.MinValue, jetonsAffiches = int.MinValue, multAffiche = int.MinValue, effetAffiche = int.MinValue;
    int niveauChauffeAffiche = -1;

    void MettreAJourBarreHaut()
    {
        Partie s = session != null ? session : Partie.Active;
        if (s == null)
        {
            // Écran titre avant toute partie : barre vide
            Ecrire(texteChronoPartie, "");
            Ecrire(texteSolde, "");
            Ecrire(texteMultiplicateur, "");
            Ecrire(texteEffet, "");
            secAffichee = jetonsAffiches = multAffiche = effetAffiche = int.MinValue;
            return;
        }
        // Chaque texte n'est réécrit que si sa valeur a changé (avant : 4 chaînes neuves et 4 mises en page par image)
        if (texteChronoPartie != null)
        {
            int sec = s is GameSession g ? (g.TempsEcoule ? -2 : Mathf.CeilToInt(g.TempsRestant)) : -1;   // -1 : entraînement
            if (sec != secAffichee)
            {
                secAffichee = sec;
                if (sec == -2)
                {
                    texteChronoPartie.text = "<size=70%>DERNIÈRE MAIN</size>";   // chrono écoulé, la main se termine
                    texteChronoPartie.color = new Color(1f, 0.25f, 0.25f);
                }
                else if (sec >= 0)
                {
                    texteChronoPartie.text = $"{sec / 60}:{sec % 60:00}";
                    texteChronoPartie.color = sec <= 15 ? new Color(1f, 0.25f, 0.25f) : new Color(0.95f, 0.91f, 0.85f);
                }
                else
                {
                    texteChronoPartie.text = "<size=70%>TEMPS ILLIMITÉ</size>";   // entraînement
                    texteChronoPartie.color = new Color(0.37f, 0.89f, 1f);
                }
            }
        }
        if (texteSolde != null && s.Jetons != jetonsAffiches)
        {
            jetonsAffiches = s.Jetons;
            texteSolde.text = s.Entrainement ? $"{s.Jetons} jetons <size=60%>(fictifs)</size>" : $"{s.Jetons} jetons";
            texteSolde.color = s.Jetons < 0 ? new Color(1f, 0.25f, 0.25f) : new Color(0.95f, 0.80f, 0.30f);
        }
        int mult = s == session ? Multiplicateur : s.Multiplicateur;
        if (texteMultiplicateur != null && mult != multAffiche)
        {
            multAffiche = mult;
            texteMultiplicateur.text = $"x{mult}";
            texteMultiplicateur.color = mult > 1 ? new Color(1f, 0.5f, 0f) : new Color(0.95f, 0.91f, 0.85f);
        }
        float chaleur = s == session ? Chaleur : s.Chaleur(NomMachine);
        if (jaugeChauffe != null)
        {
            float k = Mathf.Clamp01(chaleur / Mathf.Max(1f, s.chauffeMax));
            // Uniquement si la chauffe a bougé : modifier l'interface fait recalculer son canvas
            if (jaugeChauffe.rectTransform.localScale.x != k)
            {
                jaugeChauffe.rectTransform.localScale = new Vector3(k, 1f, 1f);
                jaugeChauffe.color = Color.Lerp(new Color(0.4f, 0.85f, 0.4f), new Color(1f, 0.15f, 0.1f), k);
            }
        }
        int niveauChauffe = chaleur >= seuilBrulante ? 3 : chaleur >= seuilChaude ? 2 : chaleur >= seuilTiede ? 1 : 0;
        if (niveauChauffe >= 1 && s == session) TutoChauffe();
        if (texteChauffe != null && niveauChauffe != niveauChauffeAffiche)
        {
            niveauChauffeAffiche = niveauChauffe;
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
        GameSession.Effet e = s.ToursEffet > 0 ? s.EffetEnAttente : s.EffetTour;
        if (texteEffet != null && (int)e != effetAffiche)
        {
            effetAffiche = (int)e;
            string couleur = GameSession.EstBonus(e) ? "#66FF66" : "#FF5A5A";
            texteEffet.text = e == GameSession.Effet.Aucun ? "" : $"<color={couleur}>{GameSession.NomEffet(e)}</color>";
        }
    }

    void MettreAJourPiles()
    {
        bool enMise = etat == Etat.Mise || etat == Etat.Pari || etat == Etat.Titre || etat == Etat.Commandes;
        if (session == null)
        {
            // Écran titre avant toute partie : piles vides
            if (pileSolde != null) pileSolde.Afficher(0, "");
            if (pileMise != null) pileMise.Afficher(0, "");
            return;
        }
        int mise = enMise ? miseChoisie : miseSurTable;
        // En phase de mise, les jetons poussés (et le pari en cours de choix) ont quitté la pile de solde
        int solde = session.Jetons - (enMise ? miseChoisie + (etat == Etat.Pari ? pariChoisi : 0) : 0);
        if (pileSolde != null) pileSolde.Afficher(solde, solde < 0 ? $"DETTE {solde}" : $"SOLDE {solde}");
        if (pileMise != null)
        {
            string credit = enMise && solde < 0 ? "\n<size=70%><color=#FF5050>à crédit</color></size>" : "";
            pileMise.Afficher(mise, mise == 0 ? "" : $"MISE {mise}" + (aDouble && !enMise ? " <color=#FF8800>x2</color>" : "") + credit);
        }
    }

    // Pari « je vais la contrer », réglé en fin de main, indépendamment du blackjack.
    // Perdu si elle a réussi une attaque (même si on l'a contrée une autre fois), gagné si on l'a contrée,
    // remboursé si elle n'a pas attaqué. Le rappel (coin haut gauche) affiche PARI GAGNÉ / PERDU / REMBOURSÉ.
    void ReglerPari()
    {
        if (pariSurTable <= 0) return;
        int p = pariSurTable;
        pariSurTable = 0;
        if (subieCetteMain)
        {
            EcrireRappelPari("PARI PERDU", $"-{p}", new Color(1f, 0.38f, 0.38f));
            if (rappelPari != null) StartCoroutine(Secouer(rappelPari, 0.45f, 14f));     // il tremble
            if (humeur != null) humeur.Exprimer(HumeurGomme.Expression.Rire, 0.8f);
        }
        else if (contreeCetteMain)
        {
            int g = p * Mathf.Max(1, multiplicateurPari);
            session.Encaisser(g);
            JetonsVolent(SommetRack, SommetSolde, g, couleurPari);
            EcrireRappelPari("PARI GAGNÉ", $"+{g - p}", new Color(0.49f, 1f, 0.6f));
            if (rappelPari != null) StartCoroutine(Surgir(rappelPari, 1.6f));   // il regonfle
            if (humeur != null) humeur.Exprimer(HumeurGomme.Expression.Grimace, 0.8f);
        }
        else
        {
            session.Encaisser(p);   // elle n'a pas attaqué : la mise du pari revient
            JetonsVolent(SommetRack, SommetSolde, p, couleurPari);
            EcrireRappelPari("PARI REMBOURSÉ", $"{p}", new Color(0.85f, 0.85f, 0.9f));
            if (rappelPari != null) StartCoroutine(Surgir(rappelPari, 1.2f));
        }
    }

    void EcrireRappelPari(string mot, string chiffre, Color couleur)
    {
        if (texteRappelPari == null) return;
        texteRappelPari.text = $"<size=45%>{mot}</size>\n{chiffre}";
        texteRappelPari.color = couleur;
    }

    // La scène a été construite avec un rappel étroit (montant seul) et « PARI ? » dans la notification :
    // on élargit le rappel pour « PARI REMBOURSÉ » et on écrit le mot du pari « je vais la contrer ».
    void PreparerAffichagePari()
    {
        if (motNotifPari == null && notifPari != null)
        {
            Transform t = notifPari.Find("Cadre/Mot");
            if (t != null) motNotifPari = t.GetComponent<TMP_Text>();
        }
        if (motNotifPari != null && !string.IsNullOrEmpty(texteNotifPari)) motNotifPari.text = texteNotifPari;

        if (rappelPari == null || largeurRappelPari <= rappelPari.sizeDelta.x) return;
        float w = largeurRappelPari, h = rappelPari.sizeDelta.y;
        rappelPari.sizeDelta = new Vector2(w, h);   // ancré en haut à gauche : il s'élargit vers la droite
        if (rappelPari.Find("Cadre") is RectTransform cadre)
        {
            cadre.sizeDelta = new Vector2(w, h);
            if (cadre.Find("Fond") is RectTransform fond) fond.sizeDelta = new Vector2(w - 10f, h - 10f);
            if (cadre.Find("Gomme") is RectTransform icone) icone.anchoredPosition = new Vector2(-w / 2f + 50f, icone.anchoredPosition.y);
        }
        if (texteRappelPari != null)
        {
            RectTransform rt = texteRappelPari.rectTransform;
            rt.sizeDelta = new Vector2(w - 120f, rt.sizeDelta.y);
            rt.anchoredPosition = new Vector2(50f, rt.anchoredPosition.y);
        }
    }

    // ---------- Provocation ----------

    bool PeutProvoquer => AvecGomme && session.TailleGomme > 0f && Time.time >= prochaineProvocation
                          && !(uneProvocationParMain && provoqueeCetteMain);

    // Petite pichenette hors attaque : elle monte d'un palier. Contrer ensuite une attaque = bonus.
    void Provoquer()
    {
        if (!PeutProvoquer) return;
        provoqueeCetteMain = true;
        prochaineProvocation = Time.time + delaiProvocation;
        bloqueAttaqueJusqua = Time.time + 1f;   // pas d'explosion dans la foulée (B3 serait compté "trop tôt")
        Sons.Jouer(Son.Pichenette);
        // Pas de réplique : elle sursaute, grimace et grogne, puis monte d'un palier
        if (humeur != null)
        {
            humeur.Monter();
            humeur.Sursaut();
            humeur.Exprimer(HumeurGomme.Expression.Grimace, 0.6f);
        }
        Sons.Jouer(Son.Grogne);
    }

    // ---------- Le tic du croupier ----------

    // Carte cachée forte (10, figure ou As) : de temps en temps, elle frémit et accroche la lumière
    void MettreAJourTic()
    {
        if (!ticActif || intensiteTic <= 0f || mainCroupier.Count < 2) return;
        if (etat != Etat.Joueur && etat != Etat.Distribution) return;
        Carte c = mainCroupier[1];
        if (!c.cachee || c.effacee || !c.montree || c.go == null || !(c.rang == 1 || c.rang >= 10)) return;
        if (Time.time < prochainTic) return;
        prochainTic = Time.time + Random.Range(intervalleTicMin, intervalleTicMax);
        StartCoroutine(Tic(c));
    }

    IEnumerator Tic(Carte c)
    {
        float d = 0.3f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            if (c.go == null || !c.cachee) yield break;
            float k = t / d;
            c.go.transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(k * Mathf.PI * 6f) * 3f * intensiteTic * (1f - k));
            Palette.Teinter(c.rend, Color.Lerp(couleurDos, Color.white, 0.3f * intensiteTic * Mathf.Sin(k * Mathf.PI)));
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
        ForcerSpecialeChapitre();   // chapitre 4 : une carte spéciale pas encore vue, dès la donne
    }

    Speciale TirerSpeciale()
    {
        if (!AvecSpeciales) return Speciale.Aucune;   // chapitres 1 à 3 : cartes normales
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
        cartesSurTable.Add(c);
        main.Add(c);
        AfficherCarte(c);
        StartCoroutine(Glisser(c, new Vector3((main.Count - 1) * ecartCartes, 0f, 0f)));
        Sons.Jouer(Son.Clac);
        return c;
    }

    // Une carte de la réserve, posée en "positionMonde" (le visuel garde fond, liseré et texte d'une main à l'autre)
    void CreerVisuel(Carte c, Transform parent, Vector3 positionMonde)
    {
        GameObject go = reserveCartes.Prendre();
        go.name = "Carte";
        go.transform.SetParent(parent, false);
        go.transform.position = positionMonde;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = tailleCarte;
        c.go = go;
        c.rend = go.GetComponent<Renderer>();
        c.cadre = go.transform.GetChild(0).GetComponent<Renderer>();
        c.texte = go.transform.GetChild(1).GetComponent<TextMeshPro>();
        c.montree = false;
    }

    // La carte retourne dans la réserve ; ses animations en cours s'arrêtent d'elles-mêmes (c.go == null)
    void RendreCarte(Carte c)
    {
        if (c == null || c.go == null) return;
        reserveCartes.Rendre(c.go);
        c.go = null;
        c.rend = c.cadre = null;
        c.texte = null;
    }

    void CreerReserves()
    {
        Transform rangement = new GameObject("Réserve (cartes, miettes, éclairs)").transform;
        reserveCartes = new Reserve(CreerCarteVisuelle, rangement);
        reserveCartes.Prechauffer(cartesPrechauffees);
        reserveMiettes = new Reserve(() =>
        {
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = "Miette";
            return g;
        }, rangement);
        reserveMiettes.Prechauffer(miettesPrechauffees);
        reserveEclairs = new Reserve(() =>
        {
            GameObject g = new GameObject("Éclair");
            LineRenderer lr = g.AddComponent<LineRenderer>();
            lr.sharedMaterial = materielEclair;
            lr.useWorldSpace = true;
            lr.positionCount = 12;
            lr.startWidth = 0.09f;
            lr.endWidth = 0.04f;
            return g;
        }, rangement);
        reserveEclairs.Prechauffer(2);
        if (jaugeChauffe != null && jaugeChauffe.rectTransform.parent != null)
        {
            Transform fond = jaugeChauffe.rectTransform.parent;
            reserveFlammes = new Reserve(() => CreerFlamme(fond), fond);
            reserveFlammes.Prechauffer(10);
        }
    }

    // Visuel d'une carte : un cube (fond), le liseré des cartes spéciales (enfant 0) et le texte (enfant 1)
    GameObject CreerCarteVisuelle()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.name = "Carte";
        go.transform.localScale = tailleCarte;

        // Liseré des cartes spéciales : un cube un peu plus grand, juste derrière
        GameObject cadre = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(cadre.GetComponent<Collider>());
        cadre.name = "Liseré";
        cadre.transform.SetParent(go.transform, false);
        cadre.transform.localPosition = new Vector3(0f, 0f, 0.4f);
        cadre.transform.localScale = new Vector3(1.1f, 1.08f, 0.5f);
        cadre.GetComponent<Renderer>().enabled = false;

        GameObject t = new GameObject("Valeur");
        t.transform.SetParent(go.transform, false);
        t.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        t.transform.localScale = new Vector3(1f / tailleCarte.x, 1f / tailleCarte.y, 1f);
        TextMeshPro texte = t.AddComponent<TextMeshPro>();
        texte.alignment = TextAlignmentOptions.Center;
        texte.rectTransform.sizeDelta = new Vector2(tailleCarte.x * 0.9f, tailleCarte.y * 0.9f);
        // Taille auto conservée : le texte d'une carte ne change qu'au retournement (pas à chaque image)
        texte.enableAutoSizing = true;
        texte.fontSizeMin = 0.5f;
        texte.fontSizeMax = 8f;
        texte.richText = true;

        // Dessin de la créa (Assets/Art/Cartes), enfant 2 : devant le cube, derrière le texte
        if (DessinDos != null || DessinFace != null)
        {
            SpriteRenderer d = new GameObject("Dessin (créa)").AddComponent<SpriteRenderer>();
            d.transform.SetParent(go.transform, false);
            d.transform.localPosition = new Vector3(0f, 0f, -0.55f);
            d.sortingOrder = -5;
            d.enabled = false;
        }
        return go;
    }

    static Sprite DessinDos => Art.Image("cartes/dos");
    static Sprite DessinFace => Art.Image("cartes/face");

    // Le dessin de la créa sur une carte ; faux s'il n'existe pas (le cube coloré reste visible)
    static bool Dessiner(Carte c, Sprite s, Color teinte)
    {
        if (c.go.transform.childCount < 3) return false;
        SpriteRenderer d = c.go.transform.GetChild(2).GetComponent<SpriteRenderer>();
        d.enabled = s != null;
        if (s == null) return false;
        d.sprite = s;
        d.color = teinte;
        d.transform.localScale = Art.Echelle(s, Vector2.one);   // la carte est un cube de côté 1, mis à l'échelle
        return true;
    }

    static void Ecrire(TMP_Text t, string s)
    {
        if (t != null && t.text != s) t.text = s;
    }

    void AfficherCarte(Carte c)
    {
        if (c.go == null) return;
        bool dos = !c.montree || c.cachee;
        c.cadre.enabled = false;
        if (dos)
        {
            Palette.Peindre(c.rend, couleurDos);
            Ecrire(c.texte, Dessiner(c, DessinDos, Color.white) ? "" : DosCarte);
            return;
        }
        if (c.effacee)
        {
            // Carte vierge et grisée : pas de texte, pas de liseré, quelle que soit la carte (elle ne compte plus)
            Palette.Peindre(c.rend, couleurCarteEffacee);
            Dessiner(c, DessinFace, couleurCarteEffacee);
            Ecrire(c.texte, "");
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
            Palette.Peindre(c.cadre, c.speciale == Speciale.Doree ? couleurDoree
                                   : c.speciale == Speciale.Gomme ? couleurCarteGomme : couleurMiroir);
        }
        Palette.Peindre(c.rend, fond);
        Dessiner(c, DessinFace, c.speciale == Speciale.Aucune ? Color.white : fond);
        string encre = c.couleur < 2 ? "#C81E1E" : "#141414";   // rouge pour cœur/carreau, noir sinon
        string haut = etiquette != "" ? $"<size=35%>{etiquette}</size>\n" : "";
        Ecrire(c.texte, $"{haut}<color={encre}><b>{c.Nom}</b>\n<size=70%>{Symbole(c)}</size></color>");
    }

    const string DosCarte = "<color=#F2CC4E><size=70%>♠♥\n♦♣</size></color>";

    string Symbole(Carte c) => symboles != null && c.couleur < symboles.Length ? symboles[c.couleur] : "";

    // Total "blackjack" des cartes visibles : les As valent 11 tant qu'on ne dépasse pas 21.
    // Les cartes effacées ne comptent plus (un As effacé ne compte plus non plus : les As restants sont recalculés).
    int Total(List<Carte> main)
    {
        int total = 0, as_ = 0;
        foreach (Carte c in main)
        {
            if (!c.Visible || c.effacee) continue;
            total += c.Valeur;
            if (c.rang == 1) as_++;
        }
        while (as_ > 0 && total + 10 <= 21) { total += 10; as_--; }
        return total;
    }

    void AfficherTotaux()
    {
        Ecrire(totalJoueur, TexteTotal(mainJoueur, "TOI"));
        Ecrire(totalCroupier, TexteTotal(mainCroupier, "CROUPIER"));
        AfficherCalculs();   // chapitres 1 et 2 : valeur de chaque carte et calcul du total
    }

    // Blackjack naturel : 2 cartes, aucune effacée, 21
    bool EstBlackjack(List<Carte> main) => main.Count == 2 && !main.Exists(k => k.effacee) && Total(main) == 21;

    string TexteTotal(List<Carte> main, string nom)
    {
        if (main.Count == 0) return "";
        bool joueur = main == mainJoueur;
        float anim = joueur ? valeurAnimJoueur : valeurAnimCroupier;
        int baisse = joueur ? baisseJoueur : baisseCroupier;
        string v = anim >= 0f ? $"<color=#FF5050>{Mathf.RoundToInt(anim)}</color>" : Total(main).ToString();
        if (main.Exists(k => !k.Visible)) v += " <size=60%>+ ?</size>";   // carte cachée du croupier
        if (baisse > 0) v += $" <size=60%><color=#FF5050>-{baisse}</color></size>";
        return $"<size=55%>{nom}</size>\n<b>{v}</b>";
    }

    // ---------- Jetons volants ----------

    Vector3 SommetSolde => pileSolde != null ? pileSolde.Sommet : transform.position;
    Vector3 SommetMise => pileMise != null ? pileMise.Sommet : transform.position;
    Vector3 SommetRack => rackCroupier != null ? rackCroupier.position : transform.position;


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
        float duree = DureeGlisse;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            if (c.go == null) yield break;
            float k = Mathf.SmoothStep(0f, 1f, t / duree);
            tr.localPosition = Vector3.Lerp(depart, cibleLocale, k) + new Vector3(0f, 0f, -0.4f * Mathf.Sin(k * Mathf.PI));
            tr.localRotation = Quaternion.Euler(0f, 0f, (1f - k) * 25f);
            yield return null;
        }
        if (c.go == null) yield break;
        tr.localPosition = cibleLocale;
        tr.localRotation = Quaternion.identity;
        if (c.cachee) { c.montree = true; AfficherCarte(c); }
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
        RendreCarte(vue);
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
        GameObject g = reserveEclairs.Prendre();
        LineRenderer lr = g.GetComponent<LineRenderer>();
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
        reserveEclairs.Rendre(g);
    }

    // Miettes de gomme qui giclent de la carte effacée
    IEnumerator Miettes(Vector3 pos, Color couleur, int n)
    {
        Transform[] m = new Transform[n];
        Vector3[] v = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            GameObject g = reserveMiettes.Prendre();
            g.transform.position = pos + new Vector3(0f, 0f, -0.1f);
            g.transform.rotation = Quaternion.identity;
            g.transform.localScale = Vector3.one * Random.Range(0.05f, 0.11f);
            Palette.Peindre(g.GetComponent<Renderer>(), couleur);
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
        foreach (Transform tr in m) reserveMiettes.Rendre(tr.gameObject);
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

    // ---------- Résultat ----------

    // Le mot géant + son icône en étoile + le chiffre, au centre ; reste jusqu'à B1 (Rejouer)
    void AfficherResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        if (blocResultat == null) return;
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = StartCoroutine(RoutineResultat(mot, couleur, chiffre, fort));
    }

    // Le titre repart : petit gonflement puis il rétrécit jusqu'à disparaître
    IEnumerator RetirerResultat()
    {
        if (blocResultat == null) yield break;
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = null;
        yield return Disparaitre(blocResultat);
    }

    void MasquerResultat()
    {
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = null;
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);
    }

    IEnumerator RoutineResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        blocResultat.gameObject.SetActive(true);
        if (motResultat != null) { motResultat.text = mot; motResultat.color = couleur; }
        if (chiffreResultat != null)
        {
            chiffreResultat.text = chiffre;
            chiffreResultat.color = couleur;
            // Le bandeau du chiffre (son parent) disparaît quand il n'y a pas de chiffre (titre, égalité)
            Transform fond = chiffreResultat.transform.parent;
            if (fond != null && fond != blocResultat.transform) fond.gameObject.SetActive(!string.IsNullOrEmpty(chiffre));
        }
        if (eclatResultat != null)
            for (int i = 0; i < eclatResultat.Length; i++)
                if (eclatResultat[i] != null) eclatResultat[i].color = i == 0 ? couleur : Color.Lerp(couleur, Color.black, 0.35f);

        // Il surgit en grossissant (plus fort pour BUST / 21), puis l'étoile tourne doucement tant qu'il est là
        float pic = fort ? 1.45f : 1.25f;
        for (float t = 0f; t < 0.22f; t += Time.deltaTime) { blocResultat.localScale = Vector3.one * Mathf.Lerp(0.1f, pic, t / 0.22f); yield return null; }
        for (float t = 0f; t < 0.15f; t += Time.deltaTime) { blocResultat.localScale = Vector3.one * Mathf.Lerp(pic, 1f, t / 0.15f); yield return null; }
        blocResultat.localScale = Vector3.one;
        while (true)
        {
            float a = Time.time * (fort ? 40f : 15f);
            if (eclatResultat != null)
                for (int i = 0; i < eclatResultat.Length; i++)
                    if (eclatResultat[i] != null) eclatResultat[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, a + i * 45f);
            blocResultat.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.time * 6f));
            yield return null;
        }
    }

    // Blackjack : flashs dorés en rafale, tremblement, confettis et pluie de jetons en plus
    IEnumerator EffetBlackjack()
    {
        Sons.Jouer(Son.Fanfare);
        StartCoroutine(Tremblement(1.8f, 1.5f));
        Vector3 centre = ancreJoueur.position + new Vector3(ecartCartes * 0.5f, 0f, -0.3f);
        Color[] confettis = { couleurDoree, couleurCarteGomme, couleurMiroir, Color.white, couleurConfettiVert };
        for (int i = 0; i < 3; i++)
        {
            LancerFlash(i % 2 == 0 ? couleurFlash : new Color(1f, 1f, 1f, 0.6f));
            foreach (Color c in confettis) StartCoroutine(Miettes(centre + (Vector3)(Random.insideUnitCircle * 0.8f), c, 8));
            JetonsVolent(SommetRack, SommetSolde, 40, couleurJetonsMaison);
            yield return new WaitForSeconds(0.25f);
        }
    }

    // Bust : les cartes tremblent, puis s'effondrent l'une après l'autre (elles restent tombées jusqu'à B1)
    IEnumerator Effondrer(List<Carte> cartes)
    {
        yield return new WaitForSeconds(dureeRetournement + 0.05f);   // le temps de retourner la carte cachée du croupier
        Vector3[] depart = new Vector3[cartes.Count];
        for (int i = 0; i < cartes.Count; i++) if (cartes[i].go != null) depart[i] = cartes[i].go.transform.localPosition;
        for (float t = 0f; t < 0.4f; t += Time.deltaTime)
        {
            for (int i = 0; i < cartes.Count; i++)
                if (cartes[i].go != null) cartes[i].go.transform.localPosition = depart[i] + (Vector3)(Random.insideUnitCircle * 0.07f * (t / 0.4f + 0.3f));
            yield return null;
        }
        float[] angle = new float[cartes.Count], chute = new float[cartes.Count];
        for (int i = 0; i < cartes.Count; i++) { angle[i] = Random.Range(35f, 80f) * (Random.value < 0.5f ? -1f : 1f); chute[i] = Random.Range(0.6f, 1.0f); }
        float d = 0.35f, ecart = 0.06f, total = d + ecart * cartes.Count;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            for (int i = 0; i < cartes.Count; i++)
            {
                if (cartes[i].go == null) continue;
                float k = Mathf.Clamp01((t - i * ecart) / d);
                float e = k * k;   // ça tombe en accélérant
                Transform tr = cartes[i].go.transform;
                tr.localPosition = depart[i] + new Vector3(0f, -chute[i] * e, -0.02f * i);
                tr.localRotation = Quaternion.Euler(0f, 0f, angle[i] * e);
                tr.localScale = new Vector3(tailleCarte.x, tailleCarte.y * (1f - 0.25f * e), tailleCarte.z);
            }
            yield return null;
        }
        Sons.Jouer(Son.Clac);
        StartCoroutine(Tremblement(1.2f, 0.8f));
    }

    // Les jetons partent en accélérant vers le croupier et rapetissent : aspirés
    IEnumerator Aspirer(Vector3 de, Vector3 vers, int montant, Color couleur)
    {
        if (montant <= 0) yield break;
        int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(montant) * 1.5f), 1, 12);
        List<Transform> vol = new List<Transform>();
        Vector3[] origine = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            GameObject j = PileJetons.PrendreJetonVolant(couleur);
            origine[i] = de + new Vector3(Random.Range(-0.3f, 0.3f), Random.Range(0f, 0.3f), 0f);
            j.transform.position = origine[i];
            vol.Add(j.transform);
        }
        Vector3 echelle = vol[0].localScale;
        Sons.Jouer(Son.Clac);
        float d = 0.5f, ecart = 0.04f, total = d + ecart * n;
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            for (int i = 0; i < n; i++)
            {
                float k = Mathf.Clamp01((t - i * ecart) / d);
                float e = k * k * k;
                vol[i].position = Vector3.Lerp(origine[i], vers, e) + new Vector3(Mathf.Sin(k * 9f + i), 0f, 0f) * 0.15f * (1f - k);
                vol[i].localScale = echelle * Mathf.Lerp(1f, 0.2f, e);
                vol[i].rotation = Quaternion.Euler(90f + k * 540f, 0f, 0f);
                vol[i].gameObject.SetActive(k < 1f);
            }
            yield return null;
        }
        foreach (Transform tr in vol) PileJetons.ReserveVol.Rendre(tr.gameObject);
    }

    // Petit tremblement d'un élément d'interface (chrono écoulé)
    IEnumerator Secouer(Transform tr, float duree, float force)
    {
        Vector3 repos = tr.localPosition;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            tr.localPosition = repos + (Vector3)(Random.insideUnitCircle * force * (1f - t / duree));
            yield return null;
        }
        tr.localPosition = repos;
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
