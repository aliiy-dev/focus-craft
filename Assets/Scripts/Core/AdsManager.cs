using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UIFactory;
#if UNITY_ANDROID && !UNITY_EDITOR
using Unity.Services.LevelPlay;
#endif

/// <summary>
/// Ads through Unity LevelPlay (phones): a banner that stays on screen, rewarded videos
/// (continue a run, double the rewards) and an interstitial after a run.
///
///   AdsManager.Instance.CanShowRewarded
///   AdsManager.Instance.ShowRewarded(ok => { if (ok) GiveReward(); })
///   AdsManager.Instance.ShowInterstitial(() => Next())
///   AdsManager.Instance.SetBanner(true / false)
///
/// The reward is given only when LevelPlay reports it (video watched). While no real ad has loaded yet
/// and Test Mode is on, a 5-second "TEST AD" screen stands in, so the game never gets stuck waiting.
/// LevelPlay starts one second after the first scene (its Android side is not reachable earlier) and
/// every call is wrapped so an ad problem can never break the game. Computers show no ads.
/// </summary>
public class AdsManager : MonoBehaviour
{
    public static AdsManager Instance { get; private set; }

    AdsSettings settings;
    bool showing;
    Action<bool> pending;
    Action pendingInterstitial;

    /// <summary>Short status for the pause screen, e.g. "LevelPlay ready · rewarded loaded".</summary>
    public string Status { get; private set; } = "ads off";

    bool Simulated => Application.isEditor || Debug.isDebugBuild || DevAutoShot.Enabled ||
                      (Application.isMobilePlatform && settings.testMode);

    public bool CanShowRewarded => !showing && (RealRewardedReady || Simulated);

    void Awake()
    {
        Instance = this;
        settings = AdsSettings.Load();
    }

    IEnumerator Start()
    {
        if (!Application.isMobilePlatform || string.IsNullOrEmpty(settings.appKey)) yield break;
        yield return new WaitForSecondsRealtime(1f);
        PlatformInit();
    }

    // ---------------------------------------------------------------- API

    public void ShowRewarded(Action<bool> done)
    {
        if (!CanShowRewarded)
        {
            done?.Invoke(false);
            return;
        }
        pending = done;
        showing = true;
        AudioListener.pause = true;
        if (RealRewardedReady && PlatformShowRewarded()) return;
        StartCoroutine(FakeAd(true));
    }

    public void ShowInterstitial(Action done)
    {
        if (showing)
        {
            done?.Invoke();
            return;
        }
        pendingInterstitial = done;
        showing = true;
        AudioListener.pause = true;
        if (PlatformShowInterstitial()) return;
        if (Simulated) StartCoroutine(FakeAd(false));
        else FinishInterstitial();
    }

    /// <summary>Shows or hides the banner (it loads in the background and refreshes by itself).</summary>
    public void SetBanner(bool visible)
    {
        bannerWanted = visible;
        PlatformBanner(visible);
    }

    bool bannerWanted = true;   // the banner stays on screen in the room and in the Break Run

    void FinishRewarded(bool rewarded)
    {
        showing = false;
        AudioListener.pause = false;
        Action<bool> done = pending;
        pending = null;
        done?.Invoke(rewarded);
    }

    void FinishInterstitial()
    {
        showing = false;
        AudioListener.pause = false;
        Action done = pendingInterstitial;
        pendingInterstitial = null;
        done?.Invoke();
    }

#if UNITY_ANDROID && !UNITY_EDITOR
    // ---------------------------------------------------------------- Android: Unity LevelPlay

    LevelPlayRewardedAd rewardedAd;
    LevelPlayInterstitialAd interstitialAd;
    LevelPlayBannerAd bannerAd;
    bool rewardEarned, rewardedLoaded, interstitialLoaded, bannerLoaded, ready;

    bool RealRewardedReady
    {
        get
        {
            try { return ready && rewardedAd != null && rewardedAd.IsAdReady(); }
            catch { return false; }
        }
    }

    void PlatformInit()
    {
        try
        {
            Status = "LevelPlay starting";
            LevelPlay.OnInitSuccess += OnLevelPlayReady;
            LevelPlay.OnInitFailed += err => { Status = "LevelPlay init failed: " + err; Debug.LogWarning("[Ads] " + Status); };
            LevelPlay.Init(settings.appKey);
        }
        catch (Exception e)
        {
            Status = "LevelPlay error: " + e.Message;
            Debug.LogWarning("[Ads] " + Status);
        }
    }

