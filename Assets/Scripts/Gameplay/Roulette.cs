using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using Bonus = ConfigRoue.Bonus;

// LA ROUE DE LA FORTUNE (scène "Roulette"). Réglages : Assets/Resources/Roue/roue.json (ConfigRoue.cs).
//   6 couleurs, chacune avec un secteur de taille différente : chance de sortir proportionnelle à la taille,
//   gain inversement proportionnel (les petites couleurs rapportent plus). Le repère d'arrêt est à DROITE de la roue.
//   La roue tourne en continu ; une fois les mises fermées, elle ralentit et s'arrête sur une couleur.
//
// Deux vues (la caméra est portée par "rig", déplacé entre vueMise et vueRoue) :
//   MISE : le banc de mise au premier plan, la roue derrière. secondesMise pour miser (compte à rebours).
//          Gauche / Droite = couleur, B1 = ajoute un jeton sur la couleur (on peut marteler), Haut / Bas = valeur
//          du jeton (cran partagé avec les autres jeux), B2 = reprendre ses mises (sans mise : quitter).
//   ROUE : à la fin du temps, zoom sur la roue, qui ralentit et s'arrête. Résultat, puis retour à la vue MISE.
//
// GOMME : pendant la rotation, elle repeint une couleur entière en une autre (la plus misée, en une autre au hasard) :
//   la roue change visuellement, les mises sur la couleur effacée sont perdues. B3 = pichenette (même fenêtre de
//   réaction que dans les autres jeux : c'est la même Gomme).
// BONUS : celui de la couleur où la roue s'arrête ; il n'agit QUE sur la roue (voir ConfigRoue.Bonus).
// Gains : seul le gain net est multiplié par la série (comme au blackjack et à la machine à sous). Dette permise.
public class Roulette : MonoBehaviour
{
    enum Etat { Mise, Zoom, Rotation, Resultat, Retour }

    // Le banc a une place par couleur, posées par le générateur (Tools > Construire la scène Roulette)
    [System.Serializable]
    public class PlaceBanc
    {
        public Renderer plaque;          // repeinte à la couleur de la place
        public Renderer cadre;           // s'allume quand la place est choisie
        public TextMeshPro texte;        // gain et bonus
        public PileJetons pile;          // la mise posée
    }

    [Header("Références (remplies par Tools > Construire la scène Roulette)")]
    public Transform roue;               // tourne autour de son Z ; les secteurs sont créés en jeu
    public Transform rig;                // porte la caméra
    public Transform vueMise, vueRoue;
    public Gomme gomme;
    public HUDCasino hud;
    public TMP_Text info;                // consignes (bandeau du bas)
    public TMP_Text compteARebours;      // gros chiffre du temps de mise
    public PlaceBanc[] banc;

    [Header("Roue (géométrie)")]
    public float rayon = 3.2f;
    public float rayonMoyeu = 0.65f;

    [Header("Entrées")]
    public string boutonMise = "P1_B1";
    public string boutonRetour = "P1_B2";

    static readonly Color Or = new Color(0.95f, 0.80f, 0.30f), CadreEteint = new Color(0.16f, 0.10f, 0.08f),
                          Sombre = new Color(0.10f, 0.05f, 0.05f), Creme = new Color(0.95f, 0.91f, 0.85f);
    static readonly Color flashOr = new Color(1f, 0.82f, 0.3f, 0.6f), flashRouge = new Color(1f, 0.1f, 0.1f, 0.5f),
                          flashGomme = new Color(1f, 0.62f, 0.85f, 0.35f);

    ConfigRoue cfg;
    Partie session;
    Etat etat = Etat.Mise;
    readonly Manette manette = new Manette();

    // La roue
    int n;                               // nombre de couleurs
    float[] debutSecteur, largeurSecteur;   // degrés, sens horaire depuis le haut de la roue
    int[] couleurDuSecteur;              // couleur affichée par chaque secteur (la gomme en repeint un)
    MeshRenderer[] rendusSecteur;
    TextMeshPro[] textesSecteur;
    float angleRoue;                     // rotation de la roue (sens trigo, degrés)
    int secteurVu = -1;
    readonly List<Mesh> maillages = new List<Mesh>();

    // Le tour en cours
    int[] mises;
    int miseTotale, choix, indexJeton;
    bool tourOuvert;                     // la 1re mise a été payée (Partie.MiserADette)
    float finMise;
    int effacee = -1, perteEffacee;
    bool gommeBloquee, gommeBloqueeSuivant;
    float tempsEnPlus;
    int secAffichee = -1;
    string[] texteBanc;                  // nom, gain, bonus de chaque place (la mise s'ajoute dessous)

