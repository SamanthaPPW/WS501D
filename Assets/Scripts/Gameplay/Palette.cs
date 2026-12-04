using System.Collections.Generic;
using UnityEngine;

// Petite palette de matériaux PARTAGÉS : un matériau par couleur, créé une seule fois, GPU instancing activé.
// Remplace renderer.material.color, qui créait un matériau neuf par objet : chaque cube coûtait un draw call
// et laissait un matériau en mémoire. Ici, tous les objets de la même couleur sont dessinés en un seul appel.
//   Palette.Peindre(renderer, couleur)          : couleur fixe (décor, jetons, cartes, miettes...)
//   Palette.Peindre(renderer, couleur, 0.3f)    : même chose, avec une lueur (émissif) au lieu d'une lumière ponctuelle
//   Palette.Teinter(renderer, couleur)          : couleur ANIMÉE à chaque image (la gomme qui rougit, une carte qui frémit) :
//                                                 MaterialPropertyBlock, aucun matériau créé
// Les modèles sont dans Resources (PaletteBase, PaletteLueur) : ils forcent Unity à garder dans le build WebGL
// les variantes du shader Standard dont on a besoin (instancing, émission).
public static class Palette
{
    static readonly Dictionary<long, Material> materiaux = new Dictionary<long, Material>();
    static Material modeleBase, modeleLueur;
    static MaterialPropertyBlock bloc;
    static readonly int idCouleur = Shader.PropertyToID("_Color");
    static readonly int idEmission = Shader.PropertyToID("_EmissionColor");

    public static void Peindre(Renderer r, Color couleur, float lueur = 0f)
    {
        if (r == null) return;
        Material m = Materiau(couleur, lueur, r.sharedMaterial);
        if (r.sharedMaterial != m) r.sharedMaterial = m;
        if (r.HasPropertyBlock()) r.SetPropertyBlock(null);   // une teinte animée précédente est retirée
    }

    // Couleur qui change à chaque image : un bloc de propriétés sur le matériau partagé (pas de nouveau matériau).
    // Si "lueur" > 0, le renderer doit avoir été peint une fois avec une lueur (Peindre(r, c, lueur)).
    public static void Teinter(Renderer r, Color couleur, float lueur = 0f)
    {
        if (r == null) return;
        if (bloc == null) bloc = new MaterialPropertyBlock();
        bloc.Clear();
        bloc.SetColor(idCouleur, couleur);
        if (lueur > 0f) bloc.SetColor(idEmission, couleur * lueur);
        r.SetPropertyBlock(bloc);
    }

    public static Material Materiau(Color couleur, float lueur = 0f, Material secours = null)
    {
        Color32 c = couleur;
        int l = Mathf.Clamp(Mathf.RoundToInt(lueur * 100f), 0, 255);
        long cle = ((long)l << 32) | ((long)c.r << 24) | ((long)c.g << 16) | ((long)c.b << 8) | c.a;
        if (materiaux.TryGetValue(cle, out Material m) && m != null) return m;

        Material modele = Modele(l > 0, secours);
        m = modele != null ? new Material(modele) : new Material(Shader.Find("Standard"));
        m.name = "Palette " + ColorUtility.ToHtmlStringRGB(couleur) + (l > 0 ? " lueur " + l : "");
        m.color = couleur;
        m.enableInstancing = true;
        if (l > 0)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor(idEmission, couleur * (l / 100f));
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
        }
        else m.DisableKeyword("_EMISSION");
        materiaux[cle] = m;
        return m;
    }

    static Material Modele(bool lueur, Material secours)
    {
        if (modeleBase == null) modeleBase = Resources.Load<Material>("PaletteBase");
        if (modeleLueur == null) modeleLueur = Resources.Load<Material>("PaletteLueur");
        Material m = lueur ? modeleLueur : modeleBase;
        return m != null ? m : secours;
    }
}
