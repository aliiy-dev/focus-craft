using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UIFactory;

/// <summary>
/// Focus Run: the phone game. An endless three-lane run, phone held upright.
/// Tap to start; swipe to change lane, jump and roll; one hit ends the run.
///
///   speed       grows with distance:  v = min(30, 9 + 0.34·√d)
///   score      += Δd · gate multiplier · (x2 power-up ? 2 : 1)
///   power-ups   magnet (pulls coins, 10 s), super sneakers (60 % higher jumps, 10 s), x2 score (15 s)
///   coins       go to the wallet at the end of a run and buy outfits
///   ads         a banner stays at the bottom. After a hit the player may tap
///               "2x coins & continue": a rewarded video plays and, if watched, the coins of this run
///               are doubled and the run goes on (once per run). Nothing plays unless the player taps.
/// </summary>
public class PhoneRunManager : MonoBehaviour
{
    [SerializeField] RunnerTrack track;
    [SerializeField] RunnerCamera chaseCamera;

    public static readonly int[] OutfitPrices = { 0, 300, 600, 900, 1500, 2500 };

    const float FocusDuration = 5f, FocusTimeScale = 0.6f;
    const float MagnetTime = 10f, SneakersTime = 10f, DoublerTime = 15f;
    const int MaxMultiplier = 5;
    const float OfferTime = 8f;

    RunnerPlayer runner;
    Scorer scorer;
    RunnerSkin skin;
    bool started, paused, dead, finalized, onTitle = true, continueUsed, offerOpen, shield;
    float score, focusMeter, focusLeft, invulnerable, offerTimer;
    float magnetLeft, sneakersLeft, doublerLeft;
    int coins, multiplier = 1, closeCalls, gatesRight, nextMilestone = 500, previewOutfit;
    string gateText = "";
    RunObstacle lastHit;

    // interface
    RectTransform safe, hud, gateCard;
    TextMeshProUGUI scoreText, distanceText, multText, coinText, bestText, gateLabel, focusLabel, powerText;
    Image focusFill, shieldIcon, focusTint, flash;
    GameObject titleWindow, pauseWindow, offerWindow, resultWindow;
    TextMeshProUGUI titleInfo, offerBody, offerCountdown, resultTitle, resultBody, adsStatus;
    readonly List<TextMeshProUGUI> outfitNameLabels = new List<TextMeshProUGUI>();
    readonly List<TextMeshProUGUI> outfitActionLabels = new List<TextMeshProUGUI>();

    static float BannerSpace => Application.isMobilePlatform ? 170f : 110f;
    GameData Data => GameManager.Instance.Data;

    void Start()
    {
        runner = RunnerPlayer.Instance;
        scorer = runner.GetComponent<Scorer>();
        skin = runner.GetComponent<RunnerSkin>();
        Time.timeScale = 1f;
        if (!Data.ownedOutfits.Contains(0)) Data.ownedOutfits.Add(0);
        previewOutfit = Data.runnerSkin;

        track.Hit += OnHit;
        track.Coin += OnCoin;
        track.ShieldPicked += OnShield;
        track.NearMiss += OnNearMiss;
        track.GatePassed += OnGate;
        track.GateAhead += q => gateText = q;
        track.PowerUp += OnPowerUp;
        RunnerEvents.FocusRequested += StartFocus;
        RunnerEvents.WallBumped += OnWallBump;

        BuildUI();
        ShowOutfit(previewOutfit);
        if (AdsManager.Instance != null) AdsManager.Instance.SetBanner(true);
        if (DevAutoShot.Enabled) StartCoroutine(DevShots());
    }

