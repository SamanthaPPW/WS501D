using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Effet = GameSession.Effet;

// La roulette HYBRIDE (scène "Roulette") : une vraie roulette (rouge, noir, zéro vert), mais on l'arrête à l'adresse.
//   MISE  : Haut/Bas = mise, Gauche/Droite = pari ROUGE (x2), NOIR (x2) ou VERT (x14). B1 = lancer, B2 = partir.
//           Dette permise, comme au blackjack et à la machine à sous.
//   VISÉE : B1 arrête la roue net. Elle tourne plus vite à chaque lancer dans la partie.
//   CASES : la couleur pariée = gagné (la mise revient, multipliée) ; l'autre couleur, ou le zéro non parié = perdu ;
//           une case DORÉE = mise rendue + un effet bonus de 20 s sur toutes les machines.
//           Réglables dans l'Inspector (tableau "casesRoulette"). Le zéro est tout fin : c'est lui qui paie x14.
//   EFFETS : la roue est jouable tout le temps. Un nouvel effet remplace l'ancien ; le même effet se prolonge.
//   SÉRIE : le multiplicateur ne s'applique qu'au gain net, comme au blackjack (mise 10 sur rouge, série x3 : 10 + 10 x 3).
//   QUITTE OU DOUBLE, une seule fois (case x2, roue plus rapide) : sur des jetons, le gain double ou tout est perdu ;
//           sur un bonus, sa durée double, ou le malus correspondant (et la mise est perdue).
//   GOMME : pendant qu'on vise, elle peut effacer la case visée (la prochaine de ta couleur sous la pointe,
//           le zéro si tu as parié VERT) : elle devient PERDU pour ce lancer. B3 = pichenette.
// Équilibrage simulé : Docs/audit/sim/sim_roulette.py (mêmes chiffres à tenir à jour des deux côtés).
// Entraînement : roue ralentie et tutoriel pas à pas (RouletteTutoriel.cs).
public partial class Roulette : MonoBehaviour
{
    enum Etat { Pret, Vise, Choix, ViseDouble, Fini }

    public enum TypeCase { Rouge, Noir, Vert, Bonus }
    public enum Pari { Rouge, Noir, Vert }

    [System.Serializable]
    public class CaseRoue
    {
        public TypeCase type;
        [Tooltip("Cases dorées (Bonus) : l'effet donné")]
        public Effet effet;
        [Tooltip("Taille relative (le total est ramené à 360° tout seul)")]
        [Range(0.5f, 60f)] public float taille;

        public bool EstBonus => type == TypeCase.Bonus;
    }

    // Tailles retenues par la simulation (sim_roulette.py) : ramenées à 360°, rouge / noir 10,2°, zéro 1,7°, dorée 7,9°
    public const float TailleCouleur = 9f, TailleVert = 1.5f, TailleOr = 7f;

    // Comme une vraie roulette : 37 cases. Le zéro, puis rouge et noir en alternance, coupés par 4 cases dorées.
    // Le zéro est entre un noir et un rouge, loin des cases dorées (sinon on viserait la frontière : raté = mise rendue).
    static CaseRoue[] CasesParDefaut()
    {
        Effet[] bonus = { Effet.Jackpot, Effet.Museliere, Effet.SerieProtegee, Effet.Assurance };
        int[] paires = { 2, 4, 4, 4, 2 };
        List<CaseRoue> l = new List<CaseRoue> { new CaseRoue { type = TypeCase.Vert, taille = TailleVert } };
        for (int g = 0; g < paires.Length; g++)
        {
            for (int k = 0; k < paires[g]; k++)
            {
                l.Add(new CaseRoue { type = TypeCase.Rouge, taille = TailleCouleur });
                l.Add(new CaseRoue { type = TypeCase.Noir, taille = TailleCouleur });
            }
            if (g < bonus.Length) l.Add(new CaseRoue { type = TypeCase.Bonus, effet = bonus[g], taille = TailleOr });
        }
        return l.ToArray();
    }

