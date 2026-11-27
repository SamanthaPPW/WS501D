using UnityEngine;

// Pour les persos 2D (sprites des créas) posés dans le décor 3D :
// le sprite reste toujours tourné vers la caméra, quel que soit son déplacement.
// À mettre sur l'objet qui porte le SpriteRenderer (la gomme, le croupier...).
public class Billboard : MonoBehaviour
{
    [Tooltip("Coché : le perso tourne seulement autour de l'axe vertical (il ne se penche pas quand la caméra est en hauteur).")]
    public bool garderVertical = true;

    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam == null) return;

        Vector3 regard = transform.position - cam.transform.position;
        if (garderVertical) regard.y = 0f;
        if (regard.sqrMagnitude < 0.0001f) return;

        transform.rotation = Quaternion.LookRotation(regard);
    }
}
