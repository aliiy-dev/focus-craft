using System;
using System.Collections;
using System.IO;
using UnityEngine;

/// <summary>
/// Saves a clean picture of your room (no interface) to Pictures/FocusCraft, ready to share,
/// and opens the folder.
/// </summary>
public class RoomPhoto : MonoBehaviour
{
    public static RoomPhoto Instance { get; private set; }

    public static string Folder => Application.isMobilePlatform
        ? Path.Combine(Application.persistentDataPath, "Photos")
        : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "FocusCraft");

    bool busy;

    void Awake()
    {
        Instance = this;
    }

    void Update()
    {
        if (Input.GetKeyDown(KeyCode.F12)) Take();
    }

    public void Take()
    {
        if (!busy) StartCoroutine(Capture());
    }

    IEnumerator Capture()
    {
        busy = true;
        Canvas[] canvases = FindObjectsByType<Canvas>(FindObjectsSortMode.None);
        var wasOn = new bool[canvases.Length];
        for (int i = 0; i < canvases.Length; i++)
        {
            wasOn[i] = canvases[i].enabled;
            canvases[i].enabled = false;
        }
        LineRenderer[] lines = FindObjectsByType<LineRenderer>(FindObjectsSortMode.None);
        foreach (LineRenderer l in lines) l.forceRenderingOff = true;

        yield return new WaitForEndOfFrame();
        Texture2D shot = ScreenCapture.CaptureScreenshotAsTexture();

        for (int i = 0; i < canvases.Length; i++) if (canvases[i] != null) canvases[i].enabled = wasOn[i];
        foreach (LineRenderer l in lines) if (l != null) l.forceRenderingOff = false;

        Directory.CreateDirectory(Folder);
        string path = Path.Combine(Folder, $"room_{DateTime.Now:yyyyMMdd_HHmmss}.png");
        File.WriteAllBytes(path, shot.EncodeToPNG());
        Destroy(shot);
        SoundFX.Unlock();
        GameManager.Instance.Toast(Application.isMobilePlatform ? "Room photo saved!" : "Room photo saved to Pictures/FocusCraft - share it with your friends!", UIFactory.Teal);
        if (!DevAutoShot.Enabled) Application.OpenURL("file:///" + Folder.Replace('\\', '/'));
        busy = false;
    }
}
