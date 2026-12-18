using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Machine à sous : les panneaux de la créa (Assets/Art/UI) à la place des cadres noirs du HUD, posés en jeu.
//   panneau_jetons / panneau_temps : en haut à gauche / à droite
//   tableau_gains                  : la table des gains, avec le dessin de chaque fruit (bombe en haut, 7 en bas)
//   panneau_combo                  : sous la table
//   gagne_1/2, perdu_1/2, rembourse_1/2 : les bandeaux de résultat (les deux images alternent : lumières qui clignotent)
// Un fichier absent = l'ancien cadre reste. Textes foncés sur l'orange (HudClair).
public partial class SlotMachine
{
    bool hudClair;   // panneaux orange : textes foncés
    static readonly Color Encre = new Color(0.20f, 0.06f, 0.09f), EncreRouge = new Color(0.75f, 0.05f, 0.05f);

    // Couleurs des textes du HUD selon le fond (cadres noirs d'origine, ou panneaux orange de la créa)
    Color HudOr => hudClair ? Encre : Or;
    Color HudCreme => hudClair ? Encre : Creme;
    Color HudRouge => hudClair ? EncreRouge : Rouge;
    Color HudOrange => hudClair ? new Color(0.55f, 0.12f, 0.02f) : Orange;

    Image[] iconesTable;
    TMP_Text[] gainsTable;

    void HabillerHUD()
    {
        Sprite jetons = Art.Image("ui/panneau_jetons"), temps = Art.Image("ui/panneau_temps"),
               table = Art.Image("ui/tableau_gains"), combo = Art.Image("ui/panneau_combo");
        if (texteSolde == null) return;
        Transform racine = texteSolde.canvas.rootCanvas.transform;

        if (jetons != null || temps != null)
        {
            Transform barre = texteSolde.transform.parent;
            if (barre != null && barre.TryGetComponent(out Image fondBarre)) fondBarre.color = Color.clear;
            if (jetons != null) PanneauHaut(racine, jetons, texteSolde, new Vector2(0f, 1f), new Vector2(18f, -8f));
            if (temps != null && texteChronoPartie != null) PanneauHaut(racine, temps, texteChronoPartie, new Vector2(1f, 1f), new Vector2(-18f, -8f));
            if (texteEffet != null) texteEffet.rectTransform.anchoredPosition += new Vector2(0f, -60f);   // sous le panneau du temps
            hudClair = true;
        }

        if (table != null && texteCible != null)
        {
            // Le cadre "Cible" (bord + fond) devient l'image ; les lignes : dessin du fruit + multiplicateur
            RectTransform cadre = (RectTransform)texteCible.transform.parent.parent;
            Habiller(cadre, table);
            cadre.sizeDelta = new Vector2(330f, 330f * table.rect.height / table.rect.width);
            texteCible.gameObject.SetActive(false);
            int n = NbCibles + 1;
            iconesTable = new Image[n];
            gainsTable = new TMP_Text[n];
            float h = cadre.sizeDelta.y, haut = h * 0.34f, pas = h * 0.66f / n;
            for (int k = 0; k < n; k++)
            {
                int i = n - 1 - k;   // de haut en bas : bombe, orange, pomme, cerise, 7 (comme la maquette)
                float y = haut - pas * k;
                Image ic = Rect("Fruit " + symboles[i], cadre, new Vector2(-95f, y), Vector2.one * pas * 0.82f).gameObject.AddComponent<Image>();
                ic.sprite = Art.Image(CleImage(symboles[i]));
                ic.preserveAspect = true;
                ic.raycastTarget = false;
                ic.enabled = ic.sprite != null;
                iconesTable[i] = ic;
                TextMeshProUGUI g = Rect("Gain " + symboles[i], cadre, new Vector2(40f, y), new Vector2(190f, pas)).gameObject.AddComponent<TextMeshProUGUI>();
                g.alignment = TextAlignmentOptions.Left;
                g.fontSize = pas * 0.62f;
                g.fontStyle = FontStyles.Bold;
                g.color = i == NbCibles ? EncreRouge : Encre;
                g.raycastTarget = false;
                gainsTable[i] = g;
            }
        }

        if (combo != null && texteMultiplicateur != null)
        {
            RectTransform cadre = (RectTransform)texteMultiplicateur.transform.parent.parent;
            Habiller(cadre, combo);
            cadre.sizeDelta = new Vector2(340f, 340f * combo.rect.height / combo.rect.width);
            RectTransform t = texteMultiplicateur.rectTransform;
            t.sizeDelta = new Vector2(-60f, -34f);
            t.anchoredPosition = new Vector2(-6f, 6f);
            texteMultiplicateur.enableAutoSizing = true;   // la 2e ligne ("gagne pour l'augmenter") dépassait du panneau
            texteMultiplicateur.fontSizeMax = texteMultiplicateur.fontSize;
            texteMultiplicateur.fontSizeMin = 14f;
            hudClair = true;
        }
    }

