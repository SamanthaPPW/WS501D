using UnityEngine;

// Donne une couleur à un cube sans créer de matériau (pratique pour la base en cubes).
public class Couleur : MonoBehaviour
{
    public Color couleur = Color.white;

    void Awake()
    {
        Renderer r = GetComponent<Renderer>();
        if (r != null) r.material.color = couleur;
    }
}
