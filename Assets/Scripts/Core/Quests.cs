using System;
using System.Collections.Generic;

[Serializable]
public class QuestState
{
    public string id;
    public int progress;
    public bool done;
}

public class QuestDef
{
    public readonly string id, title, eventName;
    public readonly int target, coins, xp;

    public QuestDef(string id, string title, string eventName, int target, int coins, int xp)
    {
        this.id = id; this.title = title; this.eventName = eventName;
        this.target = target; this.coins = coins; this.xp = xp;
    }
}

/// <summary>
/// Three small goals every day. They are picked from the pool with the date as the seed,
/// so everyone gets the same goals on the same day and they change at midnight.
/// </summary>
public static class Quests
{
    public static readonly QuestDef[] Pool =
    {
        new QuestDef("focus_25", "Focus for 25 minutes today", "focus_minute", 25, 15, 40),
        new QuestDef("focus_50", "Focus for 50 minutes today", "focus_minute", 50, 25, 70),
        new QuestDef("session_1", "Finish a focus session", "session", 1, 10, 30),
        new QuestDef("session_2", "Finish 2 focus sessions", "session", 2, 20, 50),
        new QuestDef("task_1", "Finish a task you worked on", "task", 1, 10, 30),
        new QuestDef("plan_3", "Plan 3 tasks for today", "plan", 3, 5, 15),
        new QuestDef("algebra_3", "Solve 3 algebra problems", "algebra", 3, 10, 25),
        new QuestDef("place_1", "Change something in your room", "place", 1, 5, 15),
        new QuestDef("breakrun_1", "Finish a Break Run", "breakrun", 1, 10, 25),
    };

    public static QuestDef Get(string id)
    {
        foreach (QuestDef q in Pool) if (q.id == id) return q;
        return null;
    }

    /// <summary>Picks today's 3 quests (one focus quest + two others, no duplicates of the same event).</summary>
    public static List<QuestState> ForDay(string day)
    {
        var rng = new Random(day.GetHashCode());
        var picked = new List<QuestState>();
        var usedEvents = new HashSet<string>();
        string[] focusQuests = { "focus_25", "focus_50", "session_1", "session_2" };
        string first = focusQuests[rng.Next(focusQuests.Length)];
        picked.Add(new QuestState { id = first });
        usedEvents.Add(Get(first).eventName);
        usedEvents.Add("focus_minute");
        usedEvents.Add("session");
        while (picked.Count < 3)
        {
            QuestDef q = Pool[rng.Next(Pool.Length)];
            if (usedEvents.Contains(q.eventName)) continue;
            usedEvents.Add(q.eventName);
            picked.Add(new QuestState { id = q.id });
        }
        return picked;
    }
}
