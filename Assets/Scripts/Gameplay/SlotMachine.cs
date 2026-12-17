using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Machine à sous « à cible » : le joueur a la main, aucun tirage au sort.
//   MISE     : Gauche/Droite = symbole CIBLE, Haut/Bas = mise, B1 = lancer.
//              Le 7 est rare sur les rouleaux (plus long à attendre) mais paie le plus.
//   ROTATION : B1 arrête les rouleaux un par un (timing). Chaque rouleau arrêté sur la cible = 1 touche.
//              0 touche : perdu. 1 touche : la moitié de la mise revient. 2 touches : remboursé.
//              3 touches : gain selon la cible (de x1,5 à x3). Plus la machine chauffe, plus ça va vite.
//              La gomme peut attaquer : elle efface la cible sur un rouleau encore en rotation.
//              B3 au bon moment = pichenette, la cible est sauvée.
//   (FRÉNÉSIE : désactivée par défaut, case "activerFrenesie" dans l'Inspector.)
//   QUITTE OU DOUBLE : après un gain, B1 = doubler (barre de timing, la zone verte rétrécit),
//              B2 = encaisser. Rater = tout perdre.
// Entraînement : rythme ralenti et tutoriel pas à pas (SlotMachineTutoriel.cs).
public partial class SlotMachine : MonoBehaviour
{
    enum Etat { Mise, Rotation, Resultat, Frenesie, QuitteOuDouble, Fini }

    [Header("Références (remplies par Tools > Construire la scène Slot)")]
    public TextMeshPro[] rouleaux = new TextMeshPro[3];   // chaque texte affiche 3 lignes
    public Renderer[] cadres = new Renderer[3];            // fond de chaque rouleau (surbrillance)
    public TMP_Text info;                                  // consignes (bandeau du bas si le HUD existe)
    public Gomme gomme;
    public Transform barreDouble;                          // barre du quitte ou double
    public Transform zoneDouble;                           // zone verte (enfant de la barre)
    public Transform curseurDouble;                        // curseur (enfant de la barre)

    [Header("HUD façon blackjack (rempli par le constructeur de scène ; tout est optionnel)")]
    public Transform cameraJeu;                            // pour le tremblement
    public TMP_Text texteChronoPartie, texteSolde, texteMultiplicateur, texteChauffe, texteEffet, texteCible;
    public TMP_Text texteObjectif;             // le but du moment, en titre sous la barre du haut
    public PanneauBoutons boutons;             // les 6 boutons de la borne, avec l'action de chacun
    public Image jaugeChauffe, flash;
    public RectTransform blocResultat;                     // mot géant + étoile + chiffre
    public Image[] eclatResultat;
    public TMP_Text motResultat, chiffreResultat;
    public float forceTremblement = 0.12f, dureeTremblement = 0.35f;

    [Header("Entrées")]
    public string axeH = "P1_Horizontal";
    public string axeV = "P1_Vertical";
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";
    public float deadZone = 0.5f;

    [Header("Équilibrage")]
    public int[] mises = { 1, 5, 10, 25 };
    public float vitesseDepart = 3.5f;         // symboles par seconde au 1er tour (renommé : l'ancienne valeur de la scène est ignorée)
    // Aide à la visée : un appui un peu en retard (temps de réaction) ou un peu en avance se cale quand même sur la cible.
    // Elle diminue quand la machine chauffe, pour garder du défi aux bons joueurs (0,5 = aucune aide).
    public float aimantRetard = 1.0f, aimantAvance = 0.6f, aimantMini = 0.5f;
    public float accelChauffe = 0.7f;          // + vitesse par cran de chauffe
    public float vitesseMaxi = 11f;            // au-delà, même un bon joueur ne vise plus (équilibrage simulé)

    [Header("Gains (en multiple de la mise) selon le nombre de touches sur la cible")]
    public float gain1Touche = 0.5f;
    public float gain2Touches = 1f;            // remboursé
    public float[] gain3Touches = { 3f, 2.5f, 2f, 2f, 1.5f };  // 7, BAR, CLOCHE, CERISE, CITRON
    public int multiplicateurMaxMachine = 2;   // la série ne dépasse pas x2 ici, et ne multiplie que le gain net
    public float chanceGommeBase = 0.45f;      // chance d'attaque une fois la cadence au maximum

    [Header("Cadence de la gomme : douce au début, de plus en plus serrée")]
    public int toursDeGrace = 2;               // premiers tours sur la machine (dans la partie) sans aucune attaque
    public float rampeSecondes = 90f;          // temps de partie pour passer de la cadence débutant à la cadence max
    public float chanceDebut = 0.15f;          // chance d'attaque au début (monte jusqu'à chanceGommeBase)
    public float delaiEntreAttaquesDebut = 12f;  // secondes minimum entre deux attaques au début
    public float delaiEntreAttaquesFin = 6f;     // ... et à la fin
    public float chanceMax = 0.6f;             // plafond : jamais plus de 60 % de chances d'attaque, quoi qu'il arrive
    public float alerteMinMachine = 0.6f;      // l'alerte ne descend jamais sous 0,6 s ici (même gomme usée et furieuse)
    public float alerteDebut = 1.5f;           // alerte 1.5x plus longue au début (temps de réaction), puis normale
    public bool activerFrenesie = false;       // testée et jugée trop confuse : un triple mène directement au quitte ou double
    public int lancersFrenesie = 5;
    public float accelFrenesie = 1.5f;         // vitesse des rouleaux x ça pendant la Frénésie
    public float largeurZoneDouble = 0.35f;    // en fraction de la barre, divisée par 1.6 à chaque double
    public bool retourAuCasinoApresTour = false; // la chauffe remplace l'interdiction de rester sur la machine

