using UnityEditor;
using UnityEditor.PackageManager;
using UnityEditor.PackageManager.Requests;
using UnityEngine;

/// <summary>CLI helper: -executeMethod PackageInstaller.AddUnityAds  (adds Unity Ads from the Unity registry).</summary>
public static class PackageInstaller
{
    public static void AddUnityAds() => Add("com.unity.ads");

    static void Add(string id)
    {
        AddRequest request = Client.Add(id);
        while (!request.IsCompleted) System.Threading.Thread.Sleep(200);
        if (request.Status == StatusCode.Success)
            Debug.Log($"[FocusCraft] Installed {request.Result.packageId}");
        else
            Debug.LogError($"[FocusCraft] Package install failed: {request.Error?.message}");
    }
}
