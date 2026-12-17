using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// HUD commun « façon blackjack » pour les mini-jeux (utilisé par la roue ; même rendu que la machine à sous) :
//   - barre du haut : chrono, solde (rouge si dette), multiplicateur ;
//   - sous-barre : jauge de chauffe + explication, effet de la roue en cours ;
//   - panneau à gauche (rempli par le mini-jeu), bandeau de consignes en bas (le "info" du mini-jeu) ;
//   - résultat : mot géant + étoile qui tourne + chiffre, flash d'écran, tremblement de caméra.
// Construit par les outils Tools > Construire la scène ... ; tous les champs sont optionnels.
public class HUDCasino : MonoBehaviour
{
    public string nomMachine = "Roulette";     // pour la chauffe (les scènes s'appellent comme les machines)
    public int multiplicateurMax = 5;          // affichage du multiplicateur plafonné par la machine

    public Transform cameraJeu;
    public TMP_Text texteChronoPartie, texteSolde, texteMultiplicateur, texteChauffe, texteEffet, panneau;
    public TMP_Text texteObjectif;             // le but du moment, en titre sous la barre du haut
    public PanneauBoutons boutons;             // les 6 boutons de la borne, avec l'action de chacun
    public Image jaugeChauffe, flash;
    public RectTransform blocResultat;
    public Image[] eclatResultat;
    public TMP_Text motResultat, chiffreResultat;
    public float forceTremblement = 0.12f, dureeTremblement = 0.35f;

    public static readonly Color Or = new Color(0.95f, 0.80f, 0.30f), Rouge = new Color(1f, 0.25f, 0.25f),
                                 Orange = new Color(1f, 0.55f, 0.1f), Gris = new Color(0.85f, 0.85f, 0.9f),
                                 Vert = new Color(0.4f, 1f, 0.4f), Creme = new Color(0.95f, 0.91f, 0.85f);

    // Entraînement : mêmes textes que le blackjack
    public static readonly Color Cyan = new Color(0.37f, 0.89f, 1f);
    public const string TexteIllimite = "<size=70%>TEMPS ILLIMITÉ</size>";
    public static string TexteSolde(Partie p) => p.Entrainement ? $"{p.Jetons} jetons <size=60%>(fictifs)</size>" : $"{p.Jetons} jetons";

    Vector3 positionCamera;
    Coroutine routineResultat, routineFlash, routineTremblement;

