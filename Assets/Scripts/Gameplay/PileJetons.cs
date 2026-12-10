using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

// Piles de jetons 3D posées sur la table, façon casino : une couleur par valeur
// (blanc = 1, rouge = 5, bleu = 10, vert = 25, noir = 100).
// Le montant est découpé par valeur (100, puis 25, 10, 5, 1) et chaque part forme sa propre colonne,
// rangées côte à côte de la plus forte à la plus faible.
// La HAUTEUR est proportionnelle au montant : 1 jeton dessiné = "unite" jetons de solde.
// (ex. unite = 10 : 100 = 10 jetons noirs empilés, 10 = 1 jeton bleu → 100 est 10x plus haut que 10).
// Une colonne trop haute déborde sur une nouvelle colonne de la même couleur.
// Montant négatif : pile de jetons rouges de dette, étiquette "DETTE -40".
public class PileJetons : MonoBehaviour
{
    [Header("Pile")]
    public int unite = 1;                 // valeur représentée par un jeton dessiné (règle la hauteur)
    public int jetonsParColonne = 12;     // au-delà, nouvelle colonne à côté
    public int colonnesMax = 5;           // au-delà, la pile est plafonnée
    public float epaisseur = 0.06f;
    public float diametre = 0.5f;
    public float ecartColonnes = 0.56f;
    public bool alignerAGauche = true;    // la pile grandit vers la droite à partir de sa position

    [Header("Valeurs et couleurs des jetons (même ordre)")]
    public int[] valeurs = { 100, 25, 10, 5, 1 };
    public Color[] couleurs =
    {
        new Color(0.10f, 0.10f, 0.12f),   // 100 : noir
        new Color(0.10f, 0.55f, 0.25f),   // 25 : vert
        new Color(0.15f, 0.35f, 0.85f),   // 10 : bleu
        new Color(0.80f, 0.12f, 0.12f),   // 5 : rouge
        new Color(0.93f, 0.93f, 0.90f),   // 1 : blanc
    };
    public Color couleurDette = new Color(0.65f, 0.02f, 0.02f);
    public bool couleurUnique = false;    // vrai : tous les jetons de cette couleur (ex. pari annexe)
    public Color couleurUniqueValeur = new Color(0.62f, 0.25f, 0.85f);
    public Color couleurListel = new Color(0.97f, 0.95f, 0.9f);   // fine bande claire sur la tranche

    [Header("Ombre factice sous la pile (optionnelle, remplace les ombres temps réel)")]
    public Transform ombre;               // un Halo sombre, enfant de la pile
    public Vector2 margeOmbre = new Vector2(0.9f, 0.55f);

    [Header("Étiquette au-dessus (optionnelle)")]
    public TextMeshPro etiquette;
    public float margeEtiquette = 0.35f;
    public Color couleurTexte = new Color(0.95f, 0.91f, 0.85f);
    public Color couleurTexteDette = new Color(1f, 0.25f, 0.25f);

    // Tous les jetons de la pile, créés au chargement (Awake) puis réutilisés : seuls les "actifs" premiers sont affichés
    readonly List<GameObject> jetons = new List<GameObject>();
    int actifs;
    int dernierMontant = int.MinValue;
    string dernierTexte;
    float hauteur, largeur;
    Color couleurHaut = Color.white;

    public int Nombre => actifs;
    public Color CouleurHaut => couleurHaut;

    // Haut de la pile (en monde), pour faire partir / arriver les jetons volants
    public Vector3 Sommet => transform.position + transform.right * (alignerAGauche ? largeur * 0.5f : 0f) + transform.up * hauteur;

    void Awake()
    {
        // Capacité maximale de la pile (colonnes x hauteur), créée d'un coup au chargement
        int capacite = Mathf.Max(1, jetonsParColonne) * Mathf.Max(1, colonnesMax);
        while (jetons.Count < capacite) jetons.Add(NouveauJeton());
        ReserveVol.Prechauffer(40);   // les jetons qui volent d'une pile à l'autre (plusieurs vols à la fois)
    }

