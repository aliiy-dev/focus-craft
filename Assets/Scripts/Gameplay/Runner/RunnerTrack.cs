using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Endless Break Run track. Builds the park ahead of the runner and removes it behind,
/// places obstacle rows that are always passable, coins, shields and Focus Gates,
/// and checks every hit exactly (box against box).
///
/// Fair rows: every row keeps one "safe lane" that is at most one lane away from the previous
/// safe lane, and rows are at least  gap = max(13 m, 1.05 s · v)  apart, so there is always
/// time to switch lanes (a lane change takes about 0.2 s).
/// Difficulty  d = clamp01(distance / 1500 m)  raises the chance of blocked lanes and mixed rows.
/// </summary>
public class RunnerTrack : MonoBehaviour
{
    [Header("Scenery")]
    [SerializeField] GameObject segmentPrefab;
    [SerializeField] float segmentLength = 30f;
    [SerializeField] int segmentsAhead = 6;

    [Header("Obstacles")]
    [SerializeField] GameObject[] blockPrefabs;   // tall: change lane
    [SerializeField] GameObject[] lowPrefabs;     // jump
    [SerializeField] GameObject fanArchPrefab;    // roll (one fan per lane, unused fans are switched off)
    [SerializeField] GameObject dropperPrefab;
    [SerializeField] GameObject projectilePrefab;
    [SerializeField] GameObject warningPrefab;    // red circle on the ground under a falling crate
    [SerializeField] GameObject adBoardPrefab;    // only placed where a rewarded ad can be shown (phones)

    [Header("Pickups")]
    [SerializeField] GameObject coinPrefab;
    [SerializeField] GameObject shieldPrefab;
    [SerializeField] GameObject gatePrefab;
    [SerializeField] GameObject[] powerUpPrefabs;   // magnet, sneakers, x2 (optional)

    public event Action<RunObstacle> Hit;
    public event Action Coin;
    public event Action ShieldPicked;
    public event Action NearMiss;
    public event Action<bool, string> GatePassed;
    public event Action<string> GateAhead;
    public event Action<PowerKind> PowerUp;

    public float MagnetRadius { get; set; }
    public int CoinStreak => player != null && player.Distance - lastCoinDistance <= 26f ? coinStreak : 0;

    MetroScenery metro;
    int segmentIndex;
    int coinStreak;
    float lastCoinDistance = float.NegativeInfinity;

    readonly List<GameObject> spawned = new List<GameObject>();
    readonly List<Transform> coins = new List<Transform>();
    readonly List<Transform> shields = new List<Transform>();
    readonly List<MathGate> gates = new List<MathGate>();
    readonly List<RunPickup> pickups = new List<RunPickup>();
    float nextPowerZ = 180f;
    readonly Queue<Transform> segments = new Queue<Transform>();
    System.Random rng;
    RunnerPlayer player;
    float nextSegmentZ;
    float nextRowZ = 45f;
    float nextShieldZ = 260f;
    float nextGateZ = 380f;
    float nextAdBoardZ = 300f;
    int safeLane = 1;
    const float SpawnAhead = 150f;

    float D => Mathf.Clamp01(player.Distance / 1500f);
    float X(int lane) => player.LaneX(lane);

    void Start()
    {
        rng = new System.Random(DevAutoShot.Enabled ? 11 : Environment.TickCount);
        player = RunnerPlayer.Instance;
        metro = new MetroScenery(transform);
        nextSegmentZ = -segmentLength;
        for (int i = 0; i < segmentsAhead + 1; i++) AddSegment();
        if (!DevAutoShot.Enabled) nextShieldZ = 150f + (float)rng.NextDouble() * 150f;
    }

    void OnDestroy() => metro?.Dispose();

    void Update()
    {
        float pz = player.transform.position.z;

        // Scenery: move the segment far behind to the front
        while (nextSegmentZ < pz + segmentLength * segmentsAhead)
        {
            if (segments.Count > 0 && segments.Peek().position.z < pz - segmentLength * 1.5f)
            {
                Transform s = segments.Dequeue();
                s.position = new Vector3(0f, 0f, nextSegmentZ);
                segments.Enqueue(s);
                nextSegmentZ += segmentLength;
            }
            else AddSegment();
        }

        while (nextRowZ < pz + SpawnAhead) SpawnRow();

        if (player.Running) CheckContacts();
        CleanUp(pz - 12f);
    }

    void AddSegment()
    {
        GameObject s = Instantiate(segmentPrefab, new Vector3(0f, 0f, nextSegmentZ), Quaternion.identity, transform);
        metro.BuildSegment(s.transform, segmentLength, segmentIndex++);
        segments.Enqueue(s.transform);
        nextSegmentZ += segmentLength;
    }

