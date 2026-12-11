using System.Collections.Generic;
using UnityEngine;

// Les animations de la gomme dessinées par la créa (Assets/Art/Gomme/Animations, 12 images par seconde).
// Ajoutée toute seule par Gomme et GommeBlackjack si le dossier "calme" contient des images.
//   - Palier (0 à 3) choisit la boucle de repos ; en changer joue la montée ou le retour au calme entre les deux.
//   - Faire(moment, pose) : attaque, pichenette... Un dossier vide = la pose fixe (gomme/alerte.png...), sinon la boucle.
// Images à fond opaque (les vidéos d'origine ont un fond noir) : elle est montrée dans un cadre sombre à bord doré.
// Images à fond transparent : pas de cadre. Rien à changer dans le code, c'est détecté à l'import.
public class AnimGomme : MonoBehaviour
{
    public enum Moment { Normale, Alerte, Frappe, Aie }

    const string Dossier = "gomme/animations/";
    const float ImagesParSeconde = 12f;
    static readonly string[] boucles = { "calme", "agacee", "enervee", "furieuse" };

    public int Palier;
    public bool EnAlerte => alerte;
    public bool Encadree { get; private set; }

    SpriteRenderer rendu;
    readonly Sprite[][] repos = new Sprite[4][];
    readonly Dictionary<string, Sprite[]> transitions = new Dictionary<string, Sprite[]>();
    Sprite[] ponctuelle;      // animation jouée une fois, par-dessus la boucle
    Sprite fixe;              // pose fixe en cours (aucune animation pour ce moment)
    bool alerte;
    int palierVu;
    float position;

    public static bool Existe => Art.Sequence(Dossier + "calme") != null;
    public static Sprite Premiere => Art.Sequence(Dossier + "calme")[0];

    // Remplace le cube (et le visage) de "cube" par les animations
    public static AnimGomme Poser(Transform cube, float hauteur)
    {
        AnimGomme a = cube.gameObject.AddComponent<AnimGomme>();
        a.rendu = Art.Habiller(cube, Premiere, hauteur);
        a.Encadree = Art.Opaque(Dossier + "calme");
        if (a.Encadree) a.Cadre(Premiere.bounds.size);
        for (int i = 0; i < boucles.Length; i++)
            a.repos[i] = Art.Sequence(Dossier + boucles[i]) ?? (i > 0 ? a.repos[i - 1] : null);
        foreach (string n in new[] { "montee", "montee_agacee", "montee_enervee", "retour", "retour_agacee", "attaque", "pichenette" })
            a.transitions[n] = Art.Sequence(Dossier + n);
        return a;
    }

    public SpriteRenderer Rendu => rendu;

    // Cadre de portrait : un bord doré et un fond noir, derrière le dessin
    void Cadre(Vector3 taille)
    {
        const float bord = 0.18f;
        Plaque("Cadre doré (gomme)", taille + new Vector3(bord * 2f, bord * 2f), new Color(0.95f, 0.75f, 0.25f), -3);
        Plaque("Fond (gomme)", taille + new Vector3(bord, bord), Color.black, -2);
    }

    void Plaque(string nom, Vector2 taille, Color couleur, int ordre)
    {
        SpriteRenderer sr = new GameObject(nom).AddComponent<SpriteRenderer>();
        sr.transform.SetParent(rendu.transform, false);
        sr.sprite = Art.Blanc;
        sr.color = couleur;
        sr.sortingOrder = ordre;
        sr.transform.localScale = Art.Echelle(Art.Blanc, taille);
    }

    public void Faire(Moment m, Sprite pose)
    {
        alerte = m == Moment.Alerte;
        fixe = null;
        if (!alerte) rendu.color = Color.white;
        switch (m)
        {
            case Moment.Alerte: ponctuelle = null; fixe = pose; break;
            case Moment.Frappe: if (!Jouer("attaque")) fixe = pose; break;
            case Moment.Aie: if (!Jouer("pichenette")) fixe = pose; break;
        }
    }

    bool Jouer(string nom)
    {
        if (!transitions.TryGetValue(nom, out Sprite[] s) || s == null) return false;
        ponctuelle = s;
        position = 0f;
        return true;
    }

    void Update()
    {
        int p = Mathf.Clamp(Palier, 0, repos.Length - 1);
        if (p != palierVu)
        {
            // La pichenette en cours n'est pas coupée : elle finit déjà sur la gomme énervée
            if (ponctuelle == null && !alerte && fixe == null) Transition(palierVu, p);
            palierVu = p;
        }

        if (fixe != null) { rendu.sprite = fixe; return; }

        float vitesse = ponctuelle == null && (alerte || p == 3) ? 2f : 1f;   // elle s'agite avant d'attaquer
        position += Time.deltaTime * ImagesParSeconde * vitesse;
        if (ponctuelle != null)
        {
            if (position < ponctuelle.Length) { Montrer(ponctuelle[(int)position]); return; }
            ponctuelle = null;
            position = 0f;
        }
        Sprite[] boucle = repos[alerte ? Mathf.Max(p, 2) : p];
        position %= boucle.Length;
        Montrer(boucle[(int)position]);
    }

    void Montrer(Sprite s) { if (rendu.sprite != s) rendu.sprite = s; }

    void Transition(int de, int vers)
    {
        if (vers > de)
        {
            if (de == 0) { if (vers == 1 && Jouer("montee_agacee")) return; Jouer("montee"); }
            else if (de == 1) Jouer("montee_enervee");
        }
        else if (vers == 0)
        {
            if (de == 1 && Jouer("retour_agacee")) return;
            Jouer("retour");
        }
    }
}
