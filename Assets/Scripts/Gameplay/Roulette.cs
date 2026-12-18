using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Effet = ConfigRoue.Effet;

// LA ROUE DE LA FORTUNE (scène "Roulette"). Réglages : Assets/Resources/Roue/roue.json (ConfigRoue.cs).
//   46 cases de même taille : 5 couleurs x 8 cases + 6 cases SPÉCIALES, dans l'ordre fixe de roue.json.
//   Chaque couleur a la même chance (8/46) ; SPÉCIALE 6/46. Gain = rendement / chance.
//   Une fine flèche fixe à DROITE de la roue montre la case d'arrêt. La roue tourne en continu ; une fois les mises
//   fermées, elle ralentit et s'arrête. Le résultat est la case sous la flèche, lue sur l'angle RÉEL de la roue :
//   ce qui est payé est toujours ce qui est affiché.
//
// Deux vues (la caméra est portée par "rig", déplacé entre vueMise et vueRoue) :
//   MISE : le banc de mise au premier plan (5 couleurs + SPÉCIALE), la roue derrière. secondesMise pour miser.
//          Gauche / Droite = case du banc, B1 = un jeton de plus (on peut marteler), Haut / Bas = valeur du jeton,
//          B2 = reprendre ses mises (sans mise : quitter).
//   ROUE : à la fin du temps, zoom sur la roue, qui ralentit et s'arrête. Résultat, puis retour à la vue MISE.
//
// CASE SPÉCIALE : toutes les mises du tour sont remboursées (celles sur SPÉCIALE gagnent leur gain), puis un effet
//   BONUS ou MALUS est tiré au hasard (listes de roue.json) : « BONUS ! » / « MALUS ! » en grand. Roue seulement.
// GOMME : pendant la rotation, elle repeint une couleur entière en une autre (ses 8 cases d'un coup, la plus misée
//   en priorité) ; jamais les cases SPÉCIALES. Les mises sur la couleur effacée sont perdues. B3 = pichenette
//   (même fenêtre de réaction que dans les autres jeux : c'est la même Gomme).
//
// Dessin (borne sans carte graphique) : les 46 cases sont UN seul mesh coloré par sommet (un matériau, un appel de
// dessin) ; l'image de la créa (Art "roue/roue", cases blanches) sert de texture, le code colore chaque case.
// Les 6 visuels SPÉCIALE (Art "roue/speciale") sont un 2e mesh de 6 carrés. La flèche : Art "roue/fleche".
// Gains : seul le gain net est multiplié par la série (comme au blackjack et à la machine à sous). Dette permise.
public class Roulette : MonoBehaviour
{
    enum Etat { Mise, Zoom, Rotation, Resultat, Retour }

    // Le banc a une place par pari (5 couleurs + SPÉCIALE), posées par le générateur (Tools > Construire la scène Roulette)
    [System.Serializable]
    public class PlaceBanc
    {
        public Renderer plaque;          // repeinte à la couleur de la place
        public Renderer cadre;           // s'allume quand la place est choisie
        public TextMeshPro texte;        // nom et gain (et la mise posée)
        public PileJetons pile;          // la mise posée
    }

    [Header("Références (remplies par Tools > Construire la scène Roulette)")]
    public Transform roue;               // tourne autour de son Z ; les cases sont créées en jeu
    public Transform rig;                // porte la caméra
    public Transform vueMise, vueRoue;
    public Gomme gomme;
    public HUDCasino hud;
    public TMP_Text info;                // consignes (bandeau du bas)
    public TMP_Text compteARebours;      // gros chiffre du temps de mise
    public PlaceBanc[] banc;

    [Header("Roue (géométrie, sans image de la créa)")]
    public float rayon = 3.2f;           // bord extérieur des cases
    public float rayonMoyeu = 0.65f;     // bord intérieur des cases
    public float largeurBord = 0.22f;    // anneau doré autour

    [Header("Entrées")]
    public string boutonMise = "P1_B1";
    public string boutonRetour = "P1_B2";

    static readonly Color Or = new Color(0.95f, 0.80f, 0.30f), CadreEteint = new Color(0.16f, 0.10f, 0.08f),
                          Sombre = new Color(0.10f, 0.05f, 0.05f), Creme = new Color(0.95f, 0.91f, 0.85f);
    static readonly Color flashOr = new Color(1f, 0.82f, 0.3f, 0.6f), flashRouge = new Color(1f, 0.1f, 0.1f, 0.5f),
                          flashGomme = new Color(1f, 0.62f, 0.85f, 0.35f), Malus = new Color(1f, 0.3f, 0.3f);

    ConfigRoue cfg;
    Partie session;
    Etat etat = Etat.Mise;
    readonly Manette manette = new Manette();

    int n;                               // nombre de couleurs ; n = index de la SPÉCIALE ; n + 1 paris
    int Paris => n + 1;

    // La roue : un mesh, une couleur par case (sommets de la case dans l'anneau des cases)
    int nbCases;
    float pasCase;                       // degrés par case
    int[] caseCouleur;                   // couleur affichée par chaque case (la gomme en repeint)
    Mesh maillageRoue;
    Color[] couleursSommets;
    int[] premierSommet;                 // 1er sommet de chaque case dans l'anneau des cases
    int sommetsParCase;
    float angleRoue;                     // rotation de la roue (sens trigo, degrés)
    int caseVue = -1;
    float dernierTic;
    readonly List<Mesh> maillages = new List<Mesh>();
    readonly List<Material> materiaux = new List<Material>();

