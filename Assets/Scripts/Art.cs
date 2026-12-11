using System.Collections.Generic;
using UnityEngine;

// Accès aux fichiers de la créa (Assets/Art, voir Assets/Art/LISEZMOI.md). Un fichier absent rend null, sans erreur :
// à l'appelant de garder sa forme ou son son provisoire.
//   Sprite s = Art.Image("gomme/normale");                 // Assets/Art/Gomme/normale.png
//   Sprite[] f = Art.Sequence("gomme/animations/calme");   // Assets/Art/Gomme/Animations/calme/*.png, dans l'ordre
//   AudioClip c = Art.Son("alerte");                       // Assets/Art/Sons/Alerte.wav
// Clés en minuscules, sans accents ni extension. Nouveau fichier attendu : l'ajouter à la liste de ArtEditor.cs.
public static class Art
{
    static Dictionary<string, Sprite> images;
    static Dictionary<string, Sprite[]> sequences;
    static Dictionary<string, AudioClip> sons;
    static HashSet<string> opaques;
    static Sprite blanc;
    static AudioClip musique;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Oublier() => images = null;

    static void Charger()
    {
        if (images != null) return;
        images = new Dictionary<string, Sprite>();
        sequences = new Dictionary<string, Sprite[]>();
        sons = new Dictionary<string, AudioClip>();
        opaques = new HashSet<string>();
        musique = null;
        CatalogueArt c = Resources.Load<CatalogueArt>("CatalogueArt");
        if (c == null) return;
        foreach (CatalogueArt.Image i in c.images) if (i.sprite != null) images[i.cle] = i.sprite;
        foreach (CatalogueArt.Sequence q in c.sequences)
        {
            Sprite[] valides = System.Array.FindAll(q.images, s => s != null);
            if (valides.Length == 0) continue;
            sequences[q.cle] = valides;
            if (q.opaque) opaques.Add(q.cle);
        }
        foreach (CatalogueArt.Audio a in c.sons) if (a.clip != null) sons[a.cle] = a.clip;
        musique = c.musique;
    }

    public static Sprite Image(string cle) { Charger(); return images.TryGetValue(cle, out Sprite s) ? s : null; }
    public static Sprite[] Sequence(string cle) { Charger(); return sequences.TryGetValue(cle, out Sprite[] s) ? s : null; }
    // Vrai si les images de cette animation n'ont pas de transparence
    public static bool Opaque(string cle) { Charger(); return opaques.Contains(cle); }
    // Un carré blanc uni, à teinter
    public static Sprite Blanc => blanc != null ? blanc : blanc = Sprite.Create(Texture2D.whiteTexture,
        new Rect(0f, 0f, Texture2D.whiteTexture.width, Texture2D.whiteTexture.height), new Vector2(0.5f, 0.5f), 100f);
    public static AudioClip Son(string cle) { Charger(); return sons.TryGetValue(cle, out AudioClip s) ? s : null; }
    public static AudioClip FichierMusique { get { Charger(); return musique; } }

    // Échelle à donner à un sprite pour qu'il occupe "taille" (étiré)
    public static Vector3 Echelle(Sprite s, Vector2 taille) =>
        new Vector3(taille.x / Mathf.Max(0.001f, s.bounds.size.x), taille.y / Mathf.Max(0.001f, s.bounds.size.y), 1f);

    // Un dessin posé dans la scène, étiré à "taille" (unités monde), face à -Z comme les décors
    public static SpriteRenderer Poser(string nom, Sprite s, Vector3 position, Vector2 taille, int ordre)
    {
        SpriteRenderer sr = new GameObject(nom).AddComponent<SpriteRenderer>();
        sr.sprite = s;
        sr.sortingOrder = ordre;
        sr.transform.position = position;
        sr.transform.localScale = Echelle(s, taille);
        return sr;
    }

    // Le dessin d'un personnage à la place de ses cubes (gomme) : enfant du cube (il en suit la position, la taille et
    // les animations), proportions gardées, pieds au bas du cube. Les cubes sont masqués, pas détruits.
    public static SpriteRenderer Habiller(Transform cube, Sprite s, float hauteur)
    {
        foreach (MeshRenderer r in cube.GetComponentsInChildren<MeshRenderer>(true))
            if (r.GetComponent<TMPro.TMP_Text>() == null) r.enabled = false;
        SpriteRenderer sr = new GameObject("Dessin (créa)").AddComponent<SpriteRenderer>();
        sr.sprite = s;
        Vector3 e = cube.localScale;
        float k = hauteur / Mathf.Max(0.001f, s.bounds.size.y);
        sr.transform.SetParent(cube, false);
        sr.transform.localScale = new Vector3(k / e.x, k / e.y, 1f / e.z);
        sr.transform.localPosition = new Vector3(0f, (hauteur - e.y) * 0.5f / e.y, -0.55f);
        return sr;
    }
}
