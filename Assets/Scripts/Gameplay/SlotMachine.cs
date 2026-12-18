using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Machine à sous « à cible » : le joueur a la main, aucun tirage au sort.
//   MISE     : Gauche/Droite = symbole CIBLE, Haut/Bas = mise, B1 = lancer. On ne mise que ce qu'on a :
//              plus assez de jetons pour la plus petite mise = la partie s'arrête.
//   ROTATION : B1 arrête les rouleaux un par un. Chaque rouleau arrêté sur SA cible = 1 touche.
//              0 touche : perdu. 1 touche : la moitié de la mise revient. 2 touches : remboursé.
//              3 touches : gain selon la cible du moment (de x1,5 à x3, combo compris).
//   GOMME    : après le 1er rouleau, elle peut attaquer : les rouleaux s'arrêtent et une barre de rythme s'affiche.
//              B3 (pichenette) quand le marqueur est dans le cercle = elle est contrée.
//              Raté (trop tôt, trop tard) = elle CHANGE la cible pour les 2 derniers rouleaux.
//              Ex. : cible CERISE, 1er rouleau sur CERISE, elle change en BAR, puis BAR, BAR = 3 touches,
//              payées au multiplicateur de BAR (le multiplicateur vient avec le changement de cible).
//   COMBO    : chaque gain monte le combo (multiplicateur, rouleaux plus rapides, gomme plus agressive) ;
//              perdre le remet à zéro : tout redescend.
// Entraînement : rythme ralenti et tutoriel pas à pas (SlotMachineTutoriel.cs).
public partial class SlotMachine : MonoBehaviour
{
    enum Etat { Mise, Rotation, Resultat, Fini }

    [Header("Références (remplies par Tools > Construire la scène Slot)")]
    public TextMeshPro[] rouleaux = new TextMeshPro[3];   // chaque texte affiche 3 lignes
    public Renderer[] cadres = new Renderer[3];            // fond de chaque rouleau (surbrillance)
    public TMP_Text info;                                  // consignes (bandeau du bas)
    public Gomme gomme;

    [Header("HUD (rempli par le constructeur de scène ; tout est optionnel)")]
    public Transform cameraJeu;                            // pour le tremblement
    public TMP_Text texteChronoPartie, texteSolde, texteMultiplicateur, texteEffet, texteCible;
    public TMP_Text texteObjectif;                         // en haut au centre, à gauche du rond : "VISE", "CHOISIS ◄ ►"...
    public TMP_Text texteSymboleCible;                     // dans le rond : la forme qu'on cherche
    public Image imageSymboleCible;                        // ... ou son dessin (créa), s'il existe
    public PanneauBoutons boutons;                         // les 6 boutons de la borne, avec l'action de chacun
    public Image flash;
    public RectTransform blocResultat;                     // mot géant + étoile + chiffre
    public Image[] eclatResultat;
    public TMP_Text motResultat, chiffreResultat;
    public float forceTremblement = 0.12f, dureeTremblement = 0.35f;

    [Header("Temps de la gomme : barre verticale à côté d'elle")]
    public Image fondRythme;                               // la piste (sombre au repos, rouge pendant l'attaque)
    public RectTransform marqueurRythme;                   // monte vers le cercle pendant l'attaque
    public RectTransform cercleRythme;                     // la zone où appuyer sur B3 (en haut de la barre)
    public TMP_Text texteRythme;                           // "B3", "PARÉ !", "TROP TÔT !"...

    [Header("Entrées")]
    public string axeH = "P1_Horizontal";
    public string axeV = "P1_Vertical";
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";
    public float deadZone = 0.5f;

    [Header("Équilibrage")]
    public int[] mises = { 1, 5, 10, 25 };
    [Tooltip("Vitesse irrégulière : chaque rouleau accélère et ralentit doucement (+/- cette part), pour qu'on ne puisse pas compter les secondes")]
    [Range(0f, 0.5f)] public float irregularite = 0.22f;
    [Tooltip("Nombre de variations de vitesse par seconde (environ)")]
    public float frequenceIrreguliere = 0.7f;
    public float vitesseDepart = 3.5f;         // symboles par seconde, combo à zéro
    public float accelParCombo = 0.9f;         // + vitesse par gain d'affilée
    public float vitesseMaxi = 11f;            // au-delà, même un bon joueur ne vise plus
    // Aide à la visée : un appui un peu en retard ou un peu en avance se cale quand même sur la cible.
    // Elle diminue avec le combo (0,5 = aucune aide).
    public float aimantRetard = 1.0f, aimantAvance = 0.6f, aimantMini = 0.5f;
    public int comboSansAide = 5;              // à ce combo, l'aide a disparu

    [Header("Gains (en multiple de la mise) selon le nombre de touches")]
    public float gain1Touche = 0.5f;
    public float gain2Touches = 1f;            // remboursé
    public float[] gain3Touches = { 3f, 2.5f, 2f, 2f, 1.5f };  // 7, BAR, CLOCHE, CERISE, CITRON
    // Combo : chaque gain d'affilée fait monter les multiplicateurs de toutes les formes (x1 → x1,5 → x2...)
    public float bonusParCombo = 0.5f;
    public float facteurComboMax = 4f;
    float FacteurCombo => Mathf.Min(facteurComboMax, 1f + bonusParCombo * Combo);
    float Paie(int i) => gain3Touches[i] * FacteurCombo;   // ce que paient 3 touches sur la forme i, combo compris

