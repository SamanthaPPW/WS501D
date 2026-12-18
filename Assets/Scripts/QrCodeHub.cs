using TMPro;
using UnityEngine;
using UnityEngine.UI;

// QR code du site du jeu (Assets/Art/UI/qrcode.png, voir Assets/Art/LISEZMOI.md) :
//   - sur la façade du hub, en bas à droite, au-dessus du panneau B1 ; il s'efface avec la façade quand la caméra
//     entre dans la salle. Il ne bouge pas quand le classement s'affiche dans le panneau de la façade ;
//     sans façade, il se cache quand le classement est vu de près ;
//   - en plus petit sous le score, sur l'écran de fin (le grand est alors caché).
// Posé dans la scène Casino par BuildCasinoScene (texte et tailles réglables dans l'Inspector) ; s'il n'y est pas,
// HabillageArt le crée avec les valeurs par défaut. Sans l'image, rien ne s'affiche.
// Lisibilité : interface plein écran en pixels d'un écran 1920 x 1080 (1 pour 1 sur la borne), image importée sans
// filtre ni compression (ArtEditor), fond blanc autour de sa propre zone de silence, jamais tournée ni animée.
public class QrCodeHub : MonoBehaviour
{
    [Tooltip("Texte au-dessus du QR code (hub et écran de fin)")]
    [TextArea(1, 3)] public string texte = "Scanne-moi : donne ton avis";

    [Header("Hub (façade)")]
    [Tooltip("Côté de l'image du QR code, en pixels d'un écran 1920 x 1080 (sa zone de silence comprise). " +
             "300 : le code lui-même fait environ 240 px, assez pour un téléphone devant la borne.")]
    public float cote = 300f;
    [Tooltip("Coin bas droit du bloc : distance au bord droit (x) et au bas de l'écran (y), en pixels 1920 x 1080. " +
             "Par défaut juste au-dessus du panneau B1 de la façade.")]
    public Vector2 coin = new Vector2(40f, 310f);

    [Header("Écran de fin")]
    public bool surEcranFin = true;
    public float coteFin = 220f;
    [Tooltip("Haut du bloc, sous le milieu de l'écran (pixels 1920 x 1080) : sous le texte du score")]
    public float descenteFin = 110f;

    [Tooltip("Sous l'interface Anatidae (0) et la démonstration (900)")]
    public int ordreCanvas = -10;

    static readonly Color Orange = new Color(0.98f, 0.65f, 0.13f), Encre = new Color(0.10f, 0.04f, 0.06f),
                          Noir = new Color(0.03f, 0.03f, 0.06f);

    Camera cam;
    CasinoCamera hub;
    CanvasGroup groupeHub, groupeFin;
    RectTransform etiquetteHub, etiquetteFin;

    // Pour HabillageArt : scène générée avant l'ajout du QR code
    public static void Assurer()
    {
        if (FindAnyObjectByType<QrCodeHub>() == null) new GameObject("QR code").AddComponent<QrCodeHub>();
    }

    void Start()
    {
        Sprite qr = Art.Image("ui/qrcode");
        if (qr == null) { enabled = false; return; }   // pas d'image : rien, sans erreur

        GameObject racine = new GameObject("QR code (affichage)", typeof(RectTransform));
        racine.transform.SetParent(transform, false);
        Canvas canvas = racine.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = ordreCanvas;
        canvas.pixelPerfect = true;   // carrés du code alignés sur les pixels de l'écran
        CanvasScaler scaler = racine.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform b = Bloc("Hub", racine.transform, qr, cote, 30f, out groupeHub, out etiquetteHub);
        b.anchorMin = b.anchorMax = b.pivot = new Vector2(1f, 0f);
        b.anchoredPosition = new Vector2(-Mathf.Round(coin.x), Mathf.Round(coin.y));

        if (surEcranFin)
        {
            b = Bloc("Fin", racine.transform, qr, coteFin, 24f, out groupeFin, out etiquetteFin);
            b.anchorMin = b.anchorMax = new Vector2(0.5f, 0.5f);
            b.pivot = new Vector2(0.5f, 1f);
            b.anchoredPosition = new Vector2(0f, -Mathf.Round(descenteFin));
        }
        LateUpdate();
    }

    void LateUpdate()
    {
        if (cam == null) { cam = Camera.main; if (cam != null) hub = cam.GetComponent<CasinoCamera>(); }
        bool saisie = Anatidae.HighscoreManager.IsHighscoreInputScreenShown;
        GameSession g = GameSession.Instance;
        bool fin = groupeFin != null && g != null && g.EcranFin && !saisie;
        bool surHub = !fin && !saisie && cam != null && (hub == null || !hub.ClassementDePres || hub.SelecteurSurFacade);
        Montrer(groupeHub, surHub ? FacadeHub.Opacite(cam) : 0f);
        Montrer(groupeFin, fin ? 1f : 0f);

        // L'étiquette respire un peu (comme le panneau B1) ; le code, lui, ne bouge pas
        float pouls = 1f + 0.03f * Mathf.Sin(Time.unscaledTime * 4f);
        if (etiquetteHub != null) etiquetteHub.localScale = Vector3.one * pouls;
        if (etiquetteFin != null) etiquetteFin.localScale = Vector3.one * pouls;
    }

