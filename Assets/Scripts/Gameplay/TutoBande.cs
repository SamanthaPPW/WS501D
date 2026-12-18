using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// TUTORIEL EN BANDE « TUTO <NOM DU JEU> » : quelques écrans courts, la 1re fois qu'on arrive sur un jeu dans la partie.
//   TutoBande.Lancer("roulette");             // rien si déjà vu dans cette partie (clé "tuto.roulette")
//   yield return TutoBande.Attendre();         // dans une coroutine : attend qu'il soit fermé
// Textes : Assets/Resources/Tuto/tutos.json (un bloc par jeu : titre, écrans, commandes du dernier écran).
// Image de la bande : Assets/Art/Tuto/<jeu>.png (bande orange contour noir, titre, perso costumé à droite) ;
// absente, une bande orange provisoire est dessinée.
//   - texte qui s'écrit (machine à écrire) ; B1 = écran suivant (le 1er appui finit d'écrire le texte) ;
//   - B1 maintenu dureeAppuiLong (1 s) = tout passer (« Maintenir pour passer », avec une jauge) ;
//   - le dernier écran montre les boutons du jeu avec les icônes des commandes (Picto, voir Tutoriel.cs).
// Pendant la bande : jeu figé (Time.timeScale = 0, donc chrono de partie en pause) et entrées du jeu bloquées
// (AttractMode.EntreesBloquees), jusqu'au relâchement du B1 qui l'a fermée.
public class TutoBande : MonoBehaviour
{
    // ---------- Données (tutos.json) ----------

    [System.Serializable]
    public class Commande
    {
        public string touche = "B1";   // B1, B2, B3 ou joystick
        public string fleches = "◄ ►"; // pour le joystick
        public string texte = "";
    }

    [System.Serializable]
    public class Jeu
    {
        public string jeu, titre;
        public string[] ecrans;
        public Commande[] commandes;
    }

    [System.Serializable]
    class Fichier
    {
        public float vitesseTexte = 45f;     // lettres par seconde
        public float dureeAppuiLong = 1f;
        public Jeu[] jeux;
    }

    static Fichier donnees;

