using UnityEngine;

/// <summary>
/// Invisible trap zone (docx Part 5.8). When the player walks in, all projectiles wake up at once.
/// Uses an array and a foreach loop instead of five separate fields, as the docx exercise suggests.
/// </summary>
public class TriggerProjectile : MonoBehaviour
{
    [SerializeField] GameObject[] projectiles;

    /// <summary>Sets the projectiles from code (the Break Run builds its traps while you run).</summary>
    public void Arm(GameObject[] newProjectiles) => projectiles = newProjectiles;

    private void OnTriggerEnter(Collider other)
    {
        if (other.gameObject.tag == "Player")
        {
            foreach (GameObject projectile in projectiles)
            {
                if (projectile != null) projectile.SetActive(true);
            }
            SoundFX.Warning();
            Destroy(gameObject);
        }
    }
}
