using System.Collections.Generic;

public enum FurnitureCategory { Work, Seating, Tables, Storage, Bedroom, Lighting, Plants, Decor, Wall, Memories }

public class FurnitureDef
{
    public readonly string id, name;
    public readonly FurnitureCategory category;
    public readonly Placement placement;
    public readonly bool flat;   // rugs: you can walk over them and put furniture on them

    public FurnitureDef(string id, string name, FurnitureCategory category, Placement placement, bool flat = false)
    {
        this.id = id;
        this.name = name;
        this.category = category;
        this.placement = placement;
        this.flat = flat;
    }

    public string PrefabPath => "Furniture/" + id;
    public string ThumbPath => "Thumbs/" + id;
}

/// <summary>Everything the player can place in Build Mode (all free).</summary>
public static class FurnitureCatalog
{
    public static readonly FurnitureDef[] All =
    {
        new FurnitureDef("desk", "Office Desk", FurnitureCategory.Work, Placement.Floor),
        new FurnitureDef("office_chair", "Swivel Lounge Chair", FurnitureCategory.Work, Placement.Floor),
        new FurnitureDef("laptop", "Laptop", FurnitureCategory.Work, Placement.Surface),
        new FurnitureDef("desk_lamp", "Desk Lamp", FurnitureCategory.Work, Placement.Surface),
        new FurnitureDef("stationery", "Pens & Pencils", FurnitureCategory.Work, Placement.Surface),
        new FurnitureDef("mug", "Coffee Mug", FurnitureCategory.Work, Placement.Surface),
        new FurnitureDef("chalkboard", "Algebra Chalkboard", FurnitureCategory.Work, Placement.Floor),
        new FurnitureDef("task_board", "Task Cork Board", FurnitureCategory.Work, Placement.Wall),

        new FurnitureDef("sofa", "Leather Sofa", FurnitureCategory.Seating, Placement.Floor),
        new FurnitureDef("armchair", "Reading Armchair", FurnitureCategory.Seating, Placement.Floor),
        new FurnitureDef("bench", "Painted Bench", FurnitureCategory.Seating, Placement.Floor),

        new FurnitureDef("coffee_table", "Coffee Table", FurnitureCategory.Tables, Placement.Floor),
        new FurnitureDef("crate", "Wooden Crate", FurnitureCategory.Tables, Placement.Floor),

        new FurnitureDef("shelves", "Display Shelves", FurnitureCategory.Storage, Placement.Floor),
        new FurnitureDef("cabinet", "Tall Cabinet", FurnitureCategory.Storage, Placement.Floor),

        new FurnitureDef("day_bed", "Day Bed", FurnitureCategory.Bedroom, Placement.Floor),
        new FurnitureDef("pillows", "Throw Pillows", FurnitureCategory.Bedroom, Placement.Surface),
        new FurnitureDef("rug", "Woven Rug", FurnitureCategory.Bedroom, Placement.Floor, true),

        new FurnitureDef("ceiling_lamp", "Ceiling Lamp", FurnitureCategory.Lighting, Placement.Ceiling),
        new FurnitureDef("ceiling_fan", "Ceiling Fan", FurnitureCategory.Lighting, Placement.Ceiling),
        new FurnitureDef("neon", "Neon Sign", FurnitureCategory.Lighting, Placement.Wall),

        new FurnitureDef("focus_plant", "Focus Plant (grows with focus)", FurnitureCategory.Plants, Placement.Floor),
        new FurnitureDef("planter", "Fern Planter", FurnitureCategory.Plants, Placement.Floor),
        new FurnitureDef("small_plant", "Succulent", FurnitureCategory.Plants, Placement.Surface),

        new FurnitureDef("tv", "Retro TV", FurnitureCategory.Decor, Placement.Surface),
        new FurnitureDef("boombox", "Boombox", FurnitureCategory.Decor, Placement.Surface),
        new FurnitureDef("duck", "Rubber Duck", FurnitureCategory.Decor, Placement.Surface),

        new FurnitureDef("wall_clock", "Wall Clock (real time)", FurnitureCategory.Wall, Placement.Wall),
        new FurnitureDef("dartboard", "Dartboard", FurnitureCategory.Wall, Placement.Wall),
        new FurnitureDef("picture", "Framed Print", FurnitureCategory.Wall, Placement.Wall),

        new FurnitureDef("photo_frame", "Your Photo", FurnitureCategory.Memories, Placement.Wall),
        new FurnitureDef("certificate", "Certificate", FurnitureCategory.Memories, Placement.Wall),
    };

    static Dictionary<string, FurnitureDef> byId;

    public static FurnitureDef Get(string id)
    {
        if (byId == null)
        {
            byId = new Dictionary<string, FurnitureDef>();
            foreach (FurnitureDef d in All) byId[d.id] = d;
        }
        return byId.TryGetValue(id, out FurnitureDef def) ? def : null;
    }
}
