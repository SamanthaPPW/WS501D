using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Effet = GameSession.Effet;

// La roue des bonus (scène "Roulette"), version adresse :
//   - Prix fixe en jetons (retour sur investissement : on paie pour tenter un bonus).
//   - B1 l'arrête net (réflexe). Elle tourne plus vite à chaque lancer dans la partie.
//   - Moitié bonus, moitié malus en surface ; le Jackpot est la case la plus fine.
//   - L'effet dure des SECONDES (20 s), sur toutes les machines, avec un compte à rebours.
//   - Pendant qu'on vise, la gomme peut effacer le Jackpot (il devient une Taxe). B3 = pichenette.
//   - Sur un bonus : UN seul quitte ou double, à l'adresse (case x2, roue plus rapide) : 40 s ou malus.
//   - Un seul effet à la fois : tant qu'il dure, la roue est fermée.
// Commandes : B1 = lancer / arrêter / quitte ou double, B2 = garder le bonus / partir.
// Entraînement : roue ralentie et tutoriel pas à pas (RouletteTutoriel.cs).
public partial class Roulette : MonoBehaviour
{
    enum Etat { Pret, Vise, Choix, ViseDouble, Fini }

    [Header("Références (remplies par Tools > Construire la scène Roulette)")]
    public Transform centre;
    public TMP_Text info;                       // consignes (bandeau du bas si le HUD existe)
    public HUDCasino hud;                       // HUD façon blackjack (optionnel)
    public Gomme gomme;
    public Transform jauge;             // inutilisée, cachée au lancement

    [Header("Entrées")]
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";

    [Header("Réglages")]
    public int prix = 10;
    public float secondesDeBase = 20f;          // durée de l'effet gagné
    public float rayon = 2.2f;                  // milieu des cases
    public float epaisseurCases = 1.4f;         // largeur de l'anneau des cases
    public float vitesseRoue = 120f;            // degrés par seconde au 1er lancer de la partie
    public float accelParLancer = 1.2f;         // x1.2 à chaque lancer suivant dans la partie
    public float vitesseRoueMax = 300f;
    public float accelParDouble = 1.3f;         // la roue tourne x1.3 plus vite pendant le quitte ou double
    public float[] anglesQuitteOuDouble = { 70f };   // un seul quitte ou double (taille de la case x2)
    public float chanceGomme = 0.5f;

    // Cases dans l'ordre du sens horaire, avec leur taille en degrés (total 360)
    static readonly Effet[] effets = { Effet.Jackpot, Effet.Taxe, Effet.Museliere, Effet.DoublePeine,
                                       Effet.SerieProtegee, Effet.GommeEnragee, Effet.Assurance };
    static readonly float[] angles = { 20f, 60f, 50f, 60f, 55f, 60f, 55f };   // bonus 180°, malus 180°

    static readonly Color couleurBonus = new Color(0.95f, 0.8f, 0.3f), couleurMalus = new Color(0.55f, 0.05f, 0.05f),
                          couleurEfface = new Color(0.5f, 0.5f, 0.5f);

    Etat etat = Etat.Pret;
    GameObject[] cubes = new GameObject[0];
    TextMeshPro[] etiquettes;
    Effet[] effetsTour;                 // effets de ce lancer (la gomme peut en changer un)
    float[] anglesTour;
    float angleRoue;                    // rotation actuelle de la roue (sens trigo, degrés)
    float vitesseTour;
    Effet bonusEnJeu;
    float secondesEnJeu;
    int nbDoubles;
    Partie session;                     // vraie partie ou entraînement (choisi dans le hub)

