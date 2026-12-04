using System.Collections;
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
public class Roulette : MonoBehaviour
{
    enum Etat { Pret, Vise, Choix, ViseDouble, Fini }

    [Header("Références (remplies par Tools > Construire la scène Roulette)")]
    public Transform centre;
    public TextMeshPro info;
    public Gomme gomme;
    public Transform jauge;             // inutilisée, cachée au lancement

    [Header("Entrées")]
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";

    [Header("Réglages")]
    public int prix = 10;
    public float secondesDeBase = 20f;          // durée de l'effet gagné
    public float rayon = 2.2f;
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
    GameSession session;

    // Lancers de la partie en cours (la roue accélère) ; remis à zéro pour un nouveau joueur
    static GameSession sessionMemo;
    static int lancersPartie;
    float VitesseLancer => Mathf.Min(vitesseRoueMax, vitesseRoue * Mathf.Pow(accelParLancer, lancersPartie));

    void Start()
    {
        session = GameSession.Get();
        if (sessionMemo != session) { sessionMemo = session; lancersPartie = 0; }
        if (jauge != null) jauge.gameObject.SetActive(false);
        CreerPointeur();
        HabillageEffets();
        AfficherAccueil();
    }

    void Update()
    {
        if (!session.EnCours) { session.RetourHubSiTerminee(); return; }   // bug B2

        switch (etat)
        {
            case Etat.Pret:
                TexteAccueil();   // compte à rebours en direct, puis réouverture
                if (Input.GetButtonDown(boutonB)) { Retour(); return; }
                if (Input.GetButtonDown(boutonA) && session.RoueOuverte)
                {
                    if (!session.Payer(prix)) { info.text = $"Il faut {prix} jetons !"; return; }
                    LancerVisee();
                }
                break;

            case Etat.Vise:
            case Etat.ViseDouble:
                angleRoue = (angleRoue + vitesseTour * Time.deltaTime) % 360f;
                centre.localRotation = Quaternion.Euler(0f, 0f, angleRoue);
                if (Input.GetButtonDown(boutonA)) StartCoroutine(Arret());
                break;

            case Etat.Choix:
                if (Input.GetButtonDown(boutonB))
                {
                    session.DonnerEffet(bonusEnJeu, secondesEnJeu);
                    info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color>\npendant {secondesEnJeu:0} s sur toutes les machines. Fonce !";
                    StartCoroutine(RetourAccueil());
                }
                else if (Input.GetButtonDown(boutonA) && nbDoubles < anglesQuitteOuDouble.Length)
                {
                    HabillageDouble();
                    vitesseTour = Mathf.Min(vitesseRoueMax, VitesseLancer * Mathf.Pow(accelParDouble, nbDoubles + 1));
                    etat = Etat.ViseDouble;
                    info.text = "Arrête-la sur <b>x2</b> !  (B1)";
                }
                break;
        }
    }

    void AfficherAccueil()
    {
        etat = Etat.Pret;
        HabillageEffets();
        TexteAccueil();
    }

    void TexteAccueil()
    {
        if (!session.RoueOuverte)
            info.text = $"La gomme dort sur la roue... encore <b>{session.ToursEffet} s</b>\n<size=60%>Profite de ton effet sur les autres machines !   B2 : partir</size>";
        else
            info.text = $"ROUE DE LA GOMME : <b>{prix} jetons</b> - effet de {secondesDeBase:0} s sur toutes les machines\n" +
                        "<size=60%>B1 : lancer, puis B1 pour l'arrêter   B2 : partir</size>";
    }

    // ---------- Visée ----------

    void LancerVisee()
    {
        nbDoubles = 0;
        vitesseTour = VitesseLancer;
        lancersPartie++;
        etat = Etat.Vise;
        info.text = "Arrête-la au bon moment !  (B1)\n<size=60%>B3 : pichenette si la gomme tremble</size>";

        // La gomme vise le Jackpot pendant que tu vises
        if (gomme != null && Random.value < chanceGomme + session.BonusChanceGomme)
            StartCoroutine(GommeEffaceJackpot());
    }

    IEnumerator GommeEffaceJackpot()
    {
        yield return new WaitForSeconds(Random.Range(0.3f, 1.2f));
        if (etat != Etat.Vise) yield break;
        gomme.Attaquer(() =>
        {
            int j = System.Array.IndexOf(effetsTour, Effet.Jackpot);
            if (j < 0) return;
            effetsTour[j] = Effet.Taxe;
            foreach (Renderer r in cubes[j].GetComponentsInChildren<Renderer>())
                if (r.GetComponent<TextMeshPro>() == null) Palette.Peindre(r, couleurEfface);
            etiquettes[j].text = "---";
            etiquettes[j].color = Color.white;
        });
    }

