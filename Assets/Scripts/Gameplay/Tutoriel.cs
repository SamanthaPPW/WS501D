using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// =====================================================================================================
//  ENTRAÎNEMENT ET TUTORIEL : l'interface commune à tous les mini-jeux (blackjack, machine à sous, roue)
// =====================================================================================================
//
// Le mode entraînement est choisi dans le HUB (cube ENTRAÎNEMENT, voir CasinoCamera). Il vaut pour toute la
// salle et tous les mini-jeux jusqu'au retour au hub (B2 dans la salle) :
//   - aucune GameSession : pas de chrono de partie, jetons fictifs, rien n'est envoyé (borne, site) ;
//   - une PartieEntrainement persistante (DontDestroyOnLoad) qui remplace la GameSession ;
//   - une ambiance bleutée et un bandeau "ENTRAÎNEMENT" posés tout seuls dans chaque scène (AmbianceEntrainement).
//
// ---- 1. Lire la partie et savoir si on est en entraînement -------------------------------------------
//
//   Partie partie = Partie.Obtenir();       // au Start du mini-jeu, À LA PLACE de GameSession.Get() :
//                                           // l'entraînement s'il est actif, sinon la vraie partie (créée si besoin)
//   bool ent = Tutoriel.EnEntrainement;     // ou partie.Entrainement
//
//   Partie a tout ce qu'il faut : Jetons, Miser / MiserADette / Payer / Encaisser, Victoire / Defaite,
//   Multiplicateur, GainAvecEffets, Chauffer / Chaleur, la gomme (TailleGomme, GommeAAgi...), EnCours.
//   Ce qui n'existe qu'en vraie partie (TempsRestant, attaque du score...) : tester "partie is GameSession g".
//   Les trois mini-jeux sont adaptés. Pour un nouveau : ajouter sa scène dans CasinoCamera.scenesAvecEntrainement
//   (générateur BuildCasinoScene), sinon le hub refuse d'y entrer en entraînement.
//
// ---- 2. Ajouter des étapes de tutoriel -----------------------------------------------------------------
//
//   Tutoriel.Etape("slot.levier", "LE LEVIER", "Appuie pour lancer les rouleaux.",
//                  Picto.Bouton(1), Picto.Fleche, Picto.Texte("7 7 7"));
//
//   - N'affiche rien hors entraînement, ni si les tutoriels sont coupés (CasinoCamera > Réglages entraînement),
//     ni si cette clé a déjà été montrée pendant cet entraînement : on peut l'appeler sans précaution,
//     au moment exact où la mécanique arrive. Renvoie vrai si l'étape va être montrée.
//   - Le jeu est FIGÉ (Time.timeScale = 0) tant que l'étape est affichée, et les entrées sont bloquées
//     (AttractMode.EntreesBloquees est vrai : le tester avant de lire les boutons, comme pour l'attract mode).
//     B1 ferme l'étape ; le B1 qui la ferme n'arrive pas au jeu. Plusieurs étapes appelées ensemble
//     s'enchaînent dans l'ordre.
//   - Dans une coroutine, "yield return Tutoriel.Attendre();" attend que toutes les étapes soient fermées.
//   - Pictogrammes : Picto.Bouton(1|2|3), Picto.Joystick("▲"), Picto.Carte("A"), Picto.CarteEffacee,
//     Picto.CarteSpeciale(couleur, "★"), Picto.Gomme(colere 0..1), Picto.Jetons, Picto.Chrono, Picto.Chauffe,
//     Picto.Texte("21"), Picto.Fleche ("→").
//   - Tutoriel.DejaVu("cle") : vrai si l'étape a déjà été montrée (pour les enchaîner sur plusieurs tours).
//   - Tutoriel.Revoir(titre, texte, pictos...) : montre un écran même déjà vu (récapitulatif à la demande,
//     conseil qui dépend de la situation). Seulement en entraînement.
//
// ---- 3. Divers ---------------------------------------------------------------------------------------------
//
//   Tutoriel.Message("Texte", 2f)            : petit message en bas de l'écran (tous modes, sans figer le jeu).
//   Tutoriel.PlacerBandeau(ancre, position)  : déplace le bandeau "ENTRAÎNEMENT" s'il cache le HUD du mini-jeu
//                                              (ancre en 0..1 sur l'écran, position en pixels de 1920x1080).
//
// ---- 4. Tutoriel en CHAPITRES au choix (blackjack ; prévu pour la machine à sous et la roue) ---------------
//
//   Un mini-jeu découpe son tutoriel en chapitres. Chacun n'active QUE ses mécaniques (et celles des chapitres
//   d'avant), explique ce qui est nouveau, et se termine sur un petit objectif. Le menu est commun :
//
//   static readonly Chapitre[] chapitres =
//   {
//       new Chapitre("LES ROULEAUX", "Le levier, les symboles, les gains.", "Gagne 2 fois"),
//       new Chapitre("LA GOMME", "Elle efface un symbole : contre-la avec B3.", "Contre la gomme une fois"),
//       new Chapitre("PARTIE LIBRE", "Tout est activé, sans explications."),   // sans objectif : jamais coché
//   };
//
//   if (Tutoriel.ChapitresPossibles)                           // entraînement, tutoriels non coupés
//       Tutoriel.MenuChapitres("slot", "MACHINE À SOUS", chapitres, LancerChapitre, RetourSalle);
//
//   - Le menu : joystick ▲▼ pour choisir, B1 pour lancer, B2 pour revenir (callback "retour", ex. charger la salle).
//     Les entrées du jeu sont bloquées tant qu'il est ouvert (AttractMode.EntreesBloquees), le jeu n'est pas figé :
//     mettre le mini-jeu dans un état d'attente qui ne fait rien.
//   - B1 : les étapes déjà vues du jeu (clés "slot.xxx" de Tutoriel.Etape) sont OUBLIÉES, pour que le chapitre
//     les remontre s'il est rejoué ; un écran "CHAPITRE n" (titre + objectif) s'ouvre, puis LancerChapitre(index)
//     est appelé. Au mini-jeu de remettre sa partie à zéro (PartieEntrainement.RepartirAZero) et de n'activer
//     que les mécaniques du chapitre ; ses Tutoriel.Etape ne doivent se déclencher que dans le bon chapitre.
//   - Tutoriel.Objectif("Gagne 2 fois : 1 / 2") : petit cadre d'objectif affiché pendant le chapitre (null = masqué).
//     Tutoriel.PlacerObjectif(ancre, position, taille) s'il cache le HUD du mini-jeu.
//   - Objectif atteint : Tutoriel.TerminerChapitre("slot", index, chapitres[index]) coche le chapitre (pour toute
//     la session d'entraînement) et affiche "CHAPITRE TERMINÉ" ; puis "yield return Tutoriel.Attendre();" et
//     rouvrir le menu (MenuChapitres) : la sélection passe au premier chapitre pas encore terminé.
//   - Tutoriel.ChapitreFait("slot", index) : le chapitre est-il coché ?
//
// L'affichage est construit au premier appel, dans la scène courante (aucune référence à remplir).
public class Tutoriel : MonoBehaviour
{
    // ---------- API statique ----------

