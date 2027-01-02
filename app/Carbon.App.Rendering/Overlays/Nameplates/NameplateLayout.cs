// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.App.Abstractions.World;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Common;
using Carbon.App.Rendering.Feedback;
using Carbon.App.Rendering.Overlays.Plates;
using Carbon.App.Rendering.World.Actors;
using Carbon.App.Rendering.World.Actors.Poses;
using Carbon.Contracts.Entities.Presence;
using Carbon.Graphics.Batching.Common;
using Carbon.Maps.Building;
using Carbon.Progression.Actors;

namespace Carbon.App.Rendering.Overlays.Nameplates;

/// <summary>
/// The frame of the plates over monsters, villagers, players, pets and the own character: who has one, and where each goes
/// so that none overlap. <see cref="OverlayLayout"/> solves the places and <see cref="NameplateRenderer"/> paints the result.
/// </summary>
internal sealed class NameplateLayout(NameplatePlacement placement, NameplateMemories memories)
{
    /// <summary>The id of the hero's own plate.</summary>
    public const ulong LocalPlateId = ulong.MaxValue;

    private readonly NameplatePlacement _placement = placement;
    private readonly NameplateMemories _memories = memories;
    private readonly PlateWriter _writer = new();
    private readonly NameplatePlate[] _plates = new NameplatePlate[NameplatePlacement.Capacity];
    private RectangleF _targetHead;
    private int _count;

    /// <summary>Gets the plates of the last <see cref="Ask"/>; one with no alpha is not drawn.</summary>
    public ReadOnlySpan<NameplatePlate> Plates => _plates.AsSpan(0, _count);

    /// <summary>Gets the box of the hero's own plate on screen, as last placed; empty when it has none.</summary>
    public RectangleF HeroPlateBox => this.PlateBoxOf(LocalPlateId);

    /// <summary>Gets the head of the target as <see cref="Ask"/> saw it; empty without a target.</summary>
    public RectangleF TargetHead => _targetHead;

    /// <summary>Chooses and sizes every plate of this frame and asks for its place.</summary>
    public void Ask(in OverlayFrame frame, in FigureViews views, in HeroViews own, in PlateRoll roll, float dt)
    {
        _targetHead = default;
        _count = 0;

        ulong target = frame.Feedback.TryResolveTargetEntity(own.Combat, views.Terrain, frame.Feedback.AimedWorldPosition, out RemoteEntityView current, out _)
            ? current.NetworkId
            : 0UL;
        ulong hovered = CombatFeedbackTracker.TryResolveHovered(views.Terrain, frame.Feedback.AimedWorldPosition, out RemoteEntityView aimed)
            ? aimed.NetworkId
            : 0UL;
        ulong primary = target != 0UL ? target : hovered;

        // ADR-202: where a life ends, no name crosses what is said of it.
        if (own.Combat.Death.View is { IsFinal: true })
        {
            return;
        }

        IReadOnlyList<RemoteEntityView> remotes = views.Terrain.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is EntityKind.Projectile or EntityKind.LootDrop || string.IsNullOrEmpty(r.Name) || frame.IsMaskedOut(r.Position))
            {
                continue;
            }

