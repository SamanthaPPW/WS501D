using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Effet = GameSession.Effet;

// La roue des bonus (scène "Roulette") : le seul jeu 100 % hasard, volontairement.
//   - Prix fixe (pas de mise : un joueur riche n'est pas avantagé).
//   - Elle ne rapporte jamais de jetons : elle donne UN effet (bonus ou malus) pour quelques tours
//     sur les autres machines. Tant qu'un effet est en cours, la roue est fermée.
//   - Sur un bonus : quitte ou double. Gagné = durée x2. Perdu = le bonus devient son malus miroir, même durée.
// Commandes : B1 = lancer / quitte ou double, B2 = garder le bonus / partir.
public class Roulette : MonoBehaviour
{
    enum Etat { Pret, Tourne, Choix, Fini }

    [Header("Références (remplies par Tools > Construire la scène Roulette)")]
    public Transform centre;
    public TextMeshPro info;
    public Gomme gomme;                 // juste pour le décor ici
    public Transform jauge;             // inutilisée (ancienne roulette), cachée au lancement

    [Header("Entrées")]
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";

    [Header("Réglages")]
    public int prix = 10;
    public int toursDeBase = 3;
    public float rayon = 2.2f;
    public float dureeRotation = 2.5f;

    // 8 cases : 5 bonus, 3 malus
    static readonly Effet[] cases = { Effet.Jackpot, Effet.Taxe, Effet.SerieProtegee, Effet.Assurance,
                                      Effet.DoublePeine, Effet.Museliere, Effet.GommeEnragee, Effet.Jackpot };

    static readonly Color couleurBonus = new Color(0.95f, 0.8f, 0.3f), couleurMalus = new Color(0.55f, 0.05f, 0.05f);

    Etat etat = Etat.Pret;
    Renderer[] segments;
    TextMeshPro[] etiquettes;
    Effet bonusEnJeu;
    int toursEnJeu;
    GameSession session;

    void Start()
    {
        session = GameSession.Get();
        if (jauge != null) jauge.gameObject.SetActive(false);
        CreerRoue();
        EtiquettesEffets();
        AfficherAccueil();
    }

    void Update()
    {
        if (!session.EnCours) return;

        if (etat == Etat.Pret)
        {
            if (Input.GetButtonDown(boutonB)) { Retour(); return; }
            if (Input.GetButtonDown(boutonA) && session.RoueOuverte)
            {
                if (!session.Payer(prix)) { info.text = $"Il faut {prix} jetons !"; return; }
                StartCoroutine(Lancer());
            }
        }
        else if (etat == Etat.Choix)
        {
            if (Input.GetButtonDown(boutonB))
            {
                session.DonnerEffet(bonusEnJeu, toursEnJeu);
                info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color>\npour {toursEnJeu} tours. Bonne chance...";
                StartCoroutine(RetourAccueil());
            }
            else if (Input.GetButtonDown(boutonA))
            {
                StartCoroutine(QuitteOuDouble());
            }
        }
    }

    void AfficherAccueil()
    {
        etat = Etat.Pret;
        EtiquettesEffets();
        if (session.RoueOuverte)
            info.text = $"ROUE DE LA GOMME : <b>{prix} jetons</b>\n<size=60%>B1 : lancer   B2 : partir</size>";
        else
            info.text = "La gomme dort sur la roue...\n<size=60%>Reviens quand ton effet sera fini.   B2 : partir</size>";
    }

    // ---------- Premier lancer ----------

