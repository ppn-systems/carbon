// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Common.Sidecar;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.Desktop.Abstractions.Singleplayer;
using Carbon.Desktop.Abstractions.Singleplayer.Storage;
using Carbon.Desktop.Gameplay.Input.HudPresses;
using Carbon.Desktop.Input;
using Carbon.Desktop.Networking.Player.Combat;
using Carbon.Desktop.Networking.Singleplayer;
using Carbon.Economy.Rules;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>One life on the client (ADR-202 D8, D11, D12): the store, the launch, the death held and the input left.</summary>
public sealed class OneLifeClientTests : IDisposable
{
    private static readonly WorldRules s_oneLife = new() { Difficulty = Difficulty.OneLife };

    private readonly string _root = Path.Combine(Path.GetTempPath(), $"carbon-onelife-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, recursive: true);
        }
    }

    [Fact]
    public void Store_AOneLifeWorld_NeverTakesCheatsOrChangesItsKind()
    {
        FileLocalWorldStore store = new(_root);

        LocalWorldEntry world = store.Create("Once", 1UL, allowCheats: true, GameMode.Creative, s_oneLife);
        LocalWorldEntry saved = store.Update(world.Id, "Once more", allowCheats: true, GameMode.Creative);

        saved.AllowCheats.Should().BeFalse();
        saved.CheatsUsed.Should().BeFalse();
        saved.DefaultGameMode.Should().Be(GameMode.Survival);
        Action softer = () => store.Update(world.Id, "Once", allowCheats: false, rules: WorldRules.Standard);
        softer.Should().Throw<InvalidOperationException>();
        LocalWorldEntry usual = store.Create("Often", 2UL);
        Action harder = () => store.Update(usual.Id, "Often", allowCheats: false, rules: s_oneLife);
        harder.Should().Throw<InvalidOperationException>();
    }

    [Fact]
    public void Store_AWorldTheHostMarked_IsListedAsEnded()
    {
        FileLocalWorldStore store = new(_root);
        LocalWorldEntry world = store.Create("Once", 1UL, rules: s_oneLife);
        store.List()[0].End.Should().BeNull();

        File.WriteAllText(Path.Combine(world.WorldDirectory, LocalWorldEnd.FileName), "day = 12\nrealm = forsaken_stray\n");

        store.List()[0].End.Should().Be(new LocalWorldEnd(12, "forsaken_stray"));
    }

    [Fact]
    public void Launch_AOneLifeWorld_TellsTheHostWhereToMarkItsEnd()
    {
        LocalWorldEntry world = new FileLocalWorldStore(_root).Create("Once", 1UL, rules: s_oneLife);

        (System.Diagnostics.ProcessStartInfo startInfo, _, _, _) = LocalHostLaunchOptions.CreateStartInfo("host", ".", world);

        startInfo.Environment["CARBON_SINGLEPLAYER_END_FILE"].Should().Be(Path.Combine(world.WorldDirectory, LocalWorldEnd.FileName));
        startInfo.Environment.ContainsKey("CARBON_SINGLEPLAYER_ALLOW_CHEATS").Should().BeFalse();
    }

    [Fact]
    public void Death_ThatEndedALife_OffersNoRespawnAndOnlyLooksOn()
    {
        int sent = 0;
        DeathSession session = new(
            _ =>
            {
                sent++;
                return Task.FromResult(OpStatus.Ok);
            },
            _ => null,
            static () => true);
        int lookedOn = 0;
        session.LookedOn += () => lookedOn++;
        using PlayerDiedEvent packet = new() { EndedOnDay = 7 };
        session.OnPlayerDiedEvent(packet);

        session.View!.Value.IsFinal.Should().BeTrue();
        session.TryRequestRespawn().Should().BeFalse();
        session.LookOn().Should().BeTrue();

        session.View.Should().BeNull();
        session.IsLookingOn.Should().BeTrue();
        session.EndedOnDay.Should().Be(7);
        session.LookOn().Should().BeFalse();
        session.OnPlayerDiedEvent(packet);
        session.View.Should().BeNull("a reminder does not take the looking away");
        (sent, lookedOn).Should().Be((0, 1));

        session.Reset();
        session.IsLookingOn.Should().BeFalse();
    }

    [Fact]
    public void Death_ThatCanBeRisenFrom_CannotBeLookedOnFrom()
    {
        DeathSession session = new(_ => Task.FromResult(OpStatus.Ok), _ => null, static () => true);
        using PlayerDiedEvent packet = new();
        session.OnPlayerDiedEvent(packet);

        session.LookOn().Should().BeFalse();
    }

    [Fact]
    public void Input_OfAnOnlooker_MovesTheViewAndActsOnNothing()
    {
        DesktopInputFrame pressed = default(DesktopInputFrame) with
        {
            MoveDirection = new Vector2(1f, 0f),
            Sprint = true,
            LeftClickPressed = true,
            EscapePressed = true,
        };

        DesktopInputFrame open = LookingOnInput.Of(in pressed, windowOpen: false);
        DesktopInputFrame inAWindow = LookingOnInput.Of(in pressed, windowOpen: true);

        open.Should().Be(default(DesktopInputFrame) with { MoveDirection = new Vector2(1f, 0f), Sprint = true, EscapePressed = true });
        inAWindow.LeftClickPressed.Should().BeTrue("the menu is still worked with the pointer");
    }
}
