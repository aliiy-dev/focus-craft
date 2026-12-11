using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UIFactory;

public enum PanelType { None, Focus, Tasks, Shop, BreakRun, Menu, Help, Stats, Settings, Math }

/// <summary>
/// The room's interface: title screen, HUD, crosshair, pop-up messages and all windows
/// (Focus, Tasks, Shop, Break Run, Stats, Settings, Algebra, Menu, Help). Built from code and
/// rebuilt when the player picks another UI style template.
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    static bool titleDismissed;

    RectTransform canvasRoot, root, hud, modals, toasts;
    GameObject dim, titleScreen;
    readonly Dictionary<PanelType, GameObject> panels = new Dictionary<PanelType, GameObject>();
    PanelType current = PanelType.None;

    // HUD
    TextMeshProUGUI levelText, rankText, xpText, coinsText, streakText, timerLabel, timerText, promptText, seatHint;
    RectTransform xpFill;
    Image timerDot, crosshair;
    string prompt;
    float promptTime;

    // Focus
    TextMeshProUGUI focusMode, focusTime, focusStats, pauseLabel, startLabel, focusTaskLabel;
    RectTransform focusBarFill;
    readonly List<KeyValuePair<Image, int>> presetButtons = new List<KeyValuePair<Image, int>>();

    // Tasks
    TMP_InputField taskInput;
    RectTransform taskList;
    TextMeshProUGUI taskSummary;

    // Tutorial for new players
    RectTransform tutorialCard;
    TextMeshProUGUI tutorialText;
    Vector3 tutorialStartPos;
    float tutorialStartYaw;
    int tutorialItemsBase = -1;
    float tutorialDoneTimer;
    TextMeshProUGUI deskModeLabel;

    // Build Mode, sleeping and daily goals
    BuildPanel buildPanel;
    Image sleepOverlay;
    bool sleeping;
    TextMeshProUGUI questText;

    // Stats
    RectTransform statsCards, statsChart;
    TextMeshProUGUI statsFormulas;

    // Settings
    TextMeshProUGUI fovLabel, sensLabel, volLabel, bobLabel, resetLabel;
    bool resetArmed;

    // Algebra
    TextMeshProUGUI mathQuestion, mathFormat, mathFeedback, mathSteps, mathInfo;
    TMP_InputField mathInput;
    readonly List<KeyValuePair<Image, int>> mathDiffButtons = new List<KeyValuePair<Image, int>>();
    AlgebraProblem problem;
    int mathDifficulty = 1, mathCombo;
    bool problemSolved, problemRevealed;
    readonly System.Random rng = new System.Random();

    TextMeshProUGUI breakInfo;

    public bool IsBlocking => current != PanelType.None || (titleScreen != null && titleScreen.activeSelf) || sleeping ||
                              (BuildMode.Instance != null && BuildMode.Instance.Active) ||
                              (DeskMode.Instance != null && DeskMode.Instance.Active);

    void Awake()
    {
        Instance = this;
        UIStyle.Current = UIStyle.Get(GameManager.Instance.Data.settings.uiStyle);
        EnsureEventSystem();
        Build();
        titleScreen.SetActive(!titleDismissed);
    }

    void OnEnable()
    {
        if (GameManager.Instance == null) return;
        GameManager.Instance.ToastRequested += ShowToast;
        GameManager.Instance.Changed += OnDataChanged;
    }

    void OnDisable()
    {
        if (GameManager.Instance == null) return;
        GameManager.Instance.ToastRequested -= ShowToast;
        GameManager.Instance.Changed -= OnDataChanged;
    }

    void Build()
    {
        panels.Clear();
        presetButtons.Clear();
        mathDiffButtons.Clear();
        current = PanelType.None;

        canvasRoot = CreateCanvas(transform, "UI Canvas", 10);
        root = canvasRoot;
        hud = MakeRect("HUD", root).Stretch();
        dim = MakeImage(root, "Dim", Dim).gameObject;
        ((RectTransform)dim.transform).Stretch();
        modals = MakeRect("Windows", root).Stretch();
        toasts = MakeRect("Toasts", root).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -110f), new Vector2(560f, 600f));
        VerticalLayoutGroup toastLayout = Column(toasts.gameObject, 10f);
        toastLayout.childAlignment = TextAnchor.UpperRight;
        toastLayout.childForceExpandWidth = false;

        BuildHud();
        if (BuildMode.Instance != null)
        {
            buildPanel = GetComponent<BuildPanel>();
            if (buildPanel == null) buildPanel = gameObject.AddComponent<BuildPanel>();
            buildPanel.Build(root);
        }
        BuildFocusWindow();
        BuildTasksWindow();
        BuildBreakRunWindow();
        BuildStatsWindow();
        BuildSettingsWindow();
        BuildMathWindow();
        BuildMenuWindow();
        BuildHelpWindow();
        BuildTitleScreen();
        sleepOverlay = MakeImage(root, "Sleep", new Color(0f, 0f, 0.02f, 0f));
        sleepOverlay.rectTransform.Stretch();
        sleepOverlay.raycastTarget = false;
        dim.SetActive(false);
    }

    /// <summary>Applies a new UI style template by rebuilding the whole interface.</summary>
    public void RebuildUI(PanelType reopen)
    {
        bool title = titleScreen != null && titleScreen.activeSelf;
        Destroy(canvasRoot.gameObject);
        Build();
        titleScreen.SetActive(title);
        if (reopen != PanelType.None) Open(reopen);
    }

    void Update()
    {
        bool seated = PlayerSeat.Current != null && PlayerSeat.Current.IsSeated;
        Mover.InputLocked = IsBlocking || seated;
        MouseLook.Locked = IsBlocking;

        bool free = IsBlocking || TouchInput.Enabled;
        Cursor.lockState = free ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = free;

        bool mini = DeskMode.Instance != null && DeskMode.Instance.Active;
        Canvas main = canvasRoot.GetComponent<Canvas>();
        if (main.enabled == mini) main.enabled = !mini;
        if (mini) return;

        HandleHotkeys();
        RefreshHud();
        RefreshTutorial();
        if (current == PanelType.Focus) RefreshFocusWindow();
        if (current == PanelType.Stats) RefreshStats();
    }

    // =====================================================================
    //  Opening and closing windows
    // =====================================================================

    public bool OnTitleScreen => titleScreen != null && titleScreen.activeSelf;

    public void StartGame()
    {
        titleDismissed = true;
        titleScreen.SetActive(false);
        if (PlayerSeat.Current != null)
        {
            tutorialStartPos = PlayerSeat.Current.transform.position;
            tutorialStartYaw = PlayerSeat.Current.transform.eulerAngles.y;
        }
        if (GameManager.Instance.Data.tutorialDone)
            GameManager.Instance.Toast("Welcome back! Your desk is waiting.", Accent);
    }

    public void Open(PanelType type)
    {
        if (type == PanelType.Shop)
        {
            CloseAll();
            if (BuildMode.Instance != null) BuildMode.Instance.Enter();
            return;
        }
        CloseAll();
        if (!panels.ContainsKey(type)) return;
        current = type;
        dim.SetActive(true);
        panels[type].SetActive(true);

        switch (type)
        {
            case PanelType.Tasks: RebuildTasks(); taskInput.ActivateInputField(); break;
            case PanelType.Focus: RefreshFocusWindow(); break;
            case PanelType.Stats: RefreshStats(); break;
            case PanelType.Settings: RefreshSettings(); break;
            case PanelType.BreakRun: RefreshBreakWindow(); break;
            case PanelType.Math: if (problem == null || problemSolved) NewProblem(); mathInput.ActivateInputField(); break;
        }
    }

    public void Toggle(PanelType type)
    {
        if (current == type) CloseAll(); else Open(type);
    }

    public void CloseAll()
    {
        foreach (GameObject p in panels.Values) p.SetActive(false);
        current = PanelType.None;
        resetArmed = false;
        if (dim != null) dim.SetActive(false);
    }

    public void OpenStation(StationType station)
    {
        switch (station)
        {
            case StationType.Focus: Open(PanelType.Focus); break;
            case StationType.Tasks: Open(PanelType.Tasks); break;
            case StationType.BreakRun: Open(PanelType.BreakRun); break;
            case StationType.Shop: Open(PanelType.Shop); break;
            case StationType.Math: Open(PanelType.Math); break;
        }
    }

    bool Typing => (taskInput != null && taskInput.isFocused) || (mathInput != null && mathInput.isFocused);

    void HandleHotkeys()
    {
        if (titleScreen.activeSelf)
        {
            if (Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.Space)) StartGame();
            return;
        }

        if (BuildMode.Instance != null && BuildMode.Instance.Active)
        {
            if (!Typing && Input.GetKeyDown(KeyCode.B)) BuildMode.Instance.Exit();
            return;
        }
        if (sleeping) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (current != PanelType.None) CloseAll();
            else if (PlayerSeat.Current != null && PlayerSeat.Current.IsSeated) PlayerSeat.Current.StandUp();
            else Open(PanelType.Menu);
            return;
        }
        if (Typing) return;

        if (Input.GetKeyDown(KeyCode.F)) Toggle(PanelType.Focus);
        if (Input.GetKeyDown(KeyCode.T)) Toggle(PanelType.Tasks);
        if (Input.GetKeyDown(KeyCode.B) && BuildMode.Instance != null)
        {
            CloseAll();
            BuildMode.Instance.Enter();
        }
        if (Input.GetKeyDown(KeyCode.Tab)) Toggle(PanelType.Stats);
        if (Input.GetKeyDown(KeyCode.M)) Toggle(PanelType.Math);
        if (Input.GetKeyDown(KeyCode.O)) Toggle(PanelType.Settings);
        if (Input.GetKeyDown(KeyCode.H) && DeskMode.Instance != null) DeskMode.Instance.Enter();
    }

    void OnDataChanged()
    {
        if (current == PanelType.Tasks) RebuildTasks();
    }

    // =====================================================================
    //  HUD
    // =====================================================================

    void BuildHud()
    {
        RectTransform card = Panel(hud, "Profile", PanelSoft).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(450f, 124f));
        Image badge = MakeImage(card, "Level Badge", Accent, Circle);
        badge.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(88f, 88f));
        levelText = MakeText(badge.transform, "Level", "1", 42f, TextDark, TextAlignmentOptions.Center, FontStyles.Bold);
        levelText.rectTransform.Stretch();
        rankText = MakeText(card, "Rank", "Intern", 26f, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        rankText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(124f, -16f), new Vector2(310f, 36f));
        Image barBg = Panel(card, "XP Bar", Card, 3f);
        barBg.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(124f, -62f), new Vector2(300f, 18f));
        xpFill = Panel(barBg.transform, "Fill", Teal, 3f).rectTransform;
        xpFill.anchorMin = Vector2.zero;
        xpFill.anchorMax = new Vector2(0f, 1f);
        xpFill.offsetMin = xpFill.offsetMax = Vector2.zero;
        xpText = MakeText(card, "XP", "0 / 100 XP", 19f, TextMuted);
        xpText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(124f, -86f), new Vector2(300f, 26f));

        RectTransform coins = Panel(hud, "Coins", PanelSoft).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -166f), new Vector2(210f, 60f));
        Coin(coins, 36f).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(36f, 36f));
        coinsText = MakeText(coins, "Amount", "0", 32f, Gold, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        coinsText.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(64f, 0f), new Vector2(140f, 50f));

        RectTransform streak = Panel(hud, "Streak", PanelSoft).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(248f, -166f), new Vector2(230f, 60f));
        streakText = MakeText(streak, "Text", "", 21f, Teal, TextAlignmentOptions.Center, FontStyles.Bold);
        streakText.rectTransform.Stretch(8f, 8f, 0f, 0f);

        RectTransform quests = Panel(hud, "Daily Goals", PanelSoft).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -238f), new Vector2(450f, 132f));
        questText = MakeText(quests, "Text", "", 18f, TextMain, TextAlignmentOptions.TopLeft);
        questText.rectTransform.Stretch(18f, 14f, 12f, 10f);

        Image pill = Panel(hud, "Timer", PanelSoft);
        pill.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(340f, 100f));
        timerDot = MakeImage(pill.transform, "Dot", TextMuted, Circle);
        timerDot.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(18f, 18f));
        timerLabel = MakeText(pill.transform, "Label", "READY", 18f, TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
        timerLabel.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(10f, -10f), new Vector2(270f, 26f));
        timerText = MakeText(pill.transform, "Time", "25:00", 46f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        timerText.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(10f, 6f), new Vector2(270f, 60f));

        string[] labels = { "Menu", "Settings", "Stats", "Algebra", "Build", "Tasks", "Focus" };
        string[] keys = { "Esc", "O", "Tab", "M", "B", "T", "F" };
        PanelType[] opens = { PanelType.Menu, PanelType.Settings, PanelType.Stats, PanelType.Math, PanelType.Shop, PanelType.Tasks, PanelType.Focus };
        bool touch = TouchInput.Enabled;
        for (int i = 0; i < labels.Length; i++)
        {
            Image k = Panel(hud, labels[i], PanelSoft);
            if (touch)
                k.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f - (labels.Length - 1 - i) * 88f), new Vector2(150f, 80f));
            else
                k.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f - i * 104f, -28f), new Vector2(96f, 64f));
            TextMeshProUGUI l = MakeText(k.transform, "Label", labels[i], touch ? 22f : 19f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
            l.rectTransform.Stretch(2f, 2f, touch ? 4f : 6f, touch ? 4f : 24f);
            if (!touch)
            {
                TextMeshProUGUI key = MakeText(k.transform, "Key", keys[i], 16f, Accent, TextAlignmentOptions.Center, FontStyles.Bold);
                key.rectTransform.Stretch(2f, 2f, 38f, 4f);
            }
            // The tiles are buttons too (tapped on a phone)
            PanelType open = opens[i];
            k.gameObject.AddComponent<Button>().onClick.AddListener(() =>
            {
                if (PlayerSeat.Current != null && PlayerSeat.Current.IsSeated && open == PanelType.Shop) PlayerSeat.Current.StandUp();
                Toggle(open);
            });
        }
        if (touch) gameObject.AddComponent<TouchControls>();

        tutorialCard = Panel(hud, "Tutorial", PanelBg).rectTransform
            .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, Application.isMobilePlatform ? 250f : 118f), new Vector2(860f, 84f));   // above the phone banner
        Image tutAccent = Panel(tutorialCard, "Accent", Accent, 3f);
        tutAccent.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(8f, 56f));
        tutorialText = MakeText(tutorialCard, "Text", "", 21f, TextMain, TextAlignmentOptions.MidlineLeft);
        tutorialText.rectTransform.Stretch(34f, 130f, 6f, 6f);
        Button skip = MakeButton(tutorialCard, "Skip", "Skip", Card, TextMuted, () =>
        {
            GameManager.Instance.Data.tutorialDone = true;
            GameManager.Instance.Save();
        }, 18f);
        ((RectTransform)skip.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-14f, 0f), new Vector2(100f, 44f));

        crosshair = MakeImage(hud, "Crosshair", new Color(1f, 1f, 1f, 0.85f), Circle);
        crosshair.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8f, 8f));
        crosshair.raycastTarget = false;
        promptText = MakeText(hud, "Prompt", "", 26f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        promptText.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(900f, 80f));
        promptText.outlineWidth = 0.18f;
        promptText.outlineColor = new Color32(0, 0, 0, 200);

        seatHint = MakeText(hud, "Seat Hint", "Seated at your desk  -  E or Esc to stand up  -  F for the timer", 22f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        seatHint.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1100f, 40f));
        seatHint.outlineWidth = 0.18f;
        seatHint.outlineColor = new Color32(0, 0, 0, 200);

        TextMeshProUGUI hint = MakeText(hud, "Hint", "WASD move  ·  Shift run  ·  Mouse look  ·  E / Click use", 20f, new Color(1f, 1f, 1f, 0.7f));
        hint.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(30f, 18f), new Vector2(900f, 34f));
        hint.outlineWidth = 0.15f;
        hint.outlineColor = new Color32(0, 0, 0, 160);
        hint.gameObject.SetActive(!TouchInput.Enabled);
    }

    void RefreshHud()
    {
        GameManager gm = GameManager.Instance;
        FocusTimer timer = FocusTimer.Instance;
        if (gm == null) return;

        GameData d = gm.Data;
        levelText.text = d.level.ToString();
        rankText.text = gm.Rank;
        xpText.text = $"{d.xp} / {gm.XpToNextLevel} XP";
        xpFill.anchorMax = new Vector2(Mathf.Clamp01(d.xp / (float)gm.XpToNextLevel), 1f);
        coinsText.text = d.coins.ToString();
        int streak = gm.CurrentStreak;
        streakText.text = streak > 0 ? $"Streak {streak}d  ·  x{Progression.StreakMultiplier(streak):0.00}" : "No streak yet";

        bool hasPrompt = Time.unscaledTime - promptTime < 0.15f && !IsBlocking;
        promptText.text = hasPrompt ? prompt : "";
        crosshair.rectTransform.sizeDelta = Vector2.one * (hasPrompt ? 14f : 8f);
        crosshair.color = hasPrompt ? Accent : new Color(1f, 1f, 1f, 0.85f);
        crosshair.gameObject.SetActive(!IsBlocking);
        bool building = BuildMode.Instance != null && BuildMode.Instance.Active;
        hud.Find("Hint").gameObject.SetActive(!building && !TouchInput.Enabled);
        questText.transform.parent.gameObject.SetActive(!building);
        var sb = new System.Text.StringBuilder("<b>DAILY GOALS</b>\n");
        foreach (QuestState q in gm.TodayQuests)
        {
            QuestDef def = Quests.Get(q.id);
            if (def == null) continue;
            if (q.done) sb.Append($"<s><color=#{ColorUtility.ToHtmlStringRGB(TextMuted)}>{def.title}</color></s>  <color=#{ColorUtility.ToHtmlStringRGB(Success)}>done</color>\n");
            else sb.Append($"{def.title}  <color=#{ColorUtility.ToHtmlStringRGB(Gold)}>{q.progress}/{def.target}</color>\n");
        }
        questText.text = sb.ToString();
        seatHint.gameObject.SetActive(!IsBlocking && PlayerSeat.Current != null && PlayerSeat.Current.IsSeated);

        if (timer == null) return;
        if (timer.Mode == TimerMode.Idle)
        {
            timerLabel.text = "READY TO FOCUS";
            timerLabel.color = TextMuted;
            timerDot.color = TextMuted;
            timerText.text = FormatTime(d.focusMinutesPreset * 60f);
        }
        else
        {
            bool focus = timer.Mode == TimerMode.Focus;
            Color c = focus ? Accent : Teal;
            timerLabel.text = (focus ? "FOCUSING" : "ON BREAK") + (timer.IsRunning ? "" : "  ·  PAUSED");
            timerLabel.color = c;
            float pulse = timer.IsRunning ? 0.6f + 0.4f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 2.5f)) : 0.4f;
            timerDot.color = new Color(c.r, c.g, c.b, pulse);
            timerText.text = FormatTime(timer.Remaining);
        }
    }

    // =====================================================================
    //  First-time tutorial: a few small steps that show the whole loop
    // =====================================================================

    static readonly string[] TouchTutorialSteps =
    {
        "<b>Welcome!</b>  Drag on the right to look around, use the <b>stick</b> on the left to walk.",
        "Plan your day: tap <b>Tasks</b> and write one real task you will work on.",
        "Walk to your <b>desk</b>, look at it and tap <b>USE</b> to sit down.",
        "Choose your task, pick <b>5 min</b> and tap <b>Start Focus</b>. Then do your real work!",
        "Make it yours: tap <b>Build</b> and place or paint any piece of furniture.",
        "<b>You're all set!</b>  Focus to earn coins and XP, grow your plant, unlock certificates. +20 coins",
    };

    static string[] Steps => TouchInput.Enabled ? TouchTutorialSteps : TutorialSteps;

    static readonly string[] TutorialSteps =
    {
        "<b>Welcome!</b>  Look around with the <b>mouse</b> and walk with <b>WASD</b>.",
        "Plan your day: press <b>T</b> and write one real task you will work on.",
        "Walk to your <b>desk</b>, look at it and press <b>E</b> to sit down.",
        "Choose your task, pick <b>5 min</b> and press <b>Start Focus</b>. Then do your real work!",
        "Make it yours: press <b>B</b> for Build Mode and place or paint any piece of furniture.",
        "<b>You're all set!</b>  Focus to earn coins and XP, grow your plant, unlock certificates. +20 coins",
    };

    void RefreshTutorial()
    {
        GameManager gm = GameManager.Instance;
        GameData d = gm.Data;
        bool show = !d.tutorialDone && !titleScreen.activeSelf;
        tutorialCard.gameObject.SetActive(show && current == PanelType.None);
        if (!show) return;

        int step = Mathf.Clamp(d.tutorialStep, 0, TutorialSteps.Length - 1);
        bool complete = false;
        Transform player = PlayerSeat.Current != null ? PlayerSeat.Current.transform : null;
        switch (step)
        {
            case 0:
                complete = player != null && (Vector3.Distance(player.position, tutorialStartPos) > 1.2f ||
                                              Mathf.Abs(Mathf.DeltaAngle(player.eulerAngles.y, tutorialStartYaw)) > 50f);
                break;
            case 1: complete = d.tasks.Count > 0; break;
            case 2: complete = PlayerSeat.Current != null && PlayerSeat.Current.IsSeated; break;
            case 3: complete = FocusTimer.Instance != null && FocusTimer.Instance.Mode == TimerMode.Focus; break;
            case 4:
                if (tutorialItemsBase < 0) tutorialItemsBase = d.itemsPlaced + d.quests.FindAll(q => q.done).Count;
                complete = d.itemsPlaced + d.quests.FindAll(q => q.done).Count > tutorialItemsBase;
                break;
            case 5:
                tutorialDoneTimer += Time.unscaledDeltaTime;
                if (tutorialDoneTimer > 7f)
                {
                    d.tutorialDone = true;
                    gm.AddReward(20, 30, "Tutorial complete!");
                }
                break;
        }
        tutorialText.text = $"<color=#{ColorUtility.ToHtmlStringRGB(TextMuted)}>Step {step + 1}/{TutorialSteps.Length}</color>   {Steps[step]}";
        if (complete)
        {
            d.tutorialStep = step + 1;
            SoundFX.Coin();
            gm.Save();
        }
    }

    /// <summary>Called every frame by the player's interaction ray while it points at something usable.</summary>
    public void ShowPrompt(string text)
    {
        prompt = text;
        promptTime = Time.unscaledTime;
    }

    // =====================================================================
    //  Toasts
    // =====================================================================

    void ShowToast(string message, Color color)
    {
        if (toasts == null) return;
        while (toasts.childCount >= 4) DestroyImmediate(toasts.GetChild(0).gameObject);

        Image box = Panel(toasts, "Toast", PanelBg);
        HorizontalLayoutGroup h = box.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(18, 22, 12, 12);
        h.spacing = 12f;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;
        h.childAlignment = TextAnchor.MiddleLeft;

        Image stripe = MakeImage(box.transform, "Dot", color, Circle);
        Layout(stripe, 14f, 0f, 14f);
        TextMeshProUGUI t = MakeText(box.transform, "Text", message, 22f, TextMain, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        LayoutElement le = t.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = Mathf.Min(470f, t.GetPreferredValues(message).x + 4f);

        StartCoroutine(FadeToast(box.gameObject));
    }

    IEnumerator FadeToast(GameObject toast)
    {
        CanvasGroup g = toast.AddComponent<CanvasGroup>();
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.2f)
        {
            if (toast == null) yield break;
            g.alpha = t;
            yield return null;
        }
        for (float wait = 3.5f; wait > 0f; wait -= Time.unscaledDeltaTime) yield return null;
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 0.4f)
        {
            if (toast == null) yield break;
            g.alpha = t;
            yield return null;
        }
        if (toast != null) Destroy(toast);
    }

    // =====================================================================
    //  Window frame
    // =====================================================================

    RectTransform Window(PanelType type, string title, Vector2 size)
    {
        Image p = Panel(modals, type + " Window", PanelBg);
        p.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, size);
        Image accentBar = Panel(p.transform, "Accent", Accent, 3f);
        accentBar.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(40f, -40f), new Vector2(8f, 40f));
        TextMeshProUGUI t = MakeText(p.transform, "Title", title, 40f, TextMain, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        t.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(62f, -34f), new Vector2(size.x - 160f, 52f));
        Button close = MakeButton(p.transform, "Close", "X", Card, TextMain, CloseAll, 24f);
        ((RectTransform)close.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(54f, 54f));
        RectTransform body = MakeRect("Body", p.transform).Stretch(40f, 40f, 104f, 34f);
        Column(body.gameObject, 14f);
        p.gameObject.AddComponent<UIPop>();
        p.gameObject.SetActive(false);
        panels[type] = p.gameObject;
        return body;
    }

    // =====================================================================
    //  Focus window
    // =====================================================================

    void BuildFocusWindow()
    {
        RectTransform b = Window(PanelType.Focus, "Focus Session", new Vector2(860f, 840f));
        focusMode = MakeText(b, "Mode", "READY TO FOCUS", 24f, Teal, TextAlignmentOptions.Center, FontStyles.Bold);
        Layout(focusMode, 32f);
        focusTime = MakeText(b, "Time", "25:00", 120f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        focusTime.overflowMode = TextOverflowModes.Overflow;
        Layout(focusTime, 150f);

        Image barBg = Panel(b, "Progress", Card, 3f);
        Layout(barBg, 18f);
        focusBarFill = Panel(barBg.transform, "Fill", Accent, 3f).rectTransform;
        focusBarFill.anchorMin = Vector2.zero;
        focusBarFill.anchorMax = new Vector2(0f, 1f);
        focusBarFill.offsetMin = focusBarFill.offsetMax = Vector2.zero;

        RectTransform taskRow = Row(b, 54f, 12f, false);
        Image taskBox = Panel(taskRow, "Task", Card);
        Layout(taskBox, 54f, 1f);
        focusTaskLabel = MakeText(taskBox.transform, "Label", "", 18f, TextMain, TextAlignmentOptions.MidlineLeft);
        focusTaskLabel.rectTransform.Stretch(18f, 12f, 0f, 0f);
        Layout(MakeButton(taskRow, "Change", "Change task", CardLight, TextMain, CycleActiveTask, 20f), 54f, 0f, 170f);

        RectTransform presets = Row(b, 58f);
        foreach (int minutes in new[] { 5, 15, 25, 50 })
        {
            int m = minutes;
            Button btn = MakeButton(presets, m + " min", m + " min", Card, TextMain, () => SelectPreset(m), 26f);
            presetButtons.Add(new KeyValuePair<Image, int>(btn.GetComponent<Image>(), m));
        }

        RectTransform controls = Row(b, 76f);
        Button start = MakeButton(controls, "Start", "Start Focus", Accent, TextDark, StartFocusFromPanel, 30f);
        startLabel = start.GetComponentInChildren<TextMeshProUGUI>();
        Button pause = MakeButton(controls, "Pause", "Pause", CardLight, TextMain, TogglePause, 30f);
        pauseLabel = pause.GetComponentInChildren<TextMeshProUGUI>();
        MakeButton(controls, "Stop", "Stop", DangerDark, TextMain, () => FocusTimer.Instance.Stop(), 30f);

        RectTransform breaks = Row(b, 62f);
        MakeButton(breaks, "Break", "5-min Break", TealDark, TextMain,
            () => FocusTimer.Instance.StartBreak(GameManager.Instance.Data.breakMinutesPreset), 24f);
        if (!Application.isMobilePlatform)
            MakeButton(breaks, "Mini", "Mini window (H)", Card, TextMain, () => { CloseAll(); DeskMode.Instance?.Enter(); }, 24f);
        MakeButton(breaks, "Break Run", "Break Run", Card, TextMain, () => Open(PanelType.BreakRun), 24f);

        focusStats = MakeText(b, "Stats", "", 21f, TextMuted, TextAlignmentOptions.Center);
        Layout(focusStats, 110f);
        TextMeshProUGUI tip = MakeText(b, "Tip", "The timer uses the real clock: it keeps running in other apps and even if you close the game.",
            18f, TextMuted, TextAlignmentOptions.Center, FontStyles.Italic);
        Layout(tip, 28f);
    }

    void StartFocusFromPanel()
    {
        if (!FocusTimer.Instance.StartFocus(GameManager.Instance.Data.focusMinutesPreset)) return;
        CloseAll();
        if (GameManager.Instance.Data.settings.deskModeOnFocus && DeskMode.Instance != null && !DevAutoShot.Enabled)
            DeskMode.Instance.Enter();
    }

    /// <summary>Picks the next open task as the one the Pomodoro minutes are counted for.</summary>
    void CycleActiveTask()
    {
        GameManager gm = GameManager.Instance;
        List<TaskItem> open = gm.Data.tasks.FindAll(t => !t.done);
        if (open.Count == 0)
        {
            gm.Toast("Add a task first (T), then choose it here.", TextMuted);
            return;
        }
        int i = open.FindIndex(t => t.id == gm.Data.activeTaskId);
        gm.SetActiveTask(i + 1 < open.Count ? open[i + 1].id : "");
    }

    void SelectPreset(int minutes)
    {
        GameManager.Instance.Data.focusMinutesPreset = minutes;
        GameManager.Instance.Save();
    }

    void TogglePause()
    {
        FocusTimer t = FocusTimer.Instance;
        if (t.IsRunning) t.Pause(); else t.Resume();
    }

    void RefreshFocusWindow()
    {
        FocusTimer timer = FocusTimer.Instance;
        GameManager gm = GameManager.Instance;
        GameData d = gm.Data;
        if (timer == null) return;

        if (timer.Mode == TimerMode.Idle)
        {
            focusMode.text = "READY TO FOCUS";
            focusMode.color = TextMuted;
            focusTime.text = FormatTime(d.focusMinutesPreset * 60f);
            focusBarFill.anchorMax = new Vector2(0f, 1f);
        }
        else
        {
            bool focus = timer.Mode == TimerMode.Focus;
            focusMode.text = (focus ? "FOCUSING - DO YOUR REAL WORK" : "ON BREAK - REST YOUR EYES") + (timer.IsRunning ? "" : "  (PAUSED)");
            focusMode.color = focus ? Accent : Teal;
            focusTime.text = FormatTime(timer.Remaining);
            focusBarFill.anchorMax = new Vector2(Mathf.Clamp01(timer.Progress), 1f);
            focusBarFill.GetComponent<Image>().color = focus ? Accent : Teal;
        }
        startLabel.text = timer.Mode == TimerMode.Focus ? "Running..." : "Start Focus";
        pauseLabel.text = timer.IsRunning || timer.Mode == TimerMode.Idle ? "Pause" : "Resume";
        foreach (KeyValuePair<Image, int> p in presetButtons) p.Key.color = p.Value == d.focusMinutesPreset ? Selected : Card;
        TaskItem active = gm.ActiveTask;
        focusTaskLabel.text = active != null
            ? $"Working on:  <b>{active.title}</b>   <color=#{ColorUtility.ToHtmlStringRGB(TextMuted)}>({active.pomodoros} pomodoros, {active.focusMinutes} min)</color>"
            : $"<color=#{ColorUtility.ToHtmlStringRGB(TextMuted)}>No task selected - minutes still count, but tasks only pay for time spent on them</color>";

        int m = d.focusMinutesPreset;
        int streak = gm.CurrentStreak;
        float perMinute = Progression.FocusMinuteCoins(streak, d.today.minutes);
        int expected = Mathf.FloorToInt(perMinute * m) + Progression.SessionBonusCoins(m);
        focusStats.text =
            $"Today: <b>{d.today.minutes} min</b>, {d.today.sessions} sessions   ·   Total: <b>{FormatMinutes(d.totalFocusMinutes)}</b>\n" +
            $"Focus Plant: stage {FocusPlant.StageFor(d.totalFocusMinutes)}/5   ·   Break tokens: {d.breakRunTokens}/{Progression.MaxBreakRunTokens}\n" +
            $"<color=#{ColorUtility.ToHtmlStringRGB(Gold)}>A {m}-min session pays about {expected} coins  ({perMinute:0.0}/min + {Progression.SessionBonusCoins(m)} bonus)</color>";
    }

    // =====================================================================
    //  Tasks window
    // =====================================================================

    void BuildTasksWindow()
    {
        RectTransform b = Window(PanelType.Tasks, "Today's Tasks", new Vector2(820f, 780f));
        RectTransform row = Row(b, 66f, 14f, false);
        taskInput = MakeInput(row, "What will you work on?  (press Enter to add)");
        Layout(taskInput, 66f, 1f);
        taskInput.onSubmit.AddListener(_ => AddTaskFromInput());
        Button add = MakeButton(row, "Add", "Add", Accent, TextDark, AddTaskFromInput, 28f);
        Layout(add, 66f, 0f, 140f);
        taskSummary = MakeText(b, "Summary", "", 17f, TextMuted);
        taskSummary.overflowMode = TextOverflowModes.Overflow;
        Layout(taskSummary, 56f);
        RectTransform holder = MakeRect("List", b);
        LayoutElement le = Layout(holder, 420f);
        le.flexibleHeight = 1f;
        taskList = ScrollArea(holder, false, Vector2.zero, 1);
    }

    void AddTaskFromInput()
    {
        if (taskInput == null) return;
        if (!string.IsNullOrWhiteSpace(taskInput.text))
        {
            GameManager.Instance.AddTask(taskInput.text);
            taskInput.text = "";
        }
        taskInput.ActivateInputField();
    }

    void RebuildTasks()
    {
        ClearChildren(taskList);
        GameData d = GameManager.Instance.Data;
        int open = d.tasks.FindAll(t => !t.done).Count;
        taskSummary.text = $"{open} open   ·   {d.tasksCompleted} done in total   ·   press <b>Focus</b> on a task, then work on it with the timer\n" +
                           $"<color=#{ColorUtility.ToHtmlStringRGB(Gold)}>Reward when done = 5 + 0.3 x focused minutes coins, 20 + minutes XP.  No focus time = no reward.</color>";

        if (d.tasks.Count == 0)
        {
            TextMeshProUGUI empty = MakeText(taskList, "Empty", "No tasks yet.\nPlan what you will focus on today, then go do it!", 24f, TextMuted, TextAlignmentOptions.Center);
            Layout(empty, 120f);
            return;
        }

        var ordered = new List<TaskItem>(d.tasks.FindAll(t => !t.done));
        ordered.AddRange(d.tasks.FindAll(t => t.done));
        foreach (TaskItem task in ordered)
        {
            string id = task.id;
            Image rowBg = Panel(taskList, "Task", task.done ? PanelSoft : Card);
            Layout(rowBg, 64f);
            Image check = MakeImage(rowBg.transform, "Check", task.done ? Success : CardLight, Circle);
            check.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(16f, 0f), new Vector2(38f, 38f));
            if (task.done)
            {
                MakeImage(check.transform, "Dot", Color.white, Circle).rectTransform.Stretch(12f, 12f, 12f, 12f);
            }
            else
            {
                Image hole = MakeImage(check.transform, "Hole", Card, Circle);
                hole.rectTransform.Stretch(4f, 4f, 4f, 4f);
                hole.raycastTarget = false;
                check.gameObject.AddComponent<Button>().onClick.AddListener(() => GameManager.Instance.CompleteTask(id));
            }
            bool isActive = d.activeTaskId == id && !task.done;
            string info = $"   <size=70%><color=#{ColorUtility.ToHtmlStringRGB(isActive ? Accent : TextMuted)}>{task.pomodoros} pomodoros · {task.focusMinutes} min{(isActive ? " · ACTIVE" : "")}</color></size>";
            TextMeshProUGUI title = MakeText(rowBg.transform, "Title", (task.done ? $"<s>{task.title}</s>" : task.title) + info,
                24f, task.done ? TextMuted : TextMain, TextAlignmentOptions.MidlineLeft);
            title.rectTransform.Stretch(70f, task.done ? 80f : 210f, 0f, 0f);
            if (!task.done)
            {
                Button focusBtn = MakeButton(rowBg.transform, "Focus", isActive ? "Active" : "Focus", isActive ? Accent : CardLight, isActive ? TextDark : TextMain, () =>
                {
                    GameManager.Instance.SetActiveTask(id);
                    Open(PanelType.Focus);
                }, 20f);
                ((RectTransform)focusBtn.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-70f, 0f), new Vector2(124f, 46f));
            }
            title.textWrappingMode = TextWrappingModes.NoWrap;
            Button del = MakeButton(rowBg.transform, "Delete", "X", DangerDark, Danger, () => GameManager.Instance.DeleteTask(id), 22f);
            ((RectTransform)del.transform).Place(new Vector2(1f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-12f, 0f), new Vector2(46f, 46f));
        }
    }

    // =====================================================================
    //  Break Run window
    // =====================================================================

    void BuildBreakRunWindow()
    {
        RectTransform b = Window(PanelType.BreakRun, "Break Run", new Vector2(760f, 560f));
        breakInfo = MakeText(b, "Text", "", 23f, TextMain);
        Layout(breakInfo, 300f);
        RectTransform row = Row(b, 74f);
        MakeButton(row, "Start", "Start Break Run", Accent, TextDark, () => SceneManager.LoadScene("BreakRun"), 28f);
        MakeButton(row, "Cancel", "Not now", Card, TextMain, CloseAll, 28f);
    }

    void RefreshBreakWindow()
    {
        GameData d = GameManager.Instance.Data;
        string gold = ColorUtility.ToHtmlStringRGB(Gold);
        string muted = ColorUtility.ToHtmlStringRGB(TextMuted);
        breakInfo.text =
            "Endless run through the park on three lanes. Jump over low things, roll under hanging fans and flying phones, change lane around tall walls. " +
            "Solve the Focus Gate equations by running through the right answer to raise your multiplier.\n\n" +
            $"<color=#{gold}>Break tokens: {d.breakRunTokens}/{Progression.MaxBreakRunTokens}</color>  (one for every finished focus session: a free shield + real coins)\n" +
            $"<color=#{gold}>With a token: coins = min(80, 5 + run coins / 4),  x2 during a Pomodoro break.   Best score: {d.bestRunScore:N0}</color>\n" +
            $"<color=#{muted}>Without a token it is a practice run (XP only). One hit ends the run.</color>";
    }

    // =====================================================================
    //  Stats window
    // =====================================================================

    void BuildStatsWindow()
    {
        RectTransform b = Window(PanelType.Stats, "Your Stats", new Vector2(1180f, 860f));
        statsCards = Row(b, 120f, 14f);
        Layout(MakeText(b, "Chart Title", "Focus minutes - last 7 days", 22f, TextMuted, TextAlignmentOptions.Left, FontStyles.Bold), 30f);
        Image chartBg = Panel(b, "Chart", Card);
        Layout(chartBg, 230f);
        statsChart = MakeRect("Bars", chartBg.transform).Stretch(24f, 24f, 20f, 44f);
        Layout(MakeText(b, "Formula Title", "How rewards are calculated", 22f, TextMuted, TextAlignmentOptions.Left, FontStyles.Bold), 30f);
        statsFormulas = MakeText(b, "Formulas", Progression.Describe(), 19f, TextMain);
        Layout(statsFormulas, 230f);
    }

    void RefreshStats()
    {
        GameManager gm = GameManager.Instance;
        GameData d = gm.Data;
        ClearChildren(statsCards);
        StatCard("Level", $"{d.level}", $"{gm.Rank}\n{d.xp}/{gm.XpToNextLevel} XP");
        StatCard("Streak", $"{gm.CurrentStreak} days", $"multiplier x{Progression.StreakMultiplier(gm.CurrentStreak):0.00}");
        StatCard("Today", $"{d.today.minutes} min", $"{d.today.sessions} sessions\nfatigue limit {Progression.DailyFatigueMinutes} min");
        StatCard("All time", FormatMinutes(d.totalFocusMinutes), $"{d.sessionsCompleted} sessions, {d.tasksCompleted} tasks\n{d.problemsSolved} algebra problems");

        ClearChildren(statsChart);
        var days = new List<DayStat>();
        for (int i = 6; i >= 0; i--)
        {
            string key = DateTime.Now.AddDays(-i).ToString("yyyy-MM-dd");
            DayStat s = key == d.today.day ? d.today : d.history.Find(h => h.day == key);
            days.Add(s ?? new DayStat { day = key });
        }
        int max = 30;
        foreach (DayStat s in days) max = Mathf.Max(max, s.minutes);
        for (int i = 0; i < days.Count; i++)
        {
            float x = (i + 0.5f) / days.Count;
            float h = days[i].minutes / (float)max;
            Image bar = Panel(statsChart, "Bar", i == days.Count - 1 ? Accent : Teal, 3f);
            bar.rectTransform.anchorMin = new Vector2(x - 0.045f, 0f);
            bar.rectTransform.anchorMax = new Vector2(x + 0.045f, Mathf.Max(0.02f, h));
            bar.rectTransform.offsetMin = bar.rectTransform.offsetMax = Vector2.zero;
            TextMeshProUGUI v = MakeText(statsChart, "Value", days[i].minutes.ToString(), 18f, TextMain, TextAlignmentOptions.Bottom, FontStyles.Bold);
            v.rectTransform.anchorMin = new Vector2(x - 0.07f, Mathf.Max(0.02f, h));
            v.rectTransform.anchorMax = new Vector2(x + 0.07f, Mathf.Max(0.02f, h));
            v.rectTransform.sizeDelta = new Vector2(0f, 26f);
            v.rectTransform.pivot = new Vector2(0.5f, 0f);
            TextMeshProUGUI l = MakeText(statsChart, "Day", DateTime.Parse(days[i].day).ToString("ddd"), 17f, TextMuted, TextAlignmentOptions.Top);
            l.rectTransform.anchorMin = new Vector2(x - 0.07f, 0f);
            l.rectTransform.anchorMax = new Vector2(x + 0.07f, 0f);
            l.rectTransform.pivot = new Vector2(0.5f, 1f);
            l.rectTransform.sizeDelta = new Vector2(0f, 30f);
            l.rectTransform.anchoredPosition = new Vector2(0f, -6f);
        }
    }

    void StatCard(string title, string value, string detail)
    {
        Image c = Panel(statsCards, title, Card);
        TextMeshProUGUI t = MakeText(c.transform, "Title", title.ToUpper(), 16f, TextMuted, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        t.rectTransform.Stretch(16f, 12f, 10f, 80f);
        TextMeshProUGUI v = MakeText(c.transform, "Value", value, 32f, TextMain, TextAlignmentOptions.TopLeft, FontStyles.Bold);
        v.rectTransform.Stretch(16f, 12f, 30f, 44f);
        TextMeshProUGUI dt = MakeText(c.transform, "Detail", detail, 15f, TextMuted, TextAlignmentOptions.TopLeft);
        dt.rectTransform.Stretch(16f, 12f, 72f, 4f);
    }

    // =====================================================================
    //  Settings window
    // =====================================================================

    void BuildSettingsWindow()
    {
        RectTransform b = Window(PanelType.Settings, "Settings", new Vector2(860f, 880f));
        SettingsData s = GameManager.Instance.Data.settings;

        fovLabel = SettingRow(b, "Field of view", MakeSlider(null, 60f, 100f, s.fov, v => { s.fov = Mathf.Round(v); RefreshSettings(); GameManager.Instance.NotifySettingsChanged(); }));
        sensLabel = SettingRow(b, "Mouse sensitivity", MakeSlider(null, 0.5f, 6f, s.mouseSensitivity, v => { s.mouseSensitivity = v; RefreshSettings(); GameManager.Instance.NotifySettingsChanged(); }));
        volLabel = SettingRow(b, "Volume", MakeSlider(null, 0f, 1f, s.volume, v => { s.volume = v; RefreshSettings(); GameManager.Instance.NotifySettingsChanged(); }));

        RectTransform bobRow = Row(b, 60f, 14f, false);
        Layout(MakeText(bobRow, "Label", "Head bob while walking", 24f, TextMain, TextAlignmentOptions.MidlineLeft), 60f, 1f);
        Button bob = MakeButton(bobRow, "Toggle", "", Card, TextMain, () => { s.headBob = !s.headBob; RefreshSettings(); GameManager.Instance.NotifySettingsChanged(); }, 22f);
        Layout(bob, 60f, 0f, 160f);
        bobLabel = bob.GetComponentInChildren<TextMeshProUGUI>();

        RectTransform deskRow = Row(b, 60f, 14f, false);
        Layout(MakeText(deskRow, "Label", "Mini window when a focus session starts", 24f, TextMain, TextAlignmentOptions.MidlineLeft), 60f, 1f);
        Button desk = MakeButton(deskRow, "Toggle", "", Card, TextMain, () => { s.deskModeOnFocus = !s.deskModeOnFocus; RefreshSettings(); GameManager.Instance.NotifySettingsChanged(); }, 22f);
        Layout(desk, 60f, 0f, 160f);
        deskModeLabel = desk.GetComponentInChildren<TextMeshProUGUI>();

        Layout(MakeText(b, "Style Title", "Interface style", 22f, TextMuted, TextAlignmentOptions.Left, FontStyles.Bold), 34f);
        RectTransform styles = Row(b, 70f);
        foreach (UIStyle style in UIStyle.All)
        {
            UIStyle st = style;
            Button sb = MakeButton(styles, st.name, st.name, st.card, st.text, () =>
            {
                s.uiStyle = st.id;
                UIStyle.Current = st;
                GameManager.Instance.NotifySettingsChanged();
                RebuildUI(PanelType.Settings);
            }, 24f);
            Image sw = MakeImage(sb.transform, "Accent", st.accent, Circle);
            sw.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(14f, 0f), new Vector2(18f, 18f));
            if (st == UIStyle.Current) sb.GetComponent<Image>().color = st.selected;
        }

        Layout(MakeRect("Spacer", b), 20f);
        Button reset = MakeButton(b, "Reset", "Reset all progress", DangerDark, TextMain, () =>
        {
            if (!resetArmed)
            {
                resetArmed = true;
                RefreshSettings();
                return;
            }
            ResetProgress();
        }, 22f);
        Layout(reset, 60f);
        resetLabel = reset.GetComponentInChildren<TextMeshProUGUI>();
    }

    TextMeshProUGUI SettingRow(RectTransform parent, string title, Slider slider)
    {
        RectTransform row = Row(parent, 64f, 20f, false);
        TextMeshProUGUI label = MakeText(row, "Label", title, 24f, TextMain, TextAlignmentOptions.MidlineLeft);
        Layout(label, 64f, 0f, 330f);
        slider.transform.SetParent(row, false);
        Layout(slider, 64f, 1f);
        return label;
    }

    void RefreshSettings()
    {
        SettingsData s = GameManager.Instance.Data.settings;
        fovLabel.text = $"Field of view   <b>{s.fov:0}°</b>";
        sensLabel.text = $"Mouse sensitivity   <b>{s.mouseSensitivity:0.0}</b>";
        volLabel.text = $"Volume   <b>{s.volume * 100f:0}%</b>";
        bobLabel.text = s.headBob ? "On" : "Off";
        deskModeLabel.text = s.deskModeOnFocus ? "On" : "Off";
        resetLabel.text = resetArmed ? "Click again to erase everything" : "Reset all progress";
    }

    void ResetProgress()
    {
        GameManager gm = GameManager.Instance;
        SettingsData keep = gm.Data.settings;
        FocusTimer.Instance.Stop();
        JsonUtility.FromJsonOverwrite(JsonUtility.ToJson(new GameData()), gm.Data);
        gm.Data.settings = keep;
        gm.Data.Normalize();
        gm.EnsureToday();
        gm.Save();
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // =====================================================================
    //  Algebra window
    // =====================================================================

    void BuildMathWindow()
    {
        RectTransform b = Window(PanelType.Math, "Algebra Board", new Vector2(980f, 860f));
        RectTransform diff = Row(b, 56f);
        string[] names = { "Easy  (linear)", "Medium  (systems)", "Hard  (quadratic)" };
        for (int i = 0; i < 3; i++)
        {
            int d = i + 1;
            Button db = MakeButton(diff, names[i], names[i], Card, TextMain, () => { mathDifficulty = d; NewProblem(); }, 22f);
            mathDiffButtons.Add(new KeyValuePair<Image, int>(db.GetComponent<Image>(), d));
        }
        Image board = Panel(b, "Board", new Color(0.12f, 0.2f, 0.17f, 1f));
        Layout(board, 170f);
        mathQuestion = MakeText(board.transform, "Question", "", 50f, new Color(0.95f, 0.97f, 0.92f), TextAlignmentOptions.Center, FontStyles.Bold);
        mathQuestion.rectTransform.Stretch(20f, 20f, 10f, 10f);
        mathQuestion.overflowMode = TextOverflowModes.Overflow;
        mathFormat = MakeText(b, "Format", "", 20f, TextMuted, TextAlignmentOptions.Center);
        Layout(mathFormat, 28f);

        RectTransform row = Row(b, 66f, 14f, false);
        mathInput = MakeInput(row, "Your answer, e.g.  x = 4   or   3, -2");
        Layout(mathInput, 66f, 1f);
        mathInput.onSubmit.AddListener(_ => CheckAnswer());
        Layout(MakeButton(row, "Check", "Check", Accent, TextDark, CheckAnswer, 26f), 66f, 0f, 150f);
        Layout(MakeButton(row, "Solution", "Solution", Card, TextMain, RevealSolution, 22f), 66f, 0f, 150f);
        Layout(MakeButton(row, "Next", "Next", CardLight, TextMain, NewProblem, 22f), 66f, 0f, 120f);

        mathFeedback = MakeText(b, "Feedback", "", 26f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        Layout(mathFeedback, 38f);
        mathSteps = MakeText(b, "Steps", "", 21f, TextMain);
        Layout(mathSteps, 220f);
        mathInfo = MakeText(b, "Info", "", 18f, TextMuted, TextAlignmentOptions.Center);
        Layout(mathInfo, 30f);
    }

    void NewProblem()
    {
        problem = AlgebraGenerator.Create(mathDifficulty, rng);
        problemSolved = false;
        problemRevealed = false;
        mathQuestion.text = problem.Question;
        mathFormat.text = $"Answer format:  {problem.AnswerFormat}";
        mathFeedback.text = "";
        mathSteps.text = "";
        mathInput.text = "";
        foreach (KeyValuePair<Image, int> p in mathDiffButtons) p.Key.color = p.Value == mathDifficulty ? Selected : Card;
        RefreshMathInfo();
        mathInput.ActivateInputField();
    }

    void CheckAnswer()
    {
        if (problem == null) return;
        if (problemSolved)
        {
            NewProblem();
            return;
        }
        if (problem.Check(mathInput.text))
        {
            problemSolved = true;
            if (problemRevealed)
            {
                mathCombo = 0;
                mathFeedback.text = "Correct - but no reward after viewing the solution.";
                mathFeedback.color = TextMuted;
            }
            else
            {
                mathCombo++;
                int coins = GameManager.Instance.RewardProblem(problem.Difficulty, mathCombo);
                mathFeedback.text = coins > 0 ? $"Correct!  +{coins} coins  +{Progression.ProblemXp(problem.Difficulty)} XP   (combo {mathCombo})" : "Correct!  (daily coin limit reached)";
                mathFeedback.color = Success;
                SoundFX.Coin();
            }
            mathSteps.text = "<b>Solution</b>\n" + string.Join("\n", problem.Steps);
            mathInput.text = "";
        }
        else
        {
            mathCombo = 0;
            mathFeedback.text = "Not quite. Try again, or open the solution.";
            mathFeedback.color = Danger;
            SoundFX.Error();
        }
        RefreshMathInfo();
        mathInput.ActivateInputField();
    }

    /// <summary>Lie down in bed: the screen fades to black for a moment (and the lamps go off at night).</summary>
    public void Sleep()
    {
        if (sleeping) return;
        StartCoroutine(SleepRoutine());
    }

    IEnumerator SleepRoutine()
    {
        sleeping = true;
        CloseAll();
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 1.2f)
        {
            sleepOverlay.color = new Color(0f, 0f, 0.02f, t);
            yield return null;
        }
        sleepOverlay.color = new Color(0f, 0f, 0.02f, 1f);
        bool night = RoomManager.Instance != null && RoomManager.Instance.CurrentLightPhase() == 2;
        if (night) foreach (LightItem l in LightItem.All) l.SetOn(false);
        GameManager.Instance.Toast(night ? "Good night! Lights off. Real sleep is part of good focus." : "A short rest. Your eyes thank you.", Teal);
        for (float wait = 2.5f; wait > 0f; wait -= Time.unscaledDeltaTime) yield return null;
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime / 1.5f)
        {
            sleepOverlay.color = new Color(0f, 0f, 0.02f, t);
            yield return null;
        }
        sleepOverlay.color = new Color(0f, 0f, 0.02f, 0f);
        sleeping = false;
    }

    public AlgebraProblem CurrentProblem => problem;

    /// <summary>Types an answer and presses Check (used by the automatic screenshot test).</summary>
    public void SubmitMath(string answer)
    {
        mathInput.text = answer;
        CheckAnswer();
    }

    void RevealSolution()
    {
        if (problem == null) return;
        problemRevealed = true;
        mathSteps.text = "<b>Solution</b>\n" + string.Join("\n", problem.Steps) + $"\n<b>Answer:  {problem.AnswerText}</b>";
    }

    void RefreshMathInfo()
    {
        GameData d = GameManager.Instance.Data;
        mathInfo.text = $"Combo {mathCombo}   ·   rewarded today {d.today.rewardedProblems}/{Progression.MaxRewardedProblemsPerDay}   ·   " +
                        $"next correct answer: {Progression.ProblemCoins(mathDifficulty, mathCombo + 1)} coins";
    }

    // =====================================================================
    //  Menu, Help, Title
    // =====================================================================

    void BuildMenuWindow()
    {
        RectTransform b = Window(PanelType.Menu, "Menu", new Vector2(540f, 640f));
        Layout(MakeButton(b, "Resume", "Resume", Accent, TextDark, CloseAll, 28f), 70f);
        Layout(MakeButton(b, "Stats", "Stats", Card, TextMain, () => Open(PanelType.Stats), 28f), 70f);
        Layout(MakeButton(b, "Settings", "Settings", Card, TextMain, () => Open(PanelType.Settings), 28f), 70f);
        Layout(MakeButton(b, "Help", "How to Play", Card, TextMain, () => Open(PanelType.Help), 28f), 70f);
        Layout(MakeButton(b, "Quit", "Quit Game", DangerDark, TextMain, QuitGame, 28f), 70f);
        Layout(MakeText(b, "Note", "Your progress saves automatically.", 20f, TextMuted, TextAlignmentOptions.Center, FontStyles.Italic), 40f);
    }

    void BuildHelpWindow()
    {
        RectTransform b = Window(PanelType.Help, "How to Play", new Vector2(900f, 820f));
        string a = ColorUtility.ToHtmlStringRGB(Accent);
        TextMeshProUGUI text = MakeText(b, "Text",
            $"<color=#{a}><b>1. Plan</b></color>  Open the task board (T) and write what you will work on today.\n\n" +
            $"<color=#{a}><b>2. Focus</b></color>  Walk to your desk and press E to sit down. Start a 15/25/50-minute session and do your <b>real</b> work. The timer uses the real clock.\n\n" +
            $"<color=#{a}><b>3. Earn</b></color>  Focus minutes, finished sessions and tasks give coins and XP. Keep a daily streak for up to x1.5 rewards (Tab shows all formulas).\n\n" +
            $"<color=#{a}><b>4. Train your brain</b></color>  The chalkboard (M) has algebra problems with full step-by-step solutions.\n\n" +
            $"<color=#{a}><b>5. Design</b></color>  Press B for Build Mode: resize the room, move the window and door, paint walls, place and paint furniture, hang your own photos and certificates. F12 saves a photo of your room.\n\n" +
            $"<color=#{a}><b>6. Rest</b></color>  Take a break, or go through the door for a Break Run.",
            22f, TextMain);
        Layout(text, 600f);
    }

    void QuitGame()
    {
        GameManager.Instance.Save();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    void BuildTitleScreen()
    {
        Image bg = MakeImage(root, "Title Screen", new Color(0.03f, 0.03f, 0.06f, 0.72f));
        bg.rectTransform.Stretch();
        titleScreen = bg.gameObject;

        string a = ColorUtility.ToHtmlStringRGB(Accent);
        TextMeshProUGUI logo = MakeText(bg.transform, "Logo", $"FOCUS <color=#{a}>CRAFT</color>", 150f, Color.white, TextAlignmentOptions.Center, FontStyles.Bold);
        logo.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 250f), new Vector2(1400f, 180f));
        logo.characterSpacing = 6f;
        TextMeshProUGUI sub = MakeText(bg.transform, "Subtitle", "Virtual Workspace & Productivity Simulator", 36f, new Color(1f, 1f, 1f, 0.75f), TextAlignmentOptions.Center);
        sub.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 150f), new Vector2(1200f, 50f));

        string[] titles = { "Focus for real", "Design your room", "Grow & collect" };
        string[] lines = { "Pomodoro timer on the real clock; a mini window keeps it with you while you work", "Build Mode: room size, walls, colors and 30+ real furniture pieces - all free", "Daily goals, streaks, a growing plant and certificates for your wall"};
        Color[] colors = { Accent, Gold, Teal };
        for (int i = 0; i < 3; i++)
        {
            Image card = Panel(bg.transform, "Feature", PanelSoft);
            card.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2((i - 1) * 410f, 10f), new Vector2(390f, 140f));
            MakeImage(card.transform, "Dot", colors[i], Circle).rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -28f), new Vector2(20f, 20f));
            TextMeshProUGUI t = MakeText(card.transform, "Title", titles[i], 25f, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
            t.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(56f, -18f), new Vector2(320f, 40f));
            TextMeshProUGUI l = MakeText(card.transform, "Line", lines[i], 19f, TextMuted);
            l.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -62f), new Vector2(346f, 70f));
        }

        Button start = MakeButton(bg.transform, "Start", "Start", Accent, TextDark, StartGame, 40f);
        ((RectTransform)start.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -170f), new Vector2(380f, 92f));
        Button settings = MakeButton(bg.transform, "Settings", "Settings", Card, TextMain, () => Open(PanelType.Settings), 26f);
        ((RectTransform)settings.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(1f, 0.5f), new Vector2(-8f, -275f), new Vector2(200f, 60f));
        Button quit = MakeButton(bg.transform, "Quit", "Quit", Card, TextMain, QuitGame, 26f);
        ((RectTransform)quit.transform).Place(new Vector2(0.5f, 0.5f), new Vector2(0f, 0.5f), new Vector2(8f, -275f), new Vector2(200f, 60f));

        TextMeshProUGUI footer = MakeText(bg.transform, "Footer", "v0.2  ·  Press Enter to start  ·  3D assets: Poly Haven (CC0)", 20f, new Color(1f, 1f, 1f, 0.45f), TextAlignmentOptions.Center);
        footer.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 70f), new Vector2(1000f, 30f));
        titleScreen.transform.SetSiblingIndex(modals.GetSiblingIndex());
    }

    // =====================================================================
    //  Formatting
    // =====================================================================

    public static string FormatTime(float seconds)
    {
        int s = Mathf.Max(0, Mathf.CeilToInt(seconds));
        return $"{s / 60:00}:{s % 60:00}";
    }

    static string FormatMinutes(float minutes)
    {
        int m = Mathf.FloorToInt(minutes);
        return m >= 60 ? $"{m / 60}h {m % 60}m" : $"{m}m";
    }
}
