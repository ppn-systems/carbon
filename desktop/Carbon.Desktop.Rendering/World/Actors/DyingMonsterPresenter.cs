// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Rendering.World.Actors.Motion;
using System;
using System.Numerics;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Effects;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.Water;
using Carbon.Desktop.Rendering.World.Terrain;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Animation.Poses;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Desktop.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.Desktop.Rendering.World.Actors;

/// <summary>
/// Plays the death of the monsters that were killed. When one is first seen its pose, footing and the side of the blow are
/// taken once; a monster the hero's blade has not reached yet stands until it does. Per-entry bookkeeping lives in fixed
/// arrays, so drawing does not allocate.
/// </summary>
internal sealed class DyingMonsterPresenter(IVectorArtLibrary? art, FigureAnimator motion, JumpDustVfx dust)
{
    // Must match DyingMonsterBuffer.Capacity in the networking assembly, which is internal and not referenceable here.
    private const int MaxTracked = 32;
    private const float DustIntensity = 0.6f;
    private const float SplatDustIntensity = 0.45f;
    private const float BossTrauma = 0.6f;
    private const float BossTraumaUnits = 400f;

    private readonly DyingMonsterView[] _scratch = new DyingMonsterView[MaxTracked];
    private readonly Fallen[] _fallen = new Fallen[MaxTracked];
    private readonly int[] _slotOf = new int[MaxTracked];
    private readonly DeathCellPainter _cells = new();
    private ImpactFeelOptions _feel;

    /// <summary>Gets how many squares the bodies of this frame have given off.</summary>
    internal int CellsDrawn => _cells.Drawn;

    /// <summary>
    /// Takes the dying monsters <paramref name="world"/> reports this frame and returns how many. A monster seen for the
    /// first time is taken as it stands; one that lands this frame raises its dust, and a boss shakes the view.
    /// </summary>
    public int Collect(IWorldReadModel world, ImpactPresenter impact, ImpactFeelOptions feel, bool low, float animTime)
    {
        if (art is null)
        {
            return 0;
        }

        int count = world.CopyDyingMonstersTo(_scratch);
        this.ReleaseSlotsNoLongerDying(count);
        _cells.BeginFrame();
        _feel = feel;

        for (int i = 0; i < count; i++)
        {
            ref readonly DyingMonsterView entry = ref _scratch[i];
            int slot = this.FindSlot(entry.Entity.NetworkId);
            if (slot < 0)
            {
                slot = this.Take(world, in entry, animTime);
            }

            _slotOf[i] = slot;
            if (slot < 0)
            {
                continue;
            }

            ref Fallen fallen = ref _fallen[slot];

            FollowBlade(world, impact, in entry, ref fallen);
            fallen.Timeline = MonsterDeathTimeline.For(entry.Entity.Rank, low);
            fallen.Seconds = fallen.Awaiting ? -1f : entry.ElapsedSeconds - fallen.Wait;
            if (!fallen.Landed && fallen.Seconds >= fallen.Timeline.LandSeconds)
            {
                fallen.Landed = true;
                this.Land(world, impact, in fallen);
            }
        }

        return count;
    }

    /// <summary>Gets the ground point of collected monster <paramref name="index"/>.</summary>
    public Vector2 FootOf(int index) =>
        _slotOf[index] >= 0 ? _fallen[_slotOf[index]].Footing.Foot : _scratch[index].Entity.Position;

    /// <summary>The network id of collected monster <paramref name="index"/>.</summary>
    public ulong IdOf(int index) => _scratch[index].Entity.NetworkId;

    /// <summary>The last snapshot of collected monster <paramref name="index"/>.</summary>
    public RemoteEntityView EntityOf(int index) => _scratch[index].Entity;

    /// <summary>
    /// Gets the seconds until collected monster <paramref name="index"/> lies on the ground; 0 once it does, and infinity
    /// while the blade that killed it is still on its way.
    /// </summary>
    public float LandingIn(int index)
    {
        if (_slotOf[index] < 0)
        {
            return 0f;
        }

        ref readonly Fallen fallen = ref _fallen[_slotOf[index]];
        // Not known while the blade is on its way.
        return fallen.Awaiting ? float.PositiveInfinity : MathF.Max(0f, fallen.Timeline.LandSeconds - fallen.Seconds);
    }

