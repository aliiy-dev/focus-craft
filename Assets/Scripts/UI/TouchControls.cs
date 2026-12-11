using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
using static UIFactory;

/// <summary>
/// Phone input for the room. Mover, MouseLook, PlayerInteractor and BuildMode read these values
/// as well as the keyboard and mouse. Enabled on phones and tablets, or on a computer with "-touch".
/// </summary>
public static class TouchInput
{
    public static readonly bool Enabled = Application.isMobilePlatform ||
                                          Array.IndexOf(Environment.GetCommandLineArgs(), "-touch") >= 0;

    /// <summary>Left stick, -1..1 on each axis.</summary>
    public static Vector2 Move;
    /// <summary>Look drag this frame, in mouse-axis units.</summary>
    public static Vector2 Look;
    /// <summary>The USE button was pressed this frame.</summary>
    public static bool Use;
}

/// <summary>
/// On-screen stick (left), look by dragging anywhere on the right, and a USE button.
/// Hidden while a window is open, in Build Mode and on the title screen.
/// </summary>
public class TouchControls : MonoBehaviour
{
    const float StickRadius = 110f;
    const float LookSensitivity = 0.12f;

    RectTransform root, stickBase, stickKnob;
    int stickFinger = -1, lookFinger = -1;
    Vector2 stickCenter, lastLook;
    bool useQueued;
    Canvas canvas;

    void Start()
    {
        root = CreateCanvas(transform, "Touch Controls", 5);
        canvas = root.GetComponent<Canvas>();

        stickBase = MakeImage(root, "Stick", new Color(1f, 1f, 1f, 0.12f), Circle).rectTransform
            .Place(new Vector2(0f, 0f), new Vector2(0.5f, 0.5f), new Vector2(220f, 220f), new Vector2(StickRadius * 2f, StickRadius * 2f));
        stickBase.GetComponent<Image>().raycastTarget = false;
        stickKnob = MakeImage(stickBase, "Knob", new Color(1f, 1f, 1f, 0.45f), Circle).rectTransform
            .Place(new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(96f, 96f));
        stickKnob.GetComponent<Image>().raycastTarget = false;

        Button use = MakeButton(root, "Use", "USE", Accent, TextDark, () => useQueued = true, 30f);
        ((RectTransform)use.transform).Place(new Vector2(1f, 0f), new Vector2(0.5f, 0.5f), new Vector2(-170f, 190f), new Vector2(150f, 150f));
        use.GetComponent<Image>().sprite = Circle;
    }

    void Update()
    {
        UIManager ui = UIManager.Instance;
        bool show = ui != null && !ui.IsBlocking && !ui.OnTitleScreen;
        canvas.enabled = show;
        TouchInput.Use = useQueued && show;
        useQueued = false;
        TouchInput.Look = Vector2.zero;
        if (!show)
        {
            TouchInput.Move = Vector2.zero;
            stickFinger = lookFinger = -1;
            stickKnob.anchoredPosition = Vector2.zero;
            return;
        }

        float scale = root.lossyScale.x;   // canvas units -> pixels
        for (int i = 0; i < Input.touchCount; i++)
        {
            Touch t = Input.GetTouch(i);
            if (t.phase == TouchPhase.Began)
            {
                if (EventSystem.current != null && EventSystem.current.IsPointerOverGameObject(t.fingerId)) continue;
                if (t.position.x < Screen.width * 0.4f && stickFinger < 0)
                {
                    stickFinger = t.fingerId;
                    stickCenter = t.position;
                    stickBase.position = t.position;
                }
                else if (t.position.x >= Screen.width * 0.4f && lookFinger < 0)
                {
                    lookFinger = t.fingerId;
                    lastLook = t.position;
                }
            }
            bool ended = t.phase == TouchPhase.Ended || t.phase == TouchPhase.Canceled;
            if (t.fingerId == stickFinger)
            {
                Vector2 d = Vector2.ClampMagnitude((t.position - stickCenter) / scale, StickRadius);
                stickKnob.anchoredPosition = d;
                TouchInput.Move = d / StickRadius;
                if (ended)
                {
                    stickFinger = -1;
                    TouchInput.Move = Vector2.zero;
                    stickKnob.anchoredPosition = Vector2.zero;
                }
            }
            else if (t.fingerId == lookFinger)
            {
                TouchInput.Look += (t.position - lastLook) / scale * LookSensitivity;
                lastLook = t.position;
                if (ended) lookFinger = -1;
            }
        }
    }
}
