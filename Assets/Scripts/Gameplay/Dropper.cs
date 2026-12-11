using UnityEngine;

/// <summary>
/// Hidden and floating at the start, then appears and falls after timeToWait seconds (docx Part 5.6).
/// The check switches itself off after the drop, as the docx exercise suggests.
/// In the Break Run the drop can also wait for the runner to come within a distance instead of a time.
/// </summary>
public class Dropper : MonoBehaviour
{
    [SerializeField] float timeToWait = 2f;

    MeshRenderer[] myMeshRenderers;
    Rigidbody myRigidBody;
    float startTime;
    bool dropped;
    float dropDistance = -1f;
    Transform player;

    void Start()
    {
        myMeshRenderers = GetComponentsInChildren<MeshRenderer>();
        myRigidBody = GetComponent<Rigidbody>();
        startTime = Time.time;

        SetVisible(false);
        myRigidBody.useGravity = false;
    }

    void Update()
    {
        if (dropped) return;

        bool ready = dropDistance > 0f
            ? player != null && transform.position.z - player.position.z < dropDistance
            : Time.time - startTime > timeToWait;
        if (ready)
        {
            SetVisible(true);
            myRigidBody.useGravity = true;
            dropped = true;
        }
    }

    /// <summary>Drop when the player is closer than this along the track (instead of after a time).</summary>
    public void DropWhenPlayerWithin(float distance)
    {
        dropDistance = distance;
        GameObject p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) player = p.transform;
    }

    void SetVisible(bool visible)
    {
        foreach (MeshRenderer meshRenderer in myMeshRenderers)
        {
            meshRenderer.enabled = visible;
        }
    }
}