    public static bool EnEntrainement => PartieEntrainement.Instance != null;
    public static Partie PartieEnCours => Partie.Active;
    // Entraînement avec les tutoriels activés (CasinoCamera > Réglages entraînement) : chapitres possibles
    public static bool ChapitresPossibles => PartieEntrainement.Instance != null && PartieEntrainement.Instance.reglages.tutoriels;

    // Une étape est affichée (le jeu est figé)
    public static bool Ouvert => instance != null && instance.courante != null;
    // Le menu des chapitres est affiché
    public static bool MenuOuvert => instance != null && instance.menu != null;
    // Le jeu doit ignorer ses entrées : étape ou menu affiché, ou B1 qui l'a fermé pas encore relâché
    public static bool BloqueEntrees => instance != null && (instance.courante != null || instance.menu != null || instance.attendRelache);

    public static bool Etape(string cle, string titre, string texte, params Picto[] pictos)
    {
        PartieEntrainement p = PartieEntrainement.Instance;
        if (p == null || !p.reglages.tutoriels) return false;
        if (!p.PremiereVisite("tuto." + cle)) return false;
        Tutoriel t = Obtenir();
        t.file.Enqueue(new Donnees { titre = titre, texte = texte, pictos = pictos });
        if (t.courante == null) t.Ouvrir(t.file.Dequeue());   // figé tout de suite, pas à l'image suivante
        return true;
    }

    // Réaffiche un écran même déjà vu (récapitulatif demandé par le joueur, conseil qui dépend de la situation).
    // Seulement en entraînement, même si les étapes automatiques sont coupées.
    public static void Revoir(string titre, string texte, params Picto[] pictos)
    {
        if (PartieEntrainement.Instance == null) return;
        Tutoriel t = Obtenir();
        t.file.Enqueue(new Donnees { titre = titre, texte = texte, pictos = pictos });
        if (t.courante == null) t.Ouvrir(t.file.Dequeue());
    }

    public static bool DejaVu(string cle) => PartieEntrainement.Instance != null && PartieEntrainement.Instance.DejaVisite("tuto." + cle);

    public static IEnumerator Attendre()
    {
        while (instance != null && (instance.courante != null || instance.file.Count > 0)) yield return null;
    }

    public static void Message(string texte, float duree = 2f) => Obtenir().AfficherMessage(texte, duree);

    public static void PlacerBandeau(Vector2 ancre, Vector2 position) => AmbianceEntrainement.PlacerBandeau(ancre, position);

    // ---------- Chapitres (section 4 de l'en-tête) ----------

    static string CleChapitre(string jeu, int i) => $"chapitre.{jeu}.{i}";

    public static bool ChapitreFait(string jeu, int i) => PartieEntrainement.Instance != null && PartieEntrainement.Instance.DejaVisite(CleChapitre(jeu, i));

    public static void MenuChapitres(string jeu, string titreJeu, Chapitre[] chapitres, System.Action<int> lancer, System.Action retour)
    {
        if (PartieEntrainement.Instance == null || chapitres == null || chapitres.Length == 0) return;
        Tutoriel t = Obtenir();
        // Sélection : le premier chapitre (à objectif) pas encore terminé ; tous faits : le dernier
        int sel = chapitres.Length - 1;
        for (int i = 0; i < chapitres.Length; i++)
            if (chapitres[i].AObjectif && !ChapitreFait(jeu, i)) { sel = i; break; }
        t.OuvrirMenu(new Menu { jeu = jeu, titreJeu = titreJeu, chapitres = chapitres, lancer = lancer, retour = retour, sel = sel });
    }

