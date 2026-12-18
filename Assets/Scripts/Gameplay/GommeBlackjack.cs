using System;
using System.Collections;
using TMPro;
using UnityEngine;

// La gomme du BLACKJACK uniquement (les autres mini-jeux utilisent Gomme.cs).
// Un mini-jeu appelle Attaquer(siSabotage, siContree) :
//   1. elle tremble et rougit (le joueur la voit venir, sans jauge) ;
//   2. si le joueur appuie sur Pichenette dans la 2e partie de l'alerte → elle rebondit, rien n'est effacé ;
//   3. s'il appuie trop tôt (spam) ou pas du tout → elle efface, et rétrécit.
// Sa taille est gardée dans la partie (Partie.Active : vraie partie ou entraînement) : plus elle a travaillé, plus elle est petite,
// et plus son alerte est courte (donc plus dure à contrer).
// muette = vrai (blackjack) : elle ne parle plus du tout (pas de bulle) ; elle s'exprime par ses poses
// et des sons : rire quand elle efface, grimace quand on la contre (HumeurGomme écoute ARi / AGrimace).
public class GommeBlackjack : MonoBehaviour
{
    [Header("Entrée")]
    public string boutonPichenette = "P1_B3"; // même bouton dans tous les mini-jeux

    [Header("Réglages")]
    public float dureeAlerteBase = 0.9f;        // temps de réaction quand elle est neuve
    public float dureeAlerteMin = 0.3f;         // jamais plus rapide que ça
    [Range(0f, 0.9f)] public float partieTropTot = 0.35f; // appuyer avant ce % de l'alerte = trop tôt
    public float tremblement = 0.06f;

    [Header("Visuel")]
    public Color couleurNormale = new Color(1f, 0.65f, 0.78f);
    public Color couleurAlerte = new Color(1f, 0.1f, 0.1f);
    [Range(0f, 1f)] public float lueur = 0f;     // > 0 : elle brille un peu (émissif), sans lumière ponctuelle
    public TextMeshPro bulle;                   // bulle de dialogue au-dessus (optionnelle)

    [Header("Muette (blackjack) : aucune phrase, seulement le visage, les poses et les sons")]
    public bool muette = true;

    [Header("Paroles hors attaque (Parler)")]
    public float delaiMinEntrePhrases = 0f;     // 0 = pas de limite ; les attaques parlent toujours
    float derniereParole = -999f;

    [Header("Sprites des créas (optionnel, style FNF : une pose par état)")]
    public SpriteRenderer sprite;               // si rempli, remplace le cube
    public Sprite poseNormale;                  // au repos, elle nargue
    public Sprite poseAlerte;                   // elle se prépare (tremble)
    public Sprite poseFrappe;                   // elle efface
    public Sprite poseAie;                      // pichenette reçue

    public float hauteurDessin = 2.6f;            // hauteur du dessin de la créa (Assets/Art/Gomme)

    public bool Occupee { get; private set; }
    public AnimGomme Anim { get; private set; }   // animations de la créa, null si absentes

    // Aide de l'entraînement : à vrai, la PROCHAINE attaque se fige dès que la pichenette devient possible
    // et attend B3 (les appuis trop tôt sont ignorés). AFige / ADefige : afficher / retirer l'aide.
    [NonSerialized] public bool figerPourAide;
    public bool Figee { get; private set; }
    public event Action AFige;
    public event Action ADefige;
    public event Action ARi;        // elle vient d'effacer (ou de punir un appui trop tôt)
    public event Action AGrimace;   // elle vient de prendre une pichenette

    static readonly string[] phrasesSabotage = { "EFFACÉ !", "Oups... hihi", "Ça, ça part.", "T'avais pas besoin de ça." };
    static readonly string[] phrasesTropTot = { "TROP TÔT !", "Arrête de spammer !", "Tu crois que j'suis bête ?" };
    static readonly string[] phrasesColere = { "GRRRR !", "Tu vas me le payer.", "Là je m'énerve." };
    static readonly string[] phrasesContree = { "AÏE !", "Hé ! Ça se fait pas !", "Tu m'auras pas deux fois." };

    Vector3 positionRepos;
    Vector3 echelleBase;
    Renderer rend;

