// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Carbon.Abstractions.Social;
using Carbon.Application.Social;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.Friends;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.Guilds;
using FluentAssertions;
using Xunit;
using Carbon.Social.Guilds;

namespace Carbon.Host.Tests;

/// <summary>
/// What the social side answers to every friend and guild action of every kind of sender and target, as recorded in
/// <c>Recordings/social-answers.txt</c>: notices, packets and writes, in order. Cases that answer alike share one entry.
/// </summary>
public sealed class SocialAnswersTests
{
    private static readonly string?[] s_targets =
    [
        null, "  ", new string('x', 40), "Nobody", "self", "Str", "Blk", "Solo", "mem", "Mem", "Off", "Odo", "Lea", "Gone", "App", "Abs", "Pal",
    ];

    [Fact]
    public async Task EveryAction_OfEverySenderOnEveryTarget_AnswersAsRecorded()
    {
        Recording recording = new();
        await FriendTableAsync(recording).ConfigureAwait(true);
        await GuildTableAsync(recording).ConfigureAwait(true);
        await DirectoryAndPresenceAsync(recording).ConfigureAwait(true);
        await LimitsAsync(recording).ConfigureAwait(true);
        await OffersThatChangedAsync(recording).ConfigureAwait(true);

        string actual = recording.Text;
        string path = Path.Combine(AppContext.BaseDirectory, "Recordings", "social-answers.txt");
        string expected = File.Exists(path) ? (await File.ReadAllTextAsync(path).ConfigureAwait(true)).ReplaceLineEndings("\n") : string.Empty;
        if (actual != expected)
        {
            string written = Path.Combine(Path.GetTempPath(), "carbon-recording-social-answers.txt");
            await File.WriteAllTextAsync(written, actual).ConfigureAwait(true);
            actual.Split('\n').Should().Equal(expected.Split('\n'), $"the recorded answers stay; what happens now is in {written}");
        }
    }

    private static string Show(string? text) => text is null ? "null" : text.Length > 20 ? $"'{text[..3]}…'x{text.Length}" : $"'{text}'";

    private static string? Target(string? target, string sender) => target == "self" ? sender.ToUpperInvariant() : target;

    private static IEnumerable<string> Senders => ["Nobody", .. SocialAnswersWorld.Sender.Split(',')];

    private static async Task FriendTableAsync(Recording recording)
    {
        foreach (string sender in Senders)
        {
            foreach (FriendAction action in new[] { FriendAction.None, FriendAction.Request, FriendAction.Remove, (FriendAction)200 })
            {
                foreach (string? target in s_targets)
                {
                    await recording.CaseAsync($"{sender} friend {action} {Show(target)}", w => w.FriendAsync(sender, action, Target(target, sender)).AsTask())
                        .ConfigureAwait(true);
                }
            }
        }
    }

    private static async Task GuildTableAsync(Recording recording)
    {
        GuildAction[] onTarget =
        [
            GuildAction.Invite, GuildAction.Kick, GuildAction.Promote, GuildAction.Demote, GuildAction.TransferLeader, GuildAction.AcceptApplication,
            GuildAction.DeclineApplication,
        ];
        (string? Name, string? Tag)[] foundings =
        [
            (null, null), ("ab", "AB"), ("Wolves", "A"), ("Wolves", "A-B"), ("123", "WW"), ("fuck", "WW"), ("Wolves", "fuck"),
            ("  Grey   Wolves ", " gw "), ("KNIGHTS", "XX"), ("Wolves", "kn"), ("This name is far too long", "WW"),
        ];
        string?[] tags = [null, "  ", "KN", " kn ", "RG", "ZZ"];
        string?[] notices = [null, "  ", "  Raid fuck at 20:00  ", new string('n', 200), "a\u0007b", "Old notice"];

        foreach (string sender in Senders)
        {
            foreach (GuildAction action in onTarget)
            {
                foreach (string? target in s_targets)
                {
                    await recording.CaseAsync($"{sender} guild {action} {Show(target)}", w => w.GuildAsync(sender, action, Target(target, sender)).AsTask())
                        .ConfigureAwait(true);
                }
            }

            foreach (GuildAction action in new[] { GuildAction.None, GuildAction.Leave, GuildAction.Disband, (GuildAction)200 })
            {
                await recording.CaseAsync($"{sender} guild {action}", w => w.GuildAsync(sender, action).AsTask()).ConfigureAwait(true);
            }

            foreach ((string? name, string? tag) in foundings)
            {
                await recording.CaseAsync($"{sender} guild Create {Show(name)} {Show(tag)}", w => w.GuildAsync(sender, GuildAction.Create, name: name, tag: tag).AsTask())
                    .ConfigureAwait(true);
            }

            foreach (GuildAction action in new[] { GuildAction.Apply, GuildAction.CancelApplication })
            {
                foreach (string? tag in tags)
                {
                    await recording.CaseAsync($"{sender} guild {action} {Show(tag)}", w => w.GuildAsync(sender, action, tag: tag).AsTask()).ConfigureAwait(true);
                }
            }

            foreach (string? notice in notices)
            {
                await recording.CaseAsync($"{sender} guild SetNotice {Show(notice)}", w => w.GuildAsync(sender, GuildAction.SetNotice, notice: notice).AsTask())
                    .ConfigureAwait(true);
            }
        }

        foreach (string applicant in (string[])["App", "Str"])
        {
            foreach (GuildAction action in new[] { GuildAction.Apply, GuildAction.CancelApplication })
            {
                foreach (string tag in (string[])["KN", "RG"])
                {
                    await recording.CaseAsync($"{applicant} guild {action} '{tag}'", w => w.GuildAsync(applicant, action, tag: tag).AsTask()).ConfigureAwait(true);
                }
            }
        }

        foreach (long cost in (long[])[500L])
        {
            await recording.CaseAsync($"Str guild Create unpaid {cost}", w =>
            {
                w.Cost = cost;
                return w.GuildAsync("Str", GuildAction.Create, name: "Wolves", tag: "WW").AsTask();
            }).ConfigureAwait(true);
            await recording.CaseAsync("App guild Create with applications", w => w.GuildAsync("App", GuildAction.Create, name: "Wolves", tag: "WW").AsTask())
                .ConfigureAwait(true);
        }
    }

