using UnityEngine;

// Le croupier du blackjack, derrière la table, face au joueur. Il ne parle pas : il annonce les phases
// et les résultats par des gestes (le Blackjack appelle Faire(Geste.X)).
//   - Gestes "tenus" : il garde la pose jusqu'au geste suivant (Inviter, ATonTour, résultats...).
//   - Gestes "brefs" (Refuser, Stop, Saluer) : il revient ensuite au geste tenu d'avant.
// Placeholder en cubes construit par Tools > Construire la scène Blackjack (tête, corps, mains, visage).
// Pour les créas :
//   - Sprites : remplir "sprite" + une pose par geste (liste "poses"), puis désactiver "Corps placeholder".
//   - Animation : remplir "animateur" ; à chaque geste, le trigger du même nom est lancé (ex. "Ramasse").
//     Cocher "animationParCode = false" pour couper l'animation des cubes.
public class Croupier : MonoBehaviour
{
    public enum Geste
    {
        Repos,        // il attend, respire
        Saluer,       // bref : petite courbette + coucou (arrivée du joueur)
        Inviter,      // phase de mise : mains ouvertes vers le joueur, "à vous"
        Distribuer,   // donne les cartes : la main va et vient vers le paquet
        ATonTour,     // il désigne le joueur : à toi de décider
        Jouer,        // son tour : il tire ses cartes
        Refuser,      // bref : non de la tête (mise vide, avantage indisponible)
        Stop,         // bref : main levée (temps écoulé)
        Paie,         // le joueur gagne : il est déçu et pousse les jetons
        Ramasse,      // le joueur perd : il ratisse les jetons, content
        Egalite,      // haussement d'épaules
        Bust,         // le joueur a sauté : il secoue la tête, main sur le front
        Blackjack,    // stupéfait : il sursaute, mains en l'air
    }

    [System.Serializable]
    public class Pose
    {
        public Geste geste;
        public Sprite sprite;
    }

    [Header("Sprites / animation des créas (optionnel)")]
    public SpriteRenderer sprite;              // si rempli : la pose du geste en cours y est affichée
    public Sprite poseRepos;                   // pose par défaut (gestes sans sprite)
    public Pose[] poses = { };
    public Animator animateur;                 // si rempli : SetTrigger(nom du geste) à chaque geste
    public float hauteurDessin = 1.6f;         // hauteur des dessins de la créa (Assets/Art/Croupier)
    public bool animationParCode = true;       // anime les cubes du placeholder

    [Header("Placeholder (rempli par l'Editor)")]
    public Transform corps;
    public Transform tete;
    public Transform mainGauche, mainDroite;
    public Transform[] yeux;                   // x < 0 = gauche
    public Transform[] sourcils;
    public Transform bouche;
    public Transform pointJetons;              // où arrivent les jetons ratissés (devant lui)

    [Header("Durées des gestes brefs")]
    public float dureeSalut = 1.4f;
    public float dureeRefus = 0.6f;
    public float dureeStop = 0.8f;

    public Geste GesteActuel => geste;
    public Vector3 PointJetons => pointJetons != null ? pointJetons.position : transform.position;

    Geste geste = Geste.Repos, gesteTenu = Geste.Repos;
    float debut, finBref = -1f, prochainClin, finClin;
    Vector3 reposCorps, reposTete, reposMainG, reposMainD, echelleBouche;
    Vector3[] echelleYeux;
    bool pret;

    void Start()
    {
        if (corps != null) reposCorps = corps.localPosition;
        if (tete != null) reposTete = tete.localPosition;
        if (mainGauche != null) reposMainG = mainGauche.localPosition;
        if (mainDroite != null) reposMainD = mainDroite.localPosition;
        if (bouche != null) echelleBouche = bouche.localScale;
        echelleYeux = new Vector3[yeux != null ? yeux.Length : 0];
        for (int i = 0; i < echelleYeux.Length; i++) if (yeux[i] != null) echelleYeux[i] = yeux[i].localScale;
        prochainClin = Time.time + Random.Range(2f, 4f);
        DessinsCrea();
        pret = true;
        AppliquerPose();
    }

    public void Faire(Geste g)
    {
        bool bref = g == Geste.Saluer || g == Geste.Refuser || g == Geste.Stop;
        if (bref)
        {
            if (geste != Geste.Saluer && geste != Geste.Refuser && geste != Geste.Stop) gesteTenu = geste;
            finBref = Time.time + (g == Geste.Saluer ? dureeSalut : g == Geste.Refuser ? dureeRefus : dureeStop);
        }
        else
        {
            gesteTenu = g;
            if (finBref > 0f) return;      // un geste bref est en cours : il enchaîne dessus à la fin
        }
        if (g == geste && !bref) return;   // même geste tenu : on ne relance pas l'animation
        geste = g;
        debut = Time.time;
        if (animateur != null) animateur.SetTrigger(g.ToString());
        AppliquerPose();
    }

