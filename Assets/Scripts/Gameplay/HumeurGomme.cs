using System.Collections.Generic;
using UnityEngine;

// La colère de la gomme qui monte (blackjack) : calme → agacée → énervée → furieuse.
// Elle monte avec le temps passé sans attaquer et les cartes tirées sans attaque.
// Une attaque la calme, une pichenette réussie la fait monter d'un palier.
// Au dernier palier, le jeu la fait "exploser" (attaque obligatoire, voir Blackjack).
// Son état se lit UNIQUEMENT sur elle : sourcils, yeux, bouche, couleur, tremblement, fumée, et des sons
// (grognement quand elle monte d'un palier). Elle ne parle jamais.
// Expressions ponctuelles (même pendant une attaque) : rire quand elle efface, grimace quand on la contre.
// À poser sur l'objet qui porte la GommeBlackjack (avant : RequireComponent(Gomme) ajoutait une 2e gomme cachée,
// qui lisait B3 elle aussi et lançait l'attaque du score à la place de la vraie : bug B1).
[RequireComponent(typeof(GommeBlackjack))]
public class HumeurGomme : MonoBehaviour
{
    [System.Serializable]
    public class NiveauColere
    {
        public string nom = "CALME";              // pour s'y retrouver dans l'Inspector (non affiché)
        public Color couleur = new Color(1f, 0.65f, 0.78f);
        [Header("Visage")]
        public float angleSourcils = 0f;          // degrés : plus c'est grand, plus elle fronce
        [Range(0.1f, 1f)] public float ouvertureYeux = 1f;   // 1 = grands ouverts, 0.3 = plissés
        public float angleBouche = -12f;          // négatif = sourire en coin
        public float largeurBouche = 0.35f;       // en proportion du corps
        public float epaisseurBouche = 0.035f;
        [Header("Corps")]
        public float tremblement = 0f;            // amplitude au repos
        public float fumeeParSeconde = 0f;        // bouffées de vapeur au-dessus de la tête
    }

    public enum Expression { Aucune, Rire, Grimace }

    [Header("Paliers (le dernier = explosion)")]
    public NiveauColere[] paliers =
    {
        new NiveauColere { nom = "CALME (sourire narquois)", couleur = new Color(1f, 0.68f, 0.80f),
                           angleSourcils = -6f, ouvertureYeux = 1f, angleBouche = -14f, largeurBouche = 0.38f, epaisseurBouche = 0.035f,
                           tremblement = 0f, fumeeParSeconde = 0f },
        new NiveauColere { nom = "AGACÉE (sourcils froncés)", couleur = new Color(1f, 0.55f, 0.62f),
                           angleSourcils = 20f, ouvertureYeux = 0.8f, angleBouche = -4f, largeurBouche = 0.32f, epaisseurBouche = 0.035f,
                           tremblement = 0.008f, fumeeParSeconde = 0f },
        new NiveauColere { nom = "ÉNERVÉE (bouche crispée, rouge)", couleur = new Color(1f, 0.30f, 0.30f),
                           angleSourcils = 30f, ouvertureYeux = 0.6f, angleBouche = 0f, largeurBouche = 0.5f, epaisseurBouche = 0.06f,
                           tremblement = 0.02f, fumeeParSeconde = 1.5f },
        new NiveauColere { nom = "FURIEUSE (yeux plissés, fumée)", couleur = new Color(0.95f, 0.05f, 0.05f),
                           angleSourcils = 40f, ouvertureYeux = 0.25f, angleBouche = 0f, largeurBouche = 0.55f, epaisseurBouche = 0.12f,
                           tremblement = 0.055f, fumeeParSeconde = 14f },
    };

    [Header("Montée")]
    public float secondesParPalier = 8f;      // temps sans attaque pour monter d'un palier
    public float pointsParCarte = 0.35f;      // fraction de palier gagnée par carte tirée sans attaque
    public float bonusChanceParPalier = 0.08f; // ajouté à la chance d'attaque aléatoire
    public float facteurAlerteExplosion = 1.2f; // alerte un peu plus longue : l'explosion reste contrable
    public float vitesseTransition = 6f;      // le visage passe d'un palier à l'autre en douceur

    [Header("Expressions ponctuelles")]
    public float dureeRire = 1f;              // après avoir effacé : yeux plissés, bouche qui s'ouvre et se ferme
    public float dureeGrimace = 0.9f;         // pichenette reçue : un œil fermé, bouche tordue

    [Header("Références (remplies par l'Editor)")]
    public Transform[] sourcils;              // x < 0 = gauche, x > 0 = droite
    public Transform[] yeux;
    public Transform bouche;
    public Color couleurFumee = new Color(0.85f, 0.85f, 0.85f);

    GommeBlackjack gomme;
    Renderer rend;
    float rage;                               // 0 .. paliers.Length - 1
    bool accumuler;
    int palierAffiche = -1;
    Vector3 repos;
    Vector3[] echelleYeux;
    Vector3 echelleBouche;
    float lisse;                              // palier "affiché", lissé (pour les transitions)
    float reserveFumee;
    float finSursaut = -1f;
    const float DureeSursaut = 0.45f;
    Expression expression;
    float debutExpression, finExpression;
    readonly Sprite[] dessins = new Sprite[4];   // dessins de la créa par humeur (Assets/Art/Gomme), null si absents

