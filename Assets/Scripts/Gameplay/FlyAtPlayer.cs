using UnityEngine;

/// <summary>
/// A notification bubble that flies to where the player stood when it woke up (docx Part 5.7).
/// It starts switched off; TriggerProjectile switches it on.
/// </summary>
public class FlyAtPlayer : MonoBehaviour
{
    [SerializeField] float speed = 7f;
    [SerializeField] Transform player;

    Vector3 playerPosition;

    void Awake()
    {
        gameObject.SetActive(false);
    }

    void Start()
    {
        if (player == null) player = GameObject.FindGameObjectWithTag("Player").transform;
        playerPosition = player.position + Vector3.up * 0.8f;

        // Break Run: fly straight down the lane the runner is in right now
        RunnerPlayer runner = RunnerPlayer.Instance;
        if (runner != null)
        {
            float laneX = runner.LaneX(runner.Lane);
            transform.position = new Vector3(laneX, transform.position.y, transform.position.z);
            playerPosition = new Vector3(laneX, transform.position.y, player.position.z - 30f);
        }
    }

    void Update()
    {
        MoveToPlayer();
        DestroyWhenReached();
    }

    void MoveToPlayer()
    {
        transform.position = Vector3.MoveTowards(transform.position, playerPosition, Time.deltaTime * speed);
    }

    void DestroyWhenReached()
    {
        if (transform.position == playerPosition)
        {
            Destroy(gameObject);
        }
    }
}
