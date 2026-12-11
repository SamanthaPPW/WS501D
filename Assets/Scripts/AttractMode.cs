using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Attract mode (checklist borne, point 8) : après un moment sans aucune entrée, une démonstration passe en boucle
// PAR-DESSUS le jeu : le titre claque, la gomme tremble puis frappe, puis "APPUIE SUR UN BOUTON".
// La moindre entrée l'arrête et rend la main au jeu SANS déclencher d'action : tant que la démonstration est
// affichée, et jusqu'à ce que l'entrée qui l'a arrêtée soit relâchée, EntreesBloquees est vrai et le jeu
// (CasinoCamera, Blackjack, Manette, gommes) ignore les boutons et le joystick.
// Le minuteur de 60 s de MenuManager (retour au menu de la borne) n'est pas touché : il continue de compter.
//
// Actif seulement quand aucune partie chronométrée n'existe : hub, et toute la salle en mode entraînement.
// Jamais pendant une partie, ni pendant l'écran de fin, ni pendant la saisie du nom.
//
// Posé dans chaque scène par PreparationBorne (prefab Assets/Prefabs/AttractMode.prefab) : le délai se règle
// une seule fois sur le prefab. L'affichage est construit au démarrage, aucune autre référence n'est nécessaire.
[DefaultExecutionOrder(-1000)]   // avant les scripts du jeu : l'entrée qui l'arrête est bloquée dès sa 1re frame
public class AttractMode : MonoBehaviour
{
    [Header("Déclenchement")]
    [Tooltip("Secondes sans aucune entrée avant que la démonstration se lance")]
    [Min(1f)] public float delaiInactivite = 20f;
    [Tooltip("Joystick : au-delà de cette valeur, c'est une entrée")]
    [Range(0.05f, 0.95f)] public float deadZone = 0.5f;
    public string[] boutons = { "P1_B1", "P1_B2", "P1_B3" };
    public string[] axes = { "P1_Horizontal", "P1_Vertical" };

    [Header("Séquence (en boucle)")]
    public string titre = "CASI-NO!";
    public string motFrappe = "EFFACÉ !";
    public string invite = "APPUIE SUR UN BOUTON";
    [Min(4f)] public float dureeBoucle = 7f;

    [Header("Affichage")]
    [Tooltip("Au-dessus de l'interface du jeu ; l'interface Anatidae (texte \"Retour au menu\") est remontée au-dessus")]
    public int ordreCanvas = 900;
    public Color couleurFond = new Color(0.05f, 0.02f, 0.03f, 0.88f);
    public Color couleurTitre = new Color(0.95f, 0.80f, 0.30f);
    public Color couleurGomme = new Color(1f, 0.65f, 0.78f);
    public Color couleurColere = new Color(1f, 0.12f, 0.12f);
    public Color couleurBande = new Color(0.2f, 0.35f, 0.85f);
    public Color couleurInvite = Color.white;
    [Tooltip("Remplis par l'Editor (sprites intégrés de Unity) ; vides = formes carrées")]
    public Sprite spriteRond, spriteArrondi;
    [Tooltip("Vide = police TextMeshPro par défaut")]
    public TMP_FontAsset police;

    static AttractMode instance;

    // Vrai tant que la démonstration est affichée
    public static bool Actif => instance != null && instance.actif;
    // Vrai tant que le jeu doit ignorer les entrées : démonstration affichée, ou entrée d'arrêt pas encore relâchée,
    // ou étape de tutoriel de l'entraînement affichée (voir Tutoriel) : un seul test pour les mini-jeux
    public static bool EntreesBloquees => DemoAffichee || Tutoriel.BloqueEntrees;
    // La démonstration seule (sans le tutoriel)
    public static bool DemoAffichee => instance != null && (instance.actif || instance.attendRelache);

    // Sprites et police transmis à l'interface construite en jeu (tutoriel, bandeau d'entraînement)
    public static Sprite SpriteRondPartage => instance != null ? instance.spriteRond : null;
    public static Sprite SpriteArrondiPartage => instance != null ? instance.spriteArrondi : null;
    public static TMP_FontAsset PolicePartagee => instance != null ? instance.police : null;

    float inactif;
    bool actif, attendRelache;
    float debut;

