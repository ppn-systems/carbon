// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Feedback.NumbersAndImpacts;

/// <summary>The two colours of each material: what most of a burst and its stain are, and the bright glint.</summary>
internal static class ImpactMaterialColors
{
    public static ColorRgba Body(ImpactMaterial material) => material switch
    {
        ImpactMaterial.Wood => new ColorRgba(180, 120, 66, 255),
        ImpactMaterial.Stone => new ColorRgba(120, 128, 140, 255),
        ImpactMaterial.Bone => new ColorRgba(214, 204, 176, 255),
        ImpactMaterial.Slime => new ColorRgba(74, 222, 128, 255),
        ImpactMaterial.Spectral => new ColorRgba(129, 140, 248, 255),
        ImpactMaterial.Ember => new ColorRgba(234, 88, 12, 255),
        ImpactMaterial.Chitin => new ColorRgba(110, 74, 42, 255),
        ImpactMaterial.Flesh or _ => new ColorRgba(225, 29, 72, 255),
    };

    public static ColorRgba Glint(ImpactMaterial material) => material switch
    {
        ImpactMaterial.Wood => new ColorRgba(253, 230, 138, 255),
        ImpactMaterial.Stone => new ColorRgba(254, 243, 199, 255),
        ImpactMaterial.Bone => new ColorRgba(255, 250, 235, 255),
        ImpactMaterial.Slime => new ColorRgba(187, 247, 208, 255),
        ImpactMaterial.Spectral => new ColorRgba(224, 231, 255, 255),
        ImpactMaterial.Ember => new ColorRgba(253, 224, 71, 255),
        ImpactMaterial.Chitin => new ColorRgba(180, 134, 82, 255),
        ImpactMaterial.Flesh or _ => new ColorRgba(255, 241, 242, 255),
    };
}
