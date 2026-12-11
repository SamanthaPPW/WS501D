using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Textes lisibles à distance sur la borne : au chargement d'un mini-jeu, les petits textes de son interface
// (canvas "HUD ...") sont agrandis autant que leur case le permet, jusqu'à Cible.
// Rien n'est enregistré dans les scènes : elles peuvent être régénérées sans rien perdre.
public static class Lisibilite
{
    const float Cible = 38f;   // en pixels, sur un écran de 1080 de haut

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Demarrage()
    {
        SceneManager.sceneLoaded -= Agrandir;
        SceneManager.sceneLoaded += Agrandir;
    }

    static void Agrandir(Scene scene, LoadSceneMode mode)
    {
        foreach (GameObject racine in scene.GetRootGameObjects())
        {
            if (!racine.name.StartsWith("HUD")) continue;
            foreach (TextMeshProUGUI t in racine.GetComponentsInChildren<TextMeshProUGUI>(true))
            {
                if (t.name == "Effet roue" && t.rectTransform.anchorMin.x > 0.64f)   // à l'étroit au blackjack
                    t.rectTransform.anchorMin = new Vector2(0.64f, 0f);
                if (t.enableAutoSizing || t.fontSize >= Cible) continue;
                t.fontSizeMin = t.fontSize * 0.85f;
                t.fontSizeMax = Cible;
                t.enableAutoSizing = true;
            }
        }
    }
}