    // Objectif atteint : le chapitre est coché pour la session d'entraînement, écran "CHAPITRE TERMINÉ"
    public static void TerminerChapitre(string jeu, int i, Chapitre c)
    {
        PartieEntrainement p = PartieEntrainement.Instance;
        if (p == null) return;
        p.PremiereVisite(CleChapitre(jeu, i));
        Objectif(null);
        Sons.Jouer(Son.Fanfare);
        Revoir("CHAPITRE TERMINÉ !",
               $"<b>{i + 1}. {c?.titre}</b>\n<size=85%>B1 : retour au menu des chapitres.</size>",
               Picto.Coche, Picto.Texte("BRAVO", new Color(0.49f, 1f, 0.6f)));
    }

    // Petit cadre d'objectif (pendant un chapitre) ; null ou vide = masqué
    public static void Objectif(string texte)
    {
        if (string.IsNullOrEmpty(texte)) { if (instance != null) instance.blocObjectif.SetActive(false); return; }
        Tutoriel t = Obtenir();
        t.txtObjectif.text = texte;
        t.blocObjectif.SetActive(t.menu == null);
    }

    // Déplace le cadre d'objectif (ancre en 0..1 sur l'écran, position et taille en pixels de 1920x1080)
    public static void PlacerObjectif(Vector2 ancre, Vector2 position, Vector2 taille)
    {
        Tutoriel t = Obtenir();
        RectTransform rt = t.blocObjectif.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = ancre;
        rt.anchoredPosition = position;
        rt.sizeDelta = taille;
        for (int i = 0; i < rt.childCount; i++)
        {
            RectTransform c = (RectTransform)rt.GetChild(i);
            c.sizeDelta = taille - (c.name == "Fond" ? new Vector2(10f, 10f) : c.name == "Texte" ? new Vector2(30f, 20f) : Vector2.zero);
        }
    }

    // ---------- Réglages d'affichage (l'objet est créé en jeu : valeurs par défaut) ----------

    public string bouton = "P1_B1";
    public string boutonRetour = "P1_B2";
    public string axeVertical = "P1_Vertical";
    public float delaiAvantB1 = 0.45f;       // évite de fermer l'étape avec un appui déjà en cours
    public int ordreCanvas = 800;            // sous l'attract mode (900), au-dessus du jeu
    public Color couleurCadre = new Color(0.37f, 0.89f, 1f);
    public Color couleurFond = new Color(0.05f, 0.07f, 0.12f, 0.97f);
    public Color couleurTitre = new Color(0.95f, 0.80f, 0.30f);
    public Color couleurTexte = new Color(0.95f, 0.91f, 0.85f);

    public Color couleurSelection = new Color(0.37f, 0.89f, 1f);
    public Color couleurLigne = new Color(0.12f, 0.15f, 0.22f);

    class Donnees { public string titre, texte; public Picto[] pictos; }
    class Menu
    {
        public string jeu, titreJeu;
        public Chapitre[] chapitres;
        public System.Action<int> lancer;
        public System.Action retour;
        public int sel;
        public float ouvertA;
    }

    static Tutoriel instance;
    readonly Queue<Donnees> file = new Queue<Donnees>();
    Donnees courante;
    Menu menu;
    bool attendRelache, fige, joystickRelache = true;
    float ouverteA, echelleAvant = 1f;

    GameObject racine, voile, panneau, blocMessage, blocObjectif, panneauMenu;
    TextMeshProUGUI txtTitre, txtTexte, txtMessage, txtObjectif, txtMenuTitre, txtMenuResume;
    RectTransform rangee, rtB1, listeMenu;
    readonly List<Image> fondsLignes = new List<Image>();
    readonly List<TextMeshProUGUI> textesLignes = new List<TextMeshProUGUI>();
    Coroutine routineMessage;

    static Tutoriel Obtenir()
    {
        if (instance == null) new GameObject("Tutoriel").AddComponent<Tutoriel>();   // dans la scène courante
        return instance;
    }

    void Awake()
    {
        instance = this;
        Construire();
    }

    void OnDestroy()
    {
        if (fige) Time.timeScale = echelleAvant > 0f ? echelleAvant : 1f;   // jamais de jeu figé après un changement de scène
        if (instance == this) instance = null;
    }

    void Update()
    {
        float t = Time.unscaledTime;
        if (courante == null)
        {
            if (file.Count > 0) { Ouvrir(file.Dequeue()); return; }
            if (menu != null) { UpdateMenu(t); return; }
            if (attendRelache && !Input.GetButton(bouton)) attendRelache = false;
            return;
        }

        // B1 qui pulse
        rtB1.localScale = Vector3.one * (1f + 0.12f * Mathf.Abs(Mathf.Sin(t * 4f)));
        // Arrivée du panneau (temps réel : le jeu est figé)
        float k = Mathf.Clamp01((t - ouverteA) / 0.22f);
        panneau.transform.localScale = Vector3.one * Mathf.Lerp(0.6f, 1f, 1f - (1f - k) * (1f - k));

        bool demo = AttractMode.DemoAffichee;   // la démonstration passe par-dessus : B1 ne compte pas
        if (!demo && t - ouverteA >= delaiAvantB1 && Input.GetButtonDown(bouton))
        {
            Sons.Jouer(Son.Clac);
            courante = null;
            attendRelache = true;   // le B1 qui ferme n'arrive pas au jeu
            if (file.Count > 0) Ouvrir(file.Dequeue());
            else Fermer();
        }
    }