    GameObject NouveauJeton()
    {
        GameObject j = CreerJeton(diametre, epaisseur, couleurListel, couleurListel);
        j.transform.SetParent(transform, false);
        j.SetActive(false);
        return j;
    }

    public void Afficher(int montant, string texte)
    {
        if (montant == dernierMontant && texte == dernierTexte) return;
        if (montant != dernierMontant) Reconstruire(montant);
        dernierMontant = montant;
        dernierTexte = texte;

        if (etiquette != null)
        {
            if (etiquette.text != texte) etiquette.text = texte;
            Color c = montant < 0 ? couleurTexteDette : couleurTexte;
            if (etiquette.color != c) etiquette.color = c;
            float x = alignerAGauche ? largeur * 0.5f : 0f;
            etiquette.transform.position = transform.position + transform.right * x + transform.up * (hauteur + margeEtiquette);
        }
    }

    // Découpe le montant en colonnes (couleur, nombre de jetons dessinés)
    List<KeyValuePair<Color, int>> Colonnes(int montant)
    {
        var res = new List<KeyValuePair<Color, int>>();
        int u = Mathf.Max(1, unite);
        if (montant < 0 || couleurUnique)
        {
            Ajouter(res, montant < 0 ? couleurDette : couleurUniqueValeur, Mathf.CeilToInt(Mathf.Abs(montant) / (float)u));
            return res;
        }
        int reste = montant;
        for (int i = 0; i < valeurs.Length && reste > 0; i++)
        {
            int part = reste / valeurs[i] * valeurs[i];
            if (i == valeurs.Length - 1) part = reste;     // la plus petite valeur prend tout ce qui reste
            if (part <= 0) continue;
            reste -= part;
            Ajouter(res, couleurs[Mathf.Min(i, couleurs.Length - 1)], Mathf.CeilToInt(part / (float)u));
        }
        return res;
    }

    void Ajouter(List<KeyValuePair<Color, int>> res, Color c, int n)
    {
        while (n > 0 && res.Count < colonnesMax)
        {
            int k = Mathf.Min(n, jetonsParColonne);
            res.Add(new KeyValuePair<Color, int>(c, k));
            n -= k;
        }
    }

    void Reconstruire(int montant)
    {
        int n = 0;
        List<KeyValuePair<Color, int>> cols = Colonnes(montant);
        int maxHaut = 0;
        foreach (var c in cols) maxHaut = Mathf.Max(maxHaut, c.Value);
        hauteur = maxHaut * epaisseur;
        largeur = cols.Count > 0 ? (cols.Count - 1) * ecartColonnes : 0f;
        couleurHaut = cols.Count > 0 ? cols[0].Key : couleurs[couleurs.Length - 1];

        for (int col = 0; col < cols.Count; col++)
        {
            float x = alignerAGauche ? col * ecartColonnes : (col - (cols.Count - 1) * 0.5f) * ecartColonnes;
            for (int r = 0; r < cols[col].Value; r++)
            {
                if (n == jetons.Count) jetons.Add(NouveauJeton());   // ne devrait pas arriver (capacité = colonnes x hauteur)
                GameObject j = jetons[n++];
                if (j == null) { j = NouveauJeton(); jetons[n - 1] = j; }
                Peindre(j, cols[col].Key, couleurListel);
                j.transform.localPosition = new Vector3(x + Random.Range(-0.015f, 0.015f), (r + 0.5f) * epaisseur, 0f);
                if (!j.activeSelf) j.SetActive(true);
            }
        }
        for (int i = n; i < actifs && i < jetons.Count; i++) if (jetons[i] != null) jetons[i].SetActive(false);
        actifs = n;
        if (ombre != null)
        {
            ombre.gameObject.SetActive(n > 0);
            float cx = alignerAGauche ? largeur * 0.5f : 0f;
            ombre.localPosition = new Vector3(cx, -0.1f, 0.2f);   // à la base, juste devant le feutre
            ombre.localScale = new Vector3(largeur + diametre + margeOmbre.x, margeOmbre.y + hauteur * 0.25f, 1f);
        }
    }

    // ---------- Jetons ----------