    IEnumerator Lancer()
    {
        etat = Etat.Tourne;
        info.text = "...";
        int i = Random.Range(0, cases.Length);
        yield return Tourner(i);

        Effet e = cases[i];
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
            yield return RetourAccueil();
        }
    }

    void ProposerDouble()
    {
        etat = Etat.Choix;
        Sons.Jouer(Son.Gain);
        info.text = $"<color=#66FF66>{GameSession.NomEffet(bonusEnJeu)}</color> pour <b>{toursEnJeu} tours</b>\n" +
                    $"<size=60%>B1 : QUITTE OU DOUBLE ({toursEnJeu * 2} tours ou malus)   B2 : garder</size>";
    }

    // ---------- Quitte ou double : la roue passe en x2 / MALUS, une case sur deux ----------

    IEnumerator QuitteOuDouble()
    {
        etat = Etat.Tourne;
        for (int k = 0; k < segments.Length; k++)
        {
            bool double_ = k % 2 == 0;
            segments[k].material.color = double_ ? couleurBonus : couleurMalus;
            etiquettes[k].text = double_ ? "x2" : "MALUS";
            etiquettes[k].color = double_ ? new Color(0.12f, 0.05f, 0.06f) : Color.white;
        }
        info.text = "...";

        int i = Random.Range(0, segments.Length);
        yield return Tourner(i);

        if (i % 2 == 0)
        {
            toursEnJeu *= 2;
            ProposerDouble();
        }
        else
        {
            Effet malus = GameSession.Miroir(bonusEnJeu);
            session.DonnerEffet(malus, toursEnJeu);
            Sons.Jouer(Son.Perte);
            info.text = $"<color=#FF5555>RATÉ ! {GameSession.NomEffet(malus)}</color>\npour {toursEnJeu} tours.";
            yield return RetourAccueil();
        }
    }

    IEnumerator RetourAccueil()
    {
        etat = Etat.Fini;
        yield return new WaitForSeconds(2.5f);
        AfficherAccueil();
    }

    // ---------- Rotation ----------

    // Fait tourner la roue pour que la case "i" s'arrête sous le pointeur (en haut)
    IEnumerator Tourner(int i)
    {
        float pas = 360f / segments.Length;
        float depart = centre.localEulerAngles.z;
        float arrivee = i * pas + 360f * Random.Range(3, 5);      // 3 ou 4 tours complets
        while (arrivee < depart + 720f) arrivee += 360f;
        float derniereCase = -1f;

        for (float t = 0f; t < dureeRotation; t += Time.deltaTime)
        {
            float k = 1f - Mathf.Pow(1f - t / dureeRotation, 3f);   // ralentit à la fin
            float angle = Mathf.Lerp(depart, arrivee, k);
            centre.localRotation = Quaternion.Euler(0f, 0f, angle);

            // Petit "clac" à chaque case qui passe sous le pointeur
            float caseActuelle = Mathf.Floor(angle / pas);
            if (caseActuelle != derniereCase) { Sons.Jouer(Son.Clac); derniereCase = caseActuelle; }
            yield return null;
        }
        centre.localRotation = Quaternion.Euler(0f, 0f, arrivee % 360f);
    }

    void Retour()
    {
        etat = Etat.Fini;
        SceneManager.LoadScene(session.sceneHub);
    }

    // ---------- Visuel provisoire ----------

    void CreerRoue()
    {
        segments = new Renderer[cases.Length];
        etiquettes = new TextMeshPro[cases.Length];
        float pas = 360f / cases.Length;

        for (int i = 0; i < cases.Length; i++)
        {
            // Case i placée à i * pas degrés dans le sens horaire depuis le haut.
            // Tourner la roue de +i*pas (sens trigo) la ramène sous le pointeur.
            float a = i * pas * Mathf.Deg2Rad;
            GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(c.GetComponent<Collider>());
            c.name = "Case " + i;
            c.transform.SetParent(centre, false);
            c.transform.localPosition = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * rayon;
            c.transform.localRotation = Quaternion.Euler(0f, 0f, -i * pas);
            c.transform.localScale = new Vector3(1.55f, 1.3f, 0.1f);
            segments[i] = c.GetComponent<Renderer>();

            GameObject t = new GameObject("Etiquette");
            t.transform.SetParent(c.transform, false);
            t.transform.localPosition = new Vector3(0f, 0f, -0.6f);
            t.transform.localScale = new Vector3(1f / 1.55f, 1f / 1.3f, 1f);
            TextMeshPro tmp = t.AddComponent<TextMeshPro>();
            tmp.alignment = TextAlignmentOptions.Center;
            tmp.rectTransform.sizeDelta = new Vector2(1.4f, 1.1f);
            tmp.enableAutoSizing = true;
            tmp.fontSizeMin = 0.5f;
            tmp.fontSizeMax = 3f;
            tmp.color = Color.white;
            etiquettes[i] = tmp;
        }

        // Pointeur fixe en haut (pas enfant de la roue)
        GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(p.GetComponent<Collider>());
        p.name = "Pointeur";
        p.transform.position = centre.position + new Vector3(0f, rayon + 1.05f, -0.2f);
        p.transform.rotation = Quaternion.Euler(0f, 0f, 45f);
        p.transform.localScale = new Vector3(0.45f, 0.45f, 0.1f);
        p.GetComponent<Renderer>().material.color = Color.white;
    }

    void EtiquettesEffets()
    {
        for (int i = 0; i < cases.Length; i++)
        {
            bool bonus = GameSession.EstBonus(cases[i]);
            segments[i].material.color = bonus ? couleurBonus : couleurMalus;
            etiquettes[i].text = NomCourt(cases[i]);
            etiquettes[i].color = bonus ? new Color(0.12f, 0.05f, 0.06f) : Color.white;
        }
    }

    static string NomCourt(Effet e)
    {
        switch (e)
        {
            case Effet.Jackpot: return "JACKPOT\nx2";
            case Effet.Taxe: return "TAXE";
            case Effet.SerieProtegee: return "SÉRIE\nPROTÉGÉE";
            case Effet.Assurance: return "ASSU-\nRANCE";
            case Effet.DoublePeine: return "DOUBLE\nPEINE";
            case Effet.Museliere: return "MUSE-\nLIÈRE";
            case Effet.GommeEnragee: return "GOMME\nENRAGÉE";
            default: return "";
        }
    }
}