    // =====================================================================
    //  Row generation
    // =====================================================================

    void SpawnRow()
    {
        float z = nextRowZ;
        float speed = Mathf.Max(player.Speed, 9f);
        float gap = Mathf.Max(13f, speed * 1.05f) + (float)rng.NextDouble() * 5f;

        if (z >= nextGateZ)
        {
            SpawnGate(z);
            nextGateZ = z + 520f + (float)rng.NextDouble() * 200f;
            nextRowZ = z + gap * 1.6f;
            return;
        }

        int previousSafe = safeLane;
        safeLane = Mathf.Clamp(previousSafe + rng.Next(-1, 2), 0, 2);
        double roll = rng.NextDouble();

        if (roll < 0.10 + 0.06 * D)
        {
            SpawnProjectile(z);
            nextRowZ = z + gap * 1.4f;
            return;
        }

        // Lane contents: 0 empty, 1 block, 2 low, 3 high, 4 falling crate
        var lanes = new int[3];
        for (int l = 0; l < 3; l++)
        {
            if (l == safeLane)
            {
                // The safe lane is free, or needs a jump / roll (never a block)
                double a = rng.NextDouble();
                lanes[l] = a < 0.55 - 0.25 * D ? 0 : a < 0.8 ? 2 : 3;
                continue;
            }
            double b = rng.NextDouble();
            if (b < 0.45 + 0.3 * D) lanes[l] = 1;
            else if (b < 0.62 + 0.2 * D) lanes[l] = 2;
            else if (b < 0.72 + 0.18 * D) lanes[l] = 3;
            else if (b < 0.80 + 0.12 * D) lanes[l] = 4;
            else lanes[l] = 0;
        }
        // Lanes the runner must cross between the old and new safe lane must not be blocked
        if (Mathf.Abs(safeLane - previousSafe) == 1 && lanes[previousSafe] == 1 && rng.NextDouble() < 0.5)
            lanes[previousSafe] = 0;

        bool anyHigh = false;
        bool adBoard = z >= nextAdBoardZ && adBoardPrefab != null && AdsManager.Instance != null && AdsManager.Instance.CanShowRewarded;
        for (int l = 0; l < 3; l++)
        {
            switch (lanes[l])
            {
                case 1:
                    if (adBoard)
                    {
                        SpawnObstacle(adBoardPrefab, l, z);
                        adBoard = false;
                        nextAdBoardZ = z + 350f + (float)rng.NextDouble() * 250f;
                    }
                    else
                    {
                        // Keep the same number of random draws as the original block spawn.
                        int variant = rng.Next(3);
                        rng.NextDouble();
                        RunObstacle train = metro.SpawnTrain(variant, new Vector3(X(l), 0f, z), transform);
                        spawned.Add(train.gameObject);
                    }
                    break;
                case 2: SpawnObstacle(Pick(lowPrefabs), l, z); break;
                case 3: anyHigh = true; break;
                case 4: SpawnDropper(l, z); break;
            }
        }
        if (anyHigh) SpawnFans(lanes, z);

        // Coins along the safe lane up to the next row, in an arc over a jump
        if (rng.NextDouble() < 0.75)
        {
            int count = 5 + rng.Next(0, 4);
            float start = z - gap * 0.5f;
            for (int i = 0; i < count; i++)
            {
                float cz = start + i * 1.6f;
                float arc = lanes[safeLane] == 2 ? Mathf.Max(0f, 1.6f - Mathf.Abs(cz - z) * 0.35f) : 0f;
                float cy = lanes[safeLane] == 3 && Mathf.Abs(cz - z) < 1.5f ? 0.45f : 1f + arc;
                SpawnCoin(new Vector3(X(safeLane), cy, cz));
            }
        }

        if (z >= nextPowerZ && powerUpPrefabs != null && powerUpPrefabs.Length > 0)
        {
            GameObject p = Instantiate(Pick(powerUpPrefabs), new Vector3(X(safeLane), 1.1f, z + gap * 0.5f), Quaternion.identity, transform);
            spawned.Add(p);
            pickups.Add(p.GetComponent<RunPickup>());
            nextPowerZ = z + 260f + (float)rng.NextDouble() * 200f;
        }
        else if (z >= nextShieldZ)
        {
            Spawn(shieldPrefab, new Vector3(X(safeLane), 1.1f, z + gap * 0.5f), shields);
            nextShieldZ = z + 450f + (float)rng.NextDouble() * 250f;
        }
        nextRowZ = z + gap;
    }

