using TMPro;
using UnityEngine;

/// <summary>A framed certificate for one unlocked achievement.</summary>
public class CertificateFrame : MonoBehaviour
{
    [SerializeField] TextMeshPro title;
    [SerializeField] TextMeshPro detail;

    public void Show(string achievementId)
    {
        AchievementDef def = Achievements.Get(achievementId);
        if (def == null) return;
        AchievementRecord rec = GameManager.Instance != null
            ? GameManager.Instance.Data.achievements.Find(r => r.id == achievementId)
            : null;
        title.text = def.title;
        detail.text = def.description + (rec != null ? "\n" + rec.day : "");
    }
}
