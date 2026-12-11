using System;
using System.Collections.Generic;

/// <summary>One task in the player's real-life to-do list.</summary>
[Serializable]
public class TaskItem
{
    public string id;
    public string title;
    public bool done;
    public long createdUtcTicks;
    public int focusMinutes;   // real Pomodoro minutes spent on this task
    public int pomodoros;      // finished focus sessions while this task was active
}

/// <summary>What the player did on one calendar day (used for daily limits and the stats chart).</summary>
[Serializable]
public class DayStat
{
    public string day;
    public int minutes;
    public int sessions;
    public int rewardedTasks;
    public int rewardedProblems;
}

[Serializable]
public class SettingsData
{
    public float fov = 72f;
    public float mouseSensitivity = 2f;
    public float volume = 0.8f;
    public bool headBob = true;
    public string uiStyle = "midnight";
    public bool deskModeOnFocus = true;
}

/// <summary>The running Pomodoro timer, saved so it survives closing the game.</summary>
[Serializable]
public class TimerState
{
    public int mode;            // TimerMode
    public bool running;
    public long endUtcTicks;    // when a running phase ends (real clock)
    public float pausedRemaining;
    public float duration;
    public int creditedMinutes; // focus minutes already paid out in this session
}

/// <summary>Everything that is saved to disk between play sessions.</summary>
[Serializable]
public class GameData
{
    public int version = 3;
    public int coins = 50;               // starting coins so the player can buy a first item
    public float coinRemainder = 0f;     // fractional coins carried between minutes (fair rounding)
    public int xp = 0;
    public int level = 1;
    public float totalFocusMinutes = 0f;
    public int sessionsCompleted = 0;
    public int tasksCompleted = 0;
    public int problemsSolved = 0;
    public int bestRunScore = 0;
    public int bestRunDistance = 0;
    public int runnerSkin = 0;
    public List<int> ownedOutfits = new List<int> { 0 };
    public int breakRunTokens = 0;
    public int focusMinutesPreset = 25;
    public int breakMinutesPreset = 5;

    public int streak = 0;
    public string lastStreakDay = "";
    public DayStat today = new DayStat();
    public List<DayStat> history = new List<DayStat>();

    public string theme = "cozy";
    public List<string> ownedItems = new List<string>();
    public List<string> ownedThemes = new List<string> { "cozy" };
    public List<TaskItem> tasks = new List<TaskItem>();
    public string activeTaskId = "";

    public SettingsData settings = new SettingsData();
    public TimerState timer = new TimerState();

    public RoomLayout room = new RoomLayout();
    public List<AchievementRecord> achievements = new List<AchievementRecord>();
    public List<string> photos = new List<string>();
    public int itemsPlaced = 0;
    public int tutorialStep = 0;
    public bool tutorialDone = false;
    public string questDay = "";
    public List<QuestState> quests = new List<QuestState>();

    // Fixes data loaded from an older or damaged save file
    public void Normalize()
    {
        if (ownedItems == null) ownedItems = new List<string>();
        if (ownedThemes == null) ownedThemes = new List<string>();
        if (!ownedThemes.Contains("cozy")) ownedThemes.Add("cozy");
        if (tasks == null) tasks = new List<TaskItem>();
        if (history == null) history = new List<DayStat>();
        if (today == null) today = new DayStat();
        if (settings == null) settings = new SettingsData();
        if (timer == null) timer = new TimerState();
        if (room == null) room = new RoomLayout();
        if (room.items == null) room.items = new List<PlacedItem>();
        if (achievements == null) achievements = new List<AchievementRecord>();
        if (photos == null) photos = new List<string>();
        if (quests == null) quests = new List<QuestState>();
        if (level < 1) level = 1;
        if (focusMinutesPreset <= 0) focusMinutesPreset = 25;
        if (breakMinutesPreset <= 0) breakMinutesPreset = 5;
        if (string.IsNullOrEmpty(theme)) theme = "cozy";
        if (string.IsNullOrEmpty(settings.uiStyle)) settings.uiStyle = "midnight";
        foreach (TaskItem t in tasks)
            if (t.createdUtcTicks == 0) t.createdUtcTicks = DateTime.UtcNow.Ticks - TimeSpan.TicksPerHour;
        version = 3;
    }
}
