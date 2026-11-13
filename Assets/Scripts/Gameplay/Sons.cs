using UnityEngine;
using UnityEngine.SceneManagement;

// Sons provisoires, générés par le code (aucun fichier audio nécessaire).
//   - Sons.Jouer(Son.Alerte) etc. depuis n'importe quel script.
//   - Un beat de fond dont le tempo monte avec la chauffe de la machine en cours,
//     et encore plus sur les 30 dernières secondes du chrono.
// Pour une vraie musique : mettre un fichier "Musique" dans un dossier Assets/Resources.
// Le beat est alors remplacé par cette musique, accélérée de la même façon (pitch).
// Créé automatiquement par GameSession, rien à poser dans les scènes.
public enum Son { Alerte, Clac, Gain, Perte, Pichenette, Efface }

public class Sons : MonoBehaviour
{
    public static Sons Instance { get; private set; }

    [Header("Tempo du beat")]
    public float bpmDepart = 100f;
    public float bpmParCranDeChauffe = 6f;
    public float bpmBonusFin = 30f;          // ajouté sur les dernières secondes
    public float dureeFin = 30f;
    [Range(0f, 1f)] public float volumeBeat = 0.35f;
    [Range(0f, 1f)] public float volumeEffets = 0.7f;

    const int Freq = 44100;
    AudioSource effets, beat, musique;
    AudioClip[] clips;
    AudioClip kick, hat;
    float prochainTemps;
    int temps;

    public static void Jouer(Son s)
    {
        if (Instance == null) return;
        Instance.effets.PlayOneShot(Instance.clips[(int)s], Instance.volumeEffets);
    }

    void Awake()
    {
        Instance = this;
        effets = gameObject.AddComponent<AudioSource>();
        beat = gameObject.AddComponent<AudioSource>();

        clips = new AudioClip[6];
        clips[(int)Son.Alerte] = Creer("Alerte", 0.25f, (t, d) => Carre(t < 0.12f ? 880f : 1320f, t) * 0.5f);
        clips[(int)Son.Clac] = Creer("Clac", 0.05f, (t, d) => Bruit() * (1f - t / d));
        clips[(int)Son.Gain] = Creer("Gain", 0.45f, (t, d) =>
            Sinus(t < 0.11f ? 523f : t < 0.22f ? 659f : t < 0.33f ? 784f : 1047f, t) * (1f - t / d));
        clips[(int)Son.Perte] = Creer("Perte", 0.5f, (t, d) => Carre(Mathf.Lerp(330f, 110f, t / d), t) * 0.4f * (1f - t / d));
        clips[(int)Son.Pichenette] = Creer("Pichenette", 0.3f, (t, d) => Sinus(Mathf.Lerp(200f, 900f, t / d), t) * (1f - t / d));
        clips[(int)Son.Efface] = Creer("Efface", 0.35f, (t, d) => Bruit() * 0.6f * Mathf.Sin(t / d * Mathf.PI));

        kick = Creer("Kick", 0.15f, (t, d) => Sinus(Mathf.Lerp(120f, 45f, t / d), t) * (1f - t / d));
        hat = Creer("Hat", 0.03f, (t, d) => Bruit() * 0.3f * (1f - t / d));

        AudioClip vraieMusique = Resources.Load<AudioClip>("Musique");
        if (vraieMusique != null)
        {
            musique = gameObject.AddComponent<AudioSource>();
            musique.clip = vraieMusique;
            musique.loop = true;
            musique.volume = volumeBeat;
            musique.Play();
        }
    }

    void Update()
    {
        GameSession s = GameSession.Instance;
        if (s == null || !s.EnCours)
        {
            if (musique != null) musique.pitch = 1f;
            return;
        }

        // Chauffe de la machine de la scène en cours (les scènes s'appellent comme les machines : Slot, Roulette, Blackjack)
        float chaleur = s.Chaleur(SceneManager.GetActiveScene().name);
        float bpm = bpmDepart + bpmParCranDeChauffe * chaleur + (s.TempsRestant < dureeFin ? bpmBonusFin : 0f);

        if (musique != null)
        {
            musique.pitch = bpm / bpmDepart;
            return;
        }

        // Beat provisoire : kick sur les temps, charleston entre deux
        float demiTemps = 30f / bpm;
        if (Time.time >= prochainTemps)
        {
            beat.PlayOneShot(temps % 2 == 0 ? kick : hat, volumeBeat);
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