    // Lancers de la partie en cours (la roue accélère) ; remis à zéro pour un nouveau joueur
    static Partie sessionMemo;
    static int lancersPartie;
    float VitesseLancer => Entrainement ? vitesseRoue * entrainement.facteurVitesse : Mathf.Min(vitesseRoueMax, vitesseRoue * Mathf.Pow(accelParLancer, lancersPartie));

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
        if (jauge != null) jauge.gameObject.SetActive(false);
        CreerPointeur();
        HabillageEffets();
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
                TexteAccueil();   // compte à rebours en direct, puis réouverture
                if (Appui(boutonB)) { Retour(); return; }
                if (Appui(boutonA) && !(session.RoueOuverte && session.PeutCommencerTour)) Sons.Jouer(Son.Refus);
                else if (Appui(boutonA))
                {
                    RechargerSiBesoin();
                    if (!session.Payer(prix)) { info.text = $"Il faut {prix} jetons !"; Sons.Jouer(Son.Refus); return; }
                    JetonsVolants.Miser(this, centre.position + Vector3.back, prix);
                    LancerVisee();
                }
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
                if (Appui(boutonB) || TempsEcoule)   // chrono écoulé : gardé d'office
                {
                    Sons.Jouer(Son.Claque);
                    session.DonnerEffet(bonusEnJeu, secondesEnJeu);
                    info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color>\npendant {secondesEnJeu:0} s sur toutes les machines. Fonce !";
                    StartCoroutine(RetourAccueil(bonusEnJeu));
                }
                else if (Appui(boutonA) && nbDoubles < anglesQuitteOuDouble.Length)
                {
                    if (hud != null) hud.MasquerResultat();
                    HabillageDouble();
                    vitesseTour = Mathf.Min(vitesseRoueMax, VitesseLancer * Mathf.Pow(accelParDouble, nbDoubles + 1));
                    etat = Etat.ViseDouble;
                    info.text = "Arrête-la sur <b>x2</b> !  (B1)";
                    TutoViseDouble();
                }
                break;
        }
    }

    int caseVue = -1;

    void AfficherAccueil()
    {
        etat = Etat.Pret;
        HabillageEffets();
        accueilVu = null;
        TexteAccueil();
    }

    string accueilVu;   // n'est réécrit que si quelque chose change (il était recalculé à chaque image)

    void TexteAccueil()
    {
        string etatVu = (int)session.EffetTour + "/" + session.ToursEffet + "/" + session.RoueOuverte;
        if (etatVu == accueilVu) return;
        accueilVu = etatVu;
        if (hud != null && hud.panneau != null)
        {
            Effet e = session.EffetTour;
            hud.panneau.text = e == Effet.Aucun
                ? $"ROUE\n<size=160%><color=#F2CC4E>{prix}</color></size>\n<size=70%>jetons le lancer</size>"
                : $"EFFET\n<size=110%><color={(GameSession.EstBonus(e) ? "#66FF66" : "#FF5A5A")}>{NomLong(e)}</color></size>\n<size=180%>{session.ToursEffet} s</size>";
        }
        if (!session.RoueOuverte)
            info.text = $"La gomme dort sur la roue... encore <b>{session.ToursEffet} s</b>\n<size=75%>Profite de ton effet sur les autres machines !   B2 : partir</size>";
        else
            info.text = $"ROUE DE LA GOMME : <b>{prix} jetons</b> - effet de {secondesDeBase:0} s sur toutes les machines\n" +
                        "<size=75%>B1 : lancer, puis B1 pour l'arrêter   B2 : partir</size>";
    }

    // ---------- Visée ----------

    void LancerVisee()
    {
        if (hud != null) hud.MasquerResultat();
        nbDoubles = 0;
        vitesseTour = VitesseLancer;
        lancersPartie++;
        etat = Etat.Vise;
        info.text = "Arrête-la au bon moment !  (B1)\n<size=75%>B3 : pichenette si la gomme tremble</size>";

        TutoVise();

        // La gomme vise le Jackpot pendant que tu vises
        float chance = chanceGomme + session.BonusChanceGomme;
        if (Entrainement) chance = lancersPartie < 2 ? 0f : PremiereAttaqueAFaire ? 1f : chance * entrainement.facteurChanceAttaque;
        if (gomme != null && Random.value < chance)
            StartCoroutine(GommeEffaceJackpot());
    }

    IEnumerator GommeEffaceJackpot()
    {
        yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
        if (etat != Etat.Vise) yield break;
        PreparerAttaqueEntrainement();
        gomme.Attaquer(() =>
        {
            int j = System.Array.IndexOf(effetsTour, Effet.Jackpot);
            if (j < 0) return;
            effetsTour[j] = Effet.Taxe;
            foreach (Renderer r in cubes[j].GetComponentsInChildren<Renderer>())
                if (r.GetComponent<TextMeshPro>() == null) Palette.Peindre(r, couleurEfface);
            etiquettes[j].text = "---";
            etiquettes[j].color = Color.white;
            FlashGomme(1f);
            TutoEfface();
        }, () => FlashGomme(0.6f), null, Entrainement ? entrainement.facteurAlerteGomme : 1f);
    }

    // La gomme a frappé, ou vient d'être contrée : flash rose et secousse
    void FlashGomme(float force)
    {
        if (hud == null) return;
        hud.LancerFlash(new Color(1f, 0.62f, 0.85f, 0.35f));
        hud.Trembler(force);
    }

    IEnumerator Arret()
    {
        bool double_ = etat == Etat.ViseDouble;
        etat = Etat.Fini;   // bloque les entrées pendant qu'on évalue
        Sons.Jouer(Son.Claque);

        // Si la gomme est en pleine attaque, on attend la fin : elle peut encore effacer le Jackpot
        while (gomme != null && gomme.Occupee) yield return null;

        int i = CaseSousPointeur();
        Clignoter(i);
        yield return new WaitForSeconds(0.6f);

        if (!double_) ResultatPremierLancer(effetsTour[i]);
        else ResultatDouble(i == 0);
    }

    void ResultatPremierLancer(Effet e)
    {
        if (GameSession.EstBonus(e))
        {
            bonusEnJeu = e;
            secondesEnJeu = secondesDeBase;
            if (e == Effet.Jackpot) Sons.Jouer(Son.Fanfare);
            if (gomme != null) gomme.Reagir(false);
            if (hud != null)
            {
                bool jackpot = e == Effet.Jackpot;
                hud.AfficherResultat(jackpot ? "JACKPOT !" : "BONUS !", HUDCasino.Or, NomLong(e), jackpot);
                hud.LancerFlash(new Color(1f, 0.82f, 0.3f, 0.6f));
                hud.Trembler(jackpot ? 1.8f : 1f);
            }
            StartCoroutine(BonusGagne(e));
        }
        else
        {
            session.DonnerEffet(e, secondesDeBase);
            Sons.Jouer(Son.Perte);
            if (gomme != null) gomme.Reagir(true);
            if (hud != null)
            {
                hud.AfficherResultat("MALUS...", HUDCasino.Rouge, NomLong(e), false);
                hud.LancerFlash(new Color(1f, 0.1f, 0.1f, 0.5f));
                hud.Trembler(0.8f);
            }
            info.text = $"<color=#FF5555>{GameSession.NomEffet(e)}</color>\npendant {secondesDeBase:0} s. Hihi.";
            StartCoroutine(RetourAccueil(e));
        }
    }

    // Entraînement : le résultat reste visible un instant, puis le tutoriel ; en vraie partie, tout de suite
    IEnumerator BonusGagne(Effet e)
    {
        if (Entrainement)
        {
            yield return new WaitForSeconds(1.2f);
            TutoEffet(e);
            TutoDouble();
            yield return Tutoriel.Attendre();
        }
        ProposerDouble();
    }

    void ProposerDouble()
    {
        etat = Etat.Choix;
        Sons.Jouer(Son.Gain);
        string suite = nbDoubles < anglesQuitteOuDouble.Length
            ? $"B1 : QUITTE OU DOUBLE ({secondesEnJeu * 2:0} s ou malus)   B2 : garder"
            : "B2 : garder (maximum atteint)";
        info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color> pendant <b>{secondesEnJeu:0} s</b>\n<size=75%>{suite}</size>";
    }

    void ResultatDouble(bool surX2)
    {
        if (surX2)
        {
            secondesEnJeu *= 2;
            nbDoubles++;
            Sons.Jouer(Son.Fanfare);
            if (gomme != null) gomme.Reagir(false);
            if (hud != null)
            {
                hud.AfficherResultat("DOUBLÉ !", HUDCasino.Or, $"{secondesEnJeu:0} s", true);
                hud.LancerFlash(new Color(1f, 0.82f, 0.3f, 0.6f));
                hud.Trembler(1.3f);
            }
            ProposerDouble();
        }
        else
        {
            Effet malus = GameSession.Miroir(bonusEnJeu);
            session.DonnerEffet(malus, secondesEnJeu);
            Sons.Jouer(Son.Bust);
            if (gomme != null) gomme.Reagir(true);
            if (hud != null)
            {
                hud.AfficherResultat("RATÉ !", HUDCasino.Rouge, NomLong(malus), true);
                hud.LancerFlash(new Color(1f, 0.1f, 0.1f, 0.6f));
                hud.Trembler(1.5f);
            }
            info.text = $"<color=#FF5555>RATÉ ! {GameSession.NomEffet(malus)}</color>\npendant {secondesEnJeu:0} s.";
            StartCoroutine(RetourAccueil(malus));
        }
    }

    // e : l'effet qui vient d'être donné
    IEnumerator RetourAccueil(Effet e)
    {
        etat = Etat.Fini;
        yield return new WaitForSeconds(2.5f);
        TutoEffet(e);
        TutoPartout();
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

    void HabillageEffets()
    {
        effetsTour = (Effet[])effets.Clone();
        anglesTour = (float[])angles.Clone();
        string[] noms = new string[effetsTour.Length];
        Color[] couleurs = new Color[effetsTour.Length];
        for (int i = 0; i < effetsTour.Length; i++)
        {
            noms[i] = NomCourt(effetsTour[i]);
            couleurs[i] = GameSession.EstBonus(effetsTour[i]) ? couleurBonus : couleurMalus;
        }
        ConstruireCases(noms, couleurs);
    }

    // Quitte ou double : une case x2 (de plus en plus fine), le reste MALUS
    void HabillageDouble()
    {
        float a = anglesQuitteOuDouble[Mathf.Min(nbDoubles, anglesQuitteOuDouble.Length - 1)];
        anglesTour = new[] { a, 360f - a };
        ConstruireCases(new[] { "x2", "MALUS" }, new[] { couleurBonus, couleurMalus });
    }

    // Les deux habillages (effets, quitte ou double) sont construits une seule fois, puis montrés à tour de rôle
    class Habillage
    {
        public GameObject racine;
        public GameObject[] cases;
        public TextMeshPro[] textes;
    }
    readonly Dictionary<int, Habillage> habillages = new Dictionary<int, Habillage>();

    void ConstruireCases(string[] noms, Color[] couleurs)
    {
        int cle = noms.Length * 1000 + Mathf.RoundToInt(anglesTour[0]);
        foreach (KeyValuePair<int, Habillage> autre in habillages) autre.Value.racine.SetActive(autre.Key == cle);
        if (!habillages.TryGetValue(cle, out Habillage h)) habillages[cle] = h = Construire(noms, couleurs);
        cubes = h.cases;
        etiquettes = h.textes;
        for (int i = 0; i < noms.Length; i++)   // remise à neuf : la gomme a pu effacer une case
        {
            cubes[i].SetActive(true);
            Palette.Peindre(cubes[i].GetComponent<Renderer>(), couleurs[i]);
            etiquettes[i].text = noms[i];
            etiquettes[i].color = couleurs[i] == couleurBonus ? new Color(0.12f, 0.05f, 0.06f) : Color.white;
        }
    }

    Habillage Construire(string[] noms, Color[] couleurs)
    {
        Habillage h = new Habillage { racine = new GameObject("Cases"), cases = new GameObject[noms.Length], textes = new TextMeshPro[noms.Length] };
        h.racine.transform.SetParent(centre, false);
        float r0 = rayon - epaisseurCases / 2f, r1 = rayon + epaisseurCases / 2f;

        CombineInstance[] traits = new CombineInstance[noms.Length];
        float debut = 0f;
        for (int i = 0; i < noms.Length; i++)
        {
            float a = anglesTour[i];
            // Une part de roue d'un seul tenant (pas de coupure à l'intérieur d'une case)
            GameObject part = h.cases[i] = Secteur("Case " + noms[i].Replace("\n", " "), h.racine.transform, r0, r1, debut, debut + a, couleurs[i], 0f);

            // Fine séparation sombre au début de la case
            traits[i].mesh = MeshSecteur("Séparation", r0, r1, debut - 0.6f, debut + 0.6f, -0.01f);
            traits[i].transform = Matrix4x4.identity;

            float mid = (debut + a / 2f) * Mathf.Deg2Rad;
            GameObject t = new GameObject("Etiquette");
            t.transform.SetParent(part.transform, false);
            t.transform.localPosition = new Vector3(Mathf.Sin(mid) * rayon, Mathf.Cos(mid) * rayon, -0.03f);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, -mid * Mathf.Rad2Deg);
            TextMeshPro tmp = t.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.6f, 2f * rayon * Mathf.Sin(a * Mathf.Deg2Rad / 2f)), epaisseurCases * 0.85f);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.3f;
            tmp.fontSizeMax = 3f;
            tmp.isTextObjectScaleStatic = true;
            h.textes[i] = tmp;

            debut += a;
        }
        // Toutes les séparations en un seul objet
        Mesh fusion = new Mesh { name = "Séparations" };
        fusion.CombineMeshes(traits);
        foreach (CombineInstance t in traits) Destroy(t.mesh);
        Objet("Séparations", h.racine.transform, fusion, new Color(0.06f, 0.03f, 0.04f));
        return h;
    }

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

    // Fait clignoter brièvement la case gagnante (on la cache/montre)
    void Clignoter(int i)
    {
        StartCoroutine(RoutineClignote(cubes[i]));
    }

    IEnumerator RoutineClignote(GameObject c)
    {
        for (int k = 0; k < 4; k++)
        {
            if (c == null) yield break;
            c.SetActive(k % 2 == 1);
            yield return new WaitForSeconds(0.1f);
        }
        if (c != null) c.SetActive(true);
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
    static string NomLong(Effet e) => NomCourt(e).Replace("JACK\n", "JACK").Replace("-\n", "").Replace("\n", " ");

    static string NomCourt(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return "JACK\nPOT";
            case Effet.Taxe: return "TAXE";
            case Effet.SerieProtegee: return "SÉRIE\nPROT.";
            case Effet.Assurance: return "ASSU-\nRANCE";
            case Effet.DoublePeine: return "DOUBLE\nPEINE";
            case Effet.Museliere: return "MUSE-\nLIÈRE";
            case Effet.GommeEnragee: return "GOMME\nENRAGÉE";
            default: return "";
        }
    }
}
