using System.Collections.Generic;
using TMPro;
using UnityEngine;

// La salle du casino (les trois machines) en couleurs, avec des guirlandes d'ampoules autour des machines.
// Posée par HabillageArt au chargement de la scène Casino ; aucune lumière temps réel ajoutée (borne sans carte graphique).
public class SalleVivante : MonoBehaviour
{
    static readonly Dictionary<string, string> noms = new Dictionary<string, string>
    {
        { "Slot", "MACHINE À SOUS" }, { "Roulette", "LA ROUE" }, { "Blackjack", "BLACKJACK" },
    };

    readonly List<SpriteRenderer> ampoules = new List<SpriteRenderer>();
    int pasVu = -1;

    public static void Poser()
    {
        GameObject salle = GameObject.Find("/Casino");
        if (salle == null) return;
        Color mur = new Color(0.30f, 0.06f, 0.12f);
        foreach (string n in new[] { "Mur fond", "Mur gauche", "Mur droit", "Mur avant gauche", "Mur avant droit", "Dessus porte" }) Peindre(salle, n, mur);
        Peindre(salle, "Sol", new Color(0.16f, 0.04f, 0.08f));
        Peindre(salle, "Plafond", new Color(0.06f, 0.03f, 0.07f));
        // Panneaux des classements : crème, sans éclairage (l'un était brûlé par le soleil, l'autre dans l'ombre)
        foreach (string n in new[] { "Meilleurs", "Pires" })
        {
            GameObject c = GameObject.Find("/Hub/" + n);
            if (c == null) continue;
            Vector3 t = c.transform.lossyScale;
            SpriteRenderer fond = new GameObject("Fond " + n).AddComponent<SpriteRenderer>();
            fond.sprite = Art.Blanc;
            fond.color = new Color(0.95f, 0.88f, 0.74f);
            fond.transform.SetPositionAndRotation(c.transform.position - c.transform.forward * (t.z * 0.5f + 0.01f), c.transform.rotation);
            fond.transform.localScale = Art.Echelle(Art.Blanc, new Vector2(t.x, t.y));
            fond.transform.SetParent(c.transform, true);
            foreach (string texte in new[] { "Texte ", "Liste " })   // toujours devant ce fond
            {
                GameObject o = GameObject.Find("/Hub/" + texte + n);
                if (o != null && o.TryGetComponent(out Renderer r)) r.sortingOrder = 4;
            }
        }

        SalleVivante s = salle.AddComponent<SalleVivante>();
        foreach (KeyValuePair<string, string> m in noms)
        {
            Peindre(salle, m.Key, new Color(0.10f, 0.07f, 0.20f));
            Transform cube = salle.transform.Find(m.Key), texte = salle.transform.Find("Texte " + m.Key);
            if (cube == null) continue;
            if (texte != null && texte.TryGetComponent(out TextMeshPro t))
            {
                t.text = m.Value;
                t.color = new Color(1f, 0.82f, 0.3f);
                t.fontStyle = FontStyles.Bold;
                // Les commandes, en bas de la machine
                TextMeshPro aide = Instantiate(t, texte.parent);
                aide.name = "Aide " + m.Key;
                aide.transform.position = texte.position + Vector3.down * 1.9f;
                aide.rectTransform.sizeDelta = new Vector2(1.7f, 0.5f);
                aide.text = "B1 : JOUER\n<size=70%>B2 : sortir</size>";
                aide.color = Color.white;
            }
            s.Guirlande(cube);
        }
    }

    static void Peindre(GameObject parent, string nom, Color couleur)
    {
        Transform t = parent != null ? parent.transform.Find(nom) : null;
        if (t != null) Palette.Peindre(t.GetComponent<Renderer>(), couleur);
    }

    // Ampoules sur le tour de la face avant d'une machine
    void Guirlande(Transform cube)
    {
        Sprite rond = AttractMode.SpriteRondPartage != null ? AttractMode.SpriteRondPartage : Art.Blanc;
        Vector3 t = cube.lossyScale * 0.5f;
        float l = t.x - 0.08f, h = t.y - 0.08f, tour = 4f * (l + h);
        const int nombre = 30;
        for (int i = 0; i < nombre; i++)
        {
            float d = tour * i / nombre;
            Vector2 p = d < 2f * l ? new Vector2(-l + d, h)
                      : d < 2f * l + 2f * h ? new Vector2(l, h - (d - 2f * l))
                      : d < 4f * l + 2f * h ? new Vector2(l - (d - 2f * l - 2f * h), -h)
                      : new Vector2(-l, -h + (d - 4f * l - 2f * h));
            SpriteRenderer sr = new GameObject("Ampoule").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.transform.position = cube.position + new Vector3(p.x, p.y, -t.z - 0.05f);
            sr.transform.localScale = Art.Echelle(rond, Vector2.one * 0.1f);
            sr.sprite = rond;
            sr.sortingOrder = -1;   // derrière la façade du hub (ordre 0)
            ampoules.Add(sr);
        }
    }

    void Update()
    {
        int pas = (int)(Time.unscaledTime * 5f);
        if (pas == pasVu) return;
        pasVu = pas;
        for (int i = 0; i < ampoules.Count; i++)
            ampoules[i].color = (i + pas) % 3 == 0 ? new Color(1f, 0.95f, 0.7f) : new Color(0.5f, 0.28f, 0.08f);
    }
}