    /// <summary>Screenshot test ("-autoshot folder"): plays by itself through title, run, offer and result.</summary>
    IEnumerator DevShots()
    {
        string[] args = System.Environment.GetCommandLineArgs();
        int i = System.Array.IndexOf(args, "-autoshot");
        string folder = i + 1 < args.Length ? args[i + 1] : Application.persistentDataPath;
        System.IO.Directory.CreateDirectory(folder);
        IEnumerator Shot(string name)
        {
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(System.IO.Path.Combine(folder, name + ".png"));
            yield return null;
            Debug.Log("[AutoShot] " + name);
        }
        yield return new WaitForSecondsRealtime(2f);
        yield return Shot("p01_title");
        RunnerPlayer.Autopilot = true;
        Play();
        yield return new WaitForSecondsRealtime(4f);
        yield return Shot("p02_run_start");
        for (int k = 0; k < 4; k++)
        {
            yield return new WaitForSecondsRealtime(8f);
            yield return Shot($"p03_run_{k}_{Mathf.RoundToInt(runner.Distance)}m");
        }
        RunnerPlayer.Autopilot = false;
        while (!offerOpen && !finalized) yield return null;
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Shot("p04_offer");
        AcceptOffer();
        yield return new WaitForSecondsRealtime(0.5f);
        yield return Shot("p05_test_ad");
        yield return new WaitForSecondsRealtime(2.5f);
        yield return Shot("p06_continued");
        while (!finalized) yield return null;
        yield return new WaitForSecondsRealtime(1f);
        yield return Shot("p07_result");
        Debug.Log($"[AutoShot] done, best {Data.bestRunDistance} m");
        Application.Quit();
    }

    void OnDestroy()
    {
        Time.timeScale = 1f;
        RunnerEvents.FocusRequested -= StartFocus;
        RunnerEvents.WallBumped -= OnWallBump;
    }

    // =====================================================================
    //  Flow: title -> countdown -> run -> (offer) -> result
    // =====================================================================

    public void Play()
    {
        if (!onTitle) return;
        onTitle = false;
        titleWindow.SetActive(false);
        ShowOutfit(Data.runnerSkin);   // a previewed outfit that is not bought yet is not worn
        hud.gameObject.SetActive(true);
        StartCoroutine(Countdown());
    }