    // Affichage
    GameObject racine;
    CanvasGroup groupe;
    RectTransform rtTitre, rtGomme, rtFrappe, rtInvite;
    TextMeshProUGUI txtTitre, txtOmbre, txtFrappe, txtInvite;
    Sprite[] animCalme, animMontee, animEnervee;   // animations de la créa (Assets/Art/Gomme/Animations), null si absentes
    Image corps, eclair, imageTitre;   // imageTitre : logo de la créa (Assets/Art/UI/titre.png), s'il existe
    RectTransform[] sourcils = new RectTransform[2];
    RectTransform bouche;
    static readonly Vector2 posTitre = new Vector2(0f, 230f);
    static readonly Vector2 posGomme = new Vector2(560f, -120f);

    void Awake()
    {
        instance = this;
        Construire();
        racine.SetActive(false);
    }

    void Start()
    {
        // Le texte "Retour au menu..." de MenuManager doit rester visible par-dessus la démonstration
        MenuManager mm = FindAnyObjectByType<MenuManager>();
        if (mm != null && mm.TryGetComponent(out Canvas c) && c.sortingOrder <= ordreCanvas) c.sortingOrder = ordreCanvas + 1;
    }

    void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    void OnDisable()
    {
        if (actif) Arreter(false);
    }

    void Update()
    {
        bool entree = EntreeDetectee();

        if (actif)
        {
            if (entree || !Autorise()) Arreter(entree);
            else Animer(Time.unscaledTime - debut);
            return;
        }

        if (attendRelache)
        {
            // L'entrée qui a arrêté la démonstration ne doit rien faire en jeu : on attend qu'elle soit relâchée
            if (!entree) attendRelache = false;
            inactif = 0f;
            return;
        }

        if (entree || !Autorise()) { inactif = 0f; return; }
        inactif += Time.unscaledDeltaTime;
        if (inactif >= delaiInactivite) Demarrer();
    }

    // Pas pendant une partie chronométrée (ni son écran de fin), ni pendant la saisie du nom
    static bool Autorise() =>
        GameSession.Instance == null && !Anatidae.HighscoreManager.IsHighscoreInputScreenShown;

    bool EntreeDetectee()
    {
        foreach (string b in boutons)
            if (Input.GetButton(b) || Input.GetButtonDown(b) || Input.GetButtonUp(b)) return true;
        foreach (string a in axes)
            if (Mathf.Abs(Input.GetAxisRaw(a)) > deadZone) return true;
        return false;
    }

    void Demarrer()
    {
        actif = true;
        debut = Time.unscaledTime;
        racine.SetActive(true);
        Animer(0f);
    }

    void Arreter(bool parEntree)
    {
        actif = false;
        attendRelache = parEntree;
        inactif = 0f;
        racine.SetActive(false);
    }

    // ---------- Animation (t = secondes depuis le lancement, la séquence boucle) ----------

