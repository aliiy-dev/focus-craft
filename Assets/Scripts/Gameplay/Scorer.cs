using System;
using UnityEngine;

/// <summary>
/// Counts how many different distractions the player has bumped into (docx Part 4.3).
/// Only objects with an ObjectHit script count, so the ground and hedges are ignored.
/// </summary>
public class Scorer : MonoBehaviour
{
    public static event Action<int> OnHit;

    int hits = 0;

    public int Hits => hits;

    private void OnCollisionEnter(Collision other)
    {
        ObjectHit obstacle = other.gameObject.GetComponentInParent<ObjectHit>();
        if (obstacle == null || other.gameObject.tag == "Hit") return;
        Register(obstacle);
    }

    /// <summary>Counts one obstacle once (the Break Run calls this from its exact hit check).</summary>
    public void Register(ObjectHit obstacle)
    {
        // The Counted flag means this obstacle was already counted
        if (!obstacle.Counted)
        {
            obstacle.Counted = true;
            hits++;
            Debug.Log("You've bumped into a thing this many times: " + hits);
            OnHit?.Invoke(hits);
        }
    }
}
