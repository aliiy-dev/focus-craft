using UnityEngine;

public enum StationType { Focus, Tasks, BreakRun, Shop, Math, Sleep, Light }

/// <summary>
/// Something in the room the player can use by looking at it and pressing E (or clicking):
/// the desk (sit and focus), task board, chalkboard, door, bed (sleep) and lamps (switch on/off).
/// </summary>
public class Interactable : MonoBehaviour
{
    [SerializeField] StationType station = StationType.Focus;
    [SerializeField] string prompt = "Sit down and focus";
    [SerializeField] Transform seatPoint;

    public StationType Station => station;
    public Transform SeatPoint => seatPoint;

    public string Prompt
    {
        get
        {
            if (station == StationType.Light)
            {
                LightItem l = GetComponent<LightItem>();
                return l != null && l.IsOn ? "Turn the light off" : "Turn the light on";
            }
            return prompt;
        }
    }

    public void Configure(StationType type, string text)
    {
        station = type;
        prompt = text;
    }

    public void Interact()
    {
        switch (station)
        {
            case StationType.Light:
                LightItem l = GetComponent<LightItem>();
                if (l != null) l.Toggle();
                return;
            case StationType.Sleep:
                if (UIManager.Instance != null) UIManager.Instance.Sleep();
                return;
        }
        if (seatPoint != null && PlayerSeat.Current != null && !PlayerSeat.Current.IsSeated)
            PlayerSeat.Current.SitDown(seatPoint);
        if (UIManager.Instance != null) UIManager.Instance.OpenStation(station);
    }
}
