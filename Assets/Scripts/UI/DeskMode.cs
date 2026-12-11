using System;
using System.Collections;
using System.Runtime.InteropServices;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UIFactory;

/// <summary>
/// Desk Mode: while you focus, the game shrinks to a small always-on-top window in the corner
/// of the screen. You keep working in other apps and still see your timer, task, coins
/// and your room. Drag it anywhere; Expand brings the full game back.
/// </summary>
public class DeskMode : MonoBehaviour
{
    public static DeskMode Instance { get; private set; }

    const int MiniWidth = 440, MiniHeight = 270;

    public bool Active { get; private set; }

    RectTransform canvas;
    TextMeshProUGUI timeText, modeText, taskText, coinsText, pauseLabel;
    int coinsAtStart;
    int savedWidth = 1600, savedHeight = 900;

#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
    [StructLayout(LayoutKind.Sequential)]
    struct RECT { public int Left, Top, Right, Bottom; }

    [DllImport("user32.dll")] static extern IntPtr GetActiveWindow();
    [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern IntPtr FindWindow(string cls, string title);
    [DllImport("user32.dll")] static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
    [DllImport("user32.dll")] static extern bool GetWindowRect(IntPtr hWnd, out RECT rect);
    [DllImport("user32.dll")] static extern bool SystemParametersInfo(uint action, uint param, ref RECT rect, uint winIni);

    const uint SWP_NOSIZE = 0x0001, SWP_NOMOVE = 0x0002, SWP_SHOWWINDOW = 0x0040;
    static readonly IntPtr HWND_TOPMOST = new IntPtr(-1), HWND_NOTOPMOST = new IntPtr(-2);

    IntPtr hwnd;

    IntPtr Window
    {
        get
        {
            if (hwnd == IntPtr.Zero) hwnd = FindWindow(null, Application.productName);
            if (hwnd == IntPtr.Zero) hwnd = GetActiveWindow();
            return hwnd;
        }
    }

    /// <summary>Moves the window (keeping its size) so it sits in a corner or the middle of the work area.</summary>
    void MoveWindow(bool corner, IntPtr order)
    {
        IntPtr w = Window;
        if (w == IntPtr.Zero) return;
        GetWindowRect(w, out RECT r);
        int width = r.Right - r.Left, height = r.Bottom - r.Top;
        var area = new RECT();
        SystemParametersInfo(0x0030, 0, ref area, 0);   // work area = screen without the taskbar
        int x = corner ? area.Right - width - 12 : area.Left + (area.Right - area.Left - width) / 2;
        int y = corner ? area.Bottom - height - 12 : area.Top + (area.Bottom - area.Top - height) / 2;
        SetWindowPos(w, order, Mathf.Max(area.Left, x), Mathf.Max(area.Top, y), 0, 0, SWP_NOSIZE | SWP_SHOWWINDOW);
    }
#endif

    void Awake()
    {
        Instance = this;
    }

    void Start()
    {
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        hwnd = GetActiveWindow();
#endif
        BuildUI();
        canvas.gameObject.SetActive(false);
        if (FocusTimer.Instance != null) FocusTimer.Instance.PhaseFinished += OnPhaseFinished;
    }

    void OnDestroy()
    {
        if (FocusTimer.Instance != null) FocusTimer.Instance.PhaseFinished -= OnPhaseFinished;
        if (Active) Exit();
    }

    // =====================================================================

    public void Toggle()
    {
        if (Active) Exit(); else Enter();
    }

    public void Enter()
    {
        if (Active || Application.isMobilePlatform) return;   // a phone has no windows to shrink
        Active = true;
        coinsAtStart = GameManager.Instance.Data.coins;
        if (BuildMode.Instance != null && BuildMode.Instance.Active) BuildMode.Instance.Exit();
        if (UIManager.Instance != null) UIManager.Instance.CloseAll();
        SitAtDesk();
        canvas.gameObject.SetActive(true);
        Application.targetFrameRate = 24;
        QualitySettings.vSyncCount = 0;
        savedWidth = Screen.width;
        savedHeight = Screen.height;
        StartCoroutine(ShrinkWindow());
        SoundFX.Click();
    }

    public void Exit()
    {
        if (!Active) return;
        Active = false;
        canvas.gameObject.SetActive(false);
        Application.targetFrameRate = -1;
        QualitySettings.vSyncCount = 1;
        RestoreWindow();
    }

    /// <summary>Sits the player at the desk so the mini window shows the work spot.</summary>
    void SitAtDesk()
    {
        if (PlayerSeat.Current == null || PlayerSeat.Current.IsSeated) return;
        foreach (Interactable it in FindObjectsByType<Interactable>(FindObjectsSortMode.None))
        {
            if (it.Station != StationType.Focus) continue;
            Transform seat = it.SeatPoint;
            if (seat != null) PlayerSeat.Current.SitDown(seat);
            return;
        }
    }

    IEnumerator ShrinkWindow()
    {
        Screen.SetResolution(MiniWidth, MiniHeight, FullScreenMode.Windowed);
        yield return null;
        yield return null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        MoveWindow(true, HWND_TOPMOST);
#endif
    }

    void RestoreWindow()
    {
        Screen.SetResolution(Mathf.Max(1024, savedWidth), Mathf.Max(600, savedHeight), FullScreenMode.Windowed);
        if (isActiveAndEnabled) StartCoroutine(CenterAfterResize());
    }

    IEnumerator CenterAfterResize()
    {
        yield return null;
        yield return null;
#if UNITY_STANDALONE_WIN && !UNITY_EDITOR
        MoveWindow(false, HWND_NOTOPMOST);
#endif
    }

    void OnPhaseFinished(TimerMode finished)
    {
        if (!Active) return;
        modeText.text = finished == TimerMode.Focus ? "SESSION COMPLETE!" : "BREAK OVER";
        modeText.color = Success;
    }

    // =====================================================================
    //  The mini window's own small interface
    // =====================================================================

    void BuildUI()
    {
        var go = new GameObject("Desk Mode UI", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        go.transform.SetParent(transform, false);
        var c = go.GetComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 50;
        var scaler = go.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(MiniWidth, MiniHeight);
        scaler.matchWidthOrHeight = 0.5f;
        canvas = (RectTransform)go.transform;

        Image shade = MakeImage(canvas, "Shade", new Color(0.03f, 0.03f, 0.06f, 0.55f));
        shade.rectTransform.Stretch();
        shade.raycastTarget = false;

        Image bar = Panel(canvas, "Drag Bar", new Color(0.05f, 0.05f, 0.09f, 0.9f), 3f);
        bar.rectTransform.anchorMin = new Vector2(0f, 1f);
        bar.rectTransform.anchorMax = new Vector2(1f, 1f);
        bar.rectTransform.pivot = new Vector2(0.5f, 1f);
        bar.rectTransform.offsetMin = new Vector2(6f, -32f);
        bar.rectTransform.offsetMax = new Vector2(-6f, -4f);
        TextMeshProUGUI title = MakeText(bar.transform, "Title", "Esc / H = full window", 12f, TextMuted, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        title.rectTransform.Stretch(10f, 80f, 0f, 0f);
        Button expand = MakeButton(bar.transform, "Expand", "Expand", Accent, TextDark, Exit, 12f);
        ((RectTransform)expand.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-4f, 0f), new Vector2(70f, 22f));

        modeText = MakeText(canvas, "Mode", "FOCUSING", 13f, Accent, TextAlignmentOptions.Center, FontStyles.Bold);
        modeText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -40f), new Vector2(420f, 20f));
        timeText = MakeText(canvas, "Time", "25:00", 64f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        timeText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -58f), new Vector2(420f, 76f));
        timeText.overflowMode = TextOverflowModes.Overflow;
        timeText.outlineWidth = 0.15f;
        timeText.outlineColor = new Color32(0, 0, 0, 180);
        taskText = MakeText(canvas, "Task", "", 14f, Color.white, TextAlignmentOptions.Center);
        taskText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -136f), new Vector2(420f, 22f));
        coinsText = MakeText(canvas, "Coins", "", 14f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        coinsText.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -160f), new Vector2(420f, 22f));

        RectTransform row = MakeRect("Buttons", canvas).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 10f), new Vector2(420f, 36f));
        var h = row.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.spacing = 8f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = true;
        Button pause = MakeButton(row, "Pause", "Pause", Card, TextMain, () =>
        {
            FocusTimer t = FocusTimer.Instance;
            if (t.IsRunning) t.Pause(); else t.Resume();
        }, 14f);
        pauseLabel = pause.GetComponentInChildren<TextMeshProUGUI>();
        MakeButton(row, "Break", "5-min break", TealDark, TextMain, () => FocusTimer.Instance.StartBreak(GameManager.Instance.Data.breakMinutesPreset), 14f);
        MakeButton(row, "Stop", "Stop", DangerDark, TextMain, () => FocusTimer.Instance.Stop(), 14f);
    }

    void Update()
    {
        if (!Active) return;
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.H) || Input.GetKeyDown(KeyCode.F))
        {
            Exit();
            return;
        }
        FocusTimer t = FocusTimer.Instance;
        GameManager gm = GameManager.Instance;
        if (t.Mode != TimerMode.Idle)
        {
            bool focus = t.Mode == TimerMode.Focus;
            modeText.text = (focus ? "FOCUSING" : "ON BREAK") + (t.IsRunning ? "" : "  ·  PAUSED");
            modeText.color = focus ? Accent : Teal;
            timeText.text = UIManager.FormatTime(t.Remaining);
        }
        else if (!modeText.text.Contains("COMPLETE") && !modeText.text.Contains("OVER"))
        {
            modeText.text = "READY";
            modeText.color = TextMuted;
            timeText.text = UIManager.FormatTime(gm.Data.focusMinutesPreset * 60f);
        }
        pauseLabel.text = t.IsRunning || t.Mode == TimerMode.Idle ? "Pause" : "Resume";
        TaskItem task = gm.ActiveTask;
        taskText.text = task != null ? task.title : "No task selected";
        coinsText.text = $"+{Mathf.Max(0, gm.Data.coins - coinsAtStart)} coins this session   ·   Level {gm.Data.level}";
    }
}
