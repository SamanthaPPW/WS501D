using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Machine à sous où le joueur a la main :
//   MISE     : joystick haut/bas pour choisir la mise, B1 pour lancer.
//   ROTATION : B1 arrête les rouleaux un par un (timing). Plus la machine chauffe, plus ils vont vite.
//              La gomme peut attaquer : elle efface le 7 d'un rouleau encore en rotation.
//              B3 au bon moment = pichenette, le 7 est sauvé.
//   DÉCALAGE : (nudge) joystick gauche/droite choisit un rouleau, haut/bas le décale d'un cran
//              pour 1 jeton, 2 décalages max. B1 valide. La gomme peut MANGER un décalage (B3 pour la contrer).
//   (FRÉNÉSIE : désactivée par défaut, case "activerFrenesie" dans l'Inspector.)
//   QUITTE OU DOUBLE : après un gain, B1 = doubler (barre de timing, la zone verte rétrécit),
//              B2 = encaisser. Rater = tout perdre.
public class SlotMachine : MonoBehaviour
{
    enum Etat { Mise, Rotation, Decalage, Resultat, Frenesie, QuitteOuDouble, Fini }

    [Header("Références (remplies par Tools > Construire la scène Slot)")]
    public TextMeshPro[] rouleaux = new TextMeshPro[3];   // chaque texte affiche 3 lignes
    public Renderer[] cadres = new Renderer[3];            // fond de chaque rouleau (surbrillance)
    public TextMeshPro info;                               // consignes / résultat
    public Gomme gomme;
    public Transform barreDouble;                          // barre du quitte ou double
    public Transform zoneDouble;                           // zone verte (enfant de la barre)
    public Transform curseurDouble;                        // curseur (enfant de la barre)

    [Header("Entrées")]
    public string axeH = "P1_Horizontal";
    public string axeV = "P1_Vertical";
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";
    public float deadZone = 0.5f;

    [Header("Équilibrage")]
    public int[] mises = { 1, 5, 10, 25 };
    public float vitesseBase = 5f;             // symboles par seconde
    public float accelParChauffe = 1f;         // + vitesse par cran de chauffe
    public float vitesseMax = 16f;
    public float chanceGommeBase = 0.45f;      // chance d'attaque une fois la cadence au maximum
    public float chanceMangerDecalage = 0.5f;  // idem pour manger un décalage

    [Header("Cadence de la gomme : douce au début, de plus en plus serrée")]
    public int toursDeGrace = 2;               // premiers tours sur la machine (dans la partie) sans aucune attaque
    public float rampeSecondes = 90f;          // temps de partie pour passer de la cadence débutant à la cadence max
    public float chanceDebut = 0.15f;          // chance d'attaque au début (monte jusqu'à chanceGommeBase)
    public float chanceMangerDebut = 0.15f;    // idem pour manger un décalage (monte jusqu'à chanceMangerDecalage)
    public float delaiEntreAttaquesDebut = 12f;  // secondes minimum entre deux attaques au début
    public float delaiEntreAttaquesFin = 6f;     // ... et à la fin
    public float chanceMax = 0.6f;             // plafond : jamais plus de 60 % de chances d'attaque, quoi qu'il arrive
    public float alerteMinMachine = 0.6f;      // l'alerte ne descend jamais sous 0,6 s ici (même gomme usée et furieuse)
    public float alerteDebut = 1.5f;           // alerte 1.5x plus longue au début (temps de réaction), puis normale
    public bool activerFrenesie = false;       // testée et jugée trop confuse : un triple mène directement au quitte ou double
    public int lancersFrenesie = 5;
    public float accelFrenesie = 1.5f;         // vitesse des rouleaux x ça pendant la Frénésie
    public int decalagesMax = 2;
    public int coutDecalage = 1;
    public float largeurZoneDouble = 0.35f;    // en fraction de la barre, divisée par 1.6 à chaque double
    public bool retourAuCasinoApresTour = false; // la chauffe remplace l'interdiction de rester sur la machine

