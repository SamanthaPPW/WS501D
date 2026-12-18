using System;
using System.Collections.Generic;
using UnityEngine;

// Réglages de la roue de la fortune (scène "Roulette"), lus dans Assets/Resources/Roue/roue.json.
// L'équipe peut modifier ce fichier sans toucher au code (voir Assets/Resources/Roue/LISEZMOI.md).
// Fichier absent ou illisible : les valeurs par défaut ci-dessous sont utilisées (avec un avertissement).
//
// La roue : 46 cases de même taille, dans l'ordre de "ordre" (sens horaire, la 1re case commence en haut) :
// 6 couleurs x 7 cases + 4 cases SPÉCIALES. On mise sur les couleurs seulement (pas sur SPÉCIALE).
// Chance d'une couleur = nombre de ses cases / nombre de cases.
// Gain (ce que rend 1 jeton misé, mise comprise) = rendement / chance, arrondi au dixième inférieur.
// Case SPÉCIALE : les mises du tour sont remboursées, puis un effet BONUS ou MALUS est tiré au hasard
// (listes "bonus" et "malus"). Les effets n'agissent que sur la roue.
[Serializable]
public class ConfigRoue
{
    public enum Effet
    {
        // Bonus
        GainDouble,      // gain x2 au tour suivant
        GommeBloquee,    // pas de gomme au tour suivant
        JetonsOfferts,   // +jetonsBonus jetons tout de suite
        TempsEnPlus,     // +secondesBonus pour miser au tour suivant
        // Malus
        GommeDouble,     // la gomme agit deux fois au tour suivant
        TempsReduit,     // -secondesMalus pour miser au tour suivant
        GainMoitie,      // gain /2 au tour suivant
    }

    public static bool EstBonus(Effet e) => e <= Effet.TempsEnPlus;

    [Serializable]
    public class CouleurRoue
    {
        public string nom = "ROUGE";
        public string couleur = "#C8102E";   // hex, comme sur le site

        [NonSerialized] public Color rgb;
        [NonSerialized] public int cases;
        [NonSerialized] public float chance, gainReel;
    }

    public CouleurRoue[] couleurs =
    {
        new CouleurRoue { nom = "ROUGE", couleur = "#B83A46" },
        new CouleurRoue { nom = "BLEU", couleur = "#3D64BD" },
        new CouleurRoue { nom = "VERT", couleur = "#2F8A57" },
        new CouleurRoue { nom = "JAUNE", couleur = "#DDB84E" },
        new CouleurRoue { nom = "VIOLET", couleur = "#7650A8" },
        new CouleurRoue { nom = "ORANGE", couleur = "#D27A3A" },
    };

    // La case SPÉCIALE (son visuel : Assets/Art/Roue/speciale.png ; sans image, cette couleur et un losange doré)
    public CouleurRoue speciale = new CouleurRoue { nom = "SPÉCIALE", couleur = "#1A1414" };

    // Les 46 cases, sens horaire depuis le haut. Jamais deux cases de la même couleur côte à côte.
    // Couleurs un peu atténuées (moins saturées) : la roue est dessinée sans éclairage.
    public string[] ordre =
    {
        "SPÉCIALE", "ROUGE", "BLEU", "ROUGE", "JAUNE", "VERT", "VIOLET", "JAUNE",
        "VERT", "ORANGE", "ROUGE", "ORANGE", "SPÉCIALE", "VERT", "ORANGE", "VIOLET",
        "JAUNE", "VIOLET", "BLEU", "ORANGE", "VERT", "ROUGE", "BLEU", "SPÉCIALE",
        "VERT", "VIOLET", "JAUNE", "ORANGE", "VIOLET", "JAUNE", "ROUGE", "BLEU",
        "VERT", "BLEU", "ROUGE", "SPÉCIALE", "BLEU", "JAUNE", "BLEU", "VERT",
        "VIOLET", "ORANGE", "VIOLET", "ORANGE", "ROUGE", "JAUNE",
    };