    void Start()
    {
        cfg = ConfigRoue.Active;
        session = Partie.Obtenir();
        n = cfg.couleurs.Length;
        mises = new int[n];
        indexJeton = Mathf.Clamp(session.IndexMise, 0, cfg.valeursJeton.Length - 1);
        if (banc != null && banc.Length < n) Debug.LogWarning($"Roulette : {n} couleurs mais {banc.Length} places sur le banc (régénérer la scène).");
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
        System.Array.Clear(mises, 0, n);
        miseTotale = 0;
        tourOuvert = false;
        effacee = -1;
        perteEffacee = 0;
        gommeBloquee = gommeBloqueeSuivant;
        gommeBloqueeSuivant = false;
        RestaurerRoue();
        finMise = Time.time + cfg.secondesMise + tempsEnPlus;
        tempsEnPlus = 0f;
        secAffichee = -1;
        if (compteARebours != null) compteARebours.gameObject.SetActive(true);
        for (int i = 0; i < n; i++) AfficherPlace(i);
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
        int c = Mathf.Clamp(choix + sens, 0, Mathf.Min(n, PlacesBanc) - 1);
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

    // Un appui = un jeton de plus sur la couleur choisie (dette permise, plafond par tour)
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
        System.Array.Clear(mises, 0, n);
        miseTotale = 0;
        for (int i = 0; i < n; i++) AfficherPlace(i);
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

        // La gomme vise la couleur la plus misée, pendant que la roue tourne encore
        if (miseTotale > 0 && !gommeBloquee && gomme != null && Random.value < cfg.chanceGomme + session.BonusChanceGomme)
            StartCoroutine(AttaqueGomme());

        etat = Etat.Rotation;
        float plein = Random.Range(0.4f, 0.9f);   // encore un peu à pleine vitesse
        for (float t = 0f; t < plein; t += Time.deltaTime) { Tourner(angleRoue + cfg.vitesseTour * Time.deltaTime); yield return null; }
        yield return Ralentir();

        // Elle a pu attaquer tard : on attend qu'elle ait fini (elle peut encore repeindre la couleur gagnante)
        while (gomme != null && gomme.Occupee) yield return null;

        int secteur = SecteurSousRepere();
        int gagnante = couleurDuSecteur[secteur];
        yield return Clignoter(secteur);
        Regler(gagnante);

        etat = Etat.Resultat;
        yield return new WaitForSeconds(cfg.dureeResultat);
        if (hud != null) hud.MasquerResultat();
        yield return Deplacer(vueMise);
        NouveauTour();
    }