    // Symboles et nombre de cases par rouleau (le 7 est le plus rare : plus long à attendre)
    static readonly string[] symboles = { "7", "BAR", "CLOCHE", "CERISE", "CITRON" };
    static readonly int[] quantite = { 1, 2, 3, 3, 4 };
    const string Efface = "---"; // symbole effacé par la gomme

    static int indexCibleMemo = 3;            // cible retenue pour la partie (CERISE au départ)
    int indexCible = 3;
    string Cible => symboles[indexCible];


    Etat etat = Etat.Mise;
    int indexMise = 1;
    List<string>[] bandes = new List<string>[3];
    float[] positions = new float[3];
    bool[] arretes = new bool[3];
    int prochainRouleau;
    float vitesse;
    int gainEnJeu;
    int nbDoubles;
    bool joystickRelache = true;
    Partie session;      // vraie partie ou entraînement (choisi dans le hub)

    void Start()
    {
        session = Partie.Obtenir();
        if (sessionMemo != session)   // nouvelle partie : la cadence repart du niveau débutant
        {
            sessionMemo = session;
            toursSurMachine = 0;
            derniereAttaque = -999f;
            indexCibleMemo = 3;
        }
        if (gomme != null && gomme.bulle != null) gomme.bulle.transform.position += Vector3.right * 0.6f;   // ne déborde plus sur la machine
        indexCible = Mathf.Clamp(indexCibleMemo, 0, symboles.Length - 1);
        indexMise = Mathf.Clamp(session.IndexMise, 0, mises.Length - 1);

        for (int r = 0; r < 3; r++)
        {
            bandes[r] = new List<string>();
            for (int s = 0; s < symboles.Length; s++)
                for (int q = 0; q < quantite[s]; q++) bandes[r].Add(symboles[s]);
            Melanger(bandes[r]);
            positions[r] = Random.Range(0, bandes[r].Count);
        }
        if (barreDouble != null) barreDouble.gameObject.SetActive(false);

        // HUD façon blackjack : la barre du haut est dessinée ici, pas par GameSession
        if (texteSolde != null) GameSession.HudExterne(this, true);
        if (cameraJeu == null && Camera.main != null) cameraJeu = Camera.main.transform;
        if (cameraJeu != null) positionCamera = cameraJeu.position;
        if (flash != null) flash.color = Transparent(flash.color);
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);

