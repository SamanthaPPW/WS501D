using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

// TUTORIEL EN BOÎTE DE DIALOGUE « TUTO <NOM DU JEU> » : quelques écrans courts, la 1re fois qu'on arrive sur un jeu
// dans la partie, en BAS de l'écran (le jeu reste visible au-dessus), comme un personnage qui parle dans un jeu vidéo.
//   TutoBande.Lancer("roulette");             // rien si déjà vu dans cette partie (clé "tuto.roulette")
//   yield return TutoBande.Attendre();         // dans une coroutine : attend qu'il soit fermé
// Textes : Assets/Resources/Tuto/tutos.json (un bloc par jeu : titre, écrans, commandes du dernier écran).
// Mise en page (1920 x 1080) : bande pleine largeur collée au bas (HauteurBande, moins de 28 % de l'écran), titre
// « TUTO <JEU> » posé sur son bord haut à gauche, croupier en bas à droite (il dépasse au-dessus de la bande),
// léger dégradé sombre derrière. Pas de voile sur la scène.
// Images (Assets/Art/Tuto, voir LISEZMOI) : <jeu>.png est l'image complète de la créa (titre + bande + perso) ;
// le jeu en DÉCOUPE les trois morceaux (mêmes texture et atlas, rien de plus en mémoire). perso_<jeu>.png, s'il
// existe, remplace le perso découpé. Sans image : bande orange, titre et perso provisoires dessinés.
//   - texte qui s'écrit (machine à écrire), 2 lignes au plus : un texte trop long est découpé en plusieurs écrans ;
//   - B1 = écran suivant (le 1er appui finit d'écrire le texte) ; B1 maintenu dureeAppuiLong (1 s) = tout passer ;
//   - le dernier écran montre les boutons du jeu avec les icônes des commandes (Picto, voir Tutoriel.cs) ;
//   - animation très discrète (sinus sur les RectTransform) : la bande respire, le croupier se balance et rebondit
//     à chaque nouvel écran.
// Pendant la bande : jeu figé (Time.timeScale = 0, donc chrono de partie en pause) et entrées du jeu bloquées
// (AttractMode.EntreesBloquees), jusqu'au relâchement du B1 qui l'a fermée.
public class TutoBande : MonoBehaviour
{
    // ---------- Données (tutos.json) ----------

    [System.Serializable]
    public class Commande
    {
        public string touche = "B1";   // B1, B2, B3 ou joystick
        public string fleches = "◄ ►"; // pour le joystick
        public string texte = "";
    }

    [System.Serializable]
    public class Jeu
    {
        public string jeu, titre;
        public string[] ecrans;
        public Commande[] commandes;
    }

    [System.Serializable]
    class Fichier
    {
        public float vitesseTexte = 45f;     // lettres par seconde
        public float dureeAppuiLong = 1f;
        public Jeu[] jeux;
    }

    static Fichier donnees;