    void Ouvrir(Donnees d)
    {
        courante = d;
        if (!fige)
        {
            echelleAvant = Time.timeScale;
            Time.timeScale = 0f;
            fige = true;
        }
        ouverteA = Time.unscaledTime;
        txtTitre.text = d.titre ?? "";
        txtTexte.text = d.texte ?? "";
        for (int i = rangee.childCount - 1; i >= 0; i--) Destroy(rangee.GetChild(i).gameObject);
        if (d.pictos != null)
            foreach (Picto p in d.pictos) Dessiner(p, rangee);
        racine.SetActive(true);
        voile.SetActive(true);
        panneau.SetActive(true);
        Sons.Jouer(Son.Claque);
    }

    void Fermer()
    {
        voile.SetActive(false);
        panneau.SetActive(false);
        if (fige) { Time.timeScale = echelleAvant > 0f ? echelleAvant : 1f; fige = false; }
    }

    // ---------- Menu des chapitres ----------

    void OuvrirMenu(Menu m)
    {
        menu = m;
        m.ouvertA = Time.unscaledTime;
        joystickRelache = false;   // le joystick déjà poussé à l'ouverture ne compte pas
        blocObjectif.SetActive(false);
        ConstruireMenu(m);
        racine.SetActive(true);
        voile.SetActive(true);
        panneauMenu.SetActive(true);
        RafraichirMenu();
        Sons.Jouer(Son.Claque);
    }

    void FermerMenu()
    {
        menu = null;
        panneauMenu.SetActive(false);
        if (courante == null) voile.SetActive(false);
    }

    void UpdateMenu(float t)
    {
        if (AttractMode.DemoAffichee) return;   // la démonstration passe par-dessus
        float y = Input.GetAxisRaw(axeVertical);
        if (Mathf.Abs(y) < 0.5f) joystickRelache = true;
        else if (joystickRelache)
        {
            joystickRelache = false;
            int n = menu.chapitres.Length;
            menu.sel = (menu.sel + (y > 0f ? -1 : 1) + n) % n;   // ▲ : chapitre du dessus
            Sons.Jouer(Son.Clac);
            RafraichirMenu();
        }
        // Pulsation du chapitre choisi
        if (menu.sel < fondsLignes.Count)
            fondsLignes[menu.sel].transform.parent.localScale = Vector3.one * (1f + 0.025f * Mathf.Sin(t * 5f));

        if (t - menu.ouvertA < delaiAvantB1) return;   // le B1 / B2 qui a ouvert le menu ne compte pas
        if (Input.GetButtonDown(bouton))
        {
            Menu m = menu;
            FermerMenu();
            attendRelache = true;   // le B1 qui lance n'arrive pas au jeu
            Sons.Jouer(Son.Claque);
            // Le chapitre remontre ses explications, même déjà vues
            PartieEntrainement.Instance?.OublierVisites("tuto." + m.jeu + ".");
            Chapitre c = m.chapitres[m.sel];
            Revoir($"CHAPITRE {m.sel + 1}", c.AObjectif ? $"<b>{c.titre}</b>\n<color=#F2CC4E>Objectif : {c.objectif}</color>" : $"<b>{c.titre}</b>\n{c.resume}",
                   Picto.Texte((m.sel + 1).ToString(), couleurTitre));
            m.lancer?.Invoke(m.sel);
        }
        else if (Input.GetButtonDown(boutonRetour))
        {
            Menu m = menu;
            FermerMenu();
            Sons.Jouer(Son.Clac);
            m.retour?.Invoke();
        }
    }

    void RafraichirMenu()
    {
        for (int i = 0; i < fondsLignes.Count; i++)
        {
            bool choisi = i == menu.sel;
            fondsLignes[i].color = choisi ? couleurSelection : couleurLigne;
            textesLignes[i].color = choisi ? new Color(0.05f, 0.07f, 0.12f) : couleurTexte;
            fondsLignes[i].transform.parent.localScale = Vector3.one;
        }
        Chapitre c = menu.chapitres[menu.sel];
        txtMenuResume.text = c.resume + (c.AObjectif ? $"\n<color=#F2CC4E>Objectif : {c.objectif}</color>" : "");
    }

