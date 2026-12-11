using UnityEditor;
using UnityEngine;

// Tools > Partie de test : durée des parties lancées dans l'éditeur, sans toucher aux réglages du jeu ni à ceux du site
// (qui n'accepte pas moins de 120 s). Lu par GameSession.Awake ; oublié quand on ferme Unity, absent du build.
public static class PartieDeTest
{
    const string Menu = "Tools/Partie de test/";

    [MenuItem(Menu + "40 secondes (final)", priority = 1)]
    static void Courte() => Regler(40f);
    [MenuItem(Menu + "200 secondes (musique bouclée)", priority = 2)]
    static void Longue() => Regler(200f);
    [MenuItem(Menu + "Durée normale", priority = 20)]
    static void Normale() => Regler(0f);

    static void Regler(float duree)
    {
        SessionState.SetFloat(GameSession.CleDureeTest, duree);
        Debug.Log(duree > 0f ? $"Prochaines parties : {duree:0} secondes (jusqu'à la fermeture de Unity)." : "Prochaines parties : durée normale.");
    }
}
