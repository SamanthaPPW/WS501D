using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;

// Allège l'affichage du hub, de la machine à sous et de la roue pour la borne (le blackjack l'est déjà dans sa scène).
// Posé au chargement : rien n'est enregistré dans les scènes.
//   - Pas d'ombres : elles redessinaient toute la scène plusieurs fois par image, pour un effet presque invisible.
//   - Machine à sous et roue : une seule lumière, en une passe. Le spot redessinait chaque objet une 2e fois : il devient
//     directionnel (comme la lumière du blackjack), et le faible "soleil" de ces scènes devient un peu d'ambiance.
//   - Caméra sans HDR ni anticrénelage (une copie plein écran de moins).
//   - Interface : le gros résultat et le flash, animés, sont isolés du reste (sinon toute l'interface est refaite).
public static class Allegement
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Demarrage()
    {
        SceneManager.sceneLoaded -= Alleger;
        SceneManager.sceneLoaded += Alleger;
    }

    static void Alleger(Scene scene, LoadSceneMode mode)
    {
        bool jeu = scene.name == "Slot" || scene.name == "Roulette";
        if (!jeu && scene.name != "Casino") return;

        foreach (GameObject racine in scene.GetRootGameObjects())
        {
            foreach (Light l in racine.GetComponentsInChildren<Light>())
            {
                l.shadows = LightShadows.None;
                if (!jeu) continue;
                if (l.type == LightType.Spot)
                {
                    // Même direction, même couleur, même force au centre, mais en une seule passe
                    float d = -l.transform.position.z / l.transform.forward.z;   // distance jusqu'à la machine (z = 0)
                    float part = d / l.range;
                    l.intensity /= 1f + 25f * part * part;
                    l.type = LightType.Directional;
                    continue;
                }
                RenderSettings.ambientLight += l.color * l.intensity * 0.35f;
                l.enabled = false;
            }
            // Ni souris ni bouton d'interface sur la borne : inutile de les chercher à chaque image
            foreach (EventSystem e in racine.GetComponentsInChildren<EventSystem>()) e.enabled = false;
            foreach (Camera c in racine.GetComponentsInChildren<Camera>())
            {
                c.allowHDR = false;
                c.allowMSAA = false;
            }
            if (!jeu || !racine.name.StartsWith("HUD")) continue;
            Isoler(racine.transform.Find("Résultat"));
            Transform flash = racine.transform.Find("Flash");
            Isoler(flash);
            if (flash != null) flash.GetComponent<CanvasRenderer>().cullTransparentMesh = true;   // invisible : pas dessiné
        }
    }

    static void Isoler(Transform t)
    {
        if (t == null) return;
        t.gameObject.AddComponent<Canvas>();
    }
}
