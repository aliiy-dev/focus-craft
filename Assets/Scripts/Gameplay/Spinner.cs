using UnityEngine;

/// <summary>
/// Spins an object nonstop (docx Part 5.5).
/// Angles are in degrees per second and multiplied by Time.deltaTime,
/// so the speed is the same on fast and slow computers (the improvement suggested in the docx).
/// </summary>
public class Spinner : MonoBehaviour
{
    [SerializeField] float xAngle = 0f;
    [SerializeField] float yAngle = 90f;
    [SerializeField] float zAngle = 0f;

    void Update()
    {
        transform.Rotate(xAngle * Time.deltaTime, yAngle * Time.deltaTime, zAngle * Time.deltaTime);
    }
}
