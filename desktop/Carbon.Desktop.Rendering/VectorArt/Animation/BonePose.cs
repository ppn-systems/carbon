// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Desktop.Rendering.VectorArt.Animation;

/// <summary>Evaluated per-bone runtime transform.</summary>
public struct BonePose
{
    /// <summary>Local X offset.</summary>
    public float Dx { get; set; }

    /// <summary>Local Y offset.</summary>
    public float Dy { get; set; }

    /// <summary>Local rotation in radians.</summary>
    public float RotRad { get; set; }

    /// <summary>Whole-rig tilt about the foot point in radians (0 for none); set per draw by the rig renderer.</summary>
    public float TiltRadians { get; set; }

    /// <summary>Local X scale factor.</summary>
    public float ScaleX { get; set; }

    /// <summary>Local Y scale factor.</summary>
    public float ScaleY { get; set; }

    /// <summary>Returns an identity zero-offset pose.</summary>
    public static BonePose Identity => new() { ScaleX = 1f, ScaleY = 1f };
}
