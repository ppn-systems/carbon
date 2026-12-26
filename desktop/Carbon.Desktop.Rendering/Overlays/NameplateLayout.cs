// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Contracts.Items;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Atmospherics;
using Carbon.Desktop.Rendering.Camera;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Desktop.Rendering.World.Fishing;
using Carbon.Desktop.Ui.Fonts;
using Carbon.Desktop.Ui.Skin;
using Carbon.Desktop.VectorArt;
using Carbon.Desktop.VectorArt.Animation;
using Carbon.Desktop.VectorArt.Characters;
using Carbon.Graphics.Animation.Directions;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;
using Carbon.Progression.Config;
using Carbon.Desktop.Rendering.World.Terrain.Roofs;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// Chooses what each plate over monsters, villagers, players, pets and the own character says and where it goes, so that
/// none overlap. <see cref="NameplateRenderer"/> paints the result.
/// </summary>
internal sealed class NameplateLayout
{
    // World units between the top of a figure and the foot of its plate.
    private const float CrownClearance = 4f;

    private const float NameplateRadiusSq = 380f * 380f;
    private const float VillagerRadiusSq = 160f * 160f;
    private const float DarkNameplateMinRadius = 135f;
    private const ulong LocalPlateId = ulong.MaxValue;

    // How much of the hero, from the hat down, no plate may cover.
    private const float HeadAndChest = 0.66f;

    // The head of the target in world units, from the top of its art down, and half its width.
    private const float TargetHeadHeight = 16f;
    private const float TargetHeadHalfWidth = 11f;

    // Screen pixels a plate keeps from the sail beside its owner.
    private const float SailGap = 6f;

    private readonly NameplatePlacement _placement = new();
    private readonly NameplateMemories _memories = new();
    private readonly NameplateTitleCache _titles = new();
    private readonly NameplatePlate[] _plates = new NameplatePlate[NameplatePlacement.Capacity];
    private RectangleF _targetHead;
    private float _lastTime;

    /// <summary>Gets the plates of the last <see cref="Layout"/>; one with no alpha is not drawn.</summary>
    public ReadOnlySpan<NameplatePlate> Plates => _plates.AsSpan(0, _placement.Count);

    /// <summary>
    /// Gets the screen y of the top of the plate of <paramref name="id"/>, as last placed; positive infinity when it has
    /// none on screen.
    /// </summary>
    public float TextTopOf(ulong id)
    {
        RectangleF box = this.BoxOf(id);
        return box.Width > 0f ? box.Y : float.PositiveInfinity;
    }

    /// <summary>Gets the box of the hero's own plate on screen, as last placed; empty when it has none.</summary>
    public RectangleF HeroPlateBox => this.BoxOf(LocalPlateId);

    private RectangleF BoxOf(ulong id)
    {
        for (int i = 0; i < _placement.Count; i++)
        {
            if (_plates[i].Id == id && _placement.IsShown(i))
            {
                return _placement.RectOf(i);
            }
        }

        return default;
    }

    /// <summary>Chooses, sizes and places every plate of this frame.</summary>
    public void Layout(
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CombatFeedbackTracker feedback,
        CameraRig2D cameraRig,
        BitmapFont font,
        GameFontSet? fontSet,
        int viewportWidth,
        int viewportHeight,
        float animTime,
        float nightDarkness,
        ReadOnlySpan<PointLight> lights,
        bool showRealmTitles,
        BuildingGrid? buildings,
        HousesInView? interiorHouses,
        int activeBuilding,
        RectangleF heroBadge,
        bool reduceMotion)
    {
        float dt = Math.Clamp(animTime - _lastTime, 0f, 0.1f);
        _lastTime = animTime;
        _placement.Clear();
        _memories.BeginFrame();
        _targetHead = default;

        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        bool filterExterior = activeBuilding >= 0 && interiorHouses is not null && buildings is not null;
        ulong target = feedback.TryResolveTargetEntity(world, world, feedback.AimedWorldPosition, out RemoteEntityView current, out _)
            ? current.NetworkId
            : 0UL;
        ulong hovered = CombatFeedbackTracker.TryResolveHovered(world, feedback.AimedWorldPosition, out RemoteEntityView aimed)
            ? aimed.NetworkId
            : 0UL;
        ProgressionConfig? progression = world.Progression?.Current;
        int heroLevel = progression?.StagePower.GetEquivalentStage(world.LocalPlayerPower) ?? 1;

        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is EntityKind.Projectile or EntityKind.LootDrop || string.IsNullOrEmpty(r.Name) ||
                (filterExterior && !interiorHouses!.IsWorldPositionInBuilding(buildings!, r.Position, activeBuilding)))
            {
                continue;
            }