    // Reconstruit les lignes (le nombre de chapitres dépend du jeu)
    void ConstruireMenu(Menu m)
    {
        for (int i = listeMenu.childCount - 1; i >= 0; i--) Destroy(listeMenu.GetChild(i).gameObject);
        fondsLignes.Clear();
        textesLignes.Clear();
        int n = m.chapitres.Length;
        const float pas = 100f;
        float hListe = n * pas;
        RectTransform p = (RectTransform)panneauMenu.transform;
        p.sizeDelta = new Vector2(1240f, hListe + 420f);
        for (int i = 0; i < p.childCount; i++)
            if (p.GetChild(i).name == "Cadre" || p.GetChild(i).name == "Fond")
                ((RectTransform)p.GetChild(i)).sizeDelta = p.sizeDelta - (p.GetChild(i).name == "Fond" ? new Vector2(12f, 12f) : Vector2.zero);
        float haut = p.sizeDelta.y / 2f;
        txtMenuTitre.rectTransform.anchoredPosition = new Vector2(0f, haut - 75f);
        txtMenuTitre.text = $"{m.titreJeu} : CHOISIS UN CHAPITRE";
        listeMenu.anchoredPosition = new Vector2(0f, haut - 150f - hListe / 2f);
        listeMenu.sizeDelta = new Vector2(1120f, hListe);
        txtMenuResume.rectTransform.anchoredPosition = new Vector2(0f, -haut + 150f);
        ((RectTransform)p.Find("Commandes")).anchoredPosition = new Vector2(0f, -haut + 50f);

        for (int i = 0; i < n; i++)
        {
            Chapitre c = m.chapitres[i];
            RectTransform l = Ui.Groupe("Chapitre " + (i + 1), listeMenu, new Vector2(0f, hListe / 2f - pas / 2f - i * pas), new Vector2(1100f, pas - 12f));
            fondsLignes.Add(Ui.Forme("Fond", l, Vector2.zero, l.sizeDelta, couleurLigne, Ui.Arrondi));
            // Case à cocher (les chapitres sans objectif n'en ont pas)
            if (c.AObjectif)
            {
                RectTransform caseG = Ui.Groupe("Case", l, new Vector2(-490f, 0f), new Vector2(64f, 64f));
                Picto.DessinerCoche(caseG, 64f, ChapitreFait(m.jeu, i));
            }
            TextMeshProUGUI t = Ui.Texte("Titre", l, new Vector2(40f, 0f), new Vector2(940f, pas - 24f), $"{i + 1}.  {c.titre}", 46f, couleurTexte);
            t.alignment = TextAlignmentOptions.Left;
            textesLignes.Add(t);
        }
    }

    void AfficherMessage(string texte, float duree)
    {
        if (routineMessage != null) StopCoroutine(routineMessage);
        routineMessage = StartCoroutine(RoutineMessage(texte, duree));
    }

    IEnumerator RoutineMessage(string texte, float duree)
    {
        racine.SetActive(true);
        txtMessage.text = texte;
        blocMessage.SetActive(true);
        Transform tr = blocMessage.transform;
        for (float t = 0f; t < 0.18f; t += Time.unscaledDeltaTime) { tr.localScale = Vector3.one * Mathf.Lerp(0.5f, 1.08f, t / 0.18f); yield return null; }
        tr.localScale = Vector3.one;
        yield return new WaitForSecondsRealtime(duree);
        blocMessage.SetActive(false);
        routineMessage = null;
    }

    // ---------- Construction ----------

