using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Effet = GameSession.Effet;

// La roue MIXTE (scène "Roulette") : des jetons et des effets, à l'adresse.
//   MISE  : Haut/Bas = mise, B1 = lancer, B2 = partir. Dette permise, comme au blackjack et à la machine à sous.
//   VISÉE : B1 arrête la roue net. Elle tourne plus vite à chaque lancer dans la partie.
//   CASES : jetons (x2, x3) et JACKPOT x10, très fin : la mise est rendue, multipliée ;
//           PERDU : la mise est perdue ;
//           effets de 20 s sur toutes les machines : bonus = mise rendue + effet, malus = mise perdue + effet.
//           Réglables dans l'Inspector (tableau "cases"). Plus ça paie, plus c'est fin.
//   SÉRIE : le multiplicateur ne s'applique qu'au gain net, comme au blackjack (mise 10, x3, série x2 : 10 + 20 x 2).
//   QUITTE OU DOUBLE, une seule fois (case x2, roue plus rapide) : sur des jetons, le gain double ou tout est perdu ;
//           sur un bonus, 40 s, ou le malus correspondant (et la mise est perdue).
//   GOMME : pendant qu'on vise, elle peut effacer le JACKPOT (il devient PERDU). B3 = pichenette.
//   Un seul effet à la fois : tant qu'il dure, la roue est fermée.
// Équilibrage simulé : Docs/audit/sim/sim_roue.py (mêmes chiffres à tenir à jour des deux côtés).
// Entraînement : roue ralentie et tutoriel pas à pas (RouletteTutoriel.cs).
public partial class Roulette : MonoBehaviour
{
    enum Etat { Pret, Vise, Choix, ViseDouble, Fini }

    public enum TypeCase { Jetons, Jackpot, Perdu, Effet }

    [System.Serializable]
    public class CaseRoue
    {
        public TypeCase type;
        [Tooltip("Cases Jetons et Jackpot : ce que rend la case, mise comprise (2 = x2)")]
        public float gain;
        [Tooltip("Cases Effet : l'effet donné")]
        public Effet effet;
        [Tooltip("Taille en degrés (le total est ramené à 360° tout seul)")]
        [Range(1f, 120f)] public float taille;

        public bool EstGain => type == TypeCase.Jetons || type == TypeCase.Jackpot;
    }

    static CaseRoue CaseJetons(float gain, float taille) => new CaseRoue { type = TypeCase.Jetons, gain = gain, taille = taille };
    static CaseRoue CaseJackpot(float gain, float taille) => new CaseRoue { type = TypeCase.Jackpot, gain = gain, taille = taille };
    static CaseRoue CasePerdu(float taille) => new CaseRoue { type = TypeCase.Perdu, taille = taille };
    static CaseRoue CaseEffet(Effet e, float taille) => new CaseRoue { type = TypeCase.Effet, effet = e, taille = taille };

    [Header("Références (remplies par Tools > Construire la scène Roulette)")]
    public Transform centre;
    public TMP_Text info;                       // consignes (bandeau du bas si le HUD existe)
    public HUDCasino hud;                       // HUD façon blackjack (optionnel)
    public Gomme gomme;
    public PileJetons pileMise;                 // la mise, posée à gauche de la roue (optionnelle)

    [Header("Entrées")]
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";

    [Header("Mise")]
    public int[] mises = { 1, 5, 10, 25 };      // mêmes crans que la machine à sous (cran partagé)

    [Header("Cases, dans le sens horaire")]
    public CaseRoue[] cases =
    {
        CasePerdu(31f), CaseJackpot(10f, 4f), CasePerdu(31f), CaseEffet(Effet.Jackpot, 22f), CaseEffet(Effet.Taxe, 26f),
        CaseJetons(2f, 24f), CaseEffet(Effet.Museliere, 22f), CasePerdu(31f), CaseJetons(3f, 18f), CaseEffet(Effet.DoublePeine, 26f),
        CaseEffet(Effet.SerieProtegee, 22f), CasePerdu(31f), CaseJetons(2f, 24f), CaseEffet(Effet.GommeEnragee, 26f), CaseEffet(Effet.Assurance, 22f),
    };

