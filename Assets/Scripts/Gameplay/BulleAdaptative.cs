using TMPro;
using UnityEngine;

// Bulle de dialogue qui s'adapte à son texte (posée sur le TextMeshPro de la bulle de la gomme) :
//   - retour à la ligne entre les mots, largeur maximale réglable ;
//   - 2 lignes maximum : si le texte est trop long, la police rétrécit un peu ;
//   - le fond (et la queue) prennent la taille du texte ; la bulle grandit vers le haut ;
//   - elle est décalée horizontalement si elle sortait de l'écran ;
//   - fond caché quand elle se tait (ou quand la gomme est absente).
[RequireComponent(typeof(TextMeshPro))]
public class BulleAdaptative : MonoBehaviour
{
    public Transform fond;              // cube crème derrière le texte
    public Transform queue;             // petite pointe vers la gomme
    public float largeurMax = 2f;       // en unités monde
    public float taillePolice = 2.2f;
    public int lignesMax = 2;
    public float marge = 0.14f;
    [Range(0f, 0.1f)] public float bordEcran = 0.01f;   // marge minimale avec le bord de l'écran (en fraction)

    TextMeshPro t;
    string vu;
    Vector3 positionBase;

    void Awake()
    {
        t = GetComponent<TextMeshPro>();
        t.enableAutoSizing = false;
        t.textWrappingMode = TextWrappingModes.Normal;   // coupe entre les mots
        t.overflowMode = TextOverflowModes.Overflow;
        t.alignment = TextAlignmentOptions.Center;
        t.rectTransform.pivot = new Vector2(0.5f, 0f);    // bas de la bulle fixe : elle grandit vers le haut
    }

    void Start() => positionBase = transform.position;   // après AncrageEcran (Awake)

    void LateUpdate()
    {
        GameSession s = GameSession.Instance;
        bool visible = !string.IsNullOrEmpty(t.text) && (s == null || s.TailleGomme > 0f);
        if (fond != null && fond.gameObject.activeSelf != visible) fond.gameObject.SetActive(visible);
        if (queue != null && queue.gameObject.activeSelf != visible) queue.gameObject.SetActive(visible);
        if (!visible) { vu = null; return; }
        if (t.text == vu) return;
        vu = t.text;
        Ajuster();
    }

    void Ajuster()
    {
        float taille = taillePolice;
        Vector2 pref = Vector2.zero;
        for (int i = 0; i < 8; i++)
        {
            t.fontSize = taille;
            pref = t.GetPreferredValues(t.text, largeurMax, 0f);
            float ligne = t.GetPreferredValues("Ag", largeurMax, 0f).y;
            if (pref.y <= ligne * lignesMax * 1.1f) break;
            taille *= 0.88f;
        }
        float w = Mathf.Min(pref.x, largeurMax), h = pref.y;
        t.rectTransform.sizeDelta = new Vector2(w, h);

        if (fond != null)
        {
            fond.localPosition = new Vector3(0f, h * 0.5f, 0.06f);
            fond.localScale = new Vector3(w + 2f * marge, h + 2f * marge, 0.02f);
        }
        if (queue != null) queue.localPosition = new Vector3(0f, -marge, 0.06f);

        // Ne jamais sortir de l'écran : on décale horizontalement si besoin
        transform.position = positionBase;
        Camera cam = Camera.main;
        if (cam == null) return;
        float demi = w * 0.5f + marge;
        Vector3 g = cam.WorldToViewportPoint(positionBase - Vector3.right * demi);
        Vector3 d = cam.WorldToViewportPoint(positionBase + Vector3.right * demi);
        float dx = 0f;
        if (d.x > 1f - bordEcran) dx = (1f - bordEcran) - d.x;
        else if (g.x < bordEcran) dx = bordEcran - g.x;
        if (dx != 0f)
        {
            float largeurVue = (d.x - g.x) / (2f * demi);   // fraction d'écran par unité monde
            transform.position = positionBase + Vector3.right * (dx / Mathf.Max(0.0001f, largeurVue));
        }
    }
}
