using System.Collections.Generic;
using UnityEngine;

// La colère de la gomme qui monte (blackjack) : calme → agacée → énervée → furieuse.
// Elle monte avec le temps passé sans attaquer et les cartes tirées sans attaque.
// Une attaque la calme, une pichenette réussie la fait monter d'un palier.
// Au dernier palier, le jeu la fait "exploser" (attaque obligatoire, voir Blackjack).
// Son état se lit UNIQUEMENT sur elle : sourcils, yeux, bouche, couleur, tremblement, fumée.
// À poser sur l'objet qui porte la Gomme. N'agit sur le visuel que quand elle n'attaque pas.
[RequireComponent(typeof(Gomme))]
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
        public string[] phrases = { };
    }

    [Header("Paliers (le dernier = explosion)")]
    public NiveauColere[] paliers =
    {
        new NiveauColere { nom = "CALME (sourire narquois)", couleur = new Color(1f, 0.68f, 0.80f),
                           angleSourcils = -6f, ouvertureYeux = 1f, angleBouche = -14f, largeurBouche = 0.38f, epaisseurBouche = 0.035f,
                           tremblement = 0f, fumeeParSeconde = 0f,
                           phrases = new[] { "Bon. On respire.", "Ça va, ça va..." } },
        new NiveauColere { nom = "AGACÉE (sourcils froncés)", couleur = new Color(1f, 0.55f, 0.62f),
                           angleSourcils = 20f, ouvertureYeux = 0.8f, angleBouche = -4f, largeurBouche = 0.32f, epaisseurBouche = 0.035f,
                           tremblement = 0.008f, fumeeParSeconde = 0f,
                           phrases = new[] { "Hmm. Tu traînes.", "Ça commence à m'agacer.", "Tic... tac..." } },
        new NiveauColere { nom = "ÉNERVÉE (bouche crispée, rouge)", couleur = new Color(1f, 0.30f, 0.30f),
                           angleSourcils = 30f, ouvertureYeux = 0.6f, angleBouche = 0f, largeurBouche = 0.5f, epaisseurBouche = 0.06f,
                           tremblement = 0.02f, fumeeParSeconde = 1.5f,
                           phrases = new[] { "Je vais m'énerver.", "Tes cartes, je les sens bien...", "Grrr." } },
        new NiveauColere { nom = "FURIEUSE (yeux plissés, fumée)", couleur = new Color(0.95f, 0.05f, 0.05f),
                           angleSourcils = 40f, ouvertureYeux = 0.25f, angleBouche = 0f, largeurBouche = 0.55f, epaisseurBouche = 0.12f,
                           tremblement = 0.055f, fumeeParSeconde = 14f,
                           phrases = new[] { "J'VAIS TOUT EFFACER !!!", "ÇA SUFFIT !", "TU L'AURAS VOULU !" } },
    };

    [Header("Montée")]
    public float secondesParPalier = 8f;      // temps sans attaque pour monter d'un palier
    public float pointsParCarte = 0.35f;      // fraction de palier gagnée par carte tirée sans attaque
    public float bonusChanceParPalier = 0.08f; // ajouté à la chance d'attaque aléatoire
    public float facteurAlerteExplosion = 1.2f; // alerte un peu plus longue : l'explosion reste contrable
    public float vitesseTransition = 6f;      // le visage passe d'un palier à l'autre en douceur

    [Header("Références (remplies par l'Editor)")]
    public Transform[] sourcils;              // x < 0 = gauche, x > 0 = droite
    public Transform[] yeux;
    public Transform bouche;
    public Color couleurFumee = new Color(0.85f, 0.85f, 0.85f);

    Gomme gomme;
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

    struct Bouffee { public Transform t; public Vector3 vitesse; public float vie, duree; }
    readonly List<Bouffee> fumee = new List<Bouffee>();

    public int Palier => Mathf.Clamp(Mathf.FloorToInt(rage), 0, paliers.Length - 1);
    public bool Furieuse => Palier >= paliers.Length - 1;
    public float BonusChance => Palier * bonusChanceParPalier;
    public string PhraseFurieuse => Hasard(paliers[paliers.Length - 1].phrases) ?? "!!!";

    void Start()
    {
        gomme = GetComponent<Gomme>();
        rend = GetComponent<Renderer>();
        repos = transform.localPosition;
        echelleYeux = new Vector3[yeux != null ? yeux.Length : 0];
        for (int i = 0; i < echelleYeux.Length; i++) echelleYeux[i] = yeux[i].localScale;
        if (bouche != null) echelleBouche = bouche.localScale;
        palierAffiche = Palier;
        lisse = Palier;
    }

    // Vrai pendant une main : le temps fait monter la colère
    public void Accumuler(bool oui) => accumuler = oui;

    public void CarteTiree() => Ajouter(pointsParCarte);

    public void Calmer() { rage = 0f; Changement(false); }

    public void Monter() => Ajouter(1f);

    // Réaction à une provocation : elle sursaute et se tortille un instant
    public void Sursaut() => finSursaut = Time.time + DureeSursaut;

    void Ajouter(float points)
    {
        rage = Mathf.Min(paliers.Length - 1, rage + points);
        Changement(true);
    }

    void Changement(bool parler)
    {
        if (Palier == palierAffiche) return;
        bool monte = Palier > palierAffiche;
        palierAffiche = Palier;
        if (parler && monte && gomme != null) { string p = Hasard(paliers[Palier].phrases); if (p != null) gomme.Parler(p, 1.8f); }
    }

    void Update()
    {
        GameSession s = GameSession.Instance;
        if (accumuler && gomme != null && !gomme.Occupee && s != null && s.TailleGomme > 0f && secondesParPalier > 0f)
            Ajouter(Time.deltaTime / secondesParPalier);
        MettreAJourFumee(s != null && s.TailleGomme > 0f);
    }

    void LateUpdate()
    {
        if (gomme == null || gomme.Occupee) return;   // pendant l'attaque, c'est la Gomme qui pilote
        lisse = Mathf.MoveTowards(lisse, Palier, vitesseTransition * Time.deltaTime);
        int a = Mathf.FloorToInt(lisse), b = Mathf.Min(a + 1, paliers.Length - 1);
        float k = lisse - a;
        NiveauColere p = paliers[a], q = paliers[b];

        Color couleur = Color.Lerp(p.couleur, q.couleur, k);
        if (gomme.sprite != null) gomme.sprite.color = Color.Lerp(Color.white, couleur, 0.5f);
        else if (rend != null) rend.material.color = couleur;

        Vector3 decalage = Vector3.zero;
        if (Time.time < finSursaut)
        {
            float t = 1f - (finSursaut - Time.time) / DureeSursaut;   // 0 → 1
            decalage = Vector3.up * Mathf.Sin(t * Mathf.PI) * 0.25f;
            transform.localRotation = Quaternion.Euler(0f, 0f, Mathf.Sin(t * Mathf.PI * 4f) * 12f * (1f - t));
        }
        else if (finSursaut > 0f) { transform.localRotation = Quaternion.identity; finSursaut = -1f; }
        transform.localPosition = repos + decalage + Random.insideUnitSphere * Mathf.Lerp(p.tremblement, q.tremblement, k);

        float angle = Mathf.Lerp(p.angleSourcils, q.angleSourcils, k);
        if (sourcils != null)
            foreach (Transform s in sourcils)
            {
                if (s == null) continue;
                float sens = s.localPosition.x < 0f ? -1f : 1f;   // sourcils en V : froncés vers le centre
                s.localRotation = Quaternion.Euler(0f, 0f, sens * angle);
            }

        float ouverture = Mathf.Lerp(p.ouvertureYeux, q.ouvertureYeux, k);
        for (int i = 0; i < echelleYeux.Length; i++)
            if (yeux[i] != null) yeux[i].localScale = new Vector3(echelleYeux[i].x, echelleYeux[i].y * ouverture, echelleYeux[i].z);

        if (bouche != null)
        {
            bouche.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(p.angleBouche, q.angleBouche, k));
            bouche.localScale = new Vector3(Mathf.Lerp(p.largeurBouche, q.largeurBouche, k),
                                            Mathf.Lerp(p.epaisseurBouche, q.epaisseurBouche, k), echelleBouche.z);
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
            GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(g.GetComponent<Collider>());
            g.name = "Fumée";
            g.transform.SetParent(transform.parent, false);   // la caméra : la fumée suit l'écran
            Vector3 tete = transform.localPosition + new Vector3(Random.Range(-0.25f, 0.25f), transform.localScale.y * 0.5f, 0f);
            g.transform.localPosition = tete;
            g.transform.localScale = Vector3.one * Random.Range(0.08f, 0.16f);
            g.GetComponent<Renderer>().material.color = couleurFumee;
            fumee.Add(new Bouffee { t = g.transform, vitesse = new Vector3(Random.Range(-0.2f, 0.2f), Random.Range(0.6f, 1.1f), 0f),
                                    vie = 0f, duree = Random.Range(0.6f, 1f) });
        }
        for (int i = fumee.Count - 1; i >= 0; i--)
        {
            Bouffee b = fumee[i];
            b.vie += Time.deltaTime;
            if (b.t == null || b.vie >= b.duree)
            {
                if (b.t != null) Destroy(b.t.gameObject);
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

    static string Hasard(string[] t) => t == null || t.Length == 0 ? null : t[Random.Range(0, t.Length)];
}
