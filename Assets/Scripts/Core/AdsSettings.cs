using UnityEngine;

/// <summary>
/// Unity LevelPlay settings (Assets/Resources/AdsSettings). The IDs come from the LevelPlay dashboard
/// (Apps + Ad Units). For now they are the same IDs as the Zombie Castle app; give Focus Craft its own
/// app in LevelPlay before publishing. Turn Test Mode off for the release build.
/// </summary>
[CreateAssetMenu(menuName = "Focus Craft/Ads Settings", fileName = "AdsSettings")]
public class AdsSettings : ScriptableObject
{
    [Header("LevelPlay dashboard > Apps / Ad Units")]
    public string appKey = "";
    public string rewardedAdUnit = "";
    public string interstitialAdUnit = "";
    public string bannerAdUnit = "";

    [Tooltip("While no real ad has loaded yet, show a short test screen instead, so the game never gets stuck. Turn OFF for release.")]
    public bool testMode = true;

    public static AdsSettings Load()
    {
        var s = Resources.Load<AdsSettings>("AdsSettings");
        return s != null ? s : CreateInstance<AdsSettings>();
    }
}
