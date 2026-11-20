using UnityEngine;

// Colle un objet (enfant de la caméra) à un point de l'écran, quel que soit le format d'image.
// Placé dans Awake : les scripts qui mémorisent leur position de repos dans Start (la Gomme) voient déjà la bonne.
public class AncrageEcran : MonoBehaviour
{
    [Tooltip("Position à l'écran : (0,0) = bas gauche, (1,1) = haut droite")]
    public Vector2 pointEcran = new Vector2(0.9f, 0.72f);
    [Tooltip("Distance devant la caméra")]
    public float distance = 4f;

    void Awake() => Placer();

    public void Placer()
    {
        Camera cam = GetComponentInParent<Camera>();
        if (cam == null) cam = Camera.main;
        if (cam == null) return;
        Vector3 monde = cam.ViewportToWorldPoint(new Vector3(pointEcran.x, pointEcran.y, distance));
        transform.position = monde;
    }
}
