using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Networking;

// Adresse et clé du site, changeables SANS recompiler le jeu : elles sont lues dans config.json, posé à côté
// d'index.html dans le build (il vient de Assets/WebGLTemplates/RageCasino/config.json).
//   { "siteUrl": "http://localhost:4000", "cleJeu": "" }
// Lu une seule fois, au lancement, avant le premier appel au site (SiteStats et GameConfig attendent la lecture).
// Fichier absent, illisible ou champ manquant : les valeurs par défaut de SiteStats sont gardées.
// Mode d'emploi pour l'équipe : Docs/CONFIG_SITE.md
public static class SiteConfig
{
    public const string Fichier = "config.json";
    public const string CheminEditeur = "Assets/WebGLTemplates/RageCasino/" + Fichier;

    [Serializable] class Donnees { public string siteUrl = ""; public string cleJeu = ""; }

    static bool pret;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Demarrage()
    {
        pret = false;
#if UNITY_EDITOR
        // Dans l'éditeur : le fichier du projet
        if (System.IO.File.Exists(CheminEditeur)) Appliquer(System.IO.File.ReadAllText(CheminEditeur));
        pret = true;
#elif UNITY_WEBGL
        SiteStats.Executer(Lire());
#else
        pret = true;
#endif
    }

    // À attendre avant tout appel au site
    public static IEnumerator Attendre()
    {
        while (!pret) yield return null;
    }

    static IEnumerator Lire()
    {
        // "?t=" : jamais une ancienne version gardée en mémoire par le navigateur
        string url = "";
        try { url = new Uri(new Uri(Application.absoluteURL), Fichier + "?t=" + DateTime.UtcNow.Ticks).AbsoluteUri; }
        catch (Exception) { }
        if (url != "")
        {
            using (UnityWebRequest r = UnityWebRequest.Get(url))
            {
                r.timeout = 3;
                yield return r.SendWebRequest();
                if (r.result == UnityWebRequest.Result.Success) Appliquer(r.downloadHandler.text);
                else Debug.LogWarning("SiteConfig : " + Fichier + " introuvable (" + r.error + "), site par défaut : " + SiteStats.SiteUrl);
            }
        }
        pret = true;
    }

    public static bool Appliquer(string json)
    {
        Donnees d;
        try { d = JsonUtility.FromJson<Donnees>((json ?? "").Trim().TrimStart('﻿')); }
        catch (Exception) { d = null; }
        if (d == null)
        {
            Debug.LogWarning("SiteConfig : " + Fichier + " illisible (virgule ou guillemet oublié ?), site par défaut : " + SiteStats.SiteUrl);
            return false;
        }
        string adresse = (d.siteUrl ?? "").Trim().TrimEnd('/');
        if (adresse != "")
        {
            if (Uri.TryCreate(adresse, UriKind.Absolute, out Uri u) && (u.Scheme == "http" || u.Scheme == "https")) SiteStats.SiteUrl = adresse;
            else Debug.LogWarning("SiteConfig : siteUrl doit commencer par http:// ou https://, site par défaut : " + SiteStats.SiteUrl);
        }
        if (!string.IsNullOrWhiteSpace(d.cleJeu)) SiteStats.CleJeu = d.cleJeu.Trim();
        Debug.Log("SiteConfig : site = " + SiteStats.SiteUrl + (SiteStats.CleJeu == "" ? ", sans clé" : ", avec clé"));   // jamais la clé elle-même
        return true;
    }
}
