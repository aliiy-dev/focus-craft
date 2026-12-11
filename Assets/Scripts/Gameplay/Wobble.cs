using UnityEngine;

/// <summary>Swings an object back and forth around an axis (cat tail, plants).</summary>
public class Wobble : MonoBehaviour
{
    [SerializeField] Vector3 axis = Vector3.up;
    [SerializeField] float angle = 20f;
    [SerializeField] float speed = 3f;

    Quaternion baseRotation;

    void Awake()
    {
        baseRotation = transform.localRotation;
    }

    void Update()
    {
        transform.localRotation = baseRotation * Quaternion.AngleAxis(Mathf.Sin(Time.time * speed) * angle, axis);
    }
}
