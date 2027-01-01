// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Threading;
using Carbon.Application.Commands.Orders;
using Carbon.Handlers.Session;
using Carbon.Hosting.Composition.Accounts;
using Carbon.Hosting.Composition.Commands;
using Microsoft.Extensions.Logging;
using Nalix.Hosting;

namespace Carbon.Hosting.Composition.Bindings;

/// <summary>Maps the slash commands a player sends.</summary>
internal static class CommandHandlerBindings
{
    public static INetworkApplicationBuilder Map(
        INetworkApplicationBuilder builder,
        CommandPorts commands,
        SignInParts signIn,
        CancellationToken stop,
        ILogger logger)
    {
        CommandAnswerDelivery delivery = new(commands.Answers, logger);
        CommandOrders orders = new(commands.Dispatcher, delivery, logger, stop);
        return builder.MapHandlers(() => new CommandHandlers(
            orders, commands.Answers, signIn.Roles, commands.Roster, signIn.Transports));
    }
}
