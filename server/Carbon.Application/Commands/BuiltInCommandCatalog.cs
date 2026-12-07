// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Globalization;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.Persistence;
using Carbon.Abstractions.World;
using Carbon.Contracts.Common;
using Carbon.Contracts.Social;

namespace Carbon.Application.Commands;

/// <summary>
/// Built-in slash command suite covering server moderation, RBAC, world environment, entities, and zones (ADR-065).
/// </summary>
public static partial class BuiltInCommandCatalog
{
    /// <summary>Creates the complete list of built-in command registrations.</summary>
    public static IReadOnlyList<RegisteredCommand> CreateAll() =>
    [
        new(new CommandDescriptor("help", ["?"], "/help [page]", "command.help"), ExecuteHelpAsync),
        new(new CommandDescriptor("list", ["who"], "/list", "command.list"), ExecuteListAsync),
        new(new CommandDescriptor("say", ["broadcast"], "/say <message>", "command.say"), ExecuteSayAsync),
        new(new CommandDescriptor("seed", [], "/seed", "command.seed"), ExecuteSeedAsync),
        new(new CommandDescriptor("mute", [], "/mute <player> [seconds]", "command.mute"), ExecuteMuteAsync),
        new(new CommandDescriptor("unmute", [], "/unmute <player>", "command.unmute"), ExecuteUnmuteAsync),
        new(new CommandDescriptor("kick", [], "/kick <player> [reason]", "command.kick"), ExecuteKickAsync),
        new(new CommandDescriptor("ban", [], "/ban <accountOrPlayer> [reason]", "command.ban"), ExecuteBanAsync),
        new(new CommandDescriptor("unban", [], "/unban <account>", "command.unban"), ExecuteUnbanAsync),
        new(new CommandDescriptor("role", [], "/role <accountOrPlayer> <roleId>", "command.role"), ExecuteRoleAsync),
        new(new CommandDescriptor("op", [], "/op <accountOrPlayer>", "command.op"), ExecuteOpAsync),
        new(new CommandDescriptor("deop", [], "/deop <accountOrPlayer>", "command.deop"), ExecuteDeopAsync),
        new(new CommandDescriptor("reload", [], "/reload", "command.reload"), ExecuteReloadAsync),
        new(new CommandDescriptor("save", [], "/save", "command.save"), ExecuteSaveAsync),
        new(new CommandDescriptor("stop", [], "/stop", "command.stop"), ExecuteStopAsync),
        new(new CommandDescriptor("locate", [], "/locate <poi|biome>", "command.locate"), ExecuteLocateAsync),
        new(new CommandDescriptor("pos", [], "/pos [player]", "command.pos"), ExecutePosAsync),
        new(new CommandDescriptor("tp", [], "/tp [player] <x> <y> | /tp [player] <target>", "command.tp"), ExecuteTpAsync),
        new(new CommandDescriptor("spawn", [], "/spawn [player]", "command.spawn"), ExecuteSpawnAsync),
        new(new CommandDescriptor("zone", ["warp"], "/zone <worldId> [player]", "command.zone"), ExecuteZoneAsync),
        new(new CommandDescriptor("give", [], "/give [player] <item> [count]", "command.give"), ExecuteGiveAsync),
        new(new CommandDescriptor("clear", [], "/clear [player]", "command.clear"), ExecuteClearAsync),
        new(new CommandDescriptor("gold", [], "/gold [player] <amount>", "command.gold"), ExecuteGoldAsync),
        new(new CommandDescriptor("diamond", [], "/diamond [player] <amount>", "command.diamond"), ExecuteDiamondAsync),
        new(new CommandDescriptor("repair", [], "/repair [player]", "command.repair"), ExecuteRepairAsync),
        new(new CommandDescriptor("enchant", [], "/enchant [player] <enchant> [rank]", "command.enchant"), ExecuteEnchantAsync),
        new(new CommandDescriptor("summon", [], "/summon <monster> [count]", "command.summon"), ExecuteSummonAsync),
        new(new CommandDescriptor("kill", [], "/kill [player|monsters]", "command.kill"), ExecuteKillAsync),
        new(new CommandDescriptor("heal", [], "/heal [player]", "command.heal"), ExecuteHealAsync),
        new(new CommandDescriptor("feed", [], "/feed [player]", "command.feed"), ExecuteFeedAsync),
        new(new CommandDescriptor("effect", [], "/effect [player] <clear|effect> [seconds] [level]", "command.effect"), ExecuteEffectAsync),
        new(new CommandDescriptor("xp", [], "/xp [player] <amount>", "command.xp"), ExecuteXpAsync),
        new(new CommandDescriptor("level", [], "/level [player] <level>", "command.level"), ExecuteLevelAsync),
        new(new CommandDescriptor("god", [], "/god [player] [on|off]", "command.god"), ExecuteGodAsync),
        new(new CommandDescriptor("time", [], "/time <query|set|add|freeze> [value]", "command.time.query"), ExecuteTimeAsync),
        new(new CommandDescriptor("weather", [], "/weather <clear|rain|thunder>", "command.weather"), ExecuteWeatherAsync),
    ];

