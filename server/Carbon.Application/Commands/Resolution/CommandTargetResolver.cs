// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands.Binding;
using Carbon.Application.World.Admin.Selectors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social.Commands;

namespace Carbon.Application.Commands.Resolution;

/// <summary>
/// Resolves explicit player names, default self targets, and Minecraft-style target selectors (<c>@s</c>, <c>@p</c>,
/// <c>@a</c>, <c>@r</c>, <c>@e[type=player,...]</c>) on the owning world's tick queue (ADR-065).
/// </summary>
internal static class CommandTargetResolver
{
    public readonly record struct Outcome(bool Succeeded, OnlinePlayerEntry[] Targets, CommandOutcome Error)
    {
        public static Outcome Ok(OnlinePlayerEntry[] targets) => new(true, targets, default);
        public static Outcome Fail(CommandOutcome error) => new(false, [], error);
    }

    public static async Task<Outcome> ResolvePlayersAsync(
        CommandCaller caller,
        IOnlinePlayerRoster roster,
        IWorldAdminService world,
        string? rawToken,
        bool missingMeansSelf,
        string consoleUsage,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            if (!missingMeansSelf || caller.IsConsole || caller.ConnectionId == 0UL)
            {
                return Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage));
            }

            return Outcome.Ok([new OnlinePlayerEntry(caller.ConnectionId, Guid.Empty, caller.CharacterName)]);
        }

        string token = rawToken.Trim();
        if (!TargetSelector.LooksLikeSelector(token))
        {
            return roster.TryFindOnlinePlayer(token, out OnlinePlayerEntry exact)
                ? Outcome.Ok([exact])
                : Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        if (!TargetSelector.TryParse(token, out TargetSelector? selector, out string? error) || selector is null)
        {
            return Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, error ?? token, "@s|@p|@a|@r|@e"));
        }

        if (selector.Kind == TargetSelectorKind.Self && (caller.IsConsole || caller.ConnectionId == 0UL))
        {
            return Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage));
        }

        if (!selector.AllowsPlayers)
        {
            return Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        // Console selectors without spatial constraints (@a / @r across all worlds) can query the global roster directly.
        if (caller.IsConsole &&
            selector.Kind is TargetSelectorKind.AllPlayers or TargetSelectorKind.RandomPlayer &&
            !selector.MinDistanceTiles.HasValue &&
            !selector.MaxDistanceTiles.HasValue)
        {
            OnlinePlayerEntry[] rosterMatches = ResolveGlobalRosterSelector(roster, selector);
            return rosterMatches.Length > 0
                ? Outcome.Ok(rosterMatches)
                : Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        WorldAdminOutcome worldRes = await world.SubmitAdminActionAsync(
            new WorldAdminRequest(WorldAdminActionKind.ResolvePlayerSelector, caller.ConnectionId, StringArg0: token),
            ct: ct).ConfigureAwait(false);

        if (worldRes.Status == OpStatus.Forbidden)
        {
            return Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage));
        }

        if (worldRes.Status == OpStatus.Invalid)
        {
            return Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, worldRes.Arg0.Length > 0 ? worldRes.Arg0 : token, "@s|@p|@a|@r|@e"));
        }

        if (worldRes.Status != OpStatus.Ok || string.IsNullOrEmpty(worldRes.Arg1))
        {
            return Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        OnlinePlayerEntry[] parsed = ParseWorldSelectorMatches(worldRes.Arg1);
        return parsed.Length > 0
            ? Outcome.Ok(parsed)
            : Outcome.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
    }

    /// <summary>Runs <paramref name="runOne"/> for each player the line names, the caller when it names none.</summary>
    public static async Task<CommandOutcome> ForTargetsAsync(
        CommandCaller caller,
        IOnlinePlayerRoster roster,
        IWorldAdminService world,
        CommandArguments arguments,
        Func<OnlinePlayerEntry, CancellationToken, Task<CommandOutcome>> runOne,
        CancellationToken ct)
    {
        Outcome resolved = await ResolvePlayersAsync(
            caller, roster, world, arguments.Word("player"), missingMeansSelf: true, arguments.ConsoleUsage, ct).ConfigureAwait(false);
        return resolved.Succeeded
            ? await ForEachAsync(resolved.Targets, runOne, ct).ConfigureAwait(false)
            : resolved.Error;
    }

    public static async Task<CommandOutcome> ForEachAsync(
        OnlinePlayerEntry[] targets,
        Func<OnlinePlayerEntry, CancellationToken, Task<CommandOutcome>> runOne,
        CancellationToken ct)
    {
        if (targets.Length == 0)
        {
            return new CommandOutcome(CommandFeedbackCode.None, IsError: false);
        }

        if (targets.Length == 1)
        {
            return await runOne(targets[0], ct).ConfigureAwait(false);
        }

        CommandOutcome first = await runOne(targets[0], ct).ConfigureAwait(false);
        List<CommandOutcome> extra = new(targets.Length - 1);
        for (int i = 1; i < targets.Length; i++)
        {
            CommandOutcome next = await runOne(targets[i], ct).ConfigureAwait(false);
            if (next.Code != CommandFeedbackCode.None)
            {
                extra.Add(next);
            }
        }

        return extra.Count > 0 ? first.WithAdditionalLines(extra) : first;
    }

    private static OnlinePlayerEntry[] ResolveGlobalRosterSelector(IOnlinePlayerRoster roster, TargetSelector selector)
    {
        List<OnlinePlayerEntry> all = [];
        roster.CollectOnlinePlayers(all);
        List<OnlinePlayerEntry> matched = new(all.Count);
        for (int i = 0; i < all.Count; i++)
        {
            if (selector.MatchesPlayer(all[i].Name, 0f))
            {
                matched.Add(all[i]);
            }
        }

        if (matched.Count > 1)
        {
            if (selector.Kind == TargetSelectorKind.RandomPlayer)
            {
                for (int i = matched.Count - 1; i > 0; i--)
                {
                    int j = Random.Shared.Next(i + 1);
                    (matched[i], matched[j]) = (matched[j], matched[i]);
                }
            }
            else
            {
                matched.Sort(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
            }
        }

        int take = Math.Min(matched.Count, selector.EffectiveLimit);
        OnlinePlayerEntry[] result = new OnlinePlayerEntry[take];
        for (int i = 0; i < take; i++)
        {
            result[i] = matched[i];
        }

        return result;
    }

    private static OnlinePlayerEntry[] ParseWorldSelectorMatches(string payload)
    {
        string[] lines = payload.Split('\n', StringSplitOptions.RemoveEmptyEntries);
        List<OnlinePlayerEntry> result = new(lines.Length);
        for (int i = 0; i < lines.Length; i++)
        {
            int sep = lines[i].IndexOf('|', StringComparison.Ordinal);
            if (sep <= 0)
            {
                continue;
            }

            if (ulong.TryParse(lines[i].AsSpan(0, sep), NumberStyles.Integer, CultureInfo.InvariantCulture, out ulong connId))
            {
                result.Add(new OnlinePlayerEntry(connId, Guid.Empty, lines[i][(sep + 1)..]));
            }
        }

        return [.. result];
    }
}
