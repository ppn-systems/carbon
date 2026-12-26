// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Combat.Statuses.Config;
using Carbon.Contracts.Entities.S2C;
using Carbon.Desktop.Abstractions.Hud;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Networking.Player;
using Carbon.Desktop.Networking.Session;
using Carbon.Progression.Skills;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A rooted client does not predict the dash the server refuses.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class RootedDashLiveTests
{
    [Fact]
    public async Task Cast_ADashWhileRooted_IsRefusedAndSaid()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { WorldId = LiveWorld.Overworld, Tile = live.SpawnTile(LiveWorld.Overworld) })
                .ConfigureAwait(true);
            LocalPlayerState local = (LocalPlayerState)typeof(MultiplayerSession)
                .GetField("_local", BindingFlags.Instance | BindingFlags.NonPublic)!.GetValue(alice.Client)!;
            SkillDefinition dash = SkillBookCatalog.Embedded.All.ToArray().First(static s => s.EffectKind == SkillEffectKind.DashStrike);
            local.Growth.Progression.SetSkillRank(dash.Id, 1);
            StatusEffectLoader.ShippedDefaults().TryGetByKey("slimed", out StatusEffectDefinition slimed).Should().BeTrue();
            using (StatusEffectSync sync = new()
            {
                EffectIds = new ushort[] { slimed.Id },
                Stacks = new byte[] { 1 },
                RemainingMs = new uint[] { 30_000U },
                DurationMs = new uint[] { 30_000U },
                Magnitudes = new float[] { 0f },
                SourceKinds = new byte[] { 0 },
                SourceIds = new ushort[] { 0 },
                Levels = new byte[] { 1 },
            })
            {
                alice.Client.Feature<StatusEffectSession>().OnStatusEffectSync(sync);
            }

            alice.Client.TryCastSkill(dash.Id, alice.Position).Should().BeFalse();
            alice.Drain();

            alice.Notices.Should().Contain(HudNotice.Warning(GameText.Get("hud.skills.no_cast_held")));
        }
    }
}