    // Symboles et gains (en multiple de la mise) pour 3 identiques sur la ligne
    static readonly string[] symboles = { "7", "BAR", "CLOCHE", "CERISE", "CITRON" };
    static readonly int[] gainsTriple = { 20, 10, 6, 4, 3 };
    static readonly int[] quantite = { 1, 2, 3, 3, 4 }; // nombre de cases par rouleau
    const string Efface = "---"; // symbole effacé par la gomme


    Etat etat = Etat.Mise;
    int indexMise = 1;
    List<string>[] bandes = new List<string>[3];
    float[] positions = new float[3];
    bool[] arretes = new bool[3];
    int prochainRouleau;
    float vitesse;
    int rouleauChoisi;
    int decalagesFaits;
    int decalagesDispo;                        // decalagesMax, moins ceux mangés par la gomme
    int gainEnJeu;
    int nbDoubles;
    bool joystickRelache = true;
    GameSession session;

    void Start()
    {
        session = GameSession.Get();
        if (sessionMemo != session)   // nouvelle partie : la cadence repart du niveau débutant
        {
            sessionMemo = session;
            toursSurMachine = 0;
            derniereAttaque = -999f;
        }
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
        AfficherRouleaux();
        AfficherMise();
    }

    void Update()
    {
        if (!session.EnCours) { session.RetourHubSiTerminee(); return; }   // bug B2

        switch (etat)
        {
            case Etat.Mise: UpdateMise(); break;
            case Etat.Rotation: UpdateRotation(); break;
            case Etat.Decalage: UpdateDecalage(); break;
        }
        // Resultat et QuitteOuDouble sont gérés par coroutines
    }

    // ---------- MISE ----------

    void UpdateMise()
    {
        int dy = DirectionJoystick(axeV);
        if (dy != 0)
        {
            indexMise = Mathf.Clamp(indexMise + dy, 0, mises.Length - 1); session.IndexMise = indexMise;
            AfficherMise();
        }

        if (Input.GetButtonDown(boutonB))
        {
            Retour();
            return;
        }

        if (Input.GetButtonDown(boutonA))
        {
            int mise = mises[indexMise];
            if (!session.Miser(mise))
            {
                info.text = "Pas assez de jetons !";
                return;
            }
            LancerRotation();
        }
    }

    const string NomMachine = "Slot";

    void AfficherMise()
    {
        int m = mises[indexMise];
        string pasAssez = session.PeutMiser(m) ? "" : "  <color=red>(pas assez)</color>";
        info.text = $"MISE : <b>{m}</b>{pasAssez}   {session.TexteChaleur(NomMachine)}\n<size=60%>Haut/Bas : mise   B1 : lancer   B2 : partir</size>";
    }

    // ---------- ROTATION ----------

    void LancerRotation()
    {
        etat = Etat.Rotation;
        prochainRouleau = 0;
        decalagesFaits = 0;
        decalagesDispo = decalagesMax;
        for (int r = 0; r < 3; r++) arretes[r] = false;

        session.Chauffer(NomMachine);
        float chaleur = session.Chaleur(NomMachine);
        vitesse = Mathf.Min(vitesseMax, vitesseBase + accelParChauffe * (chaleur - 1f));
        info.text = "B1 : arrêter le rouleau\n<size=60%>B3 : pichenette quand la gomme tremble</size>";
        Surbrillance(0);

        attaqueCeTour = false;
        toursSurMachine++;
        float chance = Mathf.Lerp(chanceDebut, chanceGommeBase, Progression)
                       + (0.08f * indexMise + 0.04f * chaleur) * Progression   // mise et chauffe ne pèsent qu'avec le temps
                       + session.BonusChanceGomme;
        chance = Mathf.Min(chance, chanceMax);
        if (PeutAttaquer() && Random.value < chance)
            StartCoroutine(GommeEnEmbuscade());
    }

    // ---------- CADENCE DE LA GOMME ----------