    private static async Task DirectoryAndPresenceAsync(Recording recording)
    {
        foreach (string sender in (string[])["Nobody", "Str", "Mem", "App"])
        {
            foreach (GuildDirectorySort sort in new[] { GuildDirectorySort.Rank, GuildDirectorySort.Members, GuildDirectorySort.Online, GuildDirectorySort.Newest, (GuildDirectorySort)200 })
            {
                foreach ((string? search, ushort page) in new (string?, ushort)[] { (null, 0), ("  kn ", 0), ("rang", 3), ("nothing", 1) })
                {
                    await recording.CaseAsync(
                        $"{sender} directory {sort} {Show(search)} page {page}",
                        w => w.Social.RequestGuildDirectoryAsync(w.Connection(sender), search, sort, page).AsTask()).ConfigureAwait(true);
                }
            }
        }

        foreach (string who in SocialAnswersWorld.Sender.Split(',').Append("App"))
        {
            await recording.CaseAsync($"{who} leaves and comes back", w =>
            {
                w.Time.Now = w.Time.Now.AddSeconds(30);
                w.Leave(who);
                w.Log.Add("> back");
                w.Enter(who);
                return Task.CompletedTask;
            }).ConfigureAwait(true);
            await recording.CaseAsync($"{who} grows", w =>
            {
                w.Presence.OnPlayerLevelChanged(w.Connection(who), w.Id(who), 5_000UL);
                return Task.CompletedTask;
            }).ConfigureAwait(true);
        }

        await recording.CaseAsync("vault of a server without one", w =>
            w.Social.GuildVaultAsync(w.Connection("Lea"), new GuildVaultRequest(GuildVaultAction.Open, byte.MaxValue, ushort.MaxValue, 0, 0, 0L)).AsTask())
            .ConfigureAwait(true);
    }

