using System;
using UnityEngine;

/// <summary>Shows the real time of day on the room's wall clock.</summary>
public class WallClock : MonoBehaviour
{
    [SerializeField] Transform hourHand;
    [SerializeField] Transform minuteHand;

    void Update()
    {
        DateTime now = DateTime.Now;
        float minutes = now.Minute + now.Second / 60f;
        float hours = now.Hour % 12 + minutes / 60f;
        minuteHand.localRotation = Quaternion.Euler(0f, 0f, -minutes * 6f);
        hourHand.localRotation = Quaternion.Euler(0f, 0f, -hours * 30f);
    }
}
