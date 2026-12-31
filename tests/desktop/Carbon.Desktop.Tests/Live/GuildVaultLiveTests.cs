// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Linq;
using System.Threading.Tasks;
using Carbon.Contracts.Social.GuildVault;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Contracts.Social.Notices.C2S;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Abstractions.World.Combat;
using Carbon.Desktop.Hud.Economy.Storage;
using Carbon.Economy.Vault;
using Carbon.Items.Containers;
using FluentAssertions;
using Xunit;

namespace Carbon.Desktop.Tests.Live;

/// <summary>A guild and its vault (ADR-085) shared by two real clients.</summary>
[Collection(LiveHostGroup.Name)]
public sealed class GuildVaultLiveTests
{
    [Fact]
    public async Task Vault_ShowsADepositToTheOtherMember_AndANewMemberMayNotWithdraw()
    {
        LiveWorld live = await LiveWorld.StartAsync().ConfigureAwait(true);
        await using (live.ConfigureAwait(true))
        {
            uint log = live.Item("wood_log");
            (int x, int y) = GuildVaultSite.Tile;
            LiveHeroClient alice = await live.JoinAsync("alice", new HeroSeed { Tile = (x, y + 1), Gold = 100_000, Bag = bag => bag.SetSlot(0, new ItemSlot(log, 10)) }).ConfigureAwait(true);
            LiveHeroClient bob = await live.JoinAsync("bob", new HeroSeed { Tile = (x + 1, y + 1) }).ConfigureAwait(true);

            alice.Client.Social.GuildRequests.TryFound("Iron Oath", "IO").Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Social.Snapshot.InGuild, "the guild is founded").ConfigureAwait(true);
            alice.Client.Social.GuildRequests.TryInvite("bob").Should().BeTrue();
            await live.UntilAsync(() => bob.Lines.Any(l => l.HasOpenOffer), "bob is invited").ConfigureAwait(true);
            bob.Client.Chat.TryAnswer(bob.Lines.First(l => l.HasOpenOffer).NoticeId, accept: true).Should().BeTrue();
            await live.UntilAsync(
                () => bob.Client.Social.Snapshot.GuildName == "Iron Oath" && alice.Client.Social.Snapshot.Members.Count == 2,
                "both see the member").ConfigureAwait(true);

            await live.UntilAsync(() => bob.See(alice) is not null, "bob sees alice").ConfigureAwait(true);
            alice.Client.Social.Vault.TryOpen().Should().BeTrue();
            alice.Client.Pose.Action.Kind.Should().Be(ActionAnimationKind.Reach, "the own hero reaches at the click");
            await live.UntilAsync(() => bob.See(alice)?.ActiveActionKind == ActionAnimationKind.Reach, "bob sees alice reach for the guild chest").ConfigureAwait(true);
            bob.Client.Social.Vault.TryOpen().Should().BeTrue();
            await live.UntilAsync(() => alice.Client.Social.Vault.Active is not null && bob.Client.Social.Vault.Active is not null, "both windows open").ConfigureAwait(true);
            alice.Client.Social.Vault.TryDeposit(0, 0, (ushort)log).Should().BeTrue();
            await live.UntilAsync(
                () => alice.Count(log) == 0 && bob.Client.Social.Vault.Active?.Slots[0].Quantity == 10,
                "bob sees the logs").ConfigureAwait(true);

            bob.Client.Social.Vault.TryWithdraw(0, 0, (ushort)log).Should().BeTrue();
            GuildVaultResult refusal = GuildVaultResult.Ok;
            await live.UntilAsync(() => (refusal = bob.Client.Social.Vault.TryTakeRefusal()) != GuildVaultResult.Ok, "bob is refused").ConfigureAwait(true);
            GuildVaultText.Refusal(refusal).Should().Be(GameText.Get("guild_vault.error.joined_too_recently"));
            bob.Count(log).Should().Be(0);
            alice.Client.Social.Vault.Active!.Slots[0].Quantity.Should().Be(10);

            live.ShouldHaveSent(typeof(FoundGuild), typeof(InviteToGuild), typeof(OpenGuildVault), typeof(DepositInGuildVault), typeof(WithdrawFromGuildVault), typeof(AnswerSystemNotice));
        }
    }
}