    [Header("Réglages")]
    public float secondesDeBase = 20f;          // durée de l'effet gagné
    public float rayon = 2.2f;                  // milieu des cases
    public float epaisseurCases = 1.4f;         // largeur de l'anneau des cases
    public float vitesseRoue = 120f;            // degrés par seconde au 1er lancer de la partie
    public float accelParLancer = 1.2f;         // x1.2 à chaque lancer suivant dans la partie
    public float vitesseRoueMax = 300f;
    public float accelParDouble = 1.3f;         // la roue tourne x1.3 plus vite pendant le quitte ou double
    public float tailleCaseDouble = 36f;        // taille de la case x2 du quitte ou double, en degrés
    public float chanceGomme = 0.5f;
    public float dureeResultat = 1.8f;          // résultat à l'écran (jetons, perdu)
    public float dureeResultatEffet = 2.5f;     // ... plus long pour lire un effet

    // Une couleur par sorte de case : or et orange = jetons, vert = bonus, rouge = malus, noir = perdu
    static readonly Color couleurGain = new Color(0.95f, 0.8f, 0.3f), couleurGrosGain = new Color(1f, 0.52f, 0.08f),
                          couleurJackpot = new Color(1f, 0.96f, 0.6f), couleurBonus = new Color(0.04f, 0.36f, 0.12f),
                          couleurMalus = new Color(0.8f, 0.02f, 0.05f), couleurPerdu = new Color(0.03f, 0.03f, 0.04f),
                          couleurEfface = new Color(0.5f, 0.5f, 0.5f);
    const float LueurJackpot = 0.5f;

    Etat etat = Etat.Pret;
    Habillage vue;                      // les cases affichées en ce moment
    float[] anglesTour;
    float angleRoue;                    // rotation actuelle de la roue (sens trigo, degrés)
    float vitesseTour;
    Partie session;                     // vraie partie ou entraînement (choisi dans le hub)

    // Le lancer en cours
    int indexMise;
    int miseSurTable;                   // payée, pas encore réglée
    bool jackpotEfface;                 // par la gomme, pour ce lancer
    CaseRoue caseEnJeu;                 // case gagnée, en attente du choix (garder / quitte ou double)
    int gainEnJeu;                      // jetons gagnés en plus de la mise (série comprise)
    float secondesEnJeu;                // durée du bonus gagné
    bool doubleFait;

    // Lancers de la partie en cours (la roue accélère) ; remis à zéro pour un nouveau joueur
    static Partie sessionMemo;
    static int lancersPartie;
    float VitesseLancer => Entrainement ? vitesseRoue * entrainement.facteurVitesse : Mathf.Min(vitesseRoueMax, vitesseRoue * Mathf.Pow(accelParLancer, lancersPartie));

    readonly Manette manette = new Manette();

    void Start()
    {
        session = Partie.Obtenir();
        if (hud != null && hud.chiffreResultat != null)   // "GOMME ENRAGÉE" tient sur une ligne
        {
            hud.chiffreResultat.textWrappingMode = TextWrappingModes.NoWrap;
            hud.chiffreResultat.enableAutoSizing = true;
            hud.chiffreResultat.fontSizeMin = 30f;
            hud.chiffreResultat.fontSizeMax = 64f;
        }
        if (sessionMemo != session) { sessionMemo = session; lancersPartie = 0; }
        indexMise = Mathf.Clamp(session.IndexMise, 0, mises.Length - 1);
        CreerPointeur();
        AfficherAccueil();
        DebutEntrainement();
    }

    void OnDestroy()
    {
        GameSession.RetenirFin(this, false);
        // Les formes de la roue sont créées en jeu : sans ça elles resteraient en mémoire à chaque visite
        if (centre != null) foreach (MeshFilter f in centre.GetComponentsInChildren<MeshFilter>(true)) Destroy(f.sharedMesh);
    }

    bool TempsEcoule => session is GameSession g && g.TempsEcoule;

    void Update()
    {
        // Chrono écoulé pendant un lancer : il se termine, puis la partie (comme au blackjack)
        if (session is GameSession) GameSession.RetenirFin(this, etat != Etat.Pret || (gomme != null && gomme.Occupee));
        if (session is GameSession g && !g.EnCours) { g.RetourHubSiTerminee(); return; }   // bug B2

        switch (etat)
        {
            case Etat.Pret:
                if (Appui(boutonB)) { Retour(); return; }
                if (session.RoueOuverte) ChangerMise(manette.Pas().y);
                TexteAccueil();   // compte à rebours en direct, puis réouverture
                if (Appui(boutonA)) Lancer();
                break;

            case Etat.Vise:
            case Etat.ViseDouble:
                if (GommeFigee) break;   // aide de la 1re attaque à l'entraînement : on attend B3
                angleRoue = (angleRoue + vitesseTour * Time.deltaTime) % 360f;
                centre.localRotation = Quaternion.Euler(0f, 0f, angleRoue);
                // Tic à chaque case qui passe sous le pointeur
                int c = CaseSousPointeur();
                if (c != caseVue) { caseVue = c; Sons.Jouer(Son.Clac); }
                if (Appui(boutonA)) StartCoroutine(Arret());
                break;

            case Etat.Choix:
                bool b1 = Appui(boutonA);
                if (Appui(boutonB) || TempsEcoule || (b1 && doubleFait)) Garder();   // chrono écoulé : gardé d'office
                else if (b1) LancerDouble();
                break;
        }
    }