    static Fichier Donnees
    {
        get
        {
            if (donnees != null) return donnees;
            TextAsset t = Resources.Load<TextAsset>("Tuto/tutos");
            if (t != null)
            {
                try { donnees = JsonUtility.FromJson<Fichier>(t.text); }
                catch (System.Exception e) { Debug.LogWarning("TutoBande : tutos.json illisible (" + e.Message + ")"); }
            }
            else Debug.LogWarning("TutoBande : Resources/Tuto/tutos.json absent");
            if (donnees == null) donnees = new Fichier { jeux = new Jeu[0] };
            return donnees;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Oublier() { donnees = null; instance = null; }

    // ---------- API ----------

    static TutoBande instance;

    public static bool Ouvert => instance != null && instance.jeu != null;
    // Le jeu ignore ses entrées : bande ouverte, ou B1 qui l'a fermée pas encore relâché
    public static bool BloqueEntrees => instance != null && (instance.jeu != null || instance.attendRelache);

    // Ouvre la bande du jeu si c'est sa 1re visite dans la partie. Rend vrai si elle s'ouvre.
    public static bool Lancer(string cleJeu)
    {
        Partie p = Partie.Active;
        if (p == null || !p.PremiereVisite("tuto." + cleJeu)) return false;
        Jeu j = System.Array.Find(Donnees.jeux ?? new Jeu[0], x => x != null && x.jeu == cleJeu);
        if (j == null) { Debug.LogWarning("TutoBande : pas de tuto « " + cleJeu + " » dans tutos.json"); return false; }
        if (instance == null) new GameObject("Tuto bande").AddComponent<TutoBande>();   // dans la scène courante
        instance.Ouvrir(j);
        return true;
    }

    public static IEnumerator Attendre()
    {
        while (Ouvert) yield return null;
    }

    // ---------- Fonctionnement ----------

    const string bouton = "P1_B1";
    static readonly Color Noir = new Color(0.06f, 0.04f, 0.03f), Orange = new Color(1f, 0.55f, 0.12f),
                          Creme = new Color(0.95f, 0.91f, 0.85f);

    Jeu jeu;
    int ecran, nbEcrans;
    bool fige, attendRelache, appuiCompte;
    float echelleAvant = 1f, debutEcran, debutAppui = -1f, ouverteA;

    GameObject racine;
    RectTransform bande, zoneTexte, rangee, jauge;
    TextMeshProUGUI txtTexte, txtPage, txtAide, txtTitre;
    Image image;

    void Awake()
    {
        instance = this;
        Construire();
    }

    void OnDestroy()
    {
        if (fige) Time.timeScale = echelleAvant > 0f ? echelleAvant : 1f;   // jamais de jeu figé après un changement de scène
        if (instance == this) instance = null;
    }

    void Ouvrir(Jeu j)
    {
        jeu = j;
        nbEcrans = (j.ecrans?.Length ?? 0) + (j.commandes != null && j.commandes.Length > 0 ? 1 : 0);
        if (nbEcrans == 0) { jeu = null; return; }
        if (!fige)
        {
            echelleAvant = Time.timeScale;
            Time.timeScale = 0f;
            fige = true;
        }
        Sprite s = Art.Image("tuto/" + j.jeu);
        image.sprite = s != null ? s : null;
        image.color = s != null ? Color.white : Color.clear;
        image.preserveAspect = true;
        bande.Find("Provisoire").gameObject.SetActive(s == null);
        txtTitre.gameObject.SetActive(s == null);
        txtTitre.text = "TUTO " + (j.titre ?? j.jeu).ToUpperInvariant();
        racine.SetActive(true);
        ouverteA = Time.unscaledTime;
        appuiCompte = !Input.GetButton(bouton);   // un B1 déjà enfoncé à l'ouverture ne compte pas
        debutAppui = -1f;
        Montrer(0);
        Sons.Jouer(Son.Claque);
    }

    void Montrer(int i)
    {
        ecran = i;
        debutEcran = Time.unscaledTime;
        for (int k = rangee.childCount - 1; k >= 0; k--) Destroy(rangee.GetChild(k).gameObject);
        bool commandes = i >= (jeu.ecrans?.Length ?? 0);
        txtTexte.gameObject.SetActive(!commandes);
        rangee.gameObject.SetActive(commandes);
        if (commandes) DessinerCommandes();
        else
        {
            txtTexte.text = jeu.ecrans[i];
            txtTexte.maxVisibleCharacters = 0;
        }
        txtPage.text = $"{i + 1} / {nbEcrans}";
    }

    bool TexteFini => !txtTexte.gameObject.activeSelf || txtTexte.maxVisibleCharacters >= txtTexte.textInfo.characterCount;

    void Update()
    {
        if (jeu == null)
        {
            if (attendRelache && !Input.GetButton(bouton)) attendRelache = false;
            return;
        }
        float t = Time.unscaledTime;

        // Arrivée de la bande
        float k = Mathf.Clamp01((t - ouverteA) / 0.25f);
        bande.localScale = Vector3.one * Mathf.Lerp(0.7f, 1f, 1f - (1f - k) * (1f - k));

        // Machine à écrire
        if (txtTexte.gameObject.activeSelf)
            txtTexte.maxVisibleCharacters = Mathf.FloorToInt((t - debutEcran) * Mathf.Max(5f, Donnees.vitesseTexte));

        if (AttractMode.DemoAffichee) return;   // la démonstration passe par-dessus : B1 ne compte pas

        // B1 : appui court = suivant (au relâchement), appui long = tout passer
        if (!appuiCompte) { if (!Input.GetButton(bouton)) appuiCompte = true; return; }
        if (Input.GetButtonDown(bouton)) debutAppui = t;
        float duree = Mathf.Max(0.2f, Donnees.dureeAppuiLong);
        if (debutAppui >= 0f && Input.GetButton(bouton))
        {
            float tenu = (t - debutAppui) / duree;
            jauge.localScale = new Vector3(Mathf.Clamp01(tenu), 1f, 1f);
            if (tenu >= 1f) { Sons.Jouer(Son.Clac); Fermer(); }
            return;
        }
        jauge.localScale = new Vector3(0f, 1f, 1f);
        if (debutAppui >= 0f && Input.GetButtonUp(bouton))
        {
            debutAppui = -1f;
            Sons.Jouer(Son.Clac);
            if (!TexteFini) txtTexte.maxVisibleCharacters = 99999;   // 1er appui : le texte entier
            else if (ecran + 1 < nbEcrans) Montrer(ecran + 1);
            else Fermer();
        }
        txtAide.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(t * 5f));
    }

    void Fermer()
    {
        jeu = null;
        debutAppui = -1f;
        attendRelache = Input.GetButton(bouton);   // le B1 qui ferme n'arrive pas au jeu
        racine.SetActive(false);
        if (fige)
        {
            Time.timeScale = echelleAvant > 0f ? echelleAvant : 1f;
            fige = false;
        }
    }

    // ---------- Construction (1920 x 1080) ----------

    // Zone du texte dans la bande, en fraction de sa taille (depuis le coin bas gauche) : voir Assets/Art/LISEZMOI.md
    static readonly Rect zone = new Rect(0.06f, 0.22f, 0.74f, 0.38f);
    const float largeurBande = 1800f, hauteurBande = 620f;

    void Construire()
    {
        GameObject cv = new GameObject("Canvas tuto bande");
        cv.transform.SetParent(transform, false);
        Canvas c = cv.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 900;   // au-dessus des HUD des jeux
        CanvasScaler sc = cv.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 1f;
        racine = cv;

        Ui.Plein("Voile", cv.transform, new Color(0f, 0f, 0f, 0.6f));

        bande = Ui.Groupe("Bande", cv.transform, new Vector2(0f, 40f), new Vector2(largeurBande, hauteurBande));

        // Bande provisoire (sans image de la créa) : orange, contour noir, place du perso à droite
        RectTransform prov = Ui.Groupe("Provisoire", bande, Vector2.zero, new Vector2(largeurBande, hauteurBande));
        Ui.Forme("Contour", prov, new Vector2(0f, -20f), new Vector2(largeurBande - 40f, 430f), Noir, Ui.Arrondi);
        Ui.Forme("Orange", prov, new Vector2(0f, -20f), new Vector2(largeurBande - 64f, 406f), Orange, Ui.Arrondi);
        Ui.Forme("Perso (provisoire)", prov, new Vector2(largeurBande * 0.39f, 0f), new Vector2(260f, 520f), new Color(0.15f, 0.1f, 0.08f, 0.85f), Ui.Arrondi);
        Ui.Texte("Perso ?", prov, new Vector2(largeurBande * 0.39f, 0f), new Vector2(240f, 200f), "?", 160f, Orange);

        image = Ui.Forme("Image", bande, Vector2.zero, new Vector2(largeurBande, hauteurBande), Color.white, null);
        image.preserveAspect = true;

        txtTitre = Ui.Texte("Titre", bande, new Vector2(-largeurBande * 0.07f, hauteurBande * 0.5f - 95f), new Vector2(1300f, 120f), "", 96f, Orange);
        txtTitre.outlineWidth = 0.3f;   // orange contour noir, comme la bande
        txtTitre.outlineColor = new Color32(15, 10, 8, 255);

        // Zone du texte (et de la rangée des commandes, au dernier écran)
        zoneTexte = Ui.Groupe("Zone texte", bande, Vector2.zero, Vector2.zero);
        zoneTexte.anchorMin = new Vector2(zone.xMin, zone.yMin);
        zoneTexte.anchorMax = new Vector2(zone.xMax, zone.yMax);
        zoneTexte.offsetMin = zoneTexte.offsetMax = Vector2.zero;
        txtTexte = Ui.Texte("Texte", zoneTexte, Vector2.zero, Vector2.zero, "", 56f, Noir);
        Etirer(txtTexte.rectTransform);
        txtTexte.alignment = TextAlignmentOptions.Left;
        txtTexte.fontStyle = FontStyles.Normal;
        txtTexte.fontSizeMin = 30f;
        rangee = Ui.Groupe("Commandes", zoneTexte, Vector2.zero, Vector2.zero);
        Etirer(rangee);

        txtPage = Ui.Texte("Page", bande, new Vector2(largeurBande * (zone.xMax - 0.5f) - 60f, hauteurBande * (zone.yMin - 0.5f) - 10f), new Vector2(140f, 40f), "", 28f, Noir);

        // Sous la bande : « B1 : suivant », « Maintenir pour passer » et sa jauge
        RectTransform bas = Ui.Groupe("Aide", cv.transform, new Vector2(0f, -330f), new Vector2(900f, 90f));
        txtAide = Ui.Texte("B1 suivant", bas, new Vector2(0f, 18f), new Vector2(900f, 50f), "<color=#5FE37F>B1</color> : suivant", 40f, Creme);
        Ui.Texte("Maintenir", bas, new Vector2(0f, -20f), new Vector2(600f, 30f), "Maintenir pour passer", 24f, new Color(0.8f, 0.76f, 0.7f));
        Ui.Forme("Jauge fond", bas, new Vector2(0f, -42f), new Vector2(240f, 8f), new Color(1f, 1f, 1f, 0.18f), null);
        Image j = Ui.Forme("Jauge", bas, new Vector2(-120f, -42f), new Vector2(240f, 8f), Orange, null);
        j.rectTransform.pivot = new Vector2(0f, 0.5f);
        jauge = j.rectTransform;
        jauge.localScale = new Vector3(0f, 1f, 1f);

        racine.SetActive(false);
    }

    static void Etirer(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    // Dernier écran : les boutons du jeu, une icône (Picto) et sa légende chacun
    void DessinerCommandes()
    {
        Commande[] cs = jeu.commandes;
        float l = zoneTexte.rect.width > 0f ? zoneTexte.rect.width : largeurBande * zone.width;
        float h = zoneTexte.rect.height > 0f ? zoneTexte.rect.height : hauteurBande * zone.height;
        float pas = l / cs.Length;
        float echelle = Mathf.Min(0.8f, (h - 70f) / 170f);
        for (int i = 0; i < cs.Length; i++)
        {
            Commande c = cs[i];
            float x = -l * 0.5f + pas * (i + 0.5f);
            Picto p = c.touche != null && c.touche.ToLowerInvariant() == "joystick" ? Picto.Joystick(c.fleches)
                    : Picto.Bouton(c.touche != null && c.touche.Length >= 2 ? c.touche[1] - '0' : 1);
            RectTransform g = Ui.Groupe(c.touche, rangee, new Vector2(x, h * 0.14f), new Vector2(p.Largeur, 170f));
            g.localScale = Vector3.one * echelle;
            p.Dessiner(g);
            Ui.Texte("Légende", rangee, new Vector2(x, -h * 0.5f + 48f), new Vector2(pas - 30f, 40f), c.texte, 28f, Noir);
        }
    }
}
