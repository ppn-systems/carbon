// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Runtime.CompilerServices;
using System.Threading.Tasks;
using Carbon.Desktop.Networking.Session;
using Carbon.Testing;
using Xunit;

namespace Carbon.Desktop.Tests;

public sealed partial class WorldEntryAnswerTests
{
    /// <summary>The server pushes the effects on a character before it answers the entry, so the entry must not empty them after.</summary>
    [Fact]
    public async Task EnterWorld_AnEffectPushedBeforeTheReply_IsStillShownAfterEntering()
    {
        LiveHost host = await LiveHost.StartAsync().ConfigureAwait(true);
        await using ConfiguredAsyncDisposable serving = host.ConfigureAwait(true);
        MultiplayerSession client = Client(host.TcpPort);
        await using ConfiguredAsyncDisposable playing = client.ConfigureAwait(true);
        Guid characterId = await SignUpAsync(client, host.TcpPort, "protected").ConfigureAwait(true);

        (bool entered, string why) = await Eventually.CompletesAsync(client.EnterWorldAsync(characterId), "the world entry is answered").ConfigureAwait(true);

        Assert.True(entered, why);
        // A character that enters for the first time has an effect on it already.
        await UntilAsync(() => client.LocalStatusEffects.Count > 0).ConfigureAwait(true);
    }
}
