// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Numerics;
using System.Threading.Tasks;
using Carbon.Abstractions.Social.Guilds;
using Carbon.Abstractions.World;
using Carbon.Combat.War;
using Carbon.Contracts.Social.GuildWars;
using Carbon.Contracts.Social.Guilds;
using Carbon.Maps.War;
using FluentAssertions;
using Xunit;
using F = Carbon.Host.Tests.GuildWarFixture;

namespace Carbon.Host.Tests;

/// <summary>
/// One run of whole guild wars against a real result store, written down step by step: every refusal, every way a war
/// ends, the muster, the flags, the fallen, the dropped, the daily limits across a restart and a closing server. A
/// refactor compares the text of two commits: set <c>CARBON_WAR_TRANSCRIPT_OUT</c> to a file and run this test on both.
/// </summary>
public sealed class GuildWarRecordedRunTests
{
    [Fact]
    public async Task RecordedRun_OfWholeWars_SaysTheSameEveryTime()
    {
        string first = await Run.PlayAsync().ConfigureAwait(true);
        string second = await Run.PlayAsync().ConfigureAwait(true);

        if (Environment.GetEnvironmentVariable("CARBON_WAR_TRANSCRIPT_OUT") is { Length: > 0 } path)
        {
            await File.WriteAllTextAsync(path, first).ConfigureAwait(true);
        }

        first.Split('\n').Should().Equal(second.Split('\n'));
        foreach (GuildWarResult result in Enum.GetValues<GuildWarResult>())
        {
            first.Should().Contain($"Result = {result},", "the run reaches every result");
        }

        foreach (string expected in (string[])
            ["Phase = Fighting", "CentreFlag = Own", "NorthFlag = Enemy", "GuildWarChallenge", "GuildWarSignUp", "RespawnMs = 10000", "wins 1"])
        {
            first.Should().Contain(expected);
        }
    }

    private sealed class Run(F fixture)
    {
        private const int Second = F.TickRate;

        private readonly F _f = fixture;
        private readonly GuildWarRecord _record = new(fixture);

        public static async Task<string> PlayAsync()
        {
            using F f = await F.CreateAsync().ConfigureAwait(true);
            return await PlayOnAsync(f).ConfigureAwait(true);
        }

        private static async Task<string> PlayOnAsync(F f)
        {
            Run run = new(f);
            await run.PlayAllAsync().ConfigureAwait(true);
            return run._record.Text;
        }

        private async Task PlayAllAsync()
        {
            await this.FoundAsync().ConfigureAwait(true);
            await this.RefusalsAsync().ConfigureAwait(true);
            await this.ChallengesThatComeToNothingAsync().ConfigureAwait(true);
            await this.ArenasAsync().ConfigureAwait(true);
            await this.FirstWarAsync().ConfigureAwait(true);
            await this.DayLimitAsync().ConfigureAwait(true);
            await this.ClockAsync().ConfigureAwait(true);
            await this.DisbandAsync().ConfigureAwait(true);
            await this.ClosingAsync().ConfigureAwait(true);
        }

        // ---- the cast -----------------------------------------------------------------------------------------------

        private async Task GuildAsync(string tag, int members)
        {
            ulong[] connections = await _f.GuildAsync(tag, members).ConfigureAwait(true);
            for (int i = 0; i < connections.Length; i++)
            {
                _record.Know($"{tag}{i}", connections[i]);
            }
        }

        private async Task FoundAsync()
        {
            await this.GuildAsync("AAA", 12).ConfigureAwait(true);
            await this.GuildAsync("BBB", 5).ConfigureAwait(true);
            foreach (string tag in (string[])["CCC", "DDD", "EEE", "FFF", "GGG", "HHH", "III", "JJJ"])
            {
                await this.GuildAsync(tag, 1).ConfigureAwait(true);
            }

            foreach (string tag in (string[])["KKK", "LLL", "MMM", "NNN"])
            {
                await this.GuildAsync(tag, 3).ConfigureAwait(true);
            }

            // An officer in each of the two big guilds, a newcomer, a guild with nobody online and a player with none.
            this.Change("AAA1", member => member with { Rank = GuildRank.Officer });
            this.Change("BBB1", member => member with { Rank = GuildRank.Officer });
            this.Change("AAA11", member => member with { JoinedUnixSeconds = _f.Time.GetUtcNow().ToUnixTimeSeconds() + (30 * 86_400) });
            GuildWarGuild offline = new(Guid.NewGuid(), "Guild ZZZ", "ZZZ");
            _f.Roster.Guilds[offline.GuildId] = offline;
            _record.Know("outsider", await _f.EnterAsync("outsider").ConfigureAwait(true));
            _record.Step(1);
        }

