// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Worlds;
using Carbon.Contracts.Entities.Presence;
using Carbon.Contracts.Entities.Presence.S2C;
using Carbon.Contracts.Entities.Skills.S2C;
using Carbon.Contracts.Items.Inventory;
using Carbon.Desktop.Abstractions.Configuration.Launch;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Networking.Configuration;
using Carbon.Desktop.Networking.Core;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Networking.Replication;
using Carbon.Desktop.Networking.Session;
using Carbon.Items.Catalog;
using Carbon.Items.Definitions;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One running action for the hero and for the others: same step, same length, same end.</summary>
public sealed class RunningActionTests
{
    private const ulong Other = 700UL;
    private const double Frame = 1.0 / 30.0;

    [Fact]
    public async Task EveryActAndSkill_FourInARow_GoesTheSameForTheHeroAndAFigure()
    {
        MultiplayerSession session = Arrange();
        await using (session.ConfigureAwait(true))
        {
            RemoteEntitySession remotes = session.Feature<RemoteEntitySession>();
            ItemRules rules = ItemRules.LoadShippedDefaults();
            List<ActionAnimationKind> seen = [];

            foreach (PlayerAct act in Enum.GetValues<PlayerAct>().Where(static act => act != PlayerAct.None))
            {
                uint[] held = act == PlayerAct.Swing
                    ? [0, .. rules.Items.All.ToArray()
                        .Where(static item => item.Category is ItemCategory.Weapon or ItemCategory.Tool)
                        .Select(static item => item.Id)]
                    : [0U];
                foreach (uint item in held)
                {
                    _ = rules.Items.TryGet(item, out ItemArchetype? archetype);
                    ActionAnimationKind kind = ActionAnimationRules.KindOf(act, archetype);
                    seen.Add(kind);
                    Compare(session, kind, () =>
                    {
                        using PlayerActedEvent packet = new() { NetworkId = Other, Act = act, ItemId = (ushort)item, AimX = 90f };
                        session.Feature<OtherActsSession>().OnPlayerActedEvent(packet);
                    });
                }
            }

            foreach (SkillDefinition skill in SkillCatalog.Skills.All.ToArray().Where(static skill => skill.EffectKind != SkillEffectKind.PassiveMastery))
            {
                ActionAnimationKind kind = ActionAnimationRules.MapSkillAnimKind(skill.AnimArchetype);
                seen.Add(kind);
                Compare(session, kind, () =>
                {
                    using SkillCastEvent packet = new()
                    {
                        CasterNetworkId = Other,
                        AbilitySlot = (byte)skill.Id,
                        AimX = 90f,
                        SkillRank = 1,
                    };
                    session.Feature<OtherActsSession>().OnSkillCastEvent(packet);
                });
            }

            seen.Should().Contain([ActionAnimationKind.Punch, ActionAnimationKind.SwordSlash, ActionAnimationKind.Dig, ActionAnimationKind.SpinSlash]);
        }
    }

    // Four in a row, one a third of a second after the other so that a combo goes on, then to the end.
    private static void Compare(MultiplayerSession session, ActionAnimationKind kind, Action figure)
    {
        OwnActs own = session.Parts.Carried.Acts;
        for (int swing = 0; swing < 4; swing++)
        {
            figure();
            own.Pose(kind, 0U, Vector2.UnitX);
            RemoteEntityView view = session.RemoteEntities[0];
            ActionState hero = session.Pose.Action;
            view.ActiveActionKind.Should().Be(kind);
            hero.Kind.Should().Be(kind);
            view.ComboStep.Should().Be(hero.ComboStep, $"swing {swing} of {kind}");
            view.AttackAnimDuration.Should().Be(hero.DurationSeconds, $"swing {swing} of {kind}");
            for (int i = 0; i < 9; i++)
            {
                session.Update(Frame, Vector2.Zero, sprint: false);
            }
        }

        for (int frame = 0; session.Pose.Action.IsActive || session.RemoteEntities[0].ActiveActionKind != ActionAnimationKind.None; frame++)
        {
            frame.Should().BeLessThan(200, $"{kind} ends");
            session.Update(Frame, Vector2.Zero, sprint: false);
            session.RemoteEntities[0].AttackAnimRemaining.Should().Be(session.Pose.Action.RemainingSeconds, $"{kind} runs and ends alike");
        }

        // A pause longer than the combo's window before the next kind.
        for (int i = 0; i < 40; i++)
        {
            session.Update(Frame, Vector2.Zero, sprint: false);
        }
    }

    private static MultiplayerSession Arrange()
    {
        MultiplayerSession session = new(new ServerOptions(), new PathOptions());
        session.Feature<GameConfigSession>().Apply(SyncedStructureCatalogTests.Catalog(1, SyncedStructureCatalogTests.ShippedJson()));
        session.Parts.Scene.Inbox.ApplyZoneTransfer(WorldInboxEvent.ForZoneTransfer(
            playerNetworkId: 9UL,
            worldId: "skyhaven",
            worldKind: WorldKind.TownHub,
            generatorKind: "skyhaven",
            worldSeed: 50501UL,
            frequency: 0.02f,
            position: Vector2.Zero));
        using EntityEnteredViewEvent spawn = new()
        {
            NetworkId = Other,
            Kind = EntityKind.Player,
            Name = "other",
            PositionX = 40f,
            Radius = 8f,
            CurrentHealth = 30f,
            MaxHealth = 30f,
        };
        session.Feature<RemoteEntitySession>().OnEntityEnteredViewEvent(spawn);
        return session;
    }
}
