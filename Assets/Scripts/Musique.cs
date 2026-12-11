using UnityEngine;

// La musique de PARTIE : elle démarre avec le chrono, continue d'une scène à l'autre et s'arrête (fondu) à la fin.
// Fichier : n'importe quel son dans Assets/Art/Musique/. Il doit être COMPOSÉ pour accélérer de lui-même sur ses
// 30 dernières secondes : le code n'en change jamais la vitesse, il le cale seulement sur le chrono.
//   - partie aussi longue que le morceau : lecture du début à la fin ;
//   - partie plus courte : la lecture démarre plus loin dans le morceau ;
//   - partie plus longue : le début boucle (en mesure) jusqu'à ce qu'il reste exactement la durée du morceau.
// Les 30 dernières secondes du morceau sont donc toujours celles de la partie (voir Position).
// Hors partie : silence. À l'entraînement, ou sans fichier : le beat généré de Sons.cs, jamais en même temps.
//
//   Musique.Volume = 0.5f;            // volume de la musique (0 à 1)
//   Musique.Baisser(0.3f, 1.5f);      // la baisse à 30 % pendant 1,5 s (pour laisser entendre un jingle)
//   Musique.Vitesse(1.3f, 4f);        // tempo du BEAT seulement (x1,3 en 4 s), sans effet sur le morceau
public class Musique : MonoBehaviour
{
    // Durée d'une mesure du morceau (115,23 battements par minute) : la boucle du début retombe ainsi sur le temps
    const float Mesure = 240f / 115.23f;
    const float Enchaine = 0.12f;       // fondu entre deux endroits du morceau (boucle, recalage)
    const float FonduFin = 1.2f;
    const float Tolerance = 0.4f;       // écart avec le chrono (chargement d'une scène) au-delà duquel on recale
    const float ToleranceFine = 0.08f;  // recalage précis, une fois, juste avant le final

    static Musique instance;
    static float volume = 0.45f, vitesse = 1f, cible = 1f, parSeconde;
    static float baisse = 1f, baisseVoulue = 1f, finBaisse;

    public static bool Presente => Art.FichierMusique != null;
    public static bool Joue => instance != null && instance.source != null && (instance.source.isPlaying || instance.ancienne.isPlaying);
    public static float VitesseActuelle => vitesse;
    public static float Attenuation => baisse;
    public static float Volume { get => volume; set => volume = Mathf.Clamp01(value); }
    public static float PositionLecture => Joue ? instance.source.time : -1f;

    public static void Vitesse(float v, float dureeTransition = 0f)
    {
        cible = Mathf.Clamp(v, 0.25f, 3f);
        if (dureeTransition <= 0f) vitesse = cible;
        else parSeconde = Mathf.Abs(cible - vitesse) / dureeTransition;
    }

    public static void Baisser(float facteur, float duree)
    {
        baisseVoulue = Mathf.Clamp01(facteur);
        finBaisse = Time.unscaledTime + duree;
    }

    AudioSource source, ancienne;   // null sans fichier ; "ancienne" s'éteint pendant que "source" prend le relais
    Partie partie;
    GameSession session;            // la partie dont la musique joue
    float entree, sortie, fondu, prochainRecalage;
    bool recaleFinal;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Demarrage()
    {
        if (instance != null) return;
        vitesse = cible = baisse = baisseVoulue = 1f;
        GameObject go = new GameObject("Musique");
        DontDestroyOnLoad(go);
        instance = go.AddComponent<Musique>();
    }

    void Awake()
    {
        AudioClip clip = Art.FichierMusique;
        if (clip == null) return;
        source = Creer(clip);
        ancienne = Creer(clip);
    }

    AudioSource Creer(AudioClip clip)
    {
        AudioSource s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.playOnAwake = false;
        s.loop = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        return s;
    }

    // Où en est le morceau quand il reste "restant" secondes à une partie de "dureePartie" secondes
    public static float Position(float restant, float dureePartie, float morceau)
    {
        if (restant <= morceau) return morceau - restant;
        // Partie plus longue : on boucle un nombre entier de mesures du début, jamais le final
        float debut = morceau > 2f * GameSession.DureeFinal ? morceau - GameSession.DureeFinal : morceau;
        int mesuresMax = Mathf.Max(1, Mathf.FloorToInt(debut / Mesure));
        int mesures = Mathf.CeilToInt((Mathf.Max(dureePartie, restant) - morceau) / Mesure);
        int tours = Mathf.CeilToInt(mesures / (float)mesuresMax);
        float boucle = Mathf.CeilToInt(mesures / (float)tours) * Mesure;
        float x = (restant - morceau) % boucle;
        return x <= 0f ? 0f : boucle - x;
    }

    void Update()
    {
        Partie p = Partie.Active;
        if (p != partie)
        {
            partie = p;
            Vitesse(1f);
        }
        if (vitesse != cible) vitesse = Mathf.MoveTowards(vitesse, cible, parSeconde * Time.unscaledDeltaTime);

        bool enBaisse = Time.unscaledTime < finBaisse;
        baisse = Mathf.MoveTowards(baisse, enBaisse ? baisseVoulue : 1f, Time.unscaledDeltaTime * (enBaisse ? 8f : 2f));

        if (source != null) SuivreLaPartie(p as GameSession);
    }

    void SuivreLaPartie(GameSession g)
    {
        bool enPartie = g != null && g.EnCours;
        if (enPartie)
        {
            float morceau = source.clip.length;
            float voulue = Position(g.TempsRestant, g.dureePartie, morceau);
            if (session != g)
            {
                session = g;
                recaleFinal = false;
                LireDepuis(voulue);
            }
            // Chrono à 0 : la dernière main se termine, on laisse le morceau finir. Juste avant, rien à recaler.
            else if (g.TempsRestant > 1f)
            {
                float ecart = Mathf.Abs(source.time - voulue);
                bool fin = !recaleFinal && g.TempsRestant <= Mathf.Min(GameSession.DureeFinal + 2f, morceau);
                if (fin) recaleFinal = true;
                // Plus d'une seconde d'écart : le début du morceau boucle (ou le morceau s'est arrêté)
                if ((ecart > 1f || ecart > (fin ? ToleranceFine : Tolerance)) && (fin || Time.unscaledTime >= prochainRecalage))
                    LireDepuis(voulue);
            }
        }
        else session = null;

        float dt = Time.unscaledDeltaTime;
        fondu = enPartie ? 1f : Mathf.MoveTowards(fondu, 0f, dt / FonduFin);
        entree = Mathf.MoveTowards(entree, 1f, dt / Enchaine);
        sortie = Mathf.MoveTowards(sortie, 0f, dt / Enchaine);
        source.volume = volume * baisse * fondu * entree;
        ancienne.volume = volume * baisse * fondu * sortie;
        if (sortie <= 0f && ancienne.isPlaying) ancienne.Stop();
        if (fondu <= 0f && source.isPlaying) source.Stop();
    }

    void LireDepuis(float position)
    {
        (source, ancienne) = (ancienne, source);
        sortie = ancienne.isPlaying ? entree : 0f;
        entree = 0f;
        source.volume = 0f;
        source.Stop();
        source.time = Mathf.Clamp(position, 0f, source.clip.length - 0.05f);
        source.Play();
        prochainRecalage = Time.unscaledTime + 1f;
    }
}
