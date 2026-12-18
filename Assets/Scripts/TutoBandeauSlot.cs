using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Machine à sous seulement : les étapes du tutoriel s'affichent EN BAS, dans le bandeau de la créa
// (Decors/tuto_slot.png : "TUTO MACHINE À SOUS" + la zone orange + le personnage à droite).
// Rien n'est changé dans Tutoriel.cs : ce composant, posé par HabillageArt dans la scène Slot, retrouve le panneau
// du tutoriel une fois construit et le déplace / le rhabille. Blackjack et roulette ne sont pas concernés.
public class TutoBandeauSlot : MonoBehaviour
{
    Sprite bandeau;

    // Taille du bandeau à l'écran (référence 1920 x 1080) et zone orange dedans (repères mesurés sur l'image)
    const float Largeur = 1600f, Hauteur = Largeur * 496f / 2048f;   // ~387 : laisse voir la plus grande partie des rouleaux
    const float K = Largeur / 1760f;                                  // repères ci-dessous mesurés pour une largeur de 1760
    static readonly Vector2 centreOrange = new Vector2(-113f, -25f) * K; // par rapport au centre du bandeau
    static readonly Color encre = new Color(0.22f, 0.06f, 0.09f);    // texte foncé, lisible sur l'orange

    public static void Poser(Sprite s)
    {
        if (s == null) return;
        new GameObject("Tuto en bas (créa)").AddComponent<TutoBandeauSlot>().bandeau = s;
    }

    void LateUpdate()
    {
        GameObject p = GameObject.Find("/Tutoriel/Tutoriel (affichage)/Panneau");
        if (p == null) return;   // pas encore construit, ou aucune étape affichée
        if (p.transform.Find("Bandeau (créa)") == null) Habiller((RectTransform)p.transform);
        Transform b1 = p.transform.Find("Continuer");
        if (b1 != null) BoutonNeutre(b1);
        Transform pictos = p.transform.Find("Pictos");
        if (pictos != null)
            foreach (Transform g in pictos) if (g.name == "Bouton") BoutonNeutre(g);   // refaits à chaque étape
    }

    // Les boutons de la borne n'ont pas de couleur fiable (côté joueur 1 rouge, parfois bleu) : pas de bouton coloré,
    // une grille 2 x 3 comme les boutons de la borne, avec la case du bouton allumée et son nom dedans
    // (B1 B2 B3 sur la rangée du bas, B1 en bas à gauche).
    static readonly Color or = new Color(0.95f, 0.80f, 0.30f);
    static void BoutonNeutre(Transform g)
    {
        if (g.Find("Grille") != null) return;   // déjà fait
        Transform nom = g.Find("Nom");
        if (nom == null || !nom.TryGetComponent(out TMP_Text t)) return;
        if (!int.TryParse(t.text.Replace("B", ""), out int n)) return;
        float d = g.Find("Bord") is RectTransform rb ? rb.sizeDelta.x : 100f;
        foreach (string morceau in new[] { "Bord", "Dessus" })
            if (g.Find(morceau) is Transform m && m.TryGetComponent(out Image im)) im.enabled = false;

        RectTransform grille = new GameObject("Grille", typeof(RectTransform)).GetComponent<RectTransform>();
        grille.SetParent(g, false);
        grille.SetAsFirstSibling();
        float c = d * 0.3f, e = d * 0.06f;   // case, écart : la grille garde à peu près la largeur de l'ancien bouton
        Forme("Fond", grille, Vector2.zero, new Vector2(3f * c + 4f * e, 2f * c + 3f * e), new Color(0.08f, 0.03f, 0.05f, 0.92f));
        Vector2 allumee = Vector2.zero;
        for (int i = 0; i < 6; i++)
        {
            int col = i % 3, rangee = i < 3 ? 0 : 1;   // 0..2 : B1..B3 en bas ; 3..5 : B4..B6 en haut
            Vector2 pos = new Vector2((col - 1) * (c + e), (rangee - 0.5f) * (c + e));
            bool cible = i + 1 == n;
            Forme("Case", grille, pos, Vector2.one * c, cible ? or : new Color(1f, 1f, 1f, 0.18f));
            if (cible) allumee = pos;
        }
        RectTransform rn = (RectTransform)nom;   // "B1" écrit dans la case allumée
        rn.anchoredPosition = allumee;
        rn.sizeDelta = Vector2.one * c;
        t.enableAutoSizing = false;
        t.fontSize = c * 0.6f;
        t.color = encre;
    }

    void Habiller(RectTransform panneau)
    {
        foreach (string nom in new[] { "Cadre", "Fond" })
        {
            Transform t = panneau.Find(nom);
            if (t != null && t.TryGetComponent(out Image i)) i.enabled = false;
        }
        panneau.anchoredPosition = new Vector2(0f, -540f + 8f + Hauteur * 0.5f);   // collé en bas de l'écran

        Image fond = Forme("Bandeau (créa)", panneau, Vector2.zero, new Vector2(Largeur, Hauteur), Color.white);
        fond.sprite = bandeau;
        fond.preserveAspect = true;
        fond.transform.SetAsFirstSibling();

        Transform titre = panneau.Find("Titre");
        if (titre != null && titre.TryGetComponent(out TMP_Text tt))
            Placer(tt, centreOrange + new Vector2(270f, 72f) * K, new Vector2(660f, 60f) * K, 48f * K, encre);   // à droite des pictos

        Transform pictos = panneau.Find("Pictos");
        if (pictos != null)
        {
            // Une plaque sombre derrière les pictos : leurs couleurs (or, crème, cyan) ne se lisent pas sur l'orange
            Image plaque = Forme("Plaque pictos", panneau, centreOrange + new Vector2(-380f, 0f) * K, new Vector2(580f, 112f) * K, new Color(0.10f, 0.04f, 0.06f, 0.88f));
            plaque.transform.SetSiblingIndex(pictos.GetSiblingIndex());
            RectTransform rp = (RectTransform)pictos;
            rp.anchoredPosition = centreOrange + new Vector2(-380f, 0f) * K;   // à gauche
            rp.localScale = Vector3.one * (0.5f * K);
        }

        Transform texte = panneau.Find("Texte");
        if (texte != null && texte.TryGetComponent(out TMP_Text tx))
            Placer(tx, centreOrange + new Vector2(270f, -28f) * K, new Vector2(660f, 130f) * K, 32f * K, encre);

        Transform passer = panneau.Find("Passer");   // "B2 : passer le tuto", sous les pictos
        if (passer != null && passer.TryGetComponent(out TMP_Text tp))
            Placer(tp, centreOrange + new Vector2(-380f, -92f) * K, new Vector2(560f, 36f) * K, 24f * K, encre);

        Transform b1 = panneau.Find("Continuer");
        if (b1 != null) ((RectTransform)b1).anchoredPosition = centreOrange + new Vector2(660f, -60f) * K;
    }

    static void Placer(TMP_Text t, Vector2 pos, Vector2 taille, float police, Color couleur)
    {
        t.rectTransform.anchoredPosition = pos;
        t.rectTransform.sizeDelta = taille;
        t.enableAutoSizing = true;
        t.fontSizeMin = 18f;
        t.fontSizeMax = police;
        t.color = couleur;
    }

    static Image Forme(string nom, Transform parent, Vector2 pos, Vector2 taille, Color couleur)
    {
        RectTransform rt = new GameObject(nom, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
        Image i = rt.gameObject.AddComponent<Image>();
        i.color = couleur;
        i.raycastTarget = false;
        return i;
    }
}
