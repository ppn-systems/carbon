// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Camera;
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
using Carbon.Maps.Building;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Names over loot lying near the player, in the colour of its rarity: outlined text over a soft quad, placed by
/// <see cref="LootLabelStack"/>.
/// </summary>
internal sealed class LootLabelRenderer(LootDropTracker loot)
{
    private const float LabelRadiusSq = 175f * 175f;
    private const byte LockedAlpha = 160;

    private static readonly string[] s_more = BuildMore();

    private readonly LootLabelStack _stack = new();

    // The drops named this frame, as Layout saw them: the draw calls do not read the world's list again, which may
    // have lost or reordered entries since.
    private readonly RemoteEntityView[] _named = new RemoteEntityView[LootLabelStack.Capacity];

    private int _count;
    private float _lineHeight;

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
                return _stack.HighestLineOf(i) - _lineHeight;
            }
        }

        return float.PositiveInfinity;
    }

    /// <summary>Gets the lines of this frame.</summary>
    public ReadOnlySpan<LootLine> Lines => _stack.Lines;

    /// <summary>Places the names of this frame; call it before the draw calls.</summary>
    public void Layout(
        BitmapFont font,
        GameFontSet? fontSet,
        CameraRig2D cameraRig,
        IWorldReadModel world,
        BuildingGrid? buildings,
        HousesInView? interiorHouses,
        int activeBuilding,
        float animTime,
        bool reduceMotion)
    {
        _stack.Clear();
        int named = 0;
        Span<char> buffer = stackalloc char[128];
        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count && named < _named.Length; i++)
        {
            RemoteEntityView r = remotes[i];
            if (!IsLabelled(in r, world, buildings, interiorHouses, activeBuilding) || loot.IsHeld(r.NetworkId))
            {
                continue;
            }

            LootPose pose = loot.Pose(r.NetworkId, animTime, reduceMotion);
            Vector2 top = new(r.Position.X + pose.Offset.X, LootDropRenderer.IconTop(in r, in pose));
            float width = FontOf(in r, font, fontSet).MeasureString(FormatLootLabel(in r, buffer), TextLayoutOptions.Default, 1f).Width + 8f;
            int rank = (int)LootDropRenderer.RarityOf(world.Items.Rules, in r);
            _named[named] = r;
            _stack.Add(named++, r.Position, cameraRig.Camera.WorldToScreen(in top), width, rank);
        }

        _stack.Solve();
        _count = named;
        _lineHeight = MathF.Max(
            font.MeasureString("Ag", TextLayoutOptions.Default, 1f).Height,
            (fontSet?.Arcane ?? font).MeasureString("Ag", TextLayoutOptions.Default, 1f).Height);
    }

    public void DrawGeometry(GeometryBatch batch, BitmapFont font, GameFontSet? fontSet, IWorldReadModel world)
    {
        Span<char> buffer = stackalloc char[128];
        foreach (ref readonly LootLine line in _stack.Lines)
        {
            ReadOnlySpan<char> label = this.TextOf(in line, world, font, fontSet, buffer, out BitmapFont labelFont, out _);
            RectangleF quad = QuadOf(new Vector2(line.CentreX, line.Bottom), label, labelFont);
            NameplateStyle.DrawSoftQuad(batch, in quad, 1f);
        }
    }

    public void DrawText(SpriteBatch spriteBatch, BitmapFont font, GameFontSet? fontSet, IWorldReadModel world)
    {
        Span<char> buffer = stackalloc char[128];
        foreach (ref readonly LootLine line in _stack.Lines)
        {
            ReadOnlySpan<char> label = this.TextOf(in line, world, font, fontSet, buffer, out BitmapFont labelFont, out ColorRgba color);
            TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
            Vector2 pos = new(MathF.Floor(line.CentreX - (size.Width * 0.5f)), MathF.Floor(line.Bottom - size.Height));
            spriteBatch.DrawOutlinedString(labelFont, label, pos, color, UiPalette.TextOutline, 1, 1f);
        }
    }

    /// <summary>Gets the soft quad of a label whose foot is <paramref name="foot"/>: measured with the font the label is drawn in.</summary>
    internal static RectangleF QuadOf(Vector2 foot, ReadOnlySpan<char> label, BitmapFont labelFont)
    {
        TextMeasureOutcome size = labelFont.MeasureString(label, TextLayoutOptions.Default, 1f);
        return new RectangleF(MathF.Floor(foot.X - (size.Width * 0.5f)) - 4f, MathF.Floor(foot.Y - size.Height), size.Width + 8f, size.Height);
    }

    /// <summary>Gets the colour of the name of a drop of <paramref name="rarity"/>.</summary>
    internal static ColorRgba ColorOf(ItemRarity rarity) => rarity == ItemRarity.Common ? UiPalette.TextPrimary : RarityPalette.Of(rarity);

    internal static BitmapFont FontOf(in RemoteEntityView r, BitmapFont font, GameFontSet? fontSet) =>
        r.WeaponUpgradeLevel > 0 ? (fontSet?.Arcane ?? font) : font;

    private static bool IsLabelled(in RemoteEntityView r, IWorldReadModel world, BuildingGrid? buildings, HousesInView? interiorHouses, int activeBuilding) =>
        r.Kind == EntityKind.LootDrop && !string.IsNullOrEmpty(r.Name) &&
        Vector2.DistanceSquared(world.LocalPlayerInterpolatedPosition, r.Position) <= LabelRadiusSq &&
        (activeBuilding < 0 || interiorHouses is null || buildings is null || interiorHouses.IsWorldPositionInBuilding(buildings, r.Position, activeBuilding));

    // The words, font and colour of one line.
    private ReadOnlySpan<char> TextOf(
        in LootLine line,
        IWorldReadModel world,
        BitmapFont font,
        GameFontSet? fontSet,
        Span<char> buffer,
        out BitmapFont labelFont,
        out ColorRgba color)
    {
        if (line.Source < 0)
        {
            labelFont = font;
            color = UiPalette.TextPrimary;
            return s_more[Math.Min(line.More, s_more.Length - 1)];
        }

        ref readonly RemoteEntityView r = ref _named[line.Source];
        labelFont = FontOf(in r, font, fontSet);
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
            more[i] = string.Create(CultureInfo.InvariantCulture, $"+{i}");
        }

        return more;
    }

    private static ReadOnlySpan<char> FormatLootLabel(scoped in RemoteEntityView r, Span<char> buffer)
    {
        if (r.WeaponUpgradeLevel > 0)
        {
            if (buffer.Length > 2 &&
                r.WeaponUpgradeLevel.TryFormat(buffer[1..], out int digits, provider: CultureInfo.InvariantCulture) &&
                1 + digits + 1 + r.Name.Length <= buffer.Length)
            {
                buffer[0] = '+';
                int pos = 1 + digits;
                buffer[pos++] = ' ';
                r.Name.AsSpan().CopyTo(buffer[pos..]);
                return buffer[..(pos + r.Name.Length)];
            }

            return $"+{r.WeaponUpgradeLevel} {r.Name}";
        }

        if (r.LootCount > 1)
        {
            if (r.Name.Length + 2 < buffer.Length)
            {
                r.Name.AsSpan().CopyTo(buffer);
                int pos = r.Name.Length;
                buffer[pos++] = ' ';
                buffer[pos++] = 'x';
                if (r.LootCount.TryFormat(buffer[pos..], out int digits, provider: CultureInfo.InvariantCulture))
                {
                    return buffer[..(pos + digits)];
                }
            }

            return $"{r.Name} x{r.LootCount}";
        }

        return r.Name.AsSpan();
    }
}
