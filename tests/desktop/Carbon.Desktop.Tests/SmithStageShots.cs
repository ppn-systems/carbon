// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Contracts.Items.Forge;
using Carbon.Desktop.Abstractions.Configuration.Settings;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Effects.Forge;
using Carbon.Desktop.Rendering.Effects.Forge.Sculpting;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Compiled;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Tests;

/// <summary>The moments of the smithy's stage and the items that can lie on its anvil, for the stage's tests.</summary>
internal static class SmithStageShots
{
    /// <summary>Seconds between two moments: one frame at 60 Hz.</summary>
    public const float Frame = 1f / 60f;

    public const byte Level = 8;

    public static readonly RectangleF Stage = new(37f, 21f, 160f, 140f);

    public static readonly VectorArtLibrary Art = VectorArtLibrary.LoadOrDefault()!;

    public static readonly StageStyle Full = new(GraphicsQuality.High, ReduceMotion: false, ReduceFlashes: false);

    /// <summary>Gets every item that has a picture.</summary>
    public static IEnumerable<(uint Id, CompiledItemVectorArt Art)> Items()
    {
        for (uint id = 1; id < 1024; id++)
        {
            if (Art.TryGetItem(id, out CompiledItemVectorArt? art))
            {
                yield return (id, art);
            }
        }
    }

    public static CompiledItemVectorArt Sword()
    {
        _ = Art.TryGetItem(3, out CompiledItemVectorArt? art);
        return art!;
    }

    public static SmithStageFrame Of(CompiledItemVectorArt? item, StageStyle style, byte level = Level) =>
        new(Stage, item, level, default, 0f, style);

    public static void Forge(HeadlessGeometry geometry, CompiledItemVectorArt item, EnhancementOutcome outcome, float time, StageStyle style)
    {
        ForgeEnhancementVfx vfx = new();
        vfx.Preview(outcome, time, freeze: true);
        vfx.Draw(geometry.Batch, Of(item, style));
    }

    public static void Repair(HeadlessGeometry geometry, CompiledItemVectorArt item, bool done, float time, StageStyle style)
    {
        RepairVfx vfx = new();
        vfx.Preview(done, 0.3f, 1f, time, freeze: true);
        vfx.Draw(geometry.Batch, Of(item, style, level: 0));
    }
}
