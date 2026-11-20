using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;

// Blackjack : le joueur décide, la gomme brouille.
//   MISE   : Haut/Bas = mise, B1 = distribuer, B2 = partir.
//   JOUEUR : B1 = carte, B2 = rester, B4 = doubler (sur les 2 premières cartes).
//            Quand la gomme attaque une carte qu'on vient de tirer, elle l'efface : sa valeur compte
//            toujours mais s'affiche "?" (et le total aussi). Il faut s'en souvenir. B3 = pichenette.
//   CROUPIER : tire jusqu'à 17.
// Gains : victoire x2, blackjack x2.5, égalité remboursée (mise comprise), multiplicateur de série appliqué.
public class Blackjack : MonoBehaviour
{
    enum Etat { Mise, Joueur, Croupier, Fini }

    [Header("Références (remplies par Tools > Construire la scène Blackjack)")]
    public Transform ancreJoueur;       // les cartes du joueur s'alignent à partir d'ici
    public Transform ancreCroupier;
    public TextMeshPro totalJoueur;
    public TextMeshPro totalCroupier;
    public TextMeshPro info;
    public Gomme gomme;

    [Header("Entrées")]
    public string boutonA = "P1_B1";
    public string boutonB = "P1_B2";
    public string boutonDoubler = "P1_B4";

    [Header("Équilibrage")]
    public int[] mises = { 1, 5, 10, 25 };
    public float chanceGommeBase = 0.35f;  // par carte tirée, + 0.1 par cran de mise
    public float delaiCroupier = 0.7f;
    public bool retourAuCasinoApresTour = false; // la chauffe remplace l'interdiction de rester

    class Carte
    {
        public int rang;                // 1 = As, 11 = Valet, 12 = Dame, 13 = Roi
        public bool cachee, effacee;
        public TextMeshPro texte;
        public int Valeur => rang > 10 ? 10 : rang;
        public string Nom => rang == 1 ? "A" : rang == 11 ? "V" : rang == 12 ? "D" : rang == 13 ? "R" : rang.ToString();
    }

    Etat etat = Etat.Mise;
    int indexMise = 1, misePlacee;
    List<int> paquet = new List<int>();
    List<Carte> mainJoueur = new List<Carte>(), mainCroupier = new List<Carte>();
    List<GameObject> objetsCartes = new List<GameObject>();
    Manette manette = new Manette();
    GameSession session;

    void Start()
    {
        session = GameSession.Get();
        indexMise = Mathf.Clamp(session.IndexMise, 0, mises.Length - 1);
        totalJoueur.text = totalCroupier.text = "";
        AfficherMise();
    }

    void Update()
    {
        if (!session.EnCours) return;
        if (etat == Etat.Mise) UpdateMise();
        else if (etat == Etat.Joueur) UpdateJoueur();
    }

    // ---------- MISE ----------

    void UpdateMise()
    {
        int dy = manette.Pas().y;
        if (dy != 0) { indexMise = Mathf.Clamp(indexMise + dy, 0, mises.Length - 1); session.IndexMise = indexMise; AfficherMise(); }

        if (Input.GetButtonDown(boutonB)) { Retour(); return; }
        if (Input.GetButtonDown(boutonA))
        {
            if (!session.Miser(mises[indexMise])) { info.text = "Pas assez de jetons !"; return; }
            misePlacee = mises[indexMise];
            session.Chauffer(NomMachine);
            Distribuer();
        }
    }

    const string NomMachine = "Blackjack";

    void AfficherMise()
    {
        info.text = $"MISE : <b>{mises[indexMise]}</b>   {session.TexteChaleur(NomMachine)}\n<size=60%>Haut/Bas : mise   B1 : distribuer   B2 : partir</size>";
    }

    void Distribuer()
    {
        NouveauPaquet();
        Tirer(mainJoueur, ancreJoueur, false);
        Tirer(mainCroupier, ancreCroupier, false);
        Tirer(mainJoueur, ancreJoueur, false);
        Tirer(mainCroupier, ancreCroupier, true);   // carte cachée
        AfficherTotaux();

        if (Total(mainJoueur) == 21) { StartCoroutine(TourCroupier()); return; } // blackjack d'entrée
        etat = Etat.Joueur;
        AfficherConsigneJoueur();
    }