        private void Change(string name, Func<GuildWarMember, GuildWarMember> change) =>
            _f.Roster.Members[_record[name]] = change(_f.Roster.Members[_record[name]]);

        // ---- steps --------------------------------------------------------------------------------------------------

        private async Task DoAsync(string name, GuildWarAction action, string tag = "")
        {
            _record.Line($"{name} asks {action} {tag}");
            Task<WorldMutationOutcome> pending = _f.Directory.SubmitGuildWarCommandAsync(_record[name], action, tag).AsTask();
            _record.Step(1);
            _record.Line($"{name} is told {(GuildWarResult)(await pending.ConfigureAwait(true)).Revision}");
        }

        private async Task SignUpAsync(string tag, int members)
        {
            for (int i = 0; i < members; i++)
            {
                await this.DoAsync($"{tag}{i}", GuildWarAction.SignUp).ConfigureAwait(true);
            }
        }

        private async Task StartAsync(string first, int firstMembers, string second, int secondMembers)
        {
            await this.DoAsync($"{first}0", GuildWarAction.Challenge, second).ConfigureAwait(true);
            await this.DoAsync($"{second}0", GuildWarAction.Accept).ConfigureAwait(true);
            await this.SignUpAsync(first, firstMembers).ConfigureAwait(true);
            await this.SignUpAsync(second, secondMembers).ConfigureAwait(true);
            _record.Step((GuildWarRules.SignUpSeconds + GuildWarRules.DeploySeconds + 1) * Second);
        }

        // Past the result and the way home.
        private void Settle() => _record.Step((GuildWarRules.ResultSeconds + 8) * Second);

        private async Task WalkOutAsync(string tag, int members)
        {
            for (int i = 0; i < members; i++)
            {
                await this.DoAsync($"{tag}{i}", GuildWarAction.Leave).ConfigureAwait(true);
            }

            _record.Step((GuildWarRules.ForfeitSeconds + 1) * Second);
            this.Settle();
        }

        private async Task ForfeitWarAsync(string first, string second, string label)
        {
            await this.StartAsync(first, 3, second, 3).ConfigureAwait(true);
            await this.WalkOutAsync(second, 3).ConfigureAwait(true);
            await _record.CheckpointAsync(label).ConfigureAwait(true);
        }

        private int Arena(string name) =>
            _f.Sink.GuildWarStatuses.Last(s => s.ConnectionId == _record[name]).Status.Arena;

        private bool Ended(string name) =>
            _f.Sink.GuildWarStatuses.Last(s => s.ConnectionId == _record[name]).Status.Phase == GuildWarPhase.Ended;

        private void PlaceAt(string name, (int X, int Y) tile, float east = 0f) =>
            _f.Place(_record[name], F.Centre(tile) + new Vector2(east, 0f));

        private void Drop(string name)
        {
            _record.Line($"{name} drops {_f.Directory.LeaveWorld(_record[name])}");
            _ = _f.Roster.Members.Remove(_record[name], out GuildWarMember _);
        }

        private async Task ReturnAsync(string name, GuildWarMember member)
        {
            ulong connection = await _f.ReenterAsync(_record[name]).ConfigureAwait(true);
            _record.Know(name, connection);
            _f.Roster.Members[connection] = member with { ConnectionId = connection };
            _record.Line($"{name} is back");
        }

        // ---- the scenes ---------------------------------------------------------------------------------------------

