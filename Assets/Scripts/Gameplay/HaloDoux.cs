using System.Collections.Generic;
using UnityEngine;

// Halo dessiné (un seul quad transparent), à la place d'une lumière temps réel :
//   - normal  : lueur douce autour d'un point (derrière la gomme), plus claire au centre ;
//   - inverse : "pool" d'un spot : transparent au centre, de plus en plus sombre vers les bords.
//     Posé juste au-dessus du feutre, il assombrit le décor autour de la zone éclairée, comme le faisait
//     le spot de la table, sans redessiner chaque objet pour une lumière de plus.
// La texture (dégradé radial) est calculée une fois au chargement et partagée entre les halos identiques.
[RequireComponent(typeof(SpriteRenderer))]
public class HaloDoux : MonoBehaviour
{
    public Color couleur = new Color(1f, 0.85f, 0.65f, 0.3f);
    public bool inverse = false;
    [Range(0f, 1f)] public float rayonInterieur = 0.15f;   // en fraction du demi-côté : plein (ou transparent si inverse) jusque-là
    [Range(0f, 1f)] public float rayonExterieur = 1f;      // transparent (ou plein si inverse) à partir de là
    public int ordre = 0;                                  // ordre de tri entre halos

    static readonly Dictionary<int, Sprite> sprites = new Dictionary<int, Sprite>();
    const int Taille = 128;

    void Awake()
    {
        SpriteRenderer sr = GetComponent<SpriteRenderer>();
        sr.sprite = Degrade(inverse, rayonInterieur, rayonExterieur);
        sr.color = couleur;
        sr.sortingOrder = ordre;
        sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        sr.receiveShadows = false;
    }

    // Sprite de 1 x 1 unité (la taille vient de l'échelle de l'objet), blanc, alpha en dégradé radial
    static Sprite Degrade(bool inverse, float r0, float r1)
    {
        int cle = (inverse ? 1 : 0) | (Mathf.RoundToInt(r0 * 255f) << 1) | (Mathf.RoundToInt(r1 * 255f) << 9);
        if (sprites.TryGetValue(cle, out Sprite s) && s != null) return s;

        Texture2D tex = new Texture2D(Taille, Taille, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        Color32[] px = new Color32[Taille * Taille];
        for (int y = 0; y < Taille; y++)
            for (int x = 0; x < Taille; x++)
            {
                float dx = (x + 0.5f) / Taille * 2f - 1f, dy = (y + 0.5f) / Taille * 2f - 1f;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(r0, Mathf.Max(r0 + 0.001f, r1), d));
                float a = inverse ? k : 1f - k;
                px[y * Taille + x] = new Color32(255, 255, 255, (byte)Mathf.RoundToInt(a * 255f));
            }
        tex.SetPixels32(px);
        tex.Apply(false, true);   // plus de copie côté CPU
        s = Sprite.Create(tex, new Rect(0, 0, Taille, Taille), new Vector2(0.5f, 0.5f), Taille, 0, SpriteMeshType.FullRect);
        s.name = inverse ? "Halo inverse" : "Halo";
        sprites[cle] = s;
        return s;
    }
}
