using System.IO;
using UnityEngine;

/// <summary>
/// A picture frame that shows one of the player's own images (saved in the game's photo folder).
/// "Cover" fit, so the picture fills the frame without stretching:
///   if image aspect a &gt; frame aspect f:  scale.x = f / a   else  scale.y = a / f,   offset = (1 − scale) / 2
/// </summary>
public class PhotoFrame : MonoBehaviour
{
    [SerializeField] Renderer picture;
    [SerializeField] float frameAspect = 0.75f;

    public static string Folder => Path.Combine(Application.persistentDataPath, "photos");

    public void Show(string fileName)
    {
        if (string.IsNullOrEmpty(fileName)) return;
        string path = Path.Combine(Folder, fileName);
        if (!File.Exists(path)) return;

        var tex = new Texture2D(2, 2, TextureFormat.RGBA32, true);
        if (!tex.LoadImage(File.ReadAllBytes(path))) return;
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.anisoLevel = 4;

        float a = tex.width / (float)tex.height;
        Vector2 scale = Vector2.one;
        if (a > frameAspect) scale.x = frameAspect / a; else scale.y = a / frameAspect;
        Vector2 offset = (Vector2.one - scale) / 2f;

        Material m = picture.material;
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", scale);
        m.SetTextureOffset("_BaseMap", offset);
        m.SetColor("_BaseColor", Color.white);
    }
}
