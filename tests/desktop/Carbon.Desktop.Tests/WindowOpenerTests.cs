// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Exploration;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Gameplay.Interaction;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Maps.Generators;
using Carbon.Maps.Streaming;
using Carbon.Progression.Actors;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>What the player stands at has one answer, for the click, the interact key and its prompt.</summary>
public sealed class WindowOpenerTests
{
    [Theory]
    [InlineData(NpcCapabilities.SkillMaster | NpcCapabilities.Trader, false, InteractionKind.Trade)]
    [InlineData(NpcCapabilities.ForgeArtisan | NpcCapabilities.Trader, false, InteractionKind.Trade)]
    [InlineData(NpcCapabilities.Auction | NpcCapabilities.Trader, false, InteractionKind.Trade)]
    [InlineData(NpcCapabilities.Trader, true, InteractionKind.Quest)]
    [InlineData(NpcCapabilities.SkillMaster, false, InteractionKind.SkillMaster)]
    [InlineData(NpcCapabilities.ForgeArtisan, false, InteractionKind.Forge)]
    [InlineData(NpcCapabilities.TownGuard, false, InteractionKind.None)]
    public async Task TheInteractKey_ChoosesWhatTheClickWouldOpen(NpcCapabilities capabilities, bool talkGoal, InteractionKind expected)
    {
        WindowOpener.KindOf(capabilities, talkGoal).Should().Be(expected);

        const ushort Archetype = 7;
        SubstituteWorldSession session = new();
        await using (session.ConfigureAwait(true))
        {
            session.Inner.IsReady.Returns(true);
            session.Inner.ChunkWorld.Returns(new ChunkWorld2D(new ProceduralWorldGenerator(11UL)));
            session.Inner.LocalPlayerInterpolatedPosition.Returns(new Vector2(100f, 100f));
            session.Inner.GetNpcCapabilities(Archetype).Returns(capabilities);
            if (talkGoal)
            {
                _ = session.TalkGoals.Add(Archetype);
            }

            session.Inner.RemoteEntities.Returns(
                [new RemoteEntityView(1UL, EntityKind.Npc, "npc", new Vector2(128f, 100f), Vector2.Zero, 8f, 200f, 200f, ArchetypeId: Archetype)]);

            new InteractionController(session).Refresh().Kind.Should().Be(expected);
        }
    }
}
