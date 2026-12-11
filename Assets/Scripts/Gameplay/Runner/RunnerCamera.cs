using UnityEngine;

/// <summary>
/// Chase camera behind the runner. Follows the lane softly, rises a little with jumps,
/// widens the field of view with speed and shakes on a hit.
///   position  p ← p + (p* − p)·(1 − e^(−kΔt))
///   FOV       60° + 14° · (v − v0) / (vMax − v0)
/// </summary>
public class RunnerCamera : MonoBehaviour
{
    [SerializeField] Vector3 offset = new Vector3(0f, 2.55f, -5.0f);
    [SerializeField] float lookAhead = 7f;

    const string MotionPreference = "FocusRun.ReducedCameraMotion";
    public static bool ReducedMotion => PlayerPrefs.GetInt(MotionPreference, 0) != 0;
    public static string MotionLabel => ReducedMotion ? "Camera motion: Reduced" : "Camera motion: Full";

    public static string ToggleMotion()
    {
        PlayerPrefs.SetInt(MotionPreference, ReducedMotion ? 0 : 1);
        PlayerPrefs.Save();
        return MotionLabel;
    }

    Camera cam;
    float shake;

    void Start()
    {
        cam = GetComponent<Camera>();
    }

    public void Shake(float amount) => shake = Mathf.Max(shake, amount);

    void LateUpdate()
    {
        RunnerPlayer p = RunnerPlayer.Instance;
        if (p == null) return;
        Vector3 pos = p.transform.position;
        float dt = Time.unscaledDeltaTime;
        // Phone held upright: higher and further back so all three lanes stay in view (Subway-style)
        bool portrait = Screen.height > Screen.width;
        Vector3 off = portrait ? new Vector3(0f, 4.4f, -6.4f) : offset;
        float ahead = portrait ? 10f : lookAhead;
        Vector3 target = new Vector3(pos.x * (portrait ? 0.55f : 0.75f), off.y + pos.y * 0.45f, pos.z + off.z);
        Vector3 current = transform.position;
        current.x += (target.x - current.x) * (1f - Mathf.Exp(-9f * dt));
        current.y += (target.y - current.y) * (1f - Mathf.Exp(-6f * dt));
        current.z = target.z;   // never lag along the track, or fast runs feel floaty
        transform.position = current;
        transform.LookAt(new Vector3(pos.x * (portrait ? 0.6f : 0.85f), (portrait ? 0.4f : 1.1f) + pos.y * 0.3f, pos.z + ahead));

        bool reduced = ReducedMotion;
        if (reduced) shake = 0f;
        if (shake > 0f)
        {
            transform.position += Random.insideUnitSphere * shake * 0.25f;
            shake = Mathf.Max(0f, shake - dt * 2.5f);
        }
        // Field of view grows with speed. Upright phones get the vertical angle that keeps a ~40° wide view:
        //   vFov = 2·atan(tan(hFov/2) / aspect)
        float t = Mathf.InverseLerp(9f, 28f, p.Speed);
        float baseFov = 60f;
        if (portrait)
        {
            float aspect = (float)Screen.width / Screen.height;
            baseFov = Mathf.Clamp(2f * Mathf.Atan(Mathf.Tan(20f * Mathf.Deg2Rad) / aspect) * Mathf.Rad2Deg, 60f, 82f);
        }
        cam.fieldOfView = Mathf.Lerp(cam.fieldOfView, baseFov + (reduced ? 0f : 12f * t), 1f - Mathf.Exp(-3f * dt));
    }
}
