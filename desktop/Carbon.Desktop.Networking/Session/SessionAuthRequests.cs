// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Common;
using Carbon.Contracts.Identity;
using Carbon.Contracts.Identity.C2S;
using Carbon.Contracts.Identity.S2C;
using Carbon.Contracts.Items.C2S;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Items.Races;
using Nalix.Abstractions.Primitives;
using Nalix.Codec.Pooling;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Nalix.SDK.Transport.Extensions;

namespace Carbon.Desktop.Networking.Session;

/// <summary>
/// Stateless authentication request builders, status formatting, and starter character look resolution.
/// </summary>
internal static class SessionAuthRequests
{
    public static async Task<AuthResult> RequestPasswordSignInAsync(
        TcpSession tcp,
        RequestOptions reqOpts,
        string username,
        string password,
        CancellationToken ct)
    {
        using PacketScope<AuthLogin> lease = PacketFactory<AuthLogin>.Acquire();
        lease.Value.Username = username;
        lease.Value.Password = password;
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        return await tcp.RequestAsync<AuthResult>(lease.Value, reqOpts, predicate: null, ct).ConfigureAwait(false);
    }

    public static async Task<AuthResult> RequestTokenSignInAsync(
        TcpSession tcp,
        RequestOptions reqOpts,
        Bytes32 token,
        CancellationToken ct)
    {
        using PacketScope<TokenSignInRequest> lease = PacketFactory<TokenSignInRequest>.Acquire();
        lease.Value.Token = token;
        lease.Value.ClientProtocolVersion = WireProtocol.Version;
        try
        {
            return await tcp.RequestAsync<AuthResult>(lease.Value, reqOpts, predicate: null, ct).ConfigureAwait(false);
        }
        finally
        {
            lease.Value.Token = Bytes32.Zero; // the pooled request must not keep the secret
        }
    }

    public static string FormatAuthStatus(AuthStatus status) => status switch
    {
        AuthStatus.InvalidCredentials => GameText.Get("auth.invalid_credentials"),
        AuthStatus.AccountExists => GameText.Get("auth.username_exists"),
        AuthStatus.Locked => GameText.Get("auth.banned"),
        AuthStatus.InvalidInput => GameText.Get("auth.invalid_format"),
        AuthStatus.ProtocolMismatch => GameText.Get("auth.version_mismatch"),
        AuthStatus.Ok => GameText.Format("auth.error_status", new TextArg("status", status.ToString())),
        _ => GameText.Format("auth.error_status", new TextArg("status", status.ToString())),
    };

    public static CharacterLook StarterLook(RaceCatalog? races, string? bodyCode)
    {
        if (races is null)
        {
            return default;
        }

        CharacterLook look = races.DefaultLook();
        BodyTypeDefinition? body = bodyCode is null
            ? null
            : races.Races[0].Bodies.Find(b => string.Equals(b.Code, bodyCode, StringComparison.OrdinalIgnoreCase));
        if (body is null)
        {
            return look;
        }

        Span<byte> options = stackalloc byte[look.OptionCount];
        look.CopyOptionsTo(options);
        return new CharacterLook(look.RaceId, body.Id, options);
    }
}