    int caseVue = -1;

    // ---------- Mise ----------

    void ChangerMise(int cran)
    {
        if (cran == 0) return;
        int avant = mises[indexMise];
        session.IndexMise = indexMise = Mathf.Clamp(indexMise + cran, 0, mises.Length - 1);
        int difference = mises[indexMise] - avant;
        // Les jetons partent sur la table, ou en reviennent (avec leur son)
        if (difference > 0) JetonsVolants.Miser(this, PointMise, difference);
        else if (difference < 0) JetonsVolants.Gagner(this, PointMise, -difference);
        else Sons.Jouer(Son.Refus);
    }

    // D'où partent les jetons : le haut de la pile de mise, et le milieu de la roue
    Vector3 PointMise => pileMise != null ? pileMise.Sommet + Vector3.back * 0.3f : PointRoue;
    Vector3 PointRoue => centre.position + Vector3.back;

    void AfficherPile(int montant, string note = "")
    {
        if (pileMise != null) pileMise.Afficher(montant, montant > 0 ? $"MISE {montant}{note}" : "");
    }

    void AfficherAccueil()
    {
        etat = Etat.Pret;
        HabillageCases();
        accueilAJour = false;
        TexteAccueil();
    }

    bool accueilAJour;   // les textes ne sont réécrits que si quelque chose change
    (Effet, int, bool, int, bool) accueilVu;

    void TexteAccueil()
    {
        int mise = mises[indexMise];
        bool credit = session.Jetons < mise;
        var etatVu = (session.EffetTour, session.ToursEffet, session.RoueOuverte, indexMise, credit);
        if (accueilAJour && etatVu == accueilVu) return;
        accueilAJour = true;
        accueilVu = etatVu;

        Effet e = session.EffetTour;
        if (hud != null && hud.panneau != null)
            hud.panneau.text = e == Effet.Aucun
                ? $"MISE\n<size=160%><color=#F2CC4E>{mise}</color></size>\n<size=70%>Haut / Bas</size>"
                : $"EFFET\n<size=110%><color={(GameSession.EstBonus(e) ? "#66FF66" : "#FF5A5A")}>{NomLong(e)}</color></size>\n<size=180%>{session.ToursEffet} s</size>";
        if (!session.RoueOuverte)
        {
            AfficherPile(0);
            info.text = $"La gomme dort sur la roue... encore <b>{session.ToursEffet} s</b>\n<size=75%>Profite de ton effet sur les autres machines !   B2 : partir</size>";
            return;
        }
        AfficherPile(mise, credit ? "\n<size=70%><color=#FF5050>à crédit</color></size>" : "");
        info.text = $"MISE : <b>{mise}</b>{(credit ? "  <color=#FF5050>(à crédit)</color>" : "")}   Plus la case est fine, plus elle paie !\n" +
                    "<size=75%>Haut/Bas : mise   B1 : lancer, puis B1 pour l'arrêter   B2 : partir</size>";
    }

    // ---------- Visée ----------

    void Lancer()
    {
        int mise = mises[indexMise];
        // Dette autorisée : le solde peut passer sous zéro. Refusé si la roue est fermée ou le chrono écoulé.
        if (!session.RoueOuverte || !session.MiserADette(mise)) { Sons.Jouer(Son.Refus); return; }
        if (session is GameSession) GameSession.RetenirFin(this, true);   // tout de suite, sans attendre Update
        miseSurTable = mise;
        AfficherPile(mise);
        JetonsVolants.Miser(this, PointMise, mise);

        if (hud != null) hud.MasquerResultat();
        doubleFait = jackpotEfface = false;
        vitesseTour = VitesseLancer;
        lancersPartie++;
        etat = Etat.Vise;
        info.text = "Arrête-la sur une case <color=#F2CC4E>dorée</color> !  (B1)\n<size=75%>B3 : pichenette si la gomme tremble</size>";

        TutoVise();

        // La gomme vise le Jackpot pendant que tu vises
        float chance = chanceGomme + session.BonusChanceGomme;
        if (Entrainement) chance = lancersPartie < 2 ? 0f : PremiereAttaqueAFaire ? 1f : chance * entrainement.facteurChanceAttaque;
        if (gomme != null && vue.jackpot != null && Random.value < chance)
            StartCoroutine(GommeEffaceJackpot());
    }