    struct Bouffee { public Transform t; public Vector3 vitesse; public float vie, duree; }
    readonly List<Bouffee> fumee = new List<Bouffee>();
    Reserve reserveBouffees;   // cubes de fumée créés au chargement, réutilisés

    public int Palier => Mathf.Clamp(Mathf.FloorToInt(rage), 0, paliers.Length - 1);
    public bool Furieuse => Palier >= paliers.Length - 1;
    public float BonusChance => Palier * bonusChanceParPalier;

    void Start()
    {
        gomme = GetComponent<GommeBlackjack>();
        rend = GetComponent<Renderer>();
        repos = transform.localPosition;
        echelleYeux = new Vector3[yeux != null ? yeux.Length : 0];
        for (int i = 0; i < echelleYeux.Length; i++) echelleYeux[i] = yeux[i].localScale;
        if (bouche != null) echelleBouche = bouche.localScale;
        string[] humeurs = { "calme", "agacee", "enervee", "furieuse" };
        for (int i = 0; i < humeurs.Length; i++) dessins[i] = Art.Image("gomme/" + humeurs[i]);
        palierAffiche = Palier;
        lisse = Palier;
        // Fumée : au plus ~14 bouffées par seconde, chacune vit moins d'une seconde
        reserveBouffees = new Reserve(CreerBouffee, transform.parent);
        reserveBouffees.Prechauffer(16);
        if (gomme != null)
        {
            gomme.ARi += () => Exprimer(Expression.Rire, dureeRire);
            gomme.AGrimace += () => Exprimer(Expression.Grimace, dureeGrimace);
        }
    }

    // Vrai pendant une main : le temps fait monter la colère
    public void Accumuler(bool oui) => accumuler = oui;

    public void CarteTiree() => Ajouter(pointsParCarte);

    public void Calmer() { rage = 0f; Changement(); }

    public void Monter() => Ajouter(1f);

    // Réaction à une provocation : elle sursaute et se tortille un instant
    public void Sursaut() => finSursaut = Time.time + DureeSursaut;

    // Rire / grimace pendant "duree" secondes (prend le pas sur le visage du palier, même pendant une attaque)
    public void Exprimer(Expression e, float duree)
    {
        expression = e;
        debutExpression = Time.time;
        finExpression = Time.time + duree;
    }

    void Ajouter(float points)
    {
        rage = Mathf.Min(paliers.Length - 1, rage + points);
        Changement();
    }

    // Elle monte d'un palier : grognement + petit sursaut (aucune phrase)
    void Changement()
    {
        if (Palier == palierAffiche) return;
        bool monte = Palier > palierAffiche;
        palierAffiche = Palier;
        if (monte && Partie.Active != null && Partie.Active.TailleGomme > 0f)
        {
            Sons.Jouer(Son.Grogne);
            Sursaut();
        }
    }

    void Update()
    {
        if (gomme != null && gomme.Anim != null) gomme.Anim.Palier = Palier;
        Partie s = Partie.Active;
        if (accumuler && gomme != null && !gomme.Occupee && s != null && s.TailleGomme > 0f && secondesParPalier > 0f)
            Ajouter(Time.deltaTime / secondesParPalier);
        MettreAJourFumee(s != null && s.TailleGomme > 0f);
    }

