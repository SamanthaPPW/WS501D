using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using TMPro;

// Menu "Tools > Construire la scène Casino" :
// recrée toute la scène Casino (hub dehors + salle du casino), remplit l'Inspector
// de CasinoCamera et met Casino en 1re position dans les Build Settings.
//
// Plan (vue de dessus, l'axe Z part du hub vers le casino) :
//   z = -24 : vues du hub (caméra)
//   z = -20 : cubes Meilleurs / Jouer / Entraînement / Pires (classements remplis en jeu par PanneauClassement)
//   z =   0 : mur avant du casino, avec la porte au centre
//   z = 1.5 : Vue Porte (juste après l'ouverture)
//   z =   5 : vues des machines
//   z =   9 : machines Slot / Roulette / Blackjack
//   z =  14 : mur du fond
public static class BuildCasinoScene
{
    const string cheminScene = "Assets/Scenes/Casino.unity";
    static readonly string[] machines = { "Slot", "Roulette", "Blackjack" };

    // Dimensions de la salle
    const float demiLargeur = 8f;   // la salle va de x = -8 à x = 8
    const float profondeur = 14f;   // de z = 0 à z = 14
    const float hauteur = 5f;
    const float epaisseur = 0.3f;   // épaisseur des murs
    const float demiPorte = 1.5f;   // porte de 3 m de large
    const float hauteurPorte = 3.5f;

    [MenuItem("Tools/Construire la scène Casino")]
    public static void Construire()
    {
        // Propose d'enregistrer la scène ouverte avant de la remplacer
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;

        if (System.IO.File.Exists(cheminScene) &&
            !EditorUtility.DisplayDialog("Scène Casino",
                "Casino.unity existe déjà. La remplacer ?", "Remplacer", "Annuler"))
            return;

        // Nouvelle scène vide avec Main Camera + Directional Light
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.DefaultGameObjects, NewSceneMode.Single);

        CreerCube("Sol exterieur", null, new Vector3(0f, -0.05f, -10f), new Vector3(60f, 0.1f, 60f));

        Transform[] vuesHub = ConstruireHub();
        Transform[] vuesMachines = ConstruireSalle(out Transform vuePorte);

        // --- La caméra et son script, champs déjà remplis ---
        Camera cam = Camera.main;
        Transform vueJouer = vuesHub[1];   // la caméra démarre sur JOUER
        cam.transform.SetPositionAndRotation(vueJouer.position, vueJouer.rotation);

        CasinoCamera casinoCam = cam.gameObject.AddComponent<CasinoCamera>();
        casinoCam.vuesHub = vuesHub;
        casinoCam.indexJouer = 1;
        casinoCam.indexEntrainement = 2;
        casinoCam.scenesAvecEntrainement = (string[])machines.Clone();   // les trois mini-jeux savent s'entraîner
        casinoCam.vuePorte = vuePorte;
        casinoCam.vuesMachines = vuesMachines;
        casinoCam.scenesMachines = (string[])machines.Clone();

        // QR code du site sur la façade et l'écran de fin (Assets/Art/UI/qrcode.png) : texte réglable dans l'Inspector
        new GameObject("QR code").AddComponent<QrCodeHub>();

