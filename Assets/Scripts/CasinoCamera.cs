using UnityEngine;
using UnityEngine.SceneManagement;

// Caméra du casino.
// Dehors (le hub) : 2 cubes "Meilleurs" et "Jouer", gauche/droite pour passer de l'un à l'autre.
//   JOUER : entre dans la salle ; le 1er mini-jeu lancé démarre la partie chronométrée (GameSession).
// Dedans (la salle) : 3 machines, gauche/droite pour changer, valider pour lancer le jeu, B2 pour ressortir.
// Entre les deux, la caméra fait un trajet en passant par la "Vue Porte".
// À mettre sur la Main Camera de la scène Casino.
public class CasinoCamera : MonoBehaviour
{
    [Header("Hub (de gauche à droite : Meilleurs, Jouer)")]
    public Transform[] vuesHub;
    public int indexJouer = 1;          // la vue de départ, celle du cube "Jouer"

    [Header("Salle du casino")]
    public Transform vuePorte;          // point de passage pour entrer / sortir
    public Transform[] vuesMachines;    // Slot, Roulette, Blackjack
    public string[] scenesMachines = { "Slot", "Roulette", "Blackjack" };

    [Header("Durées (secondes)")]
    public float dureeHub = 1.2f;       // entre deux cubes du hub (ils sont loin l'un de l'autre)
    public float dureeRapide = 0.6f;    // entre deux machines
    public float dureeTrajet = 1.8f;    // entrer dans le casino / en sortir

    [Header("Entrées (ancien Input Manager)")]
    public string axeHorizontal = "P1_Horizontal";
    public string boutonValider = "P1_B1";
    public string boutonRetour = "P1_B2";
    public float deadZone = 0.5f;

    // Lu par FacadeHub (le sélecteur dessiné sur la façade)
    public int IndexHub => indexHub;
    public int DernierePoussee { get; private set; }        // -1 gauche, +1 droite
    public float HeurePoussee { get; private set; } = -10f;  // Time.unscaledTime

    public bool ClassementDePres { get; private set; }       // B1 sur un classement : affiché (de près, ou dans le panneau de la façade)
    // Posé par FacadeHub : le sélecteur est dessiné sur la façade, la caméra ne bouge plus entre les choix du hub
    // (sinon elle pivotait vers le cube du classement, qui passait devant la façade)
    public bool SelecteurSurFacade { get; set; }
    Transform vueProche;

    // Où on se trouve
    bool dansCasino = false;
    int indexHub;
    int indexMachine = 0;
    bool enChargement = false;

    // Trajet en cours : une suite de points que la caméra suit
    bool enTransition = false;
    float tempsTransition;
    float dureeTransition;
    Vector3[] positions;
    Quaternion[] rotations;
    float[] distances;                  // distance cumulée depuis le départ, pour chaque point

    // Pour ne faire qu'un déplacement par poussée de joystick
    bool horizontalRelache = true;

    // Machine d'où on revient après un tour (-1 = début de partie, on part du hub)
    public static int machineDeRetour = -1;

    void Start()
    {
        indexHub = indexJouer;

        // Retour d'un mini-jeu pendant une partie (ou de l'écran titre sans avoir joué) :
        // on se replace directement devant la machine. Partie terminée : Terminer() a remis machineDeRetour à -1.
        if (machineDeRetour >= 0 && machineDeRetour < vuesMachines.Length &&
            (GameSession.Instance == null || GameSession.Instance.EnCours))
        {
            dansCasino = true;
            indexMachine = machineDeRetour;
            Transform vue = vuesMachines[indexMachine];
            transform.SetPositionAndRotation(vue.position, vue.rotation);
            return;
        }

        // Sinon on démarre dans le hub, devant le cube "Jouer", sans animation
        Transform depart = vuesHub[indexHub];
        transform.SetPositionAndRotation(depart.position, depart.rotation);
    }

    void Update()
    {
        if (enChargement) return;

        if (enTransition)
        {
            AnimerTransition();
            return; // entrées ignorées pendant que la caméra bouge
        }

        // Saisie du nom en cours (mêmes boutons) : le hub ne doit pas réagir
        if (Anatidae.HighscoreManager.IsHighscoreInputScreenShown) return;

        // Démonstration affichée, ou l'entrée qui vient de l'arrêter n'est pas encore relâchée : rien ne bouge
        if (AttractMode.EntreesBloquees) return;

        LireEntrees();
    }

    void LireEntrees()
    {
        // Gauche/droite : -1, 0 ou +1, une seule fois par poussée
        float x = Input.GetAxisRaw(axeHorizontal);
        int dirX = 0;
        if (Mathf.Abs(x) > deadZone)
        {
            if (horizontalRelache) dirX = x > 0 ? 1 : -1;
            horizontalRelache = false;
        }
        else horizontalRelache = true;

        bool valider = Input.GetButtonDown(boutonValider);
        bool retour = Input.GetButtonDown(boutonRetour);

        if (dansCasino) EntreesCasino(dirX, valider, retour);
        else EntreesHub(dirX, valider, retour);
    }

