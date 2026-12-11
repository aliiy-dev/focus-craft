using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
using static UIFactory;

/// <summary>
/// Break Run: an endless three-lane run through the park (the docx "Obstacle Dodge", grown up).
/// One hit ends the run unless you carry a Focus Shield. Score grows with distance times the
/// multiplier from Focus Gates; Focus Time (charged by coins, close calls and right answers)
/// slows the world and pulls coins in.
///
///   score      += Δdistance · multiplier   (+50·m per close call, +200·m per right gate)
///   multiplier  = 1 + right gates in a row   (max 5)
///   focus meter += 3 % per coin, 10 % per close call, 35 % per right gate
/// </summary>
public class BreakRunManager : MonoBehaviour
{
    [SerializeField] RunnerTrack track;
    [SerializeField] RunnerCamera chaseCamera;

    const float FocusDuration = 5f, FocusTimeScale = 0.6f;
    const float InterstitialGap = 30f;   // at most one full-screen ad every 30 s
    static float lastInterstitial = -999f;

    /// <summary>True in a build without the room scene (a runner-only phone build).</summary>
    static bool RunnerOnly => SceneUtility.GetBuildIndexByScenePath("Assets/Scenes/MainScene.unity") < 0;
    /// <summary>Space kept free at the bottom for the banner on phones (canvas units).</summary>
    static float BannerSpace => Application.isMobilePlatform ? 150f : 0f;

    TextMeshProUGUI adsStatus;
    const int MaxMultiplier = 5;

    RunnerPlayer runner;
    Scorer scorer;
    bool hasToken, onBreak, dead, paused, started;
    bool continueUsed, doubled, finalized;
    int earnedCoins, earnedXp;
    RunObstacle lastHit;
    float score, focusMeter, focusLeft, invulnerable;
    int coins, multiplier = 1, closeCalls, gatesRight;
    bool shield;
    string gateText = "";

    TextMeshProUGUI scoreText, distanceText, multText, coinText, bestText, gateLabel, focusLabel;
    Image focusFill, shieldIcon, focusTint, flash;
    RectTransform hud, gateCard;
    GameObject pauseWindow, resultWindow, continueWindow;
    TextMeshProUGUI continueTitle, continueBody, continueCountdown, noThanksLabel, doubleLabel;
    Button doubleButton;
    bool continueOffered, adBoardOffer;
    float continueTimer;
    TextMeshProUGUI resultTitle, resultBody;
    TextMeshProUGUI[] skinLabels = new TextMeshProUGUI[2];
    RunnerSkin skin;

    void Start()
    {
        runner = RunnerPlayer.Instance;
        scorer = runner.GetComponent<Scorer>();
        skin = runner.GetComponent<RunnerSkin>();
        Mover.InputLocked = false;
        MouseLook.Locked = false;
        Time.timeScale = 1f;

        GameManager gm = GameManager.Instance;
        hasToken = gm.Data.breakRunTokens > 0;
        onBreak = FocusTimer.Instance != null && FocusTimer.Instance.IsOnBreak;
        shield = hasToken;   // a finished focus session gives the run a free shield

        track.Hit += OnHit;
        track.Coin += OnCoin;
        track.ShieldPicked += OnShield;
        track.NearMiss += OnNearMiss;
        track.GatePassed += OnGate;
        track.GateAhead += q => { gateText = q; };
        RunnerEvents.FocusRequested += StartFocus;
        RunnerEvents.WallBumped += OnWallBump;

        BuildUI();
        ApplySkin(0);
        if (AdsManager.Instance != null) AdsManager.Instance.SetBanner(true);
        StartCoroutine(Countdown());
    }

    void OnDestroy()
    {
        Time.timeScale = 1f;
        RunnerEvents.FocusRequested -= StartFocus;
        RunnerEvents.WallBumped -= OnWallBump;
    }

    IEnumerator Countdown()
    {
        bool touch = Application.isMobilePlatform || Input.touchSupported;
        string controls = touch
            ? "Swipe left / right / up / down  ·  double tap = Focus Time"
            : "A D  lanes   ·   W / Space  jump   ·   S  roll   ·   F  Focus Time   ·   Esc  pause";
        StartCoroutine(Banner(controls, 3.4f, 34f, -40f));
        if (shield) StartCoroutine(Banner("Focus session bonus: you start with a Shield!", 3.4f, 30f, -110f, Teal));
        foreach (string s in new[] { "3", "2", "1" })
        {
            StartCoroutine(Banner(s, 0.9f, 120f, 120f));
            SoundFX.Click();
            yield return new WaitForSeconds(0.9f);
        }
        StartCoroutine(Banner("RUN!", 0.9f, 120f, 120f, Accent));
        SoundFX.Start();
        runner.Running = true;
        started = true;
    }

