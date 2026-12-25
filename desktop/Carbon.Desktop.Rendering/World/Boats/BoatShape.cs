// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Desktop.VectorArt.Characters;

namespace Carbon.Desktop.Rendering.World.Boats;

/// <summary>Where the ends of a hull lie on the water in each view, from the boat's length and beam.</summary>
internal static class BoatShape
{
    /// <summary>Share of the length that stands towards the camera from the hull's point, seen along the hull.</summary>
    private const float NearShare = 0.26f;

    private const float FarShare = 0.42f;

    /// <summary>Gets the foremost point of a hull on the water.</summary>
    public static Vector2 Bow(in BoatScene scene) => scene.Hull + End(in scene, 1f);

    /// <summary>Gets the hindmost point of a hull on the water.</summary>
    public static Vector2 Stern(in BoatScene scene) => scene.Hull + End(in scene, -1f);

    /// <summary>Gets the centre and the half axes of the water a hull covers.</summary>
    public static (Vector2 Centre, float Across, float Along) Footprint(in BoatScene scene)
    {
        float length = scene.Boat!.Length;
        float beam = scene.Boat.Beam;
        return scene.View switch
        {
            RigView.Side => (scene.Hull + new Vector2(0f, 1f), (length * 0.5f) + 2f, beam * 0.3f),
            RigView.Back => (scene.Hull + new Vector2(0f, -length * (FarShare - NearShare) * 0.5f), (beam * 0.5f) + 3f, length * 0.34f),
            RigView.Front or _ => (scene.Hull + new Vector2(0f, -length * (FarShare - NearShare) * 0.5f), (beam * 0.5f) + 3f, length * 0.34f),
        };
    }

    /// <summary>Gets the centre and the half axes of the curve a hull's bottom meets the water on.</summary>
    public static (Vector2 Centre, float Across, float Along) Waterline(in BoatScene scene)
    {
        float length = scene.Boat!.Length;
        float beam = scene.Boat.Beam;
        return scene.View == RigView.Side
            ? (scene.Hull + new Vector2(scene.Mirrored ? 2f : -2f, -1f), (length * 0.5f) - 5f, beam * 0.24f)
            : (scene.Hull + new Vector2(0f, -length * (FarShare - NearShare) * 0.5f), beam * 0.5f, length * NearShare);
    }

    private static Vector2 End(in BoatScene scene, float ahead)
    {
        float length = scene.Boat!.Length;
        return scene.View switch
        {
            RigView.Side => new Vector2((scene.Mirrored ? -ahead : ahead) * ((length * 0.5f) - 2f), 1f),
            RigView.Front => new Vector2(0f, ahead > 0f ? length * NearShare : -length * FarShare),
            RigView.Back or _ => new Vector2(0f, ahead > 0f ? -length * FarShare : length * NearShare),
        };
    }
}
