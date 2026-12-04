using System.Collections;
using System.Collections.Generic;
using System.Text;
using Anatidae;
using TMPro;
using UnityEngine;

// Panneau de classement du hub (scène Casino), posé sur le texte du cube "Meilleurs" ou "Pires" :
//   - Meilleurs : le classement de la borne (HighscoreManager, les 10 meilleurs) ;
//   - Pires     : le classement des pires (ClassementPires, extradata "pires" de la borne).
// Chargé au démarrage de la scène ; se met à jour tout seul quand un nom vient d'être saisi.
public class PanneauClassement : MonoBehaviour
{
    public enum Sorte { Meilleurs, Pires }

    public Sorte sorte;
    public TMP_Text texte;
    [Range(1, 10)] public int lignes = 10;
    public Color couleurScore = new Color(0.10f, 0.35f, 0.10f);
    public string messageVide = "Pas encore de score.";
    public string messageIndisponible = "Classement indisponible\n<size=60%>(borne hors ligne)</size>";

    bool chargement = true, indisponible;
    float prochaineMiseAJour;

    void Start()
    {
        if (texte == null) texte = GetComponent<TMP_Text>();
        StartCoroutine(Charger());
    }

    IEnumerator Charger()
    {
        chargement = true;
        Afficher();
        if (sorte == Sorte.Pires)
        {
            bool ok = false;
            yield return ClassementPires.Charger(v => ok = v);
            indisponible = !ok;
        }
        else
        {
            yield return HighscoreManager.FetchHighscores();
            indisponible = !HighscoreManager.HasFetchedHighscores;
        }
        chargement = false;
        Afficher();
    }

    // Les classements changent après une saisie de nom (SetHighscore / ClassementPires.Ajouter)
    void Update()
    {
        if (Time.unscaledTime < prochaineMiseAJour) return;
        prochaineMiseAJour = Time.unscaledTime + 0.5f;
        Afficher();
    }

    void Afficher()
    {
        if (texte == null) return;
        string contenu;
        bool liste = false;
        if (chargement) contenu = "Chargement...";
        else if (indisponible) contenu = messageIndisponible;
        else
        {
            List<(string nom, int score)> scores = Scores();
            if (scores.Count == 0) contenu = messageVide;
            else
            {
                liste = true;
                string couleur = ColorUtility.ToHtmlStringRGB(couleurScore);
                StringBuilder sb = new StringBuilder();
                for (int i = 0; i < scores.Count && i < lignes; i++)
                {
                    if (i > 0) sb.Append('\n');
                    if (i == 0) sb.Append("<b>");
                    sb.Append(i + 1).Append(". ").Append(scores[i].nom)
                      .Append("<pos=58%><color=#").Append(couleur).Append('>').Append(scores[i].score).Append("</color>");
                    if (i == 0) sb.Append("</b>");
                }
                contenu = sb.ToString();
            }
        }
        if (texte.text == contenu) return;
        texte.text = contenu;
        texte.alignment = liste ? TextAlignmentOptions.Left : TextAlignmentOptions.Center;
    }

    List<(string nom, int score)> Scores()
    {
        List<(string, int)> l = new List<(string, int)>();
        if (sorte == Sorte.Pires)
        {
            foreach (ClassementPires.Entree e in ClassementPires.Pires) l.Add((e.nom, e.score));
        }
        else if (HighscoreManager.Highscores != null)
        {
            foreach (HighscoreManager.HighscoreEntry e in HighscoreManager.Highscores) l.Add((e.name, e.score));
        }
        return l;
    }
}