    [Header("Références (remplies par Tools > Construire la scène Roulette)")]
    public Transform centre;
    public TMP_Text info;                       // consignes (bandeau du bas si le HUD existe)
    public HUDCasino hud;                       // HUD façon blackjack (optionnel)
    public Gomme gomme;
    public PileJetons pileMise;                 // la mise, posée à gauche de la roue (optionnelle)
    [Tooltip("Tapis des paris (optionnel), dans l'ordre ROUGE, NOIR, VERT : le cadre du pari choisi s'allume")]
    public Renderer[] cadresPari;
    public TMP_Text[] textesPari;

    [Header("Entrées")]
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";

    [Header("Mise")]
    public int[] mises = { 1, 5, 10, 25 };      // mêmes crans que la machine à sous (cran partagé)

    [Header("Paris : ce que rend la case, mise comprise")]
    public int gainCouleur = 2;                 // ROUGE, NOIR
    public int gainVert = 14;                   // le zéro

    [Header("Cases, dans le sens horaire (rouge et noir alternent)")]
    public CaseRoue[] casesRoulette = CasesParDefaut();

    [Header("Réglages")]
    public float secondesDeBase = 20f;          // durée de l'effet gagné
    public float rayon = 2.2f;                  // milieu des cases
    public float epaisseurCases = 1.4f;         // largeur de l'anneau des cases
    public float vitesseRoue = 120f;            // degrés par seconde au 1er lancer de la partie
    public float accelParLancer = 1.2f;         // x1.2 à chaque lancer suivant dans la partie
    public float vitesseRoueMax = 300f;
    public float accelParDouble = 1.3f;         // la roue tourne x1.3 plus vite pendant le quitte ou double
    [Tooltip("Taille de la case x2 du quitte ou double, en degrés")]
    public float caseDouble = 20f;
    public float chanceGomme = 0.5f;
    public float dureeResultat = 1.8f;          // résultat à l'écran (jetons, perdu)
    public float dureeResultatEffet = 2.5f;     // ... plus long pour lire un effet

    static readonly Color couleurRouge = new Color(0.72f, 0.04f, 0.06f), couleurNoir = new Color(0.05f, 0.05f, 0.06f),
                          couleurVert = new Color(0.02f, 0.55f, 0.2f), couleurOr = new Color(0.95f, 0.8f, 0.3f),
                          couleurEfface = new Color(0.5f, 0.5f, 0.5f), cadreEteint = new Color(0.25f, 0.2f, 0.12f);
    const float LueurOr = 0.35f, LueurVert = 0.5f, LueurCadre = 0.6f;

    Etat etat = Etat.Pret;
    Habillage vue;                      // les cases affichées en ce moment
    float[] anglesTour;
    float angleRoue;                    // rotation actuelle de la roue (sens trigo, degrés)
    float vitesseTour;
    Partie session;                     // vraie partie ou entraînement (choisi dans le hub)

    // Le lancer en cours
    int indexMise;
    Pari pari;
    int miseSurTable;                   // payée, pas encore réglée
    int caseEffacee = -1;               // par la gomme, pour ce lancer
    GameObject voileEfface;
    CaseRoue caseEnJeu;                 // case gagnée, en attente du choix (garder / quitte ou double)
    int gainEnJeu;                      // jetons gagnés en plus de la mise (série comprise)
    float secondesEnJeu;                // durée du bonus gagné
    bool doubleFait;

    // Lancers de la partie en cours (la roue accélère) et dernier pari ; remis à zéro pour un nouveau joueur
    static Partie sessionMemo;
    static int lancersPartie;
    static Pari pariMemo;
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
        if (sessionMemo != session) { sessionMemo = session; lancersPartie = 0; pariMemo = Pari.Rouge; }
        indexMise = Mathf.Clamp(session.IndexMise, 0, mises.Length - 1);
        pari = pariMemo;
        CreerPointeur();
        MajTapis();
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
                Vector2Int pas = manette.Pas();
                ChangerMise(pas.y);
                ChangerPari(pas.x);
                TexteAccueil();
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

    // ---------- Mise et pari ----------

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

