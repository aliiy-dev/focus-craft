using System;
using System.Collections.Generic;
using UnityEngine;

public class SurfaceDef
{
    public readonly string id, name;
    public SurfaceDef(string id, string name) { this.id = id; this.name = name; }
    public string MaterialPath => "Surfaces/" + id;
    public string ThumbPath => "SurfaceThumbs/" + id;
}

public class StylePreset
{
    public readonly string id, name, floor, wall, ceiling, floorTint, wallTint, ceilingTint, accent;
    public readonly int lighting;

    public StylePreset(string id, string name, string floor, string wall, string ceiling,
        string floorTint, string wallTint, string ceilingTint, string accent, int lighting)
    {
        this.id = id; this.name = name; this.floor = floor; this.wall = wall; this.ceiling = ceiling;
        this.floorTint = floorTint; this.wallTint = wallTint; this.ceilingTint = ceilingTint; this.accent = accent; this.lighting = lighting;
    }

    public void ApplyTo(RoomLayout r)
    {
        r.floor = floor; r.wall = wall; r.ceiling = ceiling;
        r.floorTint = floorTint; r.wallTint = wallTint; r.ceilingTint = ceilingTint; r.accent = accent;
        r.lighting = lighting;
    }
}

/// <summary>Materials, colors, style templates and ready-made room layouts for Build Mode.</summary>
public static class RoomPresets
{
    public static readonly SurfaceDef[] Floors =
    {
        new SurfaceDef("herringbone_parquet", "Herringbone"),
        new SurfaceDef("rectangular_parquet", "Classic Parquet"),
        new SurfaceDef("laminate_floor_02", "Light Laminate"),
        new SurfaceDef("marble_tiles", "Stone Tiles"),
        new SurfaceDef("concrete_floor_painted", "Concrete"),
        new SurfaceDef("wood_cabinet_worn_long", "Old Planks"),
    };

    public static readonly SurfaceDef[] Walls =
    {
        new SurfaceDef("painted_plaster_wall", "Painted Plaster"),
        new SurfaceDef("plastered_wall_03", "Smooth Plaster"),
        new SurfaceDef("beige_wall_001", "Textured Wall"),
        new SurfaceDef("brick_wall_08", "Red Brick"),
        new SurfaceDef("concrete_block_wall", "Concrete Blocks"),
        new SurfaceDef("wood_cabinet_worn_long", "Wood Panels"),
    };

    public static readonly SurfaceDef[] Ceilings =
    {
        new SurfaceDef("plastered_wall_03", "Smooth Plaster"),
        new SurfaceDef("painted_plaster_wall", "Painted Plaster"),
        new SurfaceDef("wood_cabinet_worn_long", "Wood Panels"),
        new SurfaceDef("concrete_block_wall", "Concrete"),
    };

    public static readonly string[] Palette =
    {
        "#FFFFFF", "#F7E9D7", "#EFE3CF", "#D9D4CC", "#B8B8B8", "#5C5C60",
        "#2B2B30", "#CFE0C2", "#8FB996", "#5E8C6A", "#A9C8E0", "#4F7CAC",
        "#2E3657", "#F2C6B4", "#E07A5F", "#B5523B", "#F2C14E", "#C8A2C8",
        "#6E6290", "#FFB060", "#FF3FA4", "#3FE8FF", "#9BE38C", "#FFFFFF",
    };

    public static readonly StylePreset[] Styles =
    {
        new StylePreset("cozy", "Cozy Studio", "herringbone_parquet", "painted_plaster_wall", "plastered_wall_03", "#FFFFFF", "#F7E9D7", "#FFFFFF", "#FFB060", 0),
        new StylePreset("minimal", "Minimalist", "laminate_floor_02", "plastered_wall_03", "plastered_wall_03", "#EFE3CF", "#FFFFFF", "#FFFFFF", "#DDEBFF", 1),
        new StylePreset("nature", "Forest Retreat", "laminate_floor_02", "beige_wall_001", "wood_cabinet_worn_long", "#FFFFFF", "#CFE0C2", "#EFE3CF", "#9BE38C", 0),
        new StylePreset("retro", "Retro Loft", "rectangular_parquet", "brick_wall_08", "wood_cabinet_worn_long", "#FFFFFF", "#FFFFFF", "#D9C2A5", "#FFB347", 2),
        new StylePreset("cyber", "Cyberpunk Night", "concrete_floor_painted", "concrete_block_wall", "concrete_block_wall", "#8C80A8", "#6E6290", "#5C5470", "#FF3FA4", 3),
    };

