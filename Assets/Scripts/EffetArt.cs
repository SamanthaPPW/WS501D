using UnityEngine;

// Effets dessinés par la créa (Assets/Art/Effets, 12 images par seconde), joués une fois puis détruits.
// Dossier vide = pas d'effet, sans erreur.
//   EffetArt.Etoile(gomme)      : étoile d'impact, quand elle efface
//   EffetArt.Pichenette(gomme)  : la main et l'étoile, quand le joueur la contre
public class EffetArt : MonoBehaviour
{
    const float ImagesParSeconde = 12f;
    Sprite[] images;
    SpriteRenderer rendu;
    float temps;

    public static void Etoile(Transform cible) => Jouer("effets/etoile", cible, new Vector2(0f, 0.15f), 2f, 0f, 51);

    public static void Pichenette(Transform cible)
    {
        Jouer("effets/pichenette", cible, new Vector2(0.25f, -0.3f), 2.4f, 0f, 50);
        Jouer("effets/etoile", cible, new Vector2(0f, 0.3f), 1.8f, 0.16f, 51);   // au moment où le doigt part
    }

    // hauteur et décalage en unités monde, à l'endroit où est la cible maintenant (l'effet ne la suit pas)
    static void Jouer(string cle, Transform cible, Vector2 decalage, float hauteur, float retard, int ordre)
    {
        Sprite[] s = Art.Sequence(cle);
        if (s == null || cible == null) return;
        Transform cam = Camera.main != null ? Camera.main.transform : cible;
        EffetArt e = new GameObject("Effet " + cle).AddComponent<EffetArt>();
        e.images = s;
        e.temps = -retard;
        e.rendu = e.gameObject.AddComponent<SpriteRenderer>();
        e.rendu.sortingOrder = ordre;
        e.transform.rotation = cam.rotation;
        Vector3 centre = cible.position + cam.right * decalage.x + cam.up * decalage.y;
        e.transform.position = Vector3.Lerp(centre, cam.position, 0.1f);   // devant la cible, au même endroit à l'écran
        e.transform.localScale = Vector3.one * (hauteur / Mathf.Max(0.001f, s[0].bounds.size.y));
    }

    void Update()
    {
        temps += Time.deltaTime;
        if (temps < 0f) return;
        int i = (int)(temps * ImagesParSeconde);
        if (i >= images.Length) { Destroy(gameObject); return; }
        rendu.sprite = images[i];
    }
}
