using System;
using System.Collections.Generic;

public class AchievementDef
{
    public readonly string id, title, description;
    readonly Func<GameData, bool> condition;

    public AchievementDef(string id, string title, string description, Func<GameData, bool> condition)
    {
        this.id = id;
        this.title = title;
        this.description = description;
        this.condition = condition;
    }

    public bool IsMet(GameData d) => condition(d);
}

[Serializable]
public class AchievementRecord
{
    public string id;
    public string day;
}

/// <summary>Milestones that give a certificate you can hang on your wall.</summary>
public static class Achievements
{
    public static readonly AchievementDef[] All =
    {
        new AchievementDef("first_session", "First Focus", "Finished your first focus session", d => d.sessionsCompleted >= 1),
        new AchievementDef("sessions_10", "Getting Into Flow", "Finished 10 focus sessions", d => d.sessionsCompleted >= 10),
        new AchievementDef("sessions_50", "Pomodoro Pro", "Finished 50 focus sessions", d => d.sessionsCompleted >= 50),
        new AchievementDef("hours_1", "First Hour", "Focused for 1 hour in total", d => d.totalFocusMinutes >= 60),
        new AchievementDef("hours_10", "Ten Hours Deep", "Focused for 10 hours in total", d => d.totalFocusMinutes >= 600),
        new AchievementDef("hours_100", "Century of Focus", "Focused for 100 hours in total", d => d.totalFocusMinutes >= 6000),
        new AchievementDef("streak_3", "Three in a Row", "Focused 3 days in a row", d => d.streak >= 3),
        new AchievementDef("streak_7", "Week of Focus", "Focused 7 days in a row", d => d.streak >= 7),
        new AchievementDef("streak_30", "Unstoppable", "Focused 30 days in a row", d => d.streak >= 30),
        new AchievementDef("tasks_10", "Doer", "Finished 10 tasks", d => d.tasksCompleted >= 10),
        new AchievementDef("algebra_25", "Equation Solver", "Solved 25 algebra problems", d => d.problemsSolved >= 25),
        new AchievementDef("algebra_100", "Algebra Master", "Solved 100 algebra problems", d => d.problemsSolved >= 100),
        new AchievementDef("designer", "Interior Designer", "Placed 10 pieces of furniture", d => d.itemsPlaced >= 10),
        new AchievementDef("level_5", "Deep Worker", "Reached level 5", d => d.level >= 5),
        new AchievementDef("level_10", "Flow Master", "Reached level 10", d => d.level >= 10),
        new AchievementDef("clean_run", "Untouchable", "Ran 1000 m in one Break Run", d => d.bestRunDistance >= 1000),
    };

    public static AchievementDef Get(string id)
    {
        foreach (AchievementDef a in All) if (a.id == id) return a;
        return null;
    }

    /// <summary>Returns achievements that are met now but were not unlocked before.</summary>
    public static List<AchievementDef> NewlyMet(GameData d)
    {
        var result = new List<AchievementDef>();
        foreach (AchievementDef a in All)
        {
            if (d.achievements.Exists(r => r.id == a.id)) continue;
            if (a.IsMet(d)) result.Add(a);
        }
        return result;
    }
}
