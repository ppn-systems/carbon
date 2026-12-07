// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.World;
using Carbon.Application.Commands.Selectors;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;

namespace Carbon.Application.Commands;

/// <summary>
/// Resolves explicit player names, default self targets, and Minecraft-style target selectors (<c>@s</c>, <c>@p</c>,
/// <c>@a</c>, <c>@r</c>, <c>@e[type=player,...]</c>) on the owning world's tick queue (ADR-065).
/// </summary>
internal static class CommandTargetResolver
{
    public readonly record struct Result(bool Succeeded, OnlinePlayerEntry[] Targets, CommandOutcome Error)
    {
        public static Result Ok(OnlinePlayerEntry[] targets) => new(true, targets, default);
        public static Result Fail(CommandOutcome error) => new(false, [], error);
    }

    public static async Task<Result> ResolvePlayersAsync(
        CommandExecutionContext ctx,
        string? rawToken,
        bool missingMeansSelf,
        string consoleUsage,
        CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(rawToken))
        {
            if (!missingMeansSelf || ctx.Caller.IsConsole || ctx.Caller.ConnectionId == 0UL)
            {
                return Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage));
            }

            return Result.Ok([new OnlinePlayerEntry(ctx.Caller.ConnectionId, Guid.Empty, ctx.Caller.CharacterName)]);
        }

        string token = rawToken.Trim();
        if (!TargetSelector.LooksLikeSelector(token))
        {
            return ctx.Services.Roster.TryFindOnlinePlayer(token, out OnlinePlayerEntry exact)
                ? Result.Ok([exact])
                : Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        if (!TargetSelector.TryParse(token, out TargetSelector? selector, out string? error) || selector is null)
        {
            return Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, error ?? token, "@s|@p|@a|@r|@e"));
        }

        if (selector.Kind == TargetSelectorKind.Self && (ctx.Caller.IsConsole || ctx.Caller.ConnectionId == 0UL))
        {
            return Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage));
        }

        if (!selector.AllowsPlayers)
        {
            return Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        // Console selectors without spatial constraints (@a / @r across all worlds) can query the global roster directly.
        if (ctx.Caller.IsConsole &&
            selector.Kind is TargetSelectorKind.AllPlayers or TargetSelectorKind.RandomPlayer &&
            !selector.MinDistanceTiles.HasValue &&
            !selector.MaxDistanceTiles.HasValue)
        {
            OnlinePlayerEntry[] rosterMatches = ResolveGlobalRosterSelector(ctx.Services.Roster, selector);
            return rosterMatches.Length > 0
                ? Result.Ok(rosterMatches)
                : Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        AdminWorldOutcome worldRes = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.ResolvePlayerSelector, ctx.Caller.ConnectionId, StringArg0: token),
            ct: ct).ConfigureAwait(false);

        if (worldRes.Status == OpStatus.Forbidden)
        {
            return Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.ConsoleRequiresPlayer, consoleUsage));
        }

        if (worldRes.Status == OpStatus.Invalid)
        {
            return Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, worldRes.Arg0.Length > 0 ? worldRes.Arg0 : token, "@s|@p|@a|@r|@e"));
        }

        if (worldRes.Status != OpStatus.Ok || string.IsNullOrEmpty(worldRes.Arg1))
        {
            return Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
        }

        OnlinePlayerEntry[] parsed = ParseWorldSelectorMatches(worldRes.Arg1);
        return parsed.Length > 0
            ? Result.Ok(parsed)
            : Result.Fail(CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, token));
    }

    public static bool IsExplicitPlayerOrSelector(CommandExecutionContext ctx, string token) =>
        TargetSelector.LooksLikeSelector(token) || ctx.Services.Roster.TryFindOnlinePlayer(token, out _);

    public static async Task<CommandOutcome> ForEachAsync(
        CommandExecutionContext ctx,
        OnlinePlayerEntry[] targets,
        Func<OnlinePlayerEntry, CancellationToken, Task<CommandOutcome>> runOne,
        CancellationToken ct)
    {
        CommandOutcome last = new(CommandFeedbackCode.None, IsError: false);
        ulong tick = targets.Length > 1 && !ctx.Caller.IsConsole ? ctx.Services.World.CurrentTick : 0UL;
        for (int i = 0; i < targets.Length; i++)
        {
            CommandOutcome outcome = await runOne(targets[i], ct).ConfigureAwait(false);
            if (i < targets.Length - 1 && !ctx.Caller.IsConsole && outcome.Code != CommandFeedbackCode.None)
            {
                ctx.Services.OutboundSink.SendCommandFeedback(ctx.Caller.ConnectionId, outcome.Code, outcome.IsError, outcome.Args, tick);
            }

            last = outcome;
        }

        return last;
    }

    private static OnlinePlayerEntry[] ResolveGlobalRosterSelector(IChatCommandRoster roster, TargetSelector selector)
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