        private async Task RefusalsAsync()
        {
            await this.DoAsync("outsider", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await this.DoAsync("outsider", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("BBB2", GuildWarAction.Challenge, "AAA").ConfigureAwait(true);
            await this.DoAsync("BBB2", GuildWarAction.Accept).ConfigureAwait(true);
            await this.DoAsync("BBB2", GuildWarAction.Decline).ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "NOPE").ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "AAA").ConfigureAwait(true);
            await this.DoAsync("AAA1", GuildWarAction.Challenge, "ZZZ").ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Accept).ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Decline).ConfigureAwait(true);
            await this.DoAsync("AAA2", GuildWarAction.SignUp).ConfigureAwait(true);
            await this.DoAsync("AAA2", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.None).ConfigureAwait(true);
            await _record.CheckpointAsync("refusals").ConfigureAwait(true);
        }

        private async Task ChallengesThatComeToNothingAsync()
        {
            // Declined by the chat line, then the pause of the pair.
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "CCC").ConfigureAwait(true);
            await this.DoAsync("CCC0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Accept).ConfigureAwait(true);
            await this.DoAsync("AAA3", GuildWarAction.Decline).ConfigureAwait(true);
            _record.Answer("BBB1", false);
            _record.Step(2);
            this.Settle();
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await this.DoAsync("BBB0", GuildWarAction.Challenge, "AAA").ConfigureAwait(true);

            // Withdrawn: only without a tag.
            _f.Time.Advance(TimeSpan.FromSeconds(GuildWarRules.ChallengeCooldownSeconds));
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Decline, "BBB").ConfigureAwait(true);
            await this.DoAsync("AAA1", GuildWarAction.Decline).ConfigureAwait(true);
            await this.DoAsync("BBB0", GuildWarAction.Accept).ConfigureAwait(true);
            this.Settle();
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);

            // Expired.
            _f.Time.Advance(TimeSpan.FromSeconds(GuildWarRules.ChallengeCooldownSeconds));
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            _record.Step(GuildWarRules.ChallengeSeconds * Second);
            this.Settle();
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            _f.Time.Advance(TimeSpan.FromSeconds(GuildWarRules.ChallengeCooldownSeconds));
            await _record.CheckpointAsync("came to nothing").ConfigureAwait(true);
        }

        private async Task ArenasAsync()
        {
            foreach ((string first, string second) in new[] { ("CCC", "DDD"), ("EEE", "FFF"), ("GGG", "HHH"), ("III", "JJJ") })
            {
                await this.DoAsync($"{first}0", GuildWarAction.Challenge, second).ConfigureAwait(true);
                await this.DoAsync($"{second}0", GuildWarAction.Accept).ConfigureAwait(true);
                await this.DoAsync($"{first}0", GuildWarAction.SignUp).ConfigureAwait(true);
            }

            _record.Step(30 * Second);
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            _record.Answer("BBB0", true);
            _record.Step(2);
            _record.Step((GuildWarRules.SignUpSeconds - 25) * Second);
            this.Settle();
            _record.Answer("BBB0", true);
            _record.Step(2);
            await _record.CheckpointAsync("arenas").ConfigureAwait(true);
        }

        private async Task FirstWarAsync()
        {
            // The sign-up of AAA against BBB is open.
            _record.Answer("AAA11", true);
            _record.Step(2);
            for (int i = 0; i < 11; i++)
            {
                await this.DoAsync($"AAA{i}", GuildWarAction.SignUp).ConfigureAwait(true);
            }

            await this.DoAsync("AAA3", GuildWarAction.SignUp).ConfigureAwait(true);
            await this.DoAsync("AAA9", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("AAA9", GuildWarAction.Leave).ConfigureAwait(true);
            _f.Player(_record["BBB2"]).IsGodMode = true;
            await this.DoAsync("BBB2", GuildWarAction.SignUp).ConfigureAwait(true);
            _f.Player(_record["BBB2"]).IsGodMode = false;
            await this.SignUpAsync("BBB", 5).ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            _f.Player(_record["AAA4"]).IsGodMode = true;
            _record.Step(GuildWarRules.SignUpSeconds * Second);
            _f.Player(_record["AAA4"]).IsGodMode = false;

            // Two fall away between the deploy and the start, so the other side is trimmed.
            _record.Step(Second);
            GuildWarMember third = _f.Roster.Members[_record["BBB3"]];
            GuildWarMember fourth = _f.Roster.Members[_record["BBB4"]];
            this.Drop("BBB3");
            this.Drop("BBB4");
            _record.Step((GuildWarRules.DeploySeconds + 5) * Second);
            await this.ReturnAsync("BBB3", third).ConfigureAwait(true);
            await this.ReturnAsync("BBB4", fourth).ConfigureAwait(true);
            _record.Step(2 * Second);
            await _record.CheckpointAsync("fighting").ConfigureAwait(true);

            await this.DoAsync("AAA0", GuildWarAction.Challenge, "CCC").ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.SignUp).ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Accept).ConfigureAwait(true);

            // Flags: taken, contested, taken back.
            int arena = this.Arena("AAA0");
            this.PlaceAt("AAA0", WarfieldLayout.GetFlagTile(arena, 0));
            _record.Step((GuildWarRules.CaptureSeconds + 2) * Second);
            this.PlaceAt("BBB0", WarfieldLayout.GetFlagTile(arena, 0), 20f);
            this.PlaceAt("BBB1", WarfieldLayout.GetFlagTile(arena, 1));
            _record.Step((GuildWarRules.CaptureSeconds + 2) * Second);

            _f.Down(_record["BBB1"]);
            _record.Step(3 * Second);
            WorldProbe.Kill(_f.Field, _f.Player(_record["BBB2"]));
            _record.Step((GuildWarRules.RespawnSeconds + 1) * Second);
            await this.DoAsync("AAA1", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("AAA1", GuildWarAction.Leave).ConfigureAwait(true);
            _record.Step(6 * Second);
            GuildWarMember thrownOut = _f.Roster.Members[_record["AAA2"]];
            _ = _f.Roster.Members.Remove(_record["AAA2"]);
            _record.Step(6 * Second);

            // The whole of one side drops, one of them while down; one comes back and is called, then the others.
            GuildWarMember zero = _f.Roster.Members[_record["BBB0"]];
            GuildWarMember one = _f.Roster.Members[_record["BBB1"]];
            GuildWarMember two = _f.Roster.Members[_record["BBB2"]];
            _f.Down(_record["BBB0"]);
            _record.Step(Second);
            this.Drop("BBB0");
            this.Drop("BBB1");
            this.Drop("BBB2");
            _record.Step(3 * Second);
            await this.ReturnAsync("BBB0", zero).ConfigureAwait(true);
            _record.Step((GuildWarRules.RespawnSeconds + 3) * Second);
            await this.ReturnAsync("BBB1", one).ConfigureAwait(true);
            await this.ReturnAsync("BBB2", two).ConfigureAwait(true);
            _record.Step(5 * Second);
            await _record.CheckpointAsync("called back").ConfigureAwait(true);

            // A win by score: every flag held and the enemy brought down again and again.
            for (int round = 0; round < 80 && !this.Ended("AAA0"); round++)
            {
                this.PlaceAt("AAA0", WarfieldLayout.GetFlagTile(arena, 0));
                this.PlaceAt("AAA3", WarfieldLayout.GetFlagTile(arena, 1));
                this.PlaceAt("AAA5", WarfieldLayout.GetFlagTile(arena, 2));
                _f.Down(_record["BBB0"]);
                _record.Step((GuildWarRules.RespawnSeconds + 1) * Second);
            }

            _record.Line($"ended {this.Ended("AAA0")}");
            await this.DoAsync("AAA0", GuildWarAction.Leave).ConfigureAwait(true);
            this.Settle();
            await _record.CheckpointAsync("won by score").ConfigureAwait(true);
            _f.Roster.Members[_record["AAA2"]] = thrownOut;
        }

        private async Task DayLimitAsync()
        {
            // The same pair again today, then a third guild renown is earned from, then one beyond the limit.
            await this.ForfeitWarAsync("AAA", "BBB", "met today").ConfigureAwait(true);
            await this.ForfeitWarAsync("AAA", "KKK", "second scored").ConfigureAwait(true);
            await this.ForfeitWarAsync("AAA", "LLL", "third scored").ConfigureAwait(true);
            await this.ForfeitWarAsync("AAA", "MMM", "past the limit").ConfigureAwait(true);

            string[] names = [.. _f.Roster.Members.Keys.Select(connection => _record.NameOf(connection))];
            Dictionary<string, GuildWarMember> members = names.ToDictionary(name => name, name => _f.Roster.Members[_record[name]]);
            await _f.RestartAsync().ConfigureAwait(true);
            _record.Listen();
            _f.Roster.Members.Clear();
            foreach (string name in names)
            {
                await this.ReturnAsync(name, members[name]).ConfigureAwait(true);
            }

            _record.Step(1);
            await this.ForfeitWarAsync("AAA", "NNN", "past the limit after a restart").ConfigureAwait(true);
            _f.Time.Advance(TimeSpan.FromDays(1));
            await this.ForfeitWarAsync("AAA", "BBB", "the next day").ConfigureAwait(true);
        }

        private async Task ClockAsync()
        {
            // By the clock: one down decides it; with none it is a draw.
            await this.StartAsync("KKK", 3, "LLL", 3).ConfigureAwait(true);
            await this.StartAsync("MMM", 3, "NNN", 3).ConfigureAwait(true);
            _record.Step(5 * Second);
            _f.Down(_record["KKK0"]);
            _record.Step(GuildWarRules.FightSeconds * Second);
            this.Settle();
            await _record.CheckpointAsync("by the clock").ConfigureAwait(true);
        }

        private async Task DisbandAsync()
        {
            await this.StartAsync("KKK", 3, "LLL", 3).ConfigureAwait(true);
            await this.DoAsync("MMM0", GuildWarAction.Challenge, "NNN").ConfigureAwait(true);
            foreach (string tag in (string[])["LLL", "NNN"])
            {
                Guid id = _f.Roster.Guilds.Single(guild => guild.Value.Tag == tag).Key;
                _ = _f.Roster.Guilds.Remove(id);
                foreach (ulong connection in _f.Roster.Members.Where(member => member.Value.GuildId == id).Select(member => member.Key).ToList())
                {
                    _ = _f.Roster.Members.Remove(connection);
                }
            }

            _record.Step(2 * Second);
            this.Settle();

            // Nobody left on either side.
            await this.StartAsync("AAA", 3, "KKK", 3).ConfigureAwait(true);
            await this.DoAsync("AAA0", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("AAA1", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("KKK0", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("KKK1", GuildWarAction.Leave).ConfigureAwait(true);
            _f.Down(_record["AAA2"]);
            this.Drop("AAA2");
            this.Drop("KKK2");
            this.Settle();
            await _record.CheckpointAsync("disbanded and emptied").ConfigureAwait(true);
        }

        private async Task ClosingAsync()
        {
            await this.DoAsync("AAA0", GuildWarAction.Challenge, "BBB").ConfigureAwait(true);
            await this.DoAsync("MMM0", GuildWarAction.Challenge, "CCC").ConfigureAwait(true);
            await this.DoAsync("CCC0", GuildWarAction.Accept).ConfigureAwait(true);
            await this.DoAsync("MMM0", GuildWarAction.SignUp).ConfigureAwait(true);
            _f.Directory.Doors.IsClosed = true;
            _f.Field.Doors.IsClosed = true;
            await this.DoAsync("DDD0", GuildWarAction.Challenge, "EEE").ConfigureAwait(true);
            await this.DoAsync("BBB0", GuildWarAction.Accept).ConfigureAwait(true);
            await this.DoAsync("MMM1", GuildWarAction.SignUp).ConfigureAwait(true);
            await this.DoAsync("MMM0", GuildWarAction.Leave).ConfigureAwait(true);
            await this.DoAsync("BBB0", GuildWarAction.Decline).ConfigureAwait(true);
            _record.Step(GuildWarRules.SignUpSeconds * Second);
            this.Settle();
            await _record.CheckpointAsync("closing").ConfigureAwait(true);
        }
    }
}
