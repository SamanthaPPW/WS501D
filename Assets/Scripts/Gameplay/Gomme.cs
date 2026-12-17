using System;
using System.Collections;
using TMPro;
using UnityEngine;

// La gomme de la machine à sous et de la roue (le blackjack a la sienne : GommeBlackjack.cs).
// Un mini-jeu appelle Attaquer(siSabotage, siContree) :
//   1. elle tremble et rougit (le joueur la voit venir, sans jauge) ;
//   2. si le joueur appuie sur Pichenette dans la 2e partie de l'alerte → elle rebondit, rien n'est effacé ;
//   3. s'il appuie trop tôt (spam) ou pas du tout → elle efface, et rétrécit.
// Sa taille est gardée dans la partie (Partie : vraie partie ou entraînement) : plus elle a travaillé, plus elle est petite,
// et plus son alerte est courte (donc plus dure à contrer).
public class Gomme : MonoBehaviour
{
    [Header("Entrée")]
    public string boutonPichenette = "P1_B3"; // même bouton dans tous les mini-jeux

    [Header("Réglages")]
    public float dureeAlerteBase = 0.9f;        // temps de réaction quand elle est neuve
    public float dureeAlerteMin = 0.3f;         // jamais plus rapide que ça
    public float dureeLectureAnnonce = 1.8f;    // grosses attaques : temps pour lire sa phrase AVANT l'alerte
    public float dureeAlerteGrosseMin = 1.2f;   // grosses attaques : alerte jamais plus courte que ça
    [Range(0f, 0.9f)] public float partieTropTot = 0.35f; // appuyer avant ce % de l'alerte = trop tôt
    public float tremblement = 0.06f;

    [Header("Visuel")]
    public Color couleurNormale = new Color(1f, 0.65f, 0.78f);
    public Color couleurAlerte = new Color(1f, 0.1f, 0.1f);
    public TextMeshPro bulle;                   // bulle de dialogue au-dessus (optionnelle)

    [Header("Sprites des créas (optionnel, style FNF : une pose par état)")]
    public SpriteRenderer sprite;               // si rempli, remplace le cube
    public Sprite poseNormale;                  // au repos, elle nargue
    public Sprite poseAlerte;                   // elle se prépare (tremble)
    public Sprite poseFrappe;                   // elle efface
    public Sprite poseAie;                      // pichenette reçue

    public float hauteurDessin = 1.9f;          // hauteur du dessin de la créa (Assets/Art/Gomme)

    public bool Occupee { get; private set; }
    public AnimGomme Anim { get; private set; }   // animations de la créa, null si absentes

