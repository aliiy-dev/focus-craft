using UnityEngine;

/// <summary>Bobs an object gently up and down (floating icons, price tags).</summary>
public class FloatBob : MonoBehaviour
{
    [SerializeField] float amplitude = 0.1f;
    [SerializeField] float speed = 2f;

    Vector3 basePosition;
    float offset;

    void Awake()
    {
        basePosition = transform.localPosition;
        offset = Random.value * 10f;
    }

    void Update()
    {
        transform.localPosition = basePosition + Vector3.up * Mathf.Sin((Time.time + offset) * speed) * amplitude;
    }
}