    [Tooltip("Part des mises rendue en moyenne (0.95 = la maison garde 5 %), sans les effets")]
    public float rendement = 0.95f;

    [Header("Case SPÉCIALE : effets tirés au hasard (noms de ConfigRoue.Effet)")]
    [Range(0f, 1f)] public float chanceBonus = 0.5f;   // sinon un malus
    public string[] bonus = { "GainDouble", "GommeBloquee", "JetonsOfferts", "TempsEnPlus" };
    public string[] malus = { "GommeDouble", "TempsReduit", "GainMoitie" };
    public int jetonsBonus = 10;              // JetonsOfferts
    public float secondesBonus = 3f;          // TempsEnPlus
    public float secondesMalus = 3f;          // TempsReduit (jamais moins de 3 s pour miser)

    [Header("Mises")]
    public float secondesMise = 7f;           // temps pour miser à chaque tour
    public int[] valeursJeton = { 1, 5, 10, 25 };   // Haut / Bas : valeur d'un appui (cran partagé avec les autres jeux)
    public int miseMaxParTour = 200;          // total misé (toutes cases) par tour, au plus

    [Header("Roue")]
    public float vitesseTour = 140f;          // degrés par seconde quand elle tourne en continu
    public float dureeRalentiMin = 3.5f;      // le ralenti dure entre ces deux valeurs (secondes)
    public float dureeRalentiMax = 5f;
    public float dureeZoom = 0.7f;            // passage de la vue MISE à la vue ROUE (et retour)
    public float dureeResultat = 2.2f;        // résultat affiché avant de revenir à la vue MISE

    [Header("Image de la roue (Assets/Art/Roue/roue.png, cases blanches)")]
    public float decalageImage = 0f;          // degrés : tourne l'image si ses cases ne commencent pas en haut
    [Range(0f, 1f)] public float rayonCasesInterieur = 0.24f;   // en fraction du rayon de l'image : début des cases
    [Range(0f, 1f)] public float rayonCasesExterieur = 0.93f;   // fin des cases (au-delà : le bord de l'image)

    [Header("Gomme")]
    [Range(0f, 1f)] public float chanceGomme = 0.65f;   // par tour avec une mise (plus la colère, le niveau du site)

    // ---------- Calculé au chargement ----------

    [NonSerialized] public int[] cases;       // pour chaque case : index de couleur, ou couleurs.Length (SPÉCIALE)
    [NonSerialized] public Effet[] effetsBonus, effetsMalus;
    public int NbCases => cases.Length;
    public int Speciale => couleurs.Length;   // index de la SPÉCIALE dans les cases (pas un pari : on ne mise pas dessus)
    public CouleurRoue Pari(int i) => i < couleurs.Length ? couleurs[i] : speciale;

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
            if (!c.Preparer())
            {
                c = new ConfigRoue();
                c.Preparer();
            }
            return active = c;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Oublier() => active = null;

    bool Preparer()
    {
        if (speciale == null) speciale = new CouleurRoue { nom = "SPÉCIALE", couleur = "#1A1414" };
        foreach (CouleurRoue k in couleurs) Lire(k);
        Lire(speciale);

        // L'ordre des cases (noms → index)
        if (ordre == null || ordre.Length < couleurs.Length + 1) { Debug.LogWarning("ConfigRoue : « ordre » trop court."); return false; }
        cases = new int[ordre.Length];
        for (int i = 0; i < ordre.Length; i++)
        {
            int idx = Index(ordre[i]);
            if (idx < 0) { Debug.LogWarning($"ConfigRoue : case {i + 1} « {ordre[i]} » inconnue, ordre par défaut."); return false; }
            cases[i] = idx;
            if (idx == Speciale) speciale.cases++;
            else couleurs[idx].cases++;
        }
        for (int i = 0; i < cases.Length; i++)
            if (cases[i] == cases[(i + 1) % cases.Length] && cases[i] != Speciale)
                Debug.LogWarning($"ConfigRoue : cases {i + 1} et {(i + 1) % cases.Length + 1} de la même couleur ({ordre[i]}).");

        // Chances et gains (inversement proportionnels au nombre de cases)
        for (int i = 0; i <= couleurs.Length; i++)
        {
            CouleurRoue k = Pari(i);
            k.chance = k.cases / (float)cases.Length;
            k.gainReel = k.cases == 0 ? 0f : Mathf.Max(1.1f, Mathf.Floor(rendement / k.chance * 10f + 0.001f) / 10f);
            if (k.cases == 0) Debug.LogWarning($"ConfigRoue : « {k.nom} » n'a aucune case sur la roue.");
        }

        effetsBonus = Effets(bonus, true);
        effetsMalus = Effets(malus, false);
        if (valeursJeton == null || valeursJeton.Length == 0) valeursJeton = new[] { 5 };
        dureeRalentiMax = Mathf.Max(dureeRalentiMin, dureeRalentiMax);
        return true;
    }

