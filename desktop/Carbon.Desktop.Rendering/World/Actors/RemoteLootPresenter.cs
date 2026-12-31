// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Common.LightingAndWeather;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.VectorArt;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Draws loot that lies on the ground, with the light its beam casts.</summary>
internal sealed class RemoteLootPresenter(IVectorArtLibrary? art, LootDropTracker loot)
{
    // The item, its beam and what glints around it; the marks under it are on the ground already.
    public void Draw(GeometryBatch batch, ItemRules rules, in RemoteEntityView remote, List<PointLight> lights, ImpactFeelOptions feel, bool plain, float animTime)
    {
        LootLook look = LootLook.Of(rules, in remote, loot, animTime, feel, plain);
        LootDropRenderer.Draw(batch, art, in remote, in look);

        // A rare beam lights the ground around it at night.
        (float _, float height) = LootDropRenderer.BeamOf(look.Rarity);
        if (height > 0f && !remote.IsLootLocked && look.Pose.Beam > 0f)
        {
            ColorRgba glow = RarityPalette.Of(look.Rarity);
            lights.Add(new PointLight(remote.Position + new Vector2(0f, -height * 0.25f), height * 1.6f * look.Pose.Beam, glow, 0.35f));
        }
    }
}
