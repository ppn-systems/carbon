// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Items.Definitions;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>Small rules both actor presenters share.</summary>
internal static class ActorMotion
{
    internal static float ForwardSpeed(Vector2 velocity, Vector2 facing) => facing.X < 0f ? -velocity.X : velocity.X;

    // Additive hurt layer weight from a hit flash timer that counts down from HurtWindow.Seconds.
    internal static float HurtLayerWeight(float hitFlashRemaining, float amplitude) =>
        hitFlashRemaining > 0f ? MonsterHurtPose.Weight(HurtWindow.Seconds - hitFlashRemaining) * amplitude : 0f;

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

    internal static ItemArchetype? HeldDefinition(IWorldReadModel world, uint itemId) =>
        itemId != 0U && world.Items.Rules.Items.TryGet(itemId, out ItemArchetype? def) ? def : null;

    /// <summary>Gets the best build tool the player's bag holds, 0 for none (<see cref="ItemRules.GetBestBuildTool"/>).</summary>
    public static uint BagBuildTool(IWorldReadModel world)
    {
        Span<ItemSlot> slots = stackalloc ItemSlot[PlayerInventoryLayout.TotalCapacity];
        world.CopyInventorySlots(slots);
        return world.Items.Rules.GetBestBuildTool(slots);
    }

    /// <summary>Puts the weight and small act of <paramref name="bearing"/> and the swing of <paramref name="springs"/> on <paramref name="layers"/>.</summary>
    public static RigPoseLayers Carrying(RigPoseLayers layers, in RigPoseLayers bearing, in RigPoseLayers springs) => layers with
    {
        SinkPixels = bearing.SinkPixels,
        LeanRadians = bearing.LeanRadians,
        Gesture = bearing.Gesture,
        GestureTime = bearing.GestureTime,
        GestureWeight = bearing.GestureWeight,
        CapeRadians = springs.CapeRadians,
        TailRadians = springs.TailRadians,
    };
}