    void Construire()
    {
        racine = new GameObject("Tutoriel (affichage)", typeof(RectTransform));
        racine.transform.SetParent(transform, false);
        Canvas canvas = racine.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = ordreCanvas;
        CanvasScaler scaler = racine.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = 0.5f;
        Transform r = racine.transform;

        // Cadre d'objectif d'un chapitre (sous le voile : il s'assombrit avec le jeu pendant une étape)
        RectTransform o = Ui.Groupe("Objectif", r, Vector2.zero, new Vector2(700f, 110f));
        blocObjectif = o.gameObject;
        Ui.Forme("Cadre", o, Vector2.zero, o.sizeDelta, couleurTitre, Ui.Arrondi);
        Ui.Forme("Fond", o, Vector2.zero, o.sizeDelta - new Vector2(10f, 10f), couleurFond, Ui.Arrondi);
        txtObjectif = Ui.Texte("Texte", o, Vector2.zero, o.sizeDelta - new Vector2(30f, 20f), "", 34f, couleurTexte);
        txtObjectif.fontStyle = FontStyles.Normal;
        o.anchorMin = o.anchorMax = o.pivot = new Vector2(0.5f, 1f);   // par défaut : en haut, au centre
        o.anchoredPosition = new Vector2(0f, -90f);

        // Voile léger : on voit le jeu figé derrière
        voile = Ui.Plein("Voile", r, new Color(0f, 0f, 0f, 0.45f)).gameObject;

        RectTransform p = Ui.Groupe("Panneau", r, new Vector2(0f, 40f), new Vector2(1180f, 560f));
        panneau = p.gameObject;
        Ui.Forme("Cadre", p, Vector2.zero, p.sizeDelta, couleurCadre, Ui.Arrondi);
        Ui.Forme("Fond", p, Vector2.zero, p.sizeDelta - new Vector2(12f, 12f), couleurFond, Ui.Arrondi);
        txtTitre = Ui.Texte("Titre", p, new Vector2(0f, 205f), new Vector2(1100f, 100f), "", 76f, couleurTitre);
        rangee = Ui.Groupe("Pictos", p, new Vector2(0f, 45f), new Vector2(1100f, 190f));
        HorizontalLayoutGroup h = rangee.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.childAlignment = TextAnchor.MiddleCenter;
        h.spacing = 26f;
        h.childControlWidth = h.childControlHeight = false;
        h.childForceExpandWidth = h.childForceExpandHeight = false;
        txtTexte = Ui.Texte("Texte", p, new Vector2(-60f, -150f), new Vector2(940f, 170f), "", 46f, couleurTexte);
        txtTexte.fontStyle = FontStyles.Normal;
        rtB1 = Ui.Groupe("Continuer", p, new Vector2(500f, -205f), new Vector2(110f, 110f));
        Picto.DessinerBouton(rtB1, 1, 96f);

        // Message court (Tutoriel.Message), en bas
        RectTransform m = Ui.Groupe("Message", r, new Vector2(0f, -360f), new Vector2(1300f, 110f));
        blocMessage = m.gameObject;
        Ui.Forme("Cadre", m, Vector2.zero, m.sizeDelta, new Color(1f, 0.45f, 0.45f), Ui.Arrondi);
        Ui.Forme("Fond", m, Vector2.zero, m.sizeDelta - new Vector2(10f, 10f), new Color(0.08f, 0.03f, 0.04f, 0.96f), Ui.Arrondi);
        txtMessage = Ui.Texte("Texte", m, Vector2.zero, m.sizeDelta - new Vector2(40f, 20f), "", 50f, Color.white);

        // Menu des chapitres (lignes construites à l'ouverture, selon le jeu)
        RectTransform mp = Ui.Groupe("Menu chapitres", r, Vector2.zero, new Vector2(1240f, 920f));
        panneauMenu = mp.gameObject;
        Ui.Forme("Cadre", mp, Vector2.zero, mp.sizeDelta, couleurCadre, Ui.Arrondi);
        Ui.Forme("Fond", mp, Vector2.zero, mp.sizeDelta - new Vector2(12f, 12f), couleurFond, Ui.Arrondi);
        txtMenuTitre = Ui.Texte("Titre", mp, Vector2.zero, new Vector2(1160f, 90f), "", 64f, couleurTitre);
        listeMenu = Ui.Groupe("Chapitres", mp, Vector2.zero, new Vector2(1120f, 500f));
        txtMenuResume = Ui.Texte("Résumé", mp, Vector2.zero, new Vector2(1120f, 110f), "", 38f, couleurTexte);
        txtMenuResume.fontStyle = FontStyles.Normal;
        TextMeshProUGUI cmd = Ui.Texte("Commandes", mp, Vector2.zero, new Vector2(1160f, 60f),
            "<color=#5FE3FF>▲▼</color> choisir     ·     <color=#33C04D>B1</color> lancer     ·     <color=#D93333>B2</color> retour à la salle", 36f, couleurTexte);
        cmd.fontStyle = FontStyles.Normal;

        voile.SetActive(false);
        panneau.SetActive(false);
        blocMessage.SetActive(false);
        blocObjectif.SetActive(false);
        panneauMenu.SetActive(false);
    }

    static void Dessiner(Picto p, RectTransform parent)
    {
        RectTransform g = Ui.Groupe(p.sorte.ToString(), parent, Vector2.zero, new Vector2(p.Largeur, 170f));
        p.Dessiner(g);
    }
}

// Un pictogramme d'étape de tutoriel (formes simples, comme les icônes des commandes du blackjack)
public struct Picto
{
    public enum Sorte { Bouton, Joystick, Carte, Gomme, Jetons, Chrono, Chauffe, Texte, Coche }
    public Sorte sorte;
    public string texte;
    public Color fond, encre;
    public float valeur;

    static readonly Color creme = new Color(0.95f, 0.91f, 0.85f), cyan = new Color(0.37f, 0.89f, 1f);
    static readonly Color[] couleursBoutons = { new Color(0.20f, 0.75f, 0.30f), new Color(0.85f, 0.20f, 0.20f), new Color(0.20f, 0.45f, 0.90f) };

    public static Picto Bouton(int n) => new Picto { sorte = Sorte.Bouton, valeur = Mathf.Clamp(n, 1, 3) };
    public static Picto Joystick(string fleches) => new Picto { sorte = Sorte.Joystick, texte = fleches };
    public static Picto Carte(string signe) => new Picto { sorte = Sorte.Carte, texte = signe, fond = creme, encre = new Color(0.08f, 0.08f, 0.08f) };
    public static Picto Carte(string signe, Color encre) => new Picto { sorte = Sorte.Carte, texte = signe, fond = creme, encre = encre };
    public static Picto CarteEffacee => new Picto { sorte = Sorte.Carte, texte = "", fond = new Color(0.55f, 0.55f, 0.57f), encre = Color.black };   // vierge et grisée
    public static Picto CarteDos => new Picto { sorte = Sorte.Carte, texte = "?", fond = new Color(0.50f, 0.06f, 0.10f), encre = new Color(0.95f, 0.80f, 0.30f) };
    public static Picto CarteSpeciale(Color fond, string signe) => new Picto { sorte = Sorte.Carte, texte = signe, fond = fond, encre = new Color(0.08f, 0.08f, 0.08f) };
    public static Picto Gomme(float colere = 0f) => new Picto { sorte = Sorte.Gomme, valeur = Mathf.Clamp01(colere) };
    public static Picto Jetons => new Picto { sorte = Sorte.Jetons };
    public static Picto Chrono => new Picto { sorte = Sorte.Chrono };
    public static Picto Chauffe => new Picto { sorte = Sorte.Chauffe };
    public static Picto Texte(string t) => new Picto { sorte = Sorte.Texte, texte = t, encre = creme };
    public static Picto Texte(string t, Color c) => new Picto { sorte = Sorte.Texte, texte = t, encre = c };
    public static Picto Fleche => Texte("→", cyan);
    public static Picto Coche => new Picto { sorte = Sorte.Coche };   // case cochée verte (chapitre terminé)