    IEnumerator GommeEffaceJackpot()
    {
        yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
        if (etat != Etat.Vise) yield break;
        PreparerAttaqueEntrainement();
        gomme.Attaquer(() =>
        {
            jackpotEfface = true;
            Palette.Peindre(vue.jackpot, couleurEfface);
            vue.texteJackpot.text = "PERDU";
            vue.texteJackpot.color = Color.white;
            FlashGomme(1f);
            TutoEfface();
        }, () => FlashGomme(0.6f), null, Entrainement ? entrainement.facteurAlerteGomme : 1f);
    }

    // La gomme a frappé, ou vient d'être contrée : flash rose et secousse
    void FlashGomme(float force) => Secouer(new Color(1f, 0.62f, 0.85f, 0.35f), force);

    void Secouer(Color flash, float tremblement)
    {
        if (hud == null) return;
        hud.LancerFlash(flash);
        hud.Trembler(tremblement);
    }

    void Resultat(string mot, Color couleur, string chiffre, bool fort)
    {
        if (hud != null) hud.AfficherResultat(mot, couleur, chiffre, fort);
    }

    static readonly Color flashOr = new Color(1f, 0.82f, 0.3f, 0.6f), flashVert = new Color(0.4f, 1f, 0.5f, 0.45f),
                          flashRouge = new Color(1f, 0.1f, 0.1f, 0.5f);

    IEnumerator Arret()
    {
        bool double_ = etat == Etat.ViseDouble;
        etat = Etat.Fini;   // bloque les entrées pendant qu'on évalue
        Sons.Jouer(Son.Claque);

        // Si la gomme est en pleine attaque, on attend la fin : elle peut encore effacer le Jackpot
        while (gomme != null && gomme.Occupee) yield return null;

        int i = CaseSousPointeur();
        yield return Clignoter(i);

        if (double_) ResultatDouble(i == 0);
        else ResultatLancer(cases[i]);
    }

    // ---------- Résultat ----------

    void ResultatLancer(CaseRoue c)
    {
        if (c.type == TypeCase.Perdu || (c.type == TypeCase.Jackpot && jackpotEfface))
        {
            int mise = miseSurTable;
            PerdreMise();
            if (gomme != null) gomme.Reagir(true);
            Resultat("PERDU", HUDCasino.Rouge, $"-{mise}", false);
            Secouer(flashRouge, 0.8f);
            info.text = c.type == TypeCase.Jackpot ? "La gomme avait effacé le JACKPOT. Hihi." : "Perdu. Hihi.";
            StartCoroutine(FinDuLancer(Effet.Aucun));
        }
        else if (c.type == TypeCase.Effet && !GameSession.EstBonus(c.effet))
            Malus("MALUS...", c.effet, secondesDeBase, false);
        else
            StartCoroutine(Gagne(c));
    }

    // La mise est perdue : la série casse (Defaite joue aussi le son), la gomme ramasse les jetons
    void PerdreMise()
    {
        session.Defaite(miseSurTable);
        JetonsVolants.Perdre(this, PointMise, gomme != null ? gomme.transform.position : PointRoue, miseSurTable);
        miseSurTable = 0;
        AfficherPile(0);
    }

    // Case rouge, ou bonus raté au quitte ou double : mise perdue, PUIS l'effet (la Double peine ne compte pas pour ce lancer)
    void Malus(string mot, Effet malus, float secondes, bool rate)
    {
        int mise = miseSurTable;
        PerdreMise();
        session.DonnerEffet(malus, secondes);
        if (rate) Sons.Jouer(Son.Bust);
        if (gomme != null) gomme.Reagir(true);
        Resultat(mot, HUDCasino.Rouge, $"{NomLong(malus)}   -{mise}", rate);
        Secouer(flashRouge, rate ? 1.5f : 0.8f);
        info.text = $"<color=#FF5555>{GameSession.NomEffet(malus)}</color>\npendant {secondes:0} s, et ta mise est perdue. Hihi.";
        StartCoroutine(FinDuLancer(malus));
    }

