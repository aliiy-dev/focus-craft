using UnityEngine;

/// <summary>
/// Shared "I was hit" reaction for every distraction (docx Part 5.1):
/// when the player touches it, it turns dark and gets the "Hit" tag.
/// </summary>
public class ObjectHit : MonoBehaviour
{
    [SerializeField] Color hitColor = new Color(0.13f, 0.13f, 0.16f);

    // Set by Scorer so the same obstacle is never counted twice
    public bool Counted { get; set; }

    private void OnCollisionEnter(Collision other)
    {
        if (other.gameObject.tag == "Player") MarkHit();
    }

    /// <summary>Turns the obstacle dark and tags it "Hit" (also called by the Break Run's exact hit check).</summary>
    public void MarkHit()
    {
        if (gameObject.tag == "Hit") return;
        foreach (MeshRenderer meshRenderer in GetComponentsInChildren<MeshRenderer>())
        {
            meshRenderer.material.color = hitColor;
            meshRenderer.material.DisableKeyword("_EMISSION");
        }
        gameObject.tag = "Hit";
    }
}
