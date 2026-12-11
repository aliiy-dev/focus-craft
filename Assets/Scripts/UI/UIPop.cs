using UnityEngine;

/// <summary>Fades and scales a window in when it opens.</summary>
public class UIPop : MonoBehaviour
{
    [SerializeField] float duration = 0.18f;

    CanvasGroup group;
    float t;

    void Awake()
    {
        group = GetComponent<CanvasGroup>();
        if (group == null) group = gameObject.AddComponent<CanvasGroup>();
    }

    void OnEnable()
    {
        t = 0f;
        Apply();
    }

    void Update()
    {
        if (t >= 1f) return;
        t = Mathf.Min(1f, t + Time.unscaledDeltaTime / duration);
        Apply();
    }

    void Apply()
    {
        float e = 1f - Mathf.Pow(1f - t, 3f);
        transform.localScale = Vector3.one * Mathf.Lerp(0.92f, 1f, e);
        if (group != null) group.alpha = e;
    }
}
