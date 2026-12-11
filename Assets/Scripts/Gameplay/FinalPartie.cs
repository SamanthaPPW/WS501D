using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Le final : les 30 dernières secondes de la partie (GameSession.EnFinal), dans toutes les scènes, hub compris.
//   - à l'entrée : gros bandeau qui claque (même style que les résultats) et jingle (Son.Urgence), musique baissée ;
//   - ensuite : liseré rouge qui pulse sur les bords, et chrono rouge qui grossit et pulse à chaque seconde ;
//   - les 10 dernières secondes : le chrono pulse plus fort, avec un "tic" par seconde.
// Affichage et son seulement : aucune règle du jeu ne change. Jamais en entraînement (il n'y a pas de GameSession).
// Posé par GameSession sur elle-même : il la suit d'une scène à l'autre et disparaît avec elle.
public class FinalPartie : MonoBehaviour
{
    const string Annonce = "DERNIÈRES 30 SECONDES !";
    const float DureeBandeau = 2f, Surgit = 0.22f, Retombe = 0.15f, Efface = 0.35f;
    const int Tics = 10;   // dernières secondes, avec un tic

    static readonly Color Rouge = new Color(1f, 0.12f, 0.1f), Or = new Color(0.95f, 0.80f, 0.30f);

    GameSession session;
    GameObject racine;
    RectTransform bandeau;
    CanvasGroup groupeBandeau, lisere;
    readonly Image[] eclats = new Image[2];
    float debut;
    int dernierTic;

    void Awake() => session = GetComponent<GameSession>();

    void Update()
    {
        bool final = GameSession.EnFinal && GameSession.Instance == session;
        if (!final)
        {
            if (racine != null) racine.SetActive(false);
            return;
        }
        if (racine == null) Commencer();

        float battement = Battement;
        lisere.alpha = 0.3f + 0.5f * battement;
        if (bandeau != null) AnimerBandeau(Time.unscaledTime - debut);

        int s = Mathf.CeilToInt(session.TempsRestant);
        if (s != dernierTic && s > 0 && s <= Tics) Sons.Jouer(Son.Tic);
        dernierTic = s;
    }

    // ---------- Chrono ----------

    // 1 juste quand une seconde tombe, puis retombe à 0 avant la suivante (0 une fois le temps écoulé)
    static float Battement
    {
        get
        {
            float t = GameSession.Instance.TempsRestant;
            float reste = t - Mathf.Floor(t);
            return reste * reste;
        }
    }

    // Taille du chrono : 1 hors du final
    public static float EchelleChrono
    {
        get
        {
            if (!GameSession.EnFinal) return 1f;
            return GameSession.Instance.TempsRestant <= Tics ? 1.3f + 0.35f * Battement : 1.2f + 0.15f * Battement;
        }
    }

    // À appeler à chaque image par le mini-jeu, sur le texte du chrono de sa barre du haut
    public static void AnimerChrono(TMP_Text texte)
    {
        if (texte == null) return;
        float e = EchelleChrono;
        RectTransform rt = texte.rectTransform;
        if (e == 1f && rt.localScale.x == 1f) return;
        Vector2 pivot = new Vector2(0f, 0.5f);
        if (rt.pivot != pivot)
        {
            // Il grossit depuis son bord gauche (sinon il sort de l'écran)
            Vector2 d = pivot - rt.pivot;
            rt.pivot = pivot;
            rt.anchoredPosition += Vector2.Scale(d, rt.sizeDelta);   // le texte ne bouge pas
        }
        rt.localScale = new Vector3(e, e, 1f);
    }

    // ---------- Bandeau ----------

    void AnimerBandeau(float t)
    {
        float sortie = (t - DureeBandeau) / Efface;
        if (sortie >= 1f)
        {
            Destroy(bandeau.gameObject);
            bandeau = null;
            return;
        }
        float e = t < Surgit ? Mathf.Lerp(0.1f, 1.45f, t / Surgit)
                : t < Surgit + Retombe ? Mathf.Lerp(1.45f, 1f, (t - Surgit) / Retombe)
                : 1f + 0.03f * Mathf.Sin(t * 6f);
        bandeau.localScale = Vector3.one * e;
        groupeBandeau.alpha = 1f - Mathf.Clamp01(sortie);
        for (int i = 0; i < eclats.Length; i++)
            eclats[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, t * 40f + i * 45f);
    }

    // ---------- Construction ----------

    void Commencer()
    {
        Construire();
        debut = Time.unscaledTime;
        Sons.Jouer(Son.Claque);
        Sons.Jouer(Son.Urgence);
        Musique.Baisser(0.25f, Sons.Duree(Son.Urgence));
    }

    void Construire()
    {
        racine = new GameObject("Final (affichage)", typeof(RectTransform));
        racine.transform.SetParent(transform, false);   // persistant avec la partie
        Canvas canvas = racine.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 600;   // au-dessus des mini-jeux, sous les messages (800) et l'attract mode (900)
        CanvasScaler scaler = racine.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 1f;

        // Liseré : deux épaisseurs par bord (des bandes fines : presque gratuites pour la borne)
        RectTransform bords = Ui.Groupe("Liseré", racine.transform, Vector2.zero, Vector2.zero);
        bords.anchorMin = Vector2.zero;
        bords.anchorMax = Vector2.one;
        bords.gameObject.AddComponent<Canvas>();
        lisere = bords.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < 2; i++)
        {
            Color c = Rouge;
            c.a = i == 0 ? 0.4f : 0.9f;
            float e = i == 0 ? 16f : 7f;
            Bord(bords, c, new Vector2(0f, 1f), new Vector2(1f, 1f), new Vector2(0f, e));
            Bord(bords, c, new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(0f, e));
            Bord(bords, c, new Vector2(0f, 0f), new Vector2(0f, 1f), new Vector2(e, 0f));
            Bord(bords, c, new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(e, 0f));
        }

        // Bandeau : mêmes formes que le résultat du blackjack (étoile de deux carrés, bande sombre, gros texte)
        bandeau = Ui.Groupe("Bandeau final", racine.transform, new Vector2(0f, 60f), new Vector2(1500f, 520f));
        bandeau.gameObject.AddComponent<Canvas>();
        groupeBandeau = bandeau.gameObject.AddComponent<CanvasGroup>();
        for (int i = 0; i < eclats.Length; i++)
            eclats[i] = Ui.Forme("Éclat", bandeau, Vector2.zero, new Vector2(430f, 430f),
                                 i == 0 ? Rouge : Color.Lerp(Rouge, Color.black, 0.35f), null, i * 45f);
        Ui.Forme("Bande", bandeau, Vector2.zero, new Vector2(1400f, 200f), new Color(0.03f, 0.02f, 0.02f, 0.85f), null);
        TextMeshProUGUI mot = Ui.Texte("Mot", bandeau, Vector2.zero, new Vector2(1340f, 190f), Annonce, 130f, Or);
        mot.textWrappingMode = TextWrappingModes.NoWrap;
        bandeau.localScale = Vector3.one * 0.1f;
    }

    static void Bord(Transform parent, Color c, Vector2 min, Vector2 max, Vector2 taille)
    {
        RectTransform rt = Ui.Forme("Bord", parent, Vector2.zero, taille, c, null).rectTransform;
        rt.anchorMin = min;
        rt.anchorMax = max;
        rt.pivot = new Vector2(min.x == max.x ? min.x : 0.5f, min.y == max.y ? min.y : 0.5f);
        rt.anchoredPosition = Vector2.zero;
        rt.sizeDelta = taille;
    }
}
