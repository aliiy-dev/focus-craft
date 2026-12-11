using System;
using UnityEngine;

public enum TimerMode { Idle, Focus, Break }

/// <summary>
/// Pomodoro timer based on the real clock (DateTime.UtcNow), not on frame time:
///   remaining = endTime − now
///   paid minutes = floor((duration − remaining) / 60)
/// so lag, pauses of the game window or even closing the game cannot add or lose time.
/// The state is saved; if a session ended while the game was closed, it is completed on the next start.
/// </summary>
public class FocusTimer : MonoBehaviour
{
    public static FocusTimer Instance { get; private set; }

    public TimerMode Mode { get; private set; } = TimerMode.Idle;
    public bool IsRunning { get; private set; }
    public float Duration { get; private set; }
    public float SpeedMultiplier { get; private set; } = 1f;

    DateTime endUtc;
    float pausedRemaining;
    int creditedMinutes;

    public float Remaining => IsRunning ? Mathf.Max(0f, (float)(endUtc - DateTime.UtcNow).TotalSeconds) : pausedRemaining;
    public bool IsFocusing => IsRunning && Mode == TimerMode.Focus;
    public bool IsOnBreak => Mode == TimerMode.Break;
    public bool IsActive => Mode != TimerMode.Idle;
    public float Progress => Duration > 0f ? 1f - Remaining / Duration : 0f;
    public int CreditedMinutes => creditedMinutes;

    public event Action<TimerMode> PhaseFinished;

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
        Restore();
    }

    // ------------------------------------------------------------------

    public bool StartFocus(int minutes)
    {
        if (Mode == TimerMode.Focus)
        {
            GameManager.Instance.Toast("A focus session is already running. Stop it first to start a new one.", UIFactory.TextMuted);
            return false;
        }
        Begin(TimerMode.Focus, minutes);
        SoundFX.Start();
        GameManager.Instance.Toast($"{minutes}-minute focus started. Do your real work now!", UIFactory.Accent);
        return true;
    }

    public bool StartBreak(int minutes)
    {
        if (Mode == TimerMode.Focus)
        {
            GameManager.Instance.Toast("Finish or stop your focus session before taking a break.", UIFactory.TextMuted);
            return false;
        }
        Begin(TimerMode.Break, minutes);
        SoundFX.Start();
        GameManager.Instance.Toast($"{minutes}-minute break. Stretch, drink water, rest your eyes.", UIFactory.Teal);
        return true;
    }

    void Begin(TimerMode mode, int minutes)
    {
        Mode = mode;
        Duration = minutes * 60f;
        endUtc = DateTime.UtcNow.AddSeconds(Duration);
        pausedRemaining = Duration;
        creditedMinutes = 0;
        IsRunning = true;
        Persist();
    }

    public void Pause()
    {
        if (!IsRunning) return;
        pausedRemaining = Remaining;
        IsRunning = false;
        Persist();
    }

    public void Resume()
    {
        if (Mode == TimerMode.Idle || IsRunning) return;
        endUtc = DateTime.UtcNow.AddSeconds(pausedRemaining);
        IsRunning = true;
        Persist();
    }

    public void Stop()
    {
        if (Mode == TimerMode.Focus && creditedMinutes > 0)
            GameManager.Instance.Toast($"Session stopped. You kept the rewards for {creditedMinutes} focused minutes.", UIFactory.TextMuted);
        Reset();
    }

    void Reset()
    {
        Mode = TimerMode.Idle;
        IsRunning = false;
        Duration = 0f;
        pausedRemaining = 0f;
        creditedMinutes = 0;
        Persist();
    }

    /// <summary>Developer test mode: time runs 60x faster (editor, development builds and auto-tests only).</summary>
    public void ToggleTestSpeed()
    {
        SpeedMultiplier = SpeedMultiplier > 1f ? 1f : 60f;
        GameManager.Instance.Toast(SpeedMultiplier > 1f ? "Test mode ON: timer x60" : "Test mode OFF", UIFactory.TextMuted);
    }

    static bool TestModeAllowed => Application.isEditor || Debug.isDebugBuild || DevAutoShot.Enabled;

    // ------------------------------------------------------------------

    void Update()
    {
        if (TestModeAllowed && Input.GetKeyDown(KeyCode.F9)) ToggleTestSpeed();
        if (!IsRunning) return;

        // Test mode moves the end time closer, which is the same as time running faster
        if (SpeedMultiplier > 1f) endUtc = endUtc.AddSeconds(-Time.unscaledDeltaTime * (SpeedMultiplier - 1f));

        PayMinutes();
        if (Remaining <= 0f) FinishPhase();
    }

    void PayMinutes()
    {
        if (Mode != TimerMode.Focus) return;
        int elapsedMinutes = Mathf.FloorToInt((Duration - Remaining) / 60f + 0.0001f);
        int target = Mathf.Min(elapsedMinutes, Mathf.RoundToInt(Duration / 60f));
        bool paid = false;
        while (creditedMinutes < target)
        {
            creditedMinutes++;
            GameManager.Instance.AddFocusMinute();
            paid = true;
        }
        if (paid) Persist();
    }

    void FinishPhase()
    {
        TimerMode finished = Mode;
        int minutes = Mathf.RoundToInt(Duration / 60f);
        PayMinutes();
        Reset();

        SoundFX.Chime();
        if (finished == TimerMode.Focus) GameManager.Instance.CompleteFocusSession(minutes);
        else GameManager.Instance.Toast("Break is over. Ready for another focus session?", UIFactory.Teal);
        PhaseFinished?.Invoke(finished);
    }

    // ------------------------------------------------------------------
    //  Saving
    // ------------------------------------------------------------------

    void Persist()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        TimerState s = gm.Data.timer;
        s.mode = (int)Mode;
        s.running = IsRunning;
        s.endUtcTicks = endUtc.Ticks;
        s.pausedRemaining = pausedRemaining;
        s.duration = Duration;
        s.creditedMinutes = creditedMinutes;
        gm.Save();
    }

    void Restore()
    {
        TimerState s = GameManager.Instance.Data.timer;
        if (s.mode == (int)TimerMode.Idle || s.duration <= 0f) return;

        Mode = (TimerMode)s.mode;
        IsRunning = s.running;
        Duration = s.duration;
        endUtc = new DateTime(s.endUtcTicks, DateTimeKind.Utc);
        pausedRemaining = s.pausedRemaining;
        creditedMinutes = s.creditedMinutes;

        if (IsRunning && Remaining <= 0f)
        {
            GameManager.Instance.Toast("Your session finished while the game was closed - rewards added.", UIFactory.Teal);
            FinishPhase();
        }
        else if (Mode != TimerMode.Idle)
        {
            GameManager.Instance.Toast("Your timer was restored.", UIFactory.TextMuted);
        }
    }
}
