using System.Collections.Generic;
using UnityEngine;

/// <summary>How the player gets past an obstacle.</summary>
public enum ObstacleKind
{
    Block,      // full height: change lane
    Low,        // jump over it
    High,       // roll under it
    Falling,    // drops from the sky, then lies on the ground like a Low obstacle
    Projectile, // flies at the player at head height: roll or change lane
    AdBoard     // full height like a Block; hitting it offers "watch an ad to go on, or start over"
}

/// <summary>
/// One obstacle on the Break Run track. Its hit box is exactly what you see: the union of its
/// renderers' bounds, shrunk by a small "fair play" margin. A moving obstacle (falling crate,
/// spinning fan, flying phone) recomputes its box every frame.
/// </summary>
public class RunObstacle : MonoBehaviour
{
    public static readonly List<RunObstacle> All = new List<RunObstacle>();

    [SerializeField] ObstacleKind kind = ObstacleKind.Block;
    [SerializeField] string displayName = "a distraction";
    [SerializeField] bool moving;
    [SerializeField] Renderer[] hitRenderers;

    const float Margin = 0.08f;   // forgiving edge so a graze that looks like a miss is a miss

    Bounds box;
    bool boxReady;

    public ObstacleKind Kind => kind;
    public string DisplayName => displayName;
    public bool Spent { get; set; }          // already hit (or broken by a shield)
    public float MinGap { get; set; } = 99f; // closest distance to the player while passing (near-miss check)
    public bool Passed { get; set; }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    /// <summary>Used by the editor builder when it creates the obstacle prefabs.</summary>
    public void Setup(ObstacleKind k, string name, bool isMoving, Renderer[] hit)
    {
        kind = k;
        displayName = name;
        moving = isMoving;
        hitRenderers = hit;
    }

    /// <summary>False while a dropper is still hidden in the sky or a phone is asleep.</summary>
    public bool Active
    {
        get
        {
            if (Spent) return false;
            Renderer[] rs = Renderers;
            for (int i = 0; i < rs.Length; i++)
                if (rs[i] != null && rs[i].enabled && rs[i].gameObject.activeInHierarchy) return true;
            return false;
        }
    }

    Renderer[] Renderers
    {
        get
        {
            if (hitRenderers == null || hitRenderers.Length == 0) hitRenderers = GetComponentsInChildren<Renderer>(true);
            return hitRenderers;
        }
    }

    public Bounds Box
    {
        get
        {
            if (!boxReady || moving)
            {
                bool first = true;
                foreach (Renderer r in Renderers)
                {
                    if (r == null || r is ParticleSystemRenderer) continue;
                    if (first) { box = r.bounds; first = false; }
                    else box.Encapsulate(r.bounds);
                }
                box.Expand(new Vector3(-2f * Margin, -Margin, -2f * Margin));
                boxReady = true;
            }
            return box;
        }
    }

    /// <summary>Short advice shown on the Game Over screen.</summary>
    public string Tip
    {
        get
        {
            switch (kind)
            {
                case ObstacleKind.Low: return "Jump over low things (W / Up / swipe up).";
                case ObstacleKind.High: return "Roll under things hanging in the air (S / Down / swipe down).";
                case ObstacleKind.Falling: return "Watch the red circles: a crate is about to land there.";
                case ObstacleKind.Projectile: return "When a phone flies at you, roll under it or change lane.";
                case ObstacleKind.AdBoard: return "Yellow ad boards are distractions too: change lane to avoid them.";
                default: return "Tall things can't be jumped: change lane (A / D / swipe).";
            }
        }
    }
}
