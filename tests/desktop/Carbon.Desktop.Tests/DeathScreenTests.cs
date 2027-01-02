// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.App.Abstractions.Localization;
using Carbon.App.Abstractions.World.Views;
using Carbon.App.Hud.Banners;
using Carbon.App.Hud.Composition;
using Carbon.App.Hud.Elements;
using Carbon.App.Networking.Player.Combat;
using Carbon.App.VectorArt;
using Carbon.Contracts.Common;
using Carbon.Contracts.Entities.Death;
using Carbon.Contracts.Entities.Death.S2C;
using Carbon.App.Gameplay.Input.HudPresses;
using Carbon.Desktop.Tests.Fakes;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.OpenGL.Abstractions;
using Carbon.Testing;
using FluentAssertions;
using NSubstitute;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>
/// ADR-031 client side: the server's <see cref="PlayerDiedEvent"/> push opens the death screen, and Respawn (Enter or the
/// button) sends exactly one <c>RespawnCharacter</c> until the server answers. The dropped gold is shown (ADR-122 D1).
/// </summary>
public sealed class DeathScreenTests : IDisposable
{
    private const int Width = 1280;
    private const int Height = 720;

    // The screen reads the death from the port it was built with, so the HUD stands on the session the test sends through.
    private readonly RecordingWorldSession _session = new();
    private readonly HudOverlay _hud;

    public DeathScreenTests() =>
        _hud = new HudOverlay(_session, Substitute.For<IGraphicsDevice>(), new HudStores(string.Empty, TestMachine.Resources), Substitute.For<IVectorArtLibrary>());

    public void Dispose()
    {
        _hud.Dispose();
        _session.DisposeAsync().AsTask().GetAwaiter().GetResult();
    }