    IEnumerator Arret()
    {
        bool double_ = etat == Etat.ViseDouble;
        etat = Etat.Fini;   // bloque les entrées pendant qu'on évalue
        Sons.Jouer(Son.Clac);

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
            ProposerDouble();
        }
        else
        {
            session.DonnerEffet(e, secondesDeBase);
            Sons.Jouer(Son.Perte);
            info.text = $"<color=#FF5555>{GameSession.NomEffet(e)}</color>\npendant {secondesDeBase:0} s. Hihi.";
            StartCoroutine(RetourAccueil());
        }
    }

    void ProposerDouble()
    {
        etat = Etat.Choix;
        Sons.Jouer(Son.Gain);
        string suite = nbDoubles < anglesQuitteOuDouble.Length
            ? $"B1 : QUITTE OU DOUBLE ({secondesEnJeu * 2:0} s ou malus)   B2 : garder"
            : "B2 : garder (maximum atteint)";
        info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color> pendant <b>{secondesEnJeu:0} s</b>\n<size=60%>{suite}</size>";
    }

    void ResultatDouble(bool surX2)
    {
        if (surX2)
        {
            secondesEnJeu *= 2;
            nbDoubles++;
            ProposerDouble();
        }
        else
        {
            Effet malus = GameSession.Miroir(bonusEnJeu);
            session.DonnerEffet(malus, secondesEnJeu);
            Sons.Jouer(Son.Perte);
            info.text = $"<color=#FF5555>RATÉ ! {GameSession.NomEffet(malus)}</color>\npendant {secondesEnJeu:0} s.";
            StartCoroutine(RetourAccueil());
        }
    }

    IEnumerator RetourAccueil()
    {
        etat = Etat.Fini;
        yield return new WaitForSeconds(2.5f);
        AfficherAccueil();
    }

    void Retour()
    {
        etat = Etat.Fini;
        SceneManager.LoadScene(session.sceneHub);
    }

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

    void ConstruireCases(string[] noms, Color[] couleurs)
    {
        foreach (GameObject c in cubes) if (c != null) Destroy(c);
        cubes = new GameObject[anglesTour.Length];
        etiquettes = new TextMeshPro[anglesTour.Length];

        float debut = 0f;
        for (int i = 0; i < anglesTour.Length; i++)
        {
            float a = anglesTour[i];
            // Une grosse case est faite de plusieurs morceaux pour suivre le cercle
            int morceaux = Mathf.Max(1, Mathf.CeilToInt(a / 30f));
            GameObject parent = new GameObject("Case " + noms[i].Replace("\n", " "));
            parent.transform.SetParent(centre, false);
            cubes[i] = parent;

            for (int m = 0; m < morceaux; m++)
            {
                float da = a / morceaux;
                float milieu = (debut + da * (m + 0.5f)) * Mathf.Deg2Rad;
                GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
                Destroy(c.GetComponent<Collider>());
                c.transform.SetParent(parent.transform, false);
                c.transform.localPosition = new Vector3(Mathf.Sin(milieu), Mathf.Cos(milieu), 0f) * rayon;
                c.transform.localRotation = Quaternion.Euler(0f, 0f, -milieu * Mathf.Rad2Deg);
                float largeur = 2f * rayon * Mathf.Sin(da * Mathf.Deg2Rad / 2f) * 0.97f;
                c.transform.localScale = new Vector3(largeur, 1.3f, 0.1f);
                Palette.Peindre(c.GetComponent<Renderer>(), couleurs[i]);   // matériau partagé
            }

            float mid = (debut + a / 2f) * Mathf.Deg2Rad;
            GameObject t = new GameObject("Etiquette");
            t.transform.SetParent(parent.transform, false);
            t.transform.localPosition = new Vector3(Mathf.Sin(mid) * rayon, Mathf.Cos(mid) * rayon, -0.08f);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, -mid * Mathf.Rad2Deg);
            TextMeshPro tmp = t.AddComponent<TextMeshPro>();
            tmp.text = noms[i];
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(Mathf.Max(0.6f, 2f * rayon * Mathf.Sin(a * Mathf.Deg2Rad / 2f)), 1.1f);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.3f;
            tmp.fontSizeMax = 3f;
            tmp.color = couleurs[i] == couleurBonus ? new Color(0.12f, 0.05f, 0.06f) : Color.white;
            etiquettes[i] = tmp;

            debut += a;
        }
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
        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(p.GetComponent<Collider>());
        p.name = "Pointeur";
        p.transform.position = centre.position + new Vector3(0f, rayon + 1.05f, -0.2f);
        p.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
        p.transform.localScale = new Vector3(0.45f, 0.45f, 0.1f);
        Palette.Peindre(p.GetComponent<Renderer>(), Color.white);
    }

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
