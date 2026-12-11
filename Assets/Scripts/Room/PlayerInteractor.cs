using UnityEngine;

/// <summary>
/// Casts a ray from the center of the screen (the crosshair). If it hits something usable within reach,
/// shows "[E] ..." and uses it on E or left click.
/// </summary>
public class PlayerInteractor : MonoBehaviour
{
    [SerializeField] Camera playerCamera;
    [SerializeField] float reach = 2.6f;

    void Update()
    {
        UIManager ui = UIManager.Instance;
        if (ui == null || ui.IsBlocking || playerCamera == null || !playerCamera.enabled) return;
        bool seated = PlayerSeat.Current != null && PlayerSeat.Current.IsSeated;

        Ray ray = playerCamera.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));
        if (!Physics.Raycast(ray, out RaycastHit hit, reach, ~0, QueryTriggerInteraction.Collide)) return;

        Interactable station = hit.collider.GetComponentInParent<Interactable>();
        if (station == null || (seated && station.Station == StationType.Focus)) return;

        if (TouchInput.Enabled)
        {
            ui.ShowPrompt("[USE]  " + station.Prompt);
            if (TouchInput.Use) station.Interact();
            return;
        }
        ui.ShowPrompt("[E]  " + station.Prompt);
        if (Input.GetKeyDown(KeyCode.E) || Input.GetMouseButtonDown(0)) station.Interact();
    }
}
