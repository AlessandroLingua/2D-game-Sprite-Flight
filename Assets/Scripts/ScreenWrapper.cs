using UnityEngine;

public class ScreenWrapper : MonoBehaviour
{
    private Camera cam;
    private float halfWidth;
    private float halfHeight;

    void Start()
    {
        cam = Camera.main;
        halfHeight = cam.orthographicSize;
        halfWidth = halfHeight * cam.aspect;
    }

    void Update()
    {
        Vector3 pos = transform.position;

        if (pos.x > halfWidth)
            pos.x = -halfWidth;
        else if (pos.x < -halfWidth)
            pos.x = halfWidth;

        if (pos.y > halfHeight)
            pos.y = -halfHeight;
        else if (pos.y < -halfHeight)
            pos.y = halfHeight;

        transform.position = pos;
    }
}