    // Gauche / Droite : ROUGE, NOIR, VERT (sans boucler, comme la mise)
    void ChangerPari(int cran)
    {
        if (cran == 0) return;
        int n = Mathf.Clamp((int)pari + cran, 0, 2);
        if (n == (int)pari) { Sons.Jouer(Son.Refus); return; }
        pari = pariMemo = (Pari)n;
        Sons.Jouer(Son.Clac);
        MajTapis();
    }

    int GainPari => pari == Pari.Vert ? gainVert : gainCouleur;
    static string NomPari(Pari p) => p == Pari.Rouge ? "ROUGE" : p == Pari.Noir ? "NOIR" : "VERT";
    static string HexPari(Pari p) => p == Pari.Rouge ? "#FF4A4A" : p == Pari.Noir ? "#D8D8D8" : "#3BE070";
    string PariEnCouleur => $"<color={HexPari(pari)}><b>{NomPari(pari)}</b></color>";

    // La case i fait gagner le pari en cours
    bool Gagnante(int i)
    {
        TypeCase t = casesRoulette[i].type;
        return (t == TypeCase.Rouge && pari == Pari.Rouge) || (t == TypeCase.Noir && pari == Pari.Noir) || (t == TypeCase.Vert && pari == Pari.Vert);
    }

    // Le tapis : le cadre du pari choisi s'allume (matériaux partagés de la Palette)
    void MajTapis()
    {
        for (int i = 0; cadresPari != null && i < cadresPari.Length; i++)
            if (i == (int)pari) Palette.Peindre(cadresPari[i], couleurOr, LueurCadre);
            else Palette.Peindre(cadresPari[i], cadreEteint);
        for (int i = 0; textesPari != null && i < textesPari.Length && i < 3; i++)
            if (textesPari[i] != null) textesPari[i].text = $"{NomPari((Pari)i)}\n<size=70%>x{((Pari)i == Pari.Vert ? gainVert : gainCouleur)}</size>";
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
    (int, Pari, bool) accueilVu;

    void TexteAccueil()
    {
        int mise = mises[indexMise];
        bool credit = session.Jetons < mise;
        var etatVu = (indexMise, pari, credit);
        if (accueilAJour && etatVu == accueilVu) return;
        accueilAJour = true;
        accueilVu = etatVu;

        if (hud != null && hud.panneau != null)
            hud.panneau.text = $"MISE <size=130%><color=#F2CC4E>{mise}</color></size>\n<size=60%>Haut / Bas</size>\n<size=40%> </size>\n" +
                               $"PARI\n<size=120%>{PariEnCouleur} x{GainPari}</size>\n<size=60%>Gauche / Droite</size>";
        AfficherPile(mise, $"\n<size=70%>sur {PariEnCouleur}</size>" + (credit ? "\n<size=70%><color=#FF5050>à crédit</color></size>" : ""));
        info.text = $"<b>{mise}</b> sur {PariEnCouleur} (x{GainPari}){(credit ? "  <color=#FF5050>(à crédit)</color>" : "")}   " +
                    "Case <color=#F2CC4E>dorée</color> : mise rendue + bonus !\n" +
                    "<size=75%>Haut/Bas : mise   Gauche/Droite : pari   B1 : lancer, puis B1 pour l'arrêter   B2 : partir</size>";
    }

    // ---------- Visée ----------

    void Lancer()
    {
        int mise = mises[indexMise];
        // Dette autorisée : le solde peut passer sous zéro. Refusé si le chrono est écoulé.
        if (!session.MiserADette(mise)) { Sons.Jouer(Son.Refus); return; }
        if (session is GameSession) GameSession.RetenirFin(this, true);   // tout de suite, sans attendre Update
        miseSurTable = mise;
        AfficherPile(mise, $"\n<size=70%>sur {PariEnCouleur}</size>");
        JetonsVolants.Miser(this, PointMise, mise);

        if (hud != null) hud.MasquerResultat();
        doubleFait = false;
        vitesseTour = VitesseLancer;
        lancersPartie++;
        etat = Etat.Vise;
        info.text = $"Arrête-la sur du {PariEnCouleur} !  (B1)   ou sur une case <color=#F2CC4E>dorée</color>\n<size=75%>B3 : pichenette si la gomme tremble</size>";

        TutoVise();

        // La gomme vise ta case pendant que tu vises
        float chance = chanceGomme + session.BonusChanceGomme;
        if (Entrainement) chance = lancersPartie < 2 ? 0f : PremiereAttaqueAFaire ? 1f : chance * entrainement.facteurChanceAttaque;
        if (gomme != null && Random.value < chance)
            StartCoroutine(GommeEfface());
    }

    IEnumerator GommeEfface()
    {
        yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
        if (etat != Etat.Vise) yield break;
        PreparerAttaqueEntrainement();
        gomme.Attaquer(() =>
        {
            if (vue != vueCases) return;
            EffacerCase(CibleGomme());
            FlashGomme(1f);
            TutoEfface();
        }, () => FlashGomme(0.6f), null, Entrainement ? entrainement.facteurAlerteGomme : 1f);
    }

    // La case visée : celle de ta couleur sous la pointe, sinon la prochaine qui arrive (la roue avance dans l'ordre des cases)
    int CibleGomme()
    {
        int n = casesRoulette.Length, i0 = CaseSousPointeur();
        for (int k = 0; k < n; k++)
        {
            int i = (i0 + k) % n;
            if (Gagnante(i)) return i;
        }
        return -1;
    }

    // Un voile gris posé sur la case (retiré au retour à l'accueil) : elle vaut PERDU pour ce lancer
    void EffacerCase(int i)
    {
        if (i < 0) return;
        RestaurerCase();
        caseEffacee = i;
        float debut = DebutCase(i);
        bool fine = i == vueCases.fine;
        voileEfface = Secteur("Case effacée", vueCases.racine.transform, rayon - epaisseurCases / 2f, rayon + epaisseurCases / 2f + (fine ? 0.18f : 0f),
                              debut, debut + anglesTour[i], couleurEfface, fine ? -0.022f : -0.015f);
        vueCases.textes[i].text = "X";
        vueCases.textes[i].color = Color.white;
    }

    void RestaurerCase()
    {
        if (voileEfface != null)
        {
            Destroy(voileEfface.GetComponent<MeshFilter>().sharedMesh);
            Destroy(voileEfface);
            voileEfface = null;
        }
        if (caseEffacee >= 0 && vueCases != null)
        {
            vueCases.textes[caseEffacee].text = vueCases.noms[caseEffacee];
            vueCases.textes[caseEffacee].color = vueCases.encres[caseEffacee];
        }
        caseEffacee = -1;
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

        // Si la gomme est en pleine attaque, on attend la fin : elle peut encore effacer ta case
        while (gomme != null && gomme.Occupee) yield return null;

        int i = CaseSousPointeur();
        yield return Clignoter(i);

        if (double_) ResultatDouble(i == 0);
        else ResultatLancer(i);
    }

    // ---------- Résultat ----------

    void ResultatLancer(int i)
    {
        CaseRoue c = casesRoulette[i];
        if (i == caseEffacee) Perdu("EFFACÉ !", "La gomme avait effacé ta case. Hihi.");
        else if (c.EstBonus || Gagnante(i)) StartCoroutine(Gagne(c));
        else if (c.type == TypeCase.Vert) Perdu("ZÉRO !", "Le zéro ! Ni rouge ni noir : perdu. Hihi.");
        else Perdu("PERDU", $"{NomType(c.type)}... et tu avais parié {PariEnCouleur}. Hihi.");
    }

    void Perdu(string mot, string texte)
    {
        int mise = miseSurTable;
        PerdreMise();
        if (gomme != null) gomme.Reagir(true);
        Resultat(mot, HUDCasino.Rouge, $"-{mise}", false);
        Secouer(flashRouge, 0.8f);
        info.text = texte;
        StartCoroutine(FinDuLancer(Effet.Aucun));
    }

    // La mise est perdue : la série casse (Defaite joue aussi le son), la gomme ramasse les jetons
    void PerdreMise()
    {
        session.Defaite(miseSurTable);
        JetonsVolants.Perdre(this, PointMise, gomme != null ? gomme.transform.position : PointRoue, miseSurTable);
        miseSurTable = 0;
        AfficherPile(0);
    }

    // Bonus raté au quitte ou double : mise perdue, PUIS le malus (la Double peine ne compte pas pour ce lancer)
    void Malus(string mot, Effet malus, float secondes, bool rate)
    {
        int mise = miseSurTable;
        PerdreMise();
        session.DonnerEffet(malus, secondes);
        if (rate) Sons.Jouer(Son.Bust);
        if (gomme != null) gomme.Reagir(true);
        Resultat(mot, HUDCasino.Rouge, $"{NomLong(malus)}   -{mise}", rate);
        Secouer(flashRouge, rate ? 1.5f : 0.8f);
        info.text = $"<color=#FF5555>{GameSession.NomEffet(malus)}</color>\npendant {session.ToursEffet} s, et ta mise est perdue. Hihi.";
        StartCoroutine(FinDuLancer(malus));
    }

    // Couleur pariée ou case dorée : rien n'est encore encaissé, le joueur choisit (garder, ou quitte ou double)
    IEnumerator Gagne(CaseRoue c)
    {
        caseEnJeu = c;
        bool vert = c.type == TypeCase.Vert;
        if (!c.EstBonus)
        {
            // La mise revient telle quelle ; seul le gain net est multiplié par la série
            gainEnJeu = session.GainAvecEffets(miseSurTable * (GainPari - 1) * session.Multiplicateur);
            Resultat(vert ? "ZÉRO !" : NomType(c.type) + " !", HUDCasino.Or, $"+{gainEnJeu}", vert);
        }
        else
        {
            secondesEnJeu = secondesDeBase;
            Resultat("BONUS !", HUDCasino.Vert, NomLong(c.effet), false);
        }
        if (vert) Sons.Jouer(Son.Fanfare);
        if (gomme != null) gomme.Reagir(false);
        Secouer(c.EstBonus ? flashVert : flashOr, vert ? 1.8f : 1f);

        // Entraînement : le résultat reste visible un instant, puis le tutoriel ; en vraie partie, tout de suite
        if (Entrainement)
        {
            yield return new WaitForSeconds(1.2f);
            if (c.EstBonus) TutoEffet(c.effet);
            TutoDouble(c);
            yield return Tutoriel.Attendre();
        }
        Proposer();
    }

    void Proposer()
    {
        etat = Etat.Choix;
        Sons.Jouer(Son.Gain);
        bool jetons = !caseEnJeu.EstBonus;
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
        if (!caseEnJeu.EstBonus)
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
            Effet avant = session.EffetTour;
            session.Encaisser(mise);                   // ni gagné ni perdu : la série ne bouge pas
            session.DonnerEffet(caseEnJeu.effet, secondesEnJeu);
            string nom = $"<color=#66FF66>{GameSession.NomEffet(caseEnJeu.effet)}</color>";
            info.text = avant == caseEnJeu.effet ? $"{nom}\nprolongé : encore {session.ToursEffet} s sur toutes les machines, mise rendue !"
                      : avant != Effet.Aucun ? $"{nom}\npendant {session.ToursEffet} s, à la place de {NomLong(avant)}. Mise rendue !"
                      : $"{nom}\npendant {session.ToursEffet} s sur toutes les machines, mise rendue. Fonce !";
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
        bool jetons = !caseEnJeu.EstBonus;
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

    float DebutCase(int i)
    {
        float debut = 0f;
        for (int k = 0; k < i; k++) debut += anglesTour[k];
        return debut;
    }

    // ---------- Visuel provisoire ----------

    // Les cases de jeu (tableau "casesRoulette" de l'Inspector), ramenées à 360° en tout
    void HabillageCases()
    {
        RestaurerCase();   // la gomme a pu effacer une case au lancer d'avant
        int n = casesRoulette.Length;
        anglesTour = new float[n];
        float total = 0f;
        for (int i = 0; i < n; i++) total += Mathf.Max(0.1f, casesRoulette[i].taille);
        for (int i = 0; i < n; i++) anglesTour[i] = Mathf.Max(0.1f, casesRoulette[i].taille) * 360f / total;
        if (vueCases == null)
        {
            string[] noms = new string[n];
            Color[] couleurs = new Color[n];
            float[] lueurs = new float[n];
            bool[] radial = new bool[n];
            int fine = -1, numero = 0;
            for (int i = 0; i < n; i++)
            {
                CaseRoue c = casesRoulette[i];
                switch (c.type)
                {
                    case TypeCase.Rouge: couleurs[i] = couleurRouge; noms[i] = (++numero).ToString(); break;
                    case TypeCase.Noir: couleurs[i] = couleurNoir; noms[i] = (++numero).ToString(); break;
                    case TypeCase.Vert: couleurs[i] = couleurVert; lueurs[i] = LueurVert; noms[i] = "0"; if (fine < 0) fine = i; break;
                    default: couleurs[i] = couleurOr; lueurs[i] = LueurOr; noms[i] = NomOr(c.effet); radial[i] = true; break;
                }
            }
            vueCases = Construire(noms, couleurs, lueurs, radial, fine);
        }
        Montrer(vueCases);
    }

    // Quitte ou double : une case x2, le reste raté
    void HabillageDouble()
    {
        anglesTour = new[] { caseDouble, 360f - caseDouble };
        if (vueDouble == null)
            vueDouble = Construire(new[] { "x2", "" }, new[] { couleurOr, couleurNoir }, new[] { LueurOr, 0f }, new[] { false, false }, -1);
        Montrer(vueDouble);
        vue.textes[1].text = caseEnJeu.EstBonus ? "MALUS" : "PERDU";
    }

    // Les deux habillages (cases, quitte ou double) sont construits une seule fois, puis montrés à tour de rôle
    class Habillage
    {
        public GameObject racine;
        public TextMeshPro[] textes;
        public string[] noms;
        public Color[] couleurs, encres;
        public int fine = -1;               // la case trop fine pour un texte (le zéro) : écrite au-dessus, dépasse de l'anneau
    }
    Habillage vueCases, vueDouble;

    void Montrer(Habillage h)
    {
        vue = h;
        if (vueCases != null) vueCases.racine.SetActive(vueCases == h);
        if (vueDouble != null) vueDouble.racine.SetActive(vueDouble == h);
    }

    Habillage Construire(string[] noms, Color[] couleurs, float[] lueurs, bool[] radial, int fine)
    {
        int n = noms.Length;
        Habillage h = new Habillage { racine = new GameObject("Cases"), textes = new TextMeshPro[n], noms = noms, couleurs = couleurs, encres = new Color[n], fine = fine };
        h.racine.transform.SetParent(centre, false);
        float r0 = rayon - epaisseurCases / 2f, r1 = rayon + epaisseurCases / 2f;

        // Les cases d'une même couleur ne font qu'un seul objet (un seul dessin par couleur sur la borne)
        Dictionary<(Color, float), List<CombineInstance>> formes = new Dictionary<(Color, float), List<CombineInstance>>();
        List<CombineInstance> traits = new List<CombineInstance>();
        float debut = 0f;
        for (int i = 0; i < n; i++)
        {
            float a = anglesTour[i];
            if (i == fine)
                // Dépasse sur le cercle doré et passe devant les séparations : fine, mais bien visible
                Secteur("Case ZÉRO", h.racine.transform, r0, r1 + 0.18f, debut, debut + a, couleurs[i], -0.02f, lueurs[i]);
            else
            {
                if (!formes.TryGetValue((couleurs[i], lueurs[i]), out List<CombineInstance> l)) formes[(couleurs[i], lueurs[i])] = l = new List<CombineInstance>();
                l.Add(Forme(MeshSecteur("Case", r0, r1, debut, debut + a, 0f)));
            }
            // Fine séparation dorée sombre au début de la case
            traits.Add(Forme(MeshSecteur("Séparation", r0, r1, debut - 0.25f, debut + 0.25f, -0.01f)));

            float mid = (debut + a / 2f) * Mathf.Deg2Rad;
            float corde = 2f * rayon * Mathf.Sin(Mathf.Min(180f, a) * Mathf.Deg2Rad / 2f);
            GameObject t = new GameObject("Étiquette");
            t.transform.SetParent(h.racine.transform, false);
            TextMeshPro tmp = t.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            if (i == fine)
            {
                // Trop fine pour un texte : écrite au-dessus de l'anneau
                t.transform.localPosition = new Vector3(Mathf.Sin(mid) * (r1 + 0.36f), Mathf.Cos(mid) * (r1 + 0.36f), -0.03f);
                t.transform.localRotation = Quaternion.Euler(0f, 0f, -mid * Mathf.Rad2Deg);
                tmp.rectTransform.sizeDelta = new Vector2(0.6f, 0.34f);
            }
            else if (radial[i])
            {
                // Écrite le long du rayon : les cases dorées sont fines mais longues
                t.transform.localPosition = new Vector3(Mathf.Sin(mid) * rayon, Mathf.Cos(mid) * rayon, -0.03f);
                t.transform.localRotation = Quaternion.Euler(0f, 0f, 90f - mid * Mathf.Rad2Deg);
                tmp.rectTransform.sizeDelta = new Vector2(epaisseurCases * 0.92f, corde * 0.9f);
            }
            else
            {
                // Numéro vers l'extérieur de la case, comme sur une vraie roulette
                float r = r1 - 0.28f;
                t.transform.localPosition = new Vector3(Mathf.Sin(mid) * r, Mathf.Cos(mid) * r, -0.03f);
                t.transform.localRotation = Quaternion.Euler(0f, 0f, -mid * Mathf.Rad2Deg);
                tmp.rectTransform.sizeDelta = n <= 2 ? new Vector2(corde * 0.8f, epaisseurCases * 0.85f) : new Vector2(corde * 0.92f, 0.42f);
                if (n <= 2) t.transform.localPosition = new Vector3(Mathf.Sin(mid) * rayon, Mathf.Cos(mid) * rayon, -0.03f);
            }
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.3f;
            tmp.fontSizeMax = 3.4f;
            tmp.fontStyle = FontStyles.Bold;
            tmp.textWrappingMode = TextWrappingModes.NoWrap;
            tmp.isTextObjectScaleStatic = true;
            tmp.text = noms[i];
            tmp.color = h.encres[i] = couleurs[i].grayscale > 0.45f ? new Color(0.12f, 0.05f, 0.06f) : Color.white;   // lisible sur sa case
            h.textes[i] = tmp;

            debut += a;
        }
        foreach (KeyValuePair<(Color, float), List<CombineInstance>> f in formes)
            Objet("Cases", h.racine.transform, Fusionner(f.Value), f.Key.Item1, f.Key.Item2);
        Objet("Séparations", h.racine.transform, Fusionner(traits), new Color(0.55f, 0.45f, 0.2f));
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

    static string NomType(TypeCase t) => t == TypeCase.Rouge ? "ROUGE" : t == TypeCase.Noir ? "NOIR" : t == TypeCase.Vert ? "ZÉRO" : "BONUS";

    // Part d'anneau entre les rayons r0 et r1, de a0 à a1 degrés (sens horaire depuis le haut), face à la caméra
    static GameObject Secteur(string nom, Transform parent, float r0, float r1, float a0, float a1, Color couleur, float z, float lueur = 0f) =>
        Objet(nom, parent, MeshSecteur(nom, r0, r1, a0, a1, z), couleur, lueur);

    static GameObject Objet(string nom, Transform parent, Mesh m, Color couleur, float lueur = 0f)
    {
        GameObject go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().mesh = m;
        Palette.Peindre(go.AddComponent<MeshRenderer>(), couleur, lueur);   // matériau partagé : un par couleur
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
        float debut = DebutCase(i);
        Color clair = Color.Lerp(vue == vueCases && i == caseEffacee ? couleurEfface : vue.couleurs[i], Color.white, 0.6f);
        float r1 = rayon + epaisseurCases / 2f + (i == vue.fine ? 0.18f : 0f);
        GameObject eclat = Secteur("Éclat", centre, rayon - epaisseurCases / 2f, r1, debut, debut + anglesTour[i], clair, -0.025f);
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

    // Sur une case dorée, écrit le long du rayon
    static string NomOr(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return "GAINS x2";
            case Effet.SerieProtegee: return "SÉRIE PROT.";
            default: return NomLong(e);
        }
    }

    static string NomCourt(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return "GAINS\nDOUBLÉS";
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
