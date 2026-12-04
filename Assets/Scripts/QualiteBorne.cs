using UnityEngine;

// Sur la borne (build WebGL), le niveau de qualité "Borne" est utilisé : 1 lumière par pixel, ombres dures,
// 1 cascade, distance courte. Il est déjà le niveau WebGL par défaut (Tools > Borne > Appliquer les réglages
// du build WebGL) ; ceci n'est qu'une sécurité si les réglages du projet ont été écrasés.
public static class QualiteBorne
{
    public const string Nom = "Borne";

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Appliquer()
    {
        if (Application.platform != RuntimePlatform.WebGLPlayer) return;
        string[] noms = QualitySettings.names;
        for (int i = 0; i < noms.Length; i++)
            if (noms[i] == Nom)
            {
                if (QualitySettings.GetQualityLevel() != i) QualitySettings.SetQualityLevel(i, true);
                return;
            }
    }
}