    // Un panneau en haut de l'écran, le texte posé dessus
    static void PanneauHaut(Transform racine, Sprite s, TMP_Text texte, Vector2 coin, Vector2 decalage)
    {
        RectTransform p = Rect("Panneau " + texte.name + " (créa)", racine, Vector2.zero, new Vector2(400f, 400f * s.rect.height / s.rect.width));
        p.anchorMin = p.anchorMax = p.pivot = coin;
        p.anchoredPosition = decalage;
        Image im = p.gameObject.AddComponent<Image>();
        im.sprite = s;
        im.preserveAspect = true;
        im.raycastTarget = false;
        p.SetSiblingIndex(1);   // derrière le reste du HUD, devant le flash
        RectTransform rt = texte.rectTransform;
        rt.SetParent(p, false);
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(-60f, -40f);
        rt.anchoredPosition = new Vector2(-4f, 6f);
        texte.alignment = TextAlignmentOptions.Center;
        texte.enableAutoSizing = true;
        texte.fontSizeMin = 18f;
        texte.fontSizeMax = 52f;
    }

    // Un cadre (bord + fond noirs) remplacé par l'image de la créa
    static void Habiller(RectTransform cadre, Sprite s)
    {
        if (cadre.TryGetComponent(out Image bord)) { bord.sprite = s; bord.type = Image.Type.Simple; bord.color = Color.white; bord.preserveAspect = true; }
        foreach (Transform enfant in cadre)
            if (enfant.name.StartsWith("Fond") && enfant.TryGetComponent(out Image f)) f.color = Color.clear;
    }

    // La table des gains en dessins : appelée quand les multiplicateurs changent (combo)
    void AfficherTableDessins()
    {
        if (gainsTable == null) return;
        for (int i = 0; i < gainsTable.Length; i++)
            if (gainsTable[i] != null)
                gainsTable[i].text = i == NbCibles ? "BOUM" : $"x{Paie(i):0.#}";
    }

    // Le bandeau de résultat de la créa ("gagne", "perdu", "rembourse"), ou null s'il n'existe pas
    Sprite[] Banniere(string nom)
    {
        if (string.IsNullOrEmpty(nom)) return null;
        Sprite a = Art.Image("ui/" + nom + "_1"), b = Art.Image("ui/" + nom + "_2");
        if (a == null) return null;
        return new[] { a, b != null ? b : a };
    }

    Image imageBanniere;
    Image ImageBanniere()
    {
        if (imageBanniere == null && blocResultat != null)
        {
            imageBanniere = Rect("Bandeau (créa)", blocResultat, new Vector2(0f, 20f), new Vector2(1000f, 345f)).gameObject.AddComponent<Image>();
            imageBanniere.preserveAspect = true;
            imageBanniere.raycastTarget = false;
        }
        return imageBanniere;
    }
}
