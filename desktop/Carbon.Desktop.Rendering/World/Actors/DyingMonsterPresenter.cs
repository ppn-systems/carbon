// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Rendering;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Draws killed monsters that are playing their death collapse. Each entry is frozen on the <c>idle</c> clip at the time
/// it was first seen and gets one dust burst at its feet when it starts. Per-entry bookkeeping lives in a fixed array,
/// so drawing does not allocate.
/// </summary>
internal sealed class DyingMonsterPresenter
{
    // Must match DyingMonsterBuffer.Capacity in the networking assembly, which is internal and not referenceable here.
    private const int MaxTracked = 32;
    private const float DustIntensity = 0.6f;

    private readonly DyingMonsterView[] _scratch = new DyingMonsterView[MaxTracked];
    private readonly ulong[] _slotIds = new ulong[MaxTracked];
    private readonly float[] _slotFrozenTime = new float[MaxTracked];

    /// <summary>
    /// Takes the dying monsters <paramref name="world"/> reports this frame and returns how many. A monster seen for the
    /// first time is frozen at this moment and raises its dust.
    /// </summary>
    public int Collect(IWorldDyingMonsterView world, JumpDustVfx dust, float animTime)
    {
        int count = world.CopyDyingMonstersTo(_scratch);
        this.ReleaseSlotsNoLongerDying(count);

        for (int i = 0; i < count; i++)
        {
            RemoteEntityView monster = _scratch[i].Entity;
            if (this.FindSlot(monster.NetworkId) >= 0)
            {
                continue;
            }

            int slot = this.FreeSlot();
            if (slot >= 0)
            {
                _slotIds[slot] = monster.NetworkId;
                _slotFrozenTime[slot] = animTime;
                dust.SpawnLanding(this.FootOf(i), RadiusOf(in monster), DustIntensity, isWater: false);
            }
        }

        return count;
    }

    /// <summary>Gets the ground point of collected monster <paramref name="index"/>.</summary>
    public Vector2 FootOf(int index)
    {
        RemoteEntityView monster = _scratch[index].Entity;
        return new Vector2(monster.Position.X, monster.Position.Y + RadiusOf(in monster));
    }

    /// <summary>Draws collected monster <paramref name="index"/>.</summary>
    public void Draw(GeometryBatch batch, IVectorArtLibrary art, int index)
    {
        DyingMonsterView entry = _scratch[index];
        RemoteEntityView monster = entry.Entity;
        int slot = this.FindSlot(monster.NetworkId);
        if (slot < 0 || !art.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig))
        {
            return;
        }

        float height = ActorClipResolver.ResolveMonsterRankHeight(rig, monster.Rank);
        DrawDying(batch, rig, this.FootOf(index), monster.FacingDirection, height, entry.ElapsedSeconds, _slotFrozenTime[slot],
            (rig.IsElite || monster.Rank >= MonsterRank.Elite) ? RigOverlay.EliteCrown : RigOverlay.None);
    }

    /// <summary>The network id of collected monster <paramref name="index"/>.</summary>
    internal ulong IdOf(int index) => this._scratch[index].Entity.NetworkId;

    private static float RadiusOf(in RemoteEntityView monster) => monster.Radius > 0f ? monster.Radius : 7f;

    /// <summary>
    /// Draws one monster <paramref name="elapsed"/> seconds into its death, shaped by the rig's
    /// <see cref="CompiledVectorRig.DeathStyle"/>, frozen on <c>idle</c> at <paramref name="frozenTime"/>.
    /// </summary>
    internal static void DrawDying(GeometryBatch batch, CompiledVectorRig rig, Vector2 foot, Vector2 facing, float heightOverride, float elapsed, float frozenTime, RigOverlay overlays)
    {
        (float hitFlash, Vector2 scale, float tiltRadians, float rise, float opacity) = MonsterDeathPose.Sample(elapsed, rig.DeathStyle);
        if (opacity <= 0f)
        {
            return;
        }

        float height = heightOverride > 0f ? heightOverride : rig.WorldHeight;
        VectorRigRenderer.DrawEntityRig(
            batch,
            rig,
            foot - new Vector2(0f, rise * height),
            DirectionExtensions.FromVector(facing, Direction8.South),
            "idle",
            frozenTime,
            isNormalized: false,
            targetHeightOverride: heightOverride,
            hitFlash: hitFlash,
            overlays: overlays,
            opacity: opacity,
            squashY: scale.Y,
            tilt: SignedDeathTilt(facing, tiltRadians),
            extraStretch: scale.X != 1f ? new Vector2(scale.X, 1f) : null);
    }

    /// <summary>
    /// Applies the death tilt toward the monster's facing: it falls forward when it faces east or north-east and backward when it faces west.
    /// </summary>
    internal static float SignedDeathTilt(Vector2 facing, float magnitudeRadians) => facing.X < 0f ? -magnitudeRadians : magnitudeRadians;

    private void ReleaseSlotsNoLongerDying(int count)
    {
        for (int slot = 0; slot < MaxTracked; slot++)
        {
            if (this._slotIds[slot] == 0UL)
            {
                continue;
            }

            if (!this.IsListed(this._slotIds[slot], count))
            {
                this._slotIds[slot] = 0UL;
            }
        }
    }

    private bool IsListed(ulong networkId, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (this._scratch[i].Entity.NetworkId == networkId)
            {
                return true;
            }
        }

        return false;
    }

    private int FindSlot(ulong networkId)
    {
        for (int slot = 0; slot < MaxTracked; slot++)
        {
            if (this._slotIds[slot] == networkId)
            {
                return slot;
            }
        }

        return -1;
    }

    private int FreeSlot()
    {
        for (int slot = 0; slot < MaxTracked; slot++)
        {
            if (this._slotIds[slot] == 0UL)
            {
                return slot;
            }
        }

        return -1;
    }
}