    // Jetons ou bonus : rien n'est encore encaissé, le joueur choisit (garder, ou quitte ou double)
    IEnumerator Gagne(CaseRoue c)
    {
        caseEnJeu = c;
        bool jackpot = c.type == TypeCase.Jackpot;
        if (c.EstGain)
        {
            // La mise revient telle quelle ; seul le gain net est multiplié par la série
            gainEnJeu = session.GainAvecEffets(Mathf.RoundToInt(miseSurTable * (c.gain - 1f)) * session.Multiplicateur);
            Resultat(jackpot ? "JACKPOT !" : NomCase(c) + " !", HUDCasino.Or, $"+{gainEnJeu}", jackpot);
        }
        else
        {
            secondesEnJeu = secondesDeBase;
            Resultat("BONUS !", HUDCasino.Vert, NomLong(c.effet), false);
        }
        if (jackpot) Sons.Jouer(Son.Fanfare);
        if (gomme != null) gomme.Reagir(false);
        Secouer(c.EstGain ? flashOr : flashVert, jackpot ? 1.8f : 1f);

        // Entraînement : le résultat reste visible un instant, puis le tutoriel ; en vraie partie, tout de suite
        if (Entrainement)
        {
            yield return new WaitForSeconds(1.2f);
            if (!c.EstGain) TutoEffet(c.effet);
            TutoDouble(c);
            yield return Tutoriel.Attendre();
        }
        Proposer();
    }

    void Proposer()
    {
        etat = Etat.Choix;
        Sons.Jouer(Son.Gain);
        bool jetons = caseEnJeu.EstGain;
        string quoi = jetons ? $"<color=#F2CC4E><b>+{gainEnJeu}</b> jetons</color>"
                             : $"<color=#66FF66>{GameSession.NomEffet(caseEnJeu.effet)}</color> pendant <b>{secondesEnJeu:0} s</b>";
        string suite = doubleFait ? (jetons ? "B1 ou B2 : encaisser" : "B1 ou B2 : garder")
                     : jetons ? $"B1 : QUITTE OU DOUBLE (+{gainEnJeu * 2} ou tout perdu)   B2 : encaisser"
                     : $"B1 : QUITTE OU DOUBLE ({secondesEnJeu * 2:0} s, ou malus et mise perdue)   B2 : garder";
        info.text = $"{quoi}\n<size=75%>{suite}</size>";
    }

    void Garder()
    {
        Sons.Jouer(Son.Claque);
        int mise = miseSurTable;
        JetonsVolants.Gagner(this, PointMise, mise);   // la mise revient dans tous les cas
        miseSurTable = 0;
        AfficherPile(0);
        if (caseEnJeu.EstGain)
        {
            session.Encaisser(mise + gainEnJeu);
            session.Victoire();                        // série + son
            JetonsVolants.Gagner(this, PointRoue, gainEnJeu);
            Resultat("ENCAISSÉ", HUDCasino.Or, $"+{gainEnJeu}", false);
            info.text = $"<color=#F2CC4E>+{gainEnJeu} jetons</color>" +
                        (session.Multiplicateur > 1 ? $"\n<size=75%>série x{session.Multiplicateur} au prochain gain</size>" : "");
            StartCoroutine(FinDuLancer(Effet.Aucun));
        }
        else
        {
            session.Encaisser(mise);                   // ni gagné ni perdu : la série ne bouge pas
            session.DonnerEffet(caseEnJeu.effet, secondesEnJeu);
            info.text = $"<color=#66FF66>{GameSession.NomEffet(caseEnJeu.effet)}</color>\npendant {secondesEnJeu:0} s sur toutes les machines, mise rendue. Fonce !";
            StartCoroutine(FinDuLancer(caseEnJeu.effet));
        }
    }

    // ---------- Quitte ou double ----------

    void LancerDouble()
    {
        if (hud != null) hud.MasquerResultat();
        HabillageDouble();
        vitesseTour = Mathf.Min(vitesseRoueMax, vitesseTour * accelParDouble);
        etat = Etat.ViseDouble;
        info.text = "Arrête-la sur <b>x2</b> !  (B1)";
        TutoViseDouble();
    }

    void ResultatDouble(bool surX2)
    {
        bool jetons = caseEnJeu.EstGain;
        if (surX2)
        {
            doubleFait = true;
            gainEnJeu *= 2;
            secondesEnJeu *= 2f;
            Sons.Jouer(Son.Fanfare);
            if (gomme != null) gomme.Reagir(false);
            Resultat("DOUBLÉ !", HUDCasino.Or, jetons ? $"+{gainEnJeu}" : $"{secondesEnJeu:0} s", true);
            Secouer(flashOr, 1.3f);
            Proposer();
        }
        else if (!jetons)
            Malus("RATÉ !", GameSession.Miroir(caseEnJeu.effet), secondesEnJeu, true);
        else
        {
            int mise = miseSurTable;
            PerdreMise();
            Sons.Jouer(Son.Bust);
            if (gomme != null) gomme.Reagir(true);
            Resultat("TOUT PERDU !", HUDCasino.Rouge, $"-{mise}", true);
            Secouer(flashRouge, 1.5f);
            info.text = $"<color=#FF5555>Raté !</color> Les {gainEnJeu} jetons s'envolent, et ta mise avec.";
            StartCoroutine(FinDuLancer(Effet.Aucun));
        }
    }

