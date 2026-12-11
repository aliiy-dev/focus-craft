using System;
using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static UIFactory;

/// <summary>
/// The Build Mode interface: furniture catalog by category, room size and openings,
/// floor / wall / ceiling materials and colors, light, style and layout templates,
/// and an inspector for the selected item (move, turn, paint, copy, delete).
/// </summary>
public class BuildPanel : MonoBehaviour
{
    enum Tab { Furniture, Room, Style, Templates }

    RectTransform root, dock, content, inspector, tabBar;
    TextMeshProUGUI hint, inspectorTitle;
    Tab tab = Tab.Furniture;
    FurnitureCategory category = FurnitureCategory.Work;
    readonly Dictionary<Tab, Image> tabButtons = new Dictionary<Tab, Image>();
    int armedTemplate = -1;
    float resizeTimer = -1f;
    float pendingW, pendingL, pendingH;

    public void Build(RectTransform canvasRoot)
    {
        root = MakeRect("Build Mode UI", canvasRoot).Stretch();

        tabBar = Panel(root, "Tabs", PanelBg).rectTransform
            .Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 330f), new Vector2(1150f, 64f));
        var h = tabBar.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(8, 8, 8, 8);
        h.spacing = 8f;
        h.childControlWidth = h.childControlHeight = true;
        h.childForceExpandWidth = true;
        foreach (Tab t in Enum.GetValues(typeof(Tab)))
        {
            Tab tt = t;
            Button b = MakeButton(tabBar, t.ToString(), t.ToString(), Card, TextMain, () => { tab = tt; armedTemplate = -1; Refresh(); }, 22f);
            tabButtons[t] = b.GetComponent<Image>();
        }
        Layout(MakeButton(tabBar, "Photo", "Photo (F12)", CardLight, TextMain, () => RoomPhoto.Instance?.Take(), 20f), 48f, 0f, 160f);
        Layout(MakeButton(tabBar, "Done", "Done  (B)", Accent, TextDark, () => BuildMode.Instance.Exit(), 22f), 48f, 0f, 170f);

        dock = Panel(root, "Dock", PanelBg).rectTransform;
        dock.anchorMin = new Vector2(0f, 0f);
        dock.anchorMax = new Vector2(1f, 0f);
        dock.pivot = new Vector2(0.5f, 0f);
        dock.offsetMin = new Vector2(20f, 16f);
        dock.offsetMax = new Vector2(-20f, 306f);
        content = MakeRect("Content", dock).Stretch(16f, 16f, 44f, 12f);
        hint = MakeText(dock, "Hint", "", 18f, TextMuted, TextAlignmentOptions.MidlineLeft);
        hint.rectTransform.anchorMin = new Vector2(0f, 1f);
        hint.rectTransform.anchorMax = new Vector2(1f, 1f);
        hint.rectTransform.pivot = new Vector2(0.5f, 1f);
        hint.rectTransform.offsetMin = new Vector2(20f, -40f);
        hint.rectTransform.offsetMax = new Vector2(-20f, -6f);

        inspector = Panel(root, "Inspector", PanelBg).rectTransform
            .Place(new Vector2(1f, 0f), new Vector2(1f, 0f), new Vector2(-20f, 410f), new Vector2(380f, 440f));
        Column(inspector.gameObject, 10f).padding = new RectOffset(18, 18, 16, 16);

        BuildMode.Instance.StateChanged -= Refresh;
        BuildMode.Instance.StateChanged += Refresh;
        root.gameObject.SetActive(false);
    }

    void OnDestroy()
    {
        if (BuildMode.Instance != null) BuildMode.Instance.StateChanged -= Refresh;
    }

    void Update()
    {
        if (root == null) return;
        bool active = BuildMode.Instance != null && BuildMode.Instance.Active;
        if (root.gameObject.activeSelf != active)
        {
            root.gameObject.SetActive(active);
            if (active) Refresh();
        }
        if (!active) return;

        BuildMode bm = BuildMode.Instance;
        hint.text = bm.IsPlacing
            ? "<b>Click</b> to place   ·   <b>Q / E</b> turn 15°   ·   <b>R</b> turn 90°   ·   hold <b>Shift</b> for a fine grid   ·   <b>Esc</b> cancel"
            : "<b>Click</b> an item to select, <b>drag</b> to move   ·   <b>Right mouse</b> orbit   ·   <b>Wheel</b> zoom   ·   <b>WASD</b> pan   ·   <b>Esc</b> leave";

        // Room size sliders apply a moment after you stop dragging (rebuilding walls is not free)
        if (resizeTimer > 0f)
        {
            resizeTimer -= Time.unscaledDeltaTime;
            if (resizeTimer <= 0f) RoomManager.Instance.Resize(pendingW, pendingL, pendingH);
        }
    }

    // =====================================================================

    void Refresh()
    {
        if (root == null || !root.gameObject.activeSelf) return;
        foreach (KeyValuePair<Tab, Image> t in tabButtons) t.Value.color = t.Key == tab ? Selected : Card;
        ClearChildren(content);
        switch (tab)
        {
            case Tab.Furniture: BuildCatalog(); break;
            case Tab.Room: BuildRoomTab(); break;
            case Tab.Style: BuildStyleTab(); break;
            case Tab.Templates: BuildTemplatesTab(); break;
        }
        BuildInspector();
    }

    // ---------------- Furniture catalog ----------------

    void BuildCatalog()
    {
        RectTransform cats = MakeRect("Categories", content);
        cats.anchorMin = new Vector2(0f, 0f);
        cats.anchorMax = new Vector2(0f, 1f);
        cats.pivot = new Vector2(0f, 0.5f);
        cats.sizeDelta = new Vector2(200f, 0f);
        cats.anchoredPosition = Vector2.zero;
        RectTransform catList = ScrollArea(cats, false, Vector2.zero, 1);
        foreach (FurnitureCategory c in Enum.GetValues(typeof(FurnitureCategory)))
        {
            FurnitureCategory cc = c;
            Button b = MakeButton(catList, c.ToString(), c.ToString(), c == category ? Selected : Card, TextMain, () => { category = cc; Refresh(); }, 19f);
            Layout(b, 40f);
        }

        RectTransform gridHolder = MakeRect("Items", content);
        gridHolder.anchorMin = Vector2.zero;
        gridHolder.anchorMax = Vector2.one;
        gridHolder.offsetMin = new Vector2(216f, 0f);
        gridHolder.offsetMax = Vector2.zero;
        RectTransform grid = ScrollArea(gridHolder, true, new Vector2(150f, 196f), 9);

        if (category == FurnitureCategory.Memories)
        {
            BuildMemories(grid);
            return;
        }
        foreach (FurnitureDef def in FurnitureCatalog.All)
        {
            if (def.category != category) continue;
            FurnitureDef d = def;
            ItemCard(grid, d.name, Resources.Load<Sprite>(d.ThumbPath), () => BuildMode.Instance.BeginPlace(d.id), true);
        }
    }

    void BuildMemories(RectTransform grid)
    {
        GameManager gm = GameManager.Instance;
        ItemCard(grid, "+ Add your photo", null, AddPhoto, true);
        foreach (string photo in gm.Data.photos)
        {
            string file = photo;
            Sprite s = LoadPhotoSprite(file);
            ItemCard(grid, "Photo", s, () => BuildMode.Instance.BeginPlace("photo_frame", file), true);
        }
        foreach (AchievementDef a in Achievements.All)
        {
            AchievementDef ad = a;
            bool unlocked = gm.Data.achievements.Exists(r => r.id == a.id);
            ItemCard(grid, unlocked ? a.title : "Locked: " + a.description, Resources.Load<Sprite>("Thumbs/certificate"),
                () => BuildMode.Instance.BeginPlace("certificate", ad.id), unlocked);
        }
    }

    void AddPhoto()
    {
        string path = FileDialog.PickImage();
        if (string.IsNullOrEmpty(path) || !File.Exists(path)) return;
        Directory.CreateDirectory(PhotoFrame.Folder);
        string file = Guid.NewGuid().ToString("N").Substring(0, 12) + Path.GetExtension(path).ToLower();
        File.Copy(path, Path.Combine(PhotoFrame.Folder, file));
        GameManager.Instance.Data.photos.Add(file);
        GameManager.Instance.Save();
        Refresh();
        BuildMode.Instance.BeginPlace("photo_frame", file);
    }

    static Sprite LoadPhotoSprite(string file)
    {
        string path = Path.Combine(PhotoFrame.Folder, file);
        if (!File.Exists(path)) return null;
        var tex = new Texture2D(2, 2);
        if (!tex.LoadImage(File.ReadAllBytes(path))) return null;
        return Sprite.Create(tex, new Rect(0, 0, tex.width, tex.height), new Vector2(0.5f, 0.5f));
    }

    void ItemCard(RectTransform grid, string title, Sprite thumb, UnityEngine.Events.UnityAction onClick, bool enabled)
    {
        Image card = Panel(grid, title, Card);
        var b = card.gameObject.AddComponent<Button>();
        b.onClick.AddListener(() => { SoundFX.Click(); onClick(); });
        b.interactable = enabled;
        Image img = MakeImage(card.transform, "Thumb", thumb != null ? Color.white : CardLight, thumb);
        img.preserveAspect = true;
        img.raycastTarget = false;
        img.rectTransform.Place(new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -8f), new Vector2(134f, 134f));
        if (thumb == null)
        {
            TextMeshProUGUI plus = MakeText(img.transform, "Icon", "+", 64f, TextMuted, TextAlignmentOptions.Center, FontStyles.Bold);
            plus.rectTransform.Stretch();
        }
        TextMeshProUGUI t = MakeText(card.transform, "Name", title, 16f, enabled ? TextMain : TextMuted, TextAlignmentOptions.Top, FontStyles.Bold);
        t.rectTransform.Place(new Vector2(0.5f, 0f), new Vector2(0.5f, 0f), new Vector2(0f, 6f), new Vector2(140f, 44f));
        t.overflowMode = TextOverflowModes.Ellipsis;
    }

    // ---------------- Room ----------------

    void BuildRoomTab()
    {
        RoomLayout r = RoomManager.Instance.Layout;
        RectTransform left = Column3(0), mid = Column3(1), right = Column3(2);

        Header(left, "Room size");
        pendingW = r.width; pendingL = r.length; pendingH = r.height;
        SliderRow(left, "Width", 4f, 10f, r.width, "m", v => { pendingW = v; resizeTimer = 0.35f; });
        SliderRow(left, "Length", 4f, 10f, r.length, "m", v => { pendingL = v; resizeTimer = 0.35f; });
        SliderRow(left, "Height", 2.4f, 3.6f, r.height, "m", v => { pendingH = v; resizeTimer = 0.35f; });

        Header(mid, "Window");
        WallButtons(mid, r.windowWall, w => { r.windowWall = w; ShellChanged(); });
        SliderRow(mid, "Position", -4f, 4f, r.windowOffset, "m", v => { r.windowOffset = v; ShellChanged(false); });
        SliderRow(mid, "Width", 0.8f, 3.2f, r.windowWidth, "m", v => { r.windowWidth = v; ShellChanged(false); });

        Header(right, "Door  (to the Break Run)");
        WallButtons(right, r.doorWall, w => { r.doorWall = w; ShellChanged(); });
        SliderRow(right, "Position", -4f, 4f, r.doorOffset, "m", v => { r.doorOffset = v; ShellChanged(false); });
        Layout(MakeText(right, "Note", "Window and door keep away from each other and from the corners automatically.", 16f, TextMuted), 44f);
    }

    void ShellChanged(bool refreshUi = true)
    {
        RoomManager rm = RoomManager.Instance;
        rm.RebuildShell();
        foreach (PlaceableItem it in rm.Items)
        {
            rm.ClampInside(it);
            rm.ApplyTransform(it);
        }
        rm.Save();
        if (refreshUi) Refresh();
    }

    void WallButtons(RectTransform parent, int current, Action<int> onPick)
    {
        RectTransform row = Row(parent, 42f, 8f);
        for (int w = 0; w < 4; w++)
        {
            int ww = w;
            MakeButton(row, RoomGeometry.WallName(w), RoomGeometry.WallName(w), w == current ? Selected : Card, TextMain, () => onPick(ww), 18f);
        }
    }

    // ---------------- Style ----------------

    void BuildStyleTab()
    {
        RoomLayout r = RoomManager.Instance.Layout;
        RectTransform floorCol = Column4(0), wallCol = Column4(1), ceilCol = Column4(2), lightCol = Column4(3);

        Header(floorCol, "Floor");
        SurfaceRow(floorCol, RoomPresets.Floors, r.floor, id => { r.floor = id; SurfacesChanged(); });
        Palette(floorCol, r.floorTint, hex => { r.floorTint = hex; SurfacesChanged(); });

        Header(wallCol, "Walls");
        SurfaceRow(wallCol, RoomPresets.Walls, r.wall, id => { r.wall = id; SurfacesChanged(); });
        Palette(wallCol, r.wallTint, hex => { r.wallTint = hex; SurfacesChanged(); });

        Header(ceilCol, "Ceiling");
        SurfaceRow(ceilCol, RoomPresets.Ceilings, r.ceiling, id => { r.ceiling = id; SurfacesChanged(); });
        Palette(ceilCol, r.ceilingTint, hex => { r.ceilingTint = hex; SurfacesChanged(); });

        Header(lightCol, "Light");
        string[] modes = { "Real clock", "Day", "Evening", "Night" };
        RectTransform modeRow = Row(lightCol, 40f, 6f);
        for (int i = 0; i < modes.Length; i++)
        {
            int m = i;
            MakeButton(modeRow, modes[i], modes[i], r.lighting == i ? Selected : Card, TextMain, () =>
            {
                r.lighting = m;
                RoomManager.Instance.ApplyLighting();
                RoomManager.Instance.Save();
                Refresh();
            }, 15f);
        }
        Layout(MakeText(lightCol, "Accent", "Ceiling LED color", 16f, TextMuted), 24f);
        Palette(lightCol, r.accent, hex => { r.accent = hex; SurfacesChanged(); });
    }

    void SurfacesChanged()
    {
        RoomManager.Instance.RefreshSurfaces();
        RoomManager.Instance.Save();
        Refresh();
    }

    void SurfaceRow(RectTransform parent, SurfaceDef[] options, string current, Action<string> onPick)
    {
        RectTransform row = Row(parent, 62f, 6f, false);
        foreach (SurfaceDef s in options)
        {
            SurfaceDef ss = s;
            Image frame = Panel(row, s.name, s.id == current ? Accent : Card);
            Layout(frame, 62f, 0f, 62f);
            var b = frame.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => { SoundFX.Click(); onPick(ss.id); });
            Image img = MakeImage(frame.transform, "Thumb", Color.white, Resources.Load<Sprite>(s.ThumbPath));
            img.rectTransform.Stretch(4f, 4f, 4f, 4f);
            img.raycastTarget = false;
        }
    }

    void Palette(RectTransform parent, string current, Action<string> onPick)
    {
        RectTransform holder = MakeRect("Palette", parent);
        Layout(holder, 64f);
        var g = holder.gameObject.AddComponent<GridLayoutGroup>();
        g.cellSize = new Vector2(26f, 26f);
        g.spacing = new Vector2(5f, 5f);
        g.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        g.constraintCount = 12;
        foreach (string hex in RoomPresets.Palette)
        {
            string hh = hex;
            bool on = string.Equals(hex, current, StringComparison.OrdinalIgnoreCase);
            Image sw = MakeImage(holder, hex, RoomPresets.ParseColor(hex, Color.white), Circle);
            var b = sw.gameObject.AddComponent<Button>();
            b.onClick.AddListener(() => { SoundFX.Click(); onPick(hh); });
            if (on)
            {
                Color c = RoomPresets.ParseColor(hex, Color.white);
                bool light = c.r * 0.3f + c.g * 0.59f + c.b * 0.11f > 0.6f;
                Image dot = MakeImage(sw.transform, "Selected", light ? Color.black : Color.white, Circle);
                dot.rectTransform.Stretch(8f, 8f, 8f, 8f);
                dot.raycastTarget = false;
            }
        }
    }

    // ---------------- Templates ----------------

    void BuildTemplatesTab()
    {
        RectTransform top = MakeRect("Styles", content);
        top.anchorMin = new Vector2(0f, 0.5f);
        top.anchorMax = new Vector2(1f, 1f);
        top.offsetMin = top.offsetMax = Vector2.zero;
        Column(top.gameObject, 8f);
        Header(top, "Style templates - materials, colors and light in one click");
        RectTransform row = Row(top, 70f, 10f);
        foreach (StylePreset s in RoomPresets.Styles)
        {
            StylePreset ss = s;
            Button b = MakeButton(row, s.name, s.name, Card, TextMain, () => { RoomManager.Instance.ApplyStyle(ss); Refresh(); }, 20f);
            MakeImage(b.transform, "Swatch", RoomPresets.ParseColor(s.wallTint, Color.white), Circle)
                .rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(12f, 0f), new Vector2(22f, 22f));
            MakeImage(b.transform, "Accent", RoomPresets.ParseColor(s.accent, Color.white), Circle)
                .rectTransform.Place(new Vector2(0f, 0.5f), new Vector2(0f, 0.5f), new Vector2(26f, 0f), new Vector2(14f, 14f));
        }

        RectTransform bottom = MakeRect("Layouts", content);
        bottom.anchorMin = Vector2.zero;
        bottom.anchorMax = new Vector2(1f, 0.5f);
        bottom.offsetMin = bottom.offsetMax = Vector2.zero;
        Column(bottom.gameObject, 8f);
        Header(bottom, "Room layouts - replaces your furniture (click twice to confirm)");
        RectTransform row2 = Row(bottom, 70f, 10f);
        for (int i = 0; i < RoomPresets.LayoutNames.Length; i++)
        {
            int idx = i;
            bool armed = armedTemplate == i;
            MakeButton(row2, RoomPresets.LayoutNames[i], armed ? "Click again to replace" : RoomPresets.LayoutNames[i], armed ? DangerDark : Card, TextMain, () =>
            {
                if (armedTemplate != idx)
                {
                    armedTemplate = idx;
                    Refresh();
                    return;
                }
                armedTemplate = -1;
                BuildMode.Instance.Deselect();
                RoomManager.Instance.ApplyLayoutTemplate(idx);
                Refresh();
            }, 20f);
        }
    }

    // ---------------- Inspector (selected item) ----------------

    void BuildInspector()
    {
        ClearChildren(inspector);
        PlaceableItem sel = BuildMode.Instance.Selected;
        inspector.gameObject.SetActive(sel != null && !BuildMode.Instance.IsPlacing);
        if (sel == null) return;

        inspectorTitle = MakeText(inspector, "Title", sel.Def.name, 26f, TextMain, TextAlignmentOptions.Left, FontStyles.Bold);
        Layout(inspectorTitle, 36f);
        string where = sel.Def.placement == Placement.Wall ? $"on the {RoomGeometry.WallName(sel.Data.wall)} wall" : $"turned {sel.Data.yaw:0}°";
        Layout(MakeText(inspector, "Info", where, 17f, TextMuted), 24f);

        RectTransform r1 = Row(inspector, 44f, 8f);
        MakeButton(r1, "Move", "Move (G)", Card, TextMain, () => BuildMode.Instance.BeginMove(sel), 18f);
        MakeButton(r1, "Copy", "Copy (C)", Card, TextMain, () => BuildMode.Instance.DuplicateSelected(), 18f);
        if (sel.Def.placement != Placement.Wall)
        {
            RectTransform r2 = Row(inspector, 44f, 8f);
            MakeButton(r2, "Left", "-15°", Card, TextMain, () => { BuildMode.Instance.Rotate(-15f); Refresh(); }, 18f);
            MakeButton(r2, "Right", "+15°", Card, TextMain, () => { BuildMode.Instance.Rotate(15f); Refresh(); }, 18f);
            MakeButton(r2, "Quarter", "90° (R)", Card, TextMain, () => { BuildMode.Instance.Rotate(90f); Refresh(); }, 18f);
        }
        Layout(MakeText(inspector, "Paint", "Paint", 17f, TextMuted), 22f);
        Palette(inspector, sel.Data.tint, hex => { BuildMode.Instance.Paint(hex == "#FFFFFF" ? "" : hex); Refresh(); });
        Layout(MakeButton(inspector, "Delete", "Remove  (Del)", DangerDark, TextMain, () => BuildMode.Instance.DeleteSelected(), 18f), 44f);
    }

    // ---------------- Small layout helpers ----------------

    RectTransform Column3(int index) => ColumnAt(index, 3);
    RectTransform Column4(int index) => ColumnAt(index, 4);

    RectTransform ColumnAt(int index, int count)
    {
        RectTransform c = MakeRect("Column", content);
        c.anchorMin = new Vector2(index / (float)count, 0f);
        c.anchorMax = new Vector2((index + 1) / (float)count, 1f);
        c.offsetMin = new Vector2(index == 0 ? 0f : 12f, 0f);
        c.offsetMax = new Vector2(index == count - 1 ? 0f : -12f, 0f);
        Column(c.gameObject, 8f);
        return c;
    }

    void Header(RectTransform parent, string text)
    {
        Layout(MakeText(parent, "Header", text, 20f, Accent, TextAlignmentOptions.Left, FontStyles.Bold), 28f);
    }

    void SliderRow(RectTransform parent, string label, float min, float max, float value, string unit, Action<float> onChange)
    {
        RectTransform row = Row(parent, 40f, 10f, false);
        TextMeshProUGUI l = MakeText(row, "Label", "", 18f, TextMain, TextAlignmentOptions.MidlineLeft);
        Layout(l, 40f, 0f, 150f);
        void SetLabel(float v) => l.text = $"{label}  <b>{v:0.00} {unit}</b>";
        SetLabel(value);
        Slider s = MakeSlider(row, min, max, value, v =>
        {
            float snapped = Mathf.Round(v * 20f) / 20f;
            SetLabel(snapped);
            onChange(snapped);
        });
        Layout(s, 40f, 1f);
    }
}