        // Sauvegarde de la scène
        PreparationBorne.AjouterInterfaceAnatidae(scene);   // bouton blanc, retour après 60 s, saisie du score, attract mode
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, cheminScene);

        MettreAJourBuildSettings();
        Debug.Log("Scène Casino construite : " + cheminScene);
    }

    // --- Dehors : 4 cubes côte à côte, devant la porte (de gauche à droite : Meilleurs, Jouer, Entraînement, Pires) ---
    // Les cubes "Jouer" et "Entraînement" sont bas (des bornes) : la caméra passe au-dessus pour aller vers la porte.
    static Transform[] ConstruireHub()
    {
        Transform hub = new GameObject("Hub").transform;
        const float zCubes = -20f;
        const float ecartClassements = 14f;   // distance entre "Jouer" et chaque panneau classement
        const float angleClassements = 50f;   // rotation en Y des panneaux (et de leur vue)

        // Gauche : panneau des meilleurs, tourné de -50° en Y
        GameObject meilleurs = CreerCube("Meilleurs", hub, new Vector3(-ecartClassements, 1.5f, zCubes), new Vector3(3f, 3f, 0.3f));
        meilleurs.transform.rotation = Quaternion.Euler(0f, -angleClassements, 0f);
        CreerTexte("Texte Meilleurs", hub, meilleurs, 1.1f, new Vector2(2.8f, 0.6f), "Classement des meilleurs");
        CreerPanneauClassement("Liste Meilleurs", hub, meilleurs, PanneauClassement.Sorte.Meilleurs, new Color(0.10f, 0.35f, 0.10f));

        // Centre : Jouer et Entraînement, côte à côte (pas tournés)
        const float ecartBornes = 2.2f;
        GameObject jouer = CreerCube("Jouer", hub, new Vector3(-ecartBornes, 0.8f, zCubes), new Vector3(2.4f, 1.6f, 0.4f));
        CreerTexte("Texte Jouer", hub, jouer, 0f, new Vector2(2.2f, 1f), "Jouer");
        GameObject entrainement = CreerCube("Entrainement", hub, new Vector3(ecartBornes, 0.8f, zCubes), new Vector3(2.4f, 1.6f, 0.4f));
        entrainement.AddComponent<Couleur>().couleur = new Color(0.45f, 0.68f, 1f);   // bleuté, comme l'ambiance d'entraînement
        CreerTexte("Texte Entrainement", hub, entrainement, 0.15f, new Vector2(2.2f, 0.7f), "Entraînement");
        CreerTexte("Sous-titre Entrainement", hub, entrainement, -0.45f, new Vector2(2.2f, 0.35f), "temps illimité, jetons fictifs");

        // Droite : panneau des pires, tourné de +50° en Y
        GameObject pires = CreerCube("Pires", hub, new Vector3(ecartClassements, 1.5f, zCubes), new Vector3(3f, 3f, 0.3f));
        pires.transform.rotation = Quaternion.Euler(0f, angleClassements, 0f);
        CreerTexte("Texte Pires", hub, pires, 1.1f, new Vector2(2.8f, 0.6f), "Classement des pires");
        CreerPanneauClassement("Liste Pires", hub, pires, PanneauClassement.Sorte.Pires, new Color(0.60f, 0.05f, 0.05f));

        // Une vue devant chaque cube (de gauche à droite), placée 4 m devant sa face avant :
        // elle suit la rotation du cube, donc la caméra est tournée de -50° / 0° / +50°.
        GameObject[] cubes = { meilleurs, jouer, entrainement, pires };
        bool[] bornes = { false, true, true, false };
        Transform[] vues = new Transform[cubes.Length];
        for (int i = 0; i < cubes.Length; i++)
        {
            Transform c = cubes[i].transform;
            float hauteurRegard = bornes[i] ? 1.2f : 1.5f;
            Vector3 cible = new Vector3(c.position.x, hauteurRegard, c.position.z);
            Vector3 position = cible + c.rotation * new Vector3(0f, 0f, -4f);
            position.y = 2.2f;
            vues[i] = CreerVue("Vue " + cubes[i].name, hub, position, cible);
        }
        return vues;
    }

    // --- La salle fermée du casino, avec ses 3 machines ---
    static Transform[] ConstruireSalle(out Transform vuePorte)
    {
        Transform salle = new GameObject("Casino").transform;
        float zMilieu = profondeur / 2f;

        // Sol et plafond
        CreerCube("Sol", salle, new Vector3(0f, 0.01f, zMilieu), new Vector3(demiLargeur * 2f, 0.1f, profondeur));
        CreerCube("Plafond", salle, new Vector3(0f, hauteur, zMilieu), new Vector3(demiLargeur * 2f, epaisseur, profondeur));

        // Murs du fond et des côtés
        CreerCube("Mur fond", salle, new Vector3(0f, hauteur / 2f, profondeur), new Vector3(demiLargeur * 2f, hauteur, epaisseur));
        CreerCube("Mur gauche", salle, new Vector3(-demiLargeur, hauteur / 2f, zMilieu), new Vector3(epaisseur, hauteur, profondeur));
        CreerCube("Mur droit", salle, new Vector3(demiLargeur, hauteur / 2f, zMilieu), new Vector3(epaisseur, hauteur, profondeur));

        // Mur avant (face au hub) en 3 morceaux pour laisser l'ouverture de la porte
        float largeurCote = demiLargeur - demiPorte;
        float xCote = demiPorte + largeurCote / 2f;
        CreerCube("Mur avant gauche", salle, new Vector3(-xCote, hauteur / 2f, 0f), new Vector3(largeurCote, hauteur, epaisseur));
        CreerCube("Mur avant droit", salle, new Vector3(xCote, hauteur / 2f, 0f), new Vector3(largeurCote, hauteur, epaisseur));
        float hauteurLinteau = hauteur - hauteurPorte;
        CreerCube("Dessus porte", salle, new Vector3(0f, hauteurPorte + hauteurLinteau / 2f, 0f),
                  new Vector3(demiPorte * 2f, hauteurLinteau, epaisseur));

        // Lumière intérieure (le plafond bloque le soleil)
        GameObject lumiere = new GameObject("Lumiere salle");
        lumiere.transform.SetParent(salle, false);
        lumiere.transform.position = new Vector3(0f, hauteur - 0.5f, zMilieu);
        Light l = lumiere.AddComponent<Light>();
        l.type = LightType.Point;
        l.range = 18f;
        l.intensity = 1.5f;

        // Point de passage juste après l'ouverture, regard vers l'intérieur
        vuePorte = CreerVue("Vue Porte", salle, new Vector3(0f, 2f, 1.5f), new Vector3(0f, 2f, 10f));

        // Les 3 machines alignées, chacune avec sa vue devant
        Transform[] vues = new Transform[machines.Length];
        for (int i = 0; i < machines.Length; i++)
        {
            Vector3 pos = new Vector3((i - 1) * 4f, 1.5f, 9f);
            GameObject cube = CreerCube(machines[i], salle, pos, new Vector3(2f, 3f, 1.5f));
            CreerTexte("Texte " + machines[i], salle, cube, 0.9f, new Vector2(1.8f, 0.6f), machines[i]);
            vues[i] = CreerVue("Vue " + machines[i], salle, pos + new Vector3(0f, 0.5f, -4f), pos);
        }
        return vues;
    }

    // Cube gris (matériau par défaut de Unity)
    static GameObject CreerCube(string nom, Transform parent, Vector3 position, Vector3 taille)
    {
        GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cube.name = nom;
        cube.transform.SetParent(parent, false);
        cube.transform.position = position;
        cube.transform.localScale = taille;
        return cube;
    }

    // Objet vide placé en "position", qui regarde vers "cible"
    static Transform CreerVue(string nom, Transform parent, Vector3 position, Vector3 cible)
    {
        GameObject vue = new GameObject(nom);
        vue.transform.SetParent(parent, false);
        vue.transform.position = position;
        vue.transform.rotation = Quaternion.LookRotation(cible - position);
        return vue.transform;
    }

    // Texte TextMeshPro en 3D, collé sur la face avant (côté -Z local) d'un cube,
    // décalé en hauteur, et tourné comme le cube pour rester lisible depuis sa vue
    static TextMeshPro CreerTexte(string nom, Transform parent, GameObject cube, float decalageY, Vector2 taille, string contenu)
    {
        Transform t = cube.transform;
        GameObject go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.transform.rotation = t.rotation;
        go.transform.position = t.position + t.rotation * new Vector3(0f, decalageY, -t.localScale.z / 2f - 0.02f);

        TextMeshPro texte = go.AddComponent<TextMeshPro>();
        texte.text = contenu;
        texte.rectTransform.sizeDelta = taille;
        texte.alignment = TextAlignmentOptions.Center;
        texte.color = Color.black;
        // La taille s'adapte toute seule au rectangle
        texte.enableAutoSizing = true;
        texte.fontSizeMin = 0.5f;
        texte.fontSizeMax = 8f;
        return texte;
    }

    // Liste des 10 scores sous le titre d'un panneau classement, remplie en jeu par PanneauClassement
    // (Meilleurs : classement de la borne ; Pires : extradata "pires" de la borne)
    static void CreerPanneauClassement(string nom, Transform parent, GameObject cube, PanneauClassement.Sorte sorte, Color couleurScore)
    {
        TextMeshPro texte = CreerTexte(nom, parent, cube, -0.3f, new Vector2(2.6f, 2.2f), "Chargement...");
        texte.fontSizeMax = 1.6f;   // 10 lignes : la taille auto descend toute seule si besoin
        PanneauClassement panneau = texte.gameObject.AddComponent<PanneauClassement>();
        panneau.sorte = sorte;
        panneau.texte = texte;
        panneau.couleurScore = couleurScore;
        if (sorte == PanneauClassement.Sorte.Pires) panneau.messageVide = "Personne n'est encore endetté.\n<size=70%>Pour l'instant...</size>";
    }

    // Casino, Slot, Roulette, Blackjack en tête ; les autres scènes déjà présentes sont gardées après
    static void MettreAJourBuildSettings()
    {
        List<string> enTete = new List<string> { cheminScene };
        foreach (string m in machines) enTete.Add("Assets/Scenes/" + m + ".unity");

        List<EditorBuildSettingsScene> liste = new List<EditorBuildSettingsScene>();
        foreach (string chemin in enTete)
            liste.Add(new EditorBuildSettingsScene(chemin, true));

        foreach (EditorBuildSettingsScene s in EditorBuildSettings.scenes)
            if (!enTete.Contains(s.path)) liste.Add(s);

        EditorBuildSettings.scenes = liste.ToArray();
    }
}
