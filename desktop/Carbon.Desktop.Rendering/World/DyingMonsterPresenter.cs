// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.VectorArt;
using Carbon.Desktop.Rendering.VectorArt.Animation;
using Carbon.Desktop.Rendering.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World;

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

    /// <summary>Draws every dying monster reported by <paramref name="world"/>.</summary>
    public void Draw(GeometryBatch batch, IWorldDyingMonsterView world, IVectorArtStore art, JumpDustEffect dust, float animTime)
    {
        int count = world.CopyDyingMonstersTo(_scratch);
        this.ReleaseSlotsNoLongerDying(count);

        for (int i = 0; i < count; i++)
        {
            DyingMonsterView entry = this._scratch[i];
            RemoteEntityView monster = entry.Entity;
            float radius = monster.Radius > 0f ? monster.Radius : 7f;
            Vector2 foot = new(monster.Position.X, monster.Position.Y + radius);

            int slot = this.FindSlot(monster.NetworkId);
            if (slot < 0)
            {
                slot = this.FreeSlot();
                if (slot < 0)
                {
                    continue;
                }

                this._slotIds[slot] = monster.NetworkId;
                this._slotFrozenTime[slot] = animTime;
                dust.SpawnLanding(foot, radius, DustIntensity, isWater: false);
            }

            (float hitFlash, float scaleY, float tiltRadians, float opacity) = MonsterDeathPose.Sample(entry.ElapsedSeconds);
            if (opacity <= 0f || !art.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig))
            {
                continue;
            }

            Direction8 direction = DirectionExtensions.FromVector(monster.FacingDirection, Direction8.South);
            float height = ActorClipResolver.ResolveMonsterRankHeight(rig, monster.Rank);
            VectorRigRenderer.DrawEntityRig(
                batch,
                rig,
                foot,
                direction,
                "idle",
                this._slotFrozenTime[slot],
                isNormalized: false,
                targetHeightOverride: height,
                hitFlash: hitFlash,
                overlays: (rig.IsElite || monster.Rank >= MonsterRank.Elite) ? RigOverlay.EliteCrown : RigOverlay.None,
                opacity: opacity,
                squashY: scaleY,
                tilt: SignedDeathTilt(monster.FacingDirection, tiltRadians));
        }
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