    void OnLevelPlayReady(com.unity3d.mediation.LevelPlayConfiguration config)
    {
        try
        {
            ready = true;
            Status = "LevelPlay ready";

            bannerAd = new LevelPlayBannerAd(settings.bannerAdUnit,
                com.unity3d.mediation.LevelPlayAdSize.BANNER,
                com.unity3d.mediation.LevelPlayBannerPosition.BottomCenter);
            bannerAd.OnAdLoaded += info => { bannerLoaded = true; if (!bannerWanted) bannerAd.HideAd(); };
            bannerAd.OnAdLoadFailed += err => Debug.LogWarning("[Ads] banner load failed: " + err);
            bannerAd.LoadAd();

            rewardedAd = new LevelPlayRewardedAd(settings.rewardedAdUnit);
            rewardedAd.OnAdLoaded += info => rewardedLoaded = true;
            rewardedAd.OnAdLoadFailed += err => { rewardedLoaded = false; Debug.LogWarning("[Ads] rewarded load failed: " + err); StartCoroutine(Reload(rewardedAd)); };
            rewardedAd.OnAdRewarded += (info, reward) => rewardEarned = true;
            rewardedAd.OnAdClosed += info => OnRewardedClosed();
            rewardedAd.OnAdDisplayFailed += err => OnRewardedClosed();
            rewardedAd.LoadAd();

            interstitialAd = new LevelPlayInterstitialAd(settings.interstitialAdUnit);
            interstitialAd.OnAdLoaded += info => interstitialLoaded = true;
            interstitialAd.OnAdLoadFailed += err => { interstitialLoaded = false; Debug.LogWarning("[Ads] interstitial load failed: " + err); StartCoroutine(Reload(interstitialAd)); };
            interstitialAd.OnAdClosed += info => OnInterstitialClosed();
            interstitialAd.OnAdDisplayFailed += err => OnInterstitialClosed();
            interstitialAd.LoadAd();
        }
        catch (Exception e)
        {
            Status = "LevelPlay setup error: " + e.Message;
            Debug.LogWarning("[Ads] " + Status);
        }
    }

    IEnumerator Reload(LevelPlayRewardedAd ad)
    {
        yield return new WaitForSecondsRealtime(20f);
        try { ad.LoadAd(); } catch { }
    }

    IEnumerator Reload(LevelPlayInterstitialAd ad)
    {
        yield return new WaitForSecondsRealtime(20f);
        try { ad.LoadAd(); } catch { }
    }

    void Update()
    {
        if (ready) Status = $"LevelPlay ready · video {(rewardedLoaded ? "loaded" : "loading")} · full-screen {(interstitialLoaded ? "loaded" : "loading")} · banner {(bannerLoaded ? "on" : "loading")}";
    }

    void OnRewardedClosed()
    {
        bool earned = rewardEarned;
        rewardEarned = false;
        rewardedLoaded = false;
        try { rewardedAd.LoadAd(); } catch { }
        FinishRewarded(earned);
    }

    void OnInterstitialClosed()
    {
        interstitialLoaded = false;
        try { interstitialAd.LoadAd(); } catch { }
        FinishInterstitial();
    }

    bool PlatformShowRewarded()
    {
        try
        {
            rewardEarned = false;
            rewardedAd.ShowAd();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Ads] show rewarded: " + e.Message);
            return false;
        }
    }

    bool PlatformShowInterstitial()
    {
        try
        {
            if (!ready || interstitialAd == null || !interstitialAd.IsAdReady()) return false;
            interstitialAd.ShowAd();
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("[Ads] show interstitial: " + e.Message);
            return false;
        }
    }

    void PlatformBanner(bool visible)
    {
        try
        {
            if (bannerAd == null) return;
            if (visible) bannerAd.ShowAd(); else bannerAd.HideAd();
        }
        catch (Exception e) { Debug.LogWarning("[Ads] banner: " + e.Message); }
    }
#else
    // ---------------------------------------------------------------- editor and computers: no real ads
    bool RealRewardedReady => false;
    void PlatformInit() { }
    bool PlatformShowRewarded() => false;
    bool PlatformShowInterstitial() => false;
    void PlatformBanner(bool visible) { }
#endif

    // ---------------------------------------------------------------- test ad (until a real one loads)

    IEnumerator FakeAd(bool rewarded)
    {
        RectTransform root = CreateCanvas(transform, "Test Ad", 900);
        Image bg = MakeImage(root, "Background", new Color(0.05f, 0.05f, 0.08f, 0.97f));
        bg.rectTransform.Stretch();
        TextMeshProUGUI title = MakeText(root, "Title", "TEST AD", 96f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        title.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, 90f), new Vector2(1200f, 130f));
        TextMeshProUGUI body = MakeText(root, "Body", "", 34f, TextMain, TextAlignmentOptions.Center);
        body.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, -40f), new Vector2(1400f, 120f));
        bool skipped = false;
        Button skip = MakeButton(root, "Skip", rewarded ? "Skip (no reward)" : "Close", Card, TextMuted, () => skipped = true, 24f);
        ((RectTransform)skip.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-30f, -30f), new Vector2(260f, 60f));

        float wait = DevAutoShot.Enabled ? 1.5f : rewarded ? 5f : 3f;
        for (float t = wait; t > 0f && !skipped; t -= Time.unscaledDeltaTime)
        {
            body.text = $"A real LevelPlay ad plays here once one has loaded.\n{(rewarded ? "Reward" : "Continue")} in {Mathf.CeilToInt(t)} s";
            yield return null;
        }
        Destroy(root.gameObject);
        if (rewarded) FinishRewarded(!skipped);
        else FinishInterstitial();
    }
}