    // Le tour en cours
    int[] mises;
    int miseTotale, choix, indexJeton;
    bool tourOuvert;                     // la 1re mise a été payée (Partie.MiserADette)
    float finMise;
    readonly List<int> effacees = new List<int>();
    int perteEffacee;
    bool attaqueEnCours;
    int secAffichee = -1;
    string[] texteBanc;                  // nom et gain de chaque place (la mise s'ajoute dessous)

    // Effets des cases SPÉCIALES : tirés à ce tour, appliqués au suivant
    float multGainTour = 1f, multGainSuivant = 1f;
    bool gommeBloquee, gommeBloqueeSuivant, gommeDouble, gommeDoubleSuivant;
    float tempsDeltaSuivant;
    readonly List<string> effetsTour = new List<string>();

    void Start()
    {
        cfg = ConfigRoue.Active;
        session = Partie.Obtenir();
        n = cfg.couleurs.Length;
        mises = new int[Paris];
        indexJeton = Mathf.Clamp(session.IndexMise, 0, cfg.valeursJeton.Length - 1);
        if (banc != null && banc.Length < Paris) Debug.LogWarning($"Roulette : {Paris} paris mais {banc.Length} places sur le banc (régénérer la scène).");
        ConstruireRoue();
        PreparerBanc();
        if (rig != null && vueMise != null) rig.SetPositionAndRotation(vueMise.position, vueMise.rotation);
        NouveauTour();
        TutoBande.Lancer("roulette");   // 1re visite dans la partie : la bande TUTO (jeu figé, chrono en pause)
    }

    void OnDestroy()
    {
        GameSession.RetenirFin(this, false);
        foreach (Mesh m in maillages) if (m != null) Destroy(m);   // formes créées en jeu
        foreach (Material m in materiaux) if (m != null) Destroy(m);
    }

    void Update()
    {
        // Chrono de partie écoulé pendant un tour misé : le tour se termine, puis la partie (comme au blackjack)
        if (session is GameSession) GameSession.RetenirFin(this, miseTotale > 0 || etat != Etat.Mise || (gomme != null && gomme.Occupee));
        if (session is GameSession g && !g.EnCours) { g.RetourHubSiTerminee(); return; }

        // La roue tourne en continu, sauf pendant le ralenti (piloté par la coroutine) et à l'arrêt
        if (etat == Etat.Mise || etat == Etat.Zoom) Tourner(angleRoue + cfg.vitesseTour * Time.deltaTime);

        if (etat == Etat.Mise) UpdateMise();
    }

    // ---------- Vue MISE ----------

    void NouveauTour()
    {
        etat = Etat.Mise;
        System.Array.Clear(mises, 0, Paris);
        miseTotale = 0;
        tourOuvert = false;
        effacees.Clear();
        perteEffacee = 0;

        // Les effets tirés au tour précédent s'appliquent maintenant
        multGainTour = multGainSuivant; multGainSuivant = 1f;
        gommeBloquee = gommeBloqueeSuivant; gommeBloqueeSuivant = false;
        gommeDouble = gommeDoubleSuivant; gommeDoubleSuivant = false;
        float duree = Mathf.Max(3f, cfg.secondesMise + tempsDeltaSuivant);
        effetsTour.Clear();
        if (multGainTour > 1f) effetsTour.Add("<color=#66FF66>GAIN x2</color>");
        if (multGainTour < 1f) effetsTour.Add("<color=#FF5A5A>GAIN ÷2</color>");
        if (gommeBloquee) effetsTour.Add("<color=#66FF66>GOMME BLOQUÉE</color>");
        if (gommeDouble) effetsTour.Add("<color=#FF5A5A>GOMME x2</color>");
        if (tempsDeltaSuivant > 0f) effetsTour.Add($"<color=#66FF66>+{tempsDeltaSuivant:0} s</color>");
        if (tempsDeltaSuivant < 0f) effetsTour.Add($"<color=#FF5A5A>{tempsDeltaSuivant:0} s</color>");
        tempsDeltaSuivant = 0f;

        RestaurerRoue();
        finMise = Time.time + duree;
        secAffichee = -1;
        if (compteARebours != null) compteARebours.gameObject.SetActive(true);
        for (int i = 0; i < Paris; i++) AfficherPlace(i);
        MajBanc();
        MajTextes();
    }

    void UpdateMise()
    {
        float reste = finMise - Time.time;
        AfficherCompte(reste);
        if (reste <= 0f) { StartCoroutine(Tour()); return; }

        if (Appui(boutonRetour))
        {
            if (miseTotale > 0) Reprendre();
            else { Retour(); return; }
        }
        Vector2Int pas = manette.Pas();
        if (pas.x != 0) Choisir(pas.x);
        if (pas.y != 0) ChangerJeton(pas.y);
        if (Appui(boutonMise)) AjouterMise();
    }

    void AfficherCompte(float reste)
    {
        if (compteARebours == null) return;
        int s = Mathf.Max(0, Mathf.CeilToInt(reste));
        if (s != secAffichee)
        {
            secAffichee = s;
            compteARebours.text = s.ToString();
            compteARebours.color = s <= 2 ? HUDCasino.Rouge : Creme;
            if (s <= 3 && s > 0) Sons.Jouer(Son.Clac);
        }
        // Le chiffre claque à chaque seconde
        float k = 1f - Mathf.Repeat(reste, 1f);
        compteARebours.transform.localScale = Vector3.one * (1f + 0.25f * Mathf.Max(0f, 1f - k * 4f));
    }