    // ---------- Fin du lancer ----------

    // e : l'effet qui vient d'être donné (Aucun : jetons ou perdu)
    IEnumerator FinDuLancer(Effet e)
    {
        etat = Etat.Fini;
        yield return new WaitForSeconds(e == Effet.Aucun ? dureeResultat : dureeResultatEffet);
        TutoEffet(e);
        if (e != Effet.Aucun) TutoPartout();
        TutoEntreDeuxLancers();
        yield return Tutoriel.Attendre();
        if (hud != null) hud.MasquerResultat();
        AfficherAccueil();
    }

    void Retour()
    {
        etat = Etat.Fini;
        SceneManager.LoadScene(session.sceneHub);
    }

    // Bouton appuyé, sauf pendant la démonstration ou une étape de tutoriel
    static bool Appui(string bouton) => !AttractMode.EntreesBloquees && Input.GetButtonDown(bouton);

    // ---------- Géométrie ----------

    // Le pointeur est en haut. Une roue tournée de "angleRoue" (sens trigo) montre sous le pointeur
    // le point situé à angleRoue degrés dans le sens horaire depuis le haut de la roue.
    int CaseSousPointeur()
    {
        float a = ((angleRoue % 360f) + 360f) % 360f;
        float debut = 0f;
        for (int i = 0; i < anglesTour.Length; i++)
        {
            if (a < debut + anglesTour[i]) return i;
            debut += anglesTour[i];
        }
        return anglesTour.Length - 1;
    }

    // ---------- Visuel provisoire ----------

    // Les cases de jeu (tableau "cases" de l'Inspector), ramenées à 360° en tout
    void HabillageCases()
    {
        int n = cases.Length;
        string[] noms = new string[n];
        Color[] couleurs = new Color[n];
        anglesTour = new float[n];
        float total = 0f;
        for (int i = 0; i < n; i++) total += Mathf.Max(0.1f, cases[i].taille);
        int jackpot = -1;
        for (int i = 0; i < n; i++)
        {
            anglesTour[i] = Mathf.Max(0.1f, cases[i].taille) * 360f / total;
            noms[i] = NomCase(cases[i]);
            couleurs[i] = CouleurCase(cases[i]);
            if (jackpot < 0 && cases[i].type == TypeCase.Jackpot) jackpot = i;
        }
        Montrer(ref vueCases, noms, couleurs, jackpot);
        // Remise à neuf : la gomme a pu effacer le Jackpot
        if (jackpot < 0) return;
        Palette.Peindre(vue.jackpot, couleurJackpot, LueurJackpot);
        vue.texteJackpot.text = noms[jackpot];
        vue.texteJackpot.color = couleurJackpot;
    }

    // Quitte ou double : une case x2, le reste raté
    void HabillageDouble()
    {
        anglesTour = new[] { tailleCaseDouble, 360f - tailleCaseDouble };
        Montrer(ref vueDouble, new[] { "x2", "" }, new[] { couleurGain, couleurPerdu }, -1);
        vue.textes[1].text = caseEnJeu.EstGain ? "PERDU" : "MALUS";
    }

    // Les deux habillages (cases, quitte ou double) sont construits une seule fois, puis montrés à tour de rôle
    class Habillage
    {
        public GameObject racine;
        public TextMeshPro[] textes;
        public Color[] couleurs;
        public Renderer jackpot;            // la case du Jackpot, à part : la gomme peut l'effacer (null s'il n'y en a pas)
        public TextMeshPro texteJackpot;
    }
    Habillage vueCases, vueDouble;

    void Montrer(ref Habillage h, string[] noms, Color[] couleurs, int jackpot)
    {
        if (h == null) h = Construire(noms, couleurs, jackpot);
        vue = h;
        if (vueCases != null) vueCases.racine.SetActive(vueCases == h);
        if (vueDouble != null) vueDouble.racine.SetActive(vueDouble == h);
    }

