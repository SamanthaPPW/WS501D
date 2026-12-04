using System;
using System.Collections;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using Anatidae;
using UnityEngine;
using UnityEngine.Networking;

// Classement des pires : les parties terminées endettées (score négatif).
// Elles ne vont PAS dans le classement de la borne (HighscoreManager, qui ne garde que les 10 meilleurs) :
// elles sont gardées dans l'extradata de la borne, clé "pires", sous forme d'un tableau JSON
//   [{"nom":"ABC","score":-420,"date":"2026-12-04T15:30:00Z"}, ...]
// trié du plus endetté au moins endetté, 10 entrées au plus.
// Requêtes via AnatidaeProxyWebRequest (comme le reste du kit sur la borne). Borne absente : le jeu continue,
// simple avertissement dans la console, et rien n'est écrit (on n'écrase jamais un classement qu'on n'a pas pu lire).
public static class ClassementPires
{
    public const string Cle = "pires";
    public const int Taille = 10;

    static string UrlExtradata => "http://localhost:3000/api/extradata/?game=" + HighscoreManager.GameName;
    const string UrlNomValide = "http://localhost:3000/api/nameValid";

    [Serializable] public class Entree { public string nom; public int score; public string date; }
    [Serializable] class Liste { public List<Entree> pires = new List<Entree>(); }
    [Serializable] class Reponse { public List<ExtraDataElement> extradata; public string error; }
    [Serializable] class CorpsNom { public string name; }
    [Serializable] class ReponseNom { public bool valid = true; }

    public static List<Entree> Pires { get; private set; } = new List<Entree>();
    public static bool Charge { get; private set; }     // au moins une lecture réussie
    public static int Version { get; private set; }     // change à chaque mise à jour (pour les panneaux du hub)

    // Lit le classement sur la borne. fini(true) si la lecture a réussi.
    public static IEnumerator Charger(Action<bool> fini = null)
    {
        bool ok = false;
        UnityWebRequest requete = AnatidaeProxyWebRequest.Get(UrlExtradata);
        requete.timeout = 5;
        yield return requete.SendWebRequest();
        if (requete.result == UnityWebRequest.Result.Success && Lire(requete.downloadHandler.text, out List<Entree> lus))
        {
            Pires = lus;
            Charge = true;
            Version++;
            ok = true;
        }
        else Debug.LogWarning("ClassementPires : lecture impossible (" + (requete.error ?? requete.downloadHandler.text) + ")");
        requete.Dispose();
        fini?.Invoke(ok);
    }

    // Fin de partie endettée, nom saisi : relit le classement, y place la partie et le renvoie s'il a changé.
    public static IEnumerator Ajouter(string nom, int score)
    {
        if (score >= 0) yield break;

        // Même filtre de noms que le classement de la borne (qui refuse ces noms pour les meilleurs)
        bool nomAccepte = true;
        yield return VerifierNom(nom, v => nomAccepte = v);
        if (!nomAccepte) { Debug.Log("ClassementPires : nom refusé par le filtre de la borne, partie non classée."); yield break; }

        // Lire l'existant avant d'écrire (une autre partie a pu s'y ajouter depuis le démarrage)
        bool lu = false;
        yield return Charger(v => lu = v);
        if (!lu) yield break;

        Entree nouvelle = new Entree
        {
            nom = nom,
            score = score,
            date = DateTime.UtcNow.ToString("yyyy-MM-ddTHH:mm:ssZ", CultureInfo.InvariantCulture)
        };
        List<Entree> liste = new List<Entree>(Pires) { nouvelle };
        Trier(liste);
        if (liste.Count > Taille) liste.RemoveRange(Taille, liste.Count - Taille);
        if (!liste.Contains(nouvelle)) yield break;   // pas assez endetté pour entrer dans les 10 pires

        string corps = JsonUtility.ToJson(new ExtraDataElement { key = Cle, value = VersJson(liste) });
        UnityWebRequest requete = AnatidaeProxyWebRequest.Post(UrlExtradata, corps, "application/json");
        requete.timeout = 5;
        yield return requete.SendWebRequest();
        // Le proxy répond 200 même quand la borne refuse : on vérifie la réponse de la borne elle-même
        string reponse = requete.downloadHandler != null ? requete.downloadHandler.text : "";
        if (requete.result == UnityWebRequest.Result.Success && Regex.IsMatch(reponse, "\"success\"\\s*:\\s*true"))
        {
            Pires = liste;
            Version++;
        }
        else Debug.LogWarning("ClassementPires : envoi impossible (" + (requete.error ?? reponse) + ")");
        requete.Dispose();
    }

    // Du plus endetté au moins endetté ; à dette égale, le plus ancien reste devant
    static void Trier(List<Entree> liste) =>
        liste.Sort((a, b) => a.score != b.score ? a.score.CompareTo(b.score) : string.CompareOrdinal(a.date, b.date));

    static IEnumerator VerifierNom(string nom, Action<bool> fini)
    {
        UnityWebRequest requete = AnatidaeProxyWebRequest.Post(UrlNomValide, JsonUtility.ToJson(new CorpsNom { name = nom }), "application/json");
        requete.timeout = 5;
        yield return requete.SendWebRequest();
        bool valide = true;   // vérification impossible : on laisse passer (la lecture échouera de toute façon si la borne est absente)
        if (requete.result == UnityWebRequest.Result.Success)
        {
            try { valide = JsonUtility.FromJson<ReponseNom>(requete.downloadHandler.text).valid; }
            catch (Exception) { }
        }
        requete.Dispose();
        fini(valide);
    }

    // Réponse de GET /api/extradata : {"extradata":[{"key":..,"value":..}]}, ou {"extradata":{}} quand rien n'est encore stocké
    static bool Lire(string texte, out List<Entree> liste)
    {
        liste = new List<Entree>();
        if (string.IsNullOrEmpty(texte)) return false;
        if (Regex.IsMatch(texte, "\"extradata\"\\s*:\\s*\\{\\s*\\}")) return true;   // rien de stocké : classement vide
        Reponse r;
        try { r = JsonUtility.FromJson<Reponse>(texte); }
        catch (Exception) { return false; }   // pas du JSON (erreur du proxy)
        if (r == null || !string.IsNullOrEmpty(r.error) || r.extradata == null) return false;

        foreach (ExtraDataElement e in r.extradata)
        {
            if (e.key != Cle || string.IsNullOrEmpty(e.value)) continue;
            try
            {
                Liste l = JsonUtility.FromJson<Liste>("{\"pires\":" + e.value + "}");
                if (l != null && l.pires != null)
                    foreach (Entree x in l.pires)
                        if (x != null && x.score < 0) liste.Add(x);
            }
            catch (Exception) { Debug.LogWarning("ClassementPires : valeur \"pires\" illisible, classement repris à zéro."); }
            break;
        }
        Trier(liste);
        if (liste.Count > Taille) liste.RemoveRange(Taille, liste.Count - Taille);
        return true;
    }

    // Le tableau seul (sans l'objet qui l'entoure, JsonUtility ne sait pas écrire un tableau en racine)
    static string VersJson(List<Entree> liste)
    {
        string json = JsonUtility.ToJson(new Liste { pires = liste });
        int debut = json.IndexOf('[');
        return json.Substring(debut, json.LastIndexOf(']') - debut + 1);
    }
}