            float distSq = Vector2.DistanceSquared(playerPos, r.Position);
            bool isTarget = r.NetworkId == target || r.NetworkId == hovered;
            float radiusSq = r.Kind == EntityKind.Npc ? VillagerRadiusSq : NameplateRadiusSq;
            // A newcomer gets its plate once it is there (ADR-134).
            bool wanted = (distSq <= radiusSq || isTarget) && ShouldShowMonsterOverlay(in r, distSq, nightDarkness, lights) &&
                !(r.Kind == EntityKind.Monster && ArrivalBeats.IsArriving(r.Rank, r.ArrivalSeconds));
            if (!wanted && _memories.AlphaOf(r.NetworkId) <= 0f)
            {
                continue;
            }

            Vector2 crownWorld = ResolveHeadCrownWorld(in r, art, world);
            crownWorld.Y = MathF.Min(crownWorld.Y, AboveCatch(world, art, in r, reduceMotion));
            Vector2 head = cameraRig.Camera.WorldToScreen(in crownWorld);
            if (head.X < -90f || head.X > viewportWidth + 90f || head.Y < -70f || head.Y > viewportHeight + 70f)
            {
                continue;
            }

            if (isTarget && r.NetworkId == (target != 0UL ? target : hovered))
            {
                _targetHead = OnScreen(cameraRig, new RectangleF(
                    crownWorld.X - TargetHeadHalfWidth, crownWorld.Y + CrownClearance, TargetHeadHalfWidth * 2f, TargetHeadHeight));
            }

            bool attacking = r.Kind == EntityKind.Monster && _memories.Attacking(r.NetworkId, r.AttackAnimRemaining > 0f, dt);
            NameplatePlate plate = new()
            {
                Id = r.NetworkId,
                Tier = NameplateTiers.Of(in r, isTarget, attacking),
                Wanted = wanted,
                CentreX = MathF.Floor(head.X),
                Bottom = MathF.Floor(head.Y),
                Attacking = r.AttackAnimRemaining > 0f,
                Accent = ResolveAccent(in r, art),
            };
            this.Describe(ref plate, in r, world, progression, font, fontSet, distSq, heroLevel, showRealmTitles);
            if (BoatAboard.Is(world, in r))
            {
                BesideSail(ref plate, art, r.EquippedWeaponId, ActorClipResolver.Facing(in r), r.Position, cameraRig);
            }

            float radius = r.Radius > 0f ? r.Radius : HeroOutline.FootOffset;
            Vector2 feet = new(r.Position.X, r.Position.Y + radius);
            float feetY = cameraRig.Camera.WorldToScreen(in feet).Y;

            if (plate.BarWidth > 0f)
            {
                plate.Health = Math.Clamp(r.CurrentHealth / r.MaxHealth, 0f, 1f);
                plate.Ghost = feedback.GetEntityGhostRatio(r.NetworkId, r.CurrentHealth, r.MaxHealth);
            }