    /// <summary>
    /// Gets the pose collected monster <paramref name="index"/> is drawn in this frame, its white already scaled by
    /// ReduceFlashes. While the blade is still on its way it stands as it was.
    /// </summary>
    public MonsterDeathFrame FrameOf(int index)
    {
        if (_slotOf[index] < 0)
        {
            return default;
        }

        ref readonly Fallen fallen = ref _fallen[_slotOf[index]];
        if (fallen.Seconds < 0f)
        {
            return new MonsterDeathFrame(0f, Vector2.One, 0f, 0f, 0f, 0, 1f, 1f);
        }

        MonsterDeathFrame frame = MonsterDeathPose.Sample(fallen.Seconds, fallen.Style, in fallen.Timeline, _feel.ReduceMotion);
        return frame with { HitFlash = _feel.ScaleFlash(frame.HitFlash) };
    }

    /// <summary>Gets what the body of collected monster <paramref name="index"/> stands in.</summary>
    internal ActorFooting FootingOf(int index) => _slotOf[index] >= 0 ? _fallen[_slotOf[index]].Footing : default;

    /// <summary>Draws the contact and sun shadows of the collected bodies, on the ground, before anything stands on it.</summary>
    public void DrawShadows(GeometryBatch batch, int count, in SunShadow.State sun)
    {
        for (int i = 0; i < count; i++)
        {
            if (_slotOf[i] < 0)
            {
                continue;
            }

            ref readonly Fallen fallen = ref _fallen[_slotOf[i]];
            MonsterDeathFrame frame = this.FrameOf(i);
            ActorFooting footing = fallen.Footing;
            if (footing.IsGrounded && frame.Opacity >= 0.5f)
            {
                // A body that lies casts a wide, low shadow.
                ActorFeedbackRenderer.DrawActorShadow(batch, in sun, footing.Foot + (fallen.Blow * frame.Push), footing.Radius * (1f + (0.5f * frame.Fall)), footing.Height * frame.Scale.Y * (1f - (0.6f * frame.Fall)), footing.Jump);
            }
        }
    }

    /// <summary>Draws collected monster <paramref name="index"/>: its body, the water around it and the squares it gives off.</summary>
    public void Draw(GeometryBatch batch, IWorldReadModel world, int index, bool isNight, bool plain, float animTime)
    {
        if (_slotOf[index] < 0 || art is null)
        {
            return;
        }

        ref readonly Fallen fallen = ref _fallen[_slotOf[index]];
        if (fallen.Rig is not CompiledVectorRig rig)
        {
            return;
        }

        RemoteEntityView monster = _scratch[index].Entity;
        MonsterDeathFrame frame = this.FrameOf(index);
        ActorFooting footing = fallen.Footing;
        float height = ActorClipResolver.DrawnHeight(rig, in monster);
        if (frame.Opacity > 0f)
        {
            WadingRenderer.Wade wade = footing.Wade;
            bool inWater = wade.IsWading && !footing.ClearOfWater;
            uint seed = (uint)monster.NetworkId;
            WaterFeel water = new(_feel.ReduceMotion, _feel.ReduceFlashes, plain);
            if (inWater)
            {
                WadingRenderer.DrawBehind(batch, footing.Foot, in wade, Vector2.Zero, animTime, seed, water);
            }

            // Alive until it lands: its eyes go out with it.
            bool lit = fallen.Seconds < fallen.Timeline.LandSeconds;
            RigOverlay overlays = RigRankLook.Lasting(monster.Rank, rig.IsElite, monster.CurrentHealth, monster.MaxHealth, fallen: fallen.Seconds >= 0f);
            if (lit)
            {
                overlays |= RigOverlay.HostileEyes | (isNight ? RigOverlay.NightGlow : RigOverlay.None) | WorldActorRenderer.StillOverlay(_feel);
            }
            else
            {
                overlays |= RigOverlay.Still;
            }

            Vector2 foot = footing.Foot + new Vector2(0f, inWater ? wade.Sink : 0f) - new Vector2(0f, footing.Jump);
            int bodyMark = WadingRenderer.BeginBody(batch, inWater);
            DrawBody(batch, rig, art, foot, ActorClipResolver.Facing(in monster), fallen.Blow, height, fallen.Pose, in frame, overlays, fallen.Loadout, fallen.Weapon);
            if (inWater)
            {
                WadingRenderer.DrawFront(batch, bodyMark, art, world.ChunkWorld.TileSize, footing.Foot, in wade, Vector2.Zero, DirectionExtensions.FromVector(ActorClipResolver.Facing(in monster), Direction8.South), animTime, seed, water);
            }
        }

        if (!_feel.ReduceMotion)
        {
            _cells.Draw(batch, in fallen.Timeline, fallen.Seconds, footing.Foot + (fallen.Blow * MonsterDeathPose.PushUnits) - new Vector2(0f, footing.Jump),
                footing.Radius, height, footing.Wade.IsWading, rig.ImpactMaterial, monster.NetworkId);
        }
    }