    T Pick<T>(T[] list) => list[rng.Next(list.Length)];

    RunObstacle SpawnObstacle(GameObject prefab, int lane, float z)
    {
        GameObject go = Instantiate(prefab, new Vector3(X(lane), 0f, z), Quaternion.Euler(0f, 180f + (float)rng.NextDouble() * 6f - 3f, 0f), transform);
        spawned.Add(go);
        return go.GetComponent<RunObstacle>();
    }

    void SpawnFans(int[] lanes, float z)
    {
        GameObject arch = Instantiate(fanArchPrefab, new Vector3(0f, 0f, z), Quaternion.identity, transform);
        spawned.Add(arch);
        for (int l = 0; l < 3; l++)
        {
            Transform fan = arch.transform.Find("Fan " + l);
            if (fan != null) fan.gameObject.SetActive(lanes[l] == 3);
        }
    }

    void SpawnDropper(int lane, float z)
    {
        GameObject go = Instantiate(dropperPrefab, new Vector3(X(lane), 9f, z), Quaternion.Euler(0f, (float)rng.NextDouble() * 360f, 0f), transform);
        spawned.Add(go);
        // Drops when the runner is about 2.6 s away: it lands (fall ≈ 1.3 s) well before the runner arrives
        Dropper d = go.GetComponent<Dropper>();
        if (d != null) d.DropWhenPlayerWithin(Mathf.Max(player.Speed, 9f) * 2.6f);
        GameObject ring = Instantiate(warningPrefab, new Vector3(X(lane), 0.03f, z), Quaternion.identity, transform);
        spawned.Add(ring);
        go.AddComponent<DropWarning>().Ring = ring;
    }

    void SpawnProjectile(float z)
    {
        // The phone waits high above the path; the trigger volume wakes it, then it flies
        // down the lane the runner is in at that moment (FlyAtPlayer lane mode).
        GameObject phone = Instantiate(projectilePrefab, new Vector3(0f, 1.65f, z + 10f), Quaternion.Euler(0f, 180f, 0f), transform);
        spawned.Add(phone);
        var trigger = new GameObject("Trigger Volume");
        trigger.transform.SetParent(transform, false);
        trigger.transform.position = new Vector3(0f, 1f, z - Mathf.Max(player.Speed, 9f) * 0.6f);
        var box = trigger.AddComponent<BoxCollider>();
        box.isTrigger = true;
        box.size = new Vector3(9f, 3f, 1f);
        trigger.AddComponent<TriggerProjectile>().Arm(new[] { phone });
        spawned.Add(trigger);
        for (int i = 0; i < 4; i++) SpawnCoin(new Vector3(X(safeLane), 1f, z + 14f + i * 1.6f));
    }

    void SpawnGate(float z)
    {
        GameObject go = Instantiate(gatePrefab, new Vector3(0f, 0f, z), Quaternion.identity, transform);
        spawned.Add(go);
        MathGate gate = go.GetComponent<MathGate>();
        AlgebraProblem p = AlgebraGenerator.Linear(rng);
        int answer = p.Answers[0];
        int correctLane = rng.Next(3);
        var options = new int[3];
        var used = new HashSet<int> { answer };
        for (int l = 0; l < 3; l++)
        {
            if (l == correctLane) { options[l] = answer; continue; }
            int wrong;
            do wrong = answer + rng.Next(-6, 7); while (used.Contains(wrong));
            used.Add(wrong);
            options[l] = wrong;
        }
        gate.Setup(p.Question, options, correctLane, p.AnswerText);
        gates.Add(gate);
    }

    void SpawnCoin(Vector3 p) => Spawn(coinPrefab, p, coins);

    void Spawn(GameObject prefab, Vector3 p, List<Transform> list)
    {
        GameObject go = Instantiate(prefab, p, Quaternion.identity, transform);
        list.Add(go.transform);
        spawned.Add(go);
    }

    // =====================================================================
    //  Exact contact checks
    // =====================================================================

