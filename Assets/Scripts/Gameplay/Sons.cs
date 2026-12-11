using UnityEngine;
using UnityEngine.SceneManagement;

// Sons provisoires, générés par le code (aucun fichier audio nécessaire).
//   - Sons.Jouer(Son.Alerte) etc. depuis n'importe quel script.
//   - Un beat de fond (en entraînement, doux ; en partie seulement s'il n'y a pas de vraie musique) dont le tempo monte avec la chauffe de la machine en cours,
//     et encore plus sur les 30 dernières secondes du chrono.
// Vraie musique : un fichier dans Assets/Art/Musique (voir Musique.cs) : elle remplace le beat pendant les parties.
// Vrai bruitage : un fichier nommé comme le son (ex. "Rire.wav") dans Assets/Art/Sons remplace le son généré.
// Créé automatiquement par la partie (GameSession ou PartieEntrainement), rien à poser dans les scènes.
public enum Son
{
    Alerte, Clac, Gain, Perte, Pichenette, Efface,
    // Blackjack : la gomme muette s'exprime par des sons, les résultats ont chacun leur son
    Rire, Grimace, Grogne, Explosion, Bust, Egalite, Fanfare, Refus,
    Claque,   // une forme qui claque à l'écran (titre, notification de pari)
    Urgence, Tic,   // les 30 dernières secondes (FinalPartie) : jingle, puis un tic par seconde
}

public class Sons : MonoBehaviour
{
    public static Sons Instance { get; private set; }

    [Header("Tempo du beat")]
    public float bpmDepart = 100f;
    public float bpmParCranDeChauffe = 6f;
    public float bpmBonusFin = 30f;          // ajouté sur les dernières secondes
    public float dureeFin = 30f;
    [Range(0f, 1f)] public float volumeBeat = 0.35f;
    [Range(0f, 1f)] public float attenuationEntrainement = 0.4f;   // beat doux à l'entraînement
    [Range(0f, 1f)] public float volumeEffets = 0.7f;

    const int Freq = 44100;
    AudioSource effets, beat;
    AudioClip[] clips;
    AudioClip kick, hat;
    float prochainTemps;
    int temps;

    public static void Jouer(Son s)
    {
        // Pas encore de partie (écran titre du blackjack avant le choix) : des sons quand même, portés par la scène
        if (Instance == null)
        {
            Sons provisoire = new GameObject("Sons (scène)").AddComponent<Sons>();
            provisoire.provisoire = true;
        }
        Instance.effets.PlayOneShot(Instance.clips[(int)s], Instance.volumeEffets);
    }

    // Durée d'un son, fichier de la créa compris (0 si aucun son n'est encore chargé)
    public static float Duree(Son s) => Instance != null ? Instance.clips[(int)s].length : 0f;

    bool provisoire;   // créé par Jouer() sans partie : cède la place dès qu'une partie apporte les siens