    static void Montrer(CanvasGroup g, float alpha)
    {
        if (g == null) return;
        bool visible = alpha > 0f;
        if (g.gameObject.activeSelf != visible) g.gameObject.SetActive(visible);
        g.alpha = alpha;
    }

    // ---------- Construction ----------

    // Un bloc : étiquette orange avec le texte, posée sur le cadre (ombre, noir, orange, noir, blanc, puis le code),
    // dans le style des panneaux de la façade
    RectTransform Bloc(string nom, Transform parent, Sprite qr, float c, float corps, out CanvasGroup groupe, out RectTransform etiquette)
    {
        c = Mathf.Round(c);
        float blanc = Mathf.Max(6f, Mathf.Round(c * 0.03f)), filet = 4f, orange = Mathf.Max(8f, Mathf.Round(c * 0.035f));
        float cadre = c + 2f * (blanc + filet + orange + filet);
        float hEtiquette = Mathf.Round(corps * 2.5f), ombre = Mathf.Round(c * 0.025f);

        RectTransform b = new GameObject("QR code " + nom, typeof(RectTransform)).GetComponent<RectTransform>();
        b.SetParent(parent, false);
        b.sizeDelta = new Vector2(cadre + ombre, cadre + hEtiquette - filet + ombre);
        groupe = b.gameObject.AddComponent<CanvasGroup>();
        groupe.interactable = groupe.blocksRaycasts = false;

        // Cadre, en bas du bloc (coordonnées depuis le coin bas gauche du bloc)
        Vector2 centre = new Vector2(cadre * 0.5f, ombre + cadre * 0.5f);
        Plaque("Ombre", b, centre + new Vector2(ombre, -ombre), Vector2.one * cadre, Noir);
        Plaque("Bord", b, centre, Vector2.one * cadre, Noir);
        Plaque("Cadre orange", b, centre, Vector2.one * (cadre - 2f * filet), Orange);
        Plaque("Filet", b, centre, Vector2.one * (c + 2f * (blanc + filet)), Noir);
        Plaque("Fond blanc", b, centre, Vector2.one * (c + 2f * blanc), Color.white);
        Image code = Plaque("Code", b, centre, Vector2.one * c, Color.white);
        code.sprite = qr;
        code.preserveAspect = true;

        // Étiquette au-dessus, qui chevauche le haut du cadre
        Vector2 centreEtiquette = new Vector2(cadre * 0.5f, ombre + cadre - filet + hEtiquette * 0.5f);
        Plaque("Ombre étiquette", b, centreEtiquette + new Vector2(ombre, -ombre), new Vector2(cadre, hEtiquette), Noir);
        etiquette = Plaque("Étiquette", b, centreEtiquette, new Vector2(cadre, hEtiquette), Noir).rectTransform;
        Plaque("Fond", etiquette, new Vector2(cadre, hEtiquette) * 0.5f, new Vector2(cadre - 2f * filet, hEtiquette - 2f * filet), Orange);

        TextMeshProUGUI t = new GameObject("Texte", typeof(RectTransform)).AddComponent<TextMeshProUGUI>();
        t.rectTransform.SetParent(etiquette, false);
        t.rectTransform.anchorMin = Vector2.zero;
        t.rectTransform.anchorMax = Vector2.one;
        t.rectTransform.offsetMin = new Vector2(filet + 10f, filet + 4f);
        t.rectTransform.offsetMax = new Vector2(-filet - 10f, -filet - 4f);
        if (AttractMode.PolicePartagee != null) t.font = AttractMode.PolicePartagee;
        t.text = texte;
        t.fontStyle = FontStyles.Bold;
        t.color = Encre;
        t.alignment = TextAlignmentOptions.Center;
        t.enableAutoSizing = true;   // texte modifiable : il ne déborde jamais (sur 2 lignes s'il le faut)
        t.fontSizeMax = corps;
        t.fontSizeMin = corps * 0.5f;
        t.lineSpacing = -10f;
        t.raycastTarget = false;
        return b;
    }

    static Image Plaque(string nom, Transform parent, Vector2 centre, Vector2 taille, Color couleur)
    {
        Image i = new GameObject(nom, typeof(RectTransform)).AddComponent<Image>();
        RectTransform r = i.rectTransform;
        r.SetParent(parent, false);
        r.anchorMin = r.anchorMax = Vector2.zero;
        r.anchoredPosition = centre;
        r.sizeDelta = taille;
        i.sprite = Art.Blanc;
        i.color = couleur;
        i.raycastTarget = false;
        return i;
    }
}
