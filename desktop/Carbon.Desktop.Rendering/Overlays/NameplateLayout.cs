// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Entities;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Rendering.Feedback;
using Carbon.Desktop.Rendering.World.Actors;
using Carbon.Desktop.Rendering.World.Boats;
using Carbon.Graphics.Batching.Common;

namespace Carbon.Desktop.Rendering.Overlays;

/// <summary>
/// The frame of the plates over monsters, villagers, players, pets and the own character: who has one, and where each goes
/// so that none overlap. <see cref="OverlayLayout"/> solves the places and <see cref="NameplateRenderer"/> paints the result.
/// </summary>
internal sealed class NameplateLayout(NameplatePlacement placement, NameplateMemories memories)
{
    /// <summary>The id of the hero's own plate.</summary>
    public const ulong LocalPlateId = ulong.MaxValue;

    // Screen pixels a plate keeps from the sail beside its owner.
    private const float SailGap = 6f;

    private readonly NameplatePlacement _placement = placement;
    private readonly NameplateMemories _memories = memories;
    private readonly PlateWriter _writer = new();
    private readonly NameplatePlate[] _plates = new NameplatePlate[NameplatePlacement.Capacity];
    private RectangleF _targetHead;
    private int _count;

    /// <summary>Gets the plates of the last <see cref="Ask"/>; one with no alpha is not drawn.</summary>
    public ReadOnlySpan<NameplatePlate> Plates => _plates.AsSpan(0, _count);

    /// <summary>
    /// Gets the screen y of the top of the plate of <paramref name="id"/>, as last placed; positive infinity when it has
    /// none on screen.
    /// </summary>
    public float TextTopOf(ulong id)
    {
        RectangleF box = this.PlateBoxOf(id);
        return box.Width > 0f ? box.Y : float.PositiveInfinity;
    }

    /// <summary>Gets the box of the hero's own plate on screen, as last placed; empty when it has none.</summary>
    public RectangleF HeroPlateBox => this.PlateBoxOf(LocalPlateId);

    /// <summary>Gets the head of the target as <see cref="Ask"/> saw it; empty without a target.</summary>
    public RectangleF TargetHead => _targetHead;