    Habillage Construire(string[] noms, Color[] couleurs, int jackpot)
    {
        Habillage h = new Habillage { racine = new GameObject("Cases"), textes = new TextMeshPro[noms.Length], couleurs = couleurs };
        h.racine.transform.SetParent(centre, false);
        float r0 = rayon - epaisseurCases / 2f, r1 = rayon + epaisseurCases / 2f;

        // Les cases d'une même couleur ne font qu'un seul objet (un seul dessin par couleur sur la borne)
        Dictionary<Color, List<CombineInstance>> formes = new Dictionary<Color, List<CombineInstance>>();
        List<CombineInstance> traits = new List<CombineInstance>();
        float debut = 0f;
        for (int i = 0; i < noms.Length; i++)
        {
            float a = anglesTour[i];
            if (i == jackpot)
                // Dépasse sur le cercle doré et passe devant les séparations : fine, mais bien visible
                h.jackpot = Secteur("Case JACKPOT", h.racine.transform, r0, r1 + 0.18f, debut, debut + a, couleurs[i], -0.02f).GetComponent<Renderer>();
            else
            {
                if (!formes.TryGetValue(couleurs[i], out List<CombineInstance> l)) formes[couleurs[i]] = l = new List<CombineInstance>();
                l.Add(Forme(MeshSecteur("Case", r0, r1, debut, debut + a, 0f)));
            }
            // Fine séparation sombre au début de la case
            traits.Add(Forme(MeshSecteur("Séparation", r0, r1, debut - 0.4f, debut + 0.4f, -0.01f)));

            float mid = (debut + a / 2f) * Mathf.Deg2Rad;
            float r = i == jackpot ? r1 + 0.36f : rayon + 0.12f;   // Jackpot : trop fin pour un texte, il est écrit au-dessus
            GameObject t = new GameObject("Étiquette");
            t.transform.SetParent(h.racine.transform, false);
            t.transform.localPosition = new Vector3(Mathf.Sin(mid) * r, Mathf.Cos(mid) * r, -0.03f);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, -mid * Mathf.Rad2Deg);
            TextMeshPro tmp = t.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = i == jackpot ? new Vector2(1f, 0.36f)
                : new Vector2(Mathf.Max(0.6f, 2f * rayon * Mathf.Sin(Mathf.Min(180f, a) * Mathf.Deg2Rad / 2f) * 0.88f), epaisseurCases * 0.85f);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.3f;
            tmp.fontSizeMax = 3.4f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.isTextObjectScaleStatic = true;
            tmp.text = noms[i];
            tmp.color = couleurs[i].grayscale > 0.45f ? new Color(0.12f, 0.05f, 0.06f) : Color.white;   // lisible sur sa case
            h.textes[i] = tmp;
            if (i == jackpot) h.texteJackpot = tmp;

            debut += a;
        }
        foreach (KeyValuePair<Color, List<CombineInstance>> f in formes) Objet("Cases", h.racine.transform, Fusionner(f.Value), f.Key);
        Objet("Séparations", h.racine.transform, Fusionner(traits), new Color(0.06f, 0.03f, 0.04f));
        return h;
    }

    static CombineInstance Forme(Mesh m) => new CombineInstance { mesh = m, transform = Matrix4x4.identity };

    static Mesh Fusionner(List<CombineInstance> formes)
    {
        Mesh m = new Mesh { name = "Cases" };
        m.CombineMeshes(formes.ToArray());
        foreach (CombineInstance f in formes) Destroy(f.mesh);
        return m;
    }

    static Color CouleurCase(CaseRoue c)
    {
        switch (c.type)
        {
            case TypeCase.Jetons: return c.gain >= 3f ? couleurGrosGain : couleurGain;
            case TypeCase.Jackpot: return couleurJackpot;
            case TypeCase.Perdu: return couleurPerdu;
            default: return GameSession.EstBonus(c.effet) ? couleurBonus : couleurMalus;
        }
    }

    static string NomCase(CaseRoue c) => c.EstGain ? $"x{c.gain:0.#}" : c.type == TypeCase.Perdu ? "PERDU" : NomCourt(c.effet);

    // Part d'anneau entre les rayons r0 et r1, de a0 à a1 degrés (sens horaire depuis le haut), face à la caméra
    static GameObject Secteur(string nom, Transform parent, float r0, float r1, float a0, float a1, Color couleur, float z) =>
        Objet(nom, parent, MeshSecteur(nom, r0, r1, a0, a1, z), couleur);

    static GameObject Objet(string nom, Transform parent, Mesh m, Color couleur)
    {
        GameObject go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().mesh = m;
        Palette.Peindre(go.AddComponent<MeshRenderer>(), couleur);   // matériau partagé : un par couleur
        return go;
    }

    static Mesh MeshSecteur(string nom, float r0, float r1, float a0, float a1, float z)
    {
        int n = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / 3f));   // un sommet tous les 3° : bord bien rond
        Vector3[] v = new Vector3[(n + 1) * 2];
        Vector3[] normales = new Vector3[v.Length];
        int[] tri = new int[n * 6];
        for (int k = 0; k <= n; k++)
        {
            float ang = Mathf.Lerp(a0, a1, k / (float)n) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f);
            v[k * 2] = dir * r0 + new Vector3(0f, 0f, z);
            v[k * 2 + 1] = dir * r1 + new Vector3(0f, 0f, z);
            normales[k * 2] = normales[k * 2 + 1] = Vector3.back;   // face tournée vers la caméra (-Z)
            if (k < n)
            {
                int b = k * 2, o = k * 6;
                // Sens horaire vu depuis -Z (la caméra) : triangles visibles
                tri[o] = b; tri[o + 1] = b + 1; tri[o + 2] = b + 3;
                tri[o + 3] = b; tri[o + 4] = b + 3; tri[o + 5] = b + 2;
            }
        }
        Mesh m = new Mesh { name = nom };
        m.vertices = v;
        m.normals = normales;
        m.triangles = tri;
        m.RecalculateBounds();
        return m;
    }

    // La case gagnante clignote : une part claire posée dessus, montrée / cachée
    IEnumerator Clignoter(int i)
    {
        float debut = 0f;
        for (int k = 0; k < i; k++) debut += anglesTour[k];
        Color clair = Color.Lerp(vue.couleurs[i], Color.white, 0.6f);
        GameObject eclat = Secteur("Éclat", centre, rayon - epaisseurCases / 2f, rayon + epaisseurCases / 2f, debut, debut + anglesTour[i], clair, -0.025f);
        for (int k = 0; k < 6; k++)
        {
            eclat.SetActive(k % 2 == 0);
            yield return new WaitForSeconds(0.1f);
        }
        Destroy(eclat.GetComponent<MeshFilter>().sharedMesh);
        Destroy(eclat);
    }

    void CreerPointeur()
    {
        float r0 = rayon - epaisseurCases / 2f, r1 = rayon + epaisseurCases / 2f;
        Secteur("Moyeu", centre, 0f, r0, 0f, 360f, new Color(0.30f, 0.05f, 0.06f), 0f);
        // Les deux cercles dorés en un seul objet
        CombineInstance[] ors = new CombineInstance[2];
        ors[0].mesh = MeshSecteur("Anneau", r1, r1 + 0.18f, 0f, 360f, 0f);
        ors[1].mesh = MeshSecteur("Bord moyeu", r0 - 0.08f, r0, 0f, 360f, -0.005f);
        ors[0].transform = ors[1].transform = Matrix4x4.identity;
        Mesh dores = new Mesh { name = "Cercles dorés" };
        dores.CombineMeshes(ors);
        Destroy(ors[0].mesh);
        Destroy(ors[1].mesh);
        Objet("Cercles dorés", centre, dores, new Color(0.95f, 0.80f, 0.30f) * 0.85f);

        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(p.GetComponent<Collider>());
        p.name = "Pointeur";
        p.transform.position = centre.position + new Vector3(0f, rayon + epaisseurCases / 2f + 0.35f, -0.2f);
        p.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
        p.transform.localScale = new Vector3(0.45f, 0.45f, 0.1f);
        Palette.Peindre(p.GetComponent<Renderer>(), new Color(0.95f, 0.91f, 0.85f));   // couleur de Tristan, matériau partagé
    }

    // Sur une seule ligne
    static string NomLong(Effet e) => NomCourt(e).Replace("-\n", "").Replace("\n", " ");

    static string NomCourt(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return "GAINS\nDOUBLÉS";   // l'EFFET ; le JACKPOT x10 est une case de jetons
            case Effet.Taxe: return "TAXE";
            case Effet.SerieProtegee: return "SÉRIE\nPROT.";
            case Effet.SerieBloquee: return "SÉRIE\nBLOQUÉE";
            case Effet.Assurance: return "ASSU-\nRANCE";
            case Effet.DoublePeine: return "DOUBLE\nPEINE";
            case Effet.Museliere: return "MUSE-\nLIÈRE";
            case Effet.GommeEnragee: return "GOMME\nENRAGÉE";
            default: return "";
        }
    }
}
