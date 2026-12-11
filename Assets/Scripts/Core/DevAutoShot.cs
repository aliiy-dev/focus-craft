using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Developer tool: start the built game with "-autoshot &lt;folder&gt;" and it plays through
/// the main screens by itself, saves screenshots, and quits. Uses a separate save file.
/// </summary>
public class DevAutoShot : MonoBehaviour
{
    public static bool Enabled => Array.IndexOf(Environment.GetCommandLineArgs(), "-autoshot") >= 0;

    string folder;

    public static void TryStart(GameObject host)
    {
        if (Enabled) host.AddComponent<DevAutoShot>();
    }

    void Start()
    {
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-autoshot");
        folder = i + 1 < args.Length ? args[i + 1] : Application.persistentDataPath;
        Directory.CreateDirectory(folder);
        StartCoroutine(Run());
    }

    IEnumerator Shot(string name)
    {
        yield return new WaitForEndOfFrame();
        ScreenCapture.CaptureScreenshot(Path.Combine(folder, name + ".png"));
        yield return null;
        yield return null;
        Debug.Log("[AutoShot] saved " + name);
    }

    static void Place(Vector3 position, float yaw, float pitch)
    {
        GameObject player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        var rb = player.GetComponent<Rigidbody>();
        rb.position = position;
        rb.rotation = Quaternion.Euler(0f, yaw, 0f);
        player.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f));
        MouseLook look = player.GetComponentInChildren<MouseLook>();
        if (look != null) look.Pitch = pitch;
    }

    IEnumerator Run()
    {
        // The phone game (PhoneRun scene) takes its own screenshots in PhoneRunManager
        if (SceneManager.GetActiveScene().name != "MainScene") yield break;
        yield return new WaitForSeconds(3f);
        yield return Shot("01_title");

        UIManager ui = UIManager.Instance;
        GameManager gm = GameManager.Instance;
        RoomManager room = RoomManager.Instance;
        ui.StartGame();
        yield return new WaitForSeconds(1.5f);
        yield return Shot("02_room_start");

        // Build Mode: overview, then a full living room template with a style
        BuildMode.Instance.Enter();
        yield return new WaitForSeconds(1.5f);
        yield return Shot("03_build_overview");
        room.ApplyLayoutTemplate(2);
        yield return new WaitForSeconds(1f);
        yield return Shot("04_build_living_template");
        BuildMode.Instance.BeginPlace("armchair");
        yield return new WaitForSeconds(1f);
        yield return Shot("05_build_placing");
        BuildMode.Instance.CancelPlacement();
        foreach (PlaceableItem it in room.Items)
        {
            if (it.CatalogId == "sofa")
            {
                BuildMode.Instance.Select(it);
                BuildMode.Instance.Paint("#4F7CAC");
                break;
            }
        }
        yield return new WaitForSeconds(1f);
        yield return Shot("06_build_selected_painted");
        BuildMode.Instance.Exit();

        Place(new Vector3(-2.2f, 0f, -1.7f), 40f, 8f);
        yield return new WaitForSeconds(1.5f);
        yield return Shot("07_room_living");

        Place(new Vector3(2.1f, 0f, 1.5f), 225f, 10f);
        yield return new WaitForSeconds(1f);
        yield return Shot("08_room_desk_view");

        gm.AddTask("Finish math homework");
        gm.AddTask("Write the project report");
        gm.AddTask("Read 20 pages of a book");
        gm.Data.tasks[0].focusMinutes = 50;
        gm.Data.tasks[0].pomodoros = 2;
        gm.CompleteTask(gm.Data.tasks[0].id);
        gm.SetActiveTask(gm.Data.tasks[1].id);
        ui.Open(PanelType.Tasks);
        yield return new WaitForSeconds(1.5f);
        yield return Shot("09_tasks_panel");

        FocusTimer.Instance.StartFocus(25);
        FocusTimer.Instance.ToggleTestSpeed();
        ui.Open(PanelType.Focus);
        yield return new WaitForSeconds(3f);
        yield return Shot("10_focus_panel");
        ui.CloseAll();

        ui.Open(PanelType.Math);
        yield return new WaitForSeconds(0.5f);
        ui.SubmitMath(string.Join(", ", ui.CurrentProblem.Answers));
        yield return new WaitForSeconds(1f);
        yield return Shot("11_algebra_panel");

        ui.Open(PanelType.Stats);
        yield return new WaitForSeconds(1f);
        yield return Shot("12_stats_panel");
        ui.CloseAll();

        string[] styles = { "minimal", "retro", "cyber" };
        Place(new Vector3(-2.2f, 0f, -1.7f), 40f, 8f);
        for (int s = 0; s < styles.Length; s++)
        {
            foreach (StylePreset preset in RoomPresets.Styles)
                if (preset.id == styles[s]) room.ApplyStyle(preset);
            yield return new WaitForSeconds(1.5f);
            yield return Shot($"{13 + s}_style_{styles[s]}");
        }

        room.ApplyStyle(RoomPresets.Styles[0]);
        DeskMode.Instance.Enter();
        yield return new WaitForSeconds(2.5f);
        yield return Shot("16a_desk_mode_mini_window");
        DeskMode.Instance.Exit();
        yield return new WaitForSeconds(1.5f);

        // Break Run: the bot plays by itself (also a fairness test: it should survive a long time)
        RunnerPlayer.Autopilot = true;
        GameManager.Instance.Data.breakRunTokens = 1;
        SceneManager.LoadScene("BreakRun");
        yield return new WaitForSeconds(1.2f);

        // Close-up of the runner from the front in three outfits
        RunnerCamera chase = FindAnyObjectByType<RunnerCamera>();
        RunnerSkin outfit = RunnerPlayer.Instance.GetComponent<RunnerSkin>();
        chase.enabled = false;
        Camera cam = chase.GetComponent<Camera>();
        float fov = cam.fieldOfView;
        cam.fieldOfView = 35f;
        chase.transform.position = new Vector3(0.9f, 1.25f, 2.6f);
        chase.transform.LookAt(new Vector3(0f, 0.8f, 0f));
        for (int i = 0; i < 3; i++)
        {
            outfit.Apply(i * 2);
            yield return Shot($"16b_runner_outfit_{i}");
        }
        outfit.Apply(GameManager.Instance.Data.runnerSkin);
        cam.fieldOfView = fov;
        chase.enabled = true;
        yield return new WaitForSeconds(0.6f);
        yield return Shot("16_breakrun_countdown");
        yield return new WaitForSeconds(4f);
        yield return Shot("17_breakrun_running");
        RunnerPlayer runner = RunnerPlayer.Instance;
        float shotAt = 0f;
        int n = 0;
        while (runner != null && runner.Running && Time.timeSinceLevelLoad < 75f)
        {
            if (Time.timeSinceLevelLoad - shotAt > 9f && n < 5)
            {
                shotAt = Time.timeSinceLevelLoad;
                yield return Shot($"18_breakrun_{n++}_{Mathf.RoundToInt(runner.Distance)}m");
            }
            yield return null;
        }
        Debug.Log($"[AutoShot] Break Run bot: {(runner != null && runner.Running ? "still running" : "stopped")} at {(runner != null ? runner.Distance : 0f):0} m after {Time.timeSinceLevelLoad:0} s");
        // Without the bot the runner runs straight into something: shows the Game Over screen
        RunnerPlayer.Autopilot = false;
        for (float t = 0f; t < 25f && runner != null && runner.Running; t += Time.unscaledDeltaTime) yield return null;
        yield return new WaitForSeconds(2.5f);
        yield return Shot("19_breakrun_continue_offer");
        BreakRunManager run = FindAnyObjectByType<BreakRunManager>();
        run.DeclineContinue();
        yield return new WaitForSeconds(1f);
        yield return Shot("20_breakrun_result");
        run.WatchAdToDouble();
        yield return new WaitForSeconds(0.5f);
        yield return Shot("21_test_ad");
        yield return new WaitForSeconds(2f);
        yield return Shot("22_breakrun_doubled");

        Application.Quit();
    }
}