            PlatePriority priority = !wanted ? PlatePriority.Leaving
                : isTarget ? PlatePriority.Target
                : PlatePriority.Near;
            this.Place(in plate, feetY, priority, distSq, mustShow: isTarget);
        }

        if (showRealmTitles && world.LocalPlayerHealth > 0f && !string.IsNullOrWhiteSpace(world.ActiveCharacterName))
        {
            this.LayoutLocal(world, art, cameraRig, font, fontSet, progression, viewportWidth, viewportHeight);
        }

        OverlayReserve reserve = this.Reserve(world, art, cameraRig, heroBadge);
        _placement.Solve(in reserve, dt);
        for (int i = 0; i < _placement.Count; i++)
        {
            ref NameplatePlate plate = ref _plates[i];
            bool shown = _placement.IsShown(i);
            if (shown)
            {
                RectangleF rect = _placement.RectOf(i);
                Vector2 offset = _memories.Move(plate.Id, _placement.SeatOf(i), new Vector2(rect.X, rect.Y) - plate.Own, dt, reduceMotion);
                plate.CentreX += offset.X;
                plate.Bottom += offset.Y;
            }

            plate.Alpha = _memories.Step(plate.Id, plate.Wanted, shown, dt);
        }
    }

    // What no plate may cover this frame, in a fixed order.
    private OverlayReserve Reserve(IWorldReadModel world, IVectorArtLibrary? art, CameraRig2D cameraRig, RectangleF heroBadge)
    {
        OverlayReserve reserve = default;
        bool alive = world.LocalPlayerHealth > 0f;
        if (alive)
        {
            RectangleF hero = HeroOutline.LocalBox(world, art);
            reserve.Add(OnScreen(cameraRig, hero with { Height = hero.Height * HeadAndChest }));
        }

        if (heroBadge.Width > 0f)
        {
            reserve.Add(OnScreen(cameraRig, heroBadge));
        }

        reserve.Add(in _targetHead);
        if (alive && BoatAboard.IsLocal(world) && BoatAboard.ArtOf(art, HeroOutline.HeldItemId(world)) is { } boat)
        {
            RectangleF sail = SailOutline.World(boat, world.LocalPlayerInterpolatedPosition, DirectionExtensions.FromVector(world.LocalFacingDirection, Direction8.South));
            if (sail.Width > 0f)
            {
                reserve.Add(OnScreen(cameraRig, sail));
            }
        }

        return reserve;
    }

    private static RectangleF OnScreen(CameraRig2D cameraRig, RectangleF world)
    {
        Vector2 min = new(world.X, world.Y);
        Vector2 max = new(world.X + world.Width, world.Y + world.Height);
        Vector2 a = cameraRig.Camera.WorldToScreen(in min);
        Vector2 b = cameraRig.Camera.WorldToScreen(in max);
        return new RectangleF(a.X, a.Y, b.X - a.X, b.Y - a.Y);
    }

    /// <summary>
    /// The point above a remote actor's head that its health bar, name and title hang from: the drawn height of its rig
    /// (rank and pet scale), raised by the saddle when it rides.
    /// </summary>
    internal static Vector2 ResolveHeadCrownWorld(in RemoteEntityView remote, IVectorArtLibrary? art, IWorldReadModel world)
    {
        float radius = remote.Radius > 0f ? remote.Radius : 7f;
        float footY = remote.Position.Y + radius;
        float worldHeight = MathF.Max(28f, radius * 3.8f);

        if (art is not null)
        {
            if (remote.Kind is EntityKind.Monster or EntityKind.Pet && art.TryGetMonster(remote.ArchetypeId, out CompiledVectorRig? mr))
            {
                worldHeight = ActorClipResolver.DrawnHeight(mr, in remote);
            }
            else if (remote.Kind == EntityKind.Npc && art.TryGetNpc(remote.ArchetypeId, out CompiledVectorRig? nr))
            {
                worldHeight = nr.WorldHeight;
            }
            else if (remote.Kind == EntityKind.Player && CharacterLookResolver.TryResolve(art, world.Races.Current, remote.Look, out CompiledVectorRig? cr, out _) && cr is not null)
            {
                worldHeight = HeroOutline.Height(art, cr, remote.EquippedHeadId);
            }
        }

        // A dead player lies on the ground, not in the saddle.
        float lift = remote.Kind == EntityKind.Player && (remote.MaxHealth <= 0f || remote.CurrentHealth > 0f)
            ? SaddleLift(art, world, remote.EquippedWeaponId, remote.VisualEffects, remote.Position)
            : 0f;
        return new Vector2(remote.Position.X, footY - worldHeight - lift - CrownClearance) +
            (BoatAboard.Is(world, in remote) ? Sailing(art, remote.EquippedWeaponId, ActorClipResolver.Facing(in remote)) : Vector2.Zero);
    }

    /// <summary>
    /// Where a plate must stay so as not to cover the fish an angler holds up, jumping or not; no limit without one
    /// (ADR-153 D10).
    /// </summary>
    internal static float AboveCatch(IWorldReadModel world, IVectorArtLibrary? art, in RemoteEntityView remote, bool reduceMotion)
    {
        if (remote.Cast.Cast != SeenCast.Landed)
        {
            return float.PositiveInfinity;
        }

        ActorFooting footing = ActorFooting.Remote(world, in remote, art);
        return SeenAngler.HoldsUpCatch(world, in remote, in footing, reduceMotion)
            ? remote.Position.Y - footing.Jump - FishingCatchPainter.HeldTop - CrownClearance
            : float.PositiveInfinity;
    }

    // How far the deck of a boat moves a sailor's plate from where they would stand.
    private static Vector2 Sailing(IVectorArtLibrary? art, uint heldItemId, Vector2 facing) =>
        BoatAboard.ArtOf(art, heldItemId) is { } boat
            ? BoatSeat.Of(boat, DirectionExtensions.FromVector(facing, Direction8.South))
            : Vector2.Zero;

    // The sail beside a sailor, on screen: their plate stands on their own side of it, in every view.
    private static void BesideSail(ref NameplatePlate plate, IVectorArtLibrary? art, uint heldItemId, Vector2 facing, Vector2 position, CameraRig2D cameraRig)
    {
        Direction8 direction = DirectionExtensions.FromVector(facing, Direction8.South);
        if (BoatAboard.ArtOf(art, heldItemId) is not { } boat)
        {
            return;
        }

        RectangleF sail = SailOutline.World(boat, position, direction);
        if (sail.Width > 0f)
        {
            plate.Sail = OnScreen(cameraRig, sail);
        }
    }

    // How far the saddle under a character raises their plate, 0 on foot.
    private static float SaddleLift(IVectorArtLibrary? art, IWorldReadModel world, uint heldItemId, ActorVisualEffectMask effects, Vector2 position) =>
        MountRiding.ArtUnder(art, world, heldItemId, effects, position) is { } mount ? RiderSeat.Lift(mount) : 0f;

    /// <summary>
    /// Hides passive monster HP bars and nameplates outside a tightened nocturnal radius unless lit by fire/magic or already engaged (ADR-068).
    /// </summary>
    internal static bool ShouldShowMonsterOverlay(in RemoteEntityView r, float distSq, float nightDarkness, ReadOnlySpan<PointLight> lights)
    {
        if (r.Kind != EntityKind.Monster || nightDarkness <= 0.05f ||
            NameplateTiers.IsHurt(in r) || r.AttackAnimRemaining > 0f)
        {
            return true;
        }

        float darkness = Math.Clamp(nightDarkness, 0f, 1f);
        float visibleRadius = 380f + ((DarkNameplateMinRadius - 380f) * darkness);
        if (distSq <= visibleRadius * visibleRadius)
        {
            return true;
        }

        for (int i = 0; i < lights.Length; i++)
        {
            ref readonly PointLight light = ref lights[i];
            if (light.Intensity <= 0.05f || light.Radius <= 1f)
            {
                continue;
            }

            float litRadius = light.Radius * 0.9f;
            if (Vector2.DistanceSquared(r.Position, light.Position) <= litRadius * litRadius)
            {
                return true;
            }
        }

        return false;
    }

    // Fills in what the plate shows for its tier: fonts, strings, colours and the size of its bar.
    private void Describe(
        ref NameplatePlate plate,
        in RemoteEntityView r,
        IWorldReadModel world,
        ProgressionConfig? progression,
        BitmapFont font,
        GameFontSet? fontSet,
        float distSq,
        int heroLevel,
        bool showRealmTitles)
    {
        bool boss = r.Rank == MonsterRank.Boss;
        bool hurt = NameplateTiers.IsHurt(in r);
        (plate.BarWidth, plate.BarHeight) = r.MaxHealth <= 0f ? (0f, 0f) : plate.Tier switch
        {
            NameplateTier.Full => (r.MaxHealth >= 120f ? 76f : 68f, 9f),
            NameplateTier.Named => (boss ? 72f : 52f, 6f),
            NameplateTier.SmallBar => (36f, 5f),
            NameplateTier.Tag => hurt ? (52f, 6f) : (0f, 0f),
            NameplateTier.Pip or _ => (0f, 0f),
        };
        plate.Fill = r.Kind switch
        {
            EntityKind.Player or EntityKind.Pet => new ColorRgba(34, 197, 94, 255),
            EntityKind.Npc => new ColorRgba(234, 179, 8, 255),
            EntityKind.Monster or EntityKind.Projectile or EntityKind.LootDrop or _ =>
                r.CurrentHealth > r.MaxHealth * 0.45f ? new ColorRgba(225, 29, 72, 255) : new ColorRgba(249, 115, 22, 255),
        };
        plate.Diamonds = plate.Tier switch
        {
            NameplateTier.Full => Math.Max(1, NameplateStyle.Diamonds(r.Rank)),
            NameplateTier.Named => NameplateStyle.Diamonds(r.Rank),
            NameplateTier.Pip or NameplateTier.SmallBar or NameplateTier.Tag or _ => 0,
        };
        if (plate.Tier is NameplateTier.Pip or NameplateTier.SmallBar)
        {
            return;
        }

        plate.NameFont = plate.Tier switch
        {
            NameplateTier.Named => fontSet?.Caption ?? font,
            NameplateTier.Full when boss => fontSet?.Display ?? font,
            NameplateTier.Full or NameplateTier.Tag or NameplateTier.Pip or NameplateTier.SmallBar or _ => font,
        };
        plate.RealmFont = fontSet?.Caption ?? font;

        bool isPlayer = r.Kind == EntityKind.Player;
        PowerRealmTierConfig? realm = isPlayer ? progression?.PowerRealms.Resolve(r.Power) : null;
        bool nearForge = r.Kind == EntityKind.Npc && distSq <= (StationReach.NpcPx * StationReach.NpcPx) &&
            (world.GetNpcCapabilities(r.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0;
        NameplateTitleKey key = new(
            r.Kind,
            r.Name,
            isPlayer ? world.GetGuildTag(r.Name) : string.Empty,
            isPlayer ? world.Achievements.GetTitle(r.Name) : string.Empty,
            realm?.Code ?? "forsaken_stray",
            plate.Tier == NameplateTier.Full ? r.Level : (ushort)0,
            nearForge,
            showRealmTitles,
            GameText.Current.Version);
        plate.Title = _titles.Get(r.NetworkId, in key, plate.NameFont, plate.RealmFont);
        plate.RealmColor = PowerRealmPalette.Accent(realm?.Tier ?? 1);
        plate.LevelColor = NameplateStyle.LevelColor(r.Level, heroLevel);
        plate.NameColor = r.Kind switch
        {
            EntityKind.Monster => r.Rank == MonsterRank.Normal ? NameplateStyle.Name : UiPalette.ResolveMonsterRankAppearance(r.Rank).Accent,
            EntityKind.Npc => NameplateStyle.Villager,
            EntityKind.Pet => NameplateStyle.Pet,
            EntityKind.Player or EntityKind.Projectile or EntityKind.LootDrop or _ => NameplateStyle.Player,
        };
    }

    private void LayoutLocal(
        IWorldReadModel world,
        IVectorArtLibrary? art,
        CameraRig2D cameraRig,
        BitmapFont font,
        GameFontSet? fontSet,
        ProgressionConfig? progression,
        int viewportWidth,
        int viewportHeight)
    {
        Vector2 playerPos = world.LocalPlayerInterpolatedPosition;
        Vector2 feet = HeroOutline.LocalFeet(world, art);
        Vector2 crown = new(feet.X, feet.Y - HeroOutline.LocalHeight(world, art) - CrownClearance);
        Vector2 head = cameraRig.Camera.WorldToScreen(in crown);
        if (head.X < -90f || head.X > viewportWidth + 90f || head.Y < -70f || head.Y > viewportHeight + 70f)
        {
            return;
        }

        PowerRealmTierConfig? realm = progression?.PowerRealms.Resolve(world.LocalPlayerPower);
        BitmapFont realmFont = fontSet?.Caption ?? font;
        NameplateTitleKey key = new(
            EntityKind.Player,
            world.ActiveCharacterName,
            string.Empty,
            world.Achievements.View.TitleId,
            realm?.Code ?? "forsaken_stray",
            0,
            false,
            true,
            GameText.Current.Version);
        NameplatePlate plate = new()
        {
            Id = LocalPlateId,
            Tier = NameplateTier.Tag,
            Wanted = true,
            CentreX = MathF.Floor(head.X),
            Bottom = MathF.Floor(head.Y),
            NameFont = font,
            RealmFont = realmFont,
            Title = _titles.Get(LocalPlateId, in key, font, realmFont),
            NameColor = NameplateStyle.Name,
            RealmColor = PowerRealmPalette.Accent(realm?.Tier ?? 1),
        };
        if (BoatAboard.IsLocal(world))
        {
            BesideSail(ref plate, art, HeroOutline.HeldItemId(world), world.LocalFacingDirection, playerPos, cameraRig);
        }

        this.Place(in plate, cameraRig.Camera.WorldToScreen(in feet).Y, PlatePriority.Near, 0f, mustShow: true);
    }

    // The room a plate takes: its rows from the bottom up.
    private void Place(in NameplatePlate plate, float feetY, PlatePriority priority, float distSq, bool mustShow)
    {
        float width = plate.BarWidth > 0f ? plate.BarWidth + (plate.Diamonds * NameplatePlate.DiamondStep * 2f) + 3f : 0f;
        float height = plate.BarWidth > 0f ? plate.BarHeight + 2f : 0f;
        if (plate.Title is { } title)
        {
            width = MathF.Max(width, MathF.Max(plate.NameRowWidth, title.RealmWidth) + (NameplatePlate.QuadPad * 2f));
            height += title.LineHeight + title.RealmHeight + (plate.BarWidth > 0f ? NameplatePlate.RowGap - 1f : 0f);
        }

        if (plate.Tier == NameplateTier.Pip)
        {
            width = height = NameplatePlate.PipSize + 4f;
        }

        float centre = plate.CentreX;
        if (plate.Sail.Width > 0f)
        {
            centre = centre < plate.Sail.X + (plate.Sail.Width * 0.5f)
                ? MathF.Floor(MathF.Min(centre, plate.Sail.X - SailGap - (width * 0.5f)))
                : MathF.Ceiling(MathF.Max(centre, plate.Sail.X + plate.Sail.Width + SailGap + (width * 0.5f)));
        }

        RectangleF rect = new(MathF.Floor(centre - (width * 0.5f)), plate.Bottom - height, width, height);
        int slot = _placement.Add(in rect, feetY, priority, distSq, _memories.SeatOf(plate.Id), mustShow);
        if (slot >= 0)
        {
            _plates[slot] = plate;
            _plates[slot].CentreX = centre;
            _plates[slot].Own = new Vector2(rect.X, rect.Y);
        }
    }

    private static ColorRgba ResolveAccent(in RemoteEntityView remote, IVectorArtLibrary? art)
    {
        if (remote.Kind == EntityKind.Monster)
        {
            return UiPalette.ResolveMonsterRankAppearance(remote.Rank).Accent;
        }

        return art is not null && remote.Kind == EntityKind.Npc && art.TryGetNpc(remote.ArchetypeId, out CompiledVectorRig? nr)
            ? nr.AccentColor
            : new ColorRgba(250, 204, 21, 255);
    }
}