            this.Consider(in r, in frame, in views, in own, in roll, primary, r.NetworkId == target || r.NetworkId == hovered, dt);
        }

        if (frame.RealmTitles && own.Combat.LocalPlayerHealth > 0f && !string.IsNullOrWhiteSpace(views.Profile.ActiveCharacterName))
        {
            this.LayoutHero(in frame, in views, in own, in roll);
        }
    }

    /// <summary>Gets the box of the plate of <paramref name="id"/> on screen, as last placed; empty without one.</summary>
    public RectangleF PlateBoxOf(ulong id)
    {
        for (int i = 0; i < _count; i++)
        {
            if (_plates[i].Id == id && _placement.IsShown(i))
            {
                return _placement.RectOf(i);
            }
        }

        return default;
    }

    // Asks for a place for one actor, if it has a plate at all.
    private void Consider(
        in RemoteEntityView r,
        in OverlayFrame frame,
        in FigureViews views,
        in HeroViews own,
        in PlateRoll roll,
        ulong primary,
        bool isTarget,
        float dt)
    {
        float distSq = Vector2.DistanceSquared(views.Terrain.LocalPlayerInterpolatedPosition, r.Position);
        this.ShowFace(in r, in frame, in views);
        bool attacking = r.Kind == EntityKind.Monster && _memories.Attacking(r.NetworkId, r.AttackAnimRemaining > 0f, dt);
        bool goal = r.Kind == EntityKind.Npc && roll.Quests.IsGoalNpc(r.ArchetypeId);
        bool smith = r.Kind == EntityKind.Npc && (roll.Npcs.GetNpcCapabilities(r.ArchetypeId) & NpcCapabilities.ForgeArtisan) != 0 &&
            views.Terrain.ChunkWorld.Hand.ReachesPoint(views.Terrain.LocalPlayerInterpolatedPosition, r.Position, InteractionReach.TalkPx);
        PlateSubject subject = new(r.Kind, r.Rank, distSq, isTarget, PlateRule.IsHurt(in r), attacking, goal, smith);
        PlateContent shows = PlateRule.For(in subject);
        // A newcomer gets its plate once it is there (ADR-134).
        bool wanted = !shows.IsNothing && PlateNight.Shows(in r, distSq, frame.Darkness, frame.LightSpan) &&
            !(r.Kind == EntityKind.Monster && ArrivalBeats.IsArriving(r.Rank, r.ArrivalSeconds)) &&
            // A plate would give away one that lies hidden.
            (r.VisualEffects & ActorVisualEffectMask.Hidden) == 0;
        if (!wanted && _memories.AlphaOf(r.NetworkId) <= 0f)
        {
            return;
        }

        // It fades with what it said last.
        shows = _memories.Said(r.NetworkId, in shows, wanted);

        Vector2 crownWorld = FigureCrown.Over(in r, frame.Art, views);
        crownWorld.Y = MathF.Min(crownWorld.Y, FigureCrown.AboveCatch(views, frame.Art, in r, frame.Feel.ReduceMotion));
        Vector2 head = frame.Camera.Camera.WorldToScreen(in crownWorld);
        if (head.X < -90f || head.X > frame.Width + 90f || head.Y < -70f || head.Y > frame.Height + 70f)
        {
            return;
        }

        float bottom = MathF.Floor(head.Y);
        if (r.NetworkId == primary)
        {
            _targetHead = PlateClearance.HeadUnder(in frame, crownWorld);
            bottom = PlateClearance.Above(bottom, in _targetHead, frame.Scale);
        }

        NameplatePlate plate = new()
        {
            Id = r.NetworkId,
            Shows = shows,
            Wanted = wanted,
            Scale = frame.Scale,
            CentreX = MathF.Floor(head.X),
            Bottom = bottom,
            Attacking = r.AttackAnimRemaining > 0f,
        };
        _writer.Write(ref plate, in r, in frame, own.Combat, in roll);
        if (BoatAboard.Is(views.Terrain, views.Inventory, in r))
        {
            plate.Sail = PlateClearance.Sail(in frame, r.EquippedWeaponId, ActorClipResolver.Facing(in r), r.Position);
        }

        if (plate.BarWidth > 0f)
        {
            plate.Health = Math.Clamp(r.CurrentHealth / r.MaxHealth, 0f, 1f);
            plate.Ghost = frame.Feedback.GetEntityGhostRatio(r.NetworkId, r.CurrentHealth, r.MaxHealth);
        }

        Vector2 feet = new(r.Position.X, r.Position.Y + (r.Radius > 0f ? r.Radius : FigureBox.FootOffset));
        // A hovered actor beside a locked target yields to it.
        PlatePriority priority = !wanted ? PlatePriority.Leaving : r.NetworkId == primary ? PlatePriority.Target : PlatePriority.Near;
        this.Place(in plate, frame.Camera.Camera.WorldToScreen(in feet).Y, priority, distSq, mustShow: r.NetworkId == primary);
    }

    // Notes the face of whoever other plates should not lie on: another player, a villager, an elite monster or above.
    private void ShowFace(in RemoteEntityView r, in OverlayFrame frame, in FigureViews views)
    {
        if (r.Kind is EntityKind.Player or EntityKind.Npc || (r.Kind == EntityKind.Monster && r.Rank >= MonsterRank.Elite))
        {
            _placement.AddFace(r.NetworkId, PlateClearance.HeadUnder(in frame, FigureCrown.Over(in r, frame.Art, views)));
        }
    }

    private void LayoutHero(in OverlayFrame frame, in FigureViews views, in HeroViews own, in PlateRoll roll)
    {
        if (own.Combat.Death.IsLookingOn)
        {
            // ADR-202 D11: a light in the air has no name to show.
            return;
        }

        Vector2 feet = HeroOutline.LocalFeet(views, own, frame.Art);
        Vector2 crown = new(feet.X, feet.Y - HeroOutline.LocalHeight(views, own, frame.Art) - FigureCrown.Clearance);
        if (own.Combat.Needs.RestPicture.InBed)
        {
            crown = own.Combat.Needs.RestPicture.Over(crown, views.Terrain.ChunkWorld.TileSize, FigureCrown.Clearance);
        }

        Vector2 head = frame.Camera.Camera.WorldToScreen(in crown);
        if (head.X < -90f || head.X > frame.Width + 90f || head.Y < -70f || head.Y > frame.Height + 70f)
        {
            return;
        }

        bool wanted = PlateRule.ShowsHero(frame.Feedback.InFight(views.Terrain, own.Combat));
        if (!wanted && _memories.AlphaOf(LocalPlateId) <= 0f)
        {
            // Gone, it takes no room: numbers and the prompt stand where it was.
            return;
        }

        RectangleF body = frame.OnScreen(HeroOutline.LocalBox(views, own, frame.Art));
        NameplatePlate plate = new()
        {
            Id = LocalPlateId,
            Shows = new PlateContent(Name: true, TitleRow: true),
            Wanted = wanted,
            CentreX = MathF.Floor(head.X),
            Bottom = PlateClearance.Above(MathF.Floor(head.Y), in body, frame.Scale),
        };
        _writer.WriteHero(ref plate, in frame, own.Combat, views.Profile, roll.Achievements);
        if (BoatAboard.IsLocal(views, own))
        {
            plate.Sail = PlateClearance.Sail(in frame, HeroOutline.HeldItemId(views.Inventory), own.Combat.Pose.Facing, views.Terrain.LocalPlayerInterpolatedPosition);
        }

        PlatePriority priority = plate.Wanted ? PlatePriority.Near : PlatePriority.Leaving;
        this.Place(in plate, frame.Camera.Camera.WorldToScreen(in feet).Y, priority, 0f, mustShow: plate.Wanted);
    }

    /// <summary>Takes each plate to the place it was given and steps its fade, once the placing is solved.</summary>
    public void Settle(float dt, bool reduceMotion)
    {
        for (int i = 0; i < _count; i++)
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

    private void Place(in NameplatePlate plate, float feetY, PlatePriority priority, float distSq, bool mustShow)
    {
        RectangleF rect = PlateMeasure.Own(in plate, out float centre);
        int slot = _placement.Add(in rect, feetY, priority, distSq, _memories.SeatOf(plate.Id), mustShow, plate.Id);
        if (slot >= 0)
        {
            _count = Math.Max(_count, slot + 1);
            _plates[slot] = plate;
            _plates[slot].CentreX = centre;
            _plates[slot].Own = new Vector2(rect.X, rect.Y);
        }
    }
}
