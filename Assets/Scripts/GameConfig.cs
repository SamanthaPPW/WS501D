using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// Réglages du jeu modifiables à distance depuis le site (page admin).
// Lus au lancement du jeu et après chaque partie : un changement s'applique donc à la partie suivante.
// Si le site est injoignable, le jeu garde ses valeurs d'origine (celles de l'Inspector).
public static class GameConfig
{
    [Serializable]
    class Donnees
    {
        public int revision = -1;
        public int dureePartie = 180;
        public int jetonsDepart = 100;
        public int multiplicateurMax = 5;
        public string niveau = "normal";
        public string couleurGomme = "";
        public string couleurAccent = "";
    }

    static Donnees d = new Donnees();
    static bool charge;

    public static bool Charge => charge;
    public static int Revision => d.revision;

    // Niveau : facile / normal / difficile = alerte de la gomme plus longue ou plus courte, attaques moins ou plus fréquentes
    public static float FacteurAlerte => !charge ? 1f : d.niveau == "facile" ? 1.4f : d.niveau == "difficile" ? 0.75f : 1f;
    public static float BonusChance => !charge ? 0f : d.niveau == "facile" ? -0.10f : d.niveau == "difficile" ? 0.10f : 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Demarrage()
    {
        Rafraichir();
    }

    public static void Rafraichir()
    {
        if (!Application.isPlaying) return;
        SiteStats.Executer(Charger());
    }

    static IEnumerator Charger()
    {
        yield return SiteConfig.Attendre();   // l'adresse vient de config.json
        string url = SiteStats.SiteUrl + "/api/config";
        UnityWebRequest requete;
#if UNITY_WEBGL && !UNITY_EDITOR
        requete = Anatidae.AnatidaeProxyWebRequest.Get(url);
#else
        requete = UnityWebRequest.Get(url);
#endif
        requete.timeout = 5;
        yield return requete.SendWebRequest();
        if (requete.result == UnityWebRequest.Result.Success)
        {
            if (!Analyser(requete.downloadHandler.text))
                Debug.LogWarning("GameConfig : réponse du site illisible, valeurs d'origine conservées.");
        }
        else
        {
            Debug.LogWarning("GameConfig : réglages indisponibles (" + requete.error + "), valeurs d'origine conservées.");
        }
        requete.Dispose();
    }

    // Lit le JSON du site. Les valeurs hors limites sont ramenées dans les bornes que le jeu accepte.
    public static bool Analyser(string json)
    {
        try
        {
            var nouveau = new Donnees();
            JsonUtility.FromJsonOverwrite(json, nouveau);
            if (nouveau.revision < 0) return false;
            nouveau.dureePartie = Mathf.Clamp(nouveau.dureePartie, 120, 300);
            nouveau.jetonsDepart = Mathf.Clamp(nouveau.jetonsDepart, 10, 1000);
            nouveau.multiplicateurMax = Mathf.Clamp(nouveau.multiplicateurMax, 1, 10);
            d = nouveau;
            charge = true;
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    // Appelé au début d'une partie (GameSession.Awake), avant d'utiliser ces valeurs.
    public static void Appliquer(GameSession session)
    {
        if (!charge) return;
        session.dureePartie = d.dureePartie;
        session.jetonsDepart = d.jetonsDepart;
        session.multiplicateurMax = d.multiplicateurMax;
    }

    public static Color CouleurGomme(Color defaut) => Couleur(d.couleurGomme, defaut);
    public static Color CouleurAccent(Color defaut) => Couleur(d.couleurAccent, defaut);

    static Color Couleur(string hex, Color defaut)
    {
        if (!charge || string.IsNullOrEmpty(hex)) return defaut;
        return ColorUtility.TryParseHtmlString(hex, out Color c) ? c : defaut;
    }
}