    // Un jeton : cylindre plat + liseré clair un peu plus fin (la tranche rayée des vrais jetons)
    public static GameObject CreerJeton(float diametre, float epaisseur, Color couleur, Color listel)
    {
        GameObject j = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.Destroy(j.GetComponent<Collider>());
        j.name = "Jeton";
        // Le cylindre primitif fait 2 de haut : épaisseur / 2 pour avoir la bonne hauteur
        j.transform.localScale = new Vector3(diametre, epaisseur * 0.5f * 0.92f, diametre);

        GameObject l = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        Object.Destroy(l.GetComponent<Collider>());
        l.name = "Liseré";
        l.transform.SetParent(j.transform, false);
        l.transform.localScale = new Vector3(1.02f, 0.35f, 1.02f);
        Peindre(j, couleur, listel);
        return j;
    }

    // Couleurs d'un jeton (matériaux partagés de la Palette : tous les jetons d'une couleur en un seul draw call)
    public static void Peindre(GameObject jeton, Color couleur, Color listel)
    {
        Palette.Peindre(jeton.GetComponent<Renderer>(), couleur);
        if (jeton.transform.childCount > 0)
            Palette.Peindre(jeton.transform.GetChild(0).GetComponent<Renderer>(), Color.Lerp(couleur, listel, 0.6f));
    }

    // Jetons volants (d'une pile à l'autre, aspirés par le croupier) : une réserve partagée, réutilisée
    public static readonly Reserve ReserveVol = new Reserve(CreerJetonVolant);

    // Avec le dessin de la créa (Assets/Art/Jetons/jeton.png) à la place du cylindre, s'il existe
    static GameObject CreerJetonVolant()
    {
        GameObject j = CreerJeton(0.5f, 0.06f, Color.white, Color.white);
        Sprite s = Art.Image("jetons/jeton");
        if (s == null) return j;
        Vector3 e = j.transform.localScale;
        SpriteRenderer sr = new GameObject("Dessin (créa)").AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.transform.SetParent(j.transform, false);
        Vector3 k = Art.Echelle(s, Vector2.one * 0.5f);
        sr.transform.localScale = new Vector3(k.x / e.x, k.y / e.y, 1f);
        foreach (MeshRenderer r in j.GetComponentsInChildren<MeshRenderer>()) r.enabled = false;
        return j;
    }

    public static GameObject PrendreJetonVolant(Color couleur)
    {
        GameObject j = ReserveVol.Prendre();
        j.transform.localScale = new Vector3(0.5f, 0.06f * 0.5f * 0.92f, 0.5f);
        j.transform.rotation = Quaternion.identity;
        Peindre(j, couleur, Color.white);
        SpriteRenderer dessin = j.GetComponentInChildren<SpriteRenderer>(true);
        if (dessin != null) dessin.color = couleur;
        return j;
    }

    // Fait voler "nombre" jetons de "de" vers "vers" en arc, l'un après l'autre, puis les détruit.
    public static IEnumerator Envoyer(Vector3 de, Vector3 vers, int nombre, Color couleur, float duree = 0.45f, float ecart = 0.05f)
    {
        nombre = Mathf.Clamp(nombre, 1, 12);
        List<Transform> vol = new List<Transform>();
        for (int i = 0; i < nombre; i++)
        {
            GameObject j = PrendreJetonVolant(couleur);
            j.transform.position = de;
            vol.Add(j.transform);
        }
        float total = duree + ecart * (nombre - 1);
        for (float t = 0f; t < total; t += Time.deltaTime)
        {
            for (int i = 0; i < nombre; i++)
            {
                float k = Mathf.Clamp01((t - i * ecart) / duree);
                float s = Mathf.SmoothStep(0f, 1f, k);
                vol[i].position = Vector3.Lerp(de, vers, s) + new Vector3(0f, 0.6f, -0.6f) * Mathf.Sin(s * Mathf.PI);
                vol[i].rotation = Quaternion.Euler(s * 360f, 0f, 0f);
                vol[i].gameObject.SetActive(t >= i * ecart && k < 1f);
            }
            yield return null;
        }
        foreach (Transform tr in vol) if (tr != null) ReserveVol.Rendre(tr.gameObject);
    }
}
