// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Ports;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Definitions;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Small rules both actor presenters share.</summary>
internal static class ActorMotion
{
    internal static float ForwardSpeed(Vector2 velocity, Vector2 facing) => facing.X < 0f ? -velocity.X : velocity.X;

    // The far half of an effect that surrounds its caster; DrawActionTrails paints the rest over the figures.
    internal static void DrawBehindFigure(GeometryBatch batch, Vector2 position, in ActionState action)
    {
        if (action.IsActive && ActorClipResolver.ReleaseVfxProgress(action.Kind, action.ComboStep, action.Progress) is float progress)
        {
            ActionVfxRenderer.DrawBehind(batch, position, action.Kind, progress);
        }
    }

    /// <summary>The layers of a character with the hit its face answers; one that lies on the ground feels none.</summary>
    internal static RigPoseLayers WithHit(in RigPoseLayers layers, float hitFlashRemaining, bool down) =>
        layers with { HitRemaining = down ? 0f : hitFlashRemaining };

    internal static ItemArchetype? HeldDefinition(IWorldInventoryView inventory, uint itemId) =>
        itemId != 0U && inventory.Items.Rules.Items.TryGet(itemId, out ItemArchetype? def) ? def : null;

    /// <summary>Gets the best build tool the player's bag holds, 0 for none (<see cref="ItemRules.GetBestBuildTool"/>).</summary>
    public static uint BagBuildTool(IWorldInventoryView inventory)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        inventory.CopyInventorySlots(slots);
        return inventory.Items.Rules.GetBestBuildTool(slots);
    }
}
