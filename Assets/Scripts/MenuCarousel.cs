using UnityEngine;
using UnityEngine.SceneManagement;

// Menu de sélection type "Switch" : les jeux défilent en carrousel,
// celui sélectionné grossit et s'avance, les autres reculent.
// À mettre sur un objet vide "Menu" dans la scène du menu.
public class MenuCarousel : MonoBehaviour
{
    [System.Serializable]
    public class GameEntry
    {
        public string nom;          // ex. "Machine à sous"
        public string nomScene;     // nom exact de la scène dans Build Settings
        public Transform visuel;    // l'objet 3D (machine, table...) ou la carte UI
    }

    public GameEntry[] jeux;

    [Header("Disposition")]
    public float espacement = 4f;      // distance entre deux jeux
    public float echelleSelection = 1.3f;
    public float echelleNormale = 0.8f;
    public float reculNonSelectionne = 1.5f;
    public float vitesseAnim = 8f;

    [Header("Entrées")]
    public string axeHorizontal = "P1_Horizontal";
    public string boutonValider = "P1_B1"; // à vérifier dans l'Input Manager
    public float deadZone = 0.5f;      // dead zone joystick (exigée par Anatidae)
    public float delaiRepetition = 0.25f;

    int index = 0;
    float prochainMouvement = 0f;
    bool enChargement = false;

    void Update()
    {
        if (enChargement) return;
        LireEntrees();
        AnimerCarrousel();
    }

    void LireEntrees()
    {
        // TODO : remplacer par le système d'entrées du Anatidae Toolkit
        // si il en fournit un (voir la scène InputTester).
        float x = Input.GetAxisRaw(axeHorizontal);

        if (Mathf.Abs(x) > deadZone && Time.time >= prochainMouvement)
        {
            index = (index + (x > 0 ? 1 : -1) + jeux.Length) % jeux.Length;
            prochainMouvement = Time.time + delaiRepetition;
            // Juice : son de "tic" + petite secousse ici
        }
        else if (Mathf.Abs(x) <= deadZone)
        {
            prochainMouvement = 0f; // relâché : on peut rebouger tout de suite
        }

        if (Input.GetButtonDown(boutonValider))
            LancerJeu();
    }

    void AnimerCarrousel()
    {
        for (int i = 0; i < jeux.Length; i++)
        {
            int ecart = i - index;
            bool selectionne = ecart == 0;

            Vector3 cible = new Vector3(ecart * espacement, 0f,
                                        selectionne ? 0f : reculNonSelectionne);
            float echelle = selectionne ? echelleSelection : echelleNormale;

            Transform t = jeux[i].visuel;
            t.localPosition = Vector3.Lerp(t.localPosition, cible, Time.deltaTime * vitesseAnim);
            t.localScale = Vector3.Lerp(t.localScale, Vector3.one * echelle, Time.deltaTime * vitesseAnim);

            // Le jeu sélectionné tourne doucement sur lui-même
            if (selectionne)
                t.Rotate(0f, 20f * Time.deltaTime, 0f);
        }
    }

    void LancerJeu()
    {
        enChargement = true;
        // Juice : flash / zoom caméra / son "jackpot" avant de charger
        SceneManager.LoadScene(jeux[index].nomScene);
    }
}