    void Start()
    {
        positionRepos = transform.localPosition;
        echelleBase = transform.localScale;
        rend = GetComponent<Renderer>();
        // Dessins de la créa (Assets/Art/Gomme), s'ils existent : ils remplacent le cube
        if (sprite == null)
        {
            Sprite dessin = AnimGomme.Existe ? AnimGomme.Premiere : Art.Image("gomme/normale");
            if (dessin == null) dessin = Art.Image("gomme/calme");
            if (dessin != null)
            {
                poseNormale = dessin;
                poseAlerte = Art.Image("gomme/alerte");
                poseFrappe = Art.Image("gomme/frappe");
                poseAie = Art.Image("gomme/aie");
                if (AnimGomme.Existe)
                {
                    Anim = AnimGomme.Poser(transform, hauteurDessin);
                    sprite = Anim.Rendu;
                }
                else sprite = Art.Habiller(transform, dessin, hauteurDessin);
            }
        }
        if (sprite == null && rend != null) Palette.Peindre(rend, couleurNormale, lueur);   // matériau partagé avec lueur
        Partie p = Partie.Active;   // ne crée pas de partie (l'écran titre du blackjack choisit jouer / s'entraîner)
        generationVue = p != null ? p.GenerationGomme : 0;
        AppliquerTaille();
        Colorer(0f);
        Pose(poseNormale, AnimGomme.Moment.Normale);
        if (bulle != null) bulle.text = "";
        if (muette && bulle != null) bulle.gameObject.SetActive(false);
    }

    // annonce : ce qu'elle dit en se préparant ; facteurAlerte > 1 = alerte plus longue (grosses attaques)
    public void Attaquer(Action siSabotage, Action siContree = null, string annonce = null, float facteurAlerte = 1f)
    {
        Partie s = Partie.Active;
        if (s == null || Occupee || !s.EnCours || !s.GommePresente()) return;
        if (s.EffetTour == GameSession.Effet.Museliere) return;   // bonus de la roue
        StartCoroutine(RoutineAttaque(siSabotage, siContree, annonce, facteurAlerte));
    }

    IEnumerator RoutineAttaque(Action siSabotage, Action siContree, string annonce, float facteurAlerte)
    {
        Occupee = true;
        Partie session = Partie.Active;
        bool figer = figerPourAide;
        figerPourAide = false;

        // Plus elle est usée, plus elle est rapide ; et chaque nouvelle gomme est 15 % plus rapide que la précédente
        float duree = dureeAlerteBase * Mathf.Lerp(0.45f, 1f, session.TailleGomme) * Mathf.Pow(0.85f, session.GenerationGomme)
                      * Mathf.Pow(0.88f, session.ColereGomme);   // chaque pichenette reçue la rend 12 % plus rapide
        duree = Mathf.Max(dureeAlerteMin, duree) * facteurAlerte;   // plancher : reste humainement contrable
        float t = 0f;
        bool contree = false, tropTot = false;

        Dire(annonce ?? "...");
        Pose(poseAlerte, AnimGomme.Moment.Alerte);
        Sons.Jouer(Son.Alerte);   // toujours le même son : le joueur finit par réagir à l'oreille
        while (t < duree)
        {
            if (figer && t >= duree * partieTropTot)
            {
                // Aide : tout se fige au bon moment, on attend la pichenette
                if (!Figee) { Figee = true; AFige?.Invoke(); }
                if (Input.GetButtonDown(boutonPichenette) && !AttractMode.EntreesBloquees) { contree = true; Figee = false; ADefige?.Invoke(); break; }
                yield return null;
                continue;
            }
            t += Time.deltaTime;
            transform.localPosition = positionRepos + UnityEngine.Random.insideUnitSphere * tremblement * (t / duree + 0.3f);
            Colorer(t / duree);

            if (Input.GetButtonDown(boutonPichenette) && !figer && !AttractMode.EntreesBloquees)
            {
                if (t >= duree * partieTropTot) contree = true;
                else tropTot = true;
                break;
            }
            yield return null;
        }
        transform.localPosition = positionRepos;

        if (contree)
        {
            Dire(Hasard(phrasesContree));
            Pose(poseAie, AnimGomme.Moment.Aie);
            Sons.Jouer(Son.Pichenette);
            if (muette) Sons.Jouer(Son.Grimace);
            AGrimace?.Invoke();
            session.GommeContree();
            siContree?.Invoke();
            yield return Rebond();
            AppliquerTaille();
            if (session.TailleGomme <= 0f)
            {
                Dire("Aïe... j'suis en miettes...");
                yield return new WaitForSeconds(1.2f);
            }
            else if (session.ColereGomme >= 3) Dire(Hasard(phrasesColere));
        }
        else
        {
            Dire(Hasard(tropTot ? phrasesTropTot : phrasesSabotage));
            Pose(poseFrappe, AnimGomme.Moment.Frappe);
            Sons.Jouer(Son.Efface);
            siSabotage?.Invoke();
            if (muette) Sons.Jouer(Son.Rire);
            ARi?.Invoke();
            yield return Frappe();      // elle frappe d'abord, puis s'use
            session.GommeAAgi();
            AppliquerTaille();
            if (session.TailleGomme <= 0f)
            {
                Dire("Pfiou... j'suis usée...");
                yield return new WaitForSeconds(1.2f);
            }
        }

        Colorer(0f);
        yield return new WaitForSeconds(0.8f);
        Pose(poseNormale, AnimGomme.Moment.Normale);
        Dire("");
        Occupee = false;
    }

