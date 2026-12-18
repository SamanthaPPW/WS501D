using System.Collections.Generic;
using TMPro;
using UnityEngine;

// La façade de la créa (Assets/Art/Decors/facade), qui est l'écran du hub. Posée par HabillageArt.
//   - Panneau orange de gauche : le choix en cours (MEILLEURS, JOUER) ; ses flèches réagissent
//     au joystick et s'éteignent en bout de liste. Sur MEILLEURS, B1 : VOIR fait basculer ce même panneau entre
//     la présentation de l'option et le classement (top 5 : rang, nom, score), écrit dans le panneau avec sa perspective.
//     La caméra ne bouge plus entre les choix (CasinoCamera.SelecteurSurFacade) et le cube du classement est caché.
//   - Panneau orange en bas à droite : l'action du bouton B1.
//   - Auvent : le titre CASI-NO! qui pulse et ses ampoules.
// C'est un fond plein écran porté par la caméra, qui s'efface quand elle entre dans le casino.
// Les cubes "Jouer" et "Meilleurs" sont masqués.
// Les positions sont en pixels de l'image, ramenée à 1280 x 720 (0, 0 = en haut à gauche) : si la créa déplace
// un panneau dans l'image, il suffit de changer les nombres de Construire().
// Sans image de façade, rien de tout ça n'existe : le hub garde ses cubes.
public class FacadeHub : MonoBehaviour
{
    const float Distance = 15f;                  // devant le bâtiment en cubes, derrière les panneaux du hub
    const float ZPlein = -21f, ZEfface = -14f;   // le fondu se fait entre ces deux positions de la caméra

    static readonly Color Orange = new Color(0.98f, 0.65f, 0.13f), OrangeClair = new Color(1f, 0.9f, 0.6f),
                          Eteint = new Color(0.45f, 0.28f, 0.08f), Encre = new Color(0.10f, 0.04f, 0.06f),
                          Or = new Color(1f, 0.82f, 0.3f), Rose = new Color(1f, 0.3f, 0.65f);

    SpriteRenderer rendu;
    Renderer sol;
    Camera cam;
    CasinoCamera hub;
    Vector2 taille;                              // de l'image, en unités locales

    TextMeshPro choix, sousTitre, points, action, titre, classement;
    [Tooltip("Lignes du classement affichées dans le panneau")]
    public int lignesClassement = 5;
    static readonly Color EncreScore = new Color(0.42f, 0.16f, 0.02f);
    string classementVu;
    float prochainClassement;
    SpriteRenderer logo;
    readonly SpriteRenderer[] fleches = new SpriteRenderer[2];
    readonly List<SpriteRenderer> ampoules = new List<SpriteRenderer>();
    readonly List<SpriteRenderer> lueurs = new List<SpriteRenderer>();
    int choixVu = -1;
    bool partieVue, presVu, salleVisible = true;
    GameObject salle;
    int pasVu = -1;
    float alphaVu = -1f;
    MaterialPropertyBlock blocTitre;
    static readonly int idFace = Shader.PropertyToID("_FaceColor");
    float debutChoix;

    // 1 sur la façade, 0 dans la salle (aussi utilisé par le QR code du hub, avec ou sans image de façade)
    public static float Opacite(Camera c) => 1f - Mathf.InverseLerp(ZPlein, ZEfface, c.transform.position.z);

    public static void Poser(Sprite s, Camera cam)
    {
        FacadeHub f = new GameObject("Façade (créa)").AddComponent<FacadeHub>();
        f.cam = cam;
        f.hub = cam.GetComponent<CasinoCamera>();
        if (f.hub != null) f.hub.SelecteurSurFacade = true;
        f.taille = s.bounds.size;
        f.rendu = f.gameObject.AddComponent<SpriteRenderer>();
        f.rendu.sprite = s;   // ordre 0 : trié par distance, elle cache ainsi les textes de la salle
        f.transform.SetParent(cam.transform, false);
        f.transform.localPosition = new Vector3(0f, 0f, Distance);
        float h = 2f * Distance * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad);
        float k = Mathf.Max(h / f.taille.y, h * cam.aspect / f.taille.x);
        f.transform.localScale = new Vector3(k, k, 1f);

