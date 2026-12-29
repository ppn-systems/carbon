// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Maps.Landmarks.Places;

namespace Carbon.Desktop.Rendering.World.SeaPlaces;

/// <summary>Every picture of the sunken places, each painted when it is first seen and kept.</summary>
internal sealed class SeaPictures
{
    private readonly SeaPicture?[] _wrecks = new SeaPicture?[SeaPlacePlan.Layouts * 2];
    private readonly SeaPicture?[] _temples = new SeaPicture?[SeaPlacePlan.Layouts * 2];
    private SeaPicture? _chest;

    public SeaPicture Wreck(SeaPlacePlan plan)
    {
        ref SeaPicture? held = ref _wrecks[(plan.Layout * 2) + (plan.Mirrored ? 1 : 0)];
        return LazyInitializer.EnsureInitialized(ref held, () =>
        {
            SeaSketch sketch = new(ShipwreckPainter.Width, ShipwreckPainter.Height);
            ShipwreckPainter.Paint(sketch, plan.Layout);
            return SeaPicture.Of(sketch, plan.Mirrored, ShipwreckPainter.AnchorX, ShipwreckPainter.AnchorY);
        });
    }

    public SeaPicture Temple(SeaPlacePlan plan)
    {
        ref SeaPicture? held = ref _temples[(plan.Layout * 2) + (plan.Mirrored ? 1 : 0)];
        return LazyInitializer.EnsureInitialized(ref held, () =>
        {
            SeaSketch sketch = new(TemplePainter.Width, TemplePainter.Height);
            TemplePainter.Paint(sketch, plan.Layout);
            return SeaPicture.Of(sketch, plan.Mirrored, TemplePainter.AnchorX, TemplePainter.AnchorY);
        });
    }

    public SeaPicture Chest()
    {
        if (_chest is null)
        {
            SeaSketch sketch = new(SeaChestPainter.Width, SeaChestPainter.Height);
            SeaChestPainter.Paint(sketch);
            _chest = SeaPicture.Of(sketch, mirrored: false, SeaChestPainter.AnchorX, SeaChestPainter.AnchorY);
        }

        return _chest;
    }
}