    public static Color ParseColor(string hex, Color fallback)
    {
        return !string.IsNullOrEmpty(hex) && ColorUtility.TryParseHtmlString(hex, out Color c) ? c : fallback;
    }

    public static string ToHex(Color c) => "#" + ColorUtility.ToHtmlStringRGB(c);

    // ------------------------------------------------------------------
    //  Ready-made layouts
    // ------------------------------------------------------------------

    public static readonly string[] LayoutNames = { "Starter Studio", "Study Corner", "Cozy Living Room" };

    static PlacedItem Floor(string id, float x, float z, float yaw, float y = 0f) =>
        new PlacedItem { uid = Guid.NewGuid().ToString("N"), id = id, x = x, y = y, z = z, yaw = yaw };

    static PlacedItem OnWall(string id, int wall, float along, float y) =>
        new PlacedItem { uid = Guid.NewGuid().ToString("N"), id = id, wall = wall, along = along, y = y };

    /// <summary>Replaces the room's furniture (and size/openings) with a template.</summary>
    public static void ApplyLayout(RoomLayout r, int template)
    {
        r.width = 6f; r.length = 5f; r.height = 2.8f;
        r.windowWall = 0; r.windowOffset = 0f; r.windowWidth = 1.9f;
        r.doorWall = 3; r.doorOffset = -1.55f;
        var items = new List<PlacedItem>
        {
            // The desk under the window: everything you need to focus
            Floor("desk", 0f, 2.0f, 180f),
            Floor("office_chair", 0f, 0.95f, 0f),
            Floor("laptop", 0f, 2.05f, 180f, 0.79f),
            Floor("desk_lamp", -0.78f, 2.25f, 0f, 0.79f),
            Floor("small_plant", 0.78f, 2.18f, 30f, 0.79f),
            Floor("mug", -0.45f, 1.75f, 0f, 0.79f),
            Floor("focus_plant", -2.5f, 2.05f, 20f),
            Floor("chalkboard", -2.35f, -0.2f, 90f),
            OnWall("task_board", 3, 0.85f, 1.55f),
            OnWall("wall_clock", 0, 1.9f, 2.0f),
            Floor("ceiling_lamp", 0f, 0.4f, 0f, r.height),
        };

        if (template == 0)
        {
            items.Add(Floor("day_bed", 2.55f, -0.55f, -90f));
            items.Add(Floor("stationery", -0.55f, 2.2f, 170f, 0.79f));
        }
        else if (template == 1)
        {
            items.Add(Floor("shelves", 2.4f, 2.3f, 180f));
            items.Add(Floor("cabinet", -2.4f, -2.25f, 0f));
            items.Add(Floor("day_bed", 2.55f, -0.8f, -90f));
            items.Add(Floor("planter", 1.6f, 2.25f, 0f));
            items.Add(Floor("duck", 0.5f, 1.68f, 200f, 0.79f));
            items.Add(Floor("stationery", -0.55f, 2.2f, 170f, 0.79f));
            items.Add(OnWall("dartboard", 1, -1.25f, 1.65f));
            items.Add(OnWall("picture", 1, 0.55f, 1.55f));
        }
        else
        {
            items.Add(Floor("rug", 0.4f, -1.25f, 0f));
            items.Add(Floor("sofa", 0.4f, -2.05f, 0f));
            items.Add(Floor("coffee_table", 0.4f, -1.1f, 0f));
            items.Add(Floor("boombox", 0.85f, -1.1f, -15f, 0.37f));
            items.Add(Floor("armchair", 2.25f, -1.8f, -40f));
            items.Add(Floor("shelves", 2.4f, 2.3f, 180f));
            items.Add(Floor("planter", 1.6f, 2.25f, 0f));
            items.Add(Floor("ceiling_fan", 0.4f, -1.15f, 0f, r.height));
            items.Add(OnWall("neon", 2, -0.4f, 1.7f));
            items.Add(OnWall("picture", 1, 0.55f, 1.55f));
            items.Add(OnWall("dartboard", 1, -1.6f, 1.65f));
        }
        r.items = items;
        r.initialized = true;
    }
}
