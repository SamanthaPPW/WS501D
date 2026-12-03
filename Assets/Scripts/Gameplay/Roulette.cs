using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Effet = GameSession.Effet;

// La roue des bonus (scène "Roulette"), version adresse :
//   - Prix fixe en jetons (retour sur investissement : on paie pour tenter un bonus).
//   - Elle tourne à vitesse constante, B1 l'arrête net (réflexe).
//   - Les cases n'ont pas la même taille : Jackpot très fin, malus énormes.
//   - Pendant qu'on vise, la gomme peut effacer le Jackpot (il devient une Taxe). B3 = pichenette.
//   - Sur un bonus : quitte ou double, toujours à l'adresse. La case x2 rétrécit et la roue accélère.
//   - Un seul effet à la fois : tant qu'il reste des tours d'effet, la roue est fermée.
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
    public int toursDeBase = 3;
    public float rayon = 2.2f;
    public float vitesseRoue = 120f;            // degrés par seconde
    public float accelParDouble = 1.3f;         // la roue tourne x1.3 plus vite à chaque quitte ou double
    public float[] anglesX2 = { 90f, 60f, 40f, 28f };   // taille de la case x2 à chaque quitte ou double
    public float chanceGomme = 0.5f;

    // Cases dans l'ordre du sens horaire, avec leur taille en degrés (total 360)
    static readonly Effet[] effets = { Effet.Jackpot, Effet.Taxe, Effet.Museliere, Effet.DoublePeine,
                                       Effet.SerieProtegee, Effet.GommeEnragee, Effet.Assurance };
    static readonly float[] angles = { 20f, 70f, 35f, 75f, 40f, 80f, 40f };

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
    int toursEnJeu, nbDoubles;
    GameSession session;

    void Start()
    {
        session = GameSession.Get();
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
                    session.DonnerEffet(bonusEnJeu, toursEnJeu);
                    info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color>\npour {toursEnJeu} tours. Bonne chance...";
                    StartCoroutine(RetourAccueil());
                }
                else if (Input.GetButtonDown(boutonA) && nbDoubles < anglesX2.Length)
                {
                    HabillageDouble();
                    vitesseTour = vitesseRoue * Mathf.Pow(accelParDouble, nbDoubles + 1);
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
        if (!session.RoueOuverte)
            info.text = "La gomme dort sur la roue...\n<size=60%>Reviens quand ton effet sera fini.   B2 : partir</size>";
        else
            info.text = $"ROUE DE LA GOMME : <b>{prix} jetons</b>\n<size=60%>B1 : lancer, puis B1 pour l'arrêter   B2 : partir</size>";
    }

    // ---------- Visée ----------

    void LancerVisee()
    {
        nbDoubles = 0;
        vitesseTour = vitesseRoue;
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
                if (r.GetComponent<TextMeshPro>() == null) r.material.color = couleurEfface;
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
            toursEnJeu = toursDeBase;
            ProposerDouble();
        }
        else
        {
            session.DonnerEffet(e, toursDeBase);
            Sons.Jouer(Son.Perte);
            info.text = $"<color=#FF5555>{GameSession.NomEffet(e)}</color>\npour {toursDeBase} tours. Hihi.";
            StartCoroutine(RetourAccueil());
        }
    }

    void ProposerDouble()
    {
        etat = Etat.Choix;
        Sons.Jouer(Son.Gain);
        string suite = nbDoubles < anglesX2.Length
            ? $"B1 : QUITTE OU DOUBLE ({toursEnJeu * 2} tours ou malus)   B2 : garder"
            : "B2 : garder (maximum atteint)";
        info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color> pour <b>{toursEnJeu} tours</b>\n<size=60%>{suite}</size>";
    }

    void ResultatDouble(bool surX2)
    {
        if (surX2)
        {
            toursEnJeu *= 2;
            nbDoubles++;
            ProposerDouble();
        }
        else
        {
            Effet malus = GameSession.Miroir(bonusEnJeu);
            session.DonnerEffet(malus, toursEnJeu);
            Sons.Jouer(Son.Perte);
            info.text = $"<color=#FF5555>RATÉ ! {GameSession.NomEffet(malus)}</color>\npour {toursEnJeu} tours.";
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
        float a = anglesX2[Mathf.Min(nbDoubles, anglesX2.Length - 1)];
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
                c.GetComponent<Renderer>().material.color = couleurs[i];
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
        p.GetComponent<Renderer>().material.color = Color.white;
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
