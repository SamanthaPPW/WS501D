using System.Collections.Generic;
using UnityEngine;

// Réserve d'objets (pool) : créés une fois au chargement, puis réutilisés.
// Remplace CreatePrimitive / Destroy à chaque main (cartes, jetons, fumée, miettes, confettis) :
// plus d'allocations ni de pics d'images quand beaucoup d'objets apparaissent d'un coup.
// Un objet rendu est désactivé et rangé sous "rangement" ; Prendre() le réactive (à replacer par l'appelant).
// Les objets vivent dans la scène : s'ils ont été détruits avec elle, ils sont simplement ignorés.
public class Reserve
{
    readonly System.Func<GameObject> creer;
    readonly Stack<GameObject> libres = new Stack<GameObject>();
    Transform rangement;

    public Reserve(System.Func<GameObject> creer, Transform rangement = null)
    {
        this.creer = creer;
        this.rangement = rangement;
    }

    public int Libres => libres.Count;

    // Crée d'avance de quoi tenir le pic (appelé au chargement de la scène)
    public void Prechauffer(int nombre)
    {
        for (int i = libres.Count; i < nombre; i++) Rendre(creer());
    }

    public GameObject Prendre()
    {
        while (libres.Count > 0)
        {
            GameObject g = libres.Pop();
            if (g == null) continue;   // détruit avec une scène précédente
            g.SetActive(true);
            return g;
        }
        GameObject neuf = creer();
        neuf.SetActive(true);
        return neuf;
    }

    public void Rendre(GameObject g)
    {
        if (g == null) return;
        g.SetActive(false);
        if (rangement != null || g.transform.parent != null) g.transform.SetParent(rangement, false);
        libres.Push(g);
    }
}
