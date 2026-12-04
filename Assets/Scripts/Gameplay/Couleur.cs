using UnityEngine;

// Donne une couleur à un cube (pratique pour la base en cubes), avec un matériau PARTAGÉ de la Palette :
// tous les cubes de la même couleur sont dessinés ensemble (GPU instancing), au lieu d'un matériau par cube.
// "lueur" > 0 : le cube brille un peu (émissif), à la place d'une lumière ponctuelle qui l'éclairait.
public class Couleur : MonoBehaviour
{
    public Color couleur = Color.white;
    [Range(0f, 1f)] public float lueur = 0f;

    void Awake()
    {
        Palette.Peindre(GetComponent<Renderer>(), couleur, lueur);
    }
}