    void Choisir(int sens)
    {
        int c = Mathf.Clamp(choix + sens, 0, Mathf.Min(Paris, banc != null ? banc.Length : Paris) - 1);
        if (c == choix) { Sons.Jouer(Son.Refus); return; }
        choix = c;
        Sons.Jouer(Son.Clac);
        MajBanc();
        MajTextes();
    }

    void ChangerJeton(int sens)
    {
        int i = Mathf.Clamp(indexJeton + sens, 0, cfg.valeursJeton.Length - 1);
        if (i == indexJeton) { Sons.Jouer(Son.Refus); return; }
        session.IndexMise = indexJeton = i;
        Sons.Jouer(Son.Clac);
        MajTextes();
    }

    int ValeurJeton => cfg.valeursJeton[indexJeton];

    // Un appui = un jeton de plus sur la case choisie du banc (dette permise, plafond par tour)
    void AjouterMise()
    {
        int v = Mathf.Min(ValeurJeton, cfg.miseMaxParTour - miseTotale);
        bool ok = v > 0 && (tourOuvert ? session.PayerADette(v) : session.MiserADette(v));
        if (!ok) { Sons.Jouer(Son.Refus); return; }
        if (!tourOuvert && session is GameSession) GameSession.RetenirFin(this, true);   // tout de suite
        tourOuvert = true;
        mises[choix] += v;
        miseTotale += v;
        JetonsVolants.Miser(this, PointPlace(choix), v);
        AfficherPlace(choix);
        MajTextes();
    }

    // B2 : les mises du tour reviennent (le tour reste compté comme commencé, sans gain ni perte)
    void Reprendre()
    {
        session.Encaisser(miseTotale);
        JetonsVolants.Gagner(this, PointPlace(choix), miseTotale);
        System.Array.Clear(mises, 0, Paris);
        miseTotale = 0;
        for (int i = 0; i < Paris; i++) AfficherPlace(i);
        MajTextes();
    }

    // ---------- Le tour : zoom, rotation, gomme, arrêt ----------

    IEnumerator Tour()
    {
        etat = Etat.Zoom;
        if (compteARebours != null) compteARebours.gameObject.SetActive(false);
        Sons.Jouer(Son.Claque);
        Ecrire(info, miseTotale > 0 ? "Les jeux sont faits !\n<size=75%>B3 : pichenette si la gomme tremble</size>" : "Pas de mise ce tour-ci... Regarde tourner !");
        yield return Deplacer(vueRoue);

        // La gomme vise la couleur la plus misée, pendant que la roue tourne encore (deux fois avec le malus)
        bool attaque = miseTotale > 0 && !gommeBloquee && gomme != null
                       && (gommeDouble || Random.value < cfg.chanceGomme + session.BonusChanceGomme);
        if (attaque) StartCoroutine(AttaquesGomme(gommeDouble ? 2 : 1));

        etat = Etat.Rotation;
        int cible = Random.Range(0, nbCases);   // chaque case a la même chance
        float plein = Random.Range(0.4f, 0.9f);  // encore un peu à pleine vitesse
        for (float t = 0f; t < plein; t += Time.deltaTime) { Tourner(angleRoue + cfg.vitesseTour * Time.deltaTime); yield return null; }
        yield return Ralentir(cible);

        // Elle a pu attaquer tard : on attend qu'elle ait fini (elle peut encore repeindre la couleur gagnante)
        while (attaqueEnCours || (gomme != null && gomme.Occupee)) yield return null;

        // Le résultat : la case sous la flèche, d'après l'angle RÉEL de la roue
        int arret = CaseSousFleche();
        if (arret != cible) Debug.LogError($"Roulette : arrêt sur la case {arret + 1}, visée {cible + 1} (angle {roue.localEulerAngles.z:0.00}°)");
        int resultat = caseCouleur[arret];
        yield return Clignoter(arret);
        Regler(resultat);

        etat = Etat.Resultat;
        yield return new WaitForSeconds(cfg.dureeResultat);
        if (hud != null) hud.MasquerResultat();
        yield return Deplacer(vueMise);
        NouveauTour();
    }