    // Dessins de la créa (Assets/Art/Croupier) : repos.png, et une image par geste (le nom du geste en minuscules)
    void DessinsCrea()
    {
        Sprite repos = Art.Image("croupier/repos");
        if (repos == null || sprite == null) return;
        poseRepos = repos;
        var liste = new System.Collections.Generic.List<Pose>();
        foreach (Geste g in System.Enum.GetValues(typeof(Geste)))
        {
            Sprite s = Art.Image("croupier/" + g.ToString().ToLowerInvariant());
            if (s != null) liste.Add(new Pose { geste = g, sprite = s });
        }
        poses = liste.ToArray();
        sprite.transform.localScale = Vector3.one * (hauteurDessin / Mathf.Max(0.001f, repos.bounds.size.y));
        Transform cubes = transform.Find("Corps placeholder");
        if (cubes != null) foreach (Renderer r in cubes.GetComponentsInChildren<Renderer>()) r.enabled = false;
    }

    void AppliquerPose()
    {
        if (sprite == null) return;
        Sprite s = poseRepos;
        if (poses != null)
            foreach (Pose p in poses) if (p != null && p.geste == geste && p.sprite != null) { s = p.sprite; break; }
        if (s != null) sprite.sprite = s;
    }

    void Update()
    {
        if (!pret) return;
        if (finBref > 0f && Time.time >= finBref)
        {
            finBref = -1f;
            geste = gesteTenu;
            debut = Time.time;
            if (animateur != null) animateur.SetTrigger(geste.ToString());
            AppliquerPose();
        }
        if (animationParCode) Animer(Time.time - debut);
    }

