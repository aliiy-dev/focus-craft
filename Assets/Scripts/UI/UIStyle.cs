using UnityEngine;

/// <summary>A color template for the whole interface.</summary>
public class UIStyle
{
    public string id, name;
    public Color panelBg, panelSoft, card, cardLight, selected;
    public Color accent, onAccent, secondary, secondaryDark, gold;
    public Color text, textMuted, danger, dangerDark, success, dim;

    static Color C(string hex, float a = 1f)
    {
        ColorUtility.TryParseHtmlString(hex, out Color c);
        c.a = a;
        return c;
    }

    public static readonly UIStyle Midnight = new UIStyle
    {
        id = "midnight", name = "Midnight",
        panelBg = C("#141724", 0.96f), panelSoft = C("#141724", 0.8f), card = C("#262A3D"), cardLight = C("#383D56"), selected = C("#5C4A3D"),
        accent = C("#FF9A42"), onAccent = C("#1F1710"), secondary = C("#4DD6C2"), secondaryDark = C("#287368"), gold = C("#FFD24D"),
        text = C("#F5F5FA"), textMuted = C("#A8AFCC"), danger = C("#F56673"), dangerDark = C("#732E38"), success = C("#73E08C"), dim = C("#05050D", 0.6f),
    };

    public static readonly UIStyle Daylight = new UIStyle
    {
        id = "daylight", name = "Daylight",
        panelBg = C("#FBFAF7", 0.97f), panelSoft = C("#FFFFFF", 0.85f), card = C("#ECE8E1"), cardLight = C("#DAD4CA"), selected = C("#FFD9B8"),
        accent = C("#E8702A"), onAccent = C("#FFFFFF"), secondary = C("#1F9C8C"), secondaryDark = C("#BFE8E1"), gold = C("#C98A00"),
        text = C("#23242B"), textMuted = C("#6B6F80"), danger = C("#D64550"), dangerDark = C("#F6CDD1"), success = C("#2E9E4F"), dim = C("#20242E", 0.35f),
    };

    public static readonly UIStyle Neon = new UIStyle
    {
        id = "neon", name = "Neon",
        panelBg = C("#0C0A1A", 0.95f), panelSoft = C("#0C0A1A", 0.78f), card = C("#1C1838"), cardLight = C("#2D2758"), selected = C("#4A1F57"),
        accent = C("#FF3FA4"), onAccent = C("#FFFFFF"), secondary = C("#3FE8FF"), secondaryDark = C("#14566A"), gold = C("#FFE14D"),
        text = C("#F2EEFF"), textMuted = C("#9B93C9"), danger = C("#FF5C7A"), dangerDark = C("#5E1A33"), success = C("#4DFFA6"), dim = C("#030210", 0.65f),
    };

    public static readonly UIStyle Retro = new UIStyle
    {
        id = "retro", name = "Retro",
        panelBg = C("#2B2118", 0.96f), panelSoft = C("#2B2118", 0.82f), card = C("#45362A"), cardLight = C("#5C4A3A"), selected = C("#7A5A2E"),
        accent = C("#F2B33D"), onAccent = C("#2B2118"), secondary = C("#8CC7A1"), secondaryDark = C("#3E6650"), gold = C("#F2D16B"),
        text = C("#F7EBD7"), textMuted = C("#C4AE90"), danger = C("#E0634C"), dangerDark = C("#6B2E22"), success = C("#9BD68A"), dim = C("#120C07", 0.6f),
    };

    public static readonly UIStyle[] All = { Midnight, Daylight, Neon, Retro };

    public static UIStyle Current = Midnight;

    public static UIStyle Get(string id)
    {
        foreach (UIStyle s in All) if (s.id == id) return s;
        return Midnight;
    }
}