        AfficherRouleaux();
        AfficherMise();
        DebutEntrainement();
    }

    void OnDestroy()
    {
        GameSession.HudExterne(this, false);
        GameSession.RetenirFin(this, false);
    }

    void Update()
    {
        MettreAJourHUD();
        // Chrono écoulé pendant un tour : le tour se termine, puis la partie (comme au blackjack)
        if (session is GameSession) GameSession.RetenirFin(this, (etat != Etat.Mise && etat != Etat.Fini) || (gomme != null && gomme.Occupee));
        if (session is GameSession g && !g.EnCours) { g.RetourHubSiTerminee(); return; }   // bug B2

        switch (etat)
        {
            case Etat.Mise: UpdateMise(); break;
            case Etat.Rotation: UpdateRotation(); break;
        }
        // Resultat et QuitteOuDouble sont gérés par coroutines
    }

    // ---------- MISE ----------

    void UpdateMise()
    {
        int dx = DirectionJoystick(axeH, true);
        if (dx != 0)
        {
            indexCible = (indexCible + dx + symboles.Length) % symboles.Length;
            indexCibleMemo = indexCible;
            Sons.Jouer(Son.Clac);
            AfficherMise();
            AfficherRouleaux();   // la cible est surlignée sur les rouleaux
            return;
        }
        int dy = DirectionJoystick(axeV);
        if (dy != 0)
        {
            int avant = indexMise;
            indexMise = Mathf.Clamp(indexMise + dy, 0, mises.Length - 1); session.IndexMise = indexMise;
            Sons.Jouer(indexMise != avant ? Son.Clac : Son.Refus);
            AfficherMise();
        }

        if (Appui(boutonB))
        {
            Retour();
            return;
        }

        if (Appui(boutonA))
        {
            int mise = mises[indexMise];
            // Dette autorisée (comme au blackjack) : on peut toujours miser, le solde peut passer sous zéro
            if (!session.MiserADette(mise))
            {
                info.text = "Impossible de miser.";
                Sons.Jouer(Son.Refus);
                return;
            }
            if (session is GameSession) GameSession.RetenirFin(this, true);   // tout de suite, sans attendre Update
            JetonsVolants.Miser(this, PointMachine, mise);
            LancerRotation();
        }
    }

    // D'où partent et où arrivent les jetons
    static readonly Vector3 PointMachine = new Vector3(0f, 0.2f, -1f);
    bool TempsEcoule => session is GameSession g && g.TempsEcoule;

    const string NomMachine = "Slot";

    void AfficherMise()
    {
        int m = mises[indexMise];
        string pasAssez = session.Jetons < m ? "  <color=#FF5050>(à crédit)</color>" : "";
        Objectif("CHOISIS TA CIBLE, PUIS LANCE !");
        info.text = $"Cible : {Couleur(Cible)}  (3 touches x{gain3Touches[indexCible]:0.#})     Mise : <b>{m}</b>{pasAssez}\n" +
                    "<size=75%>Joystick : gauche/droite = cible, haut/bas = mise</size>";
        Boutons("LANCER", "PARTIR");
    }

    // ---------- ROTATION ----------

    void LancerRotation()
    {
        MasquerResultat();
        etat = Etat.Rotation;
        prochainRouleau = 0;
        for (int r = 0; r < 3; r++) arretes[r] = false;

        session.Chauffer(NomMachine);
        float chaleur = session.Chaleur(NomMachine);
        vitesse = Mathf.Min(vitesseMaxi, vitesseDepart + accelChauffe * Mathf.Max(0f, chaleur - 1f));
        if (Entrainement) vitesse *= entrainement.facteurVitesse;
        TutoArret();
        Objectif($"ALIGNE 3 × {Couleur(Cible)} SUR LA LIGNE DORÉE !");
        info.text = $"STOP quand {Couleur(Cible)} passe sur la ligne dorée\n<size=75%>La gomme tremble ? PICHENETTE !</size>";
        Boutons("STOP", null, "PICHENETTE");
        Surbrillance(0);

        attaqueCeTour = false;
        toursSurMachine++;
        float chance = Mathf.Lerp(chanceDebut, chanceGommeBase, Progression)
                       + (0.08f * indexMise + 0.04f * chaleur) * Progression   // mise et chauffe ne pèsent qu'avec le temps
                       + session.BonusChanceGomme;
        chance = Mathf.Min(chance, chanceMax);
        if (Entrainement) chance = PremiereAttaqueAFaire ? 1f : chance * entrainement.facteurChanceAttaque;
        if (PeutAttaquer() && Random.value < chance)
            StartCoroutine(GommeEnEmbuscade());
    }

    // ---------- CADENCE DE LA GOMME ----------

    // Compteurs propres à la partie en cours (remis à zéro quand un nouveau joueur commence)
    static Partie sessionMemo;
    static int toursSurMachine;
    static float derniereAttaque = -999f;
    bool attaqueCeTour;

    // 0 au début de la partie, 1 au bout de rampeSecondes (toujours 0 à l'entraînement)
    float Progression => !(session is GameSession g) ? 0f : Mathf.Clamp01((g.dureePartie - g.TempsRestant) / Mathf.Max(1f, rampeSecondes));

    // Une seule attaque par tour, un délai minimum entre deux attaques, et rien pendant les tours de grâce
    bool PeutAttaquer(bool ignorerLimiteParTour = false)
    {
        if (gomme == null || gomme.Occupee) return false;
        if (toursSurMachine <= toursDeGrace) return false;
        if (attaqueCeTour && !ignorerLimiteParTour) return false;
        float delai = Mathf.Lerp(delaiEntreAttaquesDebut, delaiEntreAttaquesFin, Progression);
        return Time.time - derniereAttaque >= delai;
    }

    void LancerAttaque(System.Action sabotage)
    {
        attaqueCeTour = true;
        derniereAttaque = Time.time;
        PreparerAttaqueEntrainement();
        float facteur = Entrainement ? entrainement.facteurAlerteGomme : Mathf.Lerp(alerteDebut, 1f, Progression);
        gomme.Attaquer(sabotage, () => FlashGomme(0.6f), null, facteur, false, alerteMinMachine);
    }

    // La gomme a frappé, ou vient d'être contrée : flash rose et secousse
    void FlashGomme(float force)
    {
        LancerFlash(new Color(1f, 0.62f, 0.85f, 0.35f));
        StartCoroutine(Tremblement(force));
    }

    IEnumerator GommeEnEmbuscade()
    {
        yield return new WaitForSeconds(Random.Range(0.2f, 1.2f));
        if (etat != Etat.Rotation && etat != Etat.Frenesie) yield break;

        // Cible : un rouleau encore en rotation, de préférence pas le premier (laisser le temps de réagir)
        List<int> libres = new List<int>();
        for (int r = 0; r < 3; r++) if (!arretes[r]) libres.Add(r);
        if (libres.Count == 0) yield break;
        int cible = libres[Random.Range(0, libres.Count)];

        LancerAttaque(() =>
        {
            // Efface la cible sur ce rouleau pour ce tour (même s'il s'est arrêté pendant l'alerte : c'est la gomme)
            for (int i = 0; i < bandes[cible].Count; i++)
                if (bandes[cible][i] == Cible) bandes[cible][i] = Efface;
            AfficherRouleaux();
            FlashGomme(1f);
            TutoEffacee();
        });
    }

    void UpdateRotation()
    {
        if (GommeFigee) return;   // aide de la 1re attaque à l'entraînement : on attend B3
        for (int r = 0; r < 3; r++)
            if (!arretes[r]) positions[r] = (positions[r] + vitesse * Time.deltaTime) % bandes[r].Count;

        if (Appui(boutonA))
        {
            int r = prochainRouleau;
            positions[r] = Caler(r, positions[r]);
            arretes[r] = true;
            prochainRouleau++;
            bool touche = Symbole(r, 0) == Cible;
            Sons.Jouer(touche ? Son.Claque : Son.Clac);
            if (touche) StartCoroutine(Tremblement(0.35f));

            if (prochainRouleau >= 3) FinRotation();
            else Surbrillance(prochainRouleau);
        }
        AfficherRouleaux();
    }

    // Se cale sur la cible si elle vient de passer (appui un peu tard) ou va arriver (un peu tôt), sinon sur le symbole le plus proche
    float Caler(int r, float p)
    {
        List<string> b = bandes[r];
        int n = b.Count;
        float k = Mathf.Clamp01((session.Chaleur(NomMachine) - 1f) / Mathf.Max(1f, session.chauffeMax - 1f));
        float retard = Mathf.Lerp(aimantRetard, aimantMini, k), avance = Mathf.Lerp(aimantAvance, aimantMini, k);
        for (int i = 0; i < n; i++)
        {
            if (b[i] != Cible) continue;   // une cible effacée par la gomme n'attire plus rien
            if (Mathf.Repeat(p - i, n) <= retard || Mathf.Repeat(i - p, n) <= avance) return i;
        }
        return Mathf.Round(p) % n;
    }

    void Boutons(string b1 = null, string b2 = null, string b3 = null)
    {
        if (boutons != null) boutons.Afficher(b1, b2, b3);
    }

    void Objectif(string texte)
    {
        if (texteObjectif != null) texteObjectif.text = texte;
    }

    // Plus de décalage : le résultat tombe dès que le 3e rouleau est arrêté
    void FinRotation() => StartCoroutine(Resultat());

    // ---------- RÉSULTAT ----------

    IEnumerator Resultat()
    {
        etat = Etat.Resultat;
        Boutons();   // pendant le résultat, aucun bouton ne sert
        Surbrillance(-1);
        // Si la gomme est en pleine attaque, on attend qu'elle ait fini (elle peut encore effacer un 7)
        while (gomme != null && gomme.Occupee) yield return null;
        int touches = Touches();
        int gainBrut = GainBrut();
        int mise = mises[indexMise];

        if (gainBrut > mise)
        {
            // Le multiplicateur de série (plafonné ici) ne s'applique qu'au gain net, pas à la mise
            int mult = Mathf.Min(session.Multiplicateur, multiplicateurMaxMachine);
            gainEnJeu = mise + session.GainAvecEffets((gainBrut - mise) * mult);
            session.Victoire();
            if (indexCible == 0) Sons.Jouer(Son.Fanfare);
            if (gomme != null) gomme.Reagir(false);
            int multSuivant = Mathf.Min(session.Multiplicateur, multiplicateurMaxMachine);
            info.text = $"<color=#F2CC4E>3 TOUCHES ! +{gainEnJeu}</color>" +
                        (multSuivant > 1 ? $"\n<size=75%>série x{multSuivant} au prochain gain</size>" : "");
            AfficherResultat(indexCible == 0 ? "JACKPOT !" : "3 TOUCHES !", Or, $"+{gainEnJeu}", indexCible == 0);
            LancerFlash(new Color(1f, 0.82f, 0.3f, 0.6f));
            StartCoroutine(Tremblement(indexCible == 0 ? 1.8f : 1f));
            yield return new WaitForSeconds(1.2f);
            TutoTouches();
            yield return Tutoriel.Attendre();
            RemettreSymboles();
            if (activerFrenesie) yield return Frenesie();
            nbDoubles = 0;
            yield return QuitteOuDouble();
        }
        else if (gainBrut == mise)
        {
            session.Encaisser(mise);
            Sons.Jouer(Son.Egalite);
            JetonsVolants.Gagner(this, PointMachine, mise);
            info.text = (PresqueGagne() ? "<color=orange>2 TOUCHES... PRESQUE !!!</color>" : "2 touches : remboursé.") +
                        "\n<size=75%>Ni gagné, ni perdu...</size>";
            AfficherResultat(PresqueGagne() ? "PRESQUE !" : "REMBOURSÉ", Gris, "", false);
            LancerFlash(new Color(0.85f, 0.85f, 0.9f, 0.35f));
            yield return new WaitForSeconds(1.5f);
            TutoTouches();
            yield return Tutoriel.Attendre();
            FinDuTour();
        }
        else
        {
            if (gainBrut > 0) session.Encaisser(gainBrut);
            JetonsVolants.Gagner(this, PointMachine, gainBrut);
            session.Defaite(mise - gainBrut);   // avec le mot à l'écran : son de défaite
            if (gomme != null && touches == 0) gomme.Reagir(true);
            info.text = touches == 1 ? $"1 touche : +{gainBrut} (la moitié de ta mise)" : "0 touche. Perdu.";
            AfficherResultat(touches == 1 ? "1 TOUCHE" : "PERDU", touches == 1 ? Orange : Rouge, $"-{mise - gainBrut}", touches == 0);
            LancerFlash(new Color(1f, 0.1f, 0.1f, touches == 1 ? 0.3f : 0.5f));
            if (touches == 0) StartCoroutine(Tremblement(0.8f));
            yield return new WaitForSeconds(1.5f);
            TutoTouches();
            yield return Tutoriel.Attendre();
            FinDuTour();
        }
    }

    // Nombre de rouleaux arrêtés sur la cible (ligne du milieu)
    int Touches()
    {
        int n = 0;
        for (int r = 0; r < 3; r++) if (Symbole(r, 0) == Cible) n++;
        return n;
    }

    // Ce que rend la machine, mise comprise, avant série et effets
    int GainBrut()
    {
        int mise = mises[indexMise];
        switch (Touches())
        {
            case 3: return Mathf.RoundToInt(mise * gain3Touches[indexCible]);
            case 2: return Mathf.RoundToInt(mise * gain2Touches);
            case 1: return Mathf.FloorToInt(mise * gain1Touche);
            default: return 0;
        }
    }

    // Near-miss : 2 touches, et la cible était juste au-dessus ou en dessous sur le 3e rouleau
    bool PresqueGagne()
    {
        if (Touches() != 2) return false;
        for (int r = 0; r < 3; r++)
            if (Symbole(r, 0) != Cible) return Symbole(r, -1) == Cible || Symbole(r, 1) == Cible;
        return false;
    }

    // ---------- FRÉNÉSIE ----------
    // lancersFrenesie lancers aux rouleaux rapides : B1 arrête les rouleaux un par un,
    // chaque triple s'ajoute au gain en jeu, puis ça relance tout de suite.

    IEnumerator Frenesie()
    {
        etat = Etat.Frenesie;
        float vit = Mathf.Min(vitesseMaxi * accelFrenesie, vitesse * accelFrenesie);
        int lignes = 0;

        for (int lancer = 1; lancer <= lancersFrenesie && session.EnCours; lancer++)
        {
            for (int r = 0; r < 3; r++) arretes[r] = false;
            prochainRouleau = 0;
            Surbrillance(0);
            if (gomme != null && !gomme.Occupee && Random.value < 0.35f + session.BonusChanceGomme)
                StartCoroutine(GommeEnEmbuscade());

            while (prochainRouleau < 3 && session.EnCours)
            {
                for (int r = 0; r < 3; r++)
                    if (!arretes[r]) positions[r] = (positions[r] + vit * Time.deltaTime) % bandes[r].Count;

                if (Appui(boutonA))
                {
                    int r = prochainRouleau;
                    positions[r] = Mathf.Round(positions[r]) % bandes[r].Count;
                    arretes[r] = true;
                    prochainRouleau++;
                    Sons.Jouer(Son.Clac);
                    Surbrillance(prochainRouleau < 3 ? prochainRouleau : -1);
                }
                AfficherRouleaux();
                info.text = $"<color=#FF8800>FRÉNÉSIE !</color>  lancer {lancer}/{lancersFrenesie}   <b>{gainEnJeu}</b> en jeu\n" +
                            "<size=75%>Vise bien : chaque triple rapporte   B3 : pichenette</size>";
                yield return null;
            }

            while (gomme != null && gomme.Occupee) yield return null;   // elle peut encore effacer un 7
            int g = GainBrut() > mises[indexMise] ? GainBrut() : 0;
            if (g > 0)
            {
                int ajout = session.GainAvecEffets(g * session.Multiplicateur);
                gainEnJeu += ajout;
                lignes++;
                Sons.Jouer(Son.Gain);
                info.text = $"<color=#F2CC4E>+{ajout} !</color>   <b>{gainEnJeu}</b> en jeu";
                yield return new WaitForSeconds(0.3f);
            }
            else
            {
                info.text = $"Raté...   <b>{gainEnJeu}</b> en jeu";
                yield return new WaitForSeconds(0.3f);
            }
            RemettreSymboles();
            yield return null;
        }
        Surbrillance(-1);
        info.text = $"Fin de la Frénésie : {lignes} ligne{(lignes > 1 ? "s" : "")}   <b>{gainEnJeu}</b> en jeu";
        yield return new WaitForSeconds(1.2f);
    }

    // ---------- QUITTE OU DOUBLE ----------

    IEnumerator QuitteOuDouble()
    {
        etat = Etat.QuitteOuDouble;
        TutoDouble();
        yield return Tutoriel.Attendre();
        while (true)
        {
            Objectif("QUITTE OU DOUBLE ?");
            info.text = $"<b>{gainEnJeu}</b> en jeu : tu doubles ou tu encaisses ?";
            Boutons("DOUBLER", "ENCAISSER");
            yield return null;
            while (!Appui(boutonA) && !Appui(boutonB) && !TempsEcoule)
            {
                if (!session.EnCours) yield break;
                yield return null;
            }

            if (TempsEcoule || Appui(boutonB))   // chrono écoulé : encaissé d'office
            {
                session.Encaisser(gainEnJeu);
                JetonsVolants.Gagner(this, PointMachine, gainEnJeu);
                Sons.Jouer(Son.Claque);
                info.text = $"<color=#F2CC4E>+{gainEnJeu} encaissés</color>";
                AfficherResultat("ENCAISSÉ", Or, $"+{gainEnJeu}", false);
                yield return new WaitForSeconds(1.2f);
                FinDuTour();
                yield break;
            }

            // Barre de timing : le curseur fait des allers-retours, il faut appuyer dans la zone verte
            bool reussi = false;
            yield return BarreDeTiming(r => reussi = r);
            if (!reussi)
            {
                info.text = "<color=red>TOUT PERDU !</color>";
                AfficherResultat("TOUT PERDU !", Rouge, $"-{gainEnJeu}", true);
                LancerFlash(new Color(1f, 0.1f, 0.1f, 0.6f));
                StartCoroutine(Tremblement(1.5f));
                session.Defaite();
                Sons.Jouer(Son.Bust);
                if (gomme != null) gomme.Reagir(true);
                yield return new WaitForSeconds(1.5f);
                FinDuTour();
                yield break;
            }
            gainEnJeu *= 2;
            nbDoubles++;
            info.text = $"<color=#F2CC4E>DOUBLÉ ! {gainEnJeu}</color>";
            AfficherResultat("DOUBLÉ !", Or, $"{gainEnJeu}", true);
            LancerFlash(new Color(1f, 0.82f, 0.3f, 0.6f));
            Sons.Jouer(Son.Fanfare);
            StartCoroutine(Tremblement(1.3f));
            if (gomme != null) gomme.Reagir(false);
            yield return new WaitForSeconds(0.8f);
        }
    }

    IEnumerator BarreDeTiming(System.Action<bool> resultat)
    {
        MasquerResultat();
        barreDouble.gameObject.SetActive(true);
        float largeur = largeurZoneDouble / Mathf.Pow(1.6f, nbDoubles);
        float centre = Random.Range(-0.5f + largeur / 2f, 0.5f - largeur / 2f);
        PlacerZone(centre, largeur);
        Objectif("ARRÊTE LE CURSEUR DANS LE VERT !");
        info.text = "STOP quand le curseur est dans le vert !";
        Boutons("STOP");
        TutoBarre();
        yield return Tutoriel.Attendre();

        // La gomme adore ce moment
        if (PeutAttaquer(true) && Random.value < Mathf.Min(chanceMax, Mathf.Lerp(0.2f, 0.5f, Progression) + session.BonusChanceGomme))
            LancerAttaque(() =>
            {
                largeur *= 0.5f; // elle efface la moitié de la zone verte
                PlacerZone(centre, largeur);
                FlashGomme(0.6f);
                TutoZoneEffacee();
            });

        float vitesseCurseur = (1.2f + 0.4f * nbDoubles) * (Entrainement ? entrainement.facteurVitesse : 1f);
        float t = Random.value * 2f;
        yield return null;
        while (true)
        {
            if (GommeFigee) { yield return null; continue; }   // aide de la 1re attaque (entraînement)
            t += Time.deltaTime * vitesseCurseur;
            float x = Mathf.PingPong(t, 1f) - 0.5f;
            curseurDouble.localPosition = new Vector3(x, 0f, -0.6f);

            // Seul B1 compte ici (B3 sert à la pichenette)
            if (Appui(boutonA))
            {
                resultat(Mathf.Abs(x - centre) <= largeur / 2f);
                break;
            }
            yield return null;
        }
        yield return new WaitForSeconds(0.5f);
        // B2 sert ensuite à encaisser : on attend que la gomme soit calmée pour éviter un faux appui
        while (gomme != null && gomme.Occupee) yield return null;
        barreDouble.gameObject.SetActive(false);
    }

    void PlacerZone(float centre, float largeur)
    {
        zoneDouble.localPosition = new Vector3(centre, 0f, -0.55f);
        zoneDouble.localScale = new Vector3(largeur, 1.2f, 0.1f);
    }

    // ---------- FIN DU TOUR ----------

    // La gomme n'efface que pour un tour : on remet la cible là où elle a été effacée
    void RemettreSymboles()
    {
        for (int r = 0; r < 3; r++)
            for (int i = 0; i < bandes[r].Count; i++)
                if (bandes[r][i] == Efface) bandes[r][i] = Cible;
    }

    void FinDuTour()
    {
        RemettreSymboles();

        if (!session.EnCours) return;
        if (retourAuCasinoApresTour) { Retour(); return; }

        etat = Etat.Mise;
        AfficherRouleaux();
        AfficherMise();
        TutoEntreDeuxTours();
    }

    void Retour()
    {
        etat = Etat.Fini;
        SceneManager.LoadScene(session.sceneHub);
    }

    // ---------- Affichage / outils ----------

    string Symbole(int rouleau, int decalage)
    {
        List<string> b = bandes[rouleau];
        int i = ((int)Mathf.Floor(positions[rouleau]) + decalage) % b.Count;
        if (i < 0) i += b.Count;
        return b[i];
    }

    // Chaque rouleau = 5 lignes de texte qui défilent de haut en bas.
    // Le symbole i+1 est au-dessus du symbole i : quand la position augmente, tout descend.
    const float Interligne = 0.62f;     // écart vertical entre deux symboles
    const float HauteurVisible = 0.95f; // au-delà, la ligne est invisible (sort du cadre)
    TextMeshPro[,] lignes;
    SpriteRenderer[,] dessins;    // symboles de la créa (Assets/Art/Symboles), à la place du texte s'ils existent
    MaterialPropertyBlock blocAlpha;   // transparence des symboles sans refaire leur texte
    static readonly int idFace = Shader.PropertyToID("_FaceColor");
    string[,] symbolesAffiches;   // le texte d'une case n'est réécrit que si son symbole (ou la cible) change
    string cibleAffichee;

    void CreerLignes()
    {
        lignes = new TextMeshPro[3, 5];
        dessins = new SpriteRenderer[3, 5];
        symbolesAffiches = new string[3, 5];
        for (int r = 0; r < 3; r++)
        {
            if (rouleaux[r] == null) continue;
            rouleaux[r].text = ""; // l'ancien texte 3 lignes ne sert plus que de repère
            for (int k = 0; k < 5; k++)
            {
                GameObject go = new GameObject("Symbole " + k);
                go.transform.SetParent(rouleaux[r].transform, false);
                TextMeshPro t = go.AddComponent<TextMeshPro>();
                t.alignment = TextAlignmentOptions.Center;
                t.rectTransform.sizeDelta = new Vector2(1.0f, 0.5f);
                t.enableAutoSizing = true;
                t.fontSizeMin = 0.5f;
                t.fontSizeMax = 3.5f;
                t.color = rouleaux[r].color;
                t.richText = true;
                t.isTextObjectScaleStatic = true;   // grossi sans être recalculé
                lignes[r, k] = t;
                SpriteRenderer d = new GameObject("Dessin (créa)").AddComponent<SpriteRenderer>();
                d.transform.SetParent(t.transform, false);
                d.sortingOrder = 1;
                d.enabled = false;
                dessins[r, k] = d;
            }
        }
    }

    void AfficherRouleaux()
    {
        if (lignes == null) CreerLignes();
        bool cibleChangee = cibleAffichee != Cible;
        cibleAffichee = Cible;
        for (int r = 0; r < 3; r++)
        {
            if (rouleaux[r] == null) continue;
            float frac = positions[r] - Mathf.Floor(positions[r]);
            for (int k = 0; k < 5; k++)
            {
                int decalage = k - 2;                         // -2 .. +2 autour du symbole du centre
                float y = (decalage - frac) * Interligne;     // descend quand la position augmente
                // Chaque texte suit SON symbole de haut en bas, et n'est réécrit qu'en revenant en haut
                // (avant : les cinq textes étaient réécrits à chaque cran)
                int o = (((int)Mathf.Floor(positions[r]) + decalage) % 5 + 5) % 5;
                TextMeshPro t = lignes[r, o];
                t.transform.localPosition = new Vector3(0f, y, 0f);

                float proche = 1f - Mathf.Clamp01(Mathf.Abs(y) / HauteurVisible);  // 1 au centre, 0 au bord
                float alpha = Mathf.Abs(y) > HauteurVisible ? 0f : Mathf.Lerp(0.35f, 1f, proche);
                bool visible = alpha > 0f;
                if (t.renderer.enabled != visible) t.renderer.enabled = visible;
                if (visible)
                {
                    if (blocAlpha == null) blocAlpha = new MaterialPropertyBlock();
                    blocAlpha.SetColor(idFace, new Color(1f, 1f, 1f, alpha));
                    t.renderer.SetPropertyBlock(blocAlpha);
                }
                t.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.15f, proche);
                string sym = Symbole(r, decalage);
                if (dessins[r, o].enabled)   // la cible en couleurs vives, le reste atténué
                {
                    Color c = sym == Cible ? Color.white : new Color(0.72f, 0.72f, 0.72f);
                    c.a = alpha;
                    dessins[r, o].color = c;
                }
                if (!cibleChangee && sym == symbolesAffiches[r, o]) continue;   // texte inchangé : pas de nouvelle mise en page
                symbolesAffiches[r, o] = sym;
                Sprite image = Art.Image("symboles/" + (sym == Efface ? "efface" : sym == "7" ? "sept" : sym.ToLowerInvariant()));
                dessins[r, o].enabled = image != null;
                if (image != null)
                {
                    dessins[r, o].sprite = image;
                    dessins[r, o].transform.localScale = Vector3.one * Mathf.Min(1f / image.bounds.size.x, 0.5f / image.bounds.size.y);
                    t.text = "";
                    continue;
                }
                t.text = sym == Cible ? $"<mark=#FFE06655><b>{Couleur(sym)}</b></mark>" : $"<b>{Couleur(sym)}</b>";
            }
        }
    }

    // En attendant les icônes des créas : une couleur vive + un nom court par symbole,
    // pour les reconnaître à la couleur pendant que ça défile (impossible de lire un mot en mouvement)
    static string Couleur(string s)
    {
        switch (s)
        {
            case "7": return "<color=#E00000><size=130%>7</size></color>";
            case "BAR": return "<color=#1E5BFF>BAR</color>";
            case "CLOCHE": return "<color=#E0A800>CLO</color>";
            case "CERISE": return "<color=#D6007A>CER</color>";
            case "CITRON": return "<color=#16A000>CIT</color>";
            case Efface: return "<color=#999999>---</color>";
            default: return s;
        }
    }

    void Surbrillance(int actif)
    {
        for (int r = 0; r < 3; r++)
            if (cadres[r] != null)
                Palette.Peindre(cadres[r], r == actif ? new Color(0.95f, 0.80f, 0.30f) : new Color(0.95f, 0.91f, 0.85f)); // or / crème (matériaux partagés)
    }

    // ---------- HUD façon blackjack ----------

    static readonly Color Or = new Color(0.95f, 0.80f, 0.30f), Rouge = new Color(1f, 0.25f, 0.25f),
                          Orange = new Color(1f, 0.55f, 0.1f), Gris = new Color(0.85f, 0.85f, 0.9f),
                          Creme = new Color(0.95f, 0.91f, 0.85f);
    Vector3 positionCamera;
    Coroutine routineResultat, routineFlash;

    // Valeurs affichées : chaque texte n'est réécrit que si sa valeur change (avant : à chaque image)
    int secAffichee = int.MinValue, jetonsAffiches = int.MinValue, multAffiche = int.MinValue, chauffeAffichee = -1,
        effetAffiche = int.MinValue, cibleHudAffichee = -1;

    void MettreAJourHUD()
    {
        Partie s = session;
        if (s == null) return;
        int sec = s is GameSession g ? Mathf.CeilToInt(g.TempsRestant) : -1;   // -1 : entraînement
        if (texteChronoPartie != null && sec != secAffichee)
        {
            secAffichee = sec;
            texteChronoPartie.text = sec < 0 ? HUDCasino.TexteIllimite : $"{sec / 60}:{sec % 60:00}";
            texteChronoPartie.color = sec < 0 ? HUDCasino.Cyan : sec <= 15 ? Rouge : Creme;
        }
        if (texteSolde != null && s.Jetons != jetonsAffiches)
        {
            jetonsAffiches = s.Jetons;
            texteSolde.text = HUDCasino.TexteSolde(s);
            texteSolde.color = s.Jetons < 0 ? Rouge : Or;
        }
        int m = Mathf.Min(s.Multiplicateur, multiplicateurMaxMachine);
        if (texteMultiplicateur != null && m != multAffiche)
        {
            multAffiche = m;
            texteMultiplicateur.text = $"x{m}";
            texteMultiplicateur.color = m > 1 ? Orange : Creme;
        }
        float chaleur = s.Chaleur(NomMachine);
        if (jaugeChauffe != null)
        {
            float k = Mathf.Clamp01(chaleur / Mathf.Max(1f, s.chauffeMax));
            jaugeChauffe.rectTransform.localScale = new Vector3(k, 1f, 1f);
            jaugeChauffe.color = Color.Lerp(new Color(0.4f, 0.85f, 0.4f), new Color(1f, 0.15f, 0.1f), k);
        }
        int niveau = chaleur >= 7f ? 2 : chaleur >= 4f ? 1 : 0;
        if (texteChauffe != null && niveau != chauffeAffichee)
        {
            chauffeAffichee = niveau;
            texteChauffe.text = chaleur >= 7f ? "<color=#FF3A1A>BRÛLANTE : les rouleaux filent</color>"
                              : chaleur >= 4f ? "<color=#FF8A2A>CHAUDE : ça accélère</color>"
                              : "<color=#8FE08F>FROIDE : rouleaux lents</color>";
        }
        GameSession.Effet e = s.EffetTour;
        int cleEffet = e == GameSession.Effet.Aucun ? -1 : (int)e * 100000 + s.ToursEffet;
        if (texteEffet != null && cleEffet != effetAffiche)
        {
            effetAffiche = cleEffet;
            texteEffet.text = e == GameSession.Effet.Aucun ? ""
                : $"<color={(GameSession.EstBonus(e) ? "#66FF66" : "#FF5A5A")}>{GameSession.NomEffet(e)} ({s.ToursEffet} s)</color>";
        }
        if (texteCible != null && indexCible != cibleHudAffichee)
        {
            cibleHudAffichee = indexCible;
            texteCible.text = $"CIBLE\n<size=160%>{Couleur(Cible)}</size>\n<size=70%>3 touches : x{gain3Touches[indexCible]:0.#}</size>";
        }
    }

    void AfficherResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        if (blocResultat == null) return;
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = StartCoroutine(RoutineResultat(mot, couleur, chiffre, fort));
    }

    void MasquerResultat()
    {
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = null;
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);
    }

    // Le mot surgit en grossissant, l'étoile tourne derrière (même rendu que le blackjack)
    IEnumerator RoutineResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        blocResultat.gameObject.SetActive(true);
        if (motResultat != null) { motResultat.text = mot; motResultat.color = couleur; }
        if (chiffreResultat != null)
        {
            chiffreResultat.text = chiffre;
            chiffreResultat.color = couleur;
            Transform fond = chiffreResultat.transform.parent;
            if (fond != null && fond != blocResultat.transform) fond.gameObject.SetActive(!string.IsNullOrEmpty(chiffre));
        }
        if (eclatResultat != null)
            for (int i = 0; i < eclatResultat.Length; i++)
                if (eclatResultat[i] != null) eclatResultat[i].color = i == 0 ? couleur : Color.Lerp(couleur, Color.black, 0.35f);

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

    IEnumerator Tremblement(float multForce)
    {
        if (cameraJeu == null) yield break;
        float d = dureeTremblement, f = forceTremblement * multForce;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            cameraJeu.position = positionCamera + Random.insideUnitSphere * f * (1f - t / d);
            yield return null;
        }
        cameraJeu.position = positionCamera;
    }

    static Color Transparent(Color c) => new Color(c.r, c.g, c.b, 0f);

    // -1, 0 ou +1, une seule fois par poussée de joystick
    int DirectionJoystick(string axe, bool horizontal = false)
    {
        if (AttractMode.EntreesBloquees) return 0;   // démonstration ou étape de tutoriel
        float v = Input.GetAxisRaw(axe);
        // Un seul relâchement partagé : on attend que les deux axes soient au repos
        bool auRepos = Mathf.Abs(Input.GetAxisRaw(axeH)) < deadZone && Mathf.Abs(Input.GetAxisRaw(axeV)) < deadZone;
        if (auRepos) { joystickRelache = true; return 0; }
        if (!joystickRelache || Mathf.Abs(v) < deadZone) return 0;
        joystickRelache = false;
        return v > 0 ? 1 : -1;
    }

    // Bouton appuyé, sauf pendant la démonstration ou une étape de tutoriel
    static bool Appui(string bouton) => !AttractMode.EntreesBloquees && Input.GetButtonDown(bouton);

    static void Melanger(List<string> l)
    {
        for (int i = l.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (l[i], l[j]) = (l[j], l[i]);
        }
    }
}