    // ---------- JOUEUR ----------

    void UpdateJoueur()
    {
        if (Input.GetButtonDown(boutonA))
        {
            TirerAvecGomme();
            if (Total(mainJoueur) > 21) { StartCoroutine(Fin(0, "SAUTÉ ! (" + Total(mainJoueur) + ")")); return; }
            if (Total(mainJoueur) == 21) { StartCoroutine(TourCroupier()); return; }
            AfficherConsigneJoueur();
        }
        else if (Input.GetButtonDown(boutonB))
        {
            StartCoroutine(TourCroupier());
        }
        else if (Input.GetButtonDown(boutonDoubler) && mainJoueur.Count == 2 && session.Payer(misePlacee))
        {
            misePlacee *= 2;
            TirerAvecGomme();
            if (Total(mainJoueur) > 21) StartCoroutine(Fin(0, "SAUTÉ ! (" + Total(mainJoueur) + ")"));
            else StartCoroutine(TourCroupier());
        }
    }

    void AfficherConsigneJoueur()
    {
        string doubler = mainJoueur.Count == 2 && session.Jetons >= misePlacee ? "   B4 : doubler" : "";
        info.text = $"Mise : {misePlacee}\n<size=60%>B1 : carte   B2 : rester{doubler}   B3 : pichenette</size>";
    }

    void TirerAvecGomme()
    {
        Carte c = Tirer(mainJoueur, ancreJoueur, false);
        AfficherTotaux();
        float chance = chanceGommeBase + 0.1f * indexMise + 0.07f * session.Chaleur(NomMachine) + session.BonusChanceGomme;
        if (gomme != null && !gomme.Occupee && Random.value < chance)
            gomme.Attaquer(() =>
            {
                c.effacee = true;
                MettreAJourCarte(c);
                AfficherTotaux();
            });
    }

    // ---------- CROUPIER ----------

    IEnumerator TourCroupier()
    {
        etat = Etat.Croupier;
        info.text = "Au croupier...";
        while (gomme != null && gomme.Occupee) yield return null;

        mainCroupier[1].cachee = false;
        MettreAJourCarte(mainCroupier[1]);
        AfficherTotaux();
        yield return new WaitForSeconds(delaiCroupier);

        bool bjJoueur = Total(mainJoueur) == 21 && mainJoueur.Count == 2;
        while (Total(mainCroupier) < 17 && !bjJoueur)
        {
            Tirer(mainCroupier, ancreCroupier, false);
            AfficherTotaux();
            yield return new WaitForSeconds(delaiCroupier);
        }

        int j = Total(mainJoueur), c = Total(mainCroupier);
        bool bjCroupier = c == 21 && mainCroupier.Count == 2;

        if (bjJoueur && bjCroupier) yield return Fin(misePlacee, "Deux blackjacks, remboursé.");
        else if (bjJoueur) yield return Fin(misePlacee * 5 / 2, "BLACKJACK !");
        else if (c > 21) yield return Fin(misePlacee * 2, "Le croupier saute !");
        else if (j > c) yield return Fin(misePlacee * 2, $"{j} contre {c}");
        else if (j == c && !bjCroupier) yield return Fin(misePlacee, "Égalité, remboursé.");
        else yield return Fin(0, $"{j} contre {c}");
    }

