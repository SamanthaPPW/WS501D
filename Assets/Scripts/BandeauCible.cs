using UnityEngine;
using UnityEngine.UI;
using TMPro;

// Machine à sous habillée (Decors/machine.png) : la cible "→ (forme) ←" va dans le bandeau blanc du haut de la machine,
// la consigne ("CHOISIS TA CIBLE", "VISE"...) juste au-dessus, sur une plaque sombre posée sur le dôme. Posé par HabillageArt, seulement si l'image
// de la machine existe : sans elle, le cadre de la cible reste en haut de l'écran comme avant.
// Recalé à chaque image (la fenêtre WebGL peut changer de taille).
public class BandeauCible : MonoBehaviour
{
    Vector3 centre;      // centre du bandeau, en unités monde
    Vector2 taille;      // largeur / hauteur du bandeau, en unités monde
    RectTransform cadre, rond, flecheG, flecheD, objectif, plaque;
    TMP_Text texteObjectif;
    RectTransform toile;
    Camera cam;

    static readonly Color encre = new Color(0.16f, 0.08f, 0.18f);   // texte foncé, lisible sur le blanc et sur l'orange

    public static void Poser(Vector3 centre, Vector2 taille)
    {
        GameObject go = GameObject.Find("/HUD Machine à sous/Cadre cible");
        if (go == null || Camera.main == null) return;
        BandeauCible b = go.AddComponent<BandeauCible>();
        b.centre = centre;
        b.taille = taille;
        b.cam = Camera.main;
        b.Preparer();
    }

    void Preparer()
    {
        cadre = (RectTransform)transform;
        toile = (RectTransform)GetComponentInParent<Canvas>().rootCanvas.transform;
        Transform fond = transform.Find("Fond cible");
        rond = fond != null ? fond.Find("Rond cible") as RectTransform : null;
        flecheG = fond != null ? fond.Find("Flèche gauche") as RectTransform : null;
        flecheD = fond != null ? fond.Find("Flèche droite") as RectTransform : null;
        objectif = fond != null ? fond.Find("Objectif") as RectTransform : null;

        // Plus de boîte noire : on voit le bandeau blanc de la machine derrière
        if (TryGetComponent(out Image bord)) bord.color = Color.clear;
        if (fond != null && fond.TryGetComponent(out Image f)) f.color = Color.clear;
        foreach (RectTransform r in new[] { flecheG, flecheD })
            if (r != null && r.TryGetComponent(out TMP_Text t)) t.color = encre;

        cadre.anchorMin = cadre.anchorMax = cadre.pivot = new Vector2(0.5f, 0.5f);
        if (objectif != null)   // la consigne au-dessus du bandeau
        {
            objectif.anchorMin = new Vector2(0f, 1f);
            objectif.anchorMax = new Vector2(1f, 1f);
            objectif.pivot = new Vector2(0.5f, 0f);
            texteObjectif = objectif.GetComponent<TMP_Text>();
            // La consigne garde son or, sur une plaque sombre posée sur le dôme (illisible sur l'orange et le bord sombre)
            plaque = new GameObject("Plaque consigne", typeof(RectTransform)).GetComponent<RectTransform>();
            plaque.SetParent(objectif.parent, false);
            plaque.SetSiblingIndex(objectif.GetSiblingIndex());
            plaque.anchorMin = plaque.anchorMax = new Vector2(0.5f, 1f);
            plaque.pivot = new Vector2(0.5f, 0f);
            Image fp = plaque.gameObject.AddComponent<Image>();
            fp.color = new Color(0.95f, 0.80f, 0.30f);   // liseré or
            fp.raycastTarget = false;
            RectTransform dedans = new GameObject("Fond", typeof(RectTransform)).GetComponent<RectTransform>();
            dedans.SetParent(plaque, false);
            dedans.anchorMin = Vector2.zero;
            dedans.anchorMax = Vector2.one;
            dedans.sizeDelta = new Vector2(-6f, -6f);
            Image fd = dedans.gameObject.AddComponent<Image>();
            fd.color = new Color(0.06f, 0.035f, 0.04f, 0.96f);
            fd.raycastTarget = false;
        }
        LateUpdate();
    }

    Vector2 Toile(Vector3 monde)
    {
        RectTransformUtility.ScreenPointToLocalPointInRectangle(toile, cam.WorldToScreenPoint(monde), null, out Vector2 p);
        return p;
    }

    void LateUpdate()
    {
        if (cam == null) return;
        Vector2 bas = Toile(centre - new Vector3(taille.x, taille.y, 0f) * 0.5f);
        Vector2 haut = Toile(centre + new Vector3(taille.x, taille.y, 0f) * 0.5f);
        Vector2 dim = haut - bas;
        cadre.anchoredPosition = (bas + haut) * 0.5f;
        cadre.sizeDelta = dim;

        float h = dim.y;
        if (rond != null)
        {
            rond.anchoredPosition = Vector2.zero;
            rond.localScale = Vector3.one * (h * 0.92f / rond.sizeDelta.y);
        }
        float ecart = h * 0.46f + h * 0.55f;   // demi-rond + flèche
        if (flecheG != null) { flecheG.anchoredPosition = new Vector2(-ecart, 0f); flecheG.localScale = Vector3.one * (h * 0.8f / flecheG.sizeDelta.y); }
        if (flecheD != null) { flecheD.anchoredPosition = new Vector2(ecart, 0f); flecheD.localScale = Vector3.one * (h * 0.8f / flecheD.sizeDelta.y); }
        if (objectif != null)
        {
            objectif.anchoredPosition = new Vector2(0f, h * 0.12f);
            objectif.sizeDelta = new Vector2(h * 1.5f, h * 0.5f);
            if (plaque != null && texteObjectif != null)   // la plaque suit la longueur de la consigne
            {
                float l = Mathf.Min(texteObjectif.preferredWidth, objectif.rect.width) + h * 0.5f;
                plaque.anchoredPosition = new Vector2(0f, h * 0.06f);
                plaque.sizeDelta = new Vector2(l, h * 0.62f);
            }
        }
    }
}