    /// <summary>Chooses and sizes every plate of this frame and asks for its place.</summary>
    public void Ask(in OverlayFrame frame, float dt)
    {
        _targetHead = default;
        _count = 0;

        IWorldReadModel world = frame.World;
        ulong target = frame.Feedback.TryResolveTargetEntity(world, world, frame.Feedback.AimedWorldPosition, out RemoteEntityView current, out _)
            ? current.NetworkId
            : 0UL;
        ulong hovered = CombatFeedbackTracker.TryResolveHovered(world, frame.Feedback.AimedWorldPosition, out RemoteEntityView aimed)
            ? aimed.NetworkId
            : 0UL;
        ulong primary = target != 0UL ? target : hovered;

        IReadOnlyList<RemoteEntityView> remotes = world.RemoteEntities;
        for (int i = 0; i < remotes.Count; i++)
        {
            RemoteEntityView r = remotes[i];
            if (r.Kind is EntityKind.Projectile or EntityKind.LootDrop || string.IsNullOrEmpty(r.Name) || frame.IsMaskedOut(r.Position))
            {
                continue;
            }

            this.Consider(in r, in frame, primary, r.NetworkId == target || r.NetworkId == hovered, dt);
        }

        if (frame.RealmTitles && world.LocalPlayerHealth > 0f && !string.IsNullOrWhiteSpace(world.ActiveCharacterName))
        {
            this.LayoutHero(in frame);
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
    private void Consider(in RemoteEntityView r, in OverlayFrame frame, ulong primary, bool isTarget, float dt)
    {
        IWorldReadModel world = frame.World;
        float distSq = Vector2.DistanceSquared(world.LocalPlayerInterpolatedPosition, r.Position);
        this.ShowFace(in r, in frame);
        bool attacking = r.Kind == EntityKind.Monster && _memories.Attacking(r.NetworkId, r.AttackAnimRemaining > 0f, dt);
        bool goal = r.Kind == EntityKind.Npc && world.Quests.IsGoalNpc(r.ArchetypeId);
        PlateSubject subject = new(r.Kind, r.Rank, distSq, isTarget, PlateRule.IsHurt(in r), attacking, goal);
        PlateContent shows = PlateRule.For(in subject);
        // A newcomer gets its plate once it is there (ADR-134).
        bool wanted = !shows.IsNothing && PlateNight.Shows(in r, distSq, frame.Darkness, frame.LightSpan) &&
            !(r.Kind == EntityKind.Monster && ArrivalBeats.IsArriving(r.Rank, r.ArrivalSeconds));
        if (!wanted)
        {
            // It fades with what it said within reach.
            shows = PlateRule.For(subject with { DistanceSq = 0f });
        }

        if (!wanted && (shows.IsNothing || _memories.AlphaOf(r.NetworkId) <= 0f))
        {
            return;
        }

        Vector2 crownWorld = FigureCrown.Over(in r, frame.Art, world);
        crownWorld.Y = MathF.Min(crownWorld.Y, FigureCrown.AboveCatch(world, frame.Art, in r, frame.Feel.ReduceMotion));
        Vector2 head = frame.Camera.Camera.WorldToScreen(in crownWorld);
        if (head.X < -90f || head.X > frame.Width + 90f || head.Y < -70f || head.Y > frame.Height + 70f)
        {
            return;
        }

        if (r.NetworkId == primary)
        {
            _targetHead = PlateClearance.HeadUnder(in frame, crownWorld);
        }

        NameplatePlate plate = new()
        {
            Id = r.NetworkId,
            Shows = shows,
            Wanted = wanted,
            Scale = frame.Scale,
            CentreX = MathF.Floor(head.X),
            Bottom = MathF.Floor(head.Y),
            Attacking = r.AttackAnimRemaining > 0f,
        };
        _writer.Write(ref plate, in r, in frame, distSq);
        if (BoatAboard.Is(world, in r))
        {
            plate.Sail = PlateClearance.Sail(in frame, r.EquippedWeaponId, ActorClipResolver.Facing(in r), r.Position);
        }

        if (plate.BarWidth > 0f)
        {
            plate.Health = Math.Clamp(r.CurrentHealth / r.MaxHealth, 0f, 1f);
            plate.Ghost = frame.Feedback.GetEntityGhostRatio(r.NetworkId, r.CurrentHealth, r.MaxHealth);
        }

        Vector2 feet = new(r.Position.X, r.Position.Y + (r.Radius > 0f ? r.Radius : HeroOutline.FootOffset));
        // A hovered actor beside a locked target yields to it.
        PlatePriority priority = !wanted ? PlatePriority.Leaving : r.NetworkId == primary ? PlatePriority.Target : PlatePriority.Near;
        this.Place(in plate, frame.Camera.Camera.WorldToScreen(in feet).Y, priority, distSq, mustShow: r.NetworkId == primary);
    }

    // Notes the face of whoever other plates should not lie on: another player, a villager, an elite monster or above.
    private void ShowFace(in RemoteEntityView r, in OverlayFrame frame)
    {
        if (r.Kind is EntityKind.Player or EntityKind.Npc || (r.Kind == EntityKind.Monster && r.Rank >= MonsterRank.Elite))
        {
            _placement.AddFace(r.NetworkId, PlateClearance.HeadUnder(in frame, FigureCrown.Over(in r, frame.Art, frame.World)));
        }
    }

    private void LayoutHero(in OverlayFrame frame)
    {
        IWorldReadModel world = frame.World;
        Vector2 feet = HeroOutline.LocalFeet(world, frame.Art);
        Vector2 crown = new(feet.X, feet.Y - HeroOutline.LocalHeight(world, frame.Art) - FigureCrown.Clearance);
        Vector2 head = frame.Camera.Camera.WorldToScreen(in crown);
        if (head.X < -90f || head.X > frame.Width + 90f || head.Y < -70f || head.Y > frame.Height + 70f)
        {
            return;
        }

        NameplatePlate plate = new()
        {
            Id = LocalPlateId,
            Shows = new PlateContent(Name: true, TitleRow: true),
            Wanted = PlateRule.ShowsHero(frame.InFight),
            CentreX = MathF.Floor(head.X),
            Bottom = MathF.Floor(head.Y),
        };
        _writer.WriteHero(ref plate, in frame);
        if (BoatAboard.IsLocal(world))
        {
            plate.Sail = PlateClearance.Sail(in frame, HeroOutline.HeldItemId(world), world.LocalFacingDirection, world.LocalPlayerInterpolatedPosition);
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

    // The room a plate takes: its rows from the bottom up.
    private void Place(in NameplatePlate plate, float feetY, PlatePriority priority, float distSq, bool mustShow)
    {
        OverlayScale scale = plate.Scale;
        float diamonds = plate.Marks * 2f;
        float width = plate.BarWidth > 0f ? plate.BarWidth + diamonds + scale.Line(3f) : 0f;
        float height = plate.BarWidth > 0f ? plate.BarHeight + scale.Line(2f) : 0f;
        if (plate.Title is not null)
        {
            float row = plate.TextWidth + (scale.Round(NameplatePlate.QuadPad) * 2f);
            width = MathF.Max(width, plate.BarWidth > 0f ? row : row + diamonds);
            height += plate.LineHeight + plate.RealmHeight + (plate.BarWidth > 0f ? scale.Round(NameplatePlate.RowGap - 1f) : 0f);
        }

        else if (plate.BarWidth <= 0f)
        {
            width = (diamonds * 0.5f) + scale.Round(4f);
            height = scale.Round(NameplatePlate.PipSize + 4f);
        }

        if (plate.Shows.Goal)
        {
            float sign = scale.Round((NameplatePlate.SignRadius * 2f) + 4f);
            width = MathF.Max(width, sign);
            height += sign;
        }

        float centre = plate.CentreX;
        if (plate.Sail.Width > 0f)
        {
            centre = centre < plate.Sail.X + (plate.Sail.Width * 0.5f)
                ? MathF.Floor(MathF.Min(centre, plate.Sail.X - scale.Round(SailGap) - (width * 0.5f)))
                : MathF.Ceiling(MathF.Max(centre, plate.Sail.X + plate.Sail.Width + scale.Round(SailGap) + (width * 0.5f)));
        }

        RectangleF rect = new(MathF.Floor(centre - (width * 0.5f)), plate.Bottom - height, width, height);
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