    private static async Task LimitsAsync(Recording recording)
    {
        static async Task FullKnights(SocialAnswersWorld w)
        {
            GuildRecord knights = (await w.Log.LoadGuildsAsync().ConfigureAwait(false)).Single(g => g.Tag == "KN");
            List<GuildMember> members = [.. knights.Members];
            while (members.Count < SocialLimits.MaxGuildMembers)
            {
                members.Add(new GuildMember(w.Id($"M{members.Count}"), $"M{members.Count}", GuildRank.Member));
            }

            await w.Log.SeedAsync(knights with { Members = members }).ConfigureAwait(false);
        }

        static string Short(string line) => line.Length > 300 ? line[..300] + "…" : line;

        await recording.CaseAsync("full: Off invites Str", w => w.GuildAsync("Off", GuildAction.Invite, "Str").AsTask(), FullKnights, shorten: Short).ConfigureAwait(true);
        await recording.CaseAsync("full: Off invites Mem", w => w.GuildAsync("Off", GuildAction.Invite, "Mem").AsTask(), FullKnights, shorten: Short).ConfigureAwait(true);
        await recording.CaseAsync("full: Str applies", w => w.GuildAsync("Str", GuildAction.Apply, tag: "KN").AsTask(), FullKnights, shorten: Short).ConfigureAwait(true);
        await recording.CaseAsync("full: Off accepts App", w => w.GuildAsync("Off", GuildAction.AcceptApplication, "App").AsTask(), FullKnights, shorten: Short)
            .ConfigureAwait(true);

        static async Task FullFriends(SocialAnswersWorld w, string owner)
        {
            for (int i = 0; (await w.Log.LoadFriendsAsync(w.Id(owner)).ConfigureAwait(false)).Count < SocialLimits.MaxFriends; i++)
            {
                await w.Log.SeedAsync(new FriendRecord(w.Id(owner), owner), new FriendRecord(w.Id($"F{i}"), $"F{i}")).ConfigureAwait(false);
            }
        }

        await recording.CaseAsync("full list: Str asks Mem", w => w.FriendAsync("Str", FriendAction.Request, "Mem").AsTask(), w => FullFriends(w, "Str"), shorten: Short)
            .ConfigureAwait(true);
        await recording.CaseAsync("full list: Mem asks Str", w => w.FriendAsync("Mem", FriendAction.Request, "Str").AsTask(), w => FullFriends(w, "Str"), shorten: Short)
            .ConfigureAwait(true);
        await recording.CaseAsync("full list: Str asks Pal", w => w.FriendAsync("Str", FriendAction.Request, "Pal").AsTask(), w => FullFriends(w, "Str"), shorten: Short)
            .ConfigureAwait(true);

        static async Task Applications(SocialAnswersWorld w, int guilds, int applicants)
        {
            for (int i = 0; i < guilds; i++)
            {
                Guid guild = w.Id($"G{i}");
                await w.Log.SeedAsync(new GuildRecord(guild, $"Guild {i}", $"G{i}", DateTimeOffset.UnixEpoch, [new GuildMember(w.Id($"L{i}"), $"L{i}", GuildRank.Leader)]))
                    .ConfigureAwait(false);
                await w.Log.SeedAsync(new GuildApplicationRecord(guild, w.Id("Str"), "Str", DateTimeOffset.UnixEpoch)).ConfigureAwait(false);
            }

            for (int i = 0; i < applicants; i++)
            {
                await w.Log.SeedAsync(new GuildApplicationRecord(w.Id("Knights"), w.Id($"A{i}"), $"A{i}", DateTimeOffset.UnixEpoch)).ConfigureAwait(false);
            }
        }

        await recording.CaseAsync("five applications: Str applies to KN", w => w.GuildAsync("Str", GuildAction.Apply, tag: "KN").AsTask(), w => Applications(w, 5, 0), shorten: Short)
            .ConfigureAwait(true);
        await recording.CaseAsync("five applications: Str applies to G0 again", w => w.GuildAsync("Str", GuildAction.Apply, tag: "G0").AsTask(), w => Applications(w, 5, 0), shorten: Short)
            .ConfigureAwait(true);
        await recording.CaseAsync("thirty applicants: Str applies", w => w.GuildAsync("Str", GuildAction.Apply, tag: "KN").AsTask(), w => Applications(w, 0, 28), shorten: Short)
            .ConfigureAwait(true);

        SocialRules two = new() { MaxRequests = 2 };
        await recording.CaseAsync("budget of two: a blocked invite, a request, then more", async w =>
        {
            await w.GuildAsync("Lea", GuildAction.Invite, "Blk").ConfigureAwait(false);
            await w.FriendAsync("Lea", FriendAction.Request, "Blk").ConfigureAwait(false);
            await w.GuildAsync("Lea", GuildAction.Invite, "Str").ConfigureAwait(false);
            await w.FriendAsync("Lea", FriendAction.Request, "Str").ConfigureAwait(false);
            await w.GuildAsync("Lea", GuildAction.Invite, "Nobody").ConfigureAwait(false);
            await w.GuildAsync("Lea", GuildAction.Invite, "Mem").ConfigureAwait(false);
            w.Time.Now = w.Time.Now.AddSeconds(59);
            await w.FriendAsync("Lea", FriendAction.Request, "Str").ConfigureAwait(false);
            w.Time.Now = w.Time.Now.AddSeconds(1);
            await w.FriendAsync("Lea", FriendAction.Request, "Str").ConfigureAwait(false);
        }, rules: two).ConfigureAwait(true);
        await recording.CaseAsync("budget of two: applications", async w =>
        {
            await w.GuildAsync("Str", GuildAction.Apply, tag: "KN").ConfigureAwait(false);
            await w.GuildAsync("Str", GuildAction.CancelApplication, tag: "KN").ConfigureAwait(false);
            await w.GuildAsync("Str", GuildAction.Apply, tag: "KN").ConfigureAwait(false);
            await w.GuildAsync("Str", GuildAction.CancelApplication, tag: "KN").ConfigureAwait(false);
            await w.GuildAsync("Str", GuildAction.Apply, tag: "KN").ConfigureAwait(false);
        }, rules: two).ConfigureAwait(true);

        foreach (FriendAction action in new[] { FriendAction.Request, FriendAction.Remove })
        {
            await recording.CaseAsync($"unread list: Str friend {action} Mem", w => w.FriendAsync("Str", action, "Mem").AsTask(), failFriendReads: true)
                .ConfigureAwait(true);
        }
    }