    private static Task<CommandOutcome> ExecuteHelpAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        const int pageSize = 7;
        List<CommandDescriptor> allowed = [];
        for (int i = 0; i < ctx.Dispatcher.Commands.Count; i++)
        {
            CommandDescriptor desc = ctx.Dispatcher.Commands[i].Descriptor;
            if (ctx.Services.Authorization.CanExecute(ctx.Caller, desc.PermissionNode))
            {
                allowed.Add(desc);
            }
        }

        int totalPages = Math.Max(1, (allowed.Count + pageSize - 1) / pageSize);
        int page = 1;
        if (ctx.Args.Length >= 1 && (!int.TryParse(ctx.Args[0], NumberStyles.Integer, CultureInfo.InvariantCulture, out page) || page < 1))
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[0], "1.." + totalPages.ToString(CultureInfo.InvariantCulture)));
        }

        if (page > totalPages)
        {
            page = totalPages;
        }

        int start = (page - 1) * pageSize;
        int end = Math.Min(allowed.Count, start + pageSize);
        string pageText = page.ToString(CultureInfo.InvariantCulture);
        string totalText = totalPages.ToString(CultureInfo.InvariantCulture);
        string countText = allowed.Count.ToString(CultureInfo.InvariantCulture);

        if (!ctx.Caller.IsConsole)
        {
            ulong tick = ctx.Services.World.CurrentTick;
            ctx.Services.OutboundSink.SendCommandFeedback(ctx.Caller.ConnectionId, CommandFeedbackCode.HelpHeader, isError: false, [pageText, totalText, countText], tick);
            for (int i = start; i < end; i++)
            {
                ctx.Services.OutboundSink.SendCommandFeedback(ctx.Caller.ConnectionId, CommandFeedbackCode.HelpEntry, isError: false, [allowed[i].Syntax], tick);
            }

            return Task.FromResult(new CommandOutcome(CommandFeedbackCode.None, IsError: false));
        }

        List<string> usages = [];
        for (int i = start; i < end; i++)
        {
            usages.Add(allowed[i].Syntax);
        }

        return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.HelpHeader, pageText, totalText, countText, string.Join(" | ", usages)));
    }

    private static Task<CommandOutcome> ExecuteListAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        List<OnlinePlayerEntry> players = [];
        ctx.Services.Roster.CollectOnlinePlayers(players);
        players.Sort(static (a, b) => string.Compare(a.Name, b.Name, StringComparison.OrdinalIgnoreCase));
        List<string> names = new(players.Count);
        for (int i = 0; i < players.Count; i++)
        {
            names.Add(players[i].Name);
        }

        return Task.FromResult(CommandOutcome.Ok(
            CommandFeedbackCode.List,
            players.Count.ToString(CultureInfo.InvariantCulture),
            string.Join(", ", names)));
    }

    private static Task<CommandOutcome> ExecuteSayAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length == 0)
        {
            return Task.FromResult(CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/say <message>"));
        }

        string msg = string.Join(' ', ctx.Args);
        ctx.Services.Roster.BroadcastAnnouncement(ctx.Caller.CharacterName, msg);
        return Task.FromResult(new CommandOutcome(CommandFeedbackCode.None, IsError: false));
    }

    private static Task<CommandOutcome> ExecuteSeedAsync(CommandExecutionContext ctx, CancellationToken ct) =>
        Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.Seed, ctx.Services.World.WorldSeed.ToString(CultureInfo.InvariantCulture)));

    private static async Task<CommandOutcome> ExecuteMuteAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/mute <player> [seconds]");
        }

        int seconds = 600;
        if (ctx.Args.Length >= 2 && (!int.TryParse(ctx.Args[1], NumberStyles.Integer, CultureInfo.InvariantCulture, out seconds) || seconds <= 0))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[1], ">0");
        }

        CommandTargetResolver.Result resolved = await CommandTargetResolver.ResolvePlayersAsync(
            ctx,
            ctx.Args[0],
            missingMeansSelf: false,
            "/mute <player> [seconds]",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        List<OnlinePlayerEntry> allowed = new(resolved.Targets.Length);
        string? skippedProtected = null;
        for (int i = 0; i < resolved.Targets.Length; i++)
        {
            OnlinePlayerEntry entry = resolved.Targets[i];
            CompiledRole targetRole = ctx.Services.RoleTracker.ResolveConnectionRole(entry.ConnectionId);
            if (ctx.Caller.EffectivePriority <= targetRole.Priority)
            {
                skippedProtected ??= entry.Name;
                continue;
            }

            allowed.Add(entry);
        }

        if (allowed.Count == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, skippedProtected ?? ctx.Args[0]);
        }

        string durationText = seconds.ToString(CultureInfo.InvariantCulture);
        return await CommandTargetResolver.ForEachAsync(
            ctx,
            [.. allowed],
            async (target, token) =>
            {
                _ = await ctx.Services.Roster.MutePlayerAsync(target.Name, TimeSpan.FromSeconds(seconds), token).ConfigureAwait(false);
                return CommandOutcome.Ok(CommandFeedbackCode.PlayerMuted, target.Name, durationText);
            },
            ct).ConfigureAwait(false);
    }

    private static async Task<CommandOutcome> ExecuteUnmuteAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/unmute <player>");
        }

        if (Selectors.TargetSelector.LooksLikeSelector(ctx.Args[0]))
        {
            CommandTargetResolver.Result resolved = await CommandTargetResolver.ResolvePlayersAsync(
                ctx,
                ctx.Args[0],
                missingMeansSelf: false,
                "/unmute <player>",
                ct).ConfigureAwait(false);
            if (!resolved.Succeeded)
            {
                return resolved.Error;
            }

            return await CommandTargetResolver.ForEachAsync(
                ctx,
                resolved.Targets,
                async (target, token) =>
                {
                    _ = await ctx.Services.Roster.UnmutePlayerAsync(target.Name, token).ConfigureAwait(false);
                    return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnmuted, target.Name);
                },
                ct).ConfigureAwait(false);
        }

        if (!await ctx.Services.Roster.UnmutePlayerAsync(ctx.Args[0], ct).ConfigureAwait(false))
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
        }

        return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnmuted, ctx.Args[0]);
    }

    private static async Task<CommandOutcome> ExecuteKickAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/kick <player> [reason]");
        }

        CommandTargetResolver.Result resolved = await CommandTargetResolver.ResolvePlayersAsync(
            ctx,
            ctx.Args[0],
            missingMeansSelf: false,
            "/kick <player> [reason]",
            ct).ConfigureAwait(false);
        if (!resolved.Succeeded)
        {
            return resolved.Error;
        }

        List<OnlinePlayerEntry> allowed = new(resolved.Targets.Length);
        string? skippedProtected = null;
        for (int i = 0; i < resolved.Targets.Length; i++)
        {
            OnlinePlayerEntry entry = resolved.Targets[i];
            CompiledRole targetRole = ctx.Services.RoleTracker.ResolveConnectionRole(entry.ConnectionId);
            if (ctx.Caller.EffectivePriority <= targetRole.Priority)
            {
                skippedProtected ??= entry.Name;
                continue;
            }

            allowed.Add(entry);
        }

        if (allowed.Count == 0)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, skippedProtected ?? ctx.Args[0]);
        }

        string reason = ctx.Args.Length >= 2 ? string.Join(' ', ctx.Args[1..]) : "kicked";
        return await CommandTargetResolver.ForEachAsync(
            ctx,
            [.. allowed],
            (target, _) =>
            {
                ctx.Services.DisconnectConnection?.Invoke(target.ConnectionId, reason);
                return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.PlayerKicked, target.Name, reason));
            },
            ct).ConfigureAwait(false);
    }

    private static async Task<CommandOutcome> ExecuteBanAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/ban <accountOrPlayer> [reason]");
        }

        AccountRecord? account = await ResolveAccountAsync(ctx, ctx.Args[0], ct).ConfigureAwait(false);
        if (account is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
        }

        CompiledRole targetRole = ctx.Services.RoleTracker.ResolveEffectiveRole(account.Username, account.RoleId);
        if (ctx.Caller.EffectivePriority <= targetRole.Priority)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, account.Username);
        }

        _ = await ctx.Services.Accounts.SetBannedAsync(account.Id, true, ct).ConfigureAwait(false);
        _ = await ctx.Services.RememberTokens.RevokeAccountAsync(account.Id, ct).ConfigureAwait(false);

        string reason = ctx.Args.Length >= 2 ? string.Join(' ', ctx.Args[1..]) : "banned";
        List<ulong> connections = [];
        ctx.Services.RoleTracker.CollectConnectionsForAccount(account.Id, connections);
        for (int i = 0; i < connections.Count; i++)
        {
            ctx.Services.DisconnectConnection?.Invoke(connections[i], reason);
        }

        return CommandOutcome.Ok(CommandFeedbackCode.PlayerBanned, account.Username, reason);
    }

    private static async Task<CommandOutcome> ExecuteUnbanAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/unban <account>");
        }

        AccountRecord? account = await ctx.Services.Accounts.FindByUsernameAsync(ctx.Args[0].Trim().ToUpperInvariant(), ct).ConfigureAwait(false);
        if (account is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, ctx.Args[0]);
        }

        _ = await ctx.Services.Accounts.SetBannedAsync(account.Id, false, ct).ConfigureAwait(false);
        return CommandOutcome.Ok(CommandFeedbackCode.PlayerUnbanned, account.Username);
    }

    private static async Task<CommandOutcome> ExecuteRoleAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 2)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/role <accountOrPlayer> <roleId>");
        }

        return await ChangeAccountRoleAsync(ctx, ctx.Args[0], ctx.Args[1], ct).ConfigureAwait(false);
    }

    private static async Task<CommandOutcome> ExecuteOpAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/op <accountOrPlayer>");
        }

        return await ChangeAccountRoleAsync(ctx, ctx.Args[0], "admin", ct).ConfigureAwait(false);
    }

    private static async Task<CommandOutcome> ExecuteDeopAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/deop <accountOrPlayer>");
        }

        return await ChangeAccountRoleAsync(ctx, ctx.Args[0], ctx.Services.Authorization.CurrentCatalog.DefaultRoleId, ct).ConfigureAwait(false);
    }

    private static async Task<CommandOutcome> ChangeAccountRoleAsync(
        CommandExecutionContext ctx,
        string targetQuery,
        string rawRoleId,
        CancellationToken ct)
    {
        IRoleCatalog catalog = ctx.Services.Authorization.CurrentCatalog;
        if (!catalog.TryGetRole(rawRoleId, out CompiledRole? newRole) || newRole is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.RoleNotFound, rawRoleId);
        }

        if (newRole.Priority > ctx.Caller.EffectivePriority)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, newRole.Id);
        }

        AccountRecord? account = await ResolveAccountAsync(ctx, targetQuery, ct).ConfigureAwait(false);
        if (account is null)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, targetQuery);
        }

        CompiledRole currentRole = ctx.Services.RoleTracker.ResolveEffectiveRole(account.Username, account.RoleId);
        if (account.Id != ctx.Caller.AccountId && ctx.Caller.EffectivePriority <= currentRole.Priority)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.TargetHigherPriority, account.Username);
        }

        _ = await ctx.Services.Accounts.SetRoleAsync(account.Id, newRole.Id, ct).ConfigureAwait(false);
        List<ulong> updatedConnections = [];
        _ = ctx.Services.RoleTracker.UpdateRoleForAccount(account.Id, newRole.Id, updatedConnections);
        for (int i = 0; i < updatedConnections.Count; i++)
        {
            ulong connId = updatedConnections[i];
            string charName = ctx.Services.Roster.TryGetCharacterName(connId, out string foundName) ? foundName : account.Username;
            ctx.Dispatcher.SyncCommandTreeToConnection(connId, charName);
        }

        return CommandOutcome.Ok(CommandFeedbackCode.RoleUpdated, account.Username, newRole.Id);
    }

    private static async Task<AccountRecord?> ResolveAccountAsync(CommandExecutionContext ctx, string query, CancellationToken ct)
    {
        if (Selectors.TargetSelector.LooksLikeSelector(query))
        {
            CommandTargetResolver.Result res = await CommandTargetResolver.ResolvePlayersAsync(
                ctx,
                query,
                missingMeansSelf: false,
                "/ban <accountOrPlayer>",
                ct).ConfigureAwait(false);
            if (!res.Succeeded || res.Targets.Length != 1)
            {
                return null;
            }

            OnlinePlayerEntry matched = res.Targets[0];
            if (ctx.Services.RoleTracker.TryGetCaller(matched.ConnectionId, matched.Name, out CommandCaller? selCaller) &&
                selCaller is not null &&
                selCaller.AccountId != Guid.Empty)
            {
                return await ctx.Services.Accounts.FindByIdAsync(selCaller.AccountId, ct).ConfigureAwait(false);
            }

            return null;
        }

        if (ctx.Services.Roster.TryFindOnlinePlayer(query, out OnlinePlayerEntry online) &&
            ctx.Services.RoleTracker.TryGetCaller(online.ConnectionId, online.Name, out CommandCaller? onlineCaller) &&
            onlineCaller is not null &&
            onlineCaller.AccountId != Guid.Empty)
        {
            AccountRecord? byOnlineId = await ctx.Services.Accounts.FindByIdAsync(onlineCaller.AccountId, ct).ConfigureAwait(false);
            if (byOnlineId is not null)
            {
                return byOnlineId;
            }
        }

        return await ctx.Services.Accounts.FindByUsernameAsync(query.Trim().ToUpperInvariant(), ct).ConfigureAwait(false);
    }

    private static Task<CommandOutcome> ExecuteReloadAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        uint version = 0U;
        if (ctx.Services.ReloadConfig is not null)
        {
            (_, version) = ctx.Services.ReloadConfig();
        }

        ctx.Services.RoleTracker.RefreshAllConnectionLevels();
        ctx.Dispatcher.BroadcastCommandTrees();
        return Task.FromResult(CommandOutcome.Ok(CommandFeedbackCode.ConfigReloaded, version.ToString(CultureInfo.InvariantCulture)));
    }

    private static async Task<CommandOutcome> ExecuteSaveAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        await ctx.Services.World.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        return CommandOutcome.Ok(CommandFeedbackCode.WorldSaved);
    }

    private static async Task<CommandOutcome> ExecuteStopAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        await ctx.Services.World.FlushDirtyPersistenceAsync(ct).ConfigureAwait(false);
        ctx.Services.RequestShutdown?.Invoke();
        return CommandOutcome.Ok(CommandFeedbackCode.ServerStopping);
    }

    private static async Task<CommandOutcome> ExecuteLocateAsync(CommandExecutionContext ctx, CancellationToken ct)
    {
        if (ctx.Args.Length < 1)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidSyntax, "/locate <poi|biome>");
        }

        AdminWorldOutcome res = await ctx.Services.World.SubmitAdminActionAsync(
            new AdminWorldRequest(AdminWorldActionKind.LocatePoi, ctx.Caller.ConnectionId, StringArg0: ctx.Args[0]),
            ct: ct).ConfigureAwait(false);

        if (res.Status == OpStatus.Ok)
        {
            return CommandOutcome.Ok(CommandFeedbackCode.Located, res.Arg0, res.Arg1, res.Arg2, res.Arg3);
        }

        if (res.Status == OpStatus.Forbidden)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, ctx.Args[0]);
        }

        if (res.Status == OpStatus.NotFound)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.LocateNotFound, ctx.Args[0]);
        }

        return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, ctx.Args[0], "poi|biome");
    }

    private static CommandOutcome MapWorldFailure(AdminWorldOutcome outcome, string fallbackArg)
    {
        if (outcome.Status == OpStatus.NotFound)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.PlayerNotFound, fallbackArg);
        }

        if (outcome.Status == OpStatus.Forbidden)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.NotAvailableInZone, fallbackArg);
        }

        if (outcome.Status == OpStatus.Invalid)
        {
            return CommandOutcome.Fail(CommandFeedbackCode.InvalidArgument, outcome.Arg0.Length > 0 ? outcome.Arg0 : fallbackArg, "valid");
        }

        return CommandOutcome.Fail(CommandFeedbackCode.TargetUnavailable, fallbackArg);
    }
}
