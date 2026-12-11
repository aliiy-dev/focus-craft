using UnityEngine;

/// <summary>Slowly moves clouds sideways and wraps them around.</summary>
public class Drift : MonoBehaviour
{
    [SerializeField] float speed = 0.6f;
    [SerializeField] float limit = 70f;

    void Update()
    {
        transform.position += Vector3.right * speed * Time.deltaTime;
        if (transform.position.x > limit) transform.position -= Vector3.right * limit * 2f;
    }
}