    IEnumerator Countdown()
    {
        // (the font has no arrow glyphs, so the hints are words)
        StartCoroutine(Banner("Swipe left / right to change lane\nup = jump   ·   down = roll   ·   double tap = Focus Time", 3f, 40f, -180f));
        foreach (string s in new[] { "3", "2", "1" })
        {
            StartCoroutine(Banner(s, 0.6f, 150f, 200f));
            SoundFX.Click();
            yield return new WaitForSeconds(0.6f);
        }
        StartCoroutine(Banner("RUN!", 0.8f, 150f, 200f, Accent));
        SoundFX.Start();
        runner.Running = true;
        started = true;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape)) Back();
        if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.LeftShift)) StartFocus();
        if (onTitle && (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))) Play();

        if (offerOpen)
        {
            offerTimer -= Time.unscaledDeltaTime;
            offerCountdown.text = Mathf.CeilToInt(Mathf.Max(0f, offerTimer)).ToString();
            if (offerTimer <= 0f) DeclineOffer();
        }
        if (!started || dead || paused) return;

        float dt = Time.deltaTime;
        score += runner.Speed * dt * multiplier * (doublerLeft > 0f ? 2f : 1f);
        invulnerable -= dt;
        magnetLeft -= dt;
        sneakersLeft -= dt;
        doublerLeft -= dt;
        runner.JumpBoost = sneakersLeft > 0f ? 1.6f : 1f;
        track.MagnetRadius = Mathf.Max(focusLeft > 0f ? 5f : 0f, magnetLeft > 0f ? 7f : 0f);

        if (focusLeft > 0f)
        {
            focusLeft -= Time.unscaledDeltaTime;
            if (focusLeft <= 0f) EndFocus();
        }
        if (runner.Distance >= nextMilestone)
        {
            StartCoroutine(Banner($"{nextMilestone} m!  Faster!", 1.2f, 64f, 260f, Gold));
            SoundFX.LevelUp();
            nextMilestone += 500;
        }
        RefreshHud();
    }

    /// <summary>Android back button / Esc.</summary>
    void Back()
    {
        if (onTitle) return;
        if (offerOpen) DeclineOffer();
        else if (finalized) Restart();
        else if (started && !dead) SetPaused(!paused);
    }

    // =====================================================================
    //  Events from the track
    // =====================================================================

    void OnHit(RunObstacle o)
    {
        if (dead) return;
        if (invulnerable > 0f)
        {
            track.Shatter(o);
            return;
        }
        if (shield)
        {
            shield = false;
            invulnerable = 1.2f;
            track.Shatter(o);
            chaseCamera.Shake(0.6f);
            SoundFX.Unlock();
            StartCoroutine(Banner("Shield broke!", 1.2f, 64f, 200f, Teal));
            return;
        }
        ObjectHit hit = o.GetComponent<ObjectHit>();
        if (hit != null)
        {
            hit.MarkHit();
            if (scorer != null) scorer.Register(hit);
        }
        lastHit = o;
        dead = true;
        runner.Running = false;
        EndFocus();
        Time.timeScale = 1f;
        chaseCamera.Shake(1f);
        SoundFX.Hit();
        StartCoroutine(Flash());
        StartCoroutine(AfterHit());
    }

    void OnCoin()
    {
        coins++;
        if (track.CoinStreak % 10 == 0)
        {
            int bonus = 100 * multiplier;
            score += bonus;
            StartCoroutine(Banner($"{track.CoinStreak} COIN STREAK  +{bonus}", 1.1f, 46f, 110f, Gold));
        }
        focusMeter = Mathf.Min(1f, focusMeter + 0.03f);
        SoundFX.Coin();
    }

    void OnShield()
    {
        shield = true;
        SoundFX.Unlock();
        StartCoroutine(Banner("Shield!", 1.2f, 70f, 200f, Teal));
    }

    void OnPowerUp(PowerKind kind)
    {
        SoundFX.Unlock();
        switch (kind)
        {
            case PowerKind.Magnet: magnetLeft = MagnetTime; StartCoroutine(Banner("Coin Magnet!", 1.2f, 70f, 200f, Danger)); break;
            case PowerKind.Sneakers: sneakersLeft = SneakersTime; StartCoroutine(Banner("Super Sneakers!", 1.2f, 70f, 200f, Teal)); break;
            case PowerKind.Doubler: doublerLeft = DoublerTime; StartCoroutine(Banner("Score x2!", 1.2f, 70f, 200f, Gold)); break;
        }
    }

    void OnNearMiss()
    {
        closeCalls++;
        score += 50 * multiplier;
        focusMeter = Mathf.Min(1f, focusMeter + 0.1f);
        StartCoroutine(Banner($"Close call!  +{50 * multiplier}", 0.8f, 46f, 120f, Gold));
    }

    void OnGate(bool correct, string solution)
    {
        gateText = "";
        if (correct)
        {
            gatesRight++;
            multiplier = Mathf.Min(MaxMultiplier, multiplier + 1);
            score += 200 * multiplier;
            focusMeter = Mathf.Min(1f, focusMeter + 0.35f);
            SoundFX.LevelUp();
            StartCoroutine(Banner($"Correct!  x{multiplier}", 1.3f, 70f, 200f, Success));
        }
        else
        {
            multiplier = 1;
            SoundFX.Error();
            StartCoroutine(Banner($"Wrong lane ({solution})", 1.5f, 52f, 200f, Danger));
        }
    }

    void OnWallBump() => chaseCamera.Shake(0.15f);

    // =====================================================================
    //  Focus Time (double tap or tap the meter)
    // =====================================================================

    void StartFocus()
    {
        if (!started || dead || paused || focusLeft > 0f || focusMeter < 1f) return;
        focusMeter = 0f;
        focusLeft = FocusDuration;
        Time.timeScale = FocusTimeScale;
        SoundFX.Chime();
        StartCoroutine(Banner("FOCUS TIME", 1.2f, 80f, 200f, Teal));
    }

    void EndFocus()
    {
        focusLeft = 0f;
        if (!paused) Time.timeScale = 1f;
    }

    // =====================================================================
    //  After a hit: optional "2x coins & continue" (rewarded video), then the result
    // =====================================================================

    IEnumerator AfterHit()
    {
        yield return new WaitForSecondsRealtime(0.8f);
        bool canAd = AdsManager.Instance != null && AdsManager.Instance.CanShowRewarded;
        if (!continueUsed && canAd) OpenOffer();
        else FinishRun();
    }

    void OpenOffer()
    {
        offerOpen = true;
        offerTimer = OfferTime;
        offerBody.text = $"Watch a video: your <color=#FFD24D><b>{coins} coins become {coins * 2}</b></color>\nand you keep running from {Mathf.RoundToInt(runner.Distance)} m.";
        hud.gameObject.SetActive(false);
        offerWindow.SetActive(true);
    }

    public void AcceptOffer()
    {
        if (!offerOpen) return;
        offerOpen = false;
        offerWindow.SetActive(false);
        AdsManager.Instance.ShowRewarded(ok =>
        {
            if (!ok)
            {
                FinishRun();
                return;
            }
            continueUsed = true;
            coins *= 2;
            if (lastHit != null) track.Shatter(lastHit);
            track.ClearAhead(20f);
            dead = false;
            invulnerable = 2.5f;
            hud.gameObject.SetActive(true);
            runner.Running = true;
            SoundFX.LevelUp();
            StartCoroutine(Banner($"Coins x2!  {coins}", 1.4f, 70f, 200f, Gold));
        });
    }

    public void DeclineOffer()
    {
        if (!offerOpen) return;
        offerOpen = false;
        offerWindow.SetActive(false);
        FinishRun();
    }

    void FinishRun()
    {
        if (finalized) return;
        finalized = true;
        GameManager gm = GameManager.Instance;
        int finalScore = Mathf.RoundToInt(score);
        int meters = Mathf.RoundToInt(runner.Distance);
        bool best = finalScore > Data.bestRunScore;
        if (best) Data.bestRunScore = finalScore;
        Data.bestRunDistance = Mathf.Max(Data.bestRunDistance, meters);
        int xp = Progression.RunXp(runner.Distance);
        gm.AddReward(coins, xp, null);   // the run's coins go into the wallet
        gm.QuestEvent("breakrun");
        gm.CheckAchievements();
        gm.Save();

        string by = lastHit != null ? lastHit.DisplayName : "a distraction";
        resultTitle.text = "Distracted by " + by + "!";
        resultBody.text =
            $"<size=140%><b>{finalScore:N0}</b></size>{(best ? "   <color=#FFD24D>NEW BEST!</color>" : "")}\n" +
            $"{meters} m   ·   {coins} coins   ·   +{xp} XP\n" +
            $"<color=#FFD24D>Wallet: {Data.coins:N0} coins</color>\n" +
            $"<size=80%><color=#A8AFCC>Tip: {(lastHit != null ? lastHit.Tip : "")}</color></size>";
        RefreshOutfitUI();
        hud.gameObject.SetActive(false);
        resultWindow.SetActive(true);
    }

    void SetPaused(bool on)
    {
        paused = on;
        pauseWindow.SetActive(on);
        if (on && adsStatus != null && AdsManager.Instance != null) adsStatus.text = "Ads: " + AdsManager.Instance.Status;
        Time.timeScale = on ? 0f : focusLeft > 0f ? FocusTimeScale : 1f;
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    // =====================================================================
    //  Outfits (bought with coins)
    // =====================================================================

    void ShowOutfit(int index)
    {
        if (skin != null) skin.Apply(index);
        RefreshOutfitUI();
    }

    void NextOutfit(int step)
    {
        int n = RunnerSkin.Outfits.Length;
        previewOutfit = ((previewOutfit + step) % n + n) % n;
        ShowOutfit(previewOutfit);
        SoundFX.Click();
    }

    void OutfitAction()
    {
        int price = OutfitPrices[previewOutfit];
        if (!Data.ownedOutfits.Contains(previewOutfit))
        {
            if (Data.coins < price)
            {
                SoundFX.Error();
                StartCoroutine(Banner($"Need {price - Data.coins} more coins", 1.2f, 50f, 420f, Danger));
                return;
            }
            Data.coins -= price;
            Data.ownedOutfits.Add(previewOutfit);
            SoundFX.Unlock();
        }
        Data.runnerSkin = previewOutfit;
        GameManager.Instance.Save();
        SoundFX.Click();
        RefreshOutfitUI();
        RefreshTitleInfo();
    }

    void RefreshOutfitUI()
    {
        bool owned = Data.ownedOutfits.Contains(previewOutfit);
        string name = RunnerSkin.Outfits[previewOutfit].name;
        foreach (TextMeshProUGUI l in outfitNameLabels) l.text = $"<  {name}  >";
        string action = !owned ? $"Buy  {OutfitPrices[previewOutfit]}" : Data.runnerSkin == previewOutfit ? "Wearing" : "Wear";
        foreach (TextMeshProUGUI l in outfitActionLabels) l.text = action;
    }

    void RefreshTitleInfo()
    {
        if (titleInfo != null)
            titleInfo.text = $"Best  {Data.bestRunScore:N0}   ·   {Data.bestRunDistance} m\n<color=#FFD24D>{Data.coins:N0} coins</color>";
    }

    // =====================================================================
    //  Interface (portrait; also works on a computer screen)
    // =====================================================================

    void RefreshHud()
    {
        scoreText.text = Mathf.RoundToInt(score).ToString("N0");
        distanceText.text = $"{Mathf.RoundToInt(runner.Distance)} m  ·  {runner.Speed * 3.6f:0} km/h";
        multText.text = "x" + (multiplier * (doublerLeft > 0f ? 2 : 1));
        multText.color = multiplier > 1 || doublerLeft > 0f ? Gold : TextMuted;
        coinText.text = coins.ToString();
        focusFill.fillAmount = focusLeft > 0f ? focusLeft / FocusDuration : focusMeter;
        focusLabel.text = focusLeft > 0f ? "FOCUS TIME" : focusMeter >= 1f ? "FOCUS READY - tap" : "Focus";
        if (shieldIcon.gameObject.activeSelf != shield) shieldIcon.gameObject.SetActive(shield);   // hides the "S" label too
        focusTint.color = new Color(0.2f, 0.85f, 0.9f, focusLeft > 0f ? 0.12f : 0f);
        gateCard.gameObject.SetActive(gateText.Length > 0);
        gateLabel.text = "FOCUS GATE:  " + gateText;

        var parts = new List<string>();
        if (magnetLeft > 0f) parts.Add($"<color=#FF6B6B>MAGNET {Mathf.CeilToInt(magnetLeft)}</color>");
        if (sneakersLeft > 0f) parts.Add($"<color=#4FD1C5>SNEAKERS {Mathf.CeilToInt(sneakersLeft)}</color>");
        if (doublerLeft > 0f) parts.Add($"<color=#FFD24D>x2 {Mathf.CeilToInt(doublerLeft)}</color>");
        powerText.text = string.Join("   ", parts);
    }

    void BuildUI()
    {
        EnsureEventSystem();
        RectTransform canvas = CreateCanvas(transform, "Phone UI", 10);
        var scaler = canvas.GetComponent<CanvasScaler>();
        bool portrait = Screen.height > Screen.width;
        scaler.referenceResolution = portrait ? new Vector2(1080f, 1920f) : new Vector2(1920f, 1080f);
        scaler.matchWidthOrHeight = portrait ? 0f : 0.5f;

        focusTint = MakeImage(canvas, "Focus Tint", new Color(0.2f, 0.85f, 0.9f, 0f));
        focusTint.rectTransform.Stretch();
        focusTint.raycastTarget = false;
        flash = MakeImage(canvas, "Hit Flash", new Color(0.95f, 0.2f, 0.25f, 0f));
        flash.rectTransform.Stretch();
        flash.raycastTarget = false;

        // Everything else stays inside the safe area (notches, rounded corners)
        safe = MakeRect("Safe Area", canvas);
        Rect sa = Screen.safeArea;
        safe.anchorMin = new Vector2(sa.xMin / Screen.width, sa.yMin / Screen.height);
        safe.anchorMax = new Vector2(sa.xMax / Screen.width, sa.yMax / Screen.height);
        safe.offsetMin = safe.offsetMax = Vector2.zero;

        BuildHud();
        BuildTitle();
        BuildPause();
        BuildOffer();
        BuildResult();
        hud.gameObject.SetActive(false);
        RefreshTitleInfo();
    }

    void BuildHud()
    {
        hud = MakeRect("HUD", safe).Stretch();

        RectTransform card = Panel(hud, "Score", PanelSoft).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(24f, -24f), new Vector2(470f, 150f));
        scoreText = MakeText(card, "Score", "0", 66f, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        scoreText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -10f), new Vector2(330f, 80f));
        multText = MakeText(card, "Mult", "x1", 50f, TextMuted, TextAlignmentOptions.Right, FontStyles.Bold);
        multText.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-18f, -14f), new Vector2(120f, 70f));
        distanceText = MakeText(card, "Distance", "", 26f, TextMuted);
        distanceText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 12f), new Vector2(440f, 40f));

        RectTransform coinCard = Panel(hud, "Coins", PanelSoft).rectTransform
            .Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -24f), new Vector2(290f, 100f));
        Coin(coinCard, 56f).Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(18f, 0f), new Vector2(56f, 56f));
        coinText = MakeText(coinCard, "Coins", "0", 56f, Gold, TextAlignmentOptions.Left, FontStyles.Bold);
        coinText.rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(88f, 0f), new Vector2(190f, 80f));
        bestText = MakeText(hud, "Best", $"Best {Data.bestRunScore:N0}", 26f, TextMuted, TextAlignmentOptions.Right);
        bestText.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -130f), new Vector2(300f, 40f));
        Button pause = MakeButton(hud, "Pause", "II", Card, TextMain, () => SetPaused(!paused), 40f);
        ((RectTransform)pause.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-24f, -180f), new Vector2(100f, 100f));

        powerText = MakeText(hud, "Power-ups", "", 30f, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        powerText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(30f, -186f), new Vector2(700f, 50f));
        powerText.outlineWidth = 0.2f;
        powerText.outlineColor = new Color32(0, 0, 0, 170);

        gateCard = Panel(hud, "Gate", new Color(0.05f, 0.25f, 0.3f, 0.88f)).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -300f), new Vector2(880f, 90f));
        gateLabel = MakeText(gateCard, "Text", "", 40f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        gateLabel.rectTransform.Stretch(12f, 12f, 0f, 0f);
        gateCard.gameObject.SetActive(false);

        Image barBg = Panel(hud, "Focus Meter", PanelSoft);
        barBg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(40f, 24f + BannerSpace), new Vector2(620f, 84f));
        barBg.gameObject.AddComponent<Button>().onClick.AddListener(StartFocus);
        focusFill = MakeImage(barBg.transform, "Fill", Teal, Rounded);
        focusFill.type = Image.Type.Filled;
        focusFill.fillMethod = Image.FillMethod.Horizontal;
        focusFill.fillAmount = 0f;
        focusFill.rectTransform.Stretch(10f, 10f, 44f, 10f);
        focusFill.raycastTarget = false;
        focusLabel = MakeText(barBg.transform, "Label", "", 26f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        focusLabel.rectTransform.Stretch(10f, 10f, 4f, 38f);
        focusLabel.raycastTarget = false;

        shieldIcon = MakeImage(hud, "Shield", Teal, Circle);
        shieldIcon.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-340f, 34f + BannerSpace), new Vector2(70f, 70f));
        TextMeshProUGUI s = MakeText(shieldIcon.transform, "S", "S", 38f, TextDark, TextAlignmentOptions.Center, FontStyles.Bold);
        s.rectTransform.Stretch();
    }

    RectTransform Window(string name, Vector2 size)
    {
        Image w = Panel(safe, name, PanelBg);
        w.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, BannerSpace * 0.5f), size);
        w.gameObject.AddComponent<UIPop>();
        return w.rectTransform;
    }

    static TextMeshProUGUI Title(RectTransform parent, string text, float size, float y)
    {
        TextMeshProUGUI t = MakeText(parent, "Title", text, size, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        t.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(parent.sizeDelta.x - 60f, size * 1.4f));
        return t;
    }

    static Button WideButton(RectTransform parent, string label, Color bg, Color fg, UnityEngine.Events.UnityAction action, float y, float height = 110f, float size = 38f)
    {
        Button b = MakeButton(parent, label, label, bg, fg, action, size);
        ((RectTransform)b.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, y), new Vector2(parent.sizeDelta.x - 120f, height));
        return b;
    }

    void OutfitRow(RectTransform parent, float y)
    {
        float w = parent.sizeDelta.x - 120f;
        Button name = MakeButton(parent, "Outfit", "", Card, TextMain, () => NextOutfit(1), 32f);
        ((RectTransform)name.transform).Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(-w / 2f, y), new Vector2(w * 0.6f - 10f, 90f));
        outfitNameLabels.Add(name.GetComponentInChildren<TextMeshProUGUI>());
        Button act = MakeButton(parent, "Wear", "", TealDark, TextMain, OutfitAction, 32f);
        ((RectTransform)act.transform).Place(new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(w / 2f, y), new Vector2(w * 0.4f, 90f));
        outfitActionLabels.Add(act.GetComponentInChildren<TextMeshProUGUI>());
    }

    void BuildTitle()
    {
        RectTransform w = Window("Title", new Vector2(900f, 880f));
        TextMeshProUGUI t = Title(w, "FOCUS RUN", 110f, -50f);
        t.color = Accent;
        TextMeshProUGUI sub = MakeText(w, "Sub", "Dodge the distractions. Solve the gates.", 32f, TextMuted, TextAlignmentOptions.Center);
        sub.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -210f), new Vector2(840f, 50f));
        titleInfo = MakeText(w, "Info", "", 40f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        titleInfo.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -290f), new Vector2(840f, 120f));
        OutfitRow(w, 220f);
        WideButton(w, "TAP TO RUN", Accent, TextDark, Play, 50f, 140f, 56f);
        titleWindow = w.gameObject;
    }

    void BuildPause()
    {
        RectTransform w = Window("Paused", new Vector2(820f, 860f));
        Title(w, "Paused", 80f, -40f);
        WideButton(w, "Resume", Accent, TextDark, () => SetPaused(false), 570f);
        WideButton(w, "Restart", Card, TextMain, Restart, 440f);
        Button motion = null;
        motion = WideButton(w, RunnerCamera.MotionLabel, Card, TextMain,
            () => motion.GetComponentInChildren<TextMeshProUGUI>().text = RunnerCamera.ToggleMotion(), 315f, 90f, 32f);
        OutfitRow(w, 210f);
        adsStatus = MakeText(w, "Ads", "", 20f, TextMuted, TextAlignmentOptions.Center);
        adsStatus.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 40f), new Vector2(760f, 120f));
        pauseWindow = w.gameObject;
        pauseWindow.SetActive(false);
    }

    void BuildOffer()
    {
        RectTransform w = Window("Offer", new Vector2(900f, 820f));
        Title(w, "Keep going?", 84f, -40f);
        offerBody = MakeText(w, "Body", "", 36f, TextMain, TextAlignmentOptions.Center);
        offerBody.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -170f), new Vector2(820f, 140f));
        offerCountdown = MakeText(w, "Countdown", "", 70f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        offerCountdown.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -330f), new Vector2(200f, 90f));
        WideButton(w, "2x COINS + CONTINUE", Gold, TextDark, AcceptOffer, 190f, 150f, 48f);
        WideButton(w, "No thanks", Card, TextMuted, DeclineOffer, 50f, 100f, 34f);
        offerWindow = w.gameObject;
        offerWindow.SetActive(false);
    }

    void BuildResult()
    {
        RectTransform w = Window("Result", new Vector2(940f, 1100f));
        resultTitle = Title(w, "", 60f, -40f);
        resultBody = MakeText(w, "Body", "", 40f, TextMain, TextAlignmentOptions.Center);
        resultBody.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -140f), new Vector2(880f, 470f));
        OutfitRow(w, 220f);
        WideButton(w, "RUN AGAIN", Accent, TextDark, Restart, 50f, 140f, 54f);
        resultWindow = w.gameObject;
        resultWindow.SetActive(false);
    }

    IEnumerator Flash()
    {
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / 0.5f)
        {
            flash.color = new Color(0.95f, 0.2f, 0.25f, 0.4f * (1f - t));
            yield return null;
        }
        flash.color = new Color(0.95f, 0.2f, 0.25f, 0f);
    }

    IEnumerator Banner(string text, float duration, float size, float y, Color? color = null)
    {
        TextMeshProUGUI banner = MakeText(safe, "Banner", text, size, color ?? TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        banner.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(1000f, size * 2.6f));
        banner.outlineWidth = 0.2f;
        banner.outlineColor = new Color32(0, 0, 0, 170);
        banner.raycastTarget = false;
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime / duration)
        {
            banner.alpha = t < 0.75f ? 1f : 1f - (t - 0.75f) / 0.25f;
            banner.rectTransform.localScale = Vector3.one * (1f + t * 0.08f);
            yield return null;
        }
        Destroy(banner.gameObject);
    }
}
