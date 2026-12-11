using System;
using System.IO;
using UnityEngine;

/// <summary>
/// Keeps the player's progress (coins, XP, level, streak, tasks, purchases, settings) and saves it to disk.
/// All reward amounts come from <see cref="Progression"/>. Created automatically before the first scene loads.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public GameData Data { get; private set; }

    public event Action<string, Color> ToastRequested;
    public event Action Changed;
    public event Action SettingsChanged;

    int minutesSinceToast;
    int coinsSinceToast;
    int xpSinceToast;

    string SavePath => Path.Combine(Application.persistentDataPath,
        DevAutoShot.Enabled ? "focuscraft_autoshot.json" : "focuscraft_save.json");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
    static void Bootstrap()
    {
        if (Instance != null) return;
        new GameObject("GameManager").AddComponent<GameManager>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);

        // The focus timer must keep counting while the player works in other apps
        Application.runInBackground = true;

        Load();
        EnsureToday();
        AudioListener.volume = Data.settings.volume;
        if (GetComponent<FocusTimer>() == null) gameObject.AddComponent<FocusTimer>();
        if (GetComponent<AdsManager>() == null) gameObject.AddComponent<AdsManager>();
        if (Application.isMobilePlatform) ApplyMobileQuality();
        DevAutoShot.TryStart(gameObject);
    }

    /// <summary>Phones: half-size textures, lighter shadows and anti-aliasing, 60 fps cap (saves battery and memory).</summary>
    static void ApplyMobileQuality()
    {
        QualitySettings.globalTextureMipmapLimit = 1;
        Application.targetFrameRate = 60;
        if (UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline is UnityEngine.Rendering.Universal.UniversalRenderPipelineAsset urp)
        {
            urp.renderScale = 0.85f;
            urp.shadowDistance = 14f;
            urp.msaaSampleCount = 2;
        }
    }

    // =====================================================================
    //  Calendar: daily stats and streak
    // =====================================================================

    static string DayKey(DateTime d) => d.ToString("yyyy-MM-dd");

    public void EnsureToday()
    {
        string key = DayKey(DateTime.Now);
        if (Data.today.day == key) return;
        if (!string.IsNullOrEmpty(Data.today.day)) Data.history.Add(Data.today);
        while (Data.history.Count > 30) Data.history.RemoveAt(0);
        Data.today = new DayStat { day = key };
    }

    void EnsureQuests()
    {
        string key = DayKey(DateTime.Now);
        if (Data.questDay == key && Data.quests.Count > 0) return;
        Data.questDay = key;
        Data.quests = Quests.ForDay(key);
    }

    /// <summary>Advances today's quests that listen to this event and pays the ones that are finished.</summary>
    public void QuestEvent(string eventName, int amount = 1)
    {
        EnsureQuests();
        foreach (QuestState q in Data.quests)
        {
            QuestDef def = Quests.Get(q.id);
            if (def == null || q.done || def.eventName != eventName) continue;
            q.progress = Math.Min(def.target, q.progress + amount);
            if (q.progress >= def.target)
            {
                q.done = true;
                AddReward(def.coins, def.xp, "Daily goal: " + def.title);
            }
        }
        Changed?.Invoke();
    }

    public System.Collections.Generic.List<QuestState> TodayQuests
    {
        get
        {
            EnsureQuests();
            return Data.quests;
        }
    }

    /// <summary>Streak shown to the player: it is lost if a whole day passed without a finished session.</summary>
    public int CurrentStreak
    {
        get
        {
            string today = DayKey(DateTime.Now), yesterday = DayKey(DateTime.Now.AddDays(-1));
            return Data.lastStreakDay == today || Data.lastStreakDay == yesterday ? Data.streak : 0;
        }
    }

    void AdvanceStreak()
    {
        string today = DayKey(DateTime.Now), yesterday = DayKey(DateTime.Now.AddDays(-1));
        if (Data.lastStreakDay == today) return;
        Data.streak = Data.lastStreakDay == yesterday ? Data.streak + 1 : 1;
        Data.lastStreakDay = today;
        if (Data.streak > 1) Toast($"{Data.streak}-day streak!  Rewards x{Progression.StreakMultiplier(Data.streak):0.00}", UIFactory.Teal);
    }

    // =====================================================================
    //  Levels and rewards
    // =====================================================================

    public int XpToNextLevel => Progression.XpToNext(Data.level);

    public string Rank
    {
        get
        {
            int l = Data.level;
            if (l >= 15) return "Productivity Legend";
            if (l >= 10) return "Flow Master";
            if (l >= 6) return "Deep Worker";
            if (l >= 3) return "Focused Apprentice";
            return "Intern";
        }
    }

    public void AddReward(int coins, int xp, string reason)
    {
        Data.coins += coins;
        Data.xp += xp;
        if (!string.IsNullOrEmpty(reason)) Toast($"+{coins} coins   +{xp} XP   {reason}", UIFactory.Gold);

        bool leveledUp = false;
        while (Data.xp >= XpToNextLevel)
        {
            Data.xp -= XpToNextLevel;
            Data.level++;
            leveledUp = true;
            Toast($"LEVEL UP!  Level {Data.level} - {Rank}", UIFactory.Teal);
        }
        if (leveledUp) SoundFX.LevelUp();
        else if (!string.IsNullOrEmpty(reason)) SoundFX.Coin();

        CheckAchievements();
        Save();
        Changed?.Invoke();
    }

    /// <summary>Unlocks every achievement whose condition is now met (each one gives a wall certificate).</summary>
    public void CheckAchievements()
    {
        foreach (AchievementDef a in Achievements.NewlyMet(Data))
        {
            Data.achievements.Add(new AchievementRecord { id = a.id, day = DateTime.Now.ToString("d MMMM yyyy") });
            SoundFX.LevelUp();
            Toast($"Achievement: {a.title}!  Hang its certificate on your wall (Build Mode > Memories).", UIFactory.Teal);
        }
    }

    public void CountPlacedItem()
    {
        Data.itemsPlaced++;
        QuestEvent("place");
        CheckAchievements();
        Save();
    }

    public TaskItem ActiveTask => Data.tasks.Find(t => t.id == Data.activeTaskId && !t.done);

    public void SetActiveTask(string id)
    {
        Data.activeTaskId = id ?? "";
        Save();
        Changed?.Invoke();
    }

    public void AddFocusMinute()
    {
        EnsureToday();
        TaskItem active = ActiveTask;
        if (active != null) active.focusMinutes++;
        int streak = CurrentStreak;
        int minutesToday = Data.today.minutes;

        // Fair rounding: keep the fractional part of the coin reward for the next minute
        Data.coinRemainder += Progression.FocusMinuteCoins(streak, minutesToday);
        int coins = Mathf.FloorToInt(Data.coinRemainder);
        Data.coinRemainder -= coins;
        int xp = Progression.FocusMinuteXp(streak, minutesToday);

        Data.today.minutes++;
        Data.totalFocusMinutes += 1f;
        QuestEvent("focus_minute");

        // Paid every minute, but announced every 5 minutes so the player is not interrupted
        AddReward(coins, xp, null);
        minutesSinceToast++;
        coinsSinceToast += coins;
        xpSinceToast += xp;
        if (minutesSinceToast >= 5)
        {
            Toast($"+{coinsSinceToast} coins   +{xpSinceToast} XP   {minutesSinceToast} focus minutes", UIFactory.Gold);
            SoundFX.Coin();
            minutesSinceToast = coinsSinceToast = xpSinceToast = 0;
        }
    }

    public void CompleteFocusSession(int minutes)
    {
        EnsureToday();
        Data.sessionsCompleted++;
        Data.today.sessions++;
        Data.breakRunTokens = Mathf.Min(Progression.MaxBreakRunTokens, Data.breakRunTokens + 1);
        TaskItem active = ActiveTask;
        if (active != null) active.pomodoros++;
        QuestEvent("session");
        AdvanceStreak();
        AddReward(Progression.SessionBonusCoins(minutes), Progression.SessionBonusXp(minutes), $"{minutes}-min session complete!");
        Toast("You earned a Break Run token.", UIFactory.Teal);
    }

    public bool TrySpend(int amount)
    {
        if (amount < 0 || Data.coins < amount) return false;
        Data.coins -= amount;
        Save();
        Changed?.Invoke();
        return true;
    }

    // =====================================================================
    //  Shop
    // =====================================================================

    public bool Owns(string itemId) => Data.ownedItems.Contains(itemId);

    public void UnlockItem(string itemId)
    {
        if (!Owns(itemId)) Data.ownedItems.Add(itemId);
        Save();
        Changed?.Invoke();
    }

    public bool OwnsTheme(string themeId) => Data.ownedThemes.Contains(themeId);

    public void UnlockTheme(string themeId)
    {
        if (!OwnsTheme(themeId)) Data.ownedThemes.Add(themeId);
        Save();
        Changed?.Invoke();
    }

    public void SetTheme(string themeId)
    {
        Data.theme = themeId;
        Save();
        Changed?.Invoke();
    }

    // =====================================================================
    //  Tasks
    // =====================================================================

    public TaskItem AddTask(string title)
    {
        title = title == null ? "" : title.Trim();
        if (title.Length == 0) return null;
        if (title.Length > 80) title = title.Substring(0, 80);
        var task = new TaskItem { id = Guid.NewGuid().ToString("N"), title = title, createdUtcTicks = DateTime.UtcNow.Ticks };
        Data.tasks.Add(task);
        QuestEvent("plan");
        Save();
        Changed?.Invoke();
        return task;
    }

    /// <summary>
    /// Marks a task done. Coins and XP only come from real Pomodoro minutes spent on the task,
    /// so typing a task and ticking it off right away gives nothing.
    /// </summary>
    public void CompleteTask(string id)
    {
        TaskItem task = Data.tasks.Find(t => t.id == id);
        if (task == null || task.done) return;
        EnsureToday();
        task.done = true;
        Data.tasksCompleted++;
        if (Data.activeTaskId == id) Data.activeTaskId = "";

        if (task.focusMinutes <= 0)
        {
            SoundFX.Click();
            Toast("Task done! No reward: choose a task and work on it with the Pomodoro timer to earn coins.", UIFactory.TextMuted);
            Save();
            Changed?.Invoke();
            return;
        }
        AddReward(Progression.TaskCoins(task.focusMinutes), Progression.TaskXp(task.focusMinutes),
            $"Task done after {task.focusMinutes} focused minutes!");
        QuestEvent("task");
    }

    public void DeleteTask(string id)
    {
        Data.tasks.RemoveAll(t => t.id == id);
        if (Data.activeTaskId == id) Data.activeTaskId = "";
        Save();
        Changed?.Invoke();
    }

    // =====================================================================
    //  Algebra problems and Break Run
    // =====================================================================

    /// <summary>Returns the coins paid (0 when today's limit is reached).</summary>
    public int RewardProblem(int difficulty, int combo)
    {
        EnsureToday();
        Data.problemsSolved++;
        if (Data.today.rewardedProblems >= Progression.MaxRewardedProblemsPerDay)
        {
            AddReward(0, Progression.ProblemXp(difficulty) / 2, null);
            return 0;
        }
        Data.today.rewardedProblems++;
        QuestEvent("algebra");
        int coins = Progression.ProblemCoins(difficulty, combo);
        AddReward(coins, Progression.ProblemXp(difficulty), null);
        return coins;
    }

    // =====================================================================
    //  Settings
    // =====================================================================

    public void NotifySettingsChanged()
    {
        AudioListener.volume = Data.settings.volume;
        Save();
        SettingsChanged?.Invoke();
    }

    // =====================================================================
    //  Messages
    // =====================================================================

    public void Toast(string message) => Toast(message, UIFactory.TextMain);

    public void Toast(string message, Color color)
    {
        Debug.Log("[Focus Craft] " + message);
        ToastRequested?.Invoke(message, color);
    }

    // =====================================================================
    //  Save / Load
    // =====================================================================

    public void Save()
    {
        try
        {
            string tmp = SavePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(Data, true));
            if (File.Exists(SavePath)) File.Delete(SavePath);
            File.Move(tmp, SavePath);
        }
        catch (Exception e)
        {
            Debug.LogWarning("Could not save progress: " + e.Message);
        }
    }

    void Load()
    {
        try
        {
            if (DevAutoShot.Enabled && File.Exists(SavePath)) File.Delete(SavePath);
            if (File.Exists(SavePath)) Data = JsonUtility.FromJson<GameData>(File.ReadAllText(SavePath));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Could not load progress, starting fresh: " + e.Message);
        }
        if (Data == null) Data = new GameData();
        Data.Normalize();
    }

    void OnApplicationPause(bool paused)
    {
        if (paused) Save();
    }

    void OnApplicationQuit()
    {
        Save();
    }
}