    // --- Dehors : les cubes du hub ---
    void EntreesHub(int dirX, bool valider, bool retour)
    {
        if (dirX != 0)
        {
            DernierePoussee = dirX;
            HeurePoussee = Time.unscaledTime;
            int cible = Mathf.Clamp(indexHub + dirX, 0, vuesHub.Length - 1); // pas de boucle
            if (cible != indexHub)
            {
                ClassementDePres = false;
                indexHub = cible;
                Sons.Jouer(Son.Clac);
                if (!SelecteurSurFacade) LancerTrajet(dureeHub, vuesHub[indexHub]);
            }
            else Sons.Jouer(Son.Refus);
            return;
        }

        bool surJouer = indexHub == indexJouer;

        if (valider && surJouer)
        {
            // Entrée dans le casino : porte, puis 1re machine
            EntrerDansLaSalle();
        }
        else if (EstClassement(indexHub) && (valider || (retour && ClassementDePres)))
        {
            // B1 : on s'approche du classement ; B1 ou B2 : on recule.
            // Avec la façade : le panneau jaune bascule entre l'option et le classement (FacadeHub), sans bouger.
            ClassementDePres = !ClassementDePres;
            if (SelecteurSurFacade) { Sons.Jouer(Son.Clac); return; }
            Transform vue = vuesHub[indexHub];
            if (vueProche == null) vueProche = new GameObject("Vue de près").transform;
            vueProche.SetPositionAndRotation(vue.position + vue.forward * 0.7f + vue.right * 0.35f, vue.rotation);
            Sons.Jouer(Son.Clac);
            LancerTrajet(0.35f, ClassementDePres ? vueProche : vue);
        }
        else if (retour && !surJouer)
        {
            // Sur un panneau classement : retour au cube "Jouer"
            indexHub = indexJouer;
            if (!SelecteurSurFacade) LancerTrajet(dureeHub, vuesHub[indexHub]);
        }
    }

    bool EstClassement(int i) => i != indexJouer;

    void EntrerDansLaSalle()
    {
        Sons.Jouer(Son.Claque);
        dansCasino = true;
        indexMachine = 0;
        LancerTrajet(dureeTrajet, vuePorte, vuesMachines[0]);
    }

    // --- Dedans : les 3 machines ---
    void EntreesCasino(int dirX, bool valider, bool retour)
    {
        if (retour)
        {
            // Sortie : porte, puis le cube "Jouer"
            dansCasino = false;
            indexHub = indexJouer;
            LancerTrajet(dureeTrajet, vuePorte, vuesHub[indexHub]);
            return;
        }

        if (dirX != 0)
        {
            int cible = Mathf.Clamp(indexMachine + dirX, 0, vuesMachines.Length - 1); // pas de boucle
            if (cible != indexMachine)
            {
                indexMachine = cible;
                Sons.Jouer(Son.Clac);
                LancerTrajet(dureeRapide, vuesMachines[indexMachine]);
            }
            return;
        }

        if (valider)
        {
            // Bug B2 : pas d'entrée dans une machine pendant l'écran de fin (session terminée)
            if (GameSession.Instance != null && !GameSession.Instance.EnCours) return;
            enChargement = true;
            machineDeRetour = indexMachine;
            SceneManager.LoadScene(scenesMachines[indexMachine]);
        }
    }

    // Prépare un trajet : depuis la position actuelle, en passant par chaque étape dans l'ordre
    void LancerTrajet(float duree, params Transform[] etapes)
    {
        int nb = etapes.Length + 1;
        positions = new Vector3[nb];
        rotations = new Quaternion[nb];
        distances = new float[nb];

        positions[0] = transform.position;
        rotations[0] = transform.rotation;
        for (int i = 1; i < nb; i++)
        {
            positions[i] = etapes[i - 1].position;
            rotations[i] = etapes[i - 1].rotation;
            distances[i] = distances[i - 1] + Vector3.Distance(positions[i - 1], positions[i]);
        }

        dureeTransition = duree;
        tempsTransition = 0f;
        enTransition = true;
    }

    void AnimerTransition()
    {
        tempsTransition += Time.deltaTime;
        float t = Mathf.Clamp01(tempsTransition / dureeTransition);
        t = Mathf.SmoothStep(0f, 1f, t); // départ et arrivée en douceur

        // Distance parcourue sur le trajet complet (vitesse régulière d'un segment à l'autre)
        float total = distances[distances.Length - 1];
        float parcouru = t * total;

        // On cherche dans quel segment on se trouve
        int i = 1;
        while (i < distances.Length - 1 && parcouru > distances[i]) i++;

        float longueur = distances[i] - distances[i - 1];
        float k = longueur > 0f ? (parcouru - distances[i - 1]) / longueur : 1f;

        transform.position = Vector3.Lerp(positions[i - 1], positions[i], k);
        transform.rotation = Quaternion.Slerp(rotations[i - 1], rotations[i], k);

        if (tempsTransition >= dureeTransition)
        {
            // On se cale exactement sur la dernière étape
            transform.SetPositionAndRotation(positions[positions.Length - 1], rotations[rotations.Length - 1]);
            enTransition = false;
        }
    }
}