    static Fichier Donnees
    {
        get
        {
            if (donnees != null) return donnees;
            TextAsset t = Resources.Load<TextAsset>("Tuto/tutos");
            if (t != null)
            {
                try { donnees = JsonUtility.FromJson<Fichier>(t.text); }
                catch (System.Exception e) { Debug.LogWarning("TutoBande : tutos.json illisible (" + e.Message + ")"); }
            }
            else Debug.LogWarning("TutoBande : Resources/Tuto/tutos.json absent");
            if (donnees == null) donnees = new Fichier { jeux = new Jeu[0] };
            return donnees;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Oublier() { donnees = null; instance = null; }

    // ---------- API ----------

    static TutoBande instance;

    public static bool Ouvert => instance != null && instance.jeu != null;
    // Le jeu ignore ses entrées : bande ouverte, ou B1 qui l'a fermée pas encore relâché
    public static bool BloqueEntrees => instance != null && (instance.jeu != null || instance.attendRelache);

    // Ouvre la bande du jeu si c'est sa 1re visite dans la partie. Rend vrai si elle s'ouvre.
    public static bool Lancer(string cleJeu)
    {
        Partie p = Partie.Active;
        if (p == null || !p.PremiereVisite("tuto." + cleJeu)) return false;
        Jeu j = System.Array.Find(Donnees.jeux ?? new Jeu[0], x => x != null && x.jeu == cleJeu);
        if (j == null) { Debug.LogWarning("TutoBande : pas de tuto « " + cleJeu + " » dans tutos.json"); return false; }
        if (instance == null) new GameObject("Tuto bande").AddComponent<TutoBande>();   // dans la scène courante
        instance.Ouvrir(j);
        return true;
    }

    public static IEnumerator Attendre()
    {
        while (Ouvert) yield return null;
    }

    // ---------- Fonctionnement ----------

    const string bouton = "P1_B1";
    static readonly Color Noir = new Color(0.06f, 0.04f, 0.03f);

    Jeu jeu;
    readonly List<string> pages = new List<string>();   // écrans de texte (découpés à 2 lignes) ; puis les commandes
    int ecran, nbEcrans;
    bool fige, attendRelache, appuiCompte;
    float echelleAvant = 1f, debutEcran, debutAppui = -1f, ouverteA;

    GameObject racine;
    RectTransform bande, perso, zoneTexte, rangee, jauge;
    TextMeshProUGUI txtTexte, txtPage, txtAide, txtTitre;
    Image imgBande, imgTitre, imgPerso;
    GameObject bandeProvisoire, persoProvisoire, bordHaut;
    Vector2 posPerso;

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

    void Ouvrir(Jeu j)
    {
        jeu = j;
        if (!fige)
        {
            echelleAvant = Time.timeScale;
            Time.timeScale = 0f;
            fige = true;
        }
        Habiller(j);
        racine.SetActive(true);
        Canvas.ForceUpdateCanvases();   // tailles à jour pour mesurer les lignes
        pages.Clear();
        if (j.ecrans != null)
            foreach (string e in j.ecrans) Decouper(e, pages);
        nbEcrans = pages.Count + (j.commandes != null && j.commandes.Length > 0 ? 1 : 0);
        if (nbEcrans == 0) { Fermer(); return; }
        ouverteA = Time.unscaledTime;
        appuiCompte = !Input.GetButton(bouton);   // un B1 déjà enfoncé à l'ouverture ne compte pas
        debutAppui = -1f;
        Montrer(0);
        Sons.Jouer(Son.Claque);
    }

    // ---------- Images : découpe de l'image complète de la créa ----------

    // Morceaux de Assets/Art/Tuto/<jeu>.png, en fraction de l'image (x, y depuis le BAS, largeur, hauteur).
    // Réglés sur la bande livrée (roulette.png) ; une autre mise en page : fournir perso_<jeu>.png, ou régler ici.
    static readonly Rect coupeTitre = new Rect(0.060f, 0.625f, 0.370f, 0.155f);
    static readonly Rect coupeBande = new Rect(0.033f, 0.175f, 0.782f, 0.445f);   // sous le bas du titre (son bord haut est redessiné)
    static readonly Rect coupePerso = new Rect(0.822f, 0.155f, 0.165f, 0.630f);
    // Dans le morceau "perso", la bande occupe cette part de la hauteur (depuis le bas) : sert à caler le perso
    const float persoBandeBas = 0.12f, persoBandeHaut = 0.79f;

    static readonly Dictionary<string, Sprite> coupes = new Dictionary<string, Sprite>();

    static Sprite Couper(Sprite s, Rect f, string nom)
    {
        if (s == null) return null;
        string cle = s.GetInstanceID() + nom;
        if (coupes.TryGetValue(cle, out Sprite c) && c != null) return c;
        Rect r = s.textureRect;
        Rect sous = new Rect(r.x + f.x * r.width, r.y + f.y * r.height, f.width * r.width, f.height * r.height);
        c = Sprite.Create(s.texture, sous, new Vector2(0.5f, 0f), 100f, 0, SpriteMeshType.FullRect);
        c.name = s.name + " " + nom;
        coupes[cle] = c;
        return c;
    }

    void Habiller(Jeu j)
    {
        Sprite complet = Art.Image("tuto/" + j.jeu);
        Sprite sBande = Couper(complet, coupeBande, "bande");
        Sprite sTitre = Couper(complet, coupeTitre, "titre");
        Sprite sPerso = Art.Image("tuto/perso_" + j.jeu);
        bool persoSeul = sPerso != null;
        if (!persoSeul) sPerso = Couper(complet, coupePerso, "perso");

        imgBande.sprite = sBande;
        imgBande.enabled = sBande != null;
        bandeProvisoire.SetActive(sBande == null);
        bordHaut.SetActive(sBande != null);

        imgTitre.sprite = sTitre;
        imgTitre.enabled = sTitre != null;
        txtTitre.gameObject.SetActive(sTitre == null);
        txtTitre.text = "TUTO " + (j.titre ?? j.jeu).ToUpperInvariant();
        if (sTitre != null)
        {
            float h = 92f;
            imgTitre.rectTransform.sizeDelta = new Vector2(h * sTitre.rect.width / sTitre.rect.height, h);
        }

        imgPerso.sprite = sPerso;
        imgPerso.enabled = sPerso != null;
        persoProvisoire.SetActive(sPerso == null);
        if (sPerso != null)
        {
            // Perso découpé : sa part de bande tombe sur la bande du jeu. Perso seul : posé en bas, 380 px de haut.
            float h = persoSeul ? 380f : HauteurBande / (persoBandeHaut - persoBandeBas);
            float bas = persoSeul ? 0f : -h * persoBandeBas;
            perso.sizeDelta = new Vector2(h * sPerso.rect.width / sPerso.rect.height, h);
            posPerso = new Vector2(-24f, bas);
        }
        else
        {
            perso.sizeDelta = new Vector2(260f, 360f);
            posPerso = new Vector2(-24f, 0f);
        }
        perso.anchoredPosition = posPerso;
    }

    // ---------- Texte : 2 lignes au plus par écran ----------

    const int LignesMax = 2;

    int Lignes(string t) => txtTexte.GetTextInfo(t).lineCount;

    // Découpe un texte en écrans de 2 lignes : par phrases d'abord, par mots si une phrase seule est trop longue
    void Decouper(string texte, List<string> sortie)
    {
        if (string.IsNullOrEmpty(texte)) return;
        if (Lignes(texte) <= LignesMax) { sortie.Add(texte); return; }
        List<string> morceaux = new List<string>();
        int debut = 0;
        for (int i = 0; i < texte.Length; i++)
        {
            char c = texte[i];
            bool fin = (c == '.' || c == '!' || c == '?' || c == ':') && (i + 1 == texte.Length || texte[i + 1] == ' ');
            if (!fin) continue;
            morceaux.Add(texte.Substring(debut, i + 1 - debut).Trim());
            debut = i + 1;
        }
        if (debut < texte.Length && texte.Substring(debut).Trim().Length > 0) morceaux.Add(texte.Substring(debut).Trim());
        if (morceaux.Count <= 1) morceaux = new List<string>(texte.Split(' '));   // une seule phrase : par mots
        string courant = "";
        foreach (string m in morceaux)
        {
            string essai = courant.Length == 0 ? m : courant + " " + m;
            if (courant.Length > 0 && Lignes(essai) > LignesMax) { Ajouter(courant, sortie); courant = m; }
            else courant = essai;
        }
        Ajouter(courant, sortie);
    }

    void Ajouter(string t, List<string> sortie)
    {
        if (t.Length == 0) return;
        if (Lignes(t) > LignesMax && t.Contains(" ")) Decouper(t, sortie);   // un morceau encore trop long
        else sortie.Add(t);
    }

    void Montrer(int i)
    {
        ecran = i;
        debutEcran = Time.unscaledTime;
        for (int k = rangee.childCount - 1; k >= 0; k--) Destroy(rangee.GetChild(k).gameObject);
        bool commandes = i >= pages.Count;
        txtTexte.gameObject.SetActive(!commandes);
        rangee.gameObject.SetActive(commandes);
        if (commandes) DessinerCommandes();
        else
        {
            txtTexte.text = pages[i];
            txtTexte.maxVisibleCharacters = 0;
        }
        txtPage.text = $"{i + 1} / {nbEcrans}";
    }

    bool TexteFini => !txtTexte.gameObject.activeSelf || txtTexte.maxVisibleCharacters >= txtTexte.textInfo.characterCount;

    void Update()
    {
        if (jeu == null)
        {
            if (attendRelache && !Input.GetButton(bouton)) attendRelache = false;
            return;
        }
        float t = Time.unscaledTime;
        Animer(t);

        // Machine à écrire
        if (txtTexte.gameObject.activeSelf)
            txtTexte.maxVisibleCharacters = Mathf.FloorToInt((t - debutEcran) * Mathf.Max(5f, Donnees.vitesseTexte));

        if (AttractMode.DemoAffichee) return;   // la démonstration passe par-dessus : B1 ne compte pas

        // B1 : appui court = suivant (au relâchement), appui long = tout passer
        if (!appuiCompte) { if (!Input.GetButton(bouton)) appuiCompte = true; return; }
        if (Input.GetButtonDown(bouton)) debutAppui = t;
        float duree = Mathf.Max(0.2f, Donnees.dureeAppuiLong);
        if (debutAppui >= 0f && Input.GetButton(bouton))
        {
            float tenu = (t - debutAppui) / duree;
            jauge.localScale = new Vector3(Mathf.Clamp01(tenu), 1f, 1f);
            if (tenu >= 1f) { Sons.Jouer(Son.Clac); Fermer(); }
            return;
        }
        if (jauge.localScale.x != 0f) jauge.localScale = new Vector3(0f, 1f, 1f);
        if (debutAppui >= 0f && Input.GetButtonUp(bouton))
        {
            debutAppui = -1f;
            Sons.Jouer(Son.Clac);
            if (!TexteFini) txtTexte.maxVisibleCharacters = 99999;   // 1er appui : le texte entier
            else if (ecran + 1 < nbEcrans) Montrer(ecran + 1);
            else Fermer();
        }
    }

    // ---------- Animation (sinus sur les RectTransform : presque rien à calculer) ----------

    const float PeriodeBande = 3f, PeriodePerso = 2.4f, DureeRebond = 0.15f;

    void Animer(float t)
    {
        // Arrivée : la bande monte du bas (0,25 s)
        float k = Mathf.Clamp01((t - ouverteA) / 0.25f);
        float arrivee = (1f - (1f - k) * (1f - k)) - 1f;   // -1 → 0

        // La bande respire : échelle 1,000 à 1,008, ±2 px, boucle de 3 s
        float sb = Mathf.Sin(t * (2f * Mathf.PI / PeriodeBande));
        bande.localScale = Vector3.one * (1.004f + 0.004f * sb);
        bande.anchoredPosition = new Vector2(0f, 2f * sb + arrivee * (HauteurBande + 120f));

        // Le croupier se balance : ±4 px, ±1°, boucle de 2,4 s, décalée ; rebond de 6 px à chaque nouvel écran
        float sp = Mathf.Sin(t * (2f * Mathf.PI / PeriodePerso) + 1.7f);
        float r = Mathf.Clamp01((t - debutEcran) / DureeRebond);
        float rebond = r < 1f ? 6f * Mathf.Sin(r * Mathf.PI) : 0f;
        perso.anchoredPosition = posPerso + new Vector2(0f, 4f * sp + rebond + arrivee * (perso.sizeDelta.y + 40f));
        perso.localRotation = Quaternion.Euler(0f, 0f, sp * 1f);
    }

    void Fermer()
    {
        jeu = null;
        debutAppui = -1f;
        attendRelache = Input.GetButton(bouton);   // le B1 qui ferme n'arrive pas au jeu
        racine.SetActive(false);
        if (fige)
        {
            Time.timeScale = echelleAvant > 0f ? echelleAvant : 1f;
            fige = false;
        }
    }

    // ---------- Construction (1920 x 1080) ----------

    const float HauteurBande = 250f;              // 23 % de 1080 (28 % au plus)
    const float MargeDroite = 330f;               // place du croupier, à droite de la bande
    static readonly Color OrangeClair = new Color(0.98f, 0.71f, 0.29f), OrangeFonce = new Color(0.96f, 0.64f, 0.14f);

    void Construire()
    {
        GameObject cv = new GameObject("Canvas tuto bande");
        cv.transform.SetParent(transform, false);
        Canvas c = cv.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 900;   // au-dessus des HUD des jeux
        CanvasScaler sc = cv.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920f, 1080f);
        sc.matchWidthOrHeight = 1f;
        racine = cv;

        // Léger dégradé sombre derrière la bande (pas de voile sur la scène)
        Image degrade = Ui.Forme("Dégradé", cv.transform, Vector2.zero, Vector2.zero, new Color(0f, 0f, 0f, 0.55f), Degrade());
        Coller(degrade.rectTransform, 0f, HauteurBande + 170f);

        // La bande, pleine largeur, collée au bas ; pivot en bas pour respirer depuis le bas
        bande = Ui.Groupe("Bande", cv.transform, Vector2.zero, Vector2.zero);
        Coller(bande, 0f, HauteurBande);

        RectTransform prov = Ui.Groupe("Provisoire", bande, Vector2.zero, Vector2.zero);
        Etirer(prov);
        bandeProvisoire = prov.gameObject;
        Image ombre = Ui.Forme("Ombre", prov, Vector2.zero, Vector2.zero, Noir, null);
        Etirer(ombre.rectTransform, 0f, 0f, 0f, -14f);
        Image bord = Ui.Forme("Contour", prov, Vector2.zero, Vector2.zero, Noir, null);
        Etirer(bord.rectTransform, 22f, 18f, 0f, 0f);
        Image fonce = Ui.Forme("Orange", prov, Vector2.zero, Vector2.zero, OrangeFonce, null);
        Etirer(fonce.rectTransform, 30f, 26f, -8f, -8f);
        Image clair = Ui.Forme("Reflet", prov, Vector2.zero, Vector2.zero, OrangeClair, null);
        Etirer(clair.rectTransform, 30f, 130f, -8f, -8f);

        imgBande = Ui.Forme("Image bande", bande, Vector2.zero, Vector2.zero, Color.white, null);
        Etirer(imgBande.rectTransform);
        // Bord haut noir de la bande découpée (la découpe passe sous le titre, qui chevauche ce bord dans l'image)
        bordHaut = Ui.Forme("Bord haut", bande, Vector2.zero, Vector2.zero, Noir, null).gameObject;
        Etirer((RectTransform)bordHaut.transform, 0f, HauteurBande - 8f, 0f, 0f);

        // Titre posé sur le bord haut, à gauche (image découpée, ou texte provisoire)
        imgTitre = Ui.Forme("Image titre", bande, Vector2.zero, new Vector2(600f, 92f), Color.white, null);
        AncrerHautGauche(imgTitre.rectTransform, new Vector2(70f, -18f));
        txtTitre = Ui.Texte("Titre", bande, Vector2.zero, new Vector2(900f, 90f), "", 72f, Color.white);
        AncrerHautGauche(txtTitre.rectTransform, new Vector2(70f, -14f));
        txtTitre.alignment = TextAlignmentOptions.BottomLeft;
        txtTitre.color = Noir;   // noir contour blanc, comme le titre de la créa
        txtTitre.outlineWidth = 0.3f;
        txtTitre.outlineColor = new Color32(255, 255, 255, 255);

        // Zone du texte : à gauche du croupier, sous le titre
        zoneTexte = Ui.Groupe("Zone texte", bande, Vector2.zero, Vector2.zero);
        Etirer(zoneTexte, 80f, 82f, -MargeDroite, -40f);
        txtTexte = Ui.Texte("Texte", zoneTexte, Vector2.zero, Vector2.zero, "", 46f, Noir);
        Etirer(txtTexte.rectTransform);
        txtTexte.enableAutoSizing = false;   // taille fixe : 2 lignes au plus, découpées d'avance
        txtTexte.fontSize = 46f;
        txtTexte.alignment = TextAlignmentOptions.MidlineLeft;
        txtTexte.fontStyle = FontStyles.Normal;
        txtTexte.overflowMode = TextOverflowModes.Overflow;
        rangee = Ui.Groupe("Commandes", zoneTexte, Vector2.zero, Vector2.zero);
        Etirer(rangee);

        // En bas de la bande : « B1 : suivant », « Maintenir pour passer » et sa jauge, la page
        RectTransform aide = Ui.Groupe("Aide", bande, Vector2.zero, new Vector2(620f, 40f));   // à gauche du croupier
        aide.anchorMin = aide.anchorMax = aide.pivot = new Vector2(1f, 0f);
        aide.anchoredPosition = new Vector2(-MargeDroite, 40f);   // au-dessus de l'ombre noire du bas de la bande
        txtAide = Ui.Texte("B1 suivant", aide, new Vector2(-60f, 6f), new Vector2(480f, 34f),
                           "<color=#1D7A34>B1</color> : suivant   <size=75%>· Maintenir pour passer</size>", 28f, Noir);
        txtAide.alignment = TextAlignmentOptions.Right;
        txtPage = Ui.Texte("Page", aide, new Vector2(-370f, 6f), new Vector2(100f, 34f), "", 24f, Noir);
        Ui.Forme("Jauge fond", aide, new Vector2(-60f, -14f), new Vector2(480f, 5f), new Color(0f, 0f, 0f, 0.18f), null);
        Image j = Ui.Forme("Jauge", aide, new Vector2(-300f, -14f), new Vector2(480f, 5f), Noir, null);
        j.rectTransform.pivot = new Vector2(0f, 0.5f);
        jauge = j.rectTransform;
        jauge.localScale = new Vector3(0f, 1f, 1f);

        // Le croupier, en bas à droite (il dépasse au-dessus de la bande)
        perso = Ui.Groupe("Croupier", cv.transform, Vector2.zero, new Vector2(280f, 380f));
        perso.anchorMin = perso.anchorMax = new Vector2(1f, 0f);
        perso.pivot = new Vector2(1f, 0f);
        imgPerso = Ui.Forme("Image croupier", perso, Vector2.zero, Vector2.zero, Color.white, null);
        Etirer(imgPerso.rectTransform);
        imgPerso.preserveAspect = true;
        RectTransform pp = Ui.Groupe("Provisoire", perso, Vector2.zero, Vector2.zero);
        Etirer(pp);
        persoProvisoire = pp.gameObject;
        Image corps = Ui.Forme("Corps", pp, new Vector2(0f, -60f), new Vector2(220f, 240f), new Color(0.35f, 0.06f, 0.08f), Ui.Arrondi);
        corps.rectTransform.anchoredPosition = new Vector2(0f, -60f);
        Ui.Forme("Tête", pp, new Vector2(0f, 110f), new Vector2(130f, 130f), new Color(0.86f, 0.55f, 0.6f), Ui.Rond);
        Ui.Texte("?", pp, new Vector2(0f, 110f), new Vector2(120f, 120f), "?", 90f, Noir);

        // Animés à chaque image : chacun dans son sous-canvas, le reste de l'interface n'est pas refait
        bande.gameObject.AddComponent<Canvas>();
        perso.gameObject.AddComponent<Canvas>();

        racine.SetActive(false);
    }

    // Bande collée au bas de l'écran, pleine largeur, de la hauteur donnée
    static void Coller(RectTransform rt, float y, float hauteur)
    {
        rt.anchorMin = new Vector2(0f, 0f);
        rt.anchorMax = new Vector2(1f, 0f);
        rt.pivot = new Vector2(0.5f, 0f);
        rt.anchoredPosition = new Vector2(0f, y);
        rt.sizeDelta = new Vector2(0f, hauteur);
    }

    static void AncrerHautGauche(RectTransform rt, Vector2 decalage)
    {
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 0f);   // le bas du titre est posé sur le bord haut
        rt.anchoredPosition = decalage;
    }