    void Animer(float t)
    {
        groupe.alpha = Mathf.Clamp01(t / 0.4f);   // fondu d'entrée, une seule fois
        float b = t % dureeBoucle;

        // 1. Le titre claque (grossit puis se pose)
        float k = Mathf.Clamp01(b / 0.45f);
        float echelle = Mathf.Lerp(2.6f, 1f, 1f - (1f - k) * (1f - k));
        txtTitre.alpha = k;
        txtOmbre.alpha = 0.6f * k;
        if (imageTitre != null) imageTitre.color = new Color(1f, 1f, 1f, k);
        rtTitre.localScale = Vector3.one * echelle;
        rtTitre.anchoredPosition = posTitre;

        // 2. La gomme arrive, tremble de plus en plus et rougit...
        const float arrivee = 0.5f, debutTremble = 1.0f, frappe = 2.6f, impact = 2.85f, retour = 3.6f;
        Vector2 pos = posGomme;
        float rot = 0f, taille = 1f, colere = 0f;
        if (b < arrivee) pos.x = posGomme.x + 900f;
        else if (b < debutTremble) pos.x = Mathf.Lerp(posGomme.x + 900f, posGomme.x, Lisse((b - arrivee) / (debutTremble - arrivee)));
        else if (b < frappe)
        {
            colere = (b - debutTremble) / (frappe - debutTremble);
            pos += Random.insideUnitCircle * Mathf.Lerp(2f, 22f, colere);
            rot = Random.Range(-4f, 4f) * colere;
        }
        // 3. ...puis frappe le titre
        else if (b < impact)
        {
            float f = Lisse((b - frappe) / (impact - frappe));
            pos = Vector2.Lerp(posGomme, posTitre + new Vector2(260f, -60f), f);
            rot = Mathf.Lerp(0f, 35f, f);
            taille = Mathf.Lerp(1f, 1.25f, f);
            colere = 1f;
        }
        else if (b < retour)
        {
            float f = Lisse((b - impact) / (retour - impact));
            pos = Vector2.Lerp(posTitre + new Vector2(260f, -60f), posGomme, f);
            rot = Mathf.Lerp(35f, 0f, f);
            taille = Mathf.Lerp(1.25f, 1f, f);
            colere = 1f - f;
        }
        rtGomme.anchoredPosition = pos;
        rtGomme.localRotation = Quaternion.Euler(0f, 0f, rot);
        rtGomme.localScale = Vector3.one * taille;
        corps.color = Color.Lerp(couleurGomme, couleurColere, animCalme != null ? 0f : colere);
        if (animCalme != null)
        {
            if (b >= debutTremble && b < frappe) corps.sprite = animMontee[Mathf.Min((int)(colere * animMontee.Length), animMontee.Length - 1)];
            else
            {
                Sprite[] boucle = b >= frappe && b < retour ? animEnervee : animCalme;
                corps.sprite = boucle[(int)(t * 12f) % boucle.Length];
            }
        }
        for (int i = 0; i < 2; i++)
            sourcils[i].localRotation = Quaternion.Euler(0f, 0f, (i == 0 ? -1f : 1f) * Mathf.Lerp(-14f, 28f, colere));
        bouche.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-12f, 0f, colere));
        bouche.sizeDelta = new Vector2(bouche.sizeDelta.x, Mathf.Lerp(14f, 34f, colere));

        // Impact : éclair, le titre tremble, "EFFACÉ !" tamponné
        float depuisImpact = b - impact;
        bool apresImpact = depuisImpact >= 0f;
        eclair.color = new Color(1f, 1f, 1f, apresImpact ? Mathf.Clamp01(0.85f - depuisImpact * 2.8f) : 0f);
        if (apresImpact && depuisImpact < 0.45f)
            rtTitre.anchoredPosition = posTitre + Random.insideUnitCircle * 26f * (1f - depuisImpact / 0.45f);
        bool tampon = apresImpact && depuisImpact < 1.9f;
        rtFrappe.gameObject.SetActive(tampon);
        if (tampon)
        {
            float p = Mathf.Clamp01(depuisImpact / 0.18f);
            rtFrappe.localScale = Vector3.one * Mathf.Lerp(2.2f, 1f, p);
            txtFrappe.alpha = p;
        }

        // 4. "APPUIE SUR UN BOUTON" qui clignote
        bool inviteVisible = b >= retour - 0.3f && (b * 1.6f) % 1f < 0.7f;
        txtInvite.alpha = inviteVisible ? 1f : 0f;
        rtInvite.localScale = Vector3.one * (1f + 0.05f * Mathf.Sin(Time.unscaledTime * 6f));
    }

    static float Lisse(float x) => Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(x));

    // ---------- Construction de l'affichage (une fois, au démarrage) ----------

    void Construire()
    {
        racine = new GameObject("Attract (affichage)", typeof(RectTransform));
        racine.transform.SetParent(transform, false);
        Canvas canvas = racine.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = ordreCanvas;
        CanvasScaler scaler = racine.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        groupe = racine.AddComponent<CanvasGroup>();
        groupe.interactable = false;
        groupe.blocksRaycasts = false;
        Transform r = racine.transform;

        Image fond = Plein("Fond", r, couleurFond);

        txtOmbre = Texte("Titre ombre", r, posTitre + new Vector2(10f, -10f), new Vector2(1600f, 300f), titre, 230f, Color.black);
        txtTitre = Texte("Titre", r, posTitre, new Vector2(1600f, 300f), titre, 230f, couleurTitre);
        txtOmbre.transform.SetParent(txtTitre.transform, true);   // l'ombre suit le titre (échelle, tremblement)
        rtTitre = txtTitre.rectTransform;
        Sprite logo = Art.Image("ui/titre");
        if (logo != null)
        {
            txtTitre.text = txtOmbre.text = "";
            imageTitre = Forme("Logo (créa)", rtTitre, Vector2.zero, new Vector2(1400f, 400f), Color.white, null);
            imageTitre.sprite = logo;
            imageTitre.preserveAspect = true;
        }

        // La gomme (même dessin que les icônes du blackjack, en grand)
        const float h = 380f;
        rtGomme = Groupe("Gomme", r, posGomme, new Vector2(h * 0.62f, h));
        corps = Forme("Corps", rtGomme, Vector2.zero, new Vector2(h * 0.62f, h), couleurGomme, spriteArrondi);
        Forme("Bande", rtGomme, new Vector2(0f, -h * 0.3f), new Vector2(h * 0.64f, h * 0.2f), couleurBande, null);
        Color sombre = new Color(0.12f, 0.05f, 0.06f);
        for (int i = 0; i < 2; i++)
        {
            float s = i == 0 ? -1f : 1f;
            Forme("Oeil", rtGomme, new Vector2(s * h * 0.13f, h * 0.17f), Vector2.one * h * 0.17f, Color.white, spriteRond);
            Forme("Pupille", rtGomme, new Vector2(s * h * 0.13f - h * 0.025f, h * 0.15f), Vector2.one * h * 0.08f, sombre, spriteRond);
            sourcils[i] = Forme("Sourcil", rtGomme, new Vector2(s * h * 0.13f, h * 0.31f), new Vector2(h * 0.2f, h * 0.035f), sombre, null).rectTransform;
        }
        bouche = Forme("Bouche", rtGomme, new Vector2(0f, h * 0.01f), new Vector2(h * 0.26f, h * 0.04f), sombre, null).rectTransform;

        animCalme = Art.Sequence("gomme/animations/calme");
        animMontee = Art.Sequence("gomme/animations/montee") ?? animCalme;
        animEnervee = Art.Sequence("gomme/animations/enervee") ?? animCalme;
        if (animCalme != null && Art.Opaque("gomme/animations/calme")) fond.color = Color.black;   // images à fond noir : elles s'y fondent
        Sprite dessin = animCalme != null ? animCalme[0] : Art.Image("gomme/alerte");
        if (dessin == null) dessin = Art.Image("gomme/normale");
        if (dessin != null)
        {
            foreach (Transform t in rtGomme) if (t != corps.transform) t.gameObject.SetActive(false);
            corps.sprite = dessin;
            corps.type = Image.Type.Simple;
            corps.preserveAspect = true;
            corps.rectTransform.sizeDelta = animCalme != null ? new Vector2(h * 1.5f, h * 1.5f) : new Vector2(h, h);
            couleurGomme = Color.white;
        }

        txtFrappe = Texte("Frappe", r, posTitre + new Vector2(0f, -190f), new Vector2(1200f, 160f), motFrappe, 120f, couleurColere);
        txtFrappe.transform.localRotation = Quaternion.Euler(0f, 0f, 8f);
        rtFrappe = txtFrappe.rectTransform;

        txtInvite = Texte("Invite", r, new Vector2(0f, -380f), new Vector2(1600f, 140f), invite, 90f, couleurInvite);
        rtInvite = txtInvite.rectTransform;

        eclair = Plein("Eclair", r, new Color(1f, 1f, 1f, 0f));
    }

    static RectTransform Groupe(string nom, Transform parent, Vector2 pos, Vector2 taille)
    {
        RectTransform rt = new GameObject(nom, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
        return rt;
    }

    Image Forme(string nom, Transform parent, Vector2 pos, Vector2 taille, Color couleur, Sprite sprite)
    {
        Image i = Groupe(nom, parent, pos, taille).gameObject.AddComponent<Image>();
        i.color = couleur;
        i.raycastTarget = false;
        if (sprite != null)
        {
            i.sprite = sprite;
            i.type = sprite == spriteArrondi ? Image.Type.Sliced : Image.Type.Simple;
        }
        return i;
    }

    Image Plein(string nom, Transform parent, Color couleur)
    {
        Image i = Forme(nom, parent, Vector2.zero, Vector2.zero, couleur, null);
        i.rectTransform.anchorMin = Vector2.zero;
        i.rectTransform.anchorMax = Vector2.one;
        return i;
    }

    TextMeshProUGUI Texte(string nom, Transform parent, Vector2 pos, Vector2 taille, string contenu, float corpsPolice, Color couleur)
    {
        TextMeshProUGUI t = Groupe(nom, parent, pos, taille).gameObject.AddComponent<TextMeshProUGUI>();
        if (police != null) t.font = police;
        t.text = contenu;
        t.fontSize = corpsPolice;
        t.enableAutoSizing = true;   // ne déborde jamais de sa case
        t.fontSizeMax = corpsPolice;
        t.fontSizeMin = corpsPolice * 0.4f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = couleur;
        t.raycastTarget = false;
        return t;
    }
}
