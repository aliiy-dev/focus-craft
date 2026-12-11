using System.Collections.Generic;
using UnityEngine;

/// <summary>A lamp that can be switched on and off. At night the room manager makes it brighter.</summary>
public class LightItem : MonoBehaviour
{
    public static readonly List<LightItem> All = new List<LightItem>();

    [SerializeField] Light[] lights;
    [SerializeField] Renderer[] glowRenderers;

    float[] baseIntensity;
    float nightBoost = 1f;

    public bool IsOn { get; private set; } = true;

    void Awake()
    {
        baseIntensity = new float[lights.Length];
        for (int i = 0; i < lights.Length; i++) baseIntensity[i] = lights[i].intensity;
    }

    void OnEnable() => All.Add(this);
    void OnDisable() => All.Remove(this);

    public void Toggle()
    {
        SetOn(!IsOn);
        SoundFX.Click();
    }

    public void SetOn(bool on)
    {
        IsOn = on;
        Apply();
    }

    public void SetNightBoost(float multiplier)
    {
        nightBoost = multiplier;
        Apply();
    }

    void Apply()
    {
        for (int i = 0; i < lights.Length; i++)
        {
            lights[i].enabled = IsOn;
            lights[i].intensity = baseIntensity[i] * nightBoost;
        }
        foreach (Renderer r in glowRenderers)
        {
            if (r == null) continue;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetColor("_EmissionColor", IsOn ? new Color(1f, 0.85f, 0.62f) * 6f : Color.black);
            r.SetPropertyBlock(block);
        }
    }
}