    // Aide de l'entraînement : à vrai, la PROCHAINE attaque se fige dès que la pichenette devient possible
    // et attend B3 (les appuis trop tôt sont ignorés). Comme GommeBlackjack.
    [NonSerialized] public bool figerPourAide;
    public bool Figee { get; private set; }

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
                if (bulle != null) bulle.transform.position += Vector3.up * (hauteurDessin - echelleBase.y);   // au-dessus du dessin
            }
        }
        couleurNormale = GameConfig.CouleurGomme(couleurNormale);   // couleur réglée sur le site
        generationVue = Partie.Active != null ? Partie.Active.GenerationGomme : 0;
        AppliquerTaille();
        Colorer(0f);
        Pose(poseNormale, AnimGomme.Moment.Normale);
        if (bulle != null) bulle.text = "";
    }

    // annonce : ce qu'elle dit en se préparant ; facteurAlerte > 1 = alerte plus longue (grosses attaques)
    // lectureAvant : la phrase s'affiche seule avant l'alerte, le temps de la lire (attaque du score)
    // alerteMin > 0 : durée d'alerte jamais plus courte que ça pour CETTE attaque (ex. machine à sous)
    public void Attaquer(Action siSabotage, Action siContree = null, string annonce = null, float facteurAlerte = 1f, bool lectureAvant = false, float alerteMin = 0f)
    {
        Partie s = Partie.Active;   // ne crée jamais de partie (plus de session fantôme, bug B2)
        if (s == null || Occupee || !s.EnCours || !s.GommePresente()) return;
        if (s.EffetTour == GameSession.Effet.Museliere) return;   // bonus de la roue
        StartCoroutine(RoutineAttaque(siSabotage, siContree, annonce, facteurAlerte, lectureAvant, alerteMin));
    }

    // --- Attaque « en rythme » (machine à sous) ---
    // Le mini-jeu affiche sa propre barre de rythme et décide si la pichenette est réussie ;
    // la gomme joue seulement la scène (alerte, puis rebond ou frappe) et compte usure, colère et statistiques.
    public bool PeutAttaquerRythme
    {
        get
        {
            Partie s = Partie.Active;
            return s != null && !Occupee && s.EnCours && s.GommePresente() && s.EffetTour != Partie.Effet.Museliere;
        }
    }

    public void DebutRythme()
    {
        Occupee = true;
        Dire("!!!");
        Pose(poseAlerte, AnimGomme.Moment.Alerte);
        Colorer(1f);
        Sons.Jouer(Son.Alerte);
        StartCoroutine(TrembleRythme());
    }

    bool finRythme;
    IEnumerator TrembleRythme()
    {
        finRythme = false;
        while (Occupee && !finRythme)
        {
            transform.localPosition = positionRepos + UnityEngine.Random.insideUnitSphere * tremblement;
            yield return null;
        }
        transform.localPosition = positionRepos;
    }

    public void FinRythme(bool contree, bool tropTot, Action siSabotage)
    {
        finRythme = true;
        StartCoroutine(RoutineFinRythme(contree, tropTot, siSabotage));
    }

    IEnumerator RoutineFinRythme(bool contree, bool tropTot, Action siSabotage)
    {
        Partie session = Partie.Active;
        yield return null;   // laisse le tremblement se terminer
        transform.localPosition = positionRepos;
        if (contree)
        {
            Dire(Hasard(phrasesContree));
            Pose(poseAie, AnimGomme.Moment.Aie);
            Sons.Jouer(Son.Pichenette);
            Sons.Jouer(Son.Grimace);
            session?.GommeContree();
            yield return Rebond();
        }
        else
        {
            Dire(tropTot ? Hasard(phrasesTropTot) : "Nouvelle cible ! Hihi.");
            Pose(poseFrappe, AnimGomme.Moment.Frappe);
            Sons.Jouer(Son.Efface);
            siSabotage?.Invoke();
            Sons.Jouer(Son.Rire);
            yield return Frappe();
            session?.GommeAAgi();
        }
        AppliquerTaille();
        Colorer(0f);
        yield return new WaitForSeconds(0.8f);
        Pose(poseNormale, AnimGomme.Moment.Normale);
        Dire("");
        Occupee = false;
    }

    IEnumerator RoutineAttaque(Action siSabotage, Action siContree, string annonce, float facteurAlerte, bool lectureAvant, float alerteMin)
    {
        Occupee = true;
        Partie session = Partie.Active;

        // Plus elle est usée, plus elle est rapide ; et chaque nouvelle gomme est 15 % plus rapide que la précédente
        float duree = dureeAlerteBase * GameConfig.FacteurAlerte * Mathf.Lerp(0.45f, 1f, session.TailleGomme) * Mathf.Pow(0.85f, session.GenerationGomme)
                      * Mathf.Pow(0.88f, session.ColereGomme);   // chaque pichenette reçue la rend 12 % plus rapide
        duree = Mathf.Max(dureeAlerteMin, duree) * facteurAlerte;   // plancher : reste humainement contrable
        if (alerteMin > 0f) duree = Mathf.Max(alerteMin, duree);
        if (lectureAvant) duree = Mathf.Max(dureeAlerteGrosseMin, duree);
        float t = 0f;
        bool contree = false, tropTot = false;
        bool figer = figerPourAide;
        figerPourAide = false;

        if (lectureAvant && annonce != null)
        {
            // Grosse attaque : elle annonce d'abord (le joueur a le temps de lire), puis l'alerte commence
            Dire(annonce);
            Pose(poseNormale, AnimGomme.Moment.Normale);
            yield return new WaitForSeconds(dureeLectureAnnonce);
            Dire("!");
        }
        else Dire(annonce ?? "!");   // ex. explosion du blackjack : la phrase s'affiche pendant l'alerte
        Pose(poseAlerte, AnimGomme.Moment.Alerte);
        Sons.Jouer(Son.Alerte);   // toujours le même son : le joueur finit par réagir à l'oreille
        // Alerte en 2 temps NETS (lisible sans sprites) :
        //   1. préparation : mi-rouge, petit bond, "!" et 1er bip — appuyer ici = trop tôt ;
        //   2. fenêtre de pichenette : rouge vif, gros tremblement, "!!!" et 2e bip — c'est le moment.
        bool fenetreOuverte = false;
        Vector3 echelleAlerte = transform.localScale;
        while (t < duree)
        {
            if (!Figee) t += Time.deltaTime;
            bool fenetre = t >= duree * partieTropTot;
            if (fenetre && !fenetreOuverte)
            {
                fenetreOuverte = true;
                Sons.Jouer(Son.Alerte);
                if (annonce == null || lectureAvant) Dire("!!!");   // pas pendant la phrase de l'explosion du blackjack
            }

            // Petit bond au début de l'alerte pour attirer l'oeil
            float bond = t < 0.15f ? Mathf.Sin(t / 0.15f * Mathf.PI) * 0.25f : 0f;
            transform.localScale = echelleAlerte * (1f + bond);

            float force = fenetre ? 2.2f : 0.6f;
            transform.localPosition = positionRepos + UnityEngine.Random.insideUnitSphere * tremblement * force;
            Colorer(fenetre ? 1f : 0.45f);

            if (figer)
            {
                if (fenetre && !Figee) { Figee = true; Dire("B3 !"); }
                if (Figee && Input.GetButtonDown(boutonPichenette) && !AttractMode.EntreesBloquees) { contree = true; Figee = false; break; }
            }
            else if (Input.GetButtonDown(boutonPichenette) && !AttractMode.EntreesBloquees)
            {
                if (t >= duree * partieTropTot) contree = true;
                else tropTot = true;
                break;
            }
            yield return null;
        }
        transform.localPosition = positionRepos;
        transform.localScale = echelleAlerte;

        if (contree)
        {
            Dire(Hasard(phrasesContree));
            Pose(poseAie, AnimGomme.Moment.Aie);
            Sons.Jouer(Son.Pichenette);
            Sons.Jouer(Son.Grimace);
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
            Sons.Jouer(Son.Rire);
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

    // Elle réagit au résultat du tour : elle rit (le joueur perd) ou enrage (il gagne). Ignoré pendant une attaque.
    public void Reagir(bool rit)
    {
        if (Occupee || Partie.Active == null || Partie.Active.TailleGomme <= 0f) return;
        Sons.Jouer(rit ? Son.Rire : Son.Grogne);
        StartCoroutine(Reaction(rit));
    }

    IEnumerator Reaction(bool rit)
    {
        const float d = 0.9f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            if (Occupee) yield break;   // une attaque commence : elle reprend la main
            transform.localPosition = positionRepos + (rit ? Vector3.up * Mathf.Abs(Mathf.Sin(t * 14f)) * 0.18f
                                                           : Vector3.right * Mathf.Sin(t * 60f) * 0.07f * (1f - t / d));
            yield return null;
        }
        if (!Occupee) transform.localPosition = positionRepos;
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

    void AppliquerTaille() => transform.localScale = echelleBase * TailleActuelle;
    static float TailleActuelle => Partie.Active != null ? Partie.Active.TailleGomme : 1f;

    int generationVue;

    void Update()
    {
        if (Anim != null && Partie.Active != null) Anim.Palier = Partie.Active.ColereGomme;   // chaque pichenette l'énerve
        if (Occupee) return;
        Partie s = Partie.Active;
        if (s == null) return;      // pas de partie : elle attend (elle n'en crée surtout pas une)
        s.GommePresente();          // fait arriver la nouvelle gomme quand c'est l'heure
        AppliquerTaille();          // taille 0 = invisible
        if (s.GenerationGomme != generationVue)
        {
            generationVue = s.GenerationGomme;
            StartCoroutine(Annonce("Me revoilà. Toute neuve."));
        }
    }

    IEnumerator Annonce(string texte, float duree = 2f)
    {
        Dire(texte);
        yield return new WaitForSeconds(duree);
        if (!Occupee && bulle != null && bulle.text == texte) Dire("");
    }


    // k = 0 : normale, k = 1 : rouge de colère
    void Colorer(float k)
    {
        // Au repos, elle rougit déjà selon sa colère
        Partie s = Partie.Active;
        if (s != null) k = Mathf.Max(k, 0.12f * s.ColereGomme);
        if (Anim != null) sprite.color = Color.Lerp(Color.white, couleurAlerte, (Anim.EnAlerte ? k : 0f) * 0.3f);   // les animations portent déjà la colère
        else if (sprite != null) sprite.color = Color.Lerp(Color.white, couleurAlerte, k * 0.6f); // teinte le dessin sans l'écraser
        else if (rend != null) Palette.Teinter(rend, Color.Lerp(couleurNormale, couleurAlerte, k));   // sans créer de matériau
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
        if (bulle != null) bulle.text = texte;
    }

    static string Hasard(string[] t) => t[UnityEngine.Random.Range(0, t.Length)];
}
