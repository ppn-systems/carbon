// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.LootAndFishing;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// One frame of everything that has a place over the world: the plates and the heaps of loot names ask one
/// <see cref="NameplatePlacement"/>, which is solved once.
/// </summary>
internal sealed class OverlayLayout
{
    private readonly NameplatePlacement _placement = new();
    private readonly NameplateMemories _memories = new();
    private float _lastTime;

    public OverlayLayout(LootLabelLayout loot)
    {
        this.Loot = loot;
        this.Names = new NameplateLayout(_placement, _memories);
    }

    /// <summary>Gets the plates.</summary>
    public NameplateLayout Names { get; }

    /// <summary>Gets the names of the loot.</summary>
    public LootLabelLayout Loot { get; }

    /// <summary>Gets the plates of the last <see cref="Layout"/>; one with no alpha is not drawn.</summary>
    public ReadOnlySpan<NameplatePlate> Plates => this.Names.Plates;

    /// <summary>Gets the box of the hero's own plate on screen, as last placed; empty when it has none.</summary>
    public RectangleF HeroPlateBox => this.Names.HeroPlateBox;

    /// <summary>
    /// Gets the box on screen of the text over an entity, its plate or loot name, as last placed; empty without one.
    /// </summary>
    public RectangleF TextBoxOf(ulong id)
    {
        RectangleF plate = this.Names.PlateBoxOf(id);
        return plate.Width > 0f ? plate : this.Loot.NamesBoxOf(id);
    }

    /// <summary>Chooses, sizes and places everything of this frame.</summary>
    public void Layout(in OverlayFrame frame, in FigureViews views, in HeroViews own, in PlateRoll roll)
    {
        float dt = Math.Clamp(frame.Time - _lastTime, 0f, 0.1f);
        _lastTime = frame.Time;
        _placement.Clear(frame.Scale);
        _memories.BeginFrame();
        this.Names.Ask(in frame, in views, in own, in roll, dt);
        this.Loot.Ask(in frame, _placement, _memories, in views, in own);
        OverlayReserve reserve = PlateClearance.Of(in frame, this.Names.TargetHead, in views, in own);
        _placement.Solve(in reserve, dt);
        this.Names.Settle(dt, frame.Feel.ReduceMotion);
        this.Loot.Settle(_placement, _memories, dt, frame.Feel.ReduceMotion);
    }
}
