// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Ports;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Common.LightingAndWeather;
using Carbon.App.Rendering.Effects;
using Carbon.App.Rendering.Feedback.NumbersAndImpacts;
using Carbon.App.Rendering.World.Actors.Motion;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.App.VectorArt;
using Carbon.App.VectorArt.Animation;
using Carbon.App.VectorArt.Animation.Poses;
using Carbon.App.VectorArt.Characters;
using Carbon.App.VectorArt.Compiled;
using Carbon.App.VectorArt.Compiled.Rigs;
using Carbon.App.VectorArt.Rendering;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Geometry;

namespace Carbon.App.Rendering.World.Actors.Badges;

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
    /// Takes the dying monsters <paramref name="dying"/> reports this frame and returns how many. A monster seen for the
    /// first time is taken as it stands; one that lands this frame raises its dust, and a boss shakes the view.
    /// </summary>
    public int Collect(IWorldDyingMonsterView dying, in FigureViews views, IWorldCombatView combat, ImpactPresenter impact, in DrawMoment moment)
    {
        (ImpactFeelOptions feel, bool low, float animTime) = (moment.Feel, moment.Plain, moment.Time);
        if (art is null)
        {
            return 0;
        }

        int count = dying.CopyDyingMonstersTo(_scratch);
        this.ReleaseSlotsNoLongerDying(count);
        _cells.BeginFrame();
        _feel = feel;

        for (int i = 0; i < count; i++)
        {
            ref readonly DyingMonsterView entry = ref _scratch[i];
            int slot = this.FindSlot(entry.Entity.NetworkId);
            if (slot < 0)
            {
                slot = this.Take(in views, combat, in entry, animTime);
            }

            _slotOf[i] = slot;
            if (slot < 0)
            {
                continue;
            }

            ref Fallen fallen = ref _fallen[slot];

            FollowBlade(views.Terrain, impact, in entry, ref fallen);
            fallen.Timeline = MonsterDeathTimeline.For(entry.Entity.Rank, low);
            fallen.Seconds = fallen.Awaiting ? -1f : entry.ElapsedSeconds - fallen.Wait;
            if (!fallen.Landed && fallen.Seconds >= fallen.Timeline.LandSeconds)
            {
                fallen.Landed = true;
                this.Land(views.Terrain, impact, in fallen);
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
    public void Draw(GeometryBatch batch, IWorldTerrainView terrain, int index, bool isNight, bool plain, float animTime)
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
        FallenPose pose = PoseOf(in fallen, rig);
        if (frame.Opacity > 0f)
        {
            // A beast of the lava goes dark and goes down.
            WadingRenderer.Wade wade = LavaSwim.Sinking(footing.Wade, fallen.Seconds, height);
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
            DrawBody(batch, rig, art, foot, ActorClipResolver.Facing(in monster), fallen.Blow, height, pose, in frame, overlays, fallen.Loadout, fallen.Weapon);
            if (inWater)
            {
                WadingRenderer.DrawFront(batch, bodyMark, art, terrain.ChunkWorld.TileSize, footing.Foot, in wade, Vector2.Zero, DirectionExtensions.FromVector(ActorClipResolver.Facing(in monster), Direction8.South), animTime, seed, water);
            }
        }

        if (!_feel.ReduceMotion && fallen.Style != MonsterDeathStyle.Shadow)
        {
            _cells.Draw(batch, in fallen.Timeline, fallen.Seconds, footing.Foot + (fallen.Blow * MonsterDeathPose.PushUnits) - new Vector2(0f, footing.Jump),
                footing.Radius, height, footing.Wade.IsWading, rig.ImpactMaterial, monster.NetworkId);
        }
    }

    // The clip a shadow comes down in.
    private const string FoldClip = "death";

    // A shadow folds as it comes down; every other body keeps the pose it was caught in.
    private static FallenPose PoseOf(in Fallen fallen, CompiledVectorRig rig) =>
        fallen.Style == MonsterDeathStyle.Shadow && rig.TryGetAnimation(FoldClip, out _)
            ? new FallenPose(FoldClip, Math.Clamp(fallen.Seconds / fallen.Timeline.LandSeconds, 0f, 1f), true)
            : fallen.Pose;

    /// <summary>
    /// Draws what the dark does not hide of the collected bodies that go as shadows (ADR-231): the body, as it was seen,
    /// sinking out of sight, and its eyes, which go out last. Drawn after the lighting.
    /// </summary>
    public void DrawOverDark(GeometryBatch batch, int count, in Matrix4x4 viewProjection)
    {
        bool begun = false;
        for (int i = 0; i < count; i++)
        {
            if (_slotOf[i] < 0 || _fallen[_slotOf[i]].Rig is not CompiledVectorRig rig || _fallen[_slotOf[i]].Style != MonsterDeathStyle.Shadow)
            {
                continue;
            }

            if (!begun)
            {
                batch.Begin(viewProjection);
                begun = true;
            }

            ref readonly Fallen fallen = ref _fallen[_slotOf[i]];
            RemoteEntityView monster = _scratch[i].Entity;
            MonsterDeathFrame frame = this.FrameOf(i);
            FallenPose pose = PoseOf(in fallen, rig);
            Vector2 foot = fallen.Footing.Foot - new Vector2(0f, fallen.Footing.Jump);
            Vector2 facing = ActorClipResolver.Facing(in monster);
            DrawBody(batch, rig, art, foot, facing, fallen.Blow, ActorClipResolver.DrawnHeight(rig, in monster), pose, in frame, RigOverlay.Struck | RigOverlay.Still);
            if (fallen.Seconds < fallen.Timeline.EndSeconds - EyesGoOutSeconds)
            {
                VectorRigRenderer.DrawEyes(batch, rig, foot, DirectionExtensions.FromVector(facing, Direction8.South), pose.Clip, pose.Time, pose.IsNormalized);
            }
        }

        if (begun)
        {
            batch.End();
        }
    }

    private const float EyesGoOutSeconds = 0.08f;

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
            frame.Falls ? FallPose.Profile(facing, blow) : DirectionExtensions.FromVector(facing, Direction8.South),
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
            layers: new RigPoseLayers { Fall = FallPose.Of(rig, facing, blow, frame.Fall) },
            extraStretch: frame.Scale.X != 1f ? new Vector2(frame.Scale.X, 1f) : null);
    }

    private int Take(in FigureViews views, IWorldCombatView combat, in DyingMonsterView entry, float animTime)
    {
        int slot = this.FreeSlot();
        if (slot < 0)
        {
            return slot;
        }

        RemoteEntityView monster = entry.Entity;
        _ = art!.TryGetMonster(monster.ArchetypeId, out CompiledVectorRig? rig);

        CompiledItemVectorArt? weapon = monster.EquippedWeaponId != 0 && art.TryGetItem(monster.EquippedWeaponId, out CompiledItemVectorArt? held) ? held : null;

        ActorFooting footing = ActorFooting.Remote(views, in monster, art);
        _fallen[slot] = new Fallen
        {
            Id = monster.NetworkId,
            Rig = rig,
            Style = rig?.DeathStyle ?? MonsterDeathStyle.Collapse,
            Pose = rig is null ? default : FallenPose.Caught(in monster, rig, motion, animTime, _feel.ReduceMotion, footing.Jump, motion.GaitOf(combat.Monsters.Current, in monster, rig)),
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
    private static void FollowBlade(IWorldTerrainView terrain, ImpactPresenter impact, in DyingMonsterView entry, ref Fallen fallen)
    {
        if (impact.IsKillPending(entry.Entity.NetworkId))
        {
            if (fallen.Awaiting || entry.ElapsedSeconds < HeroAttackTiming.MaxContactSeconds)
            {
                fallen.Awaiting = true;
                fallen.Blow = Direction(entry.Entity.Position - terrain.LocalPlayerInterpolatedPosition);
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

    private void Land(IWorldTerrainView terrain, ImpactPresenter impact, in Fallen fallen)
    {
        // A dissolving body never meets the ground, and with reduced motion nothing falls.
        if (_feel.ReduceMotion || fallen.Style is MonsterDeathStyle.Dissolve or MonsterDeathStyle.Shadow)
        {
            return;
        }

        ActorFooting footing = fallen.Footing;
        float strength = fallen.Style == MonsterDeathStyle.Splat ? SplatDustIntensity : DustIntensity;
        dust.SpawnLanding(footing.Foot + (fallen.Blow * MonsterDeathPose.PushUnits), footing.Radius, strength, footing.Wade.IsWading);
        if (fallen.Timeline.IsBoss && _feel.ScreenShake &&
            Vector2.DistanceSquared(terrain.LocalPlayerInterpolatedPosition, footing.Foot) <= BossTraumaUnits * BossTraumaUnits)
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
