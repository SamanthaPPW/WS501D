using System.Collections;
using System.Text;
using Anatidae;
using TMPro;
using UnityEngine;

// Panneau de classement du hub (scène Casino), posé sur le texte du cube "Meilleurs" : le classement de la borne
// (HighscoreManager, les 10 meilleurs). C'est le seul classement du jeu.
// Chargé au démarrage de la scène ; se met à jour tout seul quand un nom vient d'être saisi.
// Avec l'image de façade, le classement s'affiche dans le panneau jaune du sélecteur (FacadeHub) : ce cube est caché.
public class PanneauClassement : MonoBehaviour
{
    public TMP_Text texte;
    [Range(1, 10)] public int lignes = 10;
    public Color couleurScore = new Color(0.10f, 0.35f, 0.10f);
    public string messageVide = "Pas encore de score.";
    public string messageIndisponible = "Classement indisponible\n<size=60%>(borne hors ligne)</size>";

    // État du chargement, partagé avec le sélecteur de la façade
    public static bool Chargement { get; private set; } = true;
    public static bool Indisponible { get; private set; }
    static int sceneDemandee = -1;

    float prochaineMiseAJour;

    // Lance la lecture du classement une seule fois par chargement de scène (plusieurs lecteurs : le cube, la façade)
    public static void Charger(MonoBehaviour hote)
    {
        int scene = hote.gameObject.scene.handle;
        if (sceneDemandee == scene) return;
        sceneDemandee = scene;
        hote.StartCoroutine(RoutineCharger());
    }

    static IEnumerator RoutineCharger()
    {
        Chargement = true;
        if (HighscoreManager.HasFetchedHighscores) yield return HighscoreManager.FetchHighscores();   // relecture
        else
        {
            // 1re lecture : le HighscoreManager de la scène la fait déjà (Start) ; on l'attend au lieu d'en lancer une 2e
            float limite = Time.realtimeSinceStartup + 6f;
            while (!HighscoreManager.HasFetchedHighscores && Time.realtimeSinceStartup < limite) yield return null;
        }
        Indisponible = !HighscoreManager.HasFetchedHighscores;
        Chargement = false;
    }

    void Start()
    {
        if (texte == null) texte = GetComponent<TMP_Text>();
        Charger(this);
        Afficher();
    }

    // Le classement change après une saisie de nom (SetHighscore relit la borne)
    void Update()
    {
        if (Time.unscaledTime < prochaineMiseAJour) return;
        prochaineMiseAJour = Time.unscaledTime + 0.5f;
        Afficher();
    }

    void Afficher()
    {
        if (texte == null) return;
        string contenu = Texte(lignes, ColorUtility.ToHtmlStringRGB(couleurScore), messageVide, messageIndisponible, out bool liste);
        if (texte.text == contenu) return;
        texte.text = contenu;
        texte.alignment = liste ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
    }

    // Le classement en texte riche : "1. ABC   420" par ligne, ou un message (chargement, vide, borne hors ligne)
    public static string Texte(int lignes, string couleurScore, string vide, string indisponible, out bool liste, string tabulation = "58%")
    {
        liste = false;
        if (Chargement && !HighscoreManager.HasFetchedHighscores) return "Chargement...";
        if (Indisponible && !HighscoreManager.HasFetchedHighscores) return indisponible;
        var scores = HighscoreManager.Highscores;
        if (scores == null || scores.Count == 0) return vide;
        liste = true;
        StringBuilder sb = new StringBuilder();
        for (int i = 0; i < scores.Count && i < lignes; i++)
        {
            if (i > 0) sb.Append('\n');
            if (i == 0) sb.Append("<b>");
            sb.Append(i + 1).Append(". ").Append(scores[i].name)
              .Append("<pos=").Append(tabulation).Append("><color=#").Append(couleurScore).Append('>').Append(scores[i].score).Append("</color>");
            if (i == 0) sb.Append("</b>");
        }
        return sb.ToString();
    }
}