    /// <summary>Draws one body in <paramref name="frame"/> of its death, posed as it was caught.</summary>
    internal static void DrawBody(
        GeometryBatch batch,
        CompiledVectorRig rig,
        IVectorArtLibrary? art,
        Vector2 foot,
        Vector2 facing,
        Vector2 blow,
        float height,
        in FallenPose pose,
        in MonsterDeathFrame frame,
        RigOverlay overlays,
        in VisualEquipmentLoadout loadout = default,
        CompiledItemVectorArt? weapon = null)
    {
        float cell = WildPixels.Length(1.5f, WildPixels.Of(batch));
        VectorRigRenderer.DrawEntityRig(
            batch,
            rig,
            foot + (blow * frame.Push) + new Vector2(frame.Tremble * cell, -frame.Lift),
            frame.Falls ? Profile(facing, blow) : DirectionExtensions.FromVector(facing, Direction8.South),
            pose.Clip,
            pose.Time,
            pose.IsNormalized,
            targetHeightOverride: height,
            hitFlash: frame.HitFlash,
            equippedItem: weapon,
            equipment: loadout,
            art: art,
            overlays: overlays,
            opacity: frame.Opacity,
            squashY: frame.Scale.Y,
            layers: new RigPoseLayers { Fall = FallOf(rig, facing, blow, frame.Fall) },
            extraStretch: frame.Scale.X != 1f ? new Vector2(frame.Scale.X, 1f) : null);
    }

    /// <summary>
    /// Gets the fall of the rig's build for the side of the killing blow, <paramref name="progress"/> of the way down
    /// (ADR-179 D9).
    /// </summary>
    internal static PoseGesture FallOf(CompiledVectorRig rig, Vector2 facing, Vector2 blow, float progress) =>
        progress > 0f && rig.Build is { Gestures: { } gestures }
            ? new PoseGesture(Vector2.Dot(blow, facing) > 0.25f * facing.Length() ? gestures.FallenBack : gestures.FallenFront, progress)
            : default;

    // A body that goes down is seen from the side: front and back say nothing of which way it fell. One that faced up or
    // down keeps its back to where the blow drives it.
    private static Direction8 Profile(Vector2 facing, Vector2 blow)
    {
        float across = MathF.Abs(facing.X) > 0.3f ? facing.X : -blow.X;
        return across < 0f ? Direction8.West : Direction8.East;
    }

    private int Take(IWorldReadModel world, in DyingMonsterView entry, float animTime)
    {
        int slot = this.FreeSlot();
        if (slot < 0)
        {
            return slot;
        }

        RemoteEntityView monster = entry.Entity;
        _ = art!.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig);

        CompiledItemVectorArt? weapon = monster.EquippedWeaponId != 0 && art.TryGetItem(monster.EquippedWeaponId, out CompiledItemVectorArt? held) ? held : null;