    public float Largeur
    {
        get
        {
            switch (sorte)
            {
                case Sorte.Carte: return 112f;
                case Sorte.Gomme: return 110f;
                case Sorte.Chrono: case Sorte.Chauffe: return 260f;
                case Sorte.Texte: return Mathf.Max(70f, 46f * (texte ?? "").Length);
                default: return 150f;
            }
        }
    }

    public void Dessiner(RectTransform g)
    {
        switch (sorte)
        {
            case Sorte.Bouton: DessinerBouton(g, (int)valeur, 130f); break;
            case Sorte.Joystick:
                Ui.Forme("Socle", g, new Vector2(0f, -38f), new Vector2(120f, 45f), new Color(0.25f, 0.25f, 0.28f), Ui.Rond);
                Ui.Forme("Manche", g, new Vector2(0f, -8f), new Vector2(15f, 60f), new Color(0.55f, 0.55f, 0.6f), null);
                Ui.Forme("Boule", g, new Vector2(0f, 27f), Vector2.one * 52f, couleursBoutons[1], Ui.Rond);
                Ui.Texte("Flèches", g, new Vector2(0f, 27f), new Vector2(150f, 150f), texte, 40f, cyan);
                break;
            case Sorte.Carte:
                Ui.Forme("Carte", g, Vector2.zero, new Vector2(105f, 150f), fond, Ui.Arrondi);
                if (!string.IsNullOrEmpty(texte)) Ui.Texte("Signe", g, Vector2.zero, new Vector2(100f, 140f), texte, 70f, encre);
                break;
            case Sorte.Gomme: DessinerGomme(g, 150f, valeur); break;
            case Sorte.Jetons:
                Color[] c = { new Color(0.80f, 0.12f, 0.12f), new Color(0.15f, 0.35f, 0.85f), new Color(0.10f, 0.55f, 0.25f) };
                for (int i = 0; i < 3; i++)
                {
                    Ui.Forme("Jeton", g, new Vector2(0f, -36f + i * 26f), new Vector2(100f, 38f), Color.Lerp(c[i], Color.black, 0.3f), Ui.Rond);
                    Ui.Forme("Dessus", g, new Vector2(0f, -32f + i * 26f), new Vector2(100f, 32f), c[i], Ui.Rond);
                }
                break;
            case Sorte.Chrono:
                Ui.Forme("Fond", g, Vector2.zero, new Vector2(250f, 64f), new Color(0.03f, 0.02f, 0.02f, 0.9f), Ui.Arrondi);
                Ui.Texte("Temps", g, new Vector2(-75f, 0f), new Vector2(90f, 56f), "3 s", 34f, Color.white);
                Ui.Forme("Barre fond", g, new Vector2(45f, 0f), new Vector2(140f, 22f), new Color(0.18f, 0.18f, 0.18f), null);
                Ui.Forme("Barre", g, new Vector2(10f, 0f), new Vector2(70f, 22f), new Color(0.95f, 0.80f, 0.30f), null);
                break;
            case Sorte.Chauffe:
                Ui.Forme("Fond", g, Vector2.zero, new Vector2(250f, 44f), new Color(0.18f, 0.18f, 0.18f), null);
                for (int i = 0; i < 5; i++)
                    Ui.Forme("Cran", g, new Vector2(-100f + i * 50f, 0f), new Vector2(44f, 36f),
                             Color.Lerp(new Color(0.4f, 0.85f, 0.4f), new Color(1f, 0.15f, 0.1f), i / 4f), null);
                Ui.Forme("Flamme", g, new Vector2(100f, 40f), new Vector2(26f, 34f), new Color(1f, 0.55f, 0.1f), null, 45f);
                break;
            case Sorte.Coche: DessinerCoche(g, 130f, true); break;
            default:
                Ui.Texte("Texte", g, Vector2.zero, new Vector2(Largeur, 150f), texte, 96f, encre);
                break;
        }
    }

    // Case à cocher dessinée (pas de glyphe : la police n'a pas forcément "✓")
    public static void DessinerCoche(RectTransform g, float d, bool cochee)
    {
        Color vert = new Color(0.30f, 0.85f, 0.42f);
        Ui.Forme("Bord", g, Vector2.zero, Vector2.one * d, cochee ? vert : new Color(0.45f, 0.48f, 0.55f), Ui.Arrondi);
        Ui.Forme("Dedans", g, Vector2.zero, Vector2.one * d * 0.8f, cochee ? vert : new Color(0.05f, 0.07f, 0.12f), Ui.Arrondi);
        if (!cochee) return;
        Color encre = new Color(0.05f, 0.12f, 0.06f);
        Ui.Forme("Petit trait", g, new Vector2(-d * 0.17f, -d * 0.04f), new Vector2(d * 0.3f, d * 0.12f), encre, null, -45f);
        Ui.Forme("Grand trait", g, new Vector2(d * 0.12f, d * 0.03f), new Vector2(d * 0.55f, d * 0.12f), encre, null, 45f);
    }

