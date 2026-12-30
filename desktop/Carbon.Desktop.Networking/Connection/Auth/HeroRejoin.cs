// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Threading;
using System.Threading.Tasks;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;

namespace Carbon.Desktop.Networking.Connection.Auth;

/// <summary>The world's half of a reconnect. The reconnect calls both, the second on the pool.</summary>
/// <param name="IsPossible">Whether there is still a character to bring back.</param>
/// <param name="RejoinAsync">
/// Brings the hero back over a signed-in link; <see langword="false"/> when the server did not let it in.
/// </param>
internal sealed record HeroRejoin(Func<bool> IsPossible, Func<TcpSession, RequestOptions, CancellationToken, Task<bool>> RejoinAsync);
