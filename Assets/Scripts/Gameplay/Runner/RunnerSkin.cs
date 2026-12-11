using UnityEngine;

/// <summary>
/// Outfits for the Break Run runner. Each part of the body belongs to a group (hoodie, pants, shoes,
/// hair, accent, skin) and a skin recolors the groups with a MaterialPropertyBlock, so one set of
/// materials serves every outfit. The chosen skin is saved in GameData.runnerSkin.
/// </summary>
public class RunnerSkin : MonoBehaviour
{
    public struct Outfit
    {
        public string name;
        public Color hoodie, pants, shoes, hair, accent, skin;
        public Outfit(string n, string h, string p, string s, string hr, string a, string sk)
        {
            name = n;
            hoodie = C(h); pants = C(p); shoes = C(s); hair = C(hr); accent = C(a); skin = C(sk);
        }
        static Color C(string hex) { ColorUtility.TryParseHtmlString(hex, out Color c); return c; }
    }

    public static readonly Outfit[] Outfits =
    {
        new Outfit("Sunset",   "#F28C38", "#2E3550", "#F4F1EA", "#3B2A22", "#2BB3A6", "#E2AE8A"),
        new Outfit("Mint",     "#57C9A8", "#4A505E", "#FFFFFF", "#1F1B19", "#F6D365", "#C98F6B"),
        new Outfit("Midnight", "#23242E", "#16171C", "#E84D8A", "#E8E3DA", "#8E6CFF", "#F0C7A6"),
        new Outfit("Cherry",   "#D93A4A", "#EDE7DC", "#2A2C31", "#6B3B1F", "#FFD166", "#8D5A3B"),
        new Outfit("Forest",   "#6E7F45", "#3D3A33", "#C9A04A", "#2B211C", "#E9E3D3", "#B07A55"),
        new Outfit("Ocean",    "#2F6FDB", "#F2EEE6", "#2F6FDB", "#F2C14E", "#FF7A59", "#E8BC98"),
    };

    [SerializeField] Renderer[] hoodie, pants, shoes, hair, accent, skin;

    public void Apply(int index)
    {
        Outfit o = Outfits[((index % Outfits.Length) + Outfits.Length) % Outfits.Length];
        Paint(hoodie, o.hoodie);
        Paint(pants, o.pants);
        Paint(shoes, o.shoes);
        Paint(hair, o.hair);
        Paint(accent, o.accent);
        Paint(skin, o.skin);
    }

    static void Paint(Renderer[] group, Color c)
    {
        var block = new MaterialPropertyBlock();
        block.SetColor("_BaseColor", c);
        foreach (Renderer r in group)
        {
            if (r == null) continue;
            r.SetPropertyBlock(block);
        }
    }

    /// <summary>Used by the editor builder.</summary>
    public void Setup(Renderer[] h, Renderer[] p, Renderer[] s, Renderer[] hr, Renderer[] a, Renderer[] sk)
    {
        hoodie = h; pants = p; shoes = s; hair = hr; accent = a; skin = sk;
    }
}
