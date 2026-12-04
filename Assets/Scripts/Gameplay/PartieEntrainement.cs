using UnityEngine;

// Partie d'entraînement d'un mini-jeu : temps illimité, jetons fictifs, aucun envoi (classements, borne, site).
// Ce n'est PAS une GameSession : pas de chrono de partie, pas de DontDestroyOnLoad.
// Elle vit dans la scène du mini-jeu et disparaît avec elle (retour à la salle = fin de l'entraînement).
//
// Pour ajouter l'entraînement à un autre mini-jeu :
//   1. le mini-jeu lit la partie via Partie.Active / Partie.Obtenir() (au lieu de GameSession) ;
//   2. sur son écran titre, il appelle PartieEntrainement.Demarrer(jetons) si !Partie.VraiePartieEnCours ;
//   3. il ralentit ce qu'il veut en lisant partie.Entrainement, et affiche ses aides avec PremiereVisite("aide...").
public class PartieEntrainement : Partie
{
    public static PartieEntrainement Instance { get; private set; }

    public override bool Entrainement => true;
    public override bool EnCours => true;   // temps illimité : l'entraînement ne se termine qu'en quittant

    public static PartieEntrainement Demarrer(int jetonsFictifs)
    {
        if (Instance != null) return Instance;
        GameObject go = new GameObject("PartieEntrainement");   // dans la scène du mini-jeu (pas persistant)
        PartieEntrainement p = go.AddComponent<PartieEntrainement>();
        p.Jetons = jetonsFictifs;
        return p;
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        // Les sons sont portés par la partie : sans GameSession, l'entraînement a les siens
        gameObject.AddComponent<Sons>();
    }

    void Update()
    {
        EcoulerEffet(Time.deltaTime);   // les effets de la roue durent aussi en secondes à l'entraînement
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }
}