    // Ralenti jusqu'au milieu (à peu près) de la case visée : jamais sur une séparation.
    // angle(u) = A0 + D (1 - (1 - u)^p), vitesse de départ = vitesse de rotation (pas d'à-coup), arrêt en douceur.
    IEnumerator Ralentir(int cible)
    {
        float v = Mathf.Max(10f, cfg.vitesseTour);
        float point = (cible + Random.Range(0.25f, 0.75f)) * pasCase;   // point de la roue (sens horaire depuis son haut)
        float a0 = angleRoue;
        float dMin = v * cfg.dureeRalentiMin / 3f;
        float af = a0 + dMin + Mathf.Repeat(point - 90f - (a0 + dMin), 360f);   // flèche à droite : angle + 90° = point
        float d = af - a0;
        float duree = Mathf.Clamp(3f * d / v, cfg.dureeRalentiMin, cfg.dureeRalentiMax);
        float p = Mathf.Max(1.05f, v * duree / d);
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            Tourner(a0 + d * (1f - Mathf.Pow(1f - t / duree, p)));
            yield return null;
        }
        Tourner(af);
    }

    void Tourner(float angle)
    {
        angleRoue = Mathf.Repeat(angle, 360f);
        if (roue != null) roue.localRotation = Quaternion.Euler(0f, 0f, angleRoue);
        if (etat != Etat.Rotation) return;
        int c = CaseSousFleche();
        if (c != caseVue && Time.time - dernierTic > 0.05f) { caseVue = c; dernierTic = Time.time; Sons.Jouer(Son.Clac); }   // tic
    }

    IEnumerator Deplacer(Transform vers)
    {
        if (rig == null || vers == null) yield break;
        Vector3 p0 = rig.position;
        Quaternion r0 = rig.rotation;
        for (float t = 0f; t < cfg.dureeZoom; t += Time.deltaTime)
        {
            float k = Mathf.SmoothStep(0f, 1f, t / cfg.dureeZoom);
            rig.SetPositionAndRotation(Vector3.Lerp(p0, vers.position, k), Quaternion.Slerp(r0, vers.rotation, k));
            yield return null;
        }
        rig.SetPositionAndRotation(vers.position, vers.rotation);
    }

    // Case sous la flèche (à droite) : le point de la roue à (angle réel + 90°), sens horaire depuis son haut
    int CaseSousFleche()
    {
        float angle = roue != null ? roue.localEulerAngles.z : angleRoue;
        int c = Mathf.FloorToInt(Mathf.Repeat(angle + 90f, 360f) / pasCase);
        return Mathf.Clamp(c, 0, nbCases - 1);
    }

    // ---------- La gomme ----------

    IEnumerator AttaquesGomme(int nombre)
    {
        attaqueEnCours = true;
        for (int i = 0; i < nombre; i++)
        {
            yield return new WaitForSeconds(Random.Range(0.2f, 0.6f));
            if (etat != Etat.Rotation && etat != Etat.Zoom) break;
            int victime = CouleurAViser();
            if (victime < 0) break;
            gomme.Attaquer(() => Repeindre(victime), () => Secouer(flashGomme, 0.6f),
                           i == 0 ? $"Et si le {cfg.couleurs[victime].nom} disparaissait ?" : "Encore une !");
            yield return null;
            while (gomme.Occupee) yield return null;
        }
        attaqueEnCours = false;
    }

    // La couleur la plus misée encore sur la roue (sinon une couleur au hasard) ; jamais la SPÉCIALE
    int CouleurAViser()
    {
        int meilleure = -1;
        for (int i = 0; i < n; i++)
        {
            if (!SurLaRoue(i)) continue;
            if (mises[i] > 0 && (meilleure < 0 || mises[i] > mises[meilleure] || (mises[i] == mises[meilleure] && Random.value < 0.5f))) meilleure = i;
        }
        if (meilleure >= 0) return meilleure;
        List<int> restantes = new List<int>();
        for (int i = 0; i < n; i++) if (SurLaRoue(i)) restantes.Add(i);
        return restantes.Count > 1 ? restantes[Random.Range(0, restantes.Count)] : -1;
    }

    bool SurLaRoue(int couleur)
    {
        for (int c = 0; c < nbCases; c++) if (caseCouleur[c] == couleur) return true;
        return false;
    }

    // La couleur entière (toutes ses cases d'un coup) est repeinte en une autre, prise au hasard : ses mises sont perdues
    void Repeindre(int victime)
    {
        List<int> autres = new List<int>();
        for (int i = 0; i < n; i++) if (i != victime && SurLaRoue(i)) autres.Add(i);
        if (autres.Count == 0) return;
        int cible = autres[Random.Range(0, autres.Count)];
        List<int> touchees = new List<int>();
        for (int c = 0; c < nbCases; c++)
            if (caseCouleur[c] == victime) { caseCouleur[c] = cible; touchees.Add(c); }
        StartCoroutine(EffetRepeinte(touchees, cfg.couleurs[cible].rgb));
        effacees.Add(victime);
        perteEffacee += mises[victime];
        int perdue = mises[victime];
        mises[victime] = 0;
        AfficherPlace(victime);
        Secouer(flashGomme, 1f);
        Sons.Jouer(Son.Efface);
        ConfigRoue.CouleurRoue v = cfg.couleurs[victime], k = cfg.couleurs[cible];
        Ecrire(info, $"La gomme a repeint le {Hex(v)} en {Hex(k)} !" + (perdue > 0 ? $"\n<size=80%><color=#FF5A5A>Ta mise de {perdue} sur le {v.nom} est perdue.</color></size>" : ""));
        MajTextes();
    }

    // Les cases repeintes passent au blanc puis prennent leur nouvelle couleur (0,45 s)
    IEnumerator EffetRepeinte(List<int> touchees, Color vers)
    {
        const float duree = 0.45f;
        for (float t = 0f; t < duree; t += Time.deltaTime)
        {
            float k = t / duree;
            Color c = k < 0.3f ? Color.Lerp(vers, Color.white, k / 0.3f) : Color.Lerp(Color.white, vers, (k - 0.3f) / 0.7f);
            foreach (int caseI in touchees) PeindreCase(caseI, c);
            maillageRoue.colors = couleursSommets;
            yield return null;
        }
        foreach (int caseI in touchees) PeindreCase(caseI, CouleurCase(caseI));
        maillageRoue.colors = couleursSommets;
    }

    // ---------- Résultat ----------

    void Regler(int resultat)
    {
        int[] posees = (int[])mises.Clone();   // pour les jetons qui voleront au retour au banc
        bool speciale = resultat == n;
        ConfigRoue.CouleurRoue c = cfg.Pari(resultat);
        int misee = mises[resultat];
        int net = 0;

        // Le pari gagnant : la mise revient, plus le gain net (série, effet du tour)
        if (misee > 0)
        {
            int gainNet = session.GainAvecEffets(Mathf.FloorToInt(misee * (c.gainReel - 1f) * multGainTour) * session.Multiplicateur);
            session.Encaisser(misee + gainNet);
            net += gainNet;
        }

        if (speciale)
        {
            // Toutes les autres mises du tour sont remboursées (la mise effacée par la gomme reste perdue)
            int rendu = miseTotale - perteEffacee - misee;
            if (rendu > 0) session.Encaisser(rendu);
            net -= perteEffacee;

            Effet e = cfg.Tirer();
            bool bonus = ConfigRoue.EstBonus(e);
            switch (e)
            {
                case Effet.GainDouble: multGainSuivant = 2f; break;
                case Effet.GainMoitie: multGainSuivant = 0.5f; break;
                case Effet.GommeBloquee: gommeBloqueeSuivant = true; break;
                case Effet.GommeDouble: gommeDoubleSuivant = true; break;
                case Effet.TempsEnPlus: tempsDeltaSuivant = cfg.secondesBonus; break;
                case Effet.TempsReduit: tempsDeltaSuivant = -cfg.secondesMalus; break;
                case Effet.JetonsOfferts: session.Encaisser(cfg.jetonsBonus); net += cfg.jetonsBonus; break;
            }
            if (net > 0) session.Victoire();
            else if (net < 0) session.Defaite(-net);
            Resultat(bonus ? "BONUS !" : "MALUS !", bonus ? Or : Malus, ConfigRoue.NomEffet(e), bonus);
            Sons.Jouer(bonus ? Son.Fanfare : Son.Grogne);
            Secouer(bonus ? flashOr : flashRouge, bonus ? 1.4f : 1f);
            if (gomme != null) gomme.Reagir(!bonus);
            string gains = miseTotale == 0 ? "" : misee > 0 ? $"  ·  <color=#F2CC4E>+{net}</color>" : "  ·  mises remboursées";
            Ecrire(info, $"{Hex(c)} : <color={(bonus ? "#66FF66>BONUS" : "#FF5A5A>MALUS")}</color>, {cfg.DetailEffet(e)}{gains}");
            StartCoroutine(JetonsApresRetour(posees, resultat, misee + Mathf.Max(0, net), true));
            return;
        }

        int perdues = miseTotale - misee;   // les autres paris, et la couleur effacée
        net -= perdues;
        if (miseTotale == 0)
        {
            Resultat(c.nom, c.rgb, "", false);
            Ecrire(info, $"La roue s'arrête sur le {Hex(c)}.");
        }
        else if (net > 0)
        {
            session.Victoire();
            Resultat(c.nom + " !", c.rgb, $"+{net}", multGainTour > 1f);
            Secouer(flashOr, 1f);
            if (gomme != null) gomme.Reagir(false);
            Ecrire(info, $"Gagné sur le {Hex(c)} : <color=#F2CC4E>+{net}</color>");
        }
        else if (net == 0)
        {
            Sons.Jouer(Son.Egalite);
            Resultat(c.nom, c.rgb, "0", false);
            Ecrire(info, $"Le {Hex(c)} : ni gagné, ni perdu.");
        }
        else
        {
            session.Defaite(-net);
            Resultat(c.nom, c.rgb, $"{net}", false);
            Secouer(flashRouge, 0.8f);
            if (gomme != null) gomme.Reagir(true);
            Ecrire(info, misee > 0 ? $"Le {Hex(c)}, mais tu as misé plus ailleurs : <color=#FF5A5A>{net}</color>" : $"Le {Hex(c)}... perdu. Hihi.");
        }
        StartCoroutine(JetonsApresRetour(posees, resultat, misee + Mathf.Max(0, net + perdues), false));
    }

    // posees : les mises du tour (la couleur effacée n'y est plus) ; rendu : ce qui revient du pari gagnant.
    // toutRendu : case SPÉCIALE, les autres mises reviennent aussi.
    IEnumerator JetonsApresRetour(int[] posees, int gagnant, int rendu, bool toutRendu)
    {
        while (etat != Etat.Mise) yield return null;   // revenu au banc (NouveauTour)
        for (int i = 0; i < posees.Length; i++)
        {
            if (posees[i] <= 0) continue;
            if (i == gagnant) JetonsVolants.Gagner(this, PointPlace(i), rendu);
            else if (toutRendu) JetonsVolants.Gagner(this, PointPlace(i), posees[i]);
            else JetonsVolants.Perdre(this, PointPlace(i), gomme != null ? gomme.transform.position : roue.position, posees[i]);
        }
    }

    void Resultat(string mot, Color couleur, string chiffre, bool fort)
    {
        if (hud != null) hud.AfficherResultat(mot, Color.Lerp(couleur, Color.white, 0.15f), chiffre, fort);
    }

    void Secouer(Color flash, float force)
    {
        if (hud == null) return;
        hud.LancerFlash(flash);
        hud.Trembler(force);
    }

    void Retour()
    {
        etat = Etat.Retour;
        SceneManager.LoadScene(session.sceneHub);
    }

    // Bouton appuyé, sauf pendant la démonstration ou un tutoriel
    static bool Appui(string bouton) => !AttractMode.EntreesBloquees && Input.GetButtonDown(bouton);

    // ---------- Textes ----------

    static string Hex(ConfigRoue.CouleurRoue c)
    {
        Color k = c.rgb.grayscale < 0.2f ? Or : Color.Lerp(c.rgb, Color.white, 0.25f);   // SPÉCIALE (sombre) : en or
        return $"<color=#{ColorUtility.ToHtmlStringRGB(k)}><b>{c.nom}</b></color>";
    }

    void MajTextes()
    {
        if (etat != Etat.Mise) { MajPanneau(); return; }
        ConfigRoue.CouleurRoue c = cfg.Pari(choix);
        bool credit = session.Jetons < ValeurJeton;
        string detail = choix == n ? "  ·  remboursé + bonus ou malus" : $"  ·  {c.cases} cases sur {nbCases}";
        Ecrire(info, $"{Hex(c)} {ConfigRoue.TexteGain(c.gainReel)}{detail}" +
                     (credit ? "  <color=#FF5050>(à crédit)</color>" : "") +
                     $"\n<size=75%>◄ ► pari   ·   B1 : miser {ValeurJeton} (martèle !)   ·   ▲ ▼ jeton   ·   B2 : {(miseTotale > 0 ? "reprendre" : "quitter")}</size>");
        MajPanneau();
    }

    void MajPanneau()
    {
        if (hud == null || hud.panneau == null) return;
        System.Text.StringBuilder sb = new System.Text.StringBuilder("<b>TES MISES</b>\n<size=40%> </size>\n");
        bool aucune = true;
        for (int i = 0; i < Paris; i++)
            if (mises[i] > 0) { aucune = false; sb.Append(Hex(cfg.Pari(i))).Append("  ").Append(mises[i]).Append('\n'); }
        if (aucune) sb.Append("<size=80%><color=#A09080>aucune</color></size>\n");
        sb.Append("<size=40%> </size>\n<size=80%>JETON <color=#F2CC4E>").Append(ValeurJeton).Append("</color></size>");
        if (effetsTour.Count > 0) sb.Append("\n<size=65%>CE TOUR : ").Append(string.Join(" · ", effetsTour)).Append("</size>");
        Ecrire(hud.panneau, sb.ToString());
    }

    static void Ecrire(TMP_Text t, string s)
    {
        if (t != null && t.text != s) t.text = s;
    }

    // ---------- Le banc (5 couleurs + SPÉCIALE) ----------

    void PreparerBanc()
    {
        texteBanc = new string[Paris];
        for (int i = 0; banc != null && i < banc.Length; i++)
        {
            PlaceBanc p = banc[i];
            bool utilisee = i < Paris;
            if (p.plaque != null) p.plaque.transform.parent.gameObject.SetActive(utilisee);
            if (!utilisee) continue;
            ConfigRoue.CouleurRoue c = cfg.Pari(i);
            Palette.Peindre(p.plaque, c.rgb, 0.15f);
            if (p.texte != null)
            {
                texteBanc[i] = $"<b>{c.nom}</b>\n<size=150%><b>{ConfigRoue.TexteGain(c.gainReel)}</b></size>" +
                               (i == n ? "\n<size=70%>BONUS / MALUS</size>" : "");
                p.texte.text = texteBanc[i];
                p.texte.color = i == n ? Or : c.rgb.grayscale > 0.5f ? Sombre : Color.white;
            }
        }
    }

    void MajBanc()
    {
        for (int i = 0; banc != null && i < banc.Length && i < Paris; i++)
        {
            bool choisi = i == choix;
            if (banc[i].cadre != null) Palette.Peindre(banc[i].cadre, choisi ? Or : CadreEteint, choisi ? 0.6f : 0f);
            if (banc[i].plaque != null) banc[i].plaque.transform.parent.localScale = Vector3.one * (choisi ? 1.08f : 1f);
        }
    }

    void AfficherPlace(int i)
    {
        if (banc == null || i >= banc.Length) return;
        if (banc[i].pile != null) banc[i].pile.Afficher(mises[i], "");
        if (banc[i].texte == null || texteBanc == null) return;
        string s = texteBanc[i] + (mises[i] > 0 ? $"\n<size=90%><b>MISE {mises[i]}</b></size>" : effacees.Contains(i) ? "\n<size=90%><b><color=#FF3030>EFFACÉ</color></b></size>" : "");
        Ecrire(banc[i].texte, s);
    }

    Vector3 PointPlace(int i) => banc != null && i < banc.Length && banc[i].pile != null ? banc[i].pile.Sommet + Vector3.back * 0.3f : roue.position;

    // ---------- La roue (créée en jeu, d'après la config) ----------

    // Un seul mesh pour toute la roue, coloré par sommet. Par case, trois anneaux : moyeu, case, bord.
    // Avec l'image de la créa (cases blanches) : texture de la roue, le moyeu et le bord restent blancs (= l'image),
    // l'anneau des cases prend la couleur de la case. Sans image : moyeu et bord dorés, fines séparations sombres.
    const int SegmentsParCase = 3;

    void ConstruireRoue()
    {
        nbCases = cfg.NbCases;
        pasCase = 360f / nbCases;
        caseCouleur = (int[])cfg.cases.Clone();
        if (roue == null) return;

        Sprite image = Art.Image("roue/roue");
        float rBord, rCasesExt, rCasesInt;
        if (image != null)
        {
            rBord = rayon + largeurBord;
            rCasesExt = rBord * cfg.rayonCasesExterieur;
            rCasesInt = rBord * cfg.rayonCasesInterieur;
        }
        else { rBord = rayon + largeurBord; rCasesExt = rayon; rCasesInt = rayonMoyeu; }
        Color moyeu = image != null ? Color.white : Or;
        Color bord = image != null ? Color.white : Or * 0.8f;

        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Color> col = new List<Color>();
        List<int> tri = new List<int>();
        premierSommet = new int[nbCases];
        sommetsParCase = (SegmentsParCase + 1) * 2;
        Rect r = image != null ? image.textureRect : new Rect(0, 0, 1, 1);
        Vector2 taille = image != null ? new Vector2(image.texture.width, image.texture.height) : Vector2.one;

        for (int c = 0; c < nbCases; c++)
        {
            float a0 = c * pasCase, a1 = a0 + pasCase;
            Anneau(v, uv, col, tri, 0f, rCasesInt, a0, a1, moyeu, rBord, r, taille);
            premierSommet[c] = v.Count;
            Anneau(v, uv, col, tri, rCasesInt, rCasesExt, a0, a1, CouleurCase(c), rBord, r, taille);
            Anneau(v, uv, col, tri, rCasesExt, rBord, a0, a1, bord, rBord, r, taille);
        }
        // Sans image : fines séparations sombres entre les cases (dessinées en dernier, donc par-dessus)
        if (image == null)
            for (int c = 0; c < nbCases; c++)
                Anneau(v, uv, col, tri, rCasesInt, rCasesExt, c * pasCase - 0.35f, c * pasCase + 0.35f, Sombre, rBord, r, taille, 1);

        maillageRoue = new Mesh { name = "Roue (46 cases)" };
        maillageRoue.SetVertices(v);
        maillageRoue.SetUVs(0, uv);
        maillageRoue.SetColors(col);
        maillageRoue.SetTriangles(tri, 0);
        maillageRoue.RecalculateBounds();
        maillageRoue.MarkDynamic();   // couleurs changées par la gomme
        maillages.Add(maillageRoue);
        couleursSommets = col.ToArray();
        Objet("Cases", roue, maillageRoue, MateriauSprite(image != null ? image.texture : Texture2D.whiteTexture, "Roue"));

        // Halo doux derrière la roue (pas de lumière temps réel)
        HaloDoux halo = new GameObject("Halo roue").AddComponent<HaloDoux>();
        halo.transform.SetParent(roue.parent, false);
        halo.transform.position = roue.position + new Vector3(0f, 0f, 0.3f);
        halo.transform.localScale = Vector3.one * rayon * 3.4f;
        halo.GetComponent<SpriteRenderer>().color = new Color(1f, 0.75f, 0.45f, 0.35f);

        ConstruireSpeciales(rCasesInt, rCasesExt);
        ConstruireFleche(rBord);
    }

    // Un morceau d'anneau de r0 à r1, de a0 à a1 degrés (sens horaire depuis le haut), face à la caméra (-Z).
    // UV : l'image de la roue, carrée, centrée, de rayon rImage (tournée de decalageImage).
    void Anneau(List<Vector3> v, List<Vector2> uv, List<Color> col, List<int> tri, float r0, float r1, float a0, float a1,
                Color couleur, float rImage, Rect rect, Vector2 taille, int segments = SegmentsParCase)
    {
        int b = v.Count;
        for (int i = 0; i <= segments; i++)
        {
            float a = Mathf.Lerp(a0, a1, i / (float)segments);
            float rad = a * Mathf.Deg2Rad, radImg = (a - cfg.decalageImage) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(rad), Mathf.Cos(rad), 0f);
            Vector2 dirImg = new Vector2(Mathf.Sin(radImg), Mathf.Cos(radImg));
            foreach (float rr in new[] { r0, r1 })
            {
                v.Add(dir * rr);
                Vector2 p = new Vector2(0.5f, 0.5f) + dirImg * (0.5f * rr / rImage);
                uv.Add(new Vector2((rect.x + p.x * rect.width) / taille.x, (rect.y + p.y * rect.height) / taille.y));
                col.Add(couleur);
            }
            if (i == segments) break;
            int k = b + i * 2;
            tri.Add(k); tri.Add(k + 1); tri.Add(k + 3);
            tri.Add(k); tri.Add(k + 3); tri.Add(k + 2);
        }
    }

    // Couleur d'une case d'après ce qu'elle affiche (repeinte par la gomme, restaurée au tour suivant)
    Color CouleurCase(int c) => cfg.Pari(caseCouleur[c]).rgb;

    void PeindreCase(int c, Color couleur)
    {
        for (int i = 0; i < sommetsParCase; i++) couleursSommets[premierSommet[c] + i] = couleur;
    }

    void RestaurerRoue()
    {
        if (maillageRoue == null) return;
        bool change = false;
        for (int c = 0; c < nbCases; c++)
            if (caseCouleur[c] != cfg.cases[c]) { caseCouleur[c] = cfg.cases[c]; PeindreCase(c, CouleurCase(c)); change = true; }
        if (change) maillageRoue.colors = couleursSommets;
    }

    // La case d'arrêt clignote (couleurs de ses sommets)
    IEnumerator Clignoter(int c)
    {
        Sons.Jouer(Son.Claque);
        Color normale = CouleurCase(c), claire = Color.Lerp(normale, Color.white, 0.65f);
        for (int k = 0; k < 6; k++)
        {
            PeindreCase(c, k % 2 == 0 ? claire : normale);
            maillageRoue.colors = couleursSommets;
            yield return new WaitForSeconds(0.1f);
        }
        PeindreCase(c, normale);
        maillageRoue.colors = couleursSommets;
    }

    // Les visuels des cases SPÉCIALES : un 2e mesh de 6 carrés (image de la créa, sinon un losange doré)
    void ConstruireSpeciales(float rInt, float rExt)
    {
        Sprite s = Art.Image("roue/speciale");
        List<Vector3> v = new List<Vector3>();
        List<Vector2> uv = new List<Vector2>();
        List<Color> col = new List<Color>();
        List<int> tri = new List<int>();
        float rMilieu = (rInt + rExt) * 0.5f + (rExt - rInt) * 0.18f;   // vers l'extérieur, où la case est large
        float corde = 2f * rMilieu * Mathf.Sin(pasCase * 0.5f * Mathf.Deg2Rad);
        float cote = Mathf.Min(corde * (s != null ? 0.95f : 0.62f), (rExt - rInt) * 0.6f);
        Rect r = s != null ? s.textureRect : new Rect(0, 0, 1, 1);
        Vector2 taille = s != null ? new Vector2(s.texture.width, s.texture.height) : Vector2.one;
        for (int c = 0; c < nbCases; c++)
        {
            if (cfg.cases[c] != n) continue;
            float a = (c + 0.5f) * pasCase * Mathf.Deg2Rad;
            Vector3 centre = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f) * rMilieu;
            Vector3 haut = new Vector3(Mathf.Sin(a), Mathf.Cos(a), 0f);      // vers l'extérieur
            Vector3 cote2 = new Vector3(Mathf.Cos(a), -Mathf.Sin(a), 0f);    // le long du bord
            if (s == null) { Vector3 h = haut; haut = (h + cote2).normalized; cote2 = (cote2 - h).normalized; }   // losange
            int b = v.Count;
            v.Add(centre + (-cote2 - haut) * cote * 0.5f);
            v.Add(centre + (-cote2 + haut) * cote * 0.5f);
            v.Add(centre + (cote2 + haut) * cote * 0.5f);
            v.Add(centre + (cote2 - haut) * cote * 0.5f);
            uv.Add(new Vector2(r.xMin / taille.x, r.yMin / taille.y));
            uv.Add(new Vector2(r.xMin / taille.x, r.yMax / taille.y));
            uv.Add(new Vector2(r.xMax / taille.x, r.yMax / taille.y));
            uv.Add(new Vector2(r.xMax / taille.x, r.yMin / taille.y));
            for (int k = 0; k < 4; k++) col.Add(s != null ? Color.white : Or);
            tri.Add(b); tri.Add(b + 1); tri.Add(b + 2);
            tri.Add(b); tri.Add(b + 2); tri.Add(b + 3);
        }
        if (v.Count == 0) return;
        Mesh m = new Mesh { name = "Cases spéciales" };
        m.SetVertices(v);
        m.SetUVs(0, uv);
        m.SetColors(col);
        m.SetTriangles(tri, 0);
        m.RecalculateBounds();
        maillages.Add(m);
        GameObject go = Objet("Spéciales", roue, m, MateriauSprite(s != null ? s.texture : Texture2D.whiteTexture, "Spéciales"));
        go.transform.localPosition = new Vector3(0f, 0f, -0.01f);
    }

    // La fine flèche fixe, à DROITE de la roue, pointe vers elle (image de la créa, sinon un triangle fin)
    void ConstruireFleche(float rBord)
    {
        Vector3 bout = roue.position + new Vector3(rBord - 0.12f, 0f, -0.1f);   // la pointe mord sur le bord
        Sprite s = Art.Image("roue/fleche");
        if (s != null)
        {
            // Image dessinée pointe à GAUCHE, pointe au bord gauche de l'image
            float h = 0.42f, l = h * s.bounds.size.x / s.bounds.size.y;
            SpriteRenderer sr = Art.Poser("Flèche (créa)", s, bout + new Vector3(l * 0.5f, 0f, 0f), new Vector2(l, h), 5);
            sr.transform.SetParent(roue.parent, true);
            return;
        }
        Mesh tri = new Mesh { name = "Flèche" };
        tri.vertices = new[] { new Vector3(0f, 0f, 0f), new Vector3(0.7f, 0.16f, 0f), new Vector3(0.7f, -0.16f, 0f) };
        tri.normals = new[] { Vector3.back, Vector3.back, Vector3.back };
        tri.triangles = new[] { 0, 1, 2 };
        tri.RecalculateBounds();
        maillages.Add(tri);
        GameObject f = ObjetPalette("Flèche", roue.parent, tri, Creme, 0.4f);
        f.transform.position = bout;
        Mesh bordTri = new Mesh { name = "Bord flèche" };
        bordTri.vertices = new[] { new Vector3(-0.08f, 0f, 0f), new Vector3(0.78f, 0.23f, 0f), new Vector3(0.78f, -0.23f, 0f) };
        bordTri.normals = tri.normals;
        bordTri.triangles = tri.triangles;
        bordTri.RecalculateBounds();
        maillages.Add(bordTri);
        GameObject b = ObjetPalette("Bord flèche", roue.parent, bordTri, Sombre);
        b.transform.position = bout + new Vector3(0f, 0f, 0.02f);
    }

    // Matériau non éclairé à couleur par sommet (shader des sprites), un par texture. Le modèle est dans Resources
    // (RoueCouleurSommet.mat) : il force Unity à garder ce shader dans le build WebGL, comme les modèles de la Palette.
    Material MateriauSprite(Texture texture, string nom)
    {
        Material modele = Resources.Load<Material>("RoueCouleurSommet");
        Material m = modele != null ? new Material(modele) : new Material(Shader.Find("Sprites/Default"));
        m.name = nom + " (couleur par sommet)";
        m.mainTexture = texture;
        materiaux.Add(m);
        return m;
    }

    GameObject Objet(string nom, Transform parent, Mesh m, Material mat)
    {
        GameObject go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = mat;
        return go;
    }

    GameObject ObjetPalette(string nom, Transform parent, Mesh m, Color couleur, float lueur = 0f)
    {
        GameObject go = Objet(nom, parent, m, null);
        Palette.Peindre(go.GetComponent<MeshRenderer>(), couleur, lueur);
        return go;
    }
}
