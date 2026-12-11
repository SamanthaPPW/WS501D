using System;
using System.Collections;
using System.Text;
using UnityEngine;
using UnityEngine.Networking;

// Envoie les parties au site du jeu (classement et statistiques) :
//   DebutPartie() quand une partie commence, FinPartie() quand elle se termine,
//   Nom() quand le joueur a saisi son nom de 3 caractères.
// Si le site est injoignable, le jeu continue normalement (simple avertissement dans la console).
public static class SiteStats
{
    // Valeurs par défaut, remplacées au lancement par celles de config.json (voir SiteConfig.cs et Docs/CONFIG_SITE.md).
    // Adresse du site, telle que la voit la borne.
    public static string SiteUrl = "http://localhost:4000";
    public static bool Actif = true;
    // Clé du jeu : doit être identique à GAME_KEY sur le serveur (laisser vide en local). Barrière simple : elle est lisible dans un build WebGL.
    public static string CleJeu = "";

    [Serializable] class CorpsDebut { public string id; }
    [Serializable] class CorpsFin { public int score; public float duree; public string raison; }
    [Serializable] class CorpsNom { public string nom; }

    [Serializable] class CorpsLive { public string id; public int jetons; public int temps; public int multiplicateur; public int serie; public string machine; public string effet; public int effetTours; public float gomme; }

    class Runner : MonoBehaviour { }
    static Runner runner;

    static string idPartie;
    static float tempsDebut;

    public static void DebutPartie()
    {
        idPartie = Guid.NewGuid().ToString();
        tempsDebut = Time.realtimeSinceStartup;
        Envoyer("/api/parties", JsonUtility.ToJson(new CorpsDebut { id = idPartie }));
        if (Actif) Executer(BoucleLive(idPartie));
    }

    // Diffuse l'état de la partie au site chaque seconde (page "En direct").
    static IEnumerator BoucleLive(string id)
    {
        yield return null;
        while (Actif && id == idPartie)
        {
            var s = GameSession.Instance;
            if (s == null || !s.EnCours) yield break;
            var corps = new CorpsLive
            {
                id = id,
                jetons = s.Jetons,   // peut etre negatif (dette)
                temps = Mathf.Clamp(Mathf.CeilToInt(s.TempsRestant), 0, 600),
                multiplicateur = Mathf.Clamp(s.Multiplicateur, 1, 20),
                serie = Mathf.Max(0, s.Serie),
                machine = UnityEngine.SceneManagement.SceneManager.GetActiveScene().name,
                effet = (s.ToursEffet > 0 ? s.EffetEnAttente : s.EffetTour).ToString(),
                effetTours = Mathf.Clamp(s.ToursEffet, 0, 100),
                gomme = Mathf.Clamp01(s.TailleGomme)
            };
            yield return Poster("/api/live", JsonUtility.ToJson(corps));
            yield return new WaitForSecondsRealtime(1f);
        }
    }

    // Ajoute la clé du jeu au corps JSON (le proxy de la borne ne transmet pas d'en-têtes personnalisés).
    static string AvecCle(string json)
    {
        if (string.IsNullOrEmpty(CleJeu)) return json;
        string cle = CleJeu.Replace("\\", "\\\\").Replace("\"", "\\\"");
        int i = json.IndexOf('{');
        return i < 0 ? json : json.Insert(i + 1, "\"cle\":\"" + cle + "\",");
    }

    public static void FinPartie(int score, bool ruine)
    {
        if (idPartie == null) return;
        string json = JsonUtility.ToJson(new CorpsFin
        {
            score = score,   // peut etre negatif : le site l'accepte
            duree = Time.realtimeSinceStartup - tempsDebut,
            raison = ruine ? "ruine" : "temps"
        });
        Envoyer("/api/parties/" + idPartie + "/fin", json);
        GameConfig.Rafraichir(); // les réglages du site s'appliqueront à la partie suivante
    }

    // Le nom est saisi après la fin de la partie : il se rattache à la dernière partie terminée.
    public static void Nom(string nom)
    {
        if (idPartie == null) return;
        Envoyer("/api/parties/" + idPartie + "/nom", JsonUtility.ToJson(new CorpsNom { nom = nom }));
    }

    // Lance une coroutine qui survit aux changements de scène (utilisé aussi par GameConfig).
    public static void Executer(IEnumerator routine)
    {
        if (!Application.isPlaying) return;
        GetRunner().StartCoroutine(routine);
    }

    static void Envoyer(string route, string json)
    {
        if (!Actif) return;
        Executer(Poster(route, json));
    }

    static IEnumerator Poster(string route, string json)
    {
        yield return SiteConfig.Attendre();   // l'adresse et la clé viennent de config.json
        string url = SiteUrl + route;
        json = AvecCle(json);
        UnityWebRequest requete;
#if UNITY_WEBGL && !UNITY_EDITOR
        // Sur la borne, le jeu passe par le proxy d'Anatidae (évite les blocages CORS vers un autre site).
        requete = Anatidae.AnatidaeProxyWebRequest.Post(url, json, "application/json");
#else
        requete = new UnityWebRequest(url, "POST")
        {
            uploadHandler = new UploadHandlerRaw(Encoding.UTF8.GetBytes(json)) { contentType = "application/json" },
            downloadHandler = new DownloadHandlerBuffer()
        };
#endif
        requete.timeout = 5;
        yield return requete.SendWebRequest();
        if (requete.result != UnityWebRequest.Result.Success) AvertirEchec(url, requete.error);
        requete.Dispose();
    }

    static float dernierAvertissement = -100f;
    static void AvertirEchec(string url, string erreur)
    {
        // Au plus un avertissement toutes les 30 s (la diffusion en direct enverrait sinon un message par seconde)
        if (Time.realtimeSinceStartup - dernierAvertissement < 30f) return;
        dernierAvertissement = Time.realtimeSinceStartup;
        Debug.LogWarning("SiteStats : envoi impossible vers " + url + " (" + erreur + ")");
    }

    static Runner GetRunner()
    {
        if (runner == null)
        {
            var go = new GameObject("SiteStatsRunner") { hideFlags = HideFlags.HideAndDontSave };
            UnityEngine.Object.DontDestroyOnLoad(go);
            runner = go.AddComponent<Runner>();
        }
        return runner;
    }
}
