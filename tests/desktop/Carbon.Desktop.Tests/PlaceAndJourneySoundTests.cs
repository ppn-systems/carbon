// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Common;
using Carbon.Desktop.Abstractions.Events;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Where the hero is decides the music, a journey leaves the fight behind, and the water is heard from its place.</summary>
public sealed class PlaceAndJourneySoundTests
{
    private const float Frame = 0.05f;

    [Fact]
    public void Music_InAGuildWar_IsTheDungeonsNotTheTowns()
    {
        using NamedAudio sound = NamedAudio.Create();
        WorldSoundDirector director = new(sound.Audio);

        director.Update(In("warfield", WorldKind.TownHub), [], Frame);

        director.DesiredMusic.Should().Be(AudioCueIds.MusicDungeon);
    }

    [Fact]
    public void Music_AfterAJourneyOutOfAFight_IsThePlaces()
    {
        using NamedAudio sound = NamedAudio.Create();
        WorldSoundDirector director = new(sound.Audio);
        director.Update(In("overworld", WorldKind.Overworld), [], Frame);
        director.OnStrikeContact(new StrikeImpactEvent(1, 2, Vector2.Zero, 5f, 50f, false, false, IsLocalAttacker: true, IsLocalVictim: false));
        director.Update(In("overworld", WorldKind.Overworld), [], Frame);

        director.Update(In("skyhaven", WorldKind.TownHub), [], Frame);

        director.DesiredMusic.Should().Be(AudioCueIds.MusicTown);
    }

    [Theory]
    [InlineData("move_splash")]
    [InlineData("fishing_land")]
    [InlineData("fishing_lift")]
    public void Water_AtTheFloat_IsHeardFromItsSide(string cue)
    {
        using NamedAudio sound = NamedAudio.Create();

        sound.Audio.PlayAt(cue, new Vector2(300f, 0f));

        sound.Pans.Should().ContainSingle().Which.Should().BePositive();
    }

    private static WorldSoundFrame In(string world, WorldKind kind) => new()
    {
        Around = new Surroundings { WorldId = world, WorldKind = kind, TileSize = 32f },
    };
}