    private static async Task OffersThatChangedAsync(Recording recording)
    {
        async Task InviteThen(string name, Func<SocialAnswersWorld, Task> change)
        {
            foreach (bool accept in (bool[])[true, false])
            {
                await recording.CaseAsync($"Off invites Str, {name}, {(accept ? "accept" : "decline")}", async w =>
                {
                    await w.GuildAsync("Off", GuildAction.Invite, "Str").ConfigureAwait(false);
                    await change(w).ConfigureAwait(false);
                    w.Log.Add("> later");
                    w.Answer(accept);
                }, answer: false).ConfigureAwait(true);
            }
        }

        await InviteThen("Off is demoted", w => w.GuildAsync("Lea", GuildAction.Demote, "Off").AsTask()).ConfigureAwait(true);
        await InviteThen("Off is kicked", w => w.GuildAsync("Lea", GuildAction.Kick, "Off").AsTask()).ConfigureAwait(true);
        await InviteThen("the guild ends", w => w.GuildAsync("Lea", GuildAction.Disband).AsTask()).ConfigureAwait(true);
        await InviteThen("Str founds", w => w.GuildAsync("Str", GuildAction.Create, name: "Wolves", tag: "WW").AsTask()).ConfigureAwait(true);
        await InviteThen("Off leaves the game", w =>
        {
            w.Leave("Off");
            return Task.CompletedTask;
        }).ConfigureAwait(true);
        await InviteThen("Str leaves the game", w =>
        {
            w.Leave("Str");
            return Task.CompletedTask;
        }).ConfigureAwait(true);
        await InviteThen("Str applied elsewhere", w => w.GuildAsync("Str", GuildAction.Apply, tag: "RG").AsTask()).ConfigureAwait(true);
        await InviteThen("a minute passes", w =>
        {
            w.Time.Now = w.Time.Now.AddSeconds(61);
            return Task.CompletedTask;
        }).ConfigureAwait(true);

        async Task RequestThen(string name, Func<SocialAnswersWorld, Task> change)
        {
            foreach (bool accept in (bool[])[true, false])
            {
                await recording.CaseAsync($"Str asks Mem, {name}, {(accept ? "accept" : "decline")}", async w =>
                {
                    await w.FriendAsync("Str", FriendAction.Request, "Mem").ConfigureAwait(false);
                    await change(w).ConfigureAwait(false);
                    w.Log.Add("> later");
                    w.Answer(accept);
                }, answer: false).ConfigureAwait(true);
            }
        }

        await RequestThen("Str leaves the game", w =>
        {
            w.Leave("Str");
            return Task.CompletedTask;
        }).ConfigureAwait(true);
        await RequestThen("Mem leaves the game", w =>
        {
            w.Leave("Mem");
            return Task.CompletedTask;
        }).ConfigureAwait(true);
        await RequestThen("Mem asked back and was accepted", async w =>
        {
            (ulong Connection, uint Offer) first = w.Log.Offers[^1];
            await w.FriendAsync("Mem", FriendAction.Request, "Str").ConfigureAwait(false);
            w.Answer(accept: true);
            w.Log.Offers.Add(first);
        }).ConfigureAwait(true);
        await RequestThen("a minute passes", w =>
        {
            w.Time.Now = w.Time.Now.AddSeconds(61);
            return Task.CompletedTask;
        }).ConfigureAwait(true);
        await RequestThen("Str comes back with an unread list", w =>
        {
            w.Leave("Str");
            w.Log.FailFriendReads = true;
            w.Enter("Str");
            return Task.CompletedTask;
        }).ConfigureAwait(true);

        await FilledSinceTheOfferAsync(recording).ConfigureAwait(true);
    }