        ActorFooting footing = ActorFooting.Remote(world, in monster, art);
        _fallen[slot] = new Fallen
        {
            Id = monster.NetworkId,
            Rig = rig,
            Style = rig?.DeathStyle ?? MonsterDeathStyle.Collapse,
            Pose = rig is null ? default : FallenPose.Caught(in monster, rig, motion, animTime, _feel.ReduceMotion, footing.Jump, motion.GaitOf(world.Monsters.Current, in monster, rig)),
            Footing = footing,
            // Until the hero is known to have dealt the blow, it is taken to have come from the front.
            Blow = Direction(-ActorClipResolver.Facing(in monster)),
            Loadout = new VisualEquipmentLoadout(
                monster.EquippedHeadId,
                monster.EquippedChestId,
                monster.EquippedLegsId,
                monster.EquippedFeetId,
                monster.EquippedWeaponId,
                monster.WeaponUpgradeLevel,
                monster.WeaponEnchantLines),
            Weapon = weapon,
        };
        return slot;
    }

    // Killed by a swing still in the air: it stands until the blade is drawn there, and its death goes the way that
    // swings. Asked every frame, as the blows are drained before the dying are copied.
    private static void FollowBlade(IWorldReadModel world, ImpactPresenter impact, in DyingMonsterView entry, ref Fallen fallen)
    {
        if (impact.IsKillPending(entry.Entity.NetworkId))
        {
            if (fallen.Awaiting || entry.ElapsedSeconds < HeroAttackTiming.MaxContactSeconds)
            {
                fallen.Awaiting = true;
                fallen.Blow = Direction(entry.Entity.Position - world.LocalPlayerInterpolatedPosition);
            }
        }
        else if (fallen.Awaiting)
        {
            fallen.Awaiting = false;
            fallen.Wait = entry.ElapsedSeconds;
        }
    }

    private static Vector2 Direction(Vector2 towards) =>
        towards.LengthSquared() > 1e-4f ? Vector2.Normalize(towards) : new Vector2(0f, -1f);

    private void Land(IWorldReadModel world, ImpactPresenter impact, in Fallen fallen)
    {
        // A dissolving body never meets the ground, and with reduced motion nothing falls.
        if (_feel.ReduceMotion || fallen.Style == MonsterDeathStyle.Dissolve)
        {
            return;
        }

        ActorFooting footing = fallen.Footing;
        float strength = fallen.Style == MonsterDeathStyle.Splat ? SplatDustIntensity : DustIntensity;
        dust.SpawnLanding(footing.Foot + (fallen.Blow * MonsterDeathPose.PushUnits), footing.Radius, strength, footing.Wade.IsWading);
        if (fallen.Timeline.IsBoss && _feel.ScreenShake &&
            Vector2.DistanceSquared(world.LocalPlayerInterpolatedPosition, footing.Foot) <= BossTraumaUnits * BossTraumaUnits)
        {
            impact.AddTrauma(BossTrauma);
        }
    }

    private void ReleaseSlotsNoLongerDying(int count)
    {
        for (int slot = 0; slot < MaxTracked; slot++)
        {
            if (_fallen[slot].Id != 0UL && !this.IsListed(_fallen[slot].Id, count))
            {
                _fallen[slot] = default;
            }
        }
    }

    private bool IsListed(ulong networkId, int count)
    {
        for (int i = 0; i < count; i++)
        {
            if (_scratch[i].Entity.NetworkId == networkId)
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
            if (_fallen[slot].Id == networkId)
            {
                return slot;
            }
        }

        return -1;
    }

    private int FreeSlot() => this.FindSlot(0UL);

    // What is taken once when a death starts, and the clock of it.
    private struct Fallen
    {
        public ulong Id;
        public CompiledVectorRig? Rig;
        public MonsterDeathStyle Style;
        public MonsterDeathTimeline Timeline;
        public FallenPose Pose;
        public ActorFooting Footing;
        public VisualEquipmentLoadout Loadout;
        public CompiledItemVectorArt? Weapon;
        public Vector2 Blow;
        public float Wait;
        public bool Awaiting;
        public float Seconds;
        public bool Landed;
    }
}
