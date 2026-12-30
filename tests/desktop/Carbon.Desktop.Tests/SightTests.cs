// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using Carbon.Contracts.Entities.Presence;
using Carbon.Desktop.Abstractions.World.Views;
using Carbon.Desktop.Audio.Tracking;
using Carbon.Desktop.Audio.Voices.Combat;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>Who is in sight, and what the arrows, the status effects and the creature choir make of it.</summary>
public sealed class SightTests
{
    private readonly NamedAudio _sound = NamedAudio.Create();

    [Fact]
    public void See_OneByOne_SaysComeHereAndGone()
    {
        SightMemory memory = new(4);

        memory.Look();
        Sighting first = memory.See(7);
        memory.Look();
        Sighting second = memory.See(7);
        memory.Look();
        bool gone = memory.IsGone(first.Slot);
        memory.Look();
        Sighting back = memory.See(7);

        (first.Here, first.Known).Should().Be((false, false));
        (second.Here, second.Known, second.Slot).Should().Be((true, true, first.Slot));
        gone.Should().BeTrue();
        (back.Here, back.Known, back.Slot).Should().Be((false, true, first.Slot), "it left and came back");
    }

    [Fact]
    public void See_RoomFullOfThoseInSight_DoesNotRememberTheNext_UntilOneHasLeft()
    {
        SightMemory memory = new(2);
        memory.Look();
        _ = memory.See(1);
        _ = memory.See(2);

        memory.See(3).IsRemembered.Should().BeFalse();

        memory.Look();
        _ = memory.See(2);
        memory.See(3).IsRemembered.Should().BeFalse("1 left just now and may still have to be said");
        memory.Look();
        _ = memory.See(2);
        memory.See(3).IsRemembered.Should().BeTrue();
        memory.Find(1).Should().Be(-1);
    }

    [Fact]
    public void Forget_LeavesNobody_AndTheNextLookIsTheFirst()
    {
        SightMemory memory = new(2);
        memory.Look();
        _ = memory.See(1);
        memory.Look();

        memory.Forget();
        memory.Look();

        memory.Find(1).Should().Be(-1);
        memory.IsFirstLook.Should().BeTrue();
    }

    [Fact]
    public void Arrows_AtTheFirstLook_AreNoNews_AndForgettingThemRingsNoHit()
    {
        ArrowVoice arrows = new(_sound.Audio);
        Frame(arrows, Arrow(1));
        Frame(arrows, Arrow(1), Arrow(2));
        _sound.Started.Should().ContainSingle("only the second one appeared").Which.Should().Contain("launch");

        arrows.Forget();
        Frame(arrows);

        _sound.Started.Should().HaveCount(1);
    }

    [Fact]
    public void Arrows_ThatVanish_Strike()
    {
        ArrowVoice arrows = new(_sound.Audio);
        Frame(arrows);
        Frame(arrows, Arrow(1));
        _sound.Started.Clear();

        Frame(arrows);
        Frame(arrows);

        _sound.Started.Should().ContainSingle();
    }

    [Fact]
    public void Statuses_OfOneWhoComesBack_SayNothingOfWhatWasGoingOn()
    {
        StatusVoice statuses = new(_sound.Audio);
        Frame(statuses, Actor(ActorVisualEffectMask.None));
        Frame(statuses, Actor(ActorVisualEffectMask.Slimed));
        _sound.Started.Should().HaveCount(1);

        Frame(statuses);
        Frame(statuses, Actor(ActorVisualEffectMask.Slimed));
        Frame(statuses, Actor(ActorVisualEffectMask.Slimed | ActorVisualEffectMask.WarHaste));

        _sound.Started.Should().HaveCount(2, "only the haste began while in sight");
    }

    private static void Frame(ArrowVoice arrows, params RemoteEntityView[] seen)
    {
        arrows.Look();
        foreach (RemoteEntityView arrow in seen)
        {
            arrows.Observe(in arrow);
        }

        arrows.Land();
    }

    private static void Frame(StatusVoice statuses, params RemoteEntityView[] seen)
    {
        statuses.Look();
        foreach (RemoteEntityView actor in seen)
        {
            statuses.Observe(in actor);
        }
    }

    private static RemoteEntityView Arrow(ulong id) =>
        new(id, EntityKind.Projectile, "arrow", new Vector2(64f, 0f), Vector2.Zero, 2f, 1f, 1f);

    private static RemoteEntityView Actor(ActorVisualEffectMask effects) =>
        new(5, EntityKind.Monster, "slime", new Vector2(64f, 0f), Vector2.Zero, 8f, 30f, 30f, VisualEffects: effects);
}
