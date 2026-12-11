using System;
using System.Collections.Generic;

public enum Placement { Floor, Surface, Wall, Ceiling }

/// <summary>One piece of furniture placed by the player.</summary>
[Serializable]
public class PlacedItem
{
    public string uid;
    public string id;          // catalog id
    public float x, y, z;      // floor / surface / ceiling items: position in the room
    public float yaw;
    public int wall = -1;      // wall items: 0 = north, 1 = east, 2 = south, 3 = west
    public float along;        // wall items: distance from the wall's middle (to the right, seen from inside)
    public string tint = "";   // optional color "#RRGGBB"
    public string extra = "";  // photo file name or achievement id

    public PlacedItem Clone() => (PlacedItem)MemberwiseClone();
}

/// <summary>The player's room design: size, openings, surfaces, colors, light and furniture.</summary>
[Serializable]
public class RoomLayout
{
    public bool initialized;
    public float width = 6f;
    public float length = 5f;
    public float height = 2.8f;

    public int windowWall = 0;
    public float windowOffset = 0f;
    public float windowWidth = 1.9f;
    public int doorWall = 3;
    public float doorOffset = -1.55f;

    public string floor = "herringbone_parquet";
    public string wall = "painted_plaster_wall";
    public string ceiling = "plastered_wall_03";
    public string floorTint = "#FFFFFF";
    public string wallTint = "#F7E9D7";
    public string ceilingTint = "#FFFFFF";
    public string accent = "#FFB060";
    public int lighting = 0;   // 0 = follow the real clock, 1 = day, 2 = evening, 3 = night

    public List<PlacedItem> items = new List<PlacedItem>();
}