    void Update()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = dead || paused || !Application.isFocused;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            if (continueOffered) DeclineContinue();
            else if (dead) { if (finalized) { if (RunnerOnly) Restart(); else BackToRoom(); } }
            else SetPaused(!paused);
        }
        if (Input.GetKeyDown(KeyCode.R) && ((dead && !continueOffered) || paused)) Restart();
        if (Input.GetKeyDown(KeyCode.F) || Input.GetKeyDown(KeyCode.LeftShift)) StartFocus();
        if (continueOffered && !adBoardOffer)
        {
            continueTimer -= Time.unscaledDeltaTime;
            continueCountdown.text = Mathf.CeilToInt(Mathf.Max(0f, continueTimer)).ToString();
            if (continueTimer <= 0f) DeclineContinue();
        }
        if (dead || paused || !started) return;

        float dt = Time.deltaTime;
        score += runner.Speed * dt * multiplier;
        invulnerable -= dt;

        if (focusLeft > 0f)
        {
            focusLeft -= Time.unscaledDeltaTime;
            if (focusLeft <= 0f) EndFocus();
        }
        RefreshHud();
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
        if (o.Kind == ObstacleKind.AdBoard)
        {
            // An ad board: watch the ad to keep running, or start over (a shield does not help here)
            dead = true;
            runner.Running = false;
            EndFocus();
            Time.timeScale = 1f;   // EndFocus leaves the slow motion on once dead is set
            lastHit = o;
            chaseCamera.Shake(0.5f);
            SoundFX.Hit();
            OfferContinue(true);
            return;
        }
        if (shield)
        {
            shield = false;
            invulnerable = 1.2f;
            track.Shatter(o);
            chaseCamera.Shake(0.6f);
            SoundFX.Unlock();
            StartCoroutine(Banner("Shield broke!  Careful now", 1.4f, 52f, 120f, Teal));
            return;
        }
        ObjectHit hit = o.GetComponent<ObjectHit>();
        if (hit != null)
        {
            hit.MarkHit();
            if (scorer != null) scorer.Register(hit);
        }
        Die(o);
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
        StartCoroutine(Banner("Focus Shield!  One hit is forgiven", 1.4f, 52f, 120f, Teal));
    }

    void OnNearMiss()
    {
        closeCalls++;
        score += 50 * multiplier;
        focusMeter = Mathf.Min(1f, focusMeter + 0.1f);
        StartCoroutine(Banner($"Close call!  +{50 * multiplier}", 0.8f, 40f, 60f, Gold));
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
            StartCoroutine(Banner($"Correct!  Multiplier x{multiplier}", 1.4f, 60f, 120f, Success));
        }
        else
        {
            multiplier = 1;
            SoundFX.Error();
            StartCoroutine(Banner($"Wrong lane ({solution}).  Multiplier x1", 1.6f, 46f, 120f, Danger));
        }
    }

    void OnWallBump() => chaseCamera.Shake(0.15f);

    // =====================================================================
    //  Focus Time (ability)
    // =====================================================================

    void StartFocus()
    {
        if (dead || paused || !started || focusLeft > 0f || focusMeter < 1f) return;
        focusMeter = 0f;
        focusLeft = FocusDuration;
        Time.timeScale = FocusTimeScale;
        track.MagnetRadius = 5f;
        SoundFX.Chime();
        StartCoroutine(Banner("FOCUS TIME", 1.2f, 70f, 120f, Teal));
    }

    void EndFocus()
    {
        focusLeft = 0f;
        if (!paused && !dead) Time.timeScale = 1f;
        track.MagnetRadius = 0f;
    }

    // =====================================================================
    //  End of the run
    // =====================================================================

    void Die(RunObstacle o)
    {
        dead = true;
        runner.Running = false;
        EndFocus();
        Time.timeScale = 1f;
        chaseCamera.Shake(1f);
        SoundFX.Hit();
        StartCoroutine(Flash());
        lastHit = o;
        StartCoroutine(AfterDeath());
    }

    IEnumerator AfterDeath()
    {
        yield return new WaitForSeconds(0.9f);
        AdsManager ads = AdsManager.Instance;
        if (ads != null && Time.unscaledTime - lastInterstitial > InterstitialGap)
        {
            lastInterstitial = Time.unscaledTime;
            bool closed = false;
            ads.ShowInterstitial(() => closed = true);
            while (!closed) yield return null;
        }
        bool canAd = ads != null && ads.CanShowRewarded;
        if (!continueUsed && canAd) OfferContinue(false);
        else FinishRun();
    }

    // ---------------------------------------------------------------- ads: continue and double

    /// <summary>Shows "watch an ad to continue". After a normal hit the offer runs out in 7 s;
    /// after an ad board the choice is "watch" or "start over".</summary>
    void OfferContinue(bool fromAdBoard)
    {
        adBoardOffer = fromAdBoard;
        continueOffered = true;
        continueTimer = 7f;
        bool canAd = AdsManager.Instance != null && AdsManager.Instance.CanShowRewarded;
        continueTitle.text = fromAdBoard ? "You ran into an ad!" : "Keep running?";
        continueBody.text = fromAdBoard
            ? "Watch the ad to keep your run, or start over."
            : $"Watch a short ad and continue from {Mathf.RoundToInt(runner.Distance)} m  (once per run).";
        noThanksLabel.text = fromAdBoard ? "Start over" : "No thanks";
        continueCountdown.text = "";
        continueWindow.SetActive(true);
        hud.gameObject.SetActive(false);
        if (!canAd) continueBody.text = "No ad is available right now.";
    }

    public void WatchAdToContinue()
    {
        if (!continueOffered) return;
        continueOffered = false;
        continueWindow.SetActive(false);
        AdsManager.Instance.ShowRewarded(ok =>
        {
            if (ok) Revive();
            else if (adBoardOffer) Restart();
            else FinishRun();
        });
    }

    public void DeclineContinue()
    {
        if (!continueOffered) return;
        continueOffered = false;
        continueWindow.SetActive(false);
        if (adBoardOffer) Restart();
        else FinishRun();
    }

    void Revive()
    {
        if (!adBoardOffer) continueUsed = true;
        if (lastHit != null) track.Shatter(lastHit);
        track.ClearAhead(18f);
        dead = false;
        invulnerable = 2f;
        hud.gameObject.SetActive(true);
        runner.Running = true;
        SoundFX.Start();
        StartCoroutine(Banner("Back in focus!", 1.2f, 70f, 120f, Teal));
    }

    public void WatchAdToDouble()
    {
        if (doubled || !finalized || AdsManager.Instance == null || !AdsManager.Instance.CanShowRewarded) return;
        doubleButton.interactable = false;
        AdsManager.Instance.ShowRewarded(ok =>
        {
            if (!ok)
            {
                doubleButton.interactable = true;
                return;
            }
            doubled = true;
            GameManager.Instance.AddReward(earnedCoins, earnedXp, "Ad bonus: rewards doubled!");
            GameManager.Instance.Save();
            doubleLabel.text = earnedCoins > 0 ? $"Doubled!  +{earnedCoins} coins  +{earnedXp} XP" : $"Doubled!  +{earnedXp} XP";
            SoundFX.LevelUp();
        });
    }

    void FinishRun()
    {
        if (finalized) return;
        finalized = true;
        RunObstacle o = lastHit;
        GameManager gm = GameManager.Instance;
        int finalScore = Mathf.RoundToInt(score);
        int meters = Mathf.RoundToInt(runner.Distance);
        bool best = finalScore > gm.Data.bestRunScore;
        if (best) gm.Data.bestRunScore = finalScore;
        gm.Data.bestRunDistance = Mathf.Max(gm.Data.bestRunDistance, meters);

        string reward;
        int xp = Progression.RunXp(runner.Distance) * (onBreak ? 2 : 1);
        if (hasToken)
        {
            gm.Data.breakRunTokens--;
            int earned = Progression.RunCoins(coins) * (onBreak ? 2 : 1);
            earnedCoins = earned;
            gm.AddReward(earned, xp, "Break Run!");
            reward = $"+{earned} coins  +{xp} XP{(onBreak ? "  (x2 break bonus)" : "")}\n" +
                     $"<size=80%>coins = min(80, 5 + {coins}/4)   ·   XP = 10 + min(60, {meters}/25)</size>";
        }
        else
        {
            gm.AddReward(0, xp, null);
            reward = RunnerOnly ? $"+{xp} XP"
                : $"Practice run: +{xp} XP\n<size=80%>Finish a focus session to earn a break token (coins + a free shield)</size>";
        }
        earnedXp = xp;
        gm.QuestEvent("breakrun");
        gm.CheckAchievements();
        gm.Save();

        bool canAd = AdsManager.Instance != null && AdsManager.Instance.CanShowRewarded;
        doubleButton.gameObject.SetActive(canAd);
        doubleButton.interactable = true;
        doubleLabel.text = earnedCoins > 0 ? $"Watch ad:  2x  (+{earnedCoins} coins, +{earnedXp} XP)" : $"Watch ad:  2x XP  (+{earnedXp})";

        ShowResult("Distracted by " + o.DisplayName + "!",
            $"Score <b>{finalScore}</b>{(best ? "  <color=#FFD24D>NEW BEST!</color>" : "")}   ·   {meters} m   ·   {coins} coins\n" +
            $"Close calls {closeCalls}   ·   Gates solved {gatesRight}\n" +
            $"<color=#FFD24D>{reward}</color>\n<color=#A8AFCC>Tip: {o.Tip}</color>");
    }

    void SetPaused(bool on)
    {
        if (!started) return;
        paused = on;
        pauseWindow.SetActive(on);
        if (on && adsStatus != null && AdsManager.Instance != null) adsStatus.text = "Ads: " + AdsManager.Instance.Status;
        Time.timeScale = on ? 0f : focusLeft > 0f ? FocusTimeScale : 1f;
    }

    /// <summary>Switches the runner's outfit (step 0 = just apply the saved one).</summary>
    void ApplySkin(int step)
    {
        GameManager gm = GameManager.Instance;
        int count = RunnerSkin.Outfits.Length;
        gm.Data.runnerSkin = ((gm.Data.runnerSkin + step) % count + count) % count;
        if (skin != null) skin.Apply(gm.Data.runnerSkin);
        foreach (TextMeshProUGUI l in skinLabels)
            if (l != null) l.text = "Outfit: " + RunnerSkin.Outfits[gm.Data.runnerSkin].name + "  >";
        if (step != 0)
        {
            SoundFX.Click();
            gm.Save();
        }
    }

    public void Restart()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().name);
    }

    public void BackToRoom()
    {
        Time.timeScale = 1f;
        SceneManager.LoadScene("MainScene");
    }

    // =====================================================================
    //  Interface
    // =====================================================================

    void RefreshHud()
    {
        scoreText.text = Mathf.RoundToInt(score).ToString("N0");
        distanceText.text = $"{Mathf.RoundToInt(runner.Distance)} m   ·   {runner.Speed * 3.6f:0} km/h";
        multText.text = "x" + multiplier;
        multText.color = multiplier > 1 ? Gold : TextMuted;
        coinText.text = coins.ToString();
        focusFill.fillAmount = focusLeft > 0f ? focusLeft / FocusDuration : focusMeter;
        focusFill.color = focusLeft > 0f || focusMeter >= 1f ? Teal : new Color(Teal.r, Teal.g, Teal.b, 0.55f);
        bool touch = Application.isMobilePlatform || Input.touchSupported;
        focusLabel.text = focusLeft > 0f ? "FOCUS TIME" : focusMeter >= 1f ? (touch ? "FOCUS READY - tap here" : "FOCUS READY - press F") : "Focus meter";
        if (shieldIcon.gameObject.activeSelf != shield) shieldIcon.gameObject.SetActive(shield);   // hides the "S" label too
        focusTint.color = new Color(0.2f, 0.85f, 0.9f, focusLeft > 0f ? 0.12f : 0f);
        gateCard.gameObject.SetActive(gateText.Length > 0);
        gateLabel.text = "FOCUS GATE:   " + gateText;
    }

    void BuildUI()
    {
        EnsureEventSystem();
        RectTransform root = CreateCanvas(transform, "Break Run UI", 10);
        focusTint = MakeImage(root, "Focus Tint", new Color(0.2f, 0.85f, 0.9f, 0f));
        focusTint.rectTransform.Stretch();
        focusTint.raycastTarget = false;
        hud = MakeRect("HUD", root).Stretch();

        // Score card
        RectTransform card = Panel(hud, "Score", PanelSoft).rectTransform
            .Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(28f, -28f), new Vector2(420f, 128f));
        scoreText = MakeText(card, "Score", "0", 54f, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        scoreText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(22f, -8f), new Vector2(300f, 66f));
        multText = MakeText(card, "Mult", "x1", 44f, TextMuted, TextAlignmentOptions.Right, FontStyles.Bold);
        multText.rectTransform.Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-20f, -12f), new Vector2(110f, 60f));
        distanceText = MakeText(card, "Distance", "", 22f, TextMuted);
        distanceText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(22f, 12f), new Vector2(380f, 34f));

        // Coins and best
        RectTransform coinCard = Panel(hud, "Coins", PanelSoft).rectTransform
            .Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-28f, -28f), new Vector2(250f, 128f));
        Coin(coinCard, 44f).Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(20f, -18f), new Vector2(44f, 44f));
        coinText = MakeText(coinCard, "Coins", "0", 46f, Gold, TextAlignmentOptions.Left, FontStyles.Bold);
        coinText.rectTransform.Place(new Vector2(0f, 1f), new Vector2(0f, 1f), new Vector2(76f, -10f), new Vector2(160f, 60f));
        bestText = MakeText(coinCard, "Best", $"Best {GameManager.Instance.Data.bestRunScore:N0}", 21f, TextMuted);
        bestText.rectTransform.Place(new Vector2(0f, 0f), new Vector2(0f, 0f), new Vector2(20f, 12f), new Vector2(220f, 34f));
        Button pause = MakeButton(hud, "Pause", "II", Card, TextMain, () => SetPaused(!paused), 30f);
        ((RectTransform)pause.transform).Place(new Vector2(1f, 1f), new Vector2(1f, 1f), new Vector2(-292f, -28f), new Vector2(76f, 76f));

        // Focus Gate question
        gateCard = Panel(hud, "Gate", new Color(0.05f, 0.25f, 0.3f, 0.85f)).rectTransform
            .Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -28f), new Vector2(760f, 70f));
        gateLabel = MakeText(gateCard, "Text", "", 30f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        gateLabel.rectTransform.Stretch(12f, 12f, 0f, 0f);
        gateCard.gameObject.SetActive(false);

        // Focus meter (also a button on phones)
        Image barBg = Panel(hud, "Focus Meter", PanelSoft);
        barBg.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 30f + BannerSpace), new Vector2(560f, 74f));
        barBg.gameObject.AddComponent<Button>().onClick.AddListener(StartFocus);
        focusFill = MakeImage(barBg.transform, "Fill", Teal, Rounded);
        focusFill.type = Image.Type.Filled;
        focusFill.fillMethod = Image.FillMethod.Horizontal;
        focusFill.fillAmount = 0f;
        focusFill.rectTransform.Stretch(10f, 10f, 40f, 10f);
        focusFill.raycastTarget = false;
        focusLabel = MakeText(barBg.transform, "Label", "", 22f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        focusLabel.rectTransform.Stretch(10f, 10f, 4f, 34f);
        focusLabel.raycastTarget = false;

        shieldIcon = MakeImage(hud, "Shield", Teal, Circle);
        shieldIcon.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(-330f, 37f + BannerSpace), new Vector2(60f, 60f));
        TextMeshProUGUI s = MakeText(shieldIcon.transform, "S", "S", 32f, TextDark, TextAlignmentOptions.Center, FontStyles.Bold);
        s.rectTransform.Stretch();

        flash = MakeImage(root, "Hit Flash", new Color(0.95f, 0.2f, 0.25f, 0f));
        flash.rectTransform.Stretch();
        flash.raycastTarget = false;

        // Pause window
        Image pw = Panel(root, "Paused", PanelBg);
        pw.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(560f, 595f));
        TextMeshProUGUI pt = MakeText(pw.transform, "Title", "Paused", 56f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        pt.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -30f), new Vector2(500f, 70f));
        MenuButton(pw.transform, "Resume", Accent, TextDark, () => SetPaused(false), -130f);
        MenuButton(pw.transform, "Restart (R)", Card, TextMain, Restart, -220f);
        if (!RunnerOnly) MenuButton(pw.transform, "Back to Room", Card, TextMain, BackToRoom, -310f);
        adsStatus = MakeText(pw.transform, "Ads", "", 16f, TextMuted, TextAlignmentOptions.Center);
        adsStatus.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 8f), new Vector2(540f, 40f));
        skinLabels[0] = MenuButton(pw.transform, "Outfit", TealDark, TextMain, () => ApplySkin(1), -400f);
        TextMeshProUGUI motion = null;
        motion = MenuButton(pw.transform, RunnerCamera.MotionLabel, Card, TextMain,
            () => motion.text = RunnerCamera.ToggleMotion(), -490f);
        pauseWindow = pw.gameObject;
        pauseWindow.SetActive(false);

        // Result window
        Image win = Panel(root, "Result", PanelBg);
        win.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(900f, 560f));
        resultTitle = MakeText(win.transform, "Title", "", 50f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        resultTitle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -32f), new Vector2(840f, 70f));
        resultBody = MakeText(win.transform, "Body", "", 26f, TextMain, TextAlignmentOptions.Center);
        resultBody.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -104f), new Vector2(840f, 260f));
        Button again = MakeButton(win.transform, "Again", "Run Again (R)", Accent, TextDark, Restart, 26f);
        ((RectTransform)again.transform).Place(new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 36f), new Vector2(330f, 78f));
        if (RunnerOnly) ((RectTransform)again.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 36f), new Vector2(420f, 78f));
        else
        {
            Button back = MakeButton(win.transform, "Back", "Back to Room (Esc)", Card, TextMain, BackToRoom, 26f);
            ((RectTransform)back.transform).Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 36f), new Vector2(330f, 78f));
        }
        Button outfit = MakeButton(win.transform, "Outfit", "Outfit", TealDark, TextMain, () => ApplySkin(1), 22f);
        ((RectTransform)outfit.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 128f), new Vector2(300f, 52f));
        skinLabels[1] = outfit.GetComponentInChildren<TextMeshProUGUI>();
        doubleButton = MakeButton(win.transform, "Double", "Watch ad: 2x", Gold, TextDark, WatchAdToDouble, 22f);
        ((RectTransform)doubleButton.transform).Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 190f), new Vector2(520f, 56f));
        doubleLabel = doubleButton.GetComponentInChildren<TextMeshProUGUI>();
        doubleButton.gameObject.SetActive(false);
        win.gameObject.AddComponent<UIPop>();
        resultWindow = win.gameObject;
        resultWindow.SetActive(false);

        // "Watch an ad to continue" window
        Image cw = Panel(root, "Continue", PanelBg);
        cw.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(780f, 440f));
        continueTitle = MakeText(cw.transform, "Title", "", 52f, TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        continueTitle.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -34f), new Vector2(720f, 70f));
        continueBody = MakeText(cw.transform, "Body", "", 27f, TextMuted, TextAlignmentOptions.Center);
        continueBody.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -116f), new Vector2(700f, 90f));
        continueCountdown = MakeText(cw.transform, "Countdown", "", 44f, Gold, TextAlignmentOptions.Center, FontStyles.Bold);
        continueCountdown.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -200f), new Vector2(200f, 60f));
        Button watch = MakeButton(cw.transform, "Watch", "Watch ad & continue", Gold, TextDark, WatchAdToContinue, 26f);
        ((RectTransform)watch.transform).Place(new Vector2(0.5f, 0f), new Vector2(1f, 0f), new Vector2(-10f, 36f), new Vector2(340f, 80f));
        Button no = MakeButton(cw.transform, "No", "No thanks", Card, TextMain, DeclineContinue, 26f);
        ((RectTransform)no.transform).Place(new Vector2(0.5f, 0f), new Vector2(0f, 0f), new Vector2(10f, 36f), new Vector2(300f, 80f));
        noThanksLabel = no.GetComponentInChildren<TextMeshProUGUI>();
        cw.gameObject.AddComponent<UIPop>();
        continueWindow = cw.gameObject;
        continueWindow.SetActive(false);
    }

    static TextMeshProUGUI MenuButton(Transform parent, string label, Color bg, Color fg, UnityEngine.Events.UnityAction action, float y)
    {
        Button b = MakeButton(parent, label, label, bg, fg, action, 28f);
        ((RectTransform)b.transform).Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, y), new Vector2(380f, 74f));
        return b.GetComponentInChildren<TextMeshProUGUI>();
    }

    void ShowResult(string title, string body)
    {
        resultTitle.text = title;
        resultBody.text = body;
        resultWindow.SetActive(true);
        hud.gameObject.SetActive(false);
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
        TextMeshProUGUI banner = MakeText(hud, "Banner", text, size, color ?? TextMain, TextAlignmentOptions.Center, FontStyles.Bold);
        banner.rectTransform.Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0f, y), new Vector2(1500f, size * 1.4f));
        banner.outlineWidth = 0.2f;
        banner.outlineColor = new Color32(0, 0, 0, 160);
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
