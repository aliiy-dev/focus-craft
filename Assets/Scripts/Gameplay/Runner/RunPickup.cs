using UnityEngine;

public enum PowerKind { Magnet, Sneakers, Doubler }

/// <summary>A power-up lying on the track: magnet (pulls coins), super sneakers (higher jumps) or x2 score.</summary>
public class RunPickup : MonoBehaviour
{
    [SerializeField] PowerKind kind;

    public PowerKind Kind => kind;

    /// <summary>Used by the editor builder.</summary>
    public void Setup(PowerKind k) => kind = k;
}