    [Header("Gomme : attaque après le 1er rouleau, de plus en plus souvent avec le combo")]
    public int toursDeGrace = 1;               // premiers tours de la partie sans attaque
    public float chanceDebut = 0.25f;          // combo à zéro
    public float chanceParCombo = 0.12f;       // + par gain d'affilée
    public float chanceMax = 0.75f;
    public float dureeRythme = 1.4f;           // temps pour que le marqueur atteigne le cercle (combo à zéro)
    public float dureeRythmeMin = 0.75f;       // jamais plus rapide que ça
    public float accelRythmeParCombo = 0.1f;   // - secondes par gain d'affilée
    public float fenetreRythme = 0.13f;        // tolérance avant et après le cercle, en secondes

    // Symboles et nombre de cases par rouleau (le 7 est le plus rare : plus long à attendre)
    static readonly string[] symboles = { "7", "BAR", "CLOCHE", "CERISE", "CITRON" };
    static readonly int[] quantite = { 1, 2, 3, 3, 4 };

    static int indexCibleMemo = 3;             // cible retenue pour la partie (CERISE au départ)
    int indexCible = 3;                        // la cible choisie par le joueur
    int indexCibleActuelle = 3;                // celle à viser maintenant (la gomme peut la changer) : c'est elle qui paie
    string Cible => symboles[indexCible];
    string CibleActuelle => symboles[indexCibleActuelle];
    readonly string[] cibleRouleau = new string[3];   // la cible au moment où chaque rouleau a été arrêté

    Etat etat = Etat.Mise;
    int indexMise = 1;
    List<string>[] bandes = new List<string>[3];
    float[] positions = new float[3];
    bool[] arretes = new bool[3];
    int prochainRouleau;
    float vitesse;
    readonly float[] graineVitesse = new float[3];   // une variation de vitesse différente par rouleau, retirée à chaque lancer
    float tempsRotation;
    bool rythmeEnCours;                        // rouleaux figés pendant l'attaque de la gomme
    bool joystickRelache = true;
    Partie session;      // vraie partie ou entraînement (choisi dans le hub)

    static Partie sessionMemo;
    static int toursSurMachine;

    int Combo => session.Serie;

    void Start()
    {
        session = Partie.Obtenir();
        if (sessionMemo != session)   // nouvelle partie
        {
            sessionMemo = session;
            toursSurMachine = 0;
            indexCibleMemo = 3;
        }
        if (gomme != null && gomme.bulle != null) gomme.bulle.transform.position += Vector3.right * 0.6f;   // ne déborde plus sur la machine
        indexCible = indexCibleActuelle = Mathf.Clamp(indexCibleMemo, 0, symboles.Length - 1);
        indexMise = Mathf.Clamp(session.IndexMise, 0, mises.Length - 1);

        for (int r = 0; r < 3; r++)
        {
            bandes[r] = new List<string>();
            for (int s = 0; s < symboles.Length; s++)
                for (int q = 0; q < quantite[s]; q++) bandes[r].Add(symboles[s]);
            Melanger(bandes[r]);
            positions[r] = Random.Range(0, bandes[r].Count);
        }

        if (texteSolde != null) GameSession.HudExterne(this, true);   // la barre du haut est dessinée ici
        if (cameraJeu == null && Camera.main != null) cameraJeu = Camera.main.transform;
        if (cameraJeu != null) positionCamera = cameraJeu.position;
        if (flash != null) flash.color = Transparent(flash.color);
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);
        AfficherRythme(false);

