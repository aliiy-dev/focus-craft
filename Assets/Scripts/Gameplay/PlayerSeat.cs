using System.Collections;
using UnityEngine;

/// <summary>
/// Lets the player sit down at a seat (the desk chair): the body glides to the seat,
/// physics is paused, and the head can only turn a limited amount.
/// </summary>
public class PlayerSeat : MonoBehaviour
{
    public static PlayerSeat Current { get; private set; }

    [SerializeField] Transform head;
    [SerializeField] float headYawLimit = 70f;

    Rigidbody myRigidbody;
    Mover mover;
    Vector3 standPosition;
    Quaternion standRotation;
    float headYaw;
    bool moving;

    public bool IsSeated { get; private set; }
    public float HeadYaw => headYaw;

    void Awake()
    {
        Current = this;
        myRigidbody = GetComponent<Rigidbody>();
        mover = GetComponent<Mover>();
    }

    void OnDestroy()
    {
        if (Current == this) Current = null;
    }

    void Update()
    {
        if (IsSeated && !moving && (Input.GetKeyDown(KeyCode.E) || TouchInput.Use) && (UIManager.Instance == null || !UIManager.Instance.IsBlocking))
            StandUp();
    }

    public void Look(float deltaYaw)
    {
        headYaw = Mathf.Clamp(headYaw + deltaYaw, -headYawLimit, headYawLimit);
    }

    /// <summary>Sits on a seat point; the player faces the seat's forward direction.</summary>
    public void SitDown(Transform seatPoint)
    {
        if (IsSeated || moving) return;
        standPosition = transform.position;
        standRotation = transform.rotation;
        IsSeated = true;
        mover.ResetVelocity();
        myRigidbody.linearVelocity = Vector3.zero;
        myRigidbody.isKinematic = true;
        StartCoroutine(Glide(seatPoint.position, Quaternion.Euler(0f, seatPoint.eulerAngles.y, 0f), 10f));
        SoundFX.Sit();
    }

    public void StandUp()
    {
        if (!IsSeated || moving) return;
        StartCoroutine(StandRoutine());
    }

    IEnumerator StandRoutine()
    {
        yield return Glide(standPosition, transform.rotation * Quaternion.Euler(0f, headYaw, 0f), 0f);
        headYaw = 0f;
        IsSeated = false;
        myRigidbody.isKinematic = false;
    }

    IEnumerator Glide(Vector3 position, Quaternion rotation, float pitch)
    {
        moving = true;
        Vector3 p0 = transform.position;
        Quaternion r0 = transform.rotation;
        MouseLook look = head != null ? head.GetComponent<MouseLook>() : null;
        float pitch0 = look != null ? look.Pitch : 0f;
        for (float t = 0f; t < 1f; t += Time.deltaTime / 0.45f)
        {
            float e = t * t * (3f - 2f * t);   // smoothstep
            transform.SetPositionAndRotation(Vector3.Lerp(p0, position, e), Quaternion.Slerp(r0, rotation, e));
            if (look != null && IsSeated) look.Pitch = Mathf.Lerp(pitch0, pitch, e);
            yield return null;
        }
        transform.SetPositionAndRotation(position, rotation);
        moving = false;
    }
}