    void LateUpdate()
    {
        if (gomme == null) return;
        bool exprime = expression != Expression.Aucune && Time.time < finExpression;
        if (!exprime) expression = Expression.Aucune;
        // Pendant l'attaque, c'est la Gomme qui pilote (position, couleur) : on ne touche qu'au visage,
        // et seulement pour une expression (rire / grimace)
        if (gomme.Occupee && !exprime) return;

        lisse = Mathf.MoveTowards(lisse, Palier, vitesseTransition * Time.deltaTime);
        int a = Mathf.FloorToInt(lisse), b = Mathf.Min(a + 1, paliers.Length - 1);
        float k = lisse - a;
        NiveauColere p = paliers[a], q = paliers[b];

        float angle = Mathf.Lerp(p.angleSourcils, q.angleSourcils, k);
        float oeilGauche = Mathf.Lerp(p.ouvertureYeux, q.ouvertureYeux, k), oeilDroit = oeilGauche;
        float angleBouche = Mathf.Lerp(p.angleBouche, q.angleBouche, k);
        float largeur = Mathf.Lerp(p.largeurBouche, q.largeurBouche, k);
        float epaisseur = Mathf.Lerp(p.epaisseurBouche, q.epaisseurBouche, k);
        if (exprime)
        {
            float t = Time.time - debutExpression;
            if (expression == Expression.Rire)
            {
                angle = -14f;                                              // sourcils hauts, yeux plissés de plaisir
                oeilGauche = oeilDroit = 0.3f;
                angleBouche = 0f;
                largeur = 0.5f;
                epaisseur = 0.05f + 0.1f * Mathf.Abs(Mathf.Sin(t * 22f));  // la bouche s'ouvre et se ferme : elle rit
            }
            else
            {
                angle = 32f;                                               // un œil fermé, l'autre grand ouvert
                oeilGauche = 0.12f;
                oeilDroit = 1f;
                angleBouche = 18f + 6f * Mathf.Sin(t * 30f);               // bouche tordue qui frémit
                largeur = 0.42f;
                epaisseur = 0.03f;
            }
        }
        AppliquerVisage(angle, oeilGauche, oeilDroit, angleBouche, largeur, epaisseur);
        if (gomme.Occupee) return;

        Color couleur = Color.Lerp(p.couleur, q.couleur, k);
        Sprite dessin = dessins[Mathf.Min(Palier, dessins.Length - 1)];
        if (gomme.Anim != null) gomme.sprite.color = Color.white;   // les animations portent déjà l'humeur
        else if (gomme.sprite != null && dessin != null)
        {
            gomme.poseNormale = gomme.sprite.sprite = dessin;
            gomme.sprite.color = Color.white;   // l'humeur est dans le dessin : pas de teinte
        }
        else if (gomme.sprite != null) gomme.sprite.color = Color.Lerp(Color.white, couleur, 0.5f);
        else if (rend != null) Palette.Teinter(rend, couleur, gomme != null ? gomme.lueur : 0f);   // sans créer de matériau

        Vector3 decalage = Vector3.zero;
        if (Time.time < finSursaut)
        {
            float t = 1f - (finSursaut - Time.time) / DureeSursaut;   // 0 → 1
            decalage = Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 4f) * 12f * (1f - t));
        }
        else if (finSursaut > 0f) { transform.localRotation = Quaternion.identity; finSursaut = -1f; }
        transform.localPosition = repos + decalage + Random.insideUnitSphere * Mathf.Lerp(p.tremblement, q.tremblement, k);
    }

    void AppliquerVisage(float angle, float oeilGauche, float oeilDroit, float angleBouche, float largeur, float epaisseur)
    {
        if (sourcils != null)
            foreach (Transform s in sourcils)
            {
                if (s == null) continue;
                float sens = s.localPosition.x < 0f ? -1f : 1f;   // sourcils en V : froncés vers le centre
                s.localRotation = Quaternion.Euler(0f, 0f, sens * angle);
            }

        for (int i = 0; i < echelleYeux.Length; i++)
        {
            if (yeux[i] == null) continue;
            float o = yeux[i].localPosition.x < 0f ? oeilGauche : oeilDroit;
            yeux[i].localScale = new Vector3(echelleYeux[i].x, echelleYeux[i].y * o, echelleYeux[i].z);
        }

        if (bouche != null)
        {
            bouche.localRotation = Quaternion.Euler(0f, 0f, angleBouche);
            bouche.localScale = new Vector3(largeur, epaisseur, echelleBouche.z);
        }
    }

    // Bouffées de vapeur grises qui montent au-dessus de la tête (énervée, furieuse)
    void MettreAJourFumee(bool presente)
    {
        float taux = presente ? paliers[Palier].fumeeParSeconde : 0f;
        reserveFumee += taux * Time.deltaTime;
        while (reserveFumee >= 1f)
        {
            reserveFumee -= 1f;
            GameObject g = reserveBouffees.Prendre();
            g.transform.SetParent(transform.parent, false);   // la caméra : la fumée suit l'écran
            Vector3 tete = transform.localPosition + new Vector3(Random.Range(-0.25f, 0.25f), transform.localScale.y * 0.5f, 0f);
            g.transform.localPosition = tete;
            g.transform.localScale = Vector3.one * Random.Range(0.08f, 0.16f);
            fumee.Add(new Bouffee { t = g.transform, vitesse = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.1f), 0f),
                                    vie = 0f, duree = Random.Range(0.6f, 1f) });
        }
        for (int i = fumee.Count - 1; i >= 0; i--)
        {
            Bouffee b = fumee[i];
            b.vie += Time.deltaTime;
            if (b.t == null || b.vie >= b.duree)
            {
                if (b.t != null) reserveBouffees.Rendre(b.t.gameObject);
                fumee.RemoveAt(i);
                continue;
            }
            b.t.localPosition += b.vitesse * Time.deltaTime;
            b.t.localScale *= 1f + 0.8f * Time.deltaTime;                          // elle gonfle...
            b.t.localRotation = Quaternion.Euler(0f, 0f, b.vie * 90f);
            if (b.vie > b.duree * 0.6f) b.t.localScale *= 1f - 4f * Time.deltaTime; // ...puis se dissipe
            fumee[i] = b;
        }
    }

    GameObject CreerBouffee()
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(g.GetComponent<Collider>());
        g.name = "Fumée";
        Palette.Peindre(g.GetComponent<Renderer>(), couleurFumee);
        return g;
    }
}
