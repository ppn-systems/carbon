// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Abstractions.Commands;
using Carbon.Abstractions.Permissions;
using Carbon.Contracts.Social;
using Carbon.Contracts.Social.C2S;
using Carbon.Contracts.Social.S2C;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Abstractions.Security;
using Nalix.Codec.Pooling;
using Carbon.Abstractions.Session;

namespace Carbon.Handlers.Commands;

/// <summary>
/// Authoritative slash command packet handler (<see cref="SocialOpCode.CommandExecute"/>, ADR-065).
/// </summary>
[PacketHandler("Carbon.Commands")]
public sealed class CommandHandlers
{
    private readonly ICommandDispatcher _dispatcher;
    private readonly IConnectionRoleTracker _roles;
    private readonly IOnlinePlayerRoster _roster;
    private readonly ISessionTransportRegistry _transports;
    private readonly Func<ulong> _currentTick;

    /// <summary>Initializes a new instance of the <see cref="CommandHandlers"/> class.</summary>
    public CommandHandlers(
        ICommandDispatcher dispatcher,
        IConnectionRoleTracker roles,
        IOnlinePlayerRoster roster,
        ISessionTransportRegistry transports,
        Func<ulong> currentTick)
    {
        _dispatcher = dispatcher ?? throw new ArgumentNullException(nameof(dispatcher));
        _roles = roles ?? throw new ArgumentNullException(nameof(roles));
        _roster = roster ?? throw new ArgumentNullException(nameof(roster));
        _transports = transports ?? throw new ArgumentNullException(nameof(transports));
        _currentTick = currentTick ?? throw new ArgumentNullException(nameof(currentTick));
    }

    /// <summary>Opcode <c>0x5006</c>. Validates caller RBAC permissions, runs the typed slash command, and sends feedback.</summary>
    [PacketOpcode(SocialOpCode.CommandExecute)]
    [PacketPermission(PermissionLevel.USER)]
    [PacketRateLimit(12, 4)]
    [PacketTimeout(5_000)]
    public async ValueTask HandleCommandExecuteAsync(IPacketContext<CommandExecute> context)
    {
        ArgumentNullException.ThrowIfNull(context);

        // Captured before the first await: the pooled context may be recycled while awaiting world ticks (audit TS-4).
        IConnection connection = context.Connection;
        IPacketSender sender = context.Sender;
        CancellationToken ct = context.CancellationToken;
        string rawCommand = context.Packet.Text;
        ulong connectionId = _transports.ResolveLogicalConnectionId(connection);

        string characterName = _roster.TryGetCharacterName(connectionId, out string name) ? name : string.Empty;
        if (!_roles.TryGetCaller(connectionId, characterName, out CommandCaller? caller) || caller is null)
        {
            await SendFeedbackAsync(sender, CommandFeedbackCode.TargetUnavailable, isError: true, [characterName.Length > 0 ? characterName : "player"], _currentTick(), ct).ConfigureAwait(false);
            return;
        }

        CommandOutcome outcome = await _dispatcher.ExecuteAsync(caller, rawCommand, ct).ConfigureAwait(false);
        ulong tick = _currentTick();
        if (outcome.Code != CommandFeedbackCode.None)
        {
            await SendFeedbackAsync(sender, outcome.Code, outcome.IsError, outcome.Args, tick, ct).ConfigureAwait(false);
        }

        if (outcome.AdditionalLines is { Count: > 0 } additionalLines)
        {
            for (int i = 0; i < additionalLines.Count; i++)
            {
                CommandOutcome line = additionalLines[i];
                if (line.Code != CommandFeedbackCode.None)
                {
                    await SendFeedbackAsync(sender, line.Code, line.IsError, line.Args, tick, ct).ConfigureAwait(false);
                }
            }
        }
    }

    private static async ValueTask SendFeedbackAsync(
        IPacketSender sender,
        CommandFeedbackCode code,
        bool isError,
        string[] args,
        ulong serverTick,
        CancellationToken ct)
    {
        using PacketScope<CommandFeedback> lease = PacketFactory<CommandFeedback>.Acquire();
        CommandFeedback pkt = lease.Value;
        pkt.Code = code;
        pkt.IsError = isError;
        pkt.Args = args;
        pkt.ServerTick = serverTick;
        try
        {
            await sender.ReplyAsync(pkt, ct).ConfigureAwait(false);
        }
        finally
        {
            pkt.Args = [];
        }
    }
}
