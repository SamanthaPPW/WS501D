using System.Collections;
using UnityEngine;

// Jetons qui volent entre le solde (en haut de l'écran) et une machine, comme au blackjack.
//   JetonsVolants.Miser(this, machine, mise)     : du solde vers la machine
//   JetonsVolants.Gagner(this, machine, gain)    : de la machine vers le solde
//   JetonsVolants.Perdre(this, pile, gomme, mise): la mise perdue est ramassée
public static class JetonsVolants
{
    static readonly Color couleurMise = new Color(0.15f, 0.35f, 0.85f), couleurGain = new Color(0.95f, 0.75f, 0.2f);

    public static void Miser(MonoBehaviour qui, Vector3 machine, int montant) => Lancer(qui, Solde, machine, montant, couleurMise);
    public static void Gagner(MonoBehaviour qui, Vector3 machine, int montant) => Lancer(qui, machine, Solde, montant, couleurGain);
    public static void Perdre(MonoBehaviour qui, Vector3 de, Vector3 vers, int montant) => Lancer(qui, de, vers, montant, couleurMise);

    static void Lancer(MonoBehaviour qui, Vector3 de, Vector3 vers, int montant, Color couleur)
    {
        if (montant <= 0) return;
        Sons.Jouer(Son.Clac);
        int n = Mathf.Clamp(Mathf.CeilToInt(Mathf.Sqrt(montant) * 1.5f), 1, 12);
        qui.StartCoroutine(PileJetons.Envoyer(de, vers, n, couleur));
    }

    // Le solde affiché en haut au centre, ramené devant les machines (z = -1.2)
    static Vector3 Solde
    {
        get
        {
            Camera cam = Camera.main;
            if (cam == null) return new Vector3(0f, 4f, -1.2f);
            Ray r = cam.ViewportPointToRay(new Vector3(0.5f, 0.95f, 0f));
            return r.GetPoint((-1.2f - r.origin.z) / r.direction.z);
        }
    }
}
