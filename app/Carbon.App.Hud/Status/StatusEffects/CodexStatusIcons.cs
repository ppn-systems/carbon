// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.Abstractions.StatusEffects;
using Carbon.App.Hud.Codex;
using Carbon.App.VectorArt;
using Carbon.Combat.Statuses.Config;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Status.StatusEffects;

/// <summary>The codex's effect icons, painted by <see cref="StatusEffectIconPainter"/>: no timer and no mark.</summary>
internal sealed class CodexStatusIcons : ICodexEffectIcons
{
    public void Draw(GeometryBatch batch, StatusEffectCatalog catalog, IVectorArtLibrary? art, ushort effectId, in RectangleF rect)
    {
        LocalStatusEffect still = new(effectId, 0, 0f, 0f, 0f, 0, 0);
        StatusEffectIconPainter.DrawGeometry(batch, catalog, art, in still, in rect, marked: false);
    }
}
