using System.Collections.Generic;
using UnityEngine;

// Liste des fichiers de la créa trouvés dans Assets/Art. Remplie TOUTE SEULE par l'Editor (ArtEditor.cs) dès qu'un
// fichier y est ajouté, remplacé ou retiré, et avant chaque build : ne pas modifier à la main.
// Le jeu la lit avec la classe Art.
public class CatalogueArt : ScriptableObject
{
    [System.Serializable] public class Image { public string cle; public Sprite sprite; }
    [System.Serializable] public class Sequence { public string cle; public Sprite[] images; public bool opaque; }
    [System.Serializable] public class Audio { public string cle; public AudioClip clip; }

    public List<Image> images = new List<Image>();
    public List<Sequence> sequences = new List<Sequence>();
    public List<Audio> sons = new List<Audio>();
    public AudioClip musique;
}
