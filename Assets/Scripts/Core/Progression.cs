using UnityEngine;

/// <summary>
/// All game-economy math in one place. Every formula is shown to the player in the Stats window.
///
///   XP needed for the next level:   X(L) = round(100 · L^1.5)
///   Streak multiplier:              S(d) = 1 + 0.05 · min(d, 10)              (1.00 … 1.50)
///   Fatigue factor:                 F(m) = 1 if m &lt; 360 else 0.5             (m = focus minutes today)
///   Coins per focus minute:         c = 2 · S · F   (fractions are carried over, so nothing is lost to rounding)
///   XP per focus minute:            x = round(10 · S · F)
///   Session bonus for t minutes:    coins = round(0.4 · t^1.15),  XP = 2t     (long deep-work pays more per minute)
///   Task reward (m = Pomodoro minutes spent on the task):  coins = round(5 + 0.3 · min(m, 150)),  XP = 20 + min(m, 150);  m = 0 pays nothing
///   Break Run:                      coins = max(5, 30 - 5h) + (t &lt; 45 s ? 5 : 0),  needs a break token (1 per finished session)
///   Algebra problem:                coins = round(3 · d · (1 + 0.1 · min(combo, 10))),  XP = 8d,  max 30/day
/// </summary>
public static class Progression
{
    public const int DailyFatigueMinutes = 360;
    public const int MaxRewardedProblemsPerDay = 30;
    public const int MaxBreakRunTokens = 3;

    public static int XpToNext(int level) => Mathf.RoundToInt(100f * Mathf.Pow(Mathf.Max(1, level), 1.5f));

    /// <summary>Total XP needed to reach a level from level 1 (sum of X(1..L-1)).</summary>
    public static int TotalXpForLevel(int level)
    {
        int sum = 0;
        for (int l = 1; l < level; l++) sum += XpToNext(l);
        return sum;
    }

    public static float StreakMultiplier(int streakDays) => 1f + 0.05f * Mathf.Clamp(streakDays, 0, 10);

    public static float FatigueFactor(int minutesToday) => minutesToday < DailyFatigueMinutes ? 1f : 0.5f;

    public static float FocusMinuteCoins(int streakDays, int minutesToday) =>
        2f * StreakMultiplier(streakDays) * FatigueFactor(minutesToday);

    public static int FocusMinuteXp(int streakDays, int minutesToday) =>
        Mathf.RoundToInt(10f * StreakMultiplier(streakDays) * FatigueFactor(minutesToday));

    public static int SessionBonusCoins(int minutes) => Mathf.RoundToInt(0.4f * Mathf.Pow(minutes, 1.15f));

    public static int SessionBonusXp(int minutes) => 2 * minutes;

    public static int TaskCoins(int focusMinutes) => focusMinutes <= 0 ? 0 : Mathf.RoundToInt(5f + 0.3f * Mathf.Min(focusMinutes, 150));

    public static int TaskXp(int focusMinutes) => focusMinutes <= 0 ? 0 : 20 + Mathf.Min(focusMinutes, 150);

    /// <summary>Break Run coins for the room (needs a break token): min(80, 5 + run coins / 4).</summary>
    public static int RunCoins(int runCoins) => Mathf.Min(80, 5 + runCoins / 4);

    /// <summary>Break Run XP: 10 + min(60, metres / 25).</summary>
    public static int RunXp(float metres) => 10 + Mathf.Min(60, Mathf.RoundToInt(metres / 25f));

    public static int ProblemCoins(int difficulty, int combo) =>
        Mathf.RoundToInt(3f * difficulty * (1f + 0.1f * Mathf.Min(combo, 10)));

    public static int ProblemXp(int difficulty) => 8 * difficulty;

    /// <summary>Human-readable list of the formulas for the Stats window.</summary>
    public static string Describe()
    {
        return
            "<b>Level curve</b>   XP to next level = round(100 · L<sup>1.5</sup>)\n" +
            "<b>Streak</b>   multiplier S = 1 + 0.05 · min(days, 10)\n" +
            "<b>Fatigue</b>   after 6 h of focus in a day, rewards × 0.5\n" +
            "<b>Focus minute</b>   coins = 2 · S,   XP = 10 · S   (fractions carried over)\n" +
            "<b>Session bonus</b>   coins = round(0.4 · t<sup>1.15</sup>),   XP = 2t\n" +
            "<b>Task</b>   pays only for Pomodoro minutes m spent on it:  coins = round(5 + 0.3 · m),  XP = 20 + m\n" +
            "<b>Break Run</b>   coins = max(5, 30 - 5·hits) + 5 if under 45 s - needs a break token\n" +
            "<b>Algebra</b>   coins = round(3 · d · (1 + 0.1 · combo)),   XP = 8d - max 30/day";
    }
}
