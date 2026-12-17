using TMPro;
using UnityEngine;
using UnityEngine.UI;

// Schéma des 6 boutons de la borne, disposés comme en vrai (2 rangées de 3, tous de la même couleur).
// Chaque case affiche l'action du bouton à cet endroit ; les boutons inutiles à ce moment restent éteints.
// Ordre des cases : B1 B2 B3 = rangée du BAS de la borne (de gauche à droite), B4 B5 B6 = rangée du haut.
public class PanneauBoutons : MonoBehaviour
{
    public Image[] fonds = new Image[6];
    public TMP_Text[] textes = new TMP_Text[6];
    public Color allume = new Color(0.95f, 0.80f, 0.30f);
    public Color eteint = new Color(1f, 1f, 1f, 0.10f);
    public Color texteAllume = new Color(0.16f, 0.04f, 0.06f);

    void Awake() => Afficher();

    // Afficher("STOP", null, "PICHENETTE") : B1 = STOP, B2 éteint, B3 = PICHENETTE
    public void Afficher(string b1 = null, string b2 = null, string b3 = null, string b4 = null, string b5 = null, string b6 = null)
    {
        string[] actions = { b1, b2, b3, b4, b5, b6 };
        for (int i = 0; i < 6; i++)
        {
            bool allumee = !string.IsNullOrEmpty(actions[i]);
            if (i < fonds.Length && fonds[i] != null) fonds[i].color = allumee ? allume : eteint;
            if (i < textes.Length && textes[i] != null)
            {
                textes[i].text = allumee ? actions[i] : "";
                textes[i].color = texteAllume;
            }
        }
    }
}