    // What was free when the offer was raised is taken when it is answered.
    private static async Task FilledSinceTheOfferAsync(Recording recording)
    {
        static string Short(string line) => line.Length > 300 ? line[..300] + "…" : line;

        foreach (bool accept in (bool[])[true, false])
        {
            string answer = accept ? "accept" : "decline";
            await recording.CaseAsync($"Off invites Str, the last seat is taken, {answer}", async w =>
            {
                await w.GuildAsync("Off", GuildAction.Invite, "Str").ConfigureAwait(false);
                await w.GuildAsync("Off", GuildAction.AcceptApplication, "App").ConfigureAwait(false);
                w.Log.Add("> later");
                w.Answer(accept);
            }, w => OneSeatLeftAsync(w), answer: false, shorten: Short).ConfigureAwait(true);

            foreach (string full in (string[])["Str", "Mem"])
            {
                await recording.CaseAsync($"Str asks Mem, the list of {full} fills, {answer}", async w =>
                {
                    await w.FriendAsync("Str", FriendAction.Request, "Mem").ConfigureAwait(false);
                    (ulong Connection, uint Offer) first = w.Log.Offers[^1];
                    await w.FriendAsync(full, FriendAction.Request, "Off").ConfigureAwait(false);
                    w.Answer(accept: true);
                    w.Log.Offers.Add(first);
                    w.Log.Add("> later");
                    w.Answer(accept);
                }, w => OneFriendLeftAsync(w, full), answer: false, shorten: Short).ConfigureAwait(true);
            }
        }
    }

    private static async Task OneSeatLeftAsync(SocialAnswersWorld w)
    {
        GuildRecord knights = (await w.Log.LoadGuildsAsync().ConfigureAwait(false)).Single(g => g.Tag == "KN");
        List<GuildMember> members = [.. knights.Members];
        while (members.Count < SocialLimits.MaxGuildMembers - 1)
        {
            members.Add(new GuildMember(w.Id($"M{members.Count}"), $"M{members.Count}", GuildRank.Member));
        }

        await w.Log.SeedAsync(knights with { Members = members }).ConfigureAwait(false);
    }

    private static async Task OneFriendLeftAsync(SocialAnswersWorld w, string owner)
    {
        for (int i = 0; (await w.Log.LoadFriendsAsync(w.Id(owner)).ConfigureAwait(false)).Count < SocialLimits.MaxFriends - 1; i++)
        {
            await w.Log.SeedAsync(new FriendRecord(w.Id(owner), owner), new FriendRecord(w.Id($"F{i}"), $"F{i}")).ConfigureAwait(false);
        }
    }

    /// <summary>The cases by what they answer, in the order each answer first came.</summary>
    private sealed class Recording
    {
        private readonly List<string> _answers = [];
        private readonly Dictionary<string, List<string>> _cases = new(StringComparer.Ordinal);

        public string Text
        {
            get
            {
                StringBuilder text = new();
                foreach (string answer in _answers)
                {
                    foreach (string name in _cases[answer])
                    {
                        _ = text.Append(name).Append('\n');
                    }

                    _ = text.Append(answer).Append('\n');
                }

                return text.ToString();
            }
        }

        /// <summary>Runs a case in a world of its own; an offer it raises is accepted, and declined in another world.</summary>
        public async Task CaseAsync(
            string name,
            Func<SocialAnswersWorld, Task> act,
            Func<SocialAnswersWorld, Task>? seed = null,
            SocialRules? rules = null,
            bool failFriendReads = false,
            bool answer = true,
            Func<string, string>? shorten = null)
        {
            bool offered = await this.RunAsync(name, act, seed, rules, failFriendReads, answer ? true : null, shorten).ConfigureAwait(false);
            if (answer && offered)
            {
                _ = await this.RunAsync($"{name} (declined)", act, seed, rules, failFriendReads, false, shorten).ConfigureAwait(false);
            }
        }

        private async Task<bool> RunAsync(
            string name,
            Func<SocialAnswersWorld, Task> act,
            Func<SocialAnswersWorld, Task>? seed,
            SocialRules? rules,
            bool failFriendReads,
            bool? accept,
            Func<string, string>? shorten)
        {
            using SocialAnswersWorld world = await SocialAnswersWorld.CreateAsync(rules, seed, failFriendReads).ConfigureAwait(false);
            await act(world).ConfigureAwait(false);
            bool offered = world.Log.Offers.Count > 0;
            if (offered && accept is bool answered)
            {
                world.Answer(answered);
            }

            string text = string.Concat(world.Log.Lines.Select(line => $"  {shorten?.Invoke(line) ?? line}\n"));
            if (!_cases.TryGetValue(text, out List<string>? names))
            {
                names = [];
                _cases[text] = names;
                _answers.Add(text);
            }

            names.Add(name);
            return offered;
        }
    }
}
