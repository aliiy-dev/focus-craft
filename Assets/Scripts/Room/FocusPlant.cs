using UnityEngine;

/// <summary>
/// A real potted plant that grows with the player's total focus time (the MVP "growing tree").
/// Leaf scale follows the stage:  s = 0.25 + 0.75 · stage / 5
/// </summary>
public class FocusPlant : MonoBehaviour
{
    public static readonly float[] Thresholds = { 0f, 15f, 45f, 90f, 180f, 360f };

    [SerializeField] Transform leaves;
    [SerializeField] ParticleSystem growFx;

    int shownStage = -1;
    float currentScale = -1f;
    Vector3 baseScale;

    public static int StageFor(float minutes)
    {
        int stage = 0;
        for (int i = 0; i < Thresholds.Length; i++)
            if (minutes >= Thresholds[i]) stage = i;
        return stage;
    }

    public static float MinutesToNextStage(float minutes)
    {
        int stage = StageFor(minutes);
        return stage >= Thresholds.Length - 1 ? 0f : Thresholds[stage + 1] - minutes;
    }

    void Awake()
    {
        baseScale = leaves.localScale;
    }

    void Update()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;

        int stage = StageFor(gm.Data.totalFocusMinutes);
        if (stage != shownStage)
        {
            if (shownStage >= 0 && stage > shownStage)
            {
                if (growFx != null) growFx.Play();
                SoundFX.Unlock();
                gm.Toast($"Your Focus Plant grew to stage {stage}/5!", UIFactory.Success);
            }
            shownStage = stage;
        }

        // Smoothly grow toward the target size
        float target = 0.25f + 0.75f * stage / (Thresholds.Length - 1);
        currentScale = currentScale < 0f ? target : Mathf.Lerp(currentScale, target, 1f - Mathf.Exp(-2f * Time.deltaTime));
        bool focusing = FocusTimer.Instance != null && FocusTimer.Instance.IsFocusing;
        float sway = Mathf.Sin(Time.time * 1.2f) * (focusing ? 0.015f : 0.005f);
        leaves.localScale = baseScale * (currentScale + sway);
    }
}
