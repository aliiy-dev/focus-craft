using UnityEngine;

/// <summary>
/// Room math. The room is centered on the origin:  x ∈ [−W/2, W/2],  z ∈ [−L/2, L/2],  y ∈ [0, H].
/// Each wall has a center C, an inward normal n and a tangent t (pointing right when seen from inside).
///   wall point    P = C + t · along + n · d + up · y
///   facing yaw    θ = atan2(n.x, n.z)
/// A box of half size (hx, hz) turned by θ covers an axis-aligned area of half size
///   hx' = |cos θ|·hx + |sin θ|·hz,    hz' = |sin θ|·hx + |cos θ|·hz
/// which is what keeps furniture inside the walls.
/// </summary>
public static class RoomGeometry
{
    public const float WallThickness = 0.15f;

    public static Vector3 WallCenter(RoomLayout r, int wall)
    {
        switch (wall)
        {
            case 0: return new Vector3(0f, 0f, r.length / 2f);
            case 1: return new Vector3(r.width / 2f, 0f, 0f);
            case 2: return new Vector3(0f, 0f, -r.length / 2f);
            default: return new Vector3(-r.width / 2f, 0f, 0f);
        }
    }

    public static Vector3 WallTangent(int wall)
    {
        switch (wall)
        {
            case 0: return Vector3.right;
            case 1: return Vector3.back;
            case 2: return Vector3.left;
            default: return Vector3.forward;
        }
    }

    public static Vector3 WallInward(int wall)
    {
        switch (wall)
        {
            case 0: return Vector3.back;
            case 1: return Vector3.left;
            case 2: return Vector3.forward;
            default: return Vector3.right;
        }
    }

    public static float WallLength(RoomLayout r, int wall) => wall % 2 == 0 ? r.width : r.length;

    public static float YawFacing(Vector3 dir) => Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;

    public static Vector2 RotatedHalfExtents(Vector2 half, float yawDegrees)
    {
        float c = Mathf.Abs(Mathf.Cos(yawDegrees * Mathf.Deg2Rad));
        float s = Mathf.Abs(Mathf.Sin(yawDegrees * Mathf.Deg2Rad));
        return new Vector2(c * half.x + s * half.y, s * half.x + c * half.y);
    }

    /// <summary>Rounds v to the nearest multiple of step:  round(v / step) · step</summary>
    public static float Snap(float v, float step) => step <= 0f ? v : Mathf.Round(v / step) * step;

    public static string WallName(int wall)
    {
        switch (wall)
        {
            case 0: return "North";
            case 1: return "East";
            case 2: return "South";
            default: return "West";
        }
    }

    /// <summary>Window opening on its wall: (center along, half width, bottom, top).</summary>
    public static Vector4 WindowOpening(RoomLayout r)
    {
        float top = Mathf.Min(2.25f, r.height - 0.3f);
        return new Vector4(r.windowOffset, r.windowWidth / 2f, 0.95f, top);
    }

    public static Vector4 DoorOpening(RoomLayout r) => new Vector4(r.doorOffset, 0.5f, 0f, 2.12f);

    /// <summary>Keeps window and door inside their walls and away from each other.</summary>
    public static void ClampOpenings(RoomLayout r)
    {
        r.windowWidth = Mathf.Clamp(r.windowWidth, 0.8f, Mathf.Max(0.8f, WallLength(r, r.windowWall) - 0.6f));
        float wMax = WallLength(r, r.windowWall) / 2f - r.windowWidth / 2f - 0.2f;
        r.windowOffset = Mathf.Clamp(r.windowOffset, -wMax, wMax);
        float dMax = WallLength(r, r.doorWall) / 2f - 0.5f - 0.2f;
        r.doorOffset = Mathf.Clamp(r.doorOffset, -dMax, dMax);

        if (r.windowWall == r.doorWall)
        {
            float gap = r.windowWidth / 2f + 0.5f + 0.2f;
            if (Mathf.Abs(r.windowOffset - r.doorOffset) < gap)
            {
                float candidate = r.windowOffset + (r.doorOffset >= r.windowOffset ? gap : -gap);
                if (Mathf.Abs(candidate) > dMax) candidate = r.windowOffset - Mathf.Sign(candidate - r.windowOffset) * gap;
                r.doorOffset = Mathf.Clamp(candidate, -dMax, dMax);
            }
        }
    }
}
