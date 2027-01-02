// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.App.VectorArt;
using Carbon.Combat.Statuses.Config;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Hud.Codex;

/// <summary>Draws the icon of a status effect as the status strip does, for the codex's effects.</summary>
internal interface ICodexEffectIcons
{
    void Draw(GeometryBatch batch, StatusEffectCatalog catalog, IVectorArtLibrary? art, ushort effectId, in RectangleF rect);
}