    // Pichenette : elle s'envole en tournant et retombe
    IEnumerator Rebond()
    {
        float d = 0.6f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            float k = t / d;
            transform.localPosition = positionRepos + Vector3.up * Mathf.Sin(k * Mathf.PI) * 1.2f;
            transform.localRotation = Quaternion.Euler(0f, 0f, Anim != null && Anim.Encadree ? Mathf.Sin(k * Mathf.PI * 4f) * 15f : k * 720f);
            yield return null;
        }
        transform.localPosition = positionRepos;
        transform.localRotation = Quaternion.identity;
    }

    // Sabotage : petit coup en avant, écrasement
    IEnumerator Frappe()
    {
        float d = 0.3f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            float k = Mathf.Sin(t / d * Mathf.PI);
            transform.localPosition = positionRepos + new Vector3(-0.5f, 0f, -0.3f) * k;
            transform.localScale = echelleBase * TailleActuelle * (1f + 0.3f * k);
            yield return null;
        }
        transform.localPosition = positionRepos;
    }

    public void AppliquerTaille() => transform.localScale = echelleBase * TailleActuelle;

    // Sans partie (écran titre du blackjack, avant le choix) : elle est là, neuve
    static float TailleActuelle => Partie.Active != null ? Partie.Active.TailleGomme : 1f;

    int generationVue;

    void Update()
    {
        if (Occupee) return;
        Partie s = Partie.Active;
        if (s == null) { AppliquerTaille(); return; }
        s.GommePresente();          // fait arriver la nouvelle gomme quand c'est l'heure
        AppliquerTaille();          // taille 0 = invisible
        if (s.GenerationGomme != generationVue)
        {
            generationVue = s.GenerationGomme;
            if (muette) { Sons.Jouer(Son.Rire); ARi?.Invoke(); }
            else StartCoroutine(Annonce("Me revoilà. Toute neuve."));
        }
    }

    IEnumerator Annonce(string texte, float duree = 2f)
    {
        Dire(texte);
        yield return new WaitForSeconds(duree);
        if (!Occupee && bulle != null && bulle.text == texte) Dire("");
    }

    // Petite réplique hors attaque (ex. quand elle aide au blackjack). Ignorée pendant une attaque,
    // et si elle a parlé il y a moins de delaiMinEntrePhrases (sauf forcer = true : intro, aide...).
    public void Parler(string texte, float duree = 2f, bool forcer = false)
    {
        if (Occupee || muette) return;
        if (!forcer && Time.time - derniereParole < delaiMinEntrePhrases) return;
        StartCoroutine(Annonce(texte, duree));
    }

    // k = 0 : normale, k = 1 : rouge de colère
    void Colorer(float k)
    {
        // Au repos, elle rougit déjà selon sa colère
        Partie s = Partie.Active;
        if (s != null) k = Mathf.Max(k, 0.12f * s.ColereGomme);
        if (Anim != null) sprite.color = Color.Lerp(Color.white, couleurAlerte, (Anim.EnAlerte ? k : 0f) * 0.3f);   // les animations portent déjà la colère
        else if (sprite != null) sprite.color = Color.Lerp(Color.white, couleurAlerte, k * 0.6f); // teinte le dessin sans l'écraser
        else if (rend != null) Palette.Teinter(rend, Color.Lerp(couleurNormale, couleurAlerte, k), lueur);   // sans créer de matériau
    }

    void Pose(Sprite s, AnimGomme.Moment moment)
    {
        if (Anim != null) Anim.Faire(moment, s);
        else if (sprite != null && s != null) sprite.sprite = s;
        if (moment == AnimGomme.Moment.Frappe) EffetArt.Etoile(sprite != null ? sprite.transform : transform);
        else if (moment == AnimGomme.Moment.Aie) EffetArt.Pichenette(sprite != null ? sprite.transform : transform);
    }

    void Dire(string texte)
    {
        if (muette) return;
        if (!string.IsNullOrEmpty(texte)) derniereParole = Time.time;
        if (bulle != null) bulle.text = texte;
    }

    static string Hasard(string[] t) => t[UnityEngine.Random.Range(0, t.Length)];
}
