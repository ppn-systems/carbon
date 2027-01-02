// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.App.Networking.Social;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.GuildWars.S2C;
using Carbon.Desktop.Tests.RecordedRun;
using Carbon.Maps.Worlds;
using Carbon.Progression.Characters;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests;

/// <summary>The war camp and the time after the last horn hold the hero still, as the server holds every fighter.</summary>
public sealed class WarHoldTests : IAsyncDisposable
{
    private readonly HeroActsRun _run = new();

    public ValueTask DisposeAsync() => _run.DisposeAsync();

    [Theory]
    [InlineData(GuildWarPhase.Deploying)]
    [InlineData(GuildWarPhase.Ended)]
    public async Task Step_HeldByTheWar_NeitherWalksNorJumps(GuildWarPhase phase)
    {
        await this.EnterAsync(WorldGeneratorKinds.Warfield).ConfigureAwait(true);
        this.War(phase);
        Vector2 start = _run.Position;

        _run.Step(30, Vector2.UnitX, sprint: true, jump: true);

        _run.Position.Should().Be(start);
        _run.Session.LocalPlayerJumpHeight.Should().Be(0f);
    }

    [Theory]
    [InlineData(GuildWarPhase.Deploying)]
    [InlineData(GuildWarPhase.Ended)]
    public async Task Correct_AfterWalkingIntoTheHold_ReplaysNothing(GuildWarPhase phase)
    {
        await this.EnterAsync(WorldGeneratorKinds.Warfield).ConfigureAwait(true);
        this.War(GuildWarPhase.Fighting);
        _run.Step(10, Vector2.UnitX);
        this.War(phase);
        _run.Step(1, Vector2.UnitX);
        Vector2 held = _run.Position;

        // The server has acknowledged none of the walked ticks and has the hero where the hold found them.
        _run.Correct(held, 0U);
        _run.Step(30, Vector2.UnitX);

        _run.Position.Should().Be(held);
    }

    [Theory]
    [InlineData(GuildWarPhase.Deploying)]
    [InlineData(GuildWarPhase.Ended)]
    public async Task Acts_HeldByTheWar_AreRefusedAndCostNothing(GuildWarPhase phase)
    {
        await this.EnterAsync(WorldGeneratorKinds.Warfield).ConfigureAwait(true);
        ushort skill = this.LearnASkill();
        _run.Hold("wood_sword");
        this.War(phase);

        bool struck = _run.Session.TryTriggerPrimaryAction(_run.Position + Vector2.UnitX);
        bool cast = _run.Session.TryCastSkill(skill, _run.Position + Vector2.UnitX);

        (struck, cast).Should().Be((false, false));
        _run.Session.LocalPlayerMana.Should().Be(80f);
        _run.Session.Parts.Core.Local.Waits.Cooldowns.GetValueOrDefault(skill).Should().Be(0f);
        _run.Session.Parts.Core.Local.Waits.IsLocked.Should().BeFalse();
    }

    // A fighter who is not on the warfield still waits at home, and one who is not signed up is no fighter.
    [Theory]
    [InlineData(GuildWarPhase.Fighting, WorldGeneratorKinds.Warfield, true)]
    [InlineData(GuildWarPhase.Deploying, "overworld", true)]
    [InlineData(GuildWarPhase.Deploying, WorldGeneratorKinds.Warfield, false)]
    public async Task Step_NotHeld_WalksAndCasts(GuildWarPhase phase, string world, bool signedUp)
    {
        await this.EnterAsync(world).ConfigureAwait(true);
        ushort skill = this.LearnASkill();
        this.War(phase, signedUp);
        Vector2 start = _run.Position;

        _run.Step(30, Vector2.UnitX);
        bool cast = _run.Session.TryCastSkill(skill, _run.Position + Vector2.UnitX);

        _run.Position.X.Should().BeGreaterThan(start.X);
        cast.Should().BeTrue();
    }

    private async Task EnterAsync(string world)
    {
        await _run.ConnectAsync().ConfigureAwait(true);
        _run.Enter(new Vector2(16f, 16f));
        _run.Numbers();
        _run.Step(1);
        _run.Session.ReplicatedWorld.Id = world;
    }

    private ushort LearnASkill()
    {
        SkillDefinition skill = _run.Session.Skills.Current.All.ToArray()
            .Where(static s => !s.MovesCaster && SkillCatalog.CanRaceAccessSkill(s, 1, default))
            .OrderBy(static s => s.Id)
            .First();
        CharacterProgressionState progression = new();
        progression.SetSkillRank(skill.Id, 1);
        _run.Numbers(progression: progression);
        return skill.Id;
    }

    private void War(GuildWarPhase phase, bool signedUp = true)
    {
        using GuildWarChangedEvent status = new() { Phase = phase, SignedUp = signedUp, TimeLeftMs = 60_000U };
        _run.Session.Feature<GuildWarSession>().OnStatus(status);
    }
}
