using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Repère visuel permanent du mode entraînement, dans toutes les scènes (hub, salle, mini-jeux) :
//   - les lumières, la lumière ambiante et le fond de la caméra tirent vers une teinte (bleutée par défaut,
//     au lieu du rouge / or du casino), réglée dans CasinoCamera > Réglages entraînement ;
//   - un liseré de la teinte autour de l'écran et un bandeau "ENTRAÎNEMENT".
// Posé tout seul sur la PartieEntrainement (persistante) : rien à mettre dans les scènes.
// Quand l'entraînement s'arrête (retour au hub), les couleurs d'origine de la scène reviennent.
// Un mini-jeu dont le HUD est caché par le bandeau le déplace avec Tutoriel.PlacerBandeau (remis en place
// à chaque changement de scène).
public class AmbianceEntrainement : MonoBehaviour
{
    public static readonly Vector2 AncreDefaut = new Vector2(0.5f, 1f);
    public static readonly Vector2 PositionDefaut = new Vector2(0f, -14f);

    static AmbianceEntrainement instance;

    PartieEntrainement.Reglages r;
    readonly Dictionary<Light, Color> lumieres = new Dictionary<Light, Color>();
    Camera cam;
    Color fondCamera, ambiante;
    bool ambianteSauvee;
    RectTransform bandeau;

    void Awake() => instance = this;

    void Start()
    {
        PartieEntrainement p = GetComponent<PartieEntrainement>();
        r = p != null ? p.reglages : new PartieEntrainement.Reglages();
        Construire();
        SceneManager.sceneLoaded += SceneChargee;
        Appliquer();
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= SceneChargee;
        Restaurer();
        if (instance == this) instance = null;
    }

    void SceneChargee(Scene s, LoadSceneMode mode)
    {
        if (mode != LoadSceneMode.Single) return;
        lumieres.Clear();          // celles de l'ancienne scène ont disparu avec elle
        cam = null;
        ambianteSauvee = false;
        PlacerBandeau(AncreDefaut, PositionDefaut);
        Appliquer();
    }

    public static void PlacerBandeau(Vector2 ancre, Vector2 position)
    {
        if (instance == null || instance.bandeau == null) return;
        RectTransform b = instance.bandeau;
        b.anchorMin = b.anchorMax = b.pivot = ancre;
        b.anchoredPosition = position;
    }

    void Appliquer()
    {
        foreach (Light l in FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (lumieres.ContainsKey(l)) continue;
            lumieres[l] = l.color;
            l.color = Color.Lerp(l.color, r.teinte, r.forceTeinte);
        }
        if (!ambianteSauvee)
        {
            ambiante = RenderSettings.ambientLight;
            ambianteSauvee = true;
            RenderSettings.ambientLight = Color.Lerp(ambiante, r.teinte * ambiante.maxColorComponent, r.forceFond);
        }
        if (cam == null && Camera.main != null)
        {
            cam = Camera.main;
            fondCamera = cam.backgroundColor;
            cam.backgroundColor = Color.Lerp(fondCamera, r.teinte * Mathf.Max(0.08f, fondCamera.maxColorComponent), r.forceFond);
        }
    }

    void Restaurer()
    {
        foreach (KeyValuePair<Light, Color> kv in lumieres)
            if (kv.Key != null) kv.Key.color = kv.Value;
        lumieres.Clear();
        if (ambianteSauvee) RenderSettings.ambientLight = ambiante;
        if (cam != null) cam.backgroundColor = fondCamera;
    }

    void Construire()
    {
        GameObject racine = new GameObject("Entraînement (affichage)", typeof(RectTransform));
        racine.transform.SetParent(transform, false);   // persistant avec la partie
        Canvas canvas = racine.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 700;   // sous le tutoriel (800) et l'attract mode (900)
        CanvasScaler scaler = racine.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Transform t = racine.transform;

        if (r.epaisseurCadre > 0f)
        {
            Color c = r.teinte; c.a = 0.85f;
            Bord(t, c, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, r.epaisseurCadre));   // haut
            Bord(t, c, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, r.epaisseurCadre));   // bas
            Bord(t, c, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(r.epaisseurCadre, 0f));   // gauche
            Bord(t, c, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(r.epaisseurCadre, 0f));   // droite
        }

        bandeau = Ui.Groupe("Bandeau", t, Vector2.zero, new Vector2(320f, 70f));
        Ui.Forme("Cadre", bandeau, Vector2.zero, bandeau.sizeDelta, r.teinte, Ui.Arrondi);
        Ui.Forme("Fond", bandeau, Vector2.zero, bandeau.sizeDelta - new Vector2(10f, 10f), new Color(0.05f, 0.07f, 0.12f, 0.95f), Ui.Arrondi);
        TextMeshProUGUI txt = Ui.Texte("Mot", bandeau, Vector2.zero, new Vector2(300f, 60f), r.texteBandeau, 40f, r.couleurTexteBandeau);
        txt.fontStyle = FontStyles.Bold;
        PlacerBandeau(AncreDefaut, PositionDefaut);
    }

    static void Bord(Transform parent, Color c, Vector2 min, Vector2 max, Vector2 taille)
    {
        Image i = Ui.Forme("Liseré", parent, Vector2.zero, taille, c, null);
        RectTransform rt = i.rectTransform;
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = new Vector2(min.x == max.x ? min.x : 0.5f, min.y == max.y ? min.y : 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = taille;
    }
}
