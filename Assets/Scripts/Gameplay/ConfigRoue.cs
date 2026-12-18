using System;
using UnityEngine;

// Réglages de la roue de la fortune (scène "Roulette"), lus dans Assets/Resources/Roue/roue.json.
// L'équipe peut modifier ce fichier sans toucher au code : couleurs, tailles des secteurs, bonus, durées.
// Fichier absent ou illisible : les valeurs par défaut ci-dessous sont utilisées (avec un avertissement).
//
// Chances et gains :
//   - chance qu'une couleur sorte = sa taille / total des tailles (la roue s'arrête sur un point tiré au hasard
//     sur les 360°, donc proportionnel à la taille) ;
//   - gain (ce que rend 1 jeton misé, mise comprise) = rendement / chance, arrondi au dixième inférieur :
//     inversement proportionnel à la taille, les petites couleurs rapportent plus. "gain" > 0 dans une couleur
//     force sa valeur à la main.
// Bonus : celui de la couleur où la roue s'arrête, n'agit QUE sur la roue (rien sur les autres jeux).
[Serializable]
public class ConfigRoue
{
    public enum Bonus { Aucun, GainDouble, GainTriple, MiseRemboursee, GommeBloquee, JetonsBonus, TempsBonus }

    [Serializable]
    public class CouleurRoue
    {
        public string nom = "ROUGE";
        public string couleur = "#C8102E";   // hex, comme sur le site
        public float taille = 30f;           // taille relative du secteur (le total est ramené à 360°)
        public float gain = 0f;              // 0 = calculé (rendement / chance) ; sinon valeur forcée
        public string bonus = "Aucun";       // un nom de ConfigRoue.Bonus

        [NonSerialized] public Color rgb;
        [NonSerialized] public Bonus sorteBonus;
        [NonSerialized] public float chance, gainReel;
    }

    public CouleurRoue[] couleurs =
    {
        new CouleurRoue { nom = "ROUGE",  couleur = "#C8102E", taille = 30f, bonus = "TempsBonus" },
        new CouleurRoue { nom = "BLEU",   couleur = "#1F5BD6", taille = 22f, bonus = "GommeBloquee" },
        new CouleurRoue { nom = "VERT",   couleur = "#159447", taille = 18f, bonus = "JetonsBonus" },
        new CouleurRoue { nom = "JAUNE",  couleur = "#F2C230", taille = 14f, bonus = "MiseRemboursee" },
        new CouleurRoue { nom = "VIOLET", couleur = "#7B2FBF", taille = 10f, bonus = "GainDouble" },
        new CouleurRoue { nom = "OR",     couleur = "#FFD86B", taille = 6f,  bonus = "GainTriple" },
    };

    [Tooltip("Part des mises rendue en moyenne (0.95 = la maison garde 5 %), sans les bonus")]
    public float rendement = 0.95f;

    [Header("Mises")]
    public float secondesMise = 7f;           // temps pour miser à chaque tour
    public int[] valeursJeton = { 1, 5, 10, 25 };   // Haut / Bas : valeur d'un appui (cran partagé avec les autres jeux)
    public int miseMaxParTour = 200;          // total misé (toutes couleurs) par tour, au plus

    [Header("Roue")]
    public float vitesseTour = 140f;          // degrés par seconde quand elle tourne en continu
    public float dureeRalentiMin = 3.5f;      // le ralenti dure entre ces deux valeurs (secondes)
    public float dureeRalentiMax = 5f;
    public float dureeZoom = 0.7f;            // passage de la vue MISE à la vue ROUE (et retour)
    public float dureeResultat = 2.2f;        // résultat affiché avant de revenir à la vue MISE

    [Header("Gomme")]
    [Range(0f, 1f)] public float chanceGomme = 0.65f;   // par tour avec une mise (plus la colère, le niveau du site)

    [Header("Bonus")]
    public int jetonsBonus = 10;              // JetonsBonus : jetons offerts (si tu avais misé)
    public float secondesBonus = 3f;          // TempsBonus : secondes de mise en plus au tour suivant

    // ---------- Chargement ----------

    const string Chemin = "Roue/roue";
    static ConfigRoue active;

    public static ConfigRoue Active
    {
        get
        {
            if (active != null) return active;
            ConfigRoue c = null;
            TextAsset t = Resources.Load<TextAsset>(Chemin);
            if (t != null)
            {
                try { c = JsonUtility.FromJson<ConfigRoue>(t.text); }
                catch (Exception e) { Debug.LogWarning("ConfigRoue : roue.json illisible (" + e.Message + "), valeurs par défaut."); }
            }
            else Debug.LogWarning("ConfigRoue : Resources/Roue/roue.json absent, valeurs par défaut.");
            if (c == null || c.couleurs == null || c.couleurs.Length < 2) c = new ConfigRoue();
            c.Preparer();
            return active = c;
        }
    }

    void Preparer()
    {
        float total = 0f;
        foreach (CouleurRoue k in couleurs) total += Mathf.Max(0.1f, k.taille);
        foreach (CouleurRoue k in couleurs)
        {
            if (!ColorUtility.TryParseHtmlString(k.couleur, out k.rgb)) k.rgb = Color.gray;
            if (!Enum.TryParse(k.bonus, true, out k.sorteBonus)) { Debug.LogWarning("ConfigRoue : bonus inconnu « " + k.bonus + " »"); k.sorteBonus = Bonus.Aucun; }
            k.chance = Mathf.Max(0.1f, k.taille) / total;
            k.gainReel = k.gain > 0f ? k.gain : Mathf.Max(1.1f, Mathf.Floor(rendement / k.chance * 10f) / 10f);
        }
        if (valeursJeton == null || valeursJeton.Length == 0) valeursJeton = new[] { 5 };
        dureeRalentiMax = Mathf.Max(dureeRalentiMin, dureeRalentiMax);
    }

    // ---------- Textes ----------

    public static string NomBonus(Bonus b)
    {
        switch (b)
        {
            case Bonus.GainDouble: return "GAIN x2";
            case Bonus.GainTriple: return "GAIN x3";
            case Bonus.MiseRemboursee: return "MISES REMBOURSÉES";
            case Bonus.GommeBloquee: return "GOMME BLOQUÉE";
            case Bonus.JetonsBonus: return "JETONS OFFERTS";
            case Bonus.TempsBonus: return "+ DE TEMPS";
            default: return "";
        }
    }

    public string DetailBonus(Bonus b)
    {
        switch (b)
        {
            case Bonus.GainDouble: return "ton gain sur cette couleur x2";
            case Bonus.GainTriple: return "ton gain sur cette couleur x3";
            case Bonus.MiseRemboursee: return "tes mises perdues sont rendues";
            case Bonus.GommeBloquee: return "pas de gomme au tour suivant";
            case Bonus.JetonsBonus: return $"+{jetonsBonus} jetons si tu as misé";
            case Bonus.TempsBonus: return $"+{secondesBonus:0} s pour miser au tour suivant";
            default: return "";
        }
    }

    // "x3,1" (virgule à la française ; pas de culture fr-FR, absente du build WebGL)
    public static string TexteGain(float g) => "x" + g.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
}
