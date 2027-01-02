// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.World.Frame;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Actors.Badges;

/// <summary>
/// What the dark does not hide (ADR-231 D3, D6): drawn over the light of the night, for a rig whose markers shine in the
/// dark. One that is still hidden shows its two eyes and gives the ground no light; one that was struck is seen whole.
/// </summary>
internal static class NightEyes
{
    // Within this of the hero a hidden body is drawn whole; from the far end on, only as a shade over the ground.
    private const float ShadeNear = 80f;
    private const float ShadeFar = 160f;
    private const float ShadeLeast = 0.3f;

    /// <summary>
    /// Gets how much of the body of a hidden shade is drawn at <paramref name="distance"/> from the hero: in the dark
    /// its eyes are all there is of it (ADR-231 D3). One that strikes is drawn whole, for its sign has to be seen.
    /// </summary>
    public static float BodyOpacity(float distance, bool striking) =>
        striking ? 1f : Math.Clamp((ShadeFar - distance) / (ShadeFar - ShadeNear), ShadeLeast, 1f);

    public static void Draw(in WorldFrame frame, GeometryBatch batch, IVectorArtLibrary? art, IReadOnlyList<RemoteEntityView> others)
    {
        if (art is null)
        {
            return;
        }

        bool begun = false;
        for (int i = 0; i < others.Count; i++)
        {
            RemoteEntityView creature = others[i];
            if (creature.Kind != EntityKind.Monster || RemoteActorPresenter.IsDead(in creature) ||
                !art.TryGetMonster(creature.ArchetypeId, out CompiledVectorRig? rig) || rig is null || !rig.Markers.ShineInDark)
            {
                continue;
            }

            if (!begun)
            {
                batch.Begin(frame.ViewProj);
                begun = true;
            }

            MonsterClip clip = MonsterClip.Of(in creature, rig, frame.Time, creature.JumpHeight);
            Vector2 foot = creature.Position + new Vector2(0f, creature.Radius - creature.JumpHeight);
            Direction8 direction = DirectionExtensions.FromVector(ActorClipResolver.Facing(in creature), Direction8.South);
            if ((creature.VisualEffects & ActorVisualEffectMask.Hidden) != 0)
            {
                VectorRigRenderer.DrawEyes(batch, rig, foot, direction, clip.Clip, clip.Time, clip.IsNormalized, frame.Time + (creature.NetworkId % 11 * 0.47f));
            }
            else
            {
                VectorRigRenderer.DrawEntityRig(
                    batch, rig, foot, direction, clip.Clip, clip.Time, clip.IsNormalized,
                    targetHeightOverride: ActorClipResolver.DrawnHeight(rig, in creature),
                    overlays: RigOverlay.Struck,
                    overlayTime: frame.Time);
            }
        }

        if (begun)
        {
            batch.End();
        }
    }
}