    // gainBrut : ce que la table rend (mise comprise). 0 = perdu.
    IEnumerator Fin(int gainBrut, string message)
    {
        etat = Etat.Fini;
        while (gomme != null && gomme.Occupee) yield return null;
        // On montre tout à la fin, cartes effacées comprises
        foreach (Carte k in mainJoueur) { k.effacee = false; MettreAJourCarte(k); }
        AfficherTotaux();

        if (gainBrut > misePlacee)
        {
            int gain = session.GainAvecEffets(gainBrut * session.Multiplicateur);
            session.Encaisser(gain);
            session.Victoire();
            info.text = $"{message}\n<color=#F2CC4E>GAGNÉ ! +{gain}</color>";
        }
        else if (gainBrut == misePlacee)
        {
            session.Encaisser(gainBrut);
            info.text = message;
        }
        else
        {
            info.text = $"{message}\nPerdu.";
            session.Defaite(misePlacee);
        }

        yield return new WaitForSeconds(2f);
        if (!session.EnCours) yield break;
        if (retourAuCasinoApresTour) { Retour(); yield break; }

        foreach (GameObject g in objetsCartes) Destroy(g);
        objetsCartes.Clear();
        mainJoueur.Clear();
        mainCroupier.Clear();
        totalJoueur.text = totalCroupier.text = "";
        etat = Etat.Mise;
        AfficherMise();
    }

    void Retour()
    {
        etat = Etat.Fini;
        SceneManager.LoadScene(session.sceneHub);
    }

    // ---------- Cartes ----------

    void NouveauPaquet()
    {
        paquet.Clear();
        for (int couleur = 0; couleur < 4; couleur++)
            for (int r = 1; r <= 13; r++) paquet.Add(r);
        for (int i = paquet.Count - 1; i > 0; i--)
        {
            int k = Random.Range(0, i + 1);
            (paquet[i], paquet[k]) = (paquet[k], paquet[i]);
        }
    }

    Carte Tirer(List<Carte> main, Transform ancre, bool cachee)
    {
        Carte c = new Carte { rang = paquet[paquet.Count - 1], cachee = cachee };
        paquet.RemoveAt(paquet.Count - 1);

        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        Destroy(go.GetComponent<Collider>());
        go.name = "Carte";
        go.transform.SetParent(ancre, false);
        go.transform.localPosition = new Vector3(main.Count * 0.95f, 0f, 0f);
        go.transform.localScale = new Vector3(0.8f, 1.15f, 0.05f);
        go.GetComponent<Renderer>().material.color = new Color(0.95f, 0.91f, 0.85f);
        objetsCartes.Add(go);

        GameObject t = new GameObject("Valeur");
        t.transform.SetParent(go.transform, false);
        t.transform.localPosition = new Vector3(0f, 0f, -0.6f);
        t.transform.localScale = new Vector3(1f / 0.8f, 1f / 1.15f, 1f) * 0.7f;
        c.texte = t.AddComponent<TextMeshPro>();
        c.texte.alignment = TextAlignmentOptions.Center;
        c.texte.rectTransform.sizeDelta = new Vector2(1f, 1f);
        c.texte.enableAutoSizing = true;
        c.texte.fontSizeMin = 0.5f;
        c.texte.fontSizeMax = 6f;

        main.Add(c);
        MettreAJourCarte(c);
        Sons.Jouer(Son.Clac);
        return c;
    }

    void MettreAJourCarte(Carte c)
    {
        if (c.cachee) { c.texte.text = "<color=#7A0A0A>X</color>"; return; }
        if (c.effacee) { c.texte.text = "<color=#999999>?</color>"; return; }
        c.texte.text = $"<color=#1E0E10>{c.Nom}</color>";
    }

    // Total "blackjack" : les As valent 11 tant qu'on ne dépasse pas 21
    int Total(List<Carte> main)
    {
        int total = 0, as_ = 0;
        foreach (Carte c in main)
        {
            if (c.cachee) continue;
            total += c.Valeur;
            if (c.rang == 1) as_++;
        }
        while (as_ > 0 && total + 10 <= 21) { total += 10; as_--; }
        return total;
    }

    void AfficherTotaux()
    {
        bool brouille = mainJoueur.Exists(c => c.effacee);
        totalJoueur.text = mainJoueur.Count == 0 ? "" : "Toi : " + (brouille ? "?" : Total(mainJoueur).ToString());
        totalCroupier.text = mainCroupier.Count == 0 ? "" : "Croupier : " + Total(mainCroupier);
    }
}