    public static void DessinerBouton(RectTransform g, int n, float d)
    {
        Color c = couleursBoutons[Mathf.Clamp(n, 1, 3) - 1];
        Ui.Forme("Bord", g, Vector2.zero, Vector2.one * d, Color.Lerp(c, Color.black, 0.45f), Ui.Rond);
        Ui.Forme("Dessus", g, new Vector2(0f, d * 0.04f), Vector2.one * d * 0.84f, c, Ui.Rond);
        Ui.Texte("Nom", g, new Vector2(0f, d * 0.04f), Vector2.one * d, "B" + n, d * 0.36f, Color.white);
    }

    static void DessinerGomme(RectTransform g, float h, float colere)
    {
        Color rose = new Color(1f, 0.65f, 0.78f), sombre = new Color(0.12f, 0.05f, 0.06f);
        Ui.Forme("Corps", g, Vector2.zero, new Vector2(h * 0.62f, h), Color.Lerp(rose, new Color(1f, 0.15f, 0.15f), colere), Ui.Arrondi);
        Ui.Forme("Bande", g, new Vector2(0f, -h * 0.3f), new Vector2(h * 0.64f, h * 0.2f), new Color(0.2f, 0.35f, 0.85f), null);
        for (int s = -1; s <= 1; s += 2)
        {
            Ui.Forme("Oeil", g, new Vector2(s * h * 0.13f, h * 0.17f), Vector2.one * h * 0.17f, Color.white, Ui.Rond);
            Ui.Forme("Pupille", g, new Vector2(s * h * 0.13f - h * 0.025f, h * 0.15f), Vector2.one * h * 0.08f, sombre, Ui.Rond);
            Ui.Forme("Sourcil", g, new Vector2(s * h * 0.13f, h * 0.31f), new Vector2(h * 0.2f, h * 0.035f), sombre, null,
                     s * Mathf.Lerp(-14f, 28f, colere));
        }
        Ui.Forme("Bouche", g, new Vector2(0f, h * 0.01f), new Vector2(h * 0.26f, h * Mathf.Lerp(0.04f, 0.1f, colere)), sombre, null, Mathf.Lerp(-12f, 0f, colere));
    }
}

// Petits outils d'interface construite en jeu (tutoriel, bandeau d'entraînement)
public static class Ui
{
    // Sprites intégrés de Unity, transmis par l'attract mode (présent dans chaque scène) ; sinon formes carrées
    public static Sprite Rond => AttractMode.SpriteRondPartage;
    public static Sprite Arrondi => AttractMode.SpriteArrondiPartage;

    public static RectTransform Groupe(string nom, Transform parent, Vector2 pos, Vector2 taille)
    {
        RectTransform rt = new GameObject(nom, typeof(RectTransform)).GetComponent<RectTransform>();
        rt.SetParent(parent, false);
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = taille;
        return rt;
    }

    public static Image Forme(string nom, Transform parent, Vector2 pos, Vector2 taille, Color couleur, Sprite sprite, float angle = 0f)
    {
        Image i = Groupe(nom, parent, pos, taille).gameObject.AddComponent<Image>();
        i.color = couleur;
        i.raycastTarget = false;
        if (sprite != null)
        {
            i.sprite = sprite;
            i.type = sprite == Arrondi ? Image.Type.Sliced : Image.Type.Simple;
        }
        i.rectTransform.localRotation = Quaternion.Euler(0f, 0f, angle);
        return i;
    }

    public static Image Plein(string nom, Transform parent, Color couleur)
    {
        Image i = Forme(nom, parent, Vector2.zero, Vector2.zero, couleur, null);
        i.rectTransform.anchorMin = Vector2.zero;
        i.rectTransform.anchorMax = Vector2.one;
        return i;
    }

    public static TextMeshProUGUI Texte(string nom, Transform parent, Vector2 pos, Vector2 taille, string contenu, float police, Color couleur)
    {
        TextMeshProUGUI t = Groupe(nom, parent, pos, taille).gameObject.AddComponent<TextMeshProUGUI>();
        if (AttractMode.PolicePartagee != null) t.font = AttractMode.PolicePartagee;
        t.text = contenu;
        t.fontSize = police;
        t.enableAutoSizing = true;   // ne déborde jamais de sa case
        t.fontSizeMax = police;
        t.fontSizeMin = police * 0.4f;
        t.fontStyle = FontStyles.Bold;
        t.alignment = TextAlignmentOptions.Center;
        t.color = couleur;
        t.richText = true;
        t.raycastTarget = false;
        return t;
    }
}

// Un chapitre du tutoriel d'un mini-jeu (voir Tutoriel.MenuChapitres, section 4 de l'en-tête de Tutoriel)
public class Chapitre
{
    public string titre;      // "LE BLACKJACK CLASSIQUE" : la ligne du menu
    public string resume;     // une phrase sous la liste quand le chapitre est choisi
    public string objectif;   // "Gagne 2 mains" ; vide = pas d'objectif (partie libre : jamais coché)

    public Chapitre(string titre, string resume, string objectif = null)
    {
        this.titre = titre;
        this.resume = resume;
        this.objectif = objectif;
    }

    public bool AObjectif => !string.IsNullOrEmpty(objectif);
}
