using UnityEngine;

// La musique d'ambiance : UNE piste en boucle, de l'arrivée dans le hub jusqu'à la fin, d'une scène à l'autre.
// Fichier : n'importe quel son dans Assets/Art/Musique/ (conseillé : ambiance.ogg).
// Sans fichier, c'est le beat généré de Sons.cs qui joue ; dès qu'un fichier existe, ce beat se coupe tout seul.
//
// ---- CHANGER LA VITESSE (pour le final des dernières secondes) --------------------------------------------------
//
//   Musique.Vitesse(1.3f);        // 30 % plus rapide (et plus aigu), tout de suite
//   Musique.Vitesse(1.5f, 4f);    // monte en douceur jusqu'à x1,5 en 4 secondes
//   Musique.Vitesse(1f, 0.5f);    // retour à la normale
//
//   - Appelable de n'importe où, même sans musique (aucune erreur). À appeler UNE fois, pas à chaque image
//     (une transition recommencerait sans cesse).
//   - Agit sur la vraie musique (AudioSource.pitch) ET sur le beat de secours (son tempo est multiplié).
//   - Le beat de secours accélère DÉJÀ tout seul les 30 dernières secondes (Sons : bpmBonusFin, dureeFin) : Vitesse
//     s'y ajoute. La vraie musique, elle, n'accélère QUE par Vitesse.
//   - Remise à 1 automatiquement quand une partie commence ou disparaît : rien à nettoyer.
//   - Le temps utilisé est réel (non ralenti par Time.timeScale).
//
//   Musique.Volume = 0.5f;        // volume de la vraie musique (0 à 1)
public class Musique : MonoBehaviour
{
    static Musique instance;
    static float volume = 0.45f, vitesse = 1f, cible = 1f, parSeconde;

    public static bool Presente => Art.FichierMusique != null;
    public static float VitesseActuelle => vitesse;

    public static float Volume
    {
        get => volume;
        set { volume = Mathf.Clamp01(value); if (instance != null && instance.source != null) instance.source.volume = volume; }
    }

    public static void Vitesse(float v, float dureeTransition = 0f)
    {
        cible = Mathf.Clamp(v, 0.25f, 3f);
        if (dureeTransition <= 0f) vitesse = cible;
        else parSeconde = Mathf.Abs(cible - vitesse) / dureeTransition;
        Appliquer();
    }

    static void Appliquer()
    {
        if (instance != null && instance.source != null) instance.source.pitch = vitesse;
    }

    AudioSource source;   // null sans fichier de musique
    Partie partie;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Demarrage()
    {
        if (instance != null) return;
        vitesse = cible = 1f;
        GameObject go = new GameObject("Musique");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<Musique>();
    }

    void Awake()
    {
        AudioClip clip = Art.FichierMusique;
        if (clip == null) return;
        source = gameObject.AddComponent<AudioSource>();
        source.clip = clip;
        source.loop = true;
        source.spatialBlend = 0f;
        source.volume = volume;
        source.Play();
    }

    void Update()
    {
        Partie p = Partie.Active;
        if (p != partie)
        {
            partie = p;
            Vitesse(1f);
        }
        if (vitesse == cible) return;
        vitesse = Mathf.MoveTowards(vitesse, cible, parSeconde * Time.unscaledDeltaTime);
        Appliquer();
    }
}