    void Start()
    {
        Partie.Obtenir();   // l'entraînement s'il est actif, sinon la vraie partie (créée si besoin)
        if (texteSolde != null) GameSession.HudExterne(this, true);   // la barre du haut est dessinée ici
        if (cameraJeu == null && Camera.main != null) cameraJeu = Camera.main.transform;
        if (cameraJeu != null) positionCamera = cameraJeu.position;
        if (flash != null) flash.color = Transparent(flash.color);
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);
    }

    float prochaineMaj;

    void OnDestroy()
    {
        GameSession.HudExterne(this, false);
    }

    void Update()
    {
        Partie s = Partie.Active;
        if (s == null || Time.unscaledTime < prochaineMaj) return;
        prochaineMaj = Time.unscaledTime + 0.1f;   // dix fois par seconde suffisent (borne)
        if (texteChronoPartie != null)
        {
            int sec = s is GameSession g ? Mathf.CeilToInt(g.TempsRestant) : -1;   // -1 : entraînement
            texteChronoPartie.text = sec < 0 ? TexteIllimite : $"{sec / 60}:{sec % 60:00}";
            texteChronoPartie.color = sec < 0 ? Cyan : sec <= 15 ? Rouge : Creme;
        }
        if (texteSolde != null)
        {
            texteSolde.text = TexteSolde(s);
            texteSolde.color = s.Jetons < 0 ? Rouge : Or;
        }
        if (texteMultiplicateur != null)
        {
            int m = Mathf.Min(s.Multiplicateur, multiplicateurMax);
            texteMultiplicateur.text = $"x{m}";
            texteMultiplicateur.color = m > 1 ? Orange : Creme;
        }
        float chaleur = s.Chaleur(nomMachine);
        if (jaugeChauffe != null)
        {
            float k = Mathf.Clamp01(chaleur / Mathf.Max(1f, s.chauffeMax));
            jaugeChauffe.rectTransform.localScale = new Vector3(k, 1f, 1f);
            jaugeChauffe.color = Color.Lerp(new Color(0.4f, 0.85f, 0.4f), new Color(1f, 0.15f, 0.1f), k);
        }
        if (texteChauffe != null)
            texteChauffe.text = chaleur >= 7f ? "<color=#FF3A1A>BRÛLANTE</color>"
                              : chaleur >= 4f ? "<color=#FF8A2A>CHAUDE</color>"
                              : "<color=#8FE08F>FROIDE</color>";
        if (texteEffet != null)
        {
            GameSession.Effet e = s.EffetTour;
            texteEffet.text = e == GameSession.Effet.Aucun ? ""
                : $"<color={(GameSession.EstBonus(e) ? "#66FF66" : "#FF5A5A")}>{GameSession.NomEffet(e)} ({s.ToursEffet} s)</color>";
        }
    }

    // Pastille de bouton bien visible pour le bandeau du bas : fond doré, lettre sombre, puis l'action
    public static string Bouton(string bouton, string action) =>
        $"<mark=#F2CC4EFF><color=#2A0A0E><b> {bouton} </b></color></mark> <b>{action}</b>";

    public void Boutons(string b1 = null, string b2 = null, string b3 = null)
    {
        if (boutons != null) boutons.Afficher(b1, b2, b3);
    }

    public void Objectif(string texte)
    {
        if (texteObjectif != null) texteObjectif.text = texte;
    }

    // ---------- Résultat ----------

    public void AfficherResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        if (blocResultat == null) return;
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = StartCoroutine(RoutineResultat(mot, couleur, chiffre, fort));
    }

    public void MasquerResultat()
    {
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = null;
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);
    }

    IEnumerator RoutineResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        blocResultat.gameObject.SetActive(true);
        if (motResultat != null) { motResultat.text = mot; motResultat.color = couleur; }
        if (chiffreResultat != null)
        {
            chiffreResultat.text = chiffre;
            chiffreResultat.color = couleur;
            Transform fond = chiffreResultat.transform.parent;
            if (fond != null && fond != blocResultat.transform) fond.gameObject.SetActive(!string.IsNullOrEmpty(chiffre));
        }
        if (eclatResultat != null)
            for (int i = 0; i < eclatResultat.Length; i++)
                if (eclatResultat[i] != null) eclatResultat[i].color = i == 0 ? couleur : Color.Lerp(couleur, Color.black, 0.35f);

        float pic = fort ? 1.45f : 1.25f;
        for (float t = 0f; t < 0.22f; t += Time.deltaTime) { blocResultat.localScale = Vector3.one * Mathf.Lerp(0.1f, pic, t / 0.22f); yield return null; }
        for (float t = 0f; t < 0.15f; t += Time.deltaTime) { blocResultat.localScale = Vector3.one * Mathf.Lerp(pic, 1f, t / 0.15f); yield return null; }
        blocResultat.localScale = Vector3.one;
        while (true)
        {
            float a = Time.time * (fort ? 40f : 15f);
            if (eclatResultat != null)
                for (int i = 0; i < eclatResultat.Length; i++)
                    if (eclatResultat[i] != null) eclatResultat[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, a + i * 45f);
            blocResultat.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.time * 6f));
            yield return null;
        }
    }

    // ---------- Flash et tremblement ----------

    public void LancerFlash(Color couleur)
    {
        if (flash == null) return;
        if (routineFlash != null) StopCoroutine(routineFlash);
        routineFlash = StartCoroutine(Flash(couleur));
    }

    IEnumerator Flash(Color couleur)
    {
        float d = 0.7f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            Color c = couleur; c.a = couleur.a * (1f - t / d);
            flash.color = c;
            yield return null;
        }
        flash.color = Transparent(couleur);
        routineFlash = null;
    }

    public void Trembler(float multForce)
    {
        if (cameraJeu == null) return;
        if (routineTremblement != null) StopCoroutine(routineTremblement);
        routineTremblement = StartCoroutine(Tremblement(multForce));
    }

    IEnumerator Tremblement(float multForce)
    {
        float d = dureeTremblement, f = forceTremblement * multForce;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            cameraJeu.position = positionCamera + Random.insideUnitSphere * f * (1f - t / d);
            yield return null;
        }
        cameraJeu.position = positionCamera;
        routineTremblement = null;
    }

    static Color Transparent(Color c) => new Color(c.r, c.g, c.b, 0f);
}
