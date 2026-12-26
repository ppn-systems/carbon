// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.World;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Layout;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Names over loot lying near the player, in the colour of its rarity: outlined text over a soft quad, gathered into heaps
/// by <see cref="LootLabelStack"/> and placed among the plates.
/// </summary>
internal sealed class LootLabelRenderer(LootDropTracker loot)
{
    private const float LabelRadiusSq = 175f * 175f;
    private const byte LockedAlpha = 160;

    private static readonly string[] s_more = BuildMore();

    private readonly LootLabelStack _stack = new();
    private readonly LootLabelSeating _seating = new();

    // The drops named this frame, as Layout saw them: the draw calls do not read the world's list again, which may
    // have lost or reordered entries since.
    private readonly RemoteEntityView[] _named = new RemoteEntityView[LootLabelStack.Capacity];

    private int _count;
    private float _lineHeight;
    private OverlayScale _scale = OverlayScale.One;

    /// <summary>
    /// Gets the screen y of the top of the names over the heap of the drop <paramref name="networkId"/>, as last placed;
    /// positive infinity for a drop with none.
    /// </summary>
    public float TextTopOf(ulong networkId)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_named[i].NetworkId == networkId)
            {
                return _stack.HighestLineOf(i) - _lineHeight; // infinite without a place
            }
        }

        return float.PositiveInfinity;
    }

    /// <summary>Gets the lines of this frame.</summary>
    public ReadOnlySpan<LootLine> Lines => _stack.Lines;

    /// <summary>Gathers the names of this frame and asks <paramref name="placement"/> for their places.</summary>
    public void Ask(in OverlayFrame frame, NameplatePlacement placement, NameplateMemories memories)
    {
        _lineHeight = frame.Scale.Span(MathF.Max(frame.Fonts.Ui.Metrics.LineHeight, frame.Fonts.Arcane.Metrics.LineHeight));
        _stack.Clear(frame.Scale, _lineHeight);
        _scale = frame.Scale;
        int named = 0;
        Span<char> buffer = stackalloc char[128];
        IWorldReadModel world = frame.World;
        GameFontSet fontSet = frame.Fonts;
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count && named < _named.Length; i++)
        {
            RemoteEntityView r = remotes[i];
            if (!IsLabelled(in r, in frame) || loot.IsHeld(r.NetworkId))
            {
                continue;
            }

            LootPose pose = loot.Pose(r.NetworkId, frame.Time, frame.Feel.ReduceMotion);
            Vector2 top = new(r.Position.X + pose.Offset.X, LootDropRenderer.IconTop(in r, in pose, frame.Plain));
            float width = frame.Scale.Span(FontOf(in r, fontSet).MeasureString(FormatLootLabel(in r, buffer), TextLayoutOptions.Default, 1f).Width + 8f);
            int rank = (int)LootDropRenderer.RarityOf(world.Items.Rules, in r);
            _named[named] = r;
            _stack.Add(named++, r.Position, frame.Camera.Camera.WorldToScreen(in top), width, rank);
        }

        _stack.Solve();
        _count = named;
        RectangleF body = world.LocalPlayerHealth > 0f ? frame.OnScreen(HeroOutline.LocalBox(world, frame.Art)) : default;
        // Grown by the air a place keeps and a pixel of rounding, so that "below their feet" is free of their art.
        body = body.Width > 0f ? body with { Height = body.Height + frame.Scale.Round(PlateRoom.Air) + 1f } : body;
        _seating.Ask(_stack, _named, (world.LocalPlayerInterpolatedPosition, body), placement, memories);
    }

    /// <summary>Takes the names to their places once <paramref name="placement"/> is solved; call it before the draw calls.</summary>
    public void Settle(NameplatePlacement placement, NameplateMemories memories, float dt, bool reduceMotion) =>
        _seating.Settle(_stack, _named, placement, memories, dt, reduceMotion);

    public void DrawGeometry(GeometryBatch batch, GameFontSet fonts, IWorldReadModel world)
    {
        Span<char> buffer = stackalloc char[128];
        foreach (ref readonly LootLine line in _stack.Lines)
        {
            if (!line.Shown)
            {
                continue;
            }

            ReadOnlySpan<char> label = this.TextOf(in line, world, fonts, buffer, out BitmapFont labelFont, out _);
            RectangleF quad = QuadOf(new Vector2(line.CentreX, line.Bottom), label, labelFont, _scale);
            NameplateStyle.DrawSoftQuad(batch, in quad, 1f, _scale);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, GameFontSet fonts, IWorldReadModel world)
    {
        Span<char> buffer = stackalloc char[128];
        foreach (ref readonly LootLine line in _stack.Lines)
        {
            if (!line.Shown)
            {
                continue;
            }

            ReadOnlySpan<char> label = this.TextOf(in line, world, fonts, buffer, out BitmapFont labelFont, out ColorRgba color);
            TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
            Vector2 pos = _scale.Units(line.CentreX - (size.Width * _scale.Pixels * 0.5f), line.Bottom - _scale.Span(size.Height));
            spriteBatch.DrawOutlinedString(labelFont, label, pos, color, UiPalette.TextOutline, 1f);
        }
    }

    /// <summary>Gets the soft quad of a label whose foot is <paramref name="foot"/>: measured with the font the label is drawn in.</summary>
    internal static RectangleF QuadOf(Vector2 foot, ReadOnlySpan<char> label, BitmapFont labelFont, OverlayScale scale)
    {
        TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
        float width = scale.Span(size.Width);
        float height = scale.Span(size.Height);
        float pad = scale.Round(4f);
        return new RectangleF(MathF.Floor(foot.X - (width * 0.5f)) - pad, MathF.Floor(foot.Y - height), width + (pad * 2f), height);
    }

    /// <summary>Gets the colour of the name of a drop of <paramref name="rarity"/>.</summary>
    internal static ColorRgba ColorOf(ItemRarity rarity) => rarity == ItemRarity.Common ? UiPalette.TextPrimary : RarityPalette.Of(rarity);

    internal static BitmapFont FontOf(in RemoteEntityView r, GameFontSet fonts) => r.WeaponUpgradeLevel > 0 ? fonts.Arcane : fonts.Ui;

    private static bool IsLabelled(in RemoteEntityView r, in OverlayFrame frame) =>
        r.Kind == EntityKind.LootDrop && !string.IsNullOrEmpty(r.Name) &&
        Vector2.DistanceSquared(frame.World.LocalPlayerInterpolatedPosition, r.Position) <= LabelRadiusSq &&
        !frame.IsMaskedOut(r.Position);

    // The words, font and colour of one line.
    private ReadOnlySpan<char> TextOf(
        in LootLine line,
        IWorldReadModel world,
        GameFontSet fonts,
        Span<char> buffer,
        out BitmapFont labelFont,
        out ColorRgba color)
    {
        if (line.Source < 0)
        {
            labelFont = fonts.Ui;
            color = UiPalette.TextPrimary;
            return s_more[Math.Min(line.More, s_more.Length - 1)];
        }

        ref readonly RemoteEntityView r = ref _named[line.Source];
        labelFont = FontOf(in r, fonts);
        color = ColorOf(LootDropRenderer.RarityOf(world.Items.Rules, in r));
        if (r.IsLootLocked)
        {
            color = color.WithAlpha(LockedAlpha);
        }

        return FormatLootLabel(in r, buffer);
    }

    private static string[] BuildMore()
    {
        string[] more = new string[LootLabelStack.Capacity];
        for (int i = 0; i < more.Length; i++)
        {
            more[i] = "+" + NumberText.Ungrouped(i);
        }

        return more;
    }

    private static ReadOnlySpan<char> FormatLootLabel(scoped in RemoteEntityView r, Span<char> buffer)
    {
        if (r.WeaponUpgradeLevel > 0)
        {
            int digits;
            if (buffer.Length > 2 &&
                (digits = GameText.Numbers.Quantity(r.WeaponUpgradeLevel, buffer[1..])) > 0 &&
                1 + digits + 1 + r.Name.Length <= buffer.Length)
            {
                buffer[0] = '+';
                int pos = 1 + digits;
                buffer[pos++] = ' ';
                r.Name.AsSpan().CopyTo(buffer[pos..]);
                return buffer[..(pos + r.Name.Length)];
            }

            return $"+{GameText.Numbers.Quantity(r.WeaponUpgradeLevel)} {r.Name}";
        }

        if (r.LootCount > 1)
        {
            if (r.Name.Length + 2 < buffer.Length)
            {
                r.Name.AsSpan().CopyTo(buffer);
                int pos = r.Name.Length;
                buffer[pos++] = ' ';
                buffer[pos++] = 'x';
                int digits = GameText.Numbers.Quantity(r.LootCount, buffer[pos..]);
                if (digits > 0)
                {
                    return buffer[..(pos + digits)];
                }
            }

            return $"{r.Name} x{GameText.Numbers.Quantity(r.LootCount)}";
        }

        return r.Name.AsSpan();
    }
}