    // Animation des cubes : décalages par rapport au repos, selon le geste et le temps t depuis son début
    void Animer(float t)
    {
        Vector3 dCorps = new Vector3(0f, 0.02f * Mathf.Sin(Time.time * 2f), 0f);   // il respire
        Vector3 dTete = Vector3.zero, dG = Vector3.zero, dD = Vector3.zero;
        float rotTete = 0f, rotG = 0f, rotD = 0f;
        float sourcil = 0f;              // > 0 : froncés, < 0 : tristes / étonnés
        float angleBouche = 0f;          // < 0 : sourire, > 0 : moue
        float largeurBouche = 1f, epaisseurBouche = 1f, ouvertureYeux = 1f;
        float monte = Mathf.Clamp01(t / 0.2f);   // entrée en douceur dans la pose

        switch (geste)
        {
            case Geste.Saluer:
                dTete = new Vector3(0f, -0.1f * Mathf.Sin(Mathf.Clamp01(t / 0.6f) * Mathf.PI), 0f);
                dD = new Vector3(0.15f, 0.55f, 0f) * monte;
                rotD = 20f * Mathf.Sin(t * 14f);
                angleBouche = -15f;
                break;
            case Geste.Inviter:
                dG = new Vector3(-0.2f, -0.25f + 0.03f * Mathf.Sin(t * 4f), -0.1f) * monte;
                dD = new Vector3(0.2f, -0.25f + 0.03f * Mathf.Sin(t * 4f), -0.1f) * monte;
                rotG = 25f; rotD = -25f;
                angleBouche = -12f;
                break;
            case Geste.Distribuer:
            case Geste.Jouer:
            {
                float s = Mathf.Abs(Mathf.Sin(t * 7f));
                dD = new Vector3(0.45f * s, -0.25f * s, -0.15f);   // va-et-vient vers le paquet (à droite)
                dTete = new Vector3(0.05f * s, 0f, 0f);
                rotTete = -4f;
                break;
            }
            case Geste.ATonTour:
                dD = new Vector3(-0.15f, -0.45f, -0.2f) * monte;   // il désigne le joueur
                rotD = 35f;
                dTete = new Vector3(0f, -0.04f * Mathf.Abs(Mathf.Sin(t * 5f)) * (t < 0.8f ? 1f : 0f), 0f);   // hochement
                sourcil = -6f;
                break;
            case Geste.Refuser:
                rotTete = 14f * Mathf.Sin(t * 22f);
                sourcil = 15f;
                angleBouche = 10f;
                break;
            case Geste.Stop:
                dD = new Vector3(0.05f, 0.55f, -0.1f) * monte;
                sourcil = 20f;
                largeurBouche = 0.6f;
                break;
            case Geste.Paie:
                dTete = new Vector3(0f, -0.08f, 0f) * monte;
                rotTete = 6f;
                dG = new Vector3(0.1f, -0.3f, -0.2f) * Mathf.Clamp01(t / 0.4f);
                dD = new Vector3(-0.1f, -0.3f, -0.2f) * Mathf.Clamp01(t / 0.4f);
                sourcil = -18f;
                angleBouche = 16f;
                ouvertureYeux = 0.6f;
                break;
            case Geste.Ramasse:
            {
                // Il ratisse 3 fois vers lui, puis croise les bras, très content
                float r = t < 1.2f ? Mathf.Abs(Mathf.Sin(t * Mathf.PI / 0.4f)) : 0f;
                dG = t < 1.2f ? new Vector3(-0.35f * r, -0.3f * r, -0.1f) : new Vector3(0.35f, 0.05f, -0.1f);
                dD = t < 1.2f ? new Vector3(0.35f * r, -0.3f * r, -0.1f) : new Vector3(-0.35f, 0.08f, -0.12f);
                dTete = new Vector3(0f, 0.03f, 0f);
                rotTete = -5f * Mathf.Sin(t * 3f);
                sourcil = 8f;
                angleBouche = -20f;
                largeurBouche = 1.3f;
                break;
            }
            case Geste.Egalite:
            {
                float h = Mathf.Abs(Mathf.Sin(t * Mathf.PI / 0.9f));   // haussement d'épaules répété
                dCorps += new Vector3(0f, 0.06f * h, 0f);
                dG = new Vector3(-0.2f, 0.15f * h, -0.1f);
                dD = new Vector3(0.2f, 0.15f * h, -0.1f);
                rotTete = 8f;
                sourcil = -10f;
                angleBouche = 6f;
                largeurBouche = 0.7f;
                break;
            }
            case Geste.Bust:
                rotTete = 10f * Mathf.Sin(t * 6f);
                dD = Vector3.Lerp(Vector3.zero, (reposTete - reposMainD) + new Vector3(0.2f, 0.15f, -0.3f), Mathf.Clamp01(t / 0.35f));   // main sur le front
                sourcil = -14f;
                angleBouche = 12f;
                ouvertureYeux = 0.4f;
                break;
            case Geste.Blackjack:
            {
                float saut = t < 0.5f ? Mathf.Sin(t / 0.5f * Mathf.PI) : 0f;
                dCorps += new Vector3(0f, 0.18f * saut, 0f);
                dG = new Vector3(-0.15f, 0.6f, -0.1f) * monte + (Vector3)(Random.insideUnitCircle * 0.03f);
                dD = new Vector3(0.15f, 0.6f, -0.1f) * monte + (Vector3)(Random.insideUnitCircle * 0.03f);
                sourcil = -25f;
                largeurBouche = 0.45f;      // bouche en "O"
                epaisseurBouche = 4f;
                ouvertureYeux = 1.4f;
                break;
            }
        }

        // Clignement des yeux de temps en temps
        if (Time.time >= prochainClin) { finClin = Time.time + 0.12f; prochainClin = Time.time + Random.Range(2.5f, 5f); }
        if (Time.time < finClin) ouvertureYeux *= 0.1f;

        if (corps != null) corps.localPosition = reposCorps + dCorps;
        if (tete != null)
        {
            tete.localPosition = reposTete + dCorps + dTete;
            tete.localRotation = Quaternion.Euler(0f, 0f, rotTete);
        }
        if (mainGauche != null)
        {
            mainGauche.localPosition = reposMainG + dCorps * 0.5f + dG;
            mainGauche.localRotation = Quaternion.Euler(0f, 0f, rotG);
        }
        if (mainDroite != null)
        {
            mainDroite.localPosition = reposMainD + dCorps * 0.5f + dD;
            mainDroite.localRotation = Quaternion.Euler(0f, 0f, rotD);
        }
        if (sourcils != null)
            foreach (Transform s in sourcils)
            {
                if (s == null) continue;
                float sens = s.localPosition.x < 0f ? -1f : 1f;
                s.localRotation = Quaternion.Euler(0f, 0f, sens * sourcil);
            }
        for (int i = 0; i < echelleYeux.Length; i++)
            if (yeux[i] != null) yeux[i].localScale = new Vector3(echelleYeux[i].x, echelleYeux[i].y * ouvertureYeux, echelleYeux[i].z);
        if (bouche != null)
        {
            bouche.localRotation = Quaternion.Euler(0f, 0f, angleBouche);
            bouche.localScale = new Vector3(echelleBouche.x * largeurBouche, echelleBouche.y * epaisseurBouche, echelleBouche.z);
        }
    }
}
