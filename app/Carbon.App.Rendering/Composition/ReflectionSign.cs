// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Exploration;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Containers;

namespace Carbon.App.Rendering.Composition;

/// <summary>
/// The reflection in a crystal (prompt 477): the hero's own figure as it looks now, mirrored, small and faint in the
/// colour of the crystal, broken by the edges of its faces, and a moment behind. Now and then it turns to the hero last.
/// Allocation-free.
/// </summary>
internal static class ReflectionSign
{
    /// <summary>How far behind the hero the reflection is, in seconds.</summary>
    public const float Late = 0.9f;

    // How strong it shows, how far its colours go to the crystal's, how tall it stands in the crystal.
    private const float Strength = 0.3f;
    private const float Tint = 0.75f;
    private const float Tall = 22f;

    // One in so many turns to the hero at its end, for this long.
    private const uint Turns = 3;
    private const float Turned = 1.2f;

    private static readonly ColorRgba s_crystal = new(0x8C, 0x6C, 0xD8, 0xFF);
    private static readonly ColorRgba s_edge = new(0x1A, 0x10, 0x30, 0xB0);

    /// <summary>Draws the figure in the crystal.</summary>
    public static void Draw(GeometryBatch batch, in Sign sign, HeroEcho echo, in FigureViews views, IVectorArtLibrary? art)
    {
        float shown = Math.Clamp(MathF.Min(sign.Age / 0.8f, (sign.Seconds - sign.Age) / 0.4f), 0f, 1f);
        if (shown <= 0f || art is null ||
            !CharacterLookResolver.TryResolve(
                art, views.Profile.Races.Current, views.Profile.LocalPlayerLook, out CompiledVectorRig? rig, out CharacterPalette palette) ||
            rig is null)
        {
            return;
        }

        (Vector2 then, Vector2 facing, bool moving) = echo.Ago(Late);
        Vector2 foot = sign.Place + new Vector2(Math.Clamp((sign.Place.X - then.X) * 0.08f, -7f, 7f), 5f);

        // Mirrored left to right; where it turns at the end, it turns to where the hero stands.
        bool turned = sign.Number % Turns == 0 && sign.Age > sign.Seconds - Turned;
        Vector2 looks = turned ? echo.Ago(0f).Position - sign.Place : new Vector2(-facing.X, facing.Y);

        ItemSlot held = views.Inventory.SelectedHotbarSlot < PlayerInventoryLayout.HotbarCount
            ? views.Inventory.GetInventorySlot(views.Inventory.SelectedHotbarSlot)
            : ItemSlot.Empty;
        CompiledItemVectorArt? equipped = null;
        if (held.ItemId != 0U)
        {
            _ = art.TryGetItem(held.ItemId, out equipped);
        }

        int mark = batch.BeginVeil();
        VectorRigRenderer.DrawEntityRig(
            batch, rig, foot, DirectionExtensions.FromVector(looks), moving && !turned ? "walk" : "idle", sign.Age, false,
            Tall, 0f, equipped, palette: palette,
            equipment: WornLoadout.Of(views.Inventory, (ushort)held.ItemId, held.UpgradeLevel, 0), art: art,
            opacity: Strength * shown);
        batch.EndVeil(mark, sign.Place.Y - 30f, sign.Place.Y + 6f, s_crystal, Tint);

        // The edges of the faces run across it.
        ColorRgba edge = new(s_edge.R, s_edge.G, s_edge.B, (byte)(s_edge.A * shown));
        float width = MathF.Max(1f, batch.MinLineThickness);
        batch.DrawLine(sign.Place + new Vector2(-9f, -28f), sign.Place + new Vector2(-2f, 6f), edge, width);
        batch.DrawLine(sign.Place + new Vector2(6f, -30f), sign.Place + new Vector2(3f, 6f), edge, width);
        batch.DrawLine(sign.Place + new Vector2(-12f, -8f), sign.Place + new Vector2(11f, -17f), edge, width);
    }
}
