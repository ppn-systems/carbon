// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.IO;
using System.Linq;
using System.Numerics;
using Carbon.App.Abstractions.World.Combat;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Rendering.Effects;
using Carbon.Contracts.Entities.Attacks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Creatures.Definitions;
using Carbon.Testing;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed class BurningGroundMarksTests
{
    private static readonly MonsterCatalog s_monsters =
        MonsterCompiler.LoadFromJson(File.ReadAllText(RepositoryPaths.ConfigFile("monsters.json")));

    [Fact]
    public void Update_ALingeringSpellThatStruck_BurnsAsLongAsTheCatalogSays()
    {
        AttackProfileDefinition ring = Lingering();
        BurningGroundMarks marks = new();

        marks.Update([Keeper(ring.AreaRadius, struck: 0f)], s_monsters, 0f);
        marks.Update([Keeper(ring.AreaRadius, struck: 0.1f)], s_monsters, 0.1f);

        marks.Count.Should().Be(1, "the same strike told again lights nothing new");
        marks.Update([Keeper(ring.AreaRadius, struck: null)], s_monsters, (ring.LingerTicks / 30f) - 0.2f);
        marks.Count.Should().Be(1);
        marks.Update([Keeper(ring.AreaRadius, struck: null)], s_monsters, 0.2f);
        marks.Count.Should().Be(0);
    }

    [Fact]
    public void Update_TheMonsterGone_PutsItsGroundOut()
    {
        BurningGroundMarks marks = new();
        marks.Update([Keeper(Lingering().AreaRadius, struck: 0f)], s_monsters, 0f);

        marks.Update([], s_monsters, 0.1f);

        marks.Count.Should().Be(0);
    }

    [Fact]
    public void Update_ASpellThatLeavesNothing_LightsNoGround()
    {
        BurningGroundMarks marks = new();

        marks.Update([Keeper(radius: 999f, struck: 0f)], s_monsters, 0f);

        marks.Count.Should().Be(0);
    }

    private static AttackProfileDefinition Lingering() => s_monsters.Definitions.ToArray()
        .Single(static m => m.ArchetypeId == RootFireKeeper.ArchetypeId).Attacks.First(static a => a.LingerTicks > 0);

    private static RemoteEntityView Keeper(float radius, float? struck) =>
        new(7UL, EntityKind.Monster, "k", Vector2.Zero, Vector2.Zero, 28f, 100f, 100f, RootFireKeeper.ArchetypeId)
        {
            Attack = new AttackPhaseView(
                AttackKind.Spell, AttackPhase.Active, 0f, new Vector2(100f, 100f), Vector2.UnitX, radius, 0f, default, 14, 1f, struck),
        };
}