    // Étire sur le parent, avec des marges (gauche, bas, droite et haut : valeurs négatives = vers l'intérieur)
    static void Etirer(RectTransform rt, float gauche = 0f, float bas = 0f, float droite = 0f, float haut = 0f)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(gauche, bas);
        rt.offsetMax = new Vector2(droite, haut);
    }

    // Dégradé vertical (opaque en bas, transparent en haut), créé une fois
    static Sprite degrade;
    static Sprite Degrade()
    {
        if (degrade != null) return degrade;
        Texture2D t = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, filterMode = FilterMode.Bilinear };
        for (int y = 0; y < 32; y++)
        {
            float a = 1f - y / 31f;
            t.SetPixel(0, y, new Color(1f, 1f, 1f, a * a));
        }
        t.Apply(false, true);
        degrade = Sprite.Create(t, new Rect(0, 0, 1, 32), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
        return degrade;
    }

    // Dernier écran : les boutons du jeu, une icône (Picto) et sa légende à côté, sur une ligne
    void DessinerCommandes()
    {
        Commande[] cs = jeu.commandes;
        float l = zoneTexte.rect.width > 0f ? zoneTexte.rect.width : 1920f - 80f - MargeDroite;
        float h = zoneTexte.rect.height > 0f ? zoneTexte.rect.height : HauteurBande - 114f;
        float pas = l / cs.Length;
        float echelle = Mathf.Min(0.62f, (h - 34f) / 170f);
        for (int i = 0; i < cs.Length; i++)
        {
            Commande c = cs[i];
            float x = -l * 0.5f + pas * (i + 0.5f);
            Picto p = c.touche != null && c.touche.ToLowerInvariant() == "joystick" ? Picto.Joystick(c.fleches)
                    : Picto.Bouton(c.touche != null && c.touche.Length >= 2 ? c.touche[1] - '0' : 1);
            RectTransform g = Ui.Groupe(c.touche, rangee, new Vector2(x, 20f), new Vector2(p.Largeur, 170f));
            g.localScale = Vector3.one * echelle;
            p.Dessiner(g);
            Ui.Texte("Légende", rangee, new Vector2(x, -h * 0.5f + 20f), new Vector2(pas - 16f, 30f), c.texte, 26f, Noir);
        }
    }
}
