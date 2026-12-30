// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common.Wire;
using Carbon.Contracts.Identity.Profiles;
using Carbon.Contracts.Identity.Profiles.C2S;
using Carbon.Contracts.Identity.Profiles.S2C;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Connection;
using Carbon.Desktop.Networking.Core.Transport;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Identity;

/// <summary>Asks a server, before anyone signs in, what state a name is in and what world it serves.</summary>
/// <param name="connection">The session's connection.</param>
/// <param name="onNewConnection">Drops the old world before a new connection is used.</param>
internal sealed class ProfileNameCheck(ServerConnection connection, Action onNewConnection)
{
    private readonly ServerConnection _connection = connection ?? throw new ArgumentNullException(nameof(connection));
    private readonly Action _onNewConnection = onNewConnection ?? throw new ArgumentNullException(nameof(onNewConnection));

    /// <inheritdoc cref="Abstractions.Identity.IAuthenticationGateway"/>
    public async Task<ProfileStatusOutcome> RunAsync(string host, ushort tcpPort, string profileName, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(host) || tcpPort == 0)
        {
            return new ProfileStatusOutcome(false, ProfileAvailability.Locked, GameText.Get("auth.invalid_endpoint"));
        }

        string trimmedName = profileName?.Trim() ?? string.Empty;
        TcpSession? used = null;
        try
        {
            TcpSession tcp = await _connection.OpenAsync(host.Trim(), tcpPort, _onNewConnection, ct).ConfigureAwait(false);
            used = tcp;
            RequestOptions reqOpts = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled).WithFailOnDirective(true);

            using PacketScope<CheckProfileStatus> lease = PacketFactory<CheckProfileStatus>.Acquire();
            lease.Value.ProfileName = trimmedName;
            lease.Value.ClientProtocolVersion = WireProtocol.Version;

            using CheckProfileStatusReply reply = await tcp.RequestAsync<CheckProfileStatusReply>(
                lease.Value,
                reqOpts,
                predicate: null,
                ct).ConfigureAwait(false);

            return new ProfileStatusOutcome(
                Reachable: true,
                Availability: reply.Availability,
                Message: Describe(reply.Availability, trimmedName),
                WorldSeed: reply.WorldSeed,
                TileSize: reply.TileSize,
                Frequency: reply.Frequency,
                SpawnX: reply.SpawnX,
                SpawnY: reply.SpawnY);
        }
        catch (OperationCanceledException) when (ct.IsCancellationRequested)
        {
            throw;
        }
        catch (RequestRejectedException ex)
        {
            // The server answered, so the link stays up, and the text says so instead of "unreachable".
            await Console.Error.WriteLineAsync($"[Auth] Request rejected: {ex.Reason}").ConfigureAwait(false);
            return new ProfileStatusOutcome(
                false, ProfileAvailability.Locked, RefusalWording.RefusedRequest(RequestRejections.IsTooFast(ex), RequestRejections.ReasonText(ex)));
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            await FailedConnection.DropAsync(_connection, used, ex).ConfigureAwait(false);
            string message = ex is ServerBusyException ? ex.Message : GameText.Get("auth.server_unreachable");
            return new ProfileStatusOutcome(false, ProfileAvailability.Locked, message);
        }
    }

    private static string Describe(ProfileAvailability availability, string profileName) => availability switch
    {
        ProfileAvailability.Online => GameText.Format("server_join.error.online", new TextArg("name", profileName)),
        ProfileAvailability.NameTaken => GameText.Format("server_join.error.name_taken", new TextArg("name", profileName)),
        ProfileAvailability.InvalidName => GameText.Get("auth.invalid_name"),
        ProfileAvailability.ProtocolMismatch => GameText.Get("auth.version_mismatch"),
        ProfileAvailability.Locked => GameText.Get("auth.locked"),
        ProfileAvailability.Available or ProfileAvailability.Registered or _ => string.Empty,
    };
}
