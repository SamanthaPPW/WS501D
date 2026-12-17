using UnityEngine;
using UnityEngine.SceneManagement;

// Décors de la créa (Assets/Art/Decors) posés par-dessus les cubes, au chargement de chaque scène.
// Rien n'est enregistré dans les scènes : on peut les régénérer sans perdre un seul visuel.
// Les cubes sont retrouvés par le NOM que leur donnent les générateurs (Assets/Editor/Build*.cs) : si un nom change
// là-bas, le changer ici aussi. Fichier absent = les cubes restent tels quels.
public static class HabillageArt
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Demarrage()
    {
        SceneManager.sceneLoaded -= Habiller;
        SceneManager.sceneLoaded += Habiller;
    }

    static void Habiller(Scene scene, LoadSceneMode mode)
    {
        switch (scene.name)
        {
            case "Casino":
                Sprite facade = Art.Image("decors/facade");
                if (facade != null && Camera.main != null) FacadeHub.Poser(facade, Camera.main);
                QrCodeHub.Assurer();   // scène générée avant le QR code : il est ajouté ici
                SalleVivante.Poser();
                MurDuFond();
                Machine("Slot");
                Machine("Roulette");
                Machine("Blackjack");
                break;
            case "Slot":
                Fond("decors/fond_slot");
                Decor("decors/machine", new Vector3(0f, 0.1f, -0.61f), new Vector2(4.7f, 3.9f), "Cadre doré", "Machine", "Titre");
                break;
            case "Roulette":
                Fond("decors/fond_roulette");
                Decor("decors/plateau_roue", new Vector3(0f, 0.3f, 0.09f), new Vector2(7.4f, 7.4f), "Cadre doré", "Plateau");
                break;
            case "Blackjack":
                Fond("decors/fond_blackjack");
                Decor("decors/table_blackjack", new Vector3(0f, 0f, -0.027f), new Vector2(11.2f, 7.8f), "Bord table", "Liseré", "Feutrine");
                break;
        }
    }

    // Ordre des décors : sous les halos du blackjack (-20 à -10), qui assombrissent les bords de la table
    const int OrdreFond = -50, OrdreDecor = -30;

    // Image plein écran, au fond de la scène (caméra droite, face à +Z), à la place du mur
    static void Fond(string cle)
    {
        Sprite s = Art.Image(cle);
        Camera cam = Camera.main;
        if (s == null || cam == null) return;
        Cacher("Mur");
        const float z = 1.39f;
        Vector3 c = cam.transform.position;
        float h = 2f * (z - c.z) * Mathf.Tan(cam.fieldOfView * 0.5f * Mathf.Deg2Rad) * 1.06f;   // marge pour les tremblements
        Art.Poser("Fond (créa)", s, new Vector3(c.x, c.y, z), new Vector2(h * s.bounds.size.x / s.bounds.size.y, h), OrdreFond);
    }

    static void Decor(string cle, Vector3 position, Vector2 taille, params string[] remplace)
    {
        Sprite s = Art.Image(cle);
        if (s == null) return;
        foreach (string nom in remplace) Cacher(nom);
        Art.Poser(cle + " (créa)", s, position, taille, OrdreDecor);
    }

    // Le mur du fond de la salle
    static void MurDuFond()
    {
        Sprite s = Art.Image("decors/salle");
        GameObject mur = GameObject.Find("/Casino/Mur fond");
        if (s == null || mur == null) return;
        Vector3 t = mur.transform.lossyScale;
        Art.Poser("Salle (créa)", s, mur.transform.position + Vector3.back * (t.z * 0.5f + 0.02f), new Vector2(t.x, t.y), OrdreFond);
    }

    // Une machine de la salle : image à la place de son cube
    static void Machine(string nom)
    {
        Sprite s = Art.Image("decors/machine_" + nom.ToLowerInvariant());
        GameObject cube = GameObject.Find("/Casino/" + nom);
        if (s == null || cube == null) return;
        Vector3 t = cube.transform.lossyScale;
        Cacher("Casino/" + nom);
        Cacher("Casino/Texte " + nom);
        Cacher("Casino/Aide " + nom);
        Art.Poser("Machine " + nom + " (créa)", s, cube.transform.position + Vector3.back * (t.z * 0.5f + 0.02f), new Vector2(t.x, t.y), OrdreDecor);
    }

    static void Cacher(string chemin)
    {
        GameObject go = GameObject.Find("/" + chemin);
        if (go != null && go.TryGetComponent(out Renderer r)) r.enabled = false;
    }
}
