using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// A piece of furniture that can be placed, moved, turned, painted and removed in Build Mode.
/// The root BoxCollider is its footprint (pivot: bottom center for floor items,
/// back center for wall items, top center for ceiling items).
/// </summary>
public class PlaceableItem : MonoBehaviour
{
    [SerializeField] string catalogId;

    readonly List<Renderer> renderers = new List<Renderer>();
    readonly List<Material[]> originals = new List<Material[]>();
    Collider[] colliders;
    BoxCollider footprint;
    bool ghost;

    public string CatalogId => catalogId;
    public FurnitureDef Def => FurnitureCatalog.Get(catalogId);
    public PlacedItem Data { get; set; }

    public BoxCollider Footprint
    {
        get
        {
            if (footprint == null) footprint = GetComponent<BoxCollider>();
            return footprint;
        }
    }

    /// <summary>Half size on the floor (x, z) in world units.</summary>
    public Vector2 HalfSize => new Vector2(Footprint.size.x * 0.5f * transform.lossyScale.x, Footprint.size.z * 0.5f * transform.lossyScale.z);
    public float Height => Footprint.size.y * transform.lossyScale.y;

    void Awake()
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            if (r is ParticleSystemRenderer || r.GetComponent<TMP_Text>() != null) continue;
            renderers.Add(r);
            originals.Add(r.sharedMaterials);
        }
        colliders = GetComponentsInChildren<Collider>(true);
    }

    public void SetCatalogId(string id) => catalogId = id;

    /// <summary>Multiplies the item's colors with a tint (white or empty = original look).</summary>
    public void ApplyTint(string hex)
    {
        bool none = string.IsNullOrEmpty(hex) || hex.ToUpper() == "#FFFFFF";
        Color c = RoomPresets.ParseColor(hex, Color.white);
        var block = new MaterialPropertyBlock();
        foreach (Renderer r in renderers)
        {
            if (none)
            {
                r.SetPropertyBlock(null);
                continue;
            }
            block.Clear();
            block.SetColor("_BaseColor", c);
            r.SetPropertyBlock(block);
        }
    }

    public void SetGhost(Material material)
    {
        ghost = true;
        foreach (Renderer r in renderers)
        {
            var mats = new Material[r.sharedMaterials.Length];
            for (int i = 0; i < mats.Length; i++) mats[i] = material;
            r.sharedMaterials = mats;
            r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }
        SetCollidersEnabled(false);
    }

    public void ClearGhost()
    {
        if (!ghost) return;
        ghost = false;
        for (int i = 0; i < renderers.Count; i++)
        {
            renderers[i].sharedMaterials = originals[i];
            renderers[i].shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        }
        SetCollidersEnabled(true);
    }

    public void SetCollidersEnabled(bool on)
    {
        foreach (Collider c in colliders) if (c != null) c.enabled = on;
    }

    public bool Owns(Collider c) => c != null && c.transform.IsChildOf(transform);
}