    static void Lire(CouleurRoue k)
    {
        if (!ColorUtility.TryParseHtmlString(k.couleur, out k.rgb)) k.rgb = Color.gray;
        k.cases = 0;
    }

    int Index(string nom)
    {
        if (string.Equals(nom, speciale.nom, StringComparison.OrdinalIgnoreCase) || string.Equals(nom, "SPECIALE", StringComparison.OrdinalIgnoreCase))
            return Speciale;
        for (int i = 0; i < couleurs.Length; i++)
            if (string.Equals(nom, couleurs[i].nom, StringComparison.OrdinalIgnoreCase)) return i;
        return -1;
    }

    static Effet[] Effets(string[] noms, bool bonus)
    {
        List<Effet> l = new List<Effet>();
        if (noms != null)
            foreach (string n in noms)
            {
                if (!Enum.TryParse(n, true, out Effet e)) { Debug.LogWarning("ConfigRoue : effet inconnu « " + n + " »"); continue; }
                if (EstBonus(e) != bonus) Debug.LogWarning($"ConfigRoue : « {n} » est rangé dans les {(bonus ? "bonus" : "malus")}.");
                l.Add(e);
            }
        return l.ToArray();
    }

    // Tire l'effet d'une case SPÉCIALE (bonus ou malus)
    public Effet Tirer()
    {
        bool b = effetsMalus.Length == 0 || (effetsBonus.Length > 0 && UnityEngine.Random.value < chanceBonus);
        Effet[] l = b ? effetsBonus : effetsMalus;
        return l.Length > 0 ? l[UnityEngine.Random.Range(0, l.Length)] : Effet.JetonsOfferts;
    }

    // ---------- Textes ----------

    public static string NomEffet(Effet e)
    {
        switch (e)
        {
            case Effet.GainDouble: return "GAIN x2";
            case Effet.GommeBloquee: return "GOMME BLOQUÉE";
            case Effet.JetonsOfferts: return "JETONS OFFERTS";
            case Effet.TempsEnPlus: return "+ DE TEMPS";
            case Effet.GommeDouble: return "GOMME x2";
            case Effet.TempsReduit: return "- DE TEMPS";
            case Effet.GainMoitie: return "GAIN ÷2";
            default: return "";
        }
    }

    public string DetailEffet(Effet e)
    {
        switch (e)
        {
            case Effet.GainDouble: return "tes gains x2 au tour suivant";
            case Effet.GommeBloquee: return "pas de gomme au tour suivant";
            case Effet.JetonsOfferts: return $"+{jetonsBonus} jetons offerts";
            case Effet.TempsEnPlus: return $"+{secondesBonus:0} s pour miser au tour suivant";
            case Effet.GommeDouble: return "la gomme agit deux fois au tour suivant";
            case Effet.TempsReduit: return $"-{secondesMalus:0} s pour miser au tour suivant";
            case Effet.GainMoitie: return "tes gains ÷2 au tour suivant";
            default: return "";
        }
    }

    // "x5,4" (virgule à la française ; pas de culture fr-FR, absente du build WebGL)
    public static string TexteGain(float g) => "x" + g.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture).Replace('.', ',');
}
