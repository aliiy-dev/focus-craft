using UnityEngine;

/// <summary>Always faces the camera (used for floating price tags).</summary>
public class Billboard : MonoBehaviour
{
    void LateUpdate()
    {
        Camera cam = Camera.main;
        if (cam != null) transform.rotation = cam.transform.rotation;
    }
}
