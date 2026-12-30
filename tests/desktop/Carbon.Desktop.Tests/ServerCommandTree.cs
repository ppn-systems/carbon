// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Abstractions.Chat;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Admin;
using Carbon.Application.Commands;
using Carbon.Application.Commands.BuiltIn;
using Carbon.Application.Permissions;
using Carbon.Desktop.Abstractions.Chat;
using NSubstitute;

namespace Carbon.Desktop.Tests;

/// <summary>The command tree the server sends an owner, read as the client reads it (ADR-132).</summary>
internal static class ServerCommandTree
{
    public static List<CommandTreeEntry> ForOwner()
    {
        RoleCatalog catalog = RoleCatalog.CreateDefault();
        RoleCommandAuthorization authorization = new(catalog);
        IWorldAdminService commandWorld = Substitute.For<IWorldAdminService, IWorldSimulationLoop, IWorldSessionGateway>();
        using CarbonDatabase db = CarbonDatabase.CreateInMemory();
        CommandDispatcher dispatcher = BuiltInCommandCatalog.CreateDispatcher(new BuiltInCommandDependencies
        {
            World = commandWorld,
            Loop = (IWorldSimulationLoop)commandWorld,
            Sessions = (IWorldSessionGateway)commandWorld,
            Roster = Substitute.For<IOnlinePlayerRoster>(),
            ChatModeration = Substitute.For<IChatModerationService>(),
            OutboundSink = Substitute.For<ICommandOutboundSink>(),
            Authorization = authorization,
            RoleTracker = new ConnectionRoleTracker(authorization),
            Accounts = db.Accounts,
            RememberTokens = db.RememberTokens,
            ChatEvidence = Substitute.For<IChatEvidence>(),
            Notices = Substitute.For<ISystemNoticeService>(),
        });

        catalog.TryGetRole("owner", out CompiledRole? owner);
        List<CommandTreeEntry> entries = [];
        foreach (string wire in dispatcher.BuildCommandTree(new CommandCaller(1UL, Guid.NewGuid(), "Hero", owner!)))
        {
            entries.Add(CommandTreeEntry.TryParse(wire, out CommandTreeEntry entry)
                ? entry
                : throw new InvalidOperationException(wire));
        }

        return entries;
    }
}