    // Ralenti jusqu'à un point tiré au hasard sur les 360° : chaque couleur sort proportionnellement à sa taille.
    // angle(u) = A0 + D (1 - (1 - u)^p), vitesse de départ = vitesse de rotation (pas d'à-coup), arrêt en douceur.
    IEnumerator Ralentir()
    {
        float v = Mathf.Max(10f, cfg.vitesseTour);
        float cible = Random.Range(0f, 360f);                  // point de la roue (sens horaire depuis son haut)
        float a0 = angleRoue;
        float dMin = v * cfg.dureeRalentiMin / 3f;
        float af = a0 + dMin + Mathf.Repeat(cible - 90f - (a0 + dMin), 360f);   // repère à droite : angle + 90° = point visé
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
        int s = SecteurSousRepere();
        if (s != secteurVu) { secteurVu = s; Sons.Jouer(Son.Clac); }   // tic à chaque couleur qui passe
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

    // ---------- La gomme ----------

    IEnumerator AttaqueGomme()
    {
        yield return new WaitForSeconds(Random.Range(0.2f, 0.7f));
        if (etat != Etat.Rotation && etat != Etat.Zoom) yield break;
        int victime = CouleurLaPlusMisee();
        if (victime < 0) yield break;
        gomme.Attaquer(() => Repeindre(victime), () => Secouer(flashGomme, 0.6f), $"Et si le {cfg.couleurs[victime].nom} disparaissait ?");
    }

    int CouleurLaPlusMisee()
    {
        int meilleure = -1;
        for (int i = 0; i < n; i++)
            if (mises[i] > 0 && (meilleure < 0 || mises[i] > mises[meilleure] || (mises[i] == mises[meilleure] && Random.value < 0.5f))) meilleure = i;
        return meilleure;
    }

    // La couleur entière est repeinte en une autre, prise au hasard : ses mises sont perdues
    void Repeindre(int victime)
    {
        int cible = (victime + Random.Range(1, n)) % n;
        effacee = victime;
        for (int s = 0; s < n; s++)
            if (couleurDuSecteur[s] == victime) { couleurDuSecteur[s] = cible; HabillerSecteur(s); }
        perteEffacee = mises[victime];
        mises[victime] = 0;
        AfficherPlace(victime);
        Secouer(flashGomme, 1f);
        ConfigRoue.CouleurRoue v = cfg.couleurs[victime], c = cfg.couleurs[cible];
        Ecrire(info, $"La gomme a repeint le {Hex(v)} en {Hex(c)} !" + (perteEffacee > 0 ? $"\n<size=80%><color=#FF5A5A>Ta mise de {perteEffacee} sur le {v.nom} est perdue.</color></size>" : ""));
        MajTextes();
    }

    // ---------- Résultat ----------

    void Regler(int gagnante)
    {
        ConfigRoue.CouleurRoue c = cfg.couleurs[gagnante];
        Bonus b = c.sorteBonus;
        int misee = mises[gagnante];
        int perdues = miseTotale - misee;   // les autres couleurs, et la couleur effacée
        int[] posees = (int[])mises.Clone();   // pour les jetons qui voleront au retour au banc
        int net = 0;

        if (misee > 0)
        {
            float mult = b == Bonus.GainDouble ? 2f : b == Bonus.GainTriple ? 3f : 1f;
            // Seul le gain net est multiplié (série, bonus), la mise revient telle quelle
            int gainNet = session.GainAvecEffets(Mathf.FloorToInt(misee * (c.gainReel - 1f) * mult) * session.Multiplicateur);
            session.Encaisser(misee + gainNet);
            net += gainNet;
        }
        // La mise effacée par la gomme reste perdue, même remboursée
        if (b == Bonus.MiseRemboursee && perdues > perteEffacee)
        {
            session.Encaisser(perdues - perteEffacee);
            perdues = perteEffacee;
        }
        if (b == Bonus.JetonsBonus && miseTotale > 0)
        {
            session.Encaisser(cfg.jetonsBonus);
            net += cfg.jetonsBonus;
        }
        if (b == Bonus.GommeBloquee) gommeBloqueeSuivant = true;
        if (b == Bonus.TempsBonus) tempsEnPlus = cfg.secondesBonus;
        net -= perdues;

        string bonus = b != Bonus.Aucun ? $"\n<color=#66FF66>BONUS {ConfigRoue.NomBonus(b)}</color> : {cfg.DetailBonus(b)}" : "";
        if (miseTotale == 0)
        {
            Resultat(c.nom, c.rgb, "", false);
            Ecrire(info, $"La roue s'arrête sur le {Hex(c)}.{bonus}");
        }
        else if (net > 0)
        {
            session.Victoire();
            bool gros = c.chance < 0.12f;
            Resultat(c.nom + " !", c.rgb, $"+{net}", gros);
            if (gros) Sons.Jouer(Son.Fanfare);
            Secouer(flashOr, gros ? 1.6f : 1f);
            if (gomme != null) gomme.Reagir(false);
            Ecrire(info, $"Gagné sur le {Hex(c)} : <color=#F2CC4E>+{net}</color>{bonus}");
        }
        else if (net == 0)
        {
            Sons.Jouer(Son.Egalite);   // ni gagné ni perdu (remboursé)
            Resultat(c.nom, c.rgb, "REMBOURSÉ", false);
            Ecrire(info, $"Le {Hex(c)} : ni gagné, ni perdu.{bonus}");
        }
        else
        {
            session.Defaite(-net);
            Resultat(c.nom, c.rgb, $"{net}", false);
            Secouer(flashRouge, 0.8f);
            if (gomme != null) gomme.Reagir(true);
            Ecrire(info, (misee > 0 ? $"Le {Hex(c)}, mais tu as misé plus ailleurs : <color=#FF5A5A>{net}</color>" : $"Le {Hex(c)}... perdu. Hihi.") + bonus);
        }

        // Les jetons volent quand on est revenu au banc
        StartCoroutine(JetonsApresRetour(posees, gagnante, misee + Mathf.Max(0, net + perdues)));
    }

    // posees : les mises du tour (la couleur effacée n'y est plus) ; rendu : ce qui revient de la couleur gagnante
    IEnumerator JetonsApresRetour(int[] posees, int gagnante, int rendu)
    {
        while (etat != Etat.Mise) yield return null;   // revenu au banc (NouveauTour)
        for (int i = 0; i < posees.Length; i++)
        {
            if (posees[i] <= 0) continue;
            if (i == gagnante) JetonsVolants.Gagner(this, PointPlace(i), rendu);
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

    static string Hex(ConfigRoue.CouleurRoue c) => $"<color=#{ColorUtility.ToHtmlStringRGB(Color.Lerp(c.rgb, Color.white, 0.25f))}><b>{c.nom}</b></color>";

    void MajTextes()
    {
        if (etat != Etat.Mise) { MajPanneau(); return; }
        ConfigRoue.CouleurRoue c = cfg.couleurs[choix];
        bool credit = session.Jetons < ValeurJeton;
        Ecrire(info, $"{Hex(c)} {ConfigRoue.TexteGain(c.gainReel)}" +
                     (c.sorteBonus != Bonus.Aucun ? $"  ·  bonus : {cfg.DetailBonus(c.sorteBonus)}" : "") +
                     (credit ? "  <color=#FF5050>(à crédit)</color>" : "") +
                     $"\n<size=75%>◄ ► couleur   ·   B1 : miser {ValeurJeton} (martèle !)   ·   ▲ ▼ jeton   ·   B2 : {(miseTotale > 0 ? "reprendre" : "quitter")}</size>");
        MajPanneau();
    }

    void MajPanneau()
    {
        if (hud == null || hud.panneau == null) return;
        System.Text.StringBuilder sb = new System.Text.StringBuilder("<b>TES MISES</b>\n<size=40%> </size>\n");
        bool aucune = true;
        for (int i = 0; i < n; i++)
            if (mises[i] > 0) { aucune = false; sb.Append(Hex(cfg.couleurs[i])).Append("  ").Append(mises[i]).Append('\n'); }
        if (aucune) sb.Append("<size=80%><color=#A09080>aucune</color></size>\n");
        sb.Append("<size=40%> </size>\n<size=80%>JETON <color=#F2CC4E>").Append(ValeurJeton).Append("</color></size>");
        if (gommeBloquee) sb.Append("\n<size=70%><color=#66FF66>GOMME BLOQUÉE</color></size>");
        Ecrire(hud.panneau, sb.ToString());
    }

    static void Ecrire(TMP_Text t, string s)
    {
        if (t != null && t.text != s) t.text = s;
    }

    // ---------- Le banc ----------

    const int PlacesBanc = 6;

    void PreparerBanc()
    {
        texteBanc = new string[n];
        for (int i = 0; banc != null && i < banc.Length; i++)
        {
            PlaceBanc p = banc[i];
            bool utilisee = i < n;
            if (p.plaque != null) p.plaque.transform.parent.gameObject.SetActive(utilisee);
            if (!utilisee) continue;
            ConfigRoue.CouleurRoue c = cfg.couleurs[i];
            Palette.Peindre(p.plaque, c.rgb, 0.15f);
            if (p.texte != null)
            {
                texteBanc[i] = $"<b>{c.nom}</b>\n<size=150%><b>{ConfigRoue.TexteGain(c.gainReel)}</b></size>" +
                               (c.sorteBonus != Bonus.Aucun ? $"\n<size=70%>{ConfigRoue.NomBonus(c.sorteBonus)}</size>" : "");
                p.texte.text = texteBanc[i];
                p.texte.color = c.rgb.grayscale > 0.5f ? Sombre : Color.white;
            }
        }
    }

    void MajBanc()
    {
        for (int i = 0; banc != null && i < banc.Length && i < n; i++)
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
        string s = texteBanc[i] + (mises[i] > 0 ? $"\n<size=90%><b>MISE {mises[i]}</b></size>" : i == effacee ? "\n<size=90%><b><color=#FF3030>EFFACÉ</color></b></size>" : "");
        Ecrire(banc[i].texte, s);
    }

    Vector3 PointPlace(int i) => banc != null && i < banc.Length && banc[i].pile != null ? banc[i].pile.Sommet + Vector3.back * 0.3f : roue.position;

    // ---------- La roue (créée en jeu, d'après la config) ----------

    // Secteur sous le repère, à droite : le point de la roue à angleRoue + 90° dans le sens horaire depuis son haut
    int SecteurSousRepere()
    {
        float a = Mathf.Repeat(angleRoue + 90f, 360f);
        for (int s = 0; s < n; s++)
            if (a < debutSecteur[s] + largeurSecteur[s]) return s;
        return n - 1;
    }

    void ConstruireRoue()
    {
        debutSecteur = new float[n];
        largeurSecteur = new float[n];
        couleurDuSecteur = new int[n];
        rendusSecteur = new MeshRenderer[n];
        textesSecteur = new TextMeshPro[n];
        float debut = 0f;
        for (int s = 0; s < n; s++)
        {
            debutSecteur[s] = debut;
            largeurSecteur[s] = cfg.couleurs[s].chance * 360f;
            couleurDuSecteur[s] = s;
            debut += largeurSecteur[s];
        }
        if (roue == null) return;

        // Fond : bord doré, et un halo doux derrière la roue (pas de lumière temps réel)
        Objet("Bord", roue, MeshSecteur(0f, rayon + 0.22f, 0f, 360f, 0.02f), Or * 0.8f);
        HaloDoux halo = new GameObject("Halo roue").AddComponent<HaloDoux>();
        halo.transform.SetParent(roue.parent, false);
        halo.transform.position = roue.position + new Vector3(0f, 0f, 0.3f);
        halo.transform.localScale = Vector3.one * rayon * 3.4f;
        halo.GetComponent<SpriteRenderer>().color = new Color(1f, 0.75f, 0.45f, 0.35f);

        // Un objet par secteur (une couleur chacun) : la gomme repeint un objet entier, sans rien recréer
        for (int s = 0; s < n; s++)
        {
            float a0 = debutSecteur[s], a1 = a0 + largeurSecteur[s];
            rendusSecteur[s] = Objet("Secteur " + cfg.couleurs[s].nom, roue, MeshSecteur(rayonMoyeu, rayon, a0, a1, 0f), cfg.couleurs[s].rgb).GetComponent<MeshRenderer>();

            // Le gain, écrit le long du rayon
            float mid = (a0 + a1) * 0.5f * Mathf.Deg2Rad;
            float corde = 2f * rayon * 0.62f * Mathf.Sin(Mathf.Min(170f, largeurSecteur[s]) * Mathf.Deg2Rad / 2f);
            TextMeshPro t = new GameObject("Gain " + cfg.couleurs[s].nom).AddComponent<TextMeshPro>();
            t.transform.SetParent(roue, false);
            float r = (rayonMoyeu + rayon) * 0.55f;
            t.transform.localPosition = new Vector3(Mathf.Sin(mid) * r, Mathf.Cos(mid) * r, -0.03f);
            t.transform.localRotation = Quaternion.Euler(0f, 0f, 90f - mid * Mathf.Rad2Deg);
            t.rectTransform.sizeDelta = new Vector2((rayon - rayonMoyeu) * 0.85f, Mathf.Max(0.3f, corde * 0.9f));
            t.alignment = TextAlignmentOptions.Center;
            t.enableAutoSizing = true;
            t.fontSizeMin = 0.5f;
            t.fontSizeMax = 6f;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.isTextObjectScaleStatic = true;   // la roue tourne : le texte n'est pas recalculé
            textesSecteur[s] = t;
            HabillerSecteur(s);
        }

        // Séparations fines, en un seul objet
        List<CombineInstance> traits = new List<CombineInstance>();
        for (int s = 0; s < n; s++)
            traits.Add(new CombineInstance { mesh = MeshSecteur(rayonMoyeu, rayon, debutSecteur[s] - 0.5f, debutSecteur[s] + 0.5f, -0.01f, false), transform = Matrix4x4.identity });
        Mesh m = new Mesh { name = "Séparations" };
        m.CombineMeshes(traits.ToArray());
        foreach (CombineInstance c in traits) Destroy(c.mesh);
        maillages.Add(m);
        Objet("Séparations", roue, m, Sombre);

        Objet("Moyeu", roue, MeshSecteur(0f, rayonMoyeu, 0f, 360f, -0.02f), Or, 0.25f);

        // Le repère, à DROITE de la roue (ne tourne pas), pointe vers la roue
        Mesh tri = new Mesh { name = "Repère" };
        tri.vertices = new[] { new Vector3(-0.42f, 0f, 0f), new Vector3(0.35f, 0.38f, 0f), new Vector3(0.35f, -0.38f, 0f) };
        tri.normals = new[] { Vector3.back, Vector3.back, Vector3.back };
        tri.triangles = new[] { 0, 1, 2 };
        tri.RecalculateBounds();
        maillages.Add(tri);
        GameObject repere = Objet("Repère", roue.parent, tri, Creme, 0.4f);
        repere.transform.position = roue.position + new Vector3(rayon + 0.55f, 0f, -0.1f);
        Mesh bordTri = new Mesh { name = "Bord repère" };
        bordTri.vertices = new[] { new Vector3(-0.56f, 0f, 0f), new Vector3(0.45f, 0.5f, 0f), new Vector3(0.45f, -0.5f, 0f) };
        bordTri.normals = tri.normals;
        bordTri.triangles = tri.triangles;
        bordTri.RecalculateBounds();
        maillages.Add(bordTri);
        GameObject bord = Objet("Bord repère", roue.parent, bordTri, Sombre);
        bord.transform.position = repere.transform.position + new Vector3(0.02f, 0f, 0.02f);
    }

    // Couleur et texte d'un secteur d'après la couleur qu'il affiche (repeint par la gomme, restauré au tour suivant)
    void HabillerSecteur(int s)
    {
        ConfigRoue.CouleurRoue c = cfg.couleurs[couleurDuSecteur[s]];
        Palette.Peindre(rendusSecteur[s], c.rgb);   // matériaux partagés : un par couleur
        TextMeshPro t = textesSecteur[s];
        t.text = ConfigRoue.TexteGain(c.gainReel);
        t.color = c.rgb.grayscale > 0.5f ? Sombre : Color.white;
    }

    void RestaurerRoue()
    {
        if (rendusSecteur == null || rendusSecteur.Length == 0 || rendusSecteur[0] == null) return;
        for (int s = 0; s < n; s++)
            if (couleurDuSecteur[s] != s) { couleurDuSecteur[s] = s; HabillerSecteur(s); }
    }

    // Le secteur gagnant clignote (une part claire posée dessus)
    IEnumerator Clignoter(int s)
    {
        Sons.Jouer(Son.Claque);
        Color clair = Color.Lerp(cfg.couleurs[couleurDuSecteur[s]].rgb, Color.white, 0.6f);
        Mesh m = MeshSecteur(rayonMoyeu, rayon + 0.22f, debutSecteur[s], debutSecteur[s] + largeurSecteur[s], -0.025f, false);
        GameObject eclat = Objet("Éclat", roue, m, clair, 0.5f);
        for (int k = 0; k < 6; k++)
        {
            eclat.SetActive(k % 2 == 0);
            yield return new WaitForSeconds(0.1f);
        }
        Destroy(eclat);
        Destroy(m);
    }

    GameObject Objet(string nom, Transform parent, Mesh m, Color couleur, float lueur = 0f)
    {
        GameObject go = new GameObject(nom);
        go.transform.SetParent(parent, false);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        Palette.Peindre(r, couleur, lueur);
        return go;
    }

    // Part d'anneau entre r0 et r1, de a0 à a1 degrés (sens horaire depuis le haut), face à la caméra (-Z)
    Mesh MeshSecteur(float r0, float r1, float a0, float a1, float z, bool garder = true)
    {
        int k = Mathf.Max(2, Mathf.CeilToInt((a1 - a0) / 3f));   // un sommet tous les 3° : bord bien rond
        Vector3[] v = new Vector3[(k + 1) * 2];
        Vector3[] normales = new Vector3[v.Length];
        int[] tri = new int[k * 6];
        for (int i = 0; i <= k; i++)
        {
            float ang = Mathf.Lerp(a0, a1, i / (float)k) * Mathf.Deg2Rad;
            Vector3 dir = new Vector3(Mathf.Sin(ang), Mathf.Cos(ang), 0f);
            v[i * 2] = dir * r0 + new Vector3(0f, 0f, z);
            v[i * 2 + 1] = dir * r1 + new Vector3(0f, 0f, z);
            normales[i * 2] = normales[i * 2 + 1] = Vector3.back;
            if (i < k)
            {
                int b = i * 2, o = i * 6;
                tri[o] = b; tri[o + 1] = b + 1; tri[o + 2] = b + 3;
                tri[o + 3] = b; tri[o + 4] = b + 3; tri[o + 5] = b + 2;
            }
        }
        Mesh m = new Mesh { name = "Secteur" };
        m.vertices = v;
        m.normals = normales;
        m.triangles = tri;
        m.RecalculateBounds();
        if (garder) maillages.Add(m);
        return m;
    }
}
