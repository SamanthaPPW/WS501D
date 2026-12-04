using UnityEngine;

// Lecture du joystick "un cran par poussée" (pour les menus et les choix des mini-jeux).
// Il faut relâcher le joystick (les deux axes au repos) pour faire un nouveau cran.
public class Manette
{
    readonly string axeH, axeV;
    readonly float deadZone;
    bool relache = true;
    int frameLue = -1;
    Vector2Int dernier;

    public Manette(string axeH = "P1_Horizontal", string axeV = "P1_Vertical", float deadZone = 0.5f)
    {
        this.axeH = axeH;
        this.axeV = axeV;
        this.deadZone = deadZone;
    }

    // Renvoie (-1/0/+1, -1/0/+1) une seule fois par poussée. Plusieurs appels dans la même frame donnent le même résultat.
    public Vector2Int Pas()
    {
        if (frameLue == Time.frameCount) return dernier;
        frameLue = Time.frameCount;
        dernier = Vector2Int.zero;
        if (AttractMode.EntreesBloquees) return dernier;   // démonstration (attract mode) : rien ne passe au jeu

        float x = Input.GetAxisRaw(axeH), y = Input.GetAxisRaw(axeV);
        bool auRepos = Mathf.Abs(x) < deadZone && Mathf.Abs(y) < deadZone;
        if (auRepos) { relache = true; return dernier; }
        if (!relache) return dernier;

        relache = false;
        if (Mathf.Abs(x) >= Mathf.Abs(y)) dernier.x = x > 0 ? 1 : -1;
        else dernier.y = y > 0 ? 1 : -1;
        return dernier;
    }
}