    void CheckContacts()
    {
        Bounds me = player.HitBox;
        Vector3 center = me.center;

        for (int i = RunObstacle.All.Count - 1; i >= 0; i--)
        {
            RunObstacle o = RunObstacle.All[i];
            if (o.Passed || !o.Active) continue;
            Bounds b = o.Box;
            if (b.max.z < me.min.z)
            {
                o.Passed = true;
                // a phone that missed would fly on into the camera: it is gone once it is behind the runner
                if (o.Kind == ObstacleKind.Projectile) Destroy(o.gameObject);
                if (o.MinGap < 0.3f) NearMiss?.Invoke();
                continue;
            }
            if (b.min.z > me.max.z + 0.5f) continue;
            if (b.Intersects(me))
            {
                o.Spent = true;
                coinStreak = 0;
                Hit?.Invoke(o);
                return;
            }
            // Gap between the boxes while they overlap along the track (for "close call" bonuses)
            if (b.min.z <= me.max.z && b.max.z >= me.min.z)
            {
                float gx = Mathf.Max(b.min.x - me.max.x, me.min.x - b.max.x);
                float gy = Mathf.Max(b.min.y - me.max.y, me.min.y - b.max.y);
                o.MinGap = Mathf.Min(o.MinGap, Mathf.Max(gx, gy));
            }
        }

        float reach = Mathf.Max(0.9f, MagnetRadius);
        for (int i = coins.Count - 1; i >= 0; i--)
        {
            Transform c = coins[i];
            if (c == null) { coins.RemoveAt(i); continue; }
            float d = Vector3.Distance(c.position, center);
            if (MagnetRadius > 0f && d < MagnetRadius)
                c.position = Vector3.MoveTowards(c.position, center, (player.Speed + 18f) * Time.deltaTime);
            if (d < 0.9f)
            {
                coins.RemoveAt(i);
                Destroy(c.gameObject);
                coinStreak = CoinStreak + 1;
                lastCoinDistance = player.Distance;
                Coin?.Invoke();
            }
            else if (d > reach && c.position.z < center.z - 2f) coins.RemoveAt(i);
        }

        for (int i = shields.Count - 1; i >= 0; i--)
        {
            Transform s = shields[i];
            if (s == null) { shields.RemoveAt(i); continue; }
            if (Vector3.Distance(s.position, center) < 1.1f)
            {
                shields.RemoveAt(i);
                Destroy(s.gameObject);
                ShieldPicked?.Invoke();
            }
        }

        for (int i = pickups.Count - 1; i >= 0; i--)
        {
            RunPickup p = pickups[i];
            if (p == null) { pickups.RemoveAt(i); continue; }
            if (Vector3.Distance(p.transform.position, center) < 1.2f)
            {
                pickups.RemoveAt(i);
                PowerKind kind = p.Kind;
                Destroy(p.gameObject);
                PowerUp?.Invoke(kind);
            }
        }

        for (int i = gates.Count - 1; i >= 0; i--)
        {
            MathGate g = gates[i];
            if (g == null) { gates.RemoveAt(i); continue; }
            float ahead = g.transform.position.z - center.z;
            if (!g.Announced && ahead < 110f)
            {
                g.Announced = true;
                GateAhead?.Invoke(g.Question);
            }
            if (ahead < 0f)
            {
                bool correct = g.Pass(player.Lane);
                gates.RemoveAt(i);
                GatePassed?.Invoke(correct, g.Solution);
            }
        }
    }

    void CleanUp(float behindZ)
    {
        for (int i = spawned.Count - 1; i >= 0; i--)
        {
            GameObject go = spawned[i];
            if (go == null) { spawned.RemoveAt(i); continue; }
            if (go.transform.position.z < behindZ - 8f)
            {
                spawned.RemoveAt(i);
                Destroy(go);
            }
        }
    }

    /// <summary>After "continue": clears every obstacle close ahead so the runner gets a fair restart.</summary>
    public void ClearAhead(float metres)
    {
        float pz = player.transform.position.z;
        for (int i = RunObstacle.All.Count - 1; i >= 0; i--)
        {
            RunObstacle o = RunObstacle.All[i];
            if (o.transform.position.z > pz - 2f && o.transform.position.z < pz + metres)
            {
                o.Spent = true;
                Shatter(o);
            }
        }
    }

    /// <summary>Removes the obstacle that a shield broke.</summary>
    public void Shatter(RunObstacle o)
    {
        foreach (Renderer r in o.GetComponentsInChildren<Renderer>()) r.enabled = false;
        foreach (Collider c in o.GetComponentsInChildren<Collider>()) c.enabled = false;
    }
}

/// <summary>Keeps a falling crate's red ground circle pulsing until the crate lands, then removes it.</summary>
public class DropWarning : MonoBehaviour
{
    public GameObject Ring;
    float t;

    void Update()
    {
        if (Ring == null) return;
        t += Time.deltaTime;
        float s = 1.6f + Mathf.Sin(t * 10f) * 0.12f;
        Ring.transform.localScale = new Vector3(s, 1f, s);
        if (transform.position.y < 0.6f) Destroy(Ring, 0.4f);
    }
}
