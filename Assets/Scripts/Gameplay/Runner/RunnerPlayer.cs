using UnityEngine;

/// <summary>
/// The Break Run runner: three lanes, jump and roll. It moves itself every frame (kinematic body),
/// so where you see the runner is exactly where its hit box is.
///
///   lane x      x ← x + (x* − x)·(1 − e^(−kΔt)),   k = 16      (smooth, frame-rate independent)
///   jump        y = v0·t − ½·g·t²,   v0 = 2h/T,   g = 2h/T²     (apex h = 1.5 m after T = 0.36 s)
///   roll        hit box height 1.45 m → 0.65 m for 0.65 s;  rolling in the air = fast fall
///   speed       v = min(vMax, v0 + c·√distance)
/// Inputs are buffered for 0.15 s, so a jump pressed just before landing still happens.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public class RunnerPlayer : MonoBehaviour
{
    public const float LaneWidth = 2.4f;
    public const float StandHeight = 1.45f, RollHeight = 0.65f, HalfWidth = 0.27f, HalfDepth = 0.25f;

    [SerializeField] float startSpeed = 9f;
    [SerializeField] float maxSpeed = 21f;
    [SerializeField] float speedGrowth = 0.34f;
    [SerializeField] float jumpHeight = 1.5f;
    [SerializeField] float timeToApex = 0.36f;
    [SerializeField] float rollTime = 0.65f;
    [SerializeField] float laneSharpness = 16f;
    [SerializeField] Transform model;
    [SerializeField] float modelScale = 0.85f;
    [SerializeField] Transform legL, legR, armL, armR;
    [SerializeField] Transform kneeL, kneeR, elbowL, elbowR;

    public static RunnerPlayer Instance { get; private set; }
    public static bool Autopilot;   // used by the screenshot tool to play by itself

    public bool Running { get; set; }
    public int Lane { get; private set; } = 1;
    public float Speed { get; private set; }
    public float Distance { get; private set; }
    public float Height => y;
    public bool Grounded => grounded;
    public bool Rolling => rollTimer > 0f;
    public float LaneX(int lane) => (lane - 1) * LaneWidth;
    public float LastLaneChange { get; private set; } = -9f;
    /// <summary>Super sneakers: 1 = normal, 1.6 = jumps 60 % higher (and a little longer).</summary>
    public float JumpBoost { get; set; } = 1f;

    float x, y, vy, startZ;
    bool grounded = true, rollOnLand;
    float rollTimer;
    float jumpBuffer, rollBuffer;
    int laneBuffer;
    float runPhase, lean;
    Vector2 swipeStart;
    bool swipeUsed;
    float lastTap = -1f;

    float Apex => jumpHeight * JumpBoost;
    float ApexTime => timeToApex * Mathf.Sqrt(JumpBoost);
    float Gravity => 2f * Apex / (ApexTime * ApexTime);
    float JumpSpeed => 2f * Apex / ApexTime;

    public Bounds HitBox
    {
        get
        {
            float h = Rolling ? RollHeight : StandHeight;
            Vector3 p = transform.position;
            return new Bounds(new Vector3(p.x, p.y + h / 2f, p.z), new Vector3(HalfWidth * 2f, h, HalfDepth * 2f));
        }
    }

    void Awake()
    {
        Instance = this;
        var rb = GetComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.freezeRotation = true;
        rb.interpolation = RigidbodyInterpolation.None;
        startZ = transform.position.z;
        x = transform.position.x;
        Speed = startSpeed;
    }

    void Update()
    {
        if (!Running)
        {
            Animate(0f);
            return;
        }
        ReadInput();
        if (Autopilot) Bot();

        float dt = Time.deltaTime;
        Speed = Mathf.Min(maxSpeed, startSpeed + speedGrowth * Mathf.Sqrt(Distance));

        // Buffered commands
        if (laneBuffer != 0)
        {
            int target = Mathf.Clamp(Lane + laneBuffer, 0, 2);
            if (target != Lane)
            {
                Lane = target;
                LastLaneChange = Time.time;
                SoundFX.Click();
            }
            else if (Mathf.Abs(x - LaneX(Lane)) < 0.05f) RunnerEvents.WallBump();
            laneBuffer = 0;
        }
        if (jumpBuffer > 0f && grounded)
        {
            vy = JumpSpeed;
            grounded = false;
            rollTimer = 0f;
            rollOnLand = false;
            jumpBuffer = 0f;
            SoundFX.Step();
        }
        if (rollBuffer > 0f)
        {
            if (!grounded)
            {
                vy = Mathf.Min(vy, -2.2f * JumpSpeed);   // fast fall, then roll on landing
                rollOnLand = true;
            }
            else StartRoll();
            rollBuffer = 0f;
        }
        jumpBuffer -= dt;
        rollBuffer -= dt;
        rollTimer -= dt;

        // Vertical motion
        if (!grounded)
        {
            vy -= Gravity * dt;
            y += vy * dt;
            if (y <= 0f)
            {
                y = 0f;
                vy = 0f;
                grounded = true;
                if (rollOnLand) StartRoll();
            }
        }

        // Sideways and forward
        float targetX = LaneX(Lane);
        float before = x;
        x += (targetX - x) * (1f - Mathf.Exp(-laneSharpness * dt));
        lean = Mathf.Lerp(lean, (x - before) / Mathf.Max(dt, 0.0001f) * -2.2f, 1f - Mathf.Exp(-12f * dt));
        Vector3 p = transform.position;
        p.z += Speed * dt;
        transform.position = new Vector3(x, y, p.z);
        Distance = p.z - startZ;
        Animate(dt);
    }

    // ---------------------------------------------------------------- input

    void ReadInput()
    {
        if (Input.GetKeyDown(KeyCode.A) || Input.GetKeyDown(KeyCode.LeftArrow)) laneBuffer = -1;
        if (Input.GetKeyDown(KeyCode.D) || Input.GetKeyDown(KeyCode.RightArrow)) laneBuffer = 1;
        if (Input.GetKeyDown(KeyCode.W) || Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.Space)) Jump();
        if (Input.GetKeyDown(KeyCode.S) || Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.LeftControl)) Roll();

        // Swipes: touch on phones, mouse drag on a computer
        bool down, held, up;
        Vector2 pos;
        if (Input.touchCount > 0)
        {
            Touch t = Input.GetTouch(0);
            down = t.phase == TouchPhase.Began;
            up = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
            held = !down && !up;
            pos = t.position;
        }
        else
        {
            down = Input.GetMouseButtonDown(0);
            held = Input.GetMouseButton(0) && !down;
            up = Input.GetMouseButtonUp(0);
            pos = Input.mousePosition;
        }
        if (down)
        {
            swipeStart = pos;
            swipeUsed = false;
        }
        float threshold = Mathf.Max(40f, Screen.dpi > 0 ? Screen.dpi * 0.25f : Screen.height * 0.05f);
        if ((held || up) && !swipeUsed)
        {
            Vector2 d = pos - swipeStart;
            if (d.magnitude > threshold)
            {
                swipeUsed = true;
                if (Mathf.Abs(d.x) > Mathf.Abs(d.y)) laneBuffer = d.x > 0 ? 1 : -1;
                else if (d.y > 0) Jump();
                else Roll();
            }
        }
        if (up && !swipeUsed && Input.touchCount > 0)
        {
            // Double tap on a phone = Focus Time
            if (Time.unscaledTime - lastTap < 0.3f) RunnerEvents.RequestFocus();
            lastTap = Time.unscaledTime;
        }
    }

    void StartRoll()
    {
        rollTimer = rollTime;
        rollOnLand = false;
        SoundFX.Sit();
    }

    public void Jump() => jumpBuffer = 0.15f;
    public void Roll() => rollBuffer = 0.15f;
    public void ChangeLane(int dir) => laneBuffer = dir;

    // ---------------------------------------------------------------- look

    void Animate(float dt)
    {
        if (model == null) return;
        bool moving = Running && grounded && !Rolling;
        runPhase += dt * Speed * 0.9f;
        float swing = moving ? Mathf.Sin(runPhase) * 50f : 0f;
        if (!grounded) swing = 0f;
        if (legL != null) legL.localRotation = Quaternion.Euler(grounded ? swing : -45f, 0f, 0f);
        if (legR != null) legR.localRotation = Quaternion.Euler(grounded ? -swing : 15f, 0f, 0f);
        if (armL != null) armL.localRotation = Quaternion.Euler(-swing * 0.8f, 0f, 0f);
        if (armR != null) armR.localRotation = Quaternion.Euler(swing * 0.8f, 0f, 0f);

        // Knees bend most while a leg swings forward under the body; elbows stay bent like a real runner
        float kL = moving ? 12f + 70f * (0.5f + 0.5f * Mathf.Sin(runPhase + 1.4f)) : grounded ? 4f : 85f;
        float kR = moving ? 12f + 70f * (0.5f - 0.5f * Mathf.Sin(runPhase + 1.4f)) : grounded ? 4f : 30f;
        if (kneeL != null) kneeL.localRotation = Quaternion.Euler(kL, 0f, 0f);
        if (kneeR != null) kneeR.localRotation = Quaternion.Euler(kR, 0f, 0f);
        float e = moving ? -75f : grounded ? -12f : -60f;
        if (elbowL != null) elbowL.localRotation = Quaternion.Euler(e + (moving ? 12f * Mathf.Sin(runPhase) : 0f), 0f, 0f);
        if (elbowR != null) elbowR.localRotation = Quaternion.Euler(e - (moving ? 12f * Mathf.Sin(runPhase) : 0f), 0f, 0f);

        // The model's pivot is the middle of the body (0.85 m up), so a roll spins it in place
        if (Rolling)
        {
            float t = 1f - rollTimer / rollTime;
            model.localRotation = Quaternion.Euler(t * 360f, 0f, 0f);
            model.localScale = new Vector3(0.75f, 0.42f, 0.75f) * modelScale;
            model.localPosition = new Vector3(0f, 0.32f, 0f);
        }
        else
        {
            float bob = moving ? Mathf.Abs(Mathf.Sin(runPhase)) * 0.06f : 0f;
            model.localRotation = Quaternion.Euler(grounded ? 8f : -6f, 0f, Mathf.Clamp(lean, -18f, 18f));
            model.localScale = Vector3.one * modelScale;
            model.localPosition = new Vector3(0f, 0.85f * modelScale + bob, 0f);
        }
    }

    // ---------------------------------------------------------------- bot (screenshots / fairness test)

    void Bot()
    {
        float look = Speed * 0.55f;
        Bounds me = HitBox;
        RunObstacle threat = null;
        float nearest = 99f;
        foreach (RunObstacle o in RunObstacle.All)
        {
            if (!o.Active) continue;
            Bounds b = o.Box;
            float ahead = b.min.z - me.max.z;
            if (ahead < -0.2f || ahead > look) continue;
            if (b.max.x < LaneX(Lane) - HalfWidth || b.min.x > LaneX(Lane) + HalfWidth) continue;
            if (ahead < nearest)
            {
                nearest = ahead;
                threat = o;
            }
        }
        if (threat == null) return;
        switch (threat.Kind)
        {
            case ObstacleKind.Low:
            case ObstacleKind.Falling:
                if (nearest < Speed * 0.3f) Jump();
                break;
            case ObstacleKind.High:
            case ObstacleKind.Projectile:
                Roll();
                break;
            default:
                int best = Lane;
                float bestScore = -1f;
                for (int l = Mathf.Max(0, Lane - 1); l <= Mathf.Min(2, Lane + 1); l++)
                {
                    if (l == Lane) continue;
                    float free = FreeDistance(l, me);
                    if (free > bestScore)
                    {
                        bestScore = free;
                        best = l;
                    }
                }
                laneBuffer = best - Lane;
                break;
        }
    }

    float FreeDistance(int lane, Bounds me)
    {
        float free = 99f;
        foreach (RunObstacle o in RunObstacle.All)
        {
            if (!o.Active || (o.Kind != ObstacleKind.Block && o.Kind != ObstacleKind.AdBoard)) continue;
            Bounds b = o.Box;
            if (b.max.x < LaneX(lane) - HalfWidth || b.min.x > LaneX(lane) + HalfWidth) continue;
            float ahead = b.min.z - me.max.z;
            if (ahead > -1.5f) free = Mathf.Min(free, Mathf.Max(0f, ahead));
        }
        return free;
    }
}

/// <summary>Small event hub between the runner, the track and the Break Run manager.</summary>
public static class RunnerEvents
{
    public static event System.Action FocusRequested;
    public static event System.Action WallBumped;
    public static void RequestFocus() => FocusRequested?.Invoke();
    public static void WallBump() => WallBumped?.Invoke();
}
