// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Rendering.Common;
using Carbon.Desktop.Rendering.Overlays.Nameplates;
using Carbon.Desktop.Rendering.Overlays.Plates;
using Carbon.Desktop.Rendering.World.Loot;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Layout;

namespace Carbon.Desktop.Rendering.Overlays.LootAndFishing;

/// <summary>
/// Where the names over loot lying near the player stand: gathered into heaps by <see cref="LootLabelStack"/> and placed
/// among the plates. <see cref="LootLabelRenderer"/> paints them.
/// </summary>
internal sealed class LootLabelLayout(LootDropTracker loot)
{
    private const float LabelRadiusSq = 175f * 175f;

    private readonly LootLabelStack _stack = new();
    private readonly LootLabelSeating _seating = new();

    // The drops named this frame, as Ask saw them: the draw calls do not read the world's list again, which may
    // have lost or reordered entries since.
    private readonly RemoteEntityView[] _named = new RemoteEntityView[LootLabelStack.Capacity];

    private int _count;
    private float _lineHeight;

    /// <summary>Gets the scale the names were last gathered at.</summary>
    public OverlayScale Scale { get; private set; } = OverlayScale.One;

    /// <summary>Gets the lines of this frame.</summary>
    public ReadOnlySpan<LootLine> Lines => _stack.Lines;

    /// <summary>Gets the drop a line with a <see cref="LootLine.Source"/> names.</summary>
    public ref readonly RemoteEntityView DropOf(in LootLine line) => ref _named[line.Source];

    /// <summary>
    /// Gets the box on screen of the names over the heap of the drop <paramref name="networkId"/>, as last placed; empty
    /// for a drop with none.
    /// </summary>
    public RectangleF NamesBoxOf(ulong networkId)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_named[i].NetworkId == networkId)
            {
                return _stack.BlockOf(i);
            }
        }

        return default;
    }

    /// <summary>Gathers the names of this frame and asks <paramref name="placement"/> for their places.</summary>
    public void Ask(
        in OverlayFrame frame, NameplatePlacement placement, NameplateMemories memories, in FigureViews views, in HeroViews own)
    {
        _lineHeight = frame.Scale.Span(MathF.Max(frame.Fonts.Ui.Metrics.LineHeight, frame.Fonts.Arcane.Metrics.LineHeight));
        _stack.Clear(frame.Scale, _lineHeight);
        this.Scale = frame.Scale;
        int named = 0;
        Span<char> buffer = stackalloc char[128];
        GameFontSet fontSet = frame.Fonts;
        IReadOnlyList<RemoteEntityView> remotes = views.Terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count && named < _named.Length; i++)
        {
            RemoteEntityView r = remotes[i];
            if (!IsLabelled(in r, in frame, views.Terrain) || loot.IsHeld(r.NetworkId))
            {
                continue;
            }

            LootPose pose = loot.Pose(r.NetworkId, frame.Time, frame.Feel.ReduceMotion);
            Vector2 top = new(r.Position.X + pose.Offset.X, LootDropRenderer.IconTop(in r, in pose, frame.Plain));
            float width = frame.Scale.Span(LootLabelText.FontOf(in r, fontSet).MeasureString(LootLabelText.Format(in r, buffer), TextLayoutOptions.Default, 1f).Width + 8f);
            int rank = (int)LootDropRenderer.RarityOf(views.Inventory.Items.Rules, in r);
            _named[named] = r;
            _stack.Add(named++, r.Position, frame.Camera.Camera.WorldToScreen(in top), width, rank);
        }

        _stack.Solve();
        _count = named;
        RectangleF body = own.Combat.LocalPlayerHealth > 0f ? frame.OnScreen(HeroOutline.LocalBox(views, own, frame.Art)) : default;
        // Grown by the air a place keeps and a pixel of rounding, so that "below their feet" is free of their art.
        body = body.Width > 0f ? body with { Height = body.Height + frame.Scale.Round(PlateRoom.Air) + 1f } : body;
        _seating.Ask(_stack, _named, (views.Terrain.LocalPlayerInterpolatedPosition, body), placement, memories);
    }

    /// <summary>Takes the names to their places once <paramref name="placement"/> is solved; call it before the draw calls.</summary>
    public void Settle(NameplatePlacement placement, NameplateMemories memories, float dt, bool reduceMotion) =>
        _seating.Settle(_stack, _named, placement, memories, dt, reduceMotion);

    private static bool IsLabelled(in RemoteEntityView r, in OverlayFrame frame, IWorldTerrainView terrain) =>
        r.Kind == EntityKind.LootDrop && !string.IsNullOrEmpty(r.Name) &&
        Vector2.DistanceSquared(terrain.LocalPlayerInterpolatedPosition, r.Position) <= LabelRadiusSq &&
        !frame.IsMaskedOut(r.Position);
}
