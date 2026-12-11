using UnityEngine;

/// <summary>
/// First-person camera on the player's head: mouse turns the body (yaw) and tilts the head (pitch),
/// adds a gentle head bob while walking and widens the field of view a little while running.
///
///   head bob     y = A · sin(φ),  x = A/2 · cos(φ/2),   φ grows with walking speed
///   FOV          fov ← lerp(fov, base + 6·sprint, 1 − e^(−8Δt))
/// </summary>
public class MouseLook : MonoBehaviour
{
    [SerializeField] Transform body;
    [SerializeField] Mover mover;
    [SerializeField] float pitchLimit = 85f;
    [SerializeField] float bobAmplitude = 0.035f;
    [SerializeField] float bobFrequency = 1.9f;

    public static bool Locked;

    Camera cam;
    float pitch;
    float bobPhase;
    float stepTimer;
    Vector3 basePosition;

    public float Pitch { get => pitch; set => pitch = Mathf.Clamp(value, -pitchLimit, pitchLimit); }

    void Start()
    {
        cam = GetComponent<Camera>();
        basePosition = transform.localPosition;
        pitch = transform.localEulerAngles.x > 180f ? transform.localEulerAngles.x - 360f : transform.localEulerAngles.x;
    }

    /// <summary>
    /// Turns the body through its Rigidbody. An interpolated Rigidbody rewrites the transform every
    /// frame, so turning only the transform was lost between physics steps (small phone drags vanished).
    /// </summary>
    void TurnBody(float degrees)
    {
        Rigidbody rb = body.GetComponent<Rigidbody>();
        if (rb == null || rb.isKinematic)
        {
            body.Rotate(0f, degrees, 0f);
            return;
        }
        Quaternion turned = Quaternion.Euler(0f, rb.rotation.eulerAngles.y + degrees, 0f);
        rb.rotation = turned;
        body.rotation = turned;
    }

    void LateUpdate()
    {
        SettingsData s = GameManager.Instance != null ? GameManager.Instance.Data.settings : new SettingsData();
        bool seated = PlayerSeat.Current != null && PlayerSeat.Current.IsSeated;

        if (!Locked)
        {
            // On a phone the mouse axes would follow the stick finger too, so only the look drag counts
            Vector2 mouse = TouchInput.Enabled ? TouchInput.Look : new Vector2(Input.GetAxis("Mouse X"), Input.GetAxis("Mouse Y"));
            float mx = mouse.x * s.mouseSensitivity;
            float my = mouse.y * s.mouseSensitivity;
            pitch = Mathf.Clamp(pitch - my, -pitchLimit, pitchLimit);
            if (seated) PlayerSeat.Current.Look(mx);
            else if (mx != 0f) TurnBody(mx);
        }
        transform.localRotation = Quaternion.Euler(pitch, seated ? PlayerSeat.Current.HeadYaw : 0f, 0f);

        float speed = mover != null ? mover.Speed : 0f;
        float amount = s.headBob && !seated ? Mathf.Clamp01(speed / 3f) : 0f;
        bobPhase += Time.deltaTime * bobFrequency * Mathf.PI * 2f * Mathf.Max(0.5f, speed / 3.2f) * (amount > 0.05f ? 1f : 0f);
        Vector3 bob = new Vector3(Mathf.Cos(bobPhase * 0.5f) * bobAmplitude * 0.5f, Mathf.Sin(bobPhase) * bobAmplitude, 0f) * amount;
        transform.localPosition = Vector3.Lerp(transform.localPosition, basePosition + bob, 1f - Mathf.Exp(-20f * Time.deltaTime));

        if (speed > 0.6f && !seated)
        {
            stepTimer += Time.deltaTime * speed;
            if (stepTimer > 1.9f)
            {
                stepTimer = 0f;
                SoundFX.Step();
            }
        }

        float targetFov = s.fov + (mover != null && mover.Sprinting ? 6f : 0f);
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, targetFov, 1f - Mathf.Exp(-8f * Time.deltaTime));
    }
}
