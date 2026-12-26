// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Numerics;
using System.Threading;
using System.Threading.Tasks;
using Carbon.Contracts.Identity.C2S;
using Carbon.Desktop.Audio;
using Carbon.Desktop.Gameplay.Audio;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Networking.Session;
using Carbon.Desktop.Networking.World;
using Carbon.Desktop.Tests.Fakes;
using FluentAssertions;
using Nalix.SDK.Options;
using Nalix.SDK.Transport;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A link that drops and comes back changes nothing of what the hero owns, on screen or in the ear.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class ReconnectPurseLiveTests
{
    [Fact]
    public async Task Rejoin_AHeroWithGoldAndDiamonds_KeepsThePurseAndHearsNoCoins()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            HeroSeed seed = new() { Tile = live.SpawnTile(LiveWorld.Skyhaven), Gold = 500, Diamonds = 7 };
            LiveHeroClient hero = await live.JoinAsync("ada", seed).ConfigureAwait(true);
            MultiplayerSession client = hero.Client;
            await live.UntilAsync(() => client.LocalPlayerGold == 500 && client.LocalPlayerDiamonds == 7, "the purse is told").ConfigureAwait(true);
            using NamedAudio sound = NamedAudio.Create();
            WorldSoundDirector director = new(sound.Audio);
            WorldSoundProbe probe = new();
            HudUiState hud = new();
            long least = long.MaxValue;
            void Listen()
            {
                WorldSoundFrame frame = probe.Read(client, hud, Vector2.Zero, night: false, rain: 0f);
                director.Update(in frame, client.RemoteEntities, 1f / 30f);
                sound.Audio.Update(1f / 30f);
                least = long.Min(least, long.Min(client.LocalPlayerGold, client.LocalPlayerDiamonds));
            }

            Listen();
            sound.Started.Clear();

            // What a reconnect does once it has signed in again, over the link the hero is on.
            TcpSession tcp = client.Connection.Tcp!;
            RequestOptions asking = RequestOptions.Default.WithTimeout(5000).WithEncrypt(tcp.State.EncryptionEnabled);
            Task<bool> rejoin = client.Feature<WorldEntrySession>().RejoinAsync(tcp, asking, CancellationToken.None);
            int after = 0;
            await live.UntilAsync(
                () =>
                {
                    Listen();
                    after = rejoin.IsCompleted ? after + 1 : 0;
                    return after > 30;
                },
                "the hero is back").ConfigureAwait(true);

            (await rejoin.ConfigureAwait(true)).Should().BeTrue("the server takes the hero back");
            least.Should().Be(7, "the purse is never shown empty");
            sound.Started.Should().NotContain(file => file.StartsWith("loot_") || file.StartsWith("trade_"));
            live.ShouldHaveSent(typeof(CharacterSelect));
        }
    }
}