    [Fact]
    public void OnPlayerDeath_MonsterKill_OpensTheDeathScreenWithTheKiller()
    {
        DeathSession death = new(_ => Task.FromResult(OpStatus.Ok), id => id == 40 ? "monster.wild_slime.name" : null, static () => true);
        death.View.Should().BeNull("a living player sees no death screen");

        using PlayerDiedEvent packet = new() { Cause = DeathCause.Monster, KillerArchetypeId = 40 };
        death.OnPlayerDiedEvent(packet);

        death.View.Should().Be(new DeathView(DeathCause.Monster, 40, "monster.wild_slime.name"));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void GetText_DeathThatDropped1250Gold_SaysHowMuchAndCountsDown(bool pending)
    {
        ManualClock clock = new();
        DeathSession session = new(_ => Task.FromResult(OpStatus.Ok), _ => null, static () => true, clock);
        using PlayerDiedEvent packet = new() { Cause = DeathCause.Starvation, GoldDropped = 1250L, LootLifetimeSeconds = 300 };
        session.OnPlayerDiedEvent(packet);
        DeathView death = session.View!.Value;
        DeathScreenWidget widget = new();

        widget.GetText(in death, pending).LootLine.Should().Be(GameText.Format("death.gold_dropped", new TextArg("gold", 1250L), new TextArg("time", "5:00")));
        clock.Advance(TimeSpan.FromSeconds(60.5));
        widget.GetText(in death, pending).LootLine.Should().Be(GameText.Format("death.gold_dropped", new TextArg("gold", 1250L), new TextArg("time", "4:00")));
        clock.Advance(TimeSpan.FromSeconds(240));
        widget.GetText(in death, pending).LootLine.Should().BeEmpty("the gold is gone");
    }

    [Theory]
    [InlineData(0L, (ushort)300)]
    [InlineData(0L, (ushort)0)]
    public void GetText_DeathThatDroppedNothing_SaysNothingAboutGold(long gold, ushort lifetime)
    {
        DeathSession session = new(_ => Task.FromResult(OpStatus.Ok), _ => null, static () => true);
        using PlayerDiedEvent packet = new() { Cause = DeathCause.Starvation, GoldDropped = gold, LootLifetimeSeconds = lifetime };
        session.OnPlayerDiedEvent(packet);
        DeathView death = session.View!.Value;

        new DeathScreenWidget().GetText(in death, pending: false).LootLine.Should().BeEmpty();
    }

    [Fact]
    public void GetText_NoDiamonds_ExplainsWhyReviveIsOffAndWhereDiamondsComeFrom()
    {
        DeathView death = new(DeathCause.Monster, 40, "monster.wild_slime.name", ReviveDiamonds: 1);
        DeathScreenText text = new DeathScreenWidget().GetText(in death, pending: false, diamonds: 0);
        text.DiamondsLine.Should().Be(GameText.Get("death.no_diamonds"), "a greyed Revive needs a reason");
    }

    [Fact]
    public void GetText_FreeRespawn_NamesTheEnterKey()
    {
        DeathView death = new(DeathCause.Starvation, 0);
        DeathScreenText text = new DeathScreenWidget().GetText(in death, pending: false);
        text.SpawnSubtext.Should().Contain(GameText.Get("settings.key.confirm"), "Enter also respawns");
    }

    [Fact]
    public void TryRequestRespawn_PressedRepeatedlyBeforeTheAnswer_SendsExactlyOneRequest()
    {
        TaskCompletionSource<OpStatus> answer = new();
        int sent = 0;
        DeathSession death = Dead(_ =>
        {
            sent++;
            return answer.Task;
        });

        death.TryRequestRespawn().Should().BeTrue();
        death.TryRequestRespawn().Should().BeFalse("a request is already waiting for the server");
        death.TryRequestRespawn().Should().BeFalse();

        sent.Should().Be(1);
        death.IsRespawnPending.Should().BeTrue();
        CompleteHere(answer, OpStatus.Ok);
        death.View.Should().BeNull("the server accepted the respawn, so the death screen closes");
        death.IsRespawnPending.Should().BeFalse();
    }

    [Fact]
    public void TryRequestRespawn_ServerRefuses_KeepsTheScreenOpenAndAllowsAnotherTry()
    {
        int sent = 0;
        DeathSession death = Dead(_ =>
        {
            sent++;
            return Task.FromResult(OpStatus.Forbidden);
        });

        death.TryRequestRespawn().Should().BeTrue();
        SpinWait.SpinUntil(() => !death.IsRespawnPending, TimeSpan.FromSeconds(5)).Should().BeTrue();
        death.View.Should().NotBeNull("only the server decides the player is alive again");
        death.TryRequestRespawn().Should().BeTrue("a refused request may be retried");

        sent.Should().Be(2);
    }

    // ADR-032: a diver who runs out of air is told they drowned, in their language.
    [Fact]
    public void DescribeCause_Drowning_NamesDrowningNotAnUnknownEnd()
    {
        string text = new DeathScreenWidget().DescribeCause(new DeathView(DeathCause.Drowning, 0));

        text.Should().Be(GameText.Get("death.cause.drowning"));
        text.Should().NotBe("death.cause.drowning", "the key must exist in the locale files");
        text.Should().NotBe(GameText.Get("death.cause.unknown"));
    }

    // ADR-228: who stays beside their own charge is told so.
    [Fact]
    public void DescribeCause_Explosion_NamesTheBlast()
    {
        string text = new DeathScreenWidget().DescribeCause(new DeathView(DeathCause.Explosion, 0));

        text.Should().Be(GameText.Get("death.cause.explosion"));
        text.Should().NotBe("death.cause.explosion", "the key must exist in the locale files");
        text.Should().NotBe(GameText.Get("death.cause.unknown"));
    }

    [Fact]
    public void TryRequestRespawn_AnsweredOkForAnEarlierDeath_KeepsTheNewOne()
    {
        TaskCompletionSource<OpStatus> answer = new();
        DeathSession death = Dead(_ => answer.Task);
        death.TryRequestRespawn().Should().BeTrue();
        using PlayerDiedEvent again = new() { Cause = DeathCause.Drowning };
        death.OnPlayerDiedEvent(again);

        CompleteHere(answer, OpStatus.Ok);

        death.View!.Value.Cause.Should().Be(DeathCause.Drowning);
        death.IsRespawnPending.Should().BeFalse();
    }

    [Theory]
    [InlineData(0, 0L, false)]
    [InlineData(1, 1L, true)]
    [InlineData(3, 2L, false)]
    [InlineData(3, 3L, true)]
    public void Text_SaysThePriceOfTheDeath(int price, long diamonds, bool affords)
    {
        DeathView death = new(DeathCause.Starvation, 0, ReviveDiamonds: price);

        DeathScreenText text = new DeathScreenWidget().GetText(in death, pending: false, diamonds);

        death.AffordsRevival(diamonds).Should().Be(affords || price == 0);
        text.ReviveHereSubtext.Should().Be(price == 0
            ? GameText.Get("death.revive_here_free")
            : GameText.Plural("death.revive_here_cost", price, new TextArg("count", price)));
        text.DiamondsLine.Should().Be(price == 0 ? string.Empty
            : affords ? GameText.Format("death.your_diamonds", new TextArg("count", diamonds))
            : GameText.Get("death.no_diamonds"));
    }

    [Fact]
    public void OnPlayerDeath_KeepsThePriceTheServerSent()
    {
        DeathSession session = new(_ => Task.FromResult(OpStatus.Ok), _ => null, static () => true);
        using PlayerDiedEvent packet = new() { Cause = DeathCause.Starvation, ReviveDiamonds = 5 };

        session.OnPlayerDiedEvent(packet);

        session.View!.Value.ReviveDiamonds.Should().Be(5);
    }

    [Fact]
    public void TryRequestRespawn_WhileAlive_SendsNothing()
    {
        int sent = 0;
        DeathSession death = new(_ =>
        {
            sent++;
            return Task.FromResult(OpStatus.Ok);
        }, _ => null, static () => true);

        death.TryRequestRespawn().Should().BeFalse();
        sent.Should().Be(0);
    }

    [Fact]
    public void Handle_EnterOnThreeFrames_SendsExactlyOneRespawnRequest()
    {
        int sent = 0;
        DeathSession death = Dead(_ =>
        {
            sent++;
            return new TaskCompletionSource<OpStatus>().Task;
        });
        _session.LocalDeath = death.View;
        _session.RespawnHandler = death.TryRequestRespawn;
        RecordingWorldSession session = _session;
        this.Wake();

        for (int frame = 0; frame < 3; frame++)
        {
            DeathScreenInput.Handle(session, session, _hud, confirmPressed: true, leftClickPressed: false, Vector2.Zero, Width, Height)
                .Should().BeTrue("the death screen swallows gameplay input");
        }

        sent.Should().Be(1, "Respawn sends one request until the server answers");
    }

    [Fact]
    public void Handle_ClickOnRespawnButton_RequestsRespawn_ClickElsewhere_DoesNot()
    {
        _session.LocalDeath = new DeathView(DeathCause.Starvation, 0);
        RecordingWorldSession session = _session;
        this.Wake();
        RectangleF button = _hud.Elements.DeathScreen.GetRespawnButtonRect(Width, Height);

        DeathScreenInput.Handle(session, session, _hud, confirmPressed: false, leftClickPressed: true, new Vector2(10f, 10f), Width, Height).Should().BeTrue();
        session.Commands.Should().BeEmpty("a click outside the button does nothing");

        Vector2 center = new(button.X + (button.Width * 0.5f), button.Y + (button.Height * 0.5f));
        DeathScreenInput.Handle(session, session, _hud, confirmPressed: false, leftClickPressed: true, center, Width, Height).Should().BeTrue();
        session.Commands.Should().Equal("Respawn()");
    }

    [Fact]
    public void Handle_ClickOnReviveInPlaceButton_RequiresThePriceOfTheDeath()
    {
        _session.LocalDeath = new DeathView(DeathCause.Monster, 40, ReviveDiamonds: 3);
        _session.LocalPlayerDiamonds = 2;
        RecordingWorldSession session = _session;
        this.Wake();
        RectangleF reviveBtn = _hud.Elements.DeathScreen.GetReviveInPlaceButtonRect(Width, Height);
        Vector2 center = new(reviveBtn.X + (reviveBtn.Width * 0.5f), reviveBtn.Y + (reviveBtn.Height * 0.5f));

        DeathScreenInput.Handle(session, session, _hud, confirmPressed: false, leftClickPressed: true, center, Width, Height).Should().BeTrue();
        session.Commands.Should().BeEmpty("revive in place must stay blocked short of the price");

        session.LocalPlayerDiamonds = 3;
        DeathScreenInput.Handle(session, session, _hud, confirmPressed: false, leftClickPressed: true, center, Width, Height).Should().BeTrue();
        session.Commands.Should().Equal("Respawn(InPlaceWithDiamond)");
    }

    [Fact]
    public void Handle_Alive_LeavesInputToTheGameAndSendsNothing()
    {
        RecordingWorldSession session = _session;

        DeathScreenInput.Handle(session, session, _hud, confirmPressed: true, leftClickPressed: true, Vector2.Zero, Width, Height).Should().BeFalse();

        session.Commands.Should().BeEmpty();
    }

    [Fact]
    public void MoveFocus_DuringTheFall_FindsNoButtonUntilTheWindowStands()
    {
        _session.LocalDeath = new DeathView(DeathCause.Monster, 40);
        RecordingWorldSession session = _session;
        _hud.Elements.DeathScreen.Step(new ElementStep(1f / 60f, Width, BackgroundMouse: null, Feedback: null, AimedWorldPos: null));

        _hud.Input.MoveFocus(session.Death, backwards: false, Width, Height);
        _hud.Input.TryGetFocusPoint(session.Death, Width, Height, out _).Should().BeFalse("no button is shown yet");

        this.Wake();
        _hud.Input.MoveFocus(session.Death, backwards: false, Width, Height);
        _hud.Input.TryGetFocusPoint(session.Death, Width, Height, out _).Should().BeTrue();
    }

    // The screen takes a press once the hero has fallen and the window stands.
    private void Wake()
    {
        foreach (float frameDt in (float[])[1f / 60f, DeathMotion.FallSeconds + DeathMotion.RiseSeconds])
        {
            _hud.Elements.DeathScreen.Step(new ElementStep(frameDt, Width, BackgroundMouse: null, Feedback: null, AimedWorldPos: null));
        }

        _hud.Elements.DeathScreen.TakesConfirm.Should().BeTrue();
    }

    // Completes the server's answer so the session's continuation runs here, at once. Under xUnit's AsyncTestSyncContext,
    // SetResult does not run an awaiting continuation inline: it queues it to the thread pool, and a test that then waits
    // a fixed time for it fails whenever a loaded run starves the pool (seen once in verify.sh).
    private static void CompleteHere(TaskCompletionSource<OpStatus> answer, OpStatus status)
    {
        SynchronizationContext? context = SynchronizationContext.Current;
        SynchronizationContext.SetSynchronizationContext(null);
        try
        {
            answer.SetResult(status);
        }
        finally
        {
            SynchronizationContext.SetSynchronizationContext(context);
        }
    }

    private static DeathSession Dead(Func<RespawnMode, Task<OpStatus>> send)
    {
        DeathSession death = new(send, _ => null, static () => true);
        using PlayerDiedEvent packet = new() { Cause = DeathCause.Monster, KillerArchetypeId = 40 };
        death.OnPlayerDiedEvent(packet);
        return death;
    }
}
