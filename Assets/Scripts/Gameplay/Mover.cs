using UnityEngine;

/// <summary>
/// First-person movement with WASD / arrow keys (docx Part 4.2, upgraded to physics).
///
/// The docx moves the player by   distance = Input.GetAxis × Time.deltaTime × moveSpeed   each frame.
/// Here the same idea is expressed as a velocity (distance per second) given to the Rigidbody,
/// so walls and furniture stop the player instead of being walked through:
///
///   target velocity   v* = input (|input| ≤ 1) × moveSpeed × (sprint ? sprintMultiplier : 1)
///   smoothing         v  ← v + (v* − v) · (1 − e^(−k·Δt))      (frame-rate independent acceleration)
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class Mover : MonoBehaviour
{
    [SerializeField] float moveSpeed = 3.2f;
    [SerializeField] float sprintMultiplier = 1.7f;
    [SerializeField] float acceleration = 10f;

    // Set by the UI while a window is open or the player sits at the desk
    public static bool InputLocked;

    Rigidbody myRigidbody;
    Vector3 targetVelocity;
    Vector3 velocity;

    public float Speed => new Vector3(velocity.x, 0f, velocity.z).magnitude;
    public bool Sprinting { get; private set; }

    void Start()
    {
        myRigidbody = GetComponent<Rigidbody>();
        myRigidbody.freezeRotation = true;
        myRigidbody.interpolation = RigidbodyInterpolation.Interpolate;
        PrintInstruction();
    }

    void Update()
    {
        MovePlayer();
    }

    void PrintInstruction()
    {
        Debug.Log("Welcome to Focus Craft!");
        Debug.Log("Move with WASD or arrow keys, look with the mouse, hold Shift to run.");
        Debug.Log("Look at your desk and press E to sit down and start focusing.");
    }

    void MovePlayer()
    {
        if (InputLocked)
        {
            targetVelocity = Vector3.zero;
            Sprinting = false;
            return;
        }
        float xValue = Input.GetAxis("Horizontal") + TouchInput.Move.x;
        float zValue = Input.GetAxis("Vertical") + TouchInput.Move.y;
        Vector3 input = Vector3.ClampMagnitude(new Vector3(xValue, 0f, zValue), 1f);
        Sprinting = Input.GetKey(KeyCode.LeftShift) && zValue > 0.1f;
        float speed = moveSpeed * (Sprinting ? sprintMultiplier : 1f);
        targetVelocity = transform.TransformDirection(input) * speed;
    }

    void FixedUpdate()
    {
        if (myRigidbody.isKinematic) return;
        float t = 1f - Mathf.Exp(-acceleration * Time.fixedDeltaTime);
        velocity = Vector3.Lerp(velocity, targetVelocity, t);
        myRigidbody.linearVelocity = new Vector3(velocity.x, myRigidbody.linearVelocity.y, velocity.z);
    }

    public void ResetVelocity()
    {
        velocity = targetVelocity = Vector3.zero;
    }
}