        AfficherRouleaux();
        AfficherMise();
        DebutEntrainement();
        VerifierJetons();
    }

    void OnDestroy()
    {
        GameSession.HudExterne(this, false);
        GameSession.RetenirFin(this, false);
    }

    void Update()
    {
        MettreAJourHUD();
        // Chrono écoulé pendant un tour : le tour se termine, puis la partie (comme au blackjack)
        if (session is GameSession) GameSession.RetenirFin(this, (etat != Etat.Mise && etat != Etat.Fini) || (gomme != null && gomme.Occupee));
        if (session is GameSession g && !g.EnCours) { g.RetourHubSiTerminee(); return; }   // bug B2

        switch (etat)
        {
            case Etat.Mise: UpdateMise(); break;
            case Etat.Rotation: UpdateRotation(); break;
        }
    }

    // ---------- MISE ----------

    void UpdateMise()
    {
        int dx = DirectionJoystick(axeH, true);
        if (dx != 0)
        {
            indexCible = indexCibleActuelle = (indexCible + dx + symboles.Length) % symboles.Length;
            indexCibleMemo = indexCible;
            Sons.Jouer(Son.Clac);
            AfficherMise();
            AfficherRouleaux();   // la cible est surlignée sur les rouleaux
            return;
        }
        int dy = DirectionJoystick(axeV);
        if (dy != 0)
        {
            int avant = indexMise;
            int voulu = Mathf.Clamp(indexMise + dy, 0, mises.Length - 1);
            if (mises[voulu] <= session.Jetons) indexMise = voulu;   // on ne mise que ce qu'on a
            session.IndexMise = indexMise;
            Sons.Jouer(indexMise != avant ? Son.Clac : Son.Refus);
            AfficherMise();
        }

        if (Appui(boutonB)) { Retour(); return; }

        if (Appui(boutonA))
        {
            int mise = mises[indexMise];
            if (!session.Miser(mise))   // plus de dette : la mise doit être couverte
            {
                info.text = "Impossible de miser.";
                Sons.Jouer(Son.Refus);
                return;
            }
            if (session is GameSession) GameSession.RetenirFin(this, true);   // tout de suite, sans attendre Update
            JetonsVolants.Miser(this, PointMachine, mise);
            LancerRotation();
        }
    }

    // D'où partent et où arrivent les jetons
    static readonly Vector3 PointMachine = new Vector3(0f, 0.2f, -1f);

    const string NomMachine = "Slot";

    void AfficherMise()
    {
        Objectif("CHOISIS TA CIBLE  ◄ ►");
        info.text = $"Cible : {Couleur(Cible)}  (3 touches x{Paie(indexCible):0.#})     Mise : <b>{mises[indexMise]}</b>\n" +
                    "<size=75%>Joystick : gauche/droite = cible, haut/bas = mise</size>";
        Boutons("LANCER", "PARTIR");
    }

    // La mise choisie doit rester payable ; plus rien de payable = la partie s'arrête
    void VerifierJetons()
    {
        while (indexMise > 0 && mises[indexMise] > session.Jetons) indexMise--;
        session.IndexMise = indexMise;
        if (session.Jetons < mises[0] && session.EnCours) StartCoroutine(PlusDeJetons());
        else AfficherMise();
    }

    IEnumerator PlusDeJetons()
    {
        etat = Etat.Fini;
        Boutons();
        Objectif("PLUS DE JETONS !");
        info.text = "Tu n'as plus de quoi miser : la partie est terminée.";
        AfficherResultat("RUINÉ !", Rouge, $"{session.Jetons}", true);
        LancerFlash(new Color(1f, 0.1f, 0.1f, 0.5f));
        if (gomme != null) gomme.Reagir(true);
        yield return new WaitForSeconds(2.5f);
        if (session is GameSession g) g.Terminer();
        else Retour();   // entraînement : retour au hub
    }

    // ---------- ROTATION ----------

    void LancerRotation()
    {
        MasquerResultat();
        etat = Etat.Rotation;
        prochainRouleau = 0;
        indexCibleActuelle = indexCible;
        for (int r = 0; r < 3; r++) { arretes[r] = false; cibleRouleau[r] = null; }

        vitesse = Mathf.Min(vitesseMaxi, vitesseDepart + accelParCombo * Combo);
        if (Entrainement) vitesse *= entrainement.facteurVitesse;
        for (int r = 0; r < 3; r++) graineVitesse[r] = Random.Range(0f, 1000f);
        tempsRotation = 0f;
        toursSurMachine++;
        TutoArret();
        ConsignesRotation();
        Surbrillance(0);
    }

    void ConsignesRotation()
    {
        Objectif("VISE");
        info.text = $"STOP quand {Couleur(CibleActuelle)} passe dans le cadre doré";
        Boutons("STOP");
    }

    void UpdateRotation()
    {
        if (rythmeEnCours) return;   // la gomme attaque : les rouleaux attendent
        tempsRotation += Time.deltaTime;
        for (int r = 0; r < 3; r++)
            if (!arretes[r]) positions[r] = (positions[r] + VitesseRouleau(r) * Time.deltaTime) % bandes[r].Count;

        if (Appui(boutonA))
        {
            int r = prochainRouleau;
            positions[r] = Caler(r, positions[r]);
            arretes[r] = true;
            cibleRouleau[r] = CibleActuelle;
            prochainRouleau++;
            bool touche = Symbole(r, 0) == CibleActuelle;
            Sons.Jouer(touche ? Son.Claque : Son.Clac);
            if (touche) StartCoroutine(Tremblement(0.35f));

            if (prochainRouleau >= 3) { AfficherRouleaux(); StartCoroutine(Resultat()); return; }
            Surbrillance(prochainRouleau);
            if (r == 0 && DoitAttaquer()) StartCoroutine(AttaqueRythme());
        }
        AfficherRouleaux();
    }

    // Vitesse du rouleau r à cet instant : la vitesse du combo, plus ou moins "irregularite", qui varie en douceur
    // (bruit de Perlin) : l'écart entre deux passages de la cible change sans arrêt, il faut regarder et pas compter.
    float VitesseRouleau(int r)
    {
        float n = Mathf.PerlinNoise(graineVitesse[r], tempsRotation * frequenceIrreguliere) * 2f - 1f;
        n = Mathf.Clamp(n * 1.8f, -1f, 1f);   // le bruit de Perlin reste souvent près du milieu : on l'élargit
        return vitesse * (1f + irregularite * n);
    }

    // Se cale sur la cible si elle vient de passer (appui un peu tard) ou va arriver (un peu tôt), sinon sur le symbole le plus proche
    float Caler(int r, float p)
    {
        List<string> b = bandes[r];
        int n = b.Count;
        float k = Mathf.Clamp01(Combo / (float)Mathf.Max(1, comboSansAide));
        float retard = Mathf.Lerp(aimantRetard, aimantMini, k), avance = Mathf.Lerp(aimantAvance, aimantMini, k);
        for (int i = 0; i < n; i++)
        {
            if (b[i] != CibleActuelle) continue;
            if (Mathf.Repeat(p - i, n) <= retard || Mathf.Repeat(i - p, n) <= avance) return i;
        }
        return Mathf.Round(p) % n;
    }

    // ---------- GOMME : barre de rythme ----------

    bool DoitAttaquer()
    {
        if (gomme == null || !gomme.PeutAttaquerRythme) return false;
        if (toursSurMachine <= toursDeGrace) return false;
        float chance = Mathf.Min(chanceMax, chanceDebut + chanceParCombo * Combo + session.BonusChanceGomme);
        if (Entrainement) chance = PremiereAttaqueAFaire ? 1f : chance * entrainement.facteurChanceAttaque;
        return Random.value < chance;
    }

    IEnumerator AttaqueRythme()
    {
        rythmeEnCours = true;
        gomme.DebutRythme();
        bool figer = TutoGomme();          // entraînement : la 1re fois, le marqueur attend B3 dans le cercle
        yield return Tutoriel.Attendre();

        float duree = Mathf.Max(dureeRythmeMin, dureeRythme - accelRythmeParCombo * Combo) * GameConfig.FacteurAlerte;
        if (Entrainement) duree *= entrainement.facteurAlerteGomme;
        Objectif("LA GOMME ATTAQUE ! B3");
        info.text = "La gomme veut changer ta cible !\n<size=75%>PICHENETTE quand le marqueur est dans le cercle</size>";
        Boutons(null, null, "PICHENETTE");
        AfficherRythme(true);
        if (texteRythme != null) { texteRythme.text = "B3 !"; texteRythme.color = Creme; }

        bool contree = false, tropTot = false;
        float t = 0f;
        while (true)
        {
            bool dansCercle = Mathf.Abs(t - duree) <= fenetreRythme;
            if (!(figer && t >= duree)) t += Time.deltaTime;
            else t = duree;                                        // aide : il attend B3
            PlacerMarqueur(t / duree, dansCercle);
            if (Appui(gomme.boutonPichenette))
            {
                if (dansCercle || (figer && t >= duree)) contree = true;
                else tropTot = t < duree;
                break;
            }
            if (t > duree + fenetreRythme && !figer) break;       // trop tard
            yield return null;
        }

        if (contree)
        {
            if (texteRythme != null) { texteRythme.text = "PARÉ !"; texteRythme.color = new Color(0.4f, 1f, 0.5f); }
            gomme.FinRythme(true, false, null);
            FlashGomme(0.6f);
        }
        else
        {
            if (texteRythme != null) { texteRythme.text = tropTot ? "TROP TÔT !" : "TROP TARD !"; texteRythme.color = Rouge; }
            int ancienne = indexCibleActuelle;
            gomme.FinRythme(false, tropTot, () =>
            {
                indexCibleActuelle = AutreCible(ancienne);
                AfficherRouleaux();
                FlashGomme(1f);
            });
            yield return new WaitForSeconds(0.35f);   // le temps qu'elle frappe
        }
        yield return new WaitForSeconds(0.5f);
        AfficherRythme(false);
        if (!contree) { TutoCibleChangee(); yield return Tutoriel.Attendre(); }
        ConsignesRotation();
        if (!contree) Objectif("NOUVELLE CIBLE !");
        rythmeEnCours = false;
    }

    int AutreCible(int ancienne)
    {
        int n;
        do n = Random.Range(0, symboles.Length); while (n == ancienne);
        return n;
    }

    // Le temps de la gomme, à côté d'elle : sombre au repos, rouge et avec son marqueur pendant l'attaque
    void AfficherRythme(bool actif)
    {
        if (fondRythme != null) fondRythme.color = actif ? new Color(0.45f, 0.04f, 0.07f, 0.95f) : new Color(0.06f, 0.03f, 0.04f, 0.7f);
        if (marqueurRythme != null) marqueurRythme.gameObject.SetActive(actif);
        if (cercleRythme != null) cercleRythme.localScale = Vector3.one;
        if (!actif && texteRythme != null) { texteRythme.text = "B3"; texteRythme.color = new Color(1f, 1f, 1f, 0.4f); }
    }

    // k = 0 : en bas de la barre, k = 1 : au centre du cercle, en haut (il continue un peu après)
    void PlacerMarqueur(float k, bool dansCercle)
    {
        if (marqueurRythme == null || cercleRythme == null) return;
        float hauteur = ((RectTransform)marqueurRythme.parent).rect.height;
        float debut = -hauteur / 2f + 25f;
        float fin = (cercleRythme.anchorMin.y - 0.5f) * hauteur + cercleRythme.anchoredPosition.y;
        marqueurRythme.anchoredPosition = new Vector2(0f, Mathf.LerpUnclamped(debut, fin, k));
        cercleRythme.localScale = Vector3.one * (dansCercle ? 1.25f : 1f);
    }

    // La gomme a frappé, ou vient d'être contrée : flash rose et secousse
    void FlashGomme(float force)
    {
        LancerFlash(new Color(1f, 0.62f, 0.85f, 0.35f));
        StartCoroutine(Tremblement(force));
    }

    void Boutons(string b1 = null, string b2 = null, string b3 = null)
    {
        if (boutons != null) boutons.Afficher(b1, b2, b3);
    }

    void Objectif(string texte)
    {
        if (texteObjectif != null) texteObjectif.text = texte;
    }

    // ---------- RÉSULTAT ----------

    IEnumerator Resultat()
    {
        etat = Etat.Resultat;
        Boutons();   // pendant le résultat, aucun bouton ne sert
        Surbrillance(-1);
        while (gomme != null && gomme.Occupee) yield return null;
        int touches = Touches();
        int gainBrut = GainBrut();
        int mise = mises[indexMise];

        if (gainBrut > mise)
        {
            // Le combo est déjà dans le multiplicateur de la forme ; les effets de la roue jouent sur le gain net
            int gain = mise + session.GainAvecEffets(gainBrut - mise);
            session.Encaisser(gain);
            JetonsVolants.Gagner(this, PointMachine, gain);
            session.Victoire();
            if (indexCibleActuelle == 0) Sons.Jouer(Son.Fanfare);
            if (gomme != null) gomme.Reagir(false);
            info.text = $"<color=#F2CC4E>3 TOUCHES ! +{gain}</color>\n<size=75%>Combo x{FacteurCombo:0.#} : les gains montent, les rouleaux accélèrent !</size>";
            AfficherResultat(indexCibleActuelle == 0 ? "JACKPOT !" : "3 TOUCHES !", Or, $"+{gain}", indexCibleActuelle == 0);
            LancerFlash(new Color(1f, 0.82f, 0.3f, 0.6f));
            StartCoroutine(Tremblement(indexCibleActuelle == 0 ? 1.8f : 1f));
            yield return new WaitForSeconds(1.5f);
            TutoTouches();
            yield return Tutoriel.Attendre();
            TutoCombo();
            yield return Tutoriel.Attendre();
        }
        else if (gainBrut == mise)
        {
            session.Encaisser(mise);
            Sons.Jouer(Son.Egalite);
            JetonsVolants.Gagner(this, PointMachine, mise);
            // 2 touches : mise remboursée, le combo ne monte pas mais ne retombe pas non plus
            info.text = (PresqueGagne() ? "<color=orange>2 TOUCHES... PRESQUE !!!</color>" : "2 touches : remboursé.") +
                        "\n<size=75%>Ton combo est gardé, mais il ne monte pas.</size>";
            AfficherResultat(PresqueGagne() ? "PRESQUE !" : "REMBOURSÉ", Gris, "", false);
            LancerFlash(new Color(0.85f, 0.85f, 0.9f, 0.35f));
            yield return new WaitForSeconds(1.5f);
            TutoTouches();
            yield return Tutoriel.Attendre();
        }
        else
        {
            if (gainBrut > 0) session.Encaisser(gainBrut);
            JetonsVolants.Gagner(this, PointMachine, gainBrut);
            bool avaitCombo = Combo > 0;
            session.Defaite(mise - gainBrut);   // avec le mot à l'écran : son de défaite ; le combo retombe
            if (gomme != null && touches == 0) gomme.Reagir(true);
            info.text = (touches == 1 ? $"1 touche : +{gainBrut} (la moitié de ta mise)" : "0 touche. Perdu.") +
                        (avaitCombo ? "\n<size=75%>Combo perdu : retour aux gains et à la vitesse de départ.</size>" : "");
            AfficherResultat(touches == 1 ? "1 TOUCHE" : "PERDU", touches == 1 ? Orange : Rouge, $"-{mise - gainBrut}", touches == 0);
            LancerFlash(new Color(1f, 0.1f, 0.1f, touches == 1 ? 0.3f : 0.5f));
            if (touches == 0) StartCoroutine(Tremblement(0.8f));
            yield return new WaitForSeconds(1.5f);
            TutoTouches();
            yield return Tutoriel.Attendre();
        }
        FinDuTour();
    }

    // Nombre de rouleaux arrêtés sur LEUR cible (celle du moment où on les a arrêtés)
    int Touches()
    {
        int n = 0;
        for (int r = 0; r < 3; r++) if (cibleRouleau[r] != null && Symbole(r, 0) == cibleRouleau[r]) n++;
        return n;
    }

    // Ce que rend la machine, mise comprise, avant les effets ; 3 touches paient selon la cible du MOMENT
    // (si la gomme l'a changée, le multiplicateur change avec elle)
    int GainBrut()
    {
        int mise = mises[indexMise];
        switch (Touches())
        {
            case 3: return Mathf.RoundToInt(mise * Paie(indexCibleActuelle));
            case 2: return Mathf.RoundToInt(mise * gain2Touches);
            case 1: return Mathf.FloorToInt(mise * gain1Touche);
            default: return 0;
        }
    }

    // Near-miss : 2 touches, et la cible était juste au-dessus ou en dessous sur le rouleau raté
    bool PresqueGagne()
    {
        if (Touches() != 2) return false;
        for (int r = 0; r < 3; r++)
            if (Symbole(r, 0) != cibleRouleau[r]) return Symbole(r, -1) == cibleRouleau[r] || Symbole(r, 1) == cibleRouleau[r];
        return false;
    }

    // ---------- FIN DU TOUR ----------

    void FinDuTour()
    {
        MasquerResultat();                 // le gros mot disparaît : on revoit les rouleaux pour la mise suivante
        indexCibleActuelle = indexCible;   // la gomme ne change la cible que pour un tour
        if (!session.EnCours) return;
        etat = Etat.Mise;
        AfficherRouleaux();
        TutoEntreDeuxTours();
        VerifierJetons();
    }

    void Retour()
    {
        etat = Etat.Fini;
        SceneManager.LoadScene(session.sceneHub);
    }

    // ---------- Affichage / outils ----------

    string Symbole(int rouleau, int decalage)
    {
        List<string> b = bandes[rouleau];
        int i = ((int)Mathf.Floor(positions[rouleau]) + decalage) % b.Count;
        if (i < 0) i += b.Count;
        return b[i];
    }

    // Chaque rouleau = 5 lignes de texte qui défilent de haut en bas.
    // Le symbole i+1 est au-dessus du symbole i : quand la position augmente, tout descend.
    const float Interligne = 0.62f;     // écart vertical entre deux symboles
    const float HauteurVisible = 0.75f; // au-delà, la ligne est invisible (le dessin sortirait de la vitre)
    TextMeshPro[,] lignes;
    SpriteRenderer[,] dessins;    // symboles de la créa (Assets/Art/Symboles), à la place du texte s'ils existent
    MaterialPropertyBlock blocAlpha;   // transparence des symboles sans refaire leur texte
    static readonly int idFace = Shader.PropertyToID("_FaceColor");
    string[,] symbolesAffiches;   // le texte d'une case n'est réécrit que si son symbole (ou la cible) change
    string cibleAffichee;

    void CreerLignes()
    {
        lignes = new TextMeshPro[3, 5];
        dessins = new SpriteRenderer[3, 5];
        symbolesAffiches = new string[3, 5];
        for (int r = 0; r < 3; r++)
        {
            if (rouleaux[r] == null) continue;
            rouleaux[r].text = ""; // l'ancien texte 3 lignes ne sert plus que de repère
            for (int k = 0; k < 5; k++)
            {
                GameObject go = new GameObject("Symbole " + k);
                go.transform.SetParent(rouleaux[r].transform, false);
                TextMeshPro t = go.AddComponent<TextMeshPro>();
                t.alignment = TextAlignmentOptions.Center;
                t.rectTransform.sizeDelta = new Vector2(1.0f, 0.5f);
                t.enableAutoSizing = true;
                t.fontSizeMin = 0.5f;
                t.fontSizeMax = 3.5f;
                t.color = rouleaux[r].color;
                t.richText = true;
                t.isTextObjectScaleStatic = true;   // grossi sans être recalculé
                lignes[r, k] = t;
                SpriteRenderer d = new GameObject("Dessin (créa)").AddComponent<SpriteRenderer>();
                d.transform.SetParent(t.transform, false);
                d.sortingOrder = 1;
                d.enabled = false;
                dessins[r, k] = d;
            }
        }
    }

    void AfficherRouleaux()
    {
        if (lignes == null) CreerLignes();
        bool cibleChangee = cibleAffichee != CibleActuelle;
        cibleAffichee = CibleActuelle;
        for (int r = 0; r < 3; r++)
        {
            if (rouleaux[r] == null) continue;
            // Un rouleau arrêté garde en couleur la cible qu'il visait
            string cibleR = arretes[r] && cibleRouleau[r] != null ? cibleRouleau[r] : CibleActuelle;
            float frac = positions[r] - Mathf.Floor(positions[r]);
            for (int k = 0; k < 5; k++)
            {
                int decalage = k - 2;                         // -2 .. +2 autour du symbole du centre
                float y = (decalage - frac) * Interligne;     // descend quand la position augmente
                int o = (((int)Mathf.Floor(positions[r]) + decalage) % 5 + 5) % 5;
                TextMeshPro t = lignes[r, o];
                t.transform.localPosition = new Vector3(0f, y, 0f);

                float proche = 1f - Mathf.Clamp01(Mathf.Abs(y) / HauteurVisible);  // 1 au centre, 0 au bord
                float alpha = Mathf.Abs(y) > HauteurVisible ? 0f : Mathf.Lerp(0.35f, 1f, proche);
                bool visible = alpha > 0f;
                if (t.renderer.enabled != visible) t.renderer.enabled = visible;
                if (visible)
                {
                    if (blocAlpha == null) blocAlpha = new MaterialPropertyBlock();
                    blocAlpha.SetColor(idFace, new Color(1f, 1f, 1f, alpha));
                    t.renderer.SetPropertyBlock(blocAlpha);
                }
                t.transform.localScale = Vector3.one * Mathf.Lerp(0.7f, 1.15f, proche);
                string sym = Symbole(r, decalage);
                if (cibleChangee || sym != symbolesAffiches[r, o])   // texte ou dessin refait seulement si le symbole (ou la cible) change
                {
                    symbolesAffiches[r, o] = sym;
                    Sprite image = Art.Image("symboles/" + (sym == "7" ? "sept" : sym.ToLowerInvariant()));
                    dessins[r, o].enabled = image != null;
                    if (image != null)
                    {
                        dessins[r, o].sprite = image;
                        dessins[r, o].transform.localScale = Vector3.one * Mathf.Min(1f / image.bounds.size.x, 0.5f / image.bounds.size.y);
                        t.text = "";
                    }
                    else t.text = sym == cibleR ? $"<mark=#FFE06655><b>{Couleur(sym)}</b></mark>" : $"<b>{Couleur(sym)}</b>";
                }
                if (dessins[r, o].enabled)   // après le changement de dessin : la cible en couleurs vives, le reste atténué, invisible hors de la vitre
                {
                    Color c = sym == cibleR ? Color.white : new Color(0.72f, 0.72f, 0.72f);
                    c.a = alpha;
                    dessins[r, o].color = c;
                }
            }
        }
    }

    // En attendant les icônes des créas : une couleur vive + un nom court par symbole,
    // pour les reconnaître à la couleur pendant que ça défile (impossible de lire un mot en mouvement)
    static string Couleur(string s)
    {
        switch (s)
        {
            case "7": return "<color=#E00000>LION</color>";
            case "BAR": return "<color=#1E5BFF>CHOUETTE</color>";
            case "CLOCHE": return "<color=#E0A800>CHAT</color>";
            case "CERISE": return "<color=#FF5FA8>COCHON</color>";
            case "CITRON": return "<color=#16A000>GRENOUILLE</color>";
            default: return s;
        }
    }

    void Surbrillance(int actif)
    {
        for (int r = 0; r < 3; r++)
            if (cadres[r] != null)
                Palette.Peindre(cadres[r], r == actif ? new Color(0.95f, 0.80f, 0.30f) : new Color(0.95f, 0.91f, 0.85f)); // or / crème (matériaux partagés)
    }

    // ---------- HUD ----------

    static readonly Color Or = new Color(0.95f, 0.80f, 0.30f), Rouge = new Color(1f, 0.25f, 0.25f),
                          Orange = new Color(1f, 0.55f, 0.1f), Gris = new Color(0.85f, 0.85f, 0.9f),
                          Creme = new Color(0.95f, 0.91f, 0.85f);
    Vector3 positionCamera;
    Coroutine routineResultat, routineFlash;

    // Valeurs affichées : chaque texte n'est réécrit que si sa valeur change
    int secAffichee = int.MinValue, jetonsAffiches = int.MinValue, comboAffiche = int.MinValue,
        effetAffiche = int.MinValue, tableAffichee = -1, rondAffiche = -1;

    // Le rond en haut au centre : la forme qu'on cherche (dessin de la créa s'il existe, sinon son nom en couleur)
    void AfficherRondCible()
    {
        string sym = CibleActuelle;
        Sprite image = Art.Image("symboles/" + (sym == "7" ? "sept" : sym.ToLowerInvariant()));
        if (imageSymboleCible != null)
        {
            imageSymboleCible.enabled = image != null;
            if (image != null) { imageSymboleCible.sprite = image; imageSymboleCible.preserveAspect = true; }
        }
        if (texteSymboleCible != null) texteSymboleCible.text = image != null ? "" : $"<b>{Couleur(sym)}</b>";
    }

    void MettreAJourHUD()
    {
        Partie s = session;
        if (s == null) return;
        int sec = s is GameSession g ? Mathf.CeilToInt(g.TempsRestant) : -1;   // -1 : entraînement
        if (texteChronoPartie != null && sec != secAffichee)
        {
            secAffichee = sec;
            texteChronoPartie.text = sec < 0 ? HUDCasino.TexteIllimite : $"{sec / 60}:{sec % 60:00}";
            texteChronoPartie.color = sec < 0 ? HUDCasino.Cyan : sec <= 15 ? Rouge : Creme;
        }
        if (texteSolde != null && s.Jetons != jetonsAffiches)
        {
            jetonsAffiches = s.Jetons;
            texteSolde.text = $"{s.Jetons} jetons";
            texteSolde.color = s.Jetons < mises[0] * 5 ? Rouge : Or;
        }
        if (texteMultiplicateur != null && Combo != comboAffiche)
        {
            comboAffiche = Combo;
            texteMultiplicateur.text = Combo == 0 ? "COMBO <b>x1</b>\n<size=60%>gagne pour l'augmenter</size>"
                : $"COMBO <b>x{FacteurCombo:0.#}</b>\n<size=60%>{Combo} gain{(Combo > 1 ? "s" : "")} d'affilée : ça accélère</size>";
            texteMultiplicateur.color = Combo > 0 ? Orange : Creme;
            tableAffichee = -1;   // les multiplicateurs de la table montent avec le combo
        }
        GameSession.Effet e = s.EffetTour;
        int cleEffet = e == GameSession.Effet.Aucun ? -1 : (int)e * 100000 + s.ToursEffet;
        if (texteEffet != null && cleEffet != effetAffiche)
        {
            effetAffiche = cleEffet;
            texteEffet.text = e == GameSession.Effet.Aucun ? ""
                : $"<color={(GameSession.EstBonus(e) ? "#66FF66" : "#FF5A5A")}>{GameSession.NomEffet(e)} ({s.ToursEffet} s)</color>";
        }
        if (indexCibleActuelle != rondAffiche)
        {
            rondAffiche = indexCibleActuelle;
            AfficherRondCible();
        }
        if (texteCible != null && tableAffichee < 0)
        {
            tableAffichee = 1;
            if (!texteCible.enableAutoSizing)   // la table rétrécit pour tenir dans son cadre (noms d'animaux longs)
            {
                texteCible.fontSizeMax = texteCible.fontSize;
                texteCible.fontSizeMin = 12f;
                texteCible.enableAutoSizing = true;
            }
            texteCible.text = TableDesGains();
        }
    }

    // Panneau de gauche : juste ce que paie chaque cible (on la choisit au joystick, elle s'affiche en haut)
    string TableDesGains()
    {
        var sb = new System.Text.StringBuilder("<b>GAINS</b>  <size=70%>(3 touches)</size>\n");
        for (int i = 0; i < symboles.Length; i++)
            sb.Append($"<size=80%>{Couleur(symboles[i])}</size><pos=74%><color=#F2CC4E>x{Paie(i):0.#}</color>\n");   // noms longs : multiplicateur aligné à droite
        return sb.ToString();
    }

    void AfficherResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        if (blocResultat == null) return;
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = StartCoroutine(RoutineResultat(mot, couleur, chiffre, fort));
    }

    void MasquerResultat()
    {
        if (routineResultat != null) StopCoroutine(routineResultat);
        routineResultat = null;
        if (blocResultat != null) blocResultat.gameObject.SetActive(false);
    }

    // Le mot surgit en grossissant, l'étoile tourne derrière (même rendu que le blackjack)
    IEnumerator RoutineResultat(string mot, Color couleur, string chiffre, bool fort)
    {
        blocResultat.gameObject.SetActive(true);
        if (motResultat != null) { motResultat.text = mot; motResultat.color = couleur; }
        if (chiffreResultat != null)
        {
            chiffreResultat.text = chiffre;
            chiffreResultat.color = couleur;
            Transform fond = chiffreResultat.transform.parent;
            if (fond != null && fond != blocResultat.transform) fond.gameObject.SetActive(!string.IsNullOrEmpty(chiffre));
        }
        if (eclatResultat != null)
            for (int i = 0; i < eclatResultat.Length; i++)
                if (eclatResultat[i] != null) eclatResultat[i].color = i == 0 ? couleur : Color.Lerp(couleur, Color.black, 0.35f);

        float pic = fort ? 1.45f : 1.25f;
        for (float t = 0f; t < 0.22f; t += Time.deltaTime) { blocResultat.localScale = Vector3.one * Mathf.Lerp(0.1f, pic, t / 0.22f); yield return null; }
        for (float t = 0f; t < 0.15f; t += Time.deltaTime) { blocResultat.localScale = Vector3.one * Mathf.Lerp(pic, 1f, t / 0.15f); yield return null; }
        blocResultat.localScale = Vector3.one;
        while (true)
        {
            float a = Time.time * (fort ? 40f : 15f);
            if (eclatResultat != null)
                for (int i = 0; i < eclatResultat.Length; i++)
                    if (eclatResultat[i] != null) eclatResultat[i].rectTransform.localRotation = Quaternion.Euler(0f, 0f, a + i * 45f);
            blocResultat.localScale = Vector3.one * (1f + 0.03f * Mathf.Sin(Time.time * 6f));
            yield return null;
        }
    }

    void LancerFlash(Color couleur)
    {
        if (flash == null) return;
        if (routineFlash != null) StopCoroutine(routineFlash);
        routineFlash = StartCoroutine(Flash(couleur));
    }

    IEnumerator Flash(Color couleur)
    {
        float d = 0.7f;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            Color c = couleur; c.a = couleur.a * (1f - t / d);
            flash.color = c;
            yield return null;
        }
        flash.color = Transparent(couleur);
        routineFlash = null;
    }

    IEnumerator Tremblement(float multForce)
    {
        if (cameraJeu == null) yield break;
        float d = dureeTremblement, f = forceTremblement * multForce;
        for (float t = 0f; t < d; t += Time.deltaTime)
        {
            cameraJeu.position = positionCamera + Random.insideUnitSphere * f * (1f - t / d);
            yield return null;
        }
        cameraJeu.position = positionCamera;
    }

    static Color Transparent(Color c) => new Color(c.r, c.g, c.b, 0f);

    // -1, 0 ou +1, une seule fois par poussée de joystick
    int DirectionJoystick(string axe, bool horizontal = false)
    {
        if (AttractMode.EntreesBloquees) return 0;   // démonstration ou étape de tutoriel
        float v = Input.GetAxisRaw(axe);
        // Un seul relâchement partagé : on attend que les deux axes soient au repos
        bool auRepos = Mathf.Abs(Input.GetAxisRaw(axeH)) < deadZone && Mathf.Abs(Input.GetAxisRaw(axeV)) < deadZone;
        if (auRepos) { joystickRelache = true; return 0; }
        if (!joystickRelache || Mathf.Abs(v) < deadZone) return 0;
        joystickRelache = false;
        return v > 0 ? 1 : -1;
    }

    // Bouton appuyé, sauf pendant la démonstration ou une étape de tutoriel
    static bool Appui(string bouton) => !AttractMode.EntreesBloquees && Input.GetButtonDown(bouton);

    static void Melanger(List<string> l)
    {
        for (int i = l.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (l[i], l[j]) = (l[j], l[i]);
        }
    }
}