    // Compteurs propres à la partie en cours (remis à zéro quand un nouveau joueur commence)
    static GameSession sessionMemo;
    static int toursSurMachine;
    static float derniereAttaque = -999f;
    bool attaqueCeTour;

    // 0 au début de la partie, 1 au bout de rampeSecondes
    float Progression => Mathf.Clamp01((session.dureePartie - session.TempsRestant) / Mathf.Max(1f, rampeSecondes));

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
        gomme.Attaquer(sabotage, null, null, Mathf.Lerp(alerteDebut, 1f, Progression), false, alerteMinMachine);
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
            // Efface le 7 de ce rouleau pour ce tour (même s'il s'est arrêté pendant l'alerte : c'est la gomme)
            int i = bandes[cible].IndexOf("7");
            if (i >= 0) bandes[cible][i] = Efface;
            AfficherRouleaux();
        });
    }

    void UpdateRotation()
    {
        for (int r = 0; r < 3; r++)
            if (!arretes[r]) positions[r] = (positions[r] + vitesse * Time.deltaTime) % bandes[r].Count;

        if (Input.GetButtonDown(boutonA))
        {
            int r = prochainRouleau;
            positions[r] = Mathf.Round(positions[r]) % bandes[r].Count; // se cale sur le symbole le plus proche
            arretes[r] = true;
            prochainRouleau++;
            Sons.Jouer(Son.Clac);

            if (prochainRouleau >= 3) FinRotation();
            else Surbrillance(prochainRouleau);
        }
        AfficherRouleaux();
    }

    void FinRotation()
    {
        if (CalculerGain() / Mathf.Max(1, mises[indexMise]) >= 3 || session.Jetons < coutDecalage)
        {
            StartCoroutine(Resultat());
            return;
        }
        etat = Etat.Decalage;
        rouleauChoisi = 0;
        Surbrillance(0);
        AfficherConsigneDecalage();

        float chanceManger = Mathf.Min(chanceMax, Mathf.Lerp(chanceMangerDebut, chanceMangerDecalage, Progression) + session.BonusChanceGomme);
        if (PeutAttaquer() && Random.value < chanceManger)
            StartCoroutine(GommeMangeUnDecalage());
    }

    // La gomme mange un des décalages du joueur (jamais un cadeau : elle ne touche pas aux rouleaux)
    IEnumerator GommeMangeUnDecalage()
    {
        yield return new WaitForSeconds(Random.Range(0.3f, 1f));
        if (etat != Etat.Decalage || decalagesDispo <= decalagesFaits || !PeutAttaquer()) yield break;
        LancerAttaque(() =>
        {
            if (etat != Etat.Decalage) return;
            decalagesDispo = Mathf.Max(decalagesFaits, decalagesDispo - 1);
            AfficherConsigneDecalage();
            if (decalagesFaits >= decalagesDispo) StartCoroutine(Resultat());
        });
    }

    // ---------- DÉCALAGE (nudge) ----------

    void UpdateDecalage()
    {
        int dx = DirectionJoystick(axeH, true);
        int dy = DirectionJoystick(axeV);

        if (dx != 0)
        {
            rouleauChoisi = (rouleauChoisi + dx + 3) % 3;
            Surbrillance(rouleauChoisi);
        }
        else if (dy != 0 && decalagesFaits < decalagesDispo && session.Payer(coutDecalage))
        {
            int n = bandes[rouleauChoisi].Count;
            positions[rouleauChoisi] = (positions[rouleauChoisi] + dy + n) % n; // haut = le symbole du dessus descend
            decalagesFaits++;
            AfficherRouleaux();
            AfficherConsigneDecalage();
            if (decalagesFaits >= decalagesDispo) { StartCoroutine(Resultat()); return; }
        }

        if (Input.GetButtonDown(boutonA)) StartCoroutine(Resultat());
    }

    void AfficherConsigneDecalage()
    {
        string mange = decalagesDispo < decalagesMax ? "  <color=red>(la gomme en a mangé un !)</color>" : "";
        info.text = $"DÉCALER ? ({decalagesDispo - decalagesFaits} restant, {coutDecalage} jeton){mange}\n" +
                    "<size=60%>Gauche/Droite : rouleau   Haut/Bas : décaler   B1 : valider</size>";
    }

    // ---------- RÉSULTAT ----------

    IEnumerator Resultat()
    {
        etat = Etat.Resultat;
        Surbrillance(-1);
        // Si la gomme est en pleine attaque, on attend qu'elle ait fini (elle peut encore effacer un 7)
        while (gomme != null && gomme.Occupee) yield return null;
        int gainBrut = CalculerGain();
        int mise = mises[indexMise];

        if (gainBrut > mise)
        {
            gainEnJeu = session.GainAvecEffets(gainBrut * session.Multiplicateur);
            session.Victoire();
            info.text = $"<color=#F2CC4E>GAGNÉ ! +{gainEnJeu}</color>" +
                        (session.Multiplicateur > 1 ? $"\n<size=60%>série x{session.Multiplicateur} au prochain gain</size>" : "");
            yield return new WaitForSeconds(1.2f);
            RemettreLes7();
            if (activerFrenesie) yield return Frenesie();
            nbDoubles = 0;
            yield return QuitteOuDouble();
        }
        else if (gainBrut == mise)
        {
            session.Encaisser(mise);
            info.text = "Remboursé.\n<size=60%>Ni gagné, ni perdu...</size>";
            yield return new WaitForSeconds(1.5f);
            FinDuTour();
        }
        else
        {
            info.text = PresqueGagne() ? "<color=orange>PRESQUE !!!</color>" : "Perdu.";
            yield return new WaitForSeconds(1.5f);
            session.Defaite(mise);
            FinDuTour();
        }
    }

    // Seul un triple sur la ligne rapporte (une paire ne rembourse plus rien)
    int CalculerGain()
    {
        string a = Symbole(0, 0), b = Symbole(1, 0), c = Symbole(2, 0);
        int mise = mises[indexMise];
        if (a == b && b == c && a != Efface)
            return mise * gainsTriple[System.Array.IndexOf(symboles, a)];
        return 0;
    }

    // Near-miss : il manquait un symbole juste au-dessus ou en dessous
    bool PresqueGagne()
    {
        string a = Symbole(0, 0), b = Symbole(1, 0);
        if (a != b) return false;
        return Symbole(2, -1) == a || Symbole(2, 1) == a;
    }

    // ---------- FRÉNÉSIE ----------
    // lancersFrenesie lancers aux rouleaux rapides : B1 arrête les rouleaux un par un,
    // chaque triple s'ajoute au gain en jeu, puis ça relance tout de suite.

    IEnumerator Frenesie()
    {
        etat = Etat.Frenesie;
        float vit = Mathf.Min(vitesseMax * accelFrenesie, vitesse * accelFrenesie);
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

                if (Input.GetButtonDown(boutonA))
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
                            "<size=60%>Vise bien : chaque triple rapporte   B3 : pichenette</size>";
                yield return null;
            }

            while (gomme != null && gomme.Occupee) yield return null;   // elle peut encore effacer un 7
            int g = CalculerGain();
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
            RemettreLes7();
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
        while (true)
        {
            info.text = $"<b>{gainEnJeu}</b> en jeu\n<size=60%>B1 : QUITTE OU DOUBLE   B2 : encaisser</size>";
            yield return null;
            while (!Input.GetButtonDown(boutonA) && !Input.GetButtonDown(boutonB))
            {
                if (!session.EnCours) yield break;
                yield return null;
            }

            if (Input.GetButtonDown(boutonB))
            {
                session.Encaisser(gainEnJeu);
                info.text = $"<color=#F2CC4E>+{gainEnJeu} encaissés</color>";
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
                session.Defaite();
                yield return new WaitForSeconds(1.5f);
                FinDuTour();
                yield break;
            }
            gainEnJeu *= 2;
            nbDoubles++;
            info.text = $"<color=#F2CC4E>DOUBLÉ ! {gainEnJeu}</color>";
            yield return new WaitForSeconds(0.8f);
        }
    }

    IEnumerator BarreDeTiming(System.Action<bool> resultat)
    {
        barreDouble.gameObject.SetActive(true);
        float largeur = largeurZoneDouble / Mathf.Pow(1.6f, nbDoubles);
        float centre = Random.Range(-0.5f + largeur / 2f, 0.5f - largeur / 2f);
        PlacerZone(centre, largeur);
        info.text = "B1 dans le vert !";

        // La gomme adore ce moment
        if (PeutAttaquer(true) && Random.value < Mathf.Min(chanceMax, Mathf.Lerp(0.2f, 0.5f, Progression) + session.BonusChanceGomme))
            LancerAttaque(() =>
            {
                largeur *= 0.5f; // elle efface la moitié de la zone verte
                PlacerZone(centre, largeur);
            });

        float vitesseCurseur = 1.2f + 0.4f * nbDoubles;
        float t = Random.value * 2f;
        yield return null;
        while (true)
        {
            t += Time.deltaTime * vitesseCurseur;
            float x = Mathf.PingPong(t, 1f) - 0.5f;
            curseurDouble.localPosition = new Vector3(x, 0f, -0.6f);

            // Seul B1 compte ici (B3 sert à la pichenette)
            if (Input.GetButtonDown(boutonA))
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

    // La gomme n'efface que pour un tour : on remet les 7
    void RemettreLes7()
    {
        for (int r = 0; r < 3; r++)
        {
            int i = bandes[r].IndexOf(Efface);
            if (i >= 0) bandes[r][i] = "7";
        }
    }

    void FinDuTour()
    {
        RemettreLes7();

        if (!session.EnCours) return;
        if (retourAuCasinoApresTour) { Retour(); return; }

        etat = Etat.Mise;
        AfficherRouleaux();
        AfficherMise();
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

    void CreerLignes()
    {
        lignes = new TextMeshPro[3, 5];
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
                lignes[r, k] = t;
            }
        }
    }

    void AfficherRouleaux()
    {
        if (lignes == null) CreerLignes();
        for (int r = 0; r < 3; r++)
        {
            if (rouleaux[r] == null) continue;
            float frac = positions[r] - Mathf.Floor(positions[r]);
            for (int k = 0; k < 5; k++)
            {
                int decalage = k - 2;                         // -2 .. +2 autour du symbole du centre
                float y = (decalage - frac) * Interligne;     // descend quand la position augmente
                TextMeshPro t = lignes[r, k];
                t.transform.localPosition = new Vector3(0f, y, 0f);

                float proche = 1f - Mathf.Clamp01(Mathf.Abs(y) / HauteurVisible);  // 1 au centre, 0 au bord
                t.alpha = Mathf.Abs(y) > HauteurVisible ? 0f : Mathf.Lerp(0.35f, 1f, proche);
                t.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.15f, proche);
                t.text = $"<b>{Couleur(Symbole(r, decalage))}</b>";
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
                cadres[r].material.color = r == actif ? new Color(0.95f, 0.80f, 0.30f) : new Color(0.95f, 0.91f, 0.85f); // or / crème
    }

    // -1, 0 ou +1, une seule fois par poussée de joystick
    int DirectionJoystick(string axe, bool horizontal = false)
    {
        float v = Input.GetAxisRaw(axe);
        // Un seul relâchement partagé : on attend que les deux axes soient au repos
        bool auRepos = Mathf.Abs(Input.GetAxisRaw(axeH)) < deadZone && Mathf.Abs(Input.GetAxisRaw(axeV)) < deadZone;
        if (auRepos) { joystickRelache = true; return 0; }
        if (!joystickRelache || Mathf.Abs(v) < deadZone) return 0;
        joystickRelache = false;
        return v > 0 ? 1 : -1;
    }

    static void Melanger(List<string> l)
    {
        for (int i = l.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (l[i], l[j]) = (l[j], l[i]);
        }
    }
}