        GameObject go = GameObject.Find("/Sol exterieur");
        if (go != null) f.sol = go.GetComponent<Renderer>();
        if (f.sol != null) Palette.Peindre(f.sol, new Color(0.07f, 0.06f, 0.10f));
        // Le classement s'affiche dans le panneau de la façade : le cube (et son fond crème) n'a plus lieu d'être
        foreach (string nom in new[] { "Meilleurs", "Texte Meilleurs", "Liste Meilleurs" })
        {
            GameObject c = GameObject.Find("/Hub/" + nom);
            if (c != null) c.SetActive(false);
        }
        PanneauClassement.Charger(f);
        cam.clearFlags = CameraClearFlags.SolidColor;   // derrière la façade : la nuit, plus le ciel bleu d'Unity
        cam.backgroundColor = new Color(0.05f, 0.06f, 0.12f);
        foreach (string nom in new[] { "Jouer", "Texte Jouer" })
        {
            GameObject c = GameObject.Find("/Hub/" + nom);
            if (c != null && c.TryGetComponent(out Renderer r)) r.enabled = false;
        }
        f.Construire();
    }

    void Construire()
    {
        // Lueurs roses de part et d'autre de la porte
        for (int i = 0; i < 2; i++)
        {
            HaloDoux h = new GameObject("Lueur").AddComponent<HaloDoux>();
            h.transform.SetParent(transform, false);
            h.transform.localPosition = Point(i == 0 ? 440f : 835f, 430f);
            h.transform.localScale = new Vector3(taille.x * 0.2f, taille.y * 0.75f, 1f);
            SpriteRenderer sr = h.GetComponent<SpriteRenderer>();
            sr.sortingOrder = 1;
            lueurs.Add(sr);
        }

        // Panneau de gauche
        choix = Texte("Choix", 232f, 372f, 220f, 130f, Encre, true);
        sousTitre = Texte("Sous-titre", 233f, 470f, 226f, 72f, Encre, false);
        points = Texte("Points", 232f, 540f, 200f, 40f, Encre, true);
        // Classement : sous le titre, à la place du sous-titre (lignes de 44 px en 1280 de large, 66 px sur la borne)
        classement = Texte("Classement", 236f, 403f, 216f, 228f, Encre, true);
        classement.alignment = TextAlignmentOptions.Left;
        classement.lineSpacing = 6f;
        classement.gameObject.SetActive(false);
        fleches[0] = Fleche(new Vector2(24f, 401f), new Vector2(61f, 373f), new Vector2(61f, 429f));
        fleches[1] = Fleche(new Vector2(427f, 401f), new Vector2(390f, 373f), new Vector2(390f, 429f));

        // Panneau en bas à droite
        action = Texte("Action", 1026f, 574f, 206f, 60f, Encre, true);
        action.transform.localRotation = Quaternion.Euler(0f, 0f, -5f);

        // Auvent : titre et ampoules
        Sprite image = Art.Image("ui/titre");
        if (image != null)
        {
            logo = new GameObject("Logo").AddComponent<SpriteRenderer>();
            logo.transform.SetParent(transform, false);
            logo.transform.localPosition = Point(632f, 198f);
            logo.sprite = image;
            logo.sortingOrder = 3;
        }
        else
        {
            titre = Texte("Titre", 632f, 198f, 480f, 92f, Color.white, true);
            titre.text = "CASI-NO!";
            titre.characterSpacing = 8f;
        }
        Rangee(new Vector2(352f, 146f), new Vector2(908f, 146f), 19);
        Rangee(new Vector2(376f, 250f), new Vector2(952f, 250f), 19);
        LateUpdate();
    }

    // ---------- Chaque image ----------

    void LateUpdate()
    {
        float alpha = Opacite(cam);
        bool visible = alpha > 0f;
        if (rendu.enabled != visible)
        {
            rendu.enabled = visible;
            foreach (Transform t in transform) t.gameObject.SetActive(visible);
        }
        if (sol != null && sol.enabled != alpha < 1f) sol.enabled = alpha < 1f;   // le sol en cube couperait l'image
        // Façade opaque : la salle derrière est invisible, inutile de la dessiner
        if (salle == null && salleVisible) salle = GameObject.Find("/Casino");
        bool montrer = alpha < 1f || Time.timeSinceLevelLoad < 0.5f;   // le temps que tout soit posé
        if (salle != null && salleVisible != montrer) { salleVisible = montrer; salle.SetActive(montrer); }
        if (!visible) return;
        rendu.color = Avec(Color.white, alpha);
        float temps = Time.unscaledTime;

        if (hub != null) AfficherChoix();
        // Le mot claque quand il change, puis se pose
        float claque = Mathf.Clamp01((temps - debutChoix) / 0.18f);
        choix.transform.localScale = Vector3.one * Mathf.Lerp(1.3f, 1f, claque);
        action.transform.localScale = Vector3.one * (1f + 0.04f * Mathf.Sin(temps * 5f));
        choix.alpha = action.alpha = points.alpha = classement.alpha = alpha;
        sousTitre.alpha = 0.85f * alpha;

        for (int i = 0; i < 2 && hub != null; i++)
        {
            int sens = i == 0 ? -1 : 1;
            bool possible = hub.IndexHub + sens >= 0 && hub.IndexHub + sens < hub.vuesHub.Length;
            float coup = hub.DernierePoussee == sens ? 1f - Mathf.Clamp01((temps - hub.HeurePoussee) / 0.35f) : 0f;
            Color c = possible ? Color.Lerp(Orange, OrangeClair, 0.5f + 0.5f * Mathf.Sin(temps * 4f)) : Eteint;
            fleches[i].color = Avec(Color.Lerp(c, Color.white, coup), alpha);
            fleches[i].transform.localScale = Vector3.one * (1f + 0.35f * coup);
        }

        // Titre au néon : il pulse, avec un bref grésillement de temps en temps
        float pouls = 0.5f + 0.5f * Mathf.Sin(temps * 2.5f);
        bool gresille = temps % 7f < 0.35f && (int)(temps * 22f) % 2 == 0;
        Transform enseigne = logo != null ? logo.transform : titre.transform;
        float base_ = logo != null ? Mathf.Min(480f * Px / logo.sprite.bounds.size.x, 96f * Px / logo.sprite.bounds.size.y) : 1f;
        enseigne.localScale = Vector3.one * base_ * (1f + 0.04f * pouls);
        if (logo != null) logo.color = Avec(gresille ? Color.gray : Color.white, alpha);
        else
        {
            // Couleur par bloc de propriétés : le texte n'est pas recalculé
            if (blocTitre == null) blocTitre = new MaterialPropertyBlock();
            blocTitre.SetColor(idFace, Avec(gresille ? Or * 0.4f : Color.Lerp(Or, Rose, pouls * 0.6f), alpha));
            titre.renderer.SetPropertyBlock(blocTitre);
        }

        int pas = (int)(temps * 5f);
        bool change = pas != pasVu || alpha != alphaVu;   // les ampoules ne bougent que 5 fois par seconde
        pasVu = pas;
        alphaVu = alpha;
        for (int i = 0; change && i < ampoules.Count; i++)
            ampoules[i].color = Avec((i + pas) % 3 == 0 ? new Color(1f, 0.95f, 0.75f) : new Color(0.45f, 0.28f, 0.1f), alpha);
        foreach (SpriteRenderer l in lueurs) l.color = Avec(Rose, (0.10f + 0.10f * pouls) * alpha);
    }

    static readonly string[] noms = { "MEILLEURS", "JOUER" };
    static readonly string[] details = { "le classement des champions", "à toi de jouer !" };

    void AfficherChoix()
    {
        int i = Mathf.Clamp(hub.IndexHub, 0, noms.Length - 1);
        bool partie = Partie.VraiePartieEnCours;
        bool surClassement = i != hub.indexJouer;
        bool voir = surClassement && hub.ClassementDePres;
        if (voir) AfficherClassement();
        if (i == choixVu && partie == partieVue && hub.ClassementDePres == presVu) return;
        if (choixVu >= 0 && (i != choixVu || hub.ClassementDePres != presVu)) debutChoix = Time.unscaledTime;
        choixVu = i;
        partieVue = partie;
        presVu = hub.ClassementDePres;

        // Vue classement : le titre remonte et rapetisse, le classement prend la place du sous-titre
        choix.transform.localPosition = voir ? Point(232f, 262f) : Point(232f, 372f);
        choix.rectTransform.sizeDelta = (voir ? new Vector2(200f, 62f) : new Vector2(220f, 130f)) * Px;
        choix.text = noms[i];
        sousTitre.gameObject.SetActive(!voir);
        classement.gameObject.SetActive(voir);
        sousTitre.text = partie && i == hub.indexJouer ? "ta partie est en cours" : details[i];
        action.text = surClassement ? (presVu ? "B1 : RETOUR" : "B1 : VOIR") : "B1 : ENTRER";
        string s = "";
        for (int k = 0; k < noms.Length; k++) s += k == i ? "<color=#1A0A10>•</color> " : "<color=#B06A10>•</color> ";
        points.text = s.TrimEnd();
        Perspective(choix);
        Perspective(sousTitre);
        if (voir) { classementVu = null; AfficherClassement(); }
    }

    // Le top du classement de la borne, dans le panneau ; relu deux fois par seconde (un nom vient d'être saisi)
    void AfficherClassement()
    {
        if (classementVu != null && Time.unscaledTime < prochainClassement) return;
        prochainClassement = Time.unscaledTime + 0.5f;
        string t = PanneauClassement.Texte(lignesClassement, ColorUtility.ToHtmlStringRGB(EncreScore),
            "Pas encore de score", "Classement indisponible\n<size=70%>(borne hors ligne)</size>", out bool liste, "68%");
        if (t == classementVu) return;
        classementVu = t;
        classement.text = t;
        classement.alignment = liste ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
        Perspective(classement);
    }

    // Le panneau de gauche est dessiné de biais : les textes rapetissent vers la droite, comme lui
    static void Perspective(TextMeshPro t)
    {
        t.ForceMeshUpdate();
        float l = t.rectTransform.rect.width;
        TMP_MeshInfo m = t.textInfo.meshInfo[0];
        if (m.vertices == null) return;
        for (int i = 0; i < m.vertexCount; i++)
            m.vertices[i].y *= Mathf.Lerp(1.12f, 0.88f, m.vertices[i].x / l + 0.5f);
        t.UpdateVertexData(TMP_VertexDataUpdateFlags.Vertices);
    }

    // ---------- Construction ----------

    float Px => taille.x / 1280f;   // un pixel de l'image (en 1280 de large), en unités locales

    Vector3 Point(float x, float y) => new Vector3((x - 640f) * Px, (360f - y) * Px, -0.01f);

    TextMeshPro Texte(string nom, float x, float y, float l, float h, Color couleur, bool gras)
    {
        TextMeshPro t = new GameObject(nom).AddComponent<TextMeshPro>();
        t.transform.SetParent(transform, false);
        t.transform.localPosition = Point(x, y);
        t.rectTransform.sizeDelta = new Vector2(l, h) * Px;
        t.alignment = TextAlignmentOptions.Center;
        t.color = couleur;
        if (gras) { t.fontStyle = FontStyles.Bold; t.textWrappingMode = TextWrappingModes.NoWrap; }
        t.enableAutoSizing = true;
        t.fontSizeMin = 0.5f;
        t.fontSizeMax = 20f;
        t.sortingOrder = 3;
        t.isTextObjectScaleStatic = true;   // pulse sans être recalculé
        return t;
    }

    SpriteRenderer Fleche(Vector2 pointe, Vector2 a, Vector2 b)
    {
        Vector2 milieu = (pointe + a + b) / 3f;
        Rect r = Rect.MinMaxRect(Mathf.Min(pointe.x, a.x), Mathf.Min(a.y, b.y), Mathf.Max(pointe.x, a.x), Mathf.Max(a.y, b.y));
        Sprite s = Triangle(pointe.x < a.x);
        Transform pivot = new GameObject("Flèche").transform;   // agrandi au coup de joystick
        pivot.SetParent(transform, false);
        pivot.localPosition = Point(r.center.x, r.center.y);
        pivot.localScale = new Vector3(r.width * Px, r.height * Px, 1f);
        SpriteRenderer sr = new GameObject("Triangle").AddComponent<SpriteRenderer>();
        sr.transform.SetParent(pivot, false);
        sr.sprite = s;
        sr.sortingOrder = 2;
        return sr;
    }

    // Triangle blanc aux bords adoucis, dessiné dans une petite texture
    static Sprite Triangle(bool versGauche)
    {
        const int n = 64;
        Texture2D t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        Color32[] px = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float avance = (versGauche ? x + 0.5f : n - x - 0.5f) / n;   // 0 à la pointe, 1 à la base
                float bord = avance * 0.5f - Mathf.Abs((y + 0.5f) / n - 0.5f);
                px[y * n + x] = new Color32(255, 255, 255, (byte)(255 * Mathf.Clamp01(bord * n + 0.5f)));
            }
        t.SetPixels32(px);
        t.Apply(false, true);
        return Sprite.Create(t, new Rect(0f, 0f, n, n), new Vector2(0.5f, 0.5f), n);
    }

    void Rangee(Vector2 de, Vector2 vers, int nombre)
    {
        Sprite rond = AttractMode.SpriteRondPartage != null ? AttractMode.SpriteRondPartage : Art.Blanc;
        for (int i = 0; i < nombre; i++)
        {
            Vector2 p = Vector2.Lerp(de, vers, i / (nombre - 1f));
            SpriteRenderer sr = new GameObject("Ampoule").AddComponent<SpriteRenderer>();
            sr.transform.SetParent(transform, false);
            sr.transform.localPosition = Point(p.x, p.y);
            sr.transform.localScale = Art.Echelle(rond, Vector2.one * 11f * Px);
            sr.sprite = rond;
            sr.sortingOrder = 2;
            ampoules.Add(sr);
        }
    }

    static Color Avec(Color c, float alpha) => new Color(c.r, c.g, c.b, alpha);
}