    void Awake()
    {
        if (Instance != null && Instance.provisoire) Destroy(Instance.gameObject);   // jamais deux sources de sons
        Instance = this;   // la dernière partie créée joue les sons (l'ancienne GameSession finit son écran de fin en silence)
        effets = gameObject.AddComponent<AudioSource>();
        beat = gameObject.AddComponent<AudioSource>();

        clips = new AudioClip[System.Enum.GetValues(typeof(Son)).Length];
        clips[(int)Son.Alerte] = Creer("Alerte", 0.25f, (t, d) => Carre(t < 0.12f ? 880f : 1320f, t) * 0.5f);
        clips[(int)Son.Clac] = Creer("Clac", 0.05f, (t, d) => Bruit() * (1f - t / d));
        clips[(int)Son.Gain] = Creer("Gain", 0.45f, (t, d) =>
            Sinus(t < 0.11f ? 523f : t < 0.22f ? 659f : t < 0.33f ? 784f : 1047f, t) * (1f - t / d));
        clips[(int)Son.Perte] = Creer("Perte", 0.5f, (t, d) => Carre(Mathf.Lerp(330f, 110f, t / d), t) * 0.4f * (1f - t / d));
        clips[(int)Son.Pichenette] = Creer("Pichenette", 0.3f, (t, d) => Sinus(Mathf.Lerp(200f, 900f, t / d), t) * (1f - t / d));
        clips[(int)Son.Efface] = Creer("Efface", 0.35f, (t, d) => Bruit() * 0.6f * Mathf.Sin(t / d * Mathf.PI));
        // "Hi-hi-hi-hi" : 4 petits éclats aigus qui descendent
        clips[(int)Son.Rire] = Creer("Rire", 0.56f, (t, d) =>
        {
            int n = Mathf.FloorToInt(t / 0.14f);
            float u = (t - n * 0.14f) / 0.14f;
            return Sinus(980f - 90f * n + 40f * Mathf.Sin(t * 60f), t) * 0.6f * Mathf.Sin(Mathf.Clamp01(u / 0.7f) * Mathf.PI);
        });
        // "Ouille" : glissando tremblant vers le grave
        clips[(int)Son.Grimace] = Creer("Grimace", 0.4f, (t, d) =>
            Sinus(Mathf.Lerp(650f, 240f, t / d) + 30f * Mathf.Sin(t * 70f), t) * 0.7f * (1f - t / d));
        // Grognement : grave, granuleux
        clips[(int)Son.Grogne] = Creer("Grogne", 0.45f, (t, d) =>
            (Carre(85f + 10f * Mathf.Sin(t * 40f), t) * 0.35f + Bruit() * 0.15f) * Mathf.Sin(t / d * Mathf.PI));
        // Explosion : souffle de bruit + grosse basse
        clips[(int)Son.Explosion] = Creer("Explosion", 0.9f, (t, d) =>
            (Bruit() * 0.8f + Sinus(Mathf.Lerp(90f, 35f, t / d), t) * 0.6f) * Mathf.Pow(1f - t / d, 2f));
        // Bust : fracas puis "wouah-wouah" qui tombe
        clips[(int)Son.Bust] = Creer("Bust", 0.8f, (t, d) =>
            (t < 0.08f ? Bruit() * (1f - t / 0.08f) : 0f)
            + Carre(Mathf.Lerp(330f, 110f, t / d), t) * 0.3f * (0.6f + 0.4f * Mathf.Sin(t * 30f)) * (1f - t / d));
        // Égalité : deux notes identiques, neutres
        clips[(int)Son.Egalite] = Creer("Egalite", 0.4f, (t, d) =>
            Sinus(523f, t) * 0.5f * (t < 0.17f ? 1f - t / 0.17f : t > 0.2f ? 1f - (t - 0.2f) / 0.2f : 0f));
        // Fanfare : arpège montant puis accord tenu
        clips[(int)Son.Fanfare] = Creer("Fanfare", 1.1f, (t, d) =>
        {
            if (t < 0.4f) return Carre(t < 0.1f ? 523f : t < 0.2f ? 659f : t < 0.3f ? 784f : 1047f, t) * 0.25f;
            float k = 1f - (t - 0.4f) / (d - 0.4f);
            return (Sinus(523f, t) + Sinus(659f, t) + Sinus(784f, t) + Sinus(1047f, t)) * 0.2f * k;
        });
        // Refus : double buzz grave, court
        clips[(int)Son.Refus] = Creer("Refus", 0.26f, (t, d) => (t < 0.1f || t > 0.15f) ? Carre(150f, t) * 0.35f : 0f);

        // Claque : coup sec (bruit très court) + petit choc grave
        clips[(int)Son.Claque] = Creer("Claque", 0.3f, (t, d) =>
            (t < 0.03f ? Bruit() * (1f - t / 0.03f) : 0f) + Sinus(Mathf.Lerp(160f, 55f, t / d), t) * 0.7f * Mathf.Pow(1f - t / d, 3f));

        // Urgence : alerte d'arcade, trois appels pressés de plus en plus hauts puis une note tenue qui tremble
        clips[(int)Son.Urgence] = Creer("Urgence", 1.5f, (t, d) =>
        {
            const float pas = 0.09f, tenue = 12 * pas;
            if (t >= tenue) return Carre(t % 0.08f < 0.04f ? 1319f : 1175f, t) * 0.4f * (1f - (t - tenue) / (d - tenue));
            int n = Mathf.FloorToInt(t / pas);
            if (n % 4 == 3 || t - n * pas > pas * 0.8f) return 0f;   // trois notes piquées, un silence
            float hauteur = Mathf.Pow(2f, (n / 4) * 2f / 12f);       // chaque appel monte d'un ton
            return Carre((n % 4 == 2 ? 988f : 784f) * hauteur, t) * 0.4f;
        });
        // Tic : petit coup sec et aigu
        clips[(int)Son.Tic] = Creer("Tic", 0.06f, (t, d) => Sinus(1800f, t) * 0.7f * Mathf.Pow(1f - t / d, 3f));

        // Bruitages des créas (Assets/Art/Sons/<Nom>) : remplacent les sons générés
        foreach (Son s in System.Enum.GetValues(typeof(Son)))
        {
            AudioClip vrai = Art.Son(s.ToString().ToLowerInvariant());
            if (vrai != null) clips[(int)s] = vrai;
        }

        kick = Creer("Kick", 0.15f, (t, d) => Sinus(Mathf.Lerp(120f, 45f, t / d), t) * (1f - t / d));
        hat = Creer("Hat", 0.03f, (t, d) => Bruit() * 0.3f * (1f - t / d));
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    void Update()
    {
        if (Instance != this) return;   // une seule source de beat
        if (Musique.Joue) return;       // jamais en même temps que la musique (fondu de fin compris)
        Partie s = Partie.Active;
        if (s == null || !s.EnCours) return;
        if (Musique.Presente && !s.Entrainement) return;   // une vraie partie a la vraie musique

        // Chauffe de la machine de la scène en cours (les scènes s'appellent comme les machines : Slot, Roulette, Blackjack)
        float chaleur = s.Chaleur(SceneManager.GetActiveScene().name);
        bool finProche = s is GameSession g && g.TempsRestant < dureeFin;   // pas de fin à l'entraînement
        float bpm = bpmDepart + bpmParCranDeChauffe * chaleur + (finProche ? bpmBonusFin : 0f);

        bpm *= Musique.VitesseActuelle;   // Musique.Vitesse() agit aussi sur le beat

        // Beat provisoire : kick sur les temps, charleston entre deux
        float demiTemps = 30f / bpm;
        if (Time.time >= prochainTemps)
        {
            beat.PlayOneShot(temps % 2 == 0 ? kick : hat, volumeBeat * Musique.Attenuation * (s.Entrainement ? attenuationEntrainement : 1f));
            temps++;
            prochainTemps = Time.time + demiTemps;
        }
    }

    // --- Génération des sons ---

    delegate float Onde(float t, float duree);

    static AudioClip Creer(string nom, float duree, Onde onde)
    {
        int n = Mathf.CeilToInt(duree * Freq);
        float[] data = new float[n];
        for (int i = 0; i < n; i++) data[i] = Mathf.Clamp(onde(i / (float)Freq, duree), -1f, 1f);
        AudioClip c = AudioClip.Create(nom, n, 1, Freq, false);
        c.SetData(data, 0);
        return c;
    }

    static float Sinus(float f, float t) => Mathf.Sin(2f * Mathf.PI * f * t);
    static float Carre(float f, float t) => Sinus(f, t) >= 0f ? 1f : -1f;
    static float Bruit() => Random.value * 2f - 1f;
}
