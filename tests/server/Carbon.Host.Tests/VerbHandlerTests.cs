// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Abstractions.Session;
using Carbon.Abstractions.Social;
using Carbon.Abstractions.Social.Parties;
using Carbon.Abstractions.World;
using Carbon.Abstractions.World.Activities;
using Carbon.Combat.Duels;
using Carbon.Combat.War;
using Carbon.Contracts.Entities.Duels.C2S;
using Carbon.Contracts.Entities.Pets.C2S;
using Carbon.Contracts.Social.Friends.C2S;
using Carbon.Contracts.Social.GuildVault.C2S;
using Carbon.Contracts.Social.GuildWars.C2S;
using Carbon.Contracts.Social.Guilds.C2S;
using Carbon.Contracts.Social.Parties;
using Carbon.Contracts.Social.Parties.C2S;
using Carbon.Creatures.Pets;
using Carbon.Handlers.Adventures;
using Carbon.Handlers.Social;
using NSubstitute;
using Nalix.Abstractions.Networking;
using Nalix.Abstractions.Networking.Packets;
using Nalix.Codec.DataFrames;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>ADR-191 D8: the handler of each verb asks its service for that verb, with the fields of its packet.</summary>
public sealed class VerbHandlerTests : IDisposable
{
    private const ulong Sender = 7UL;

    private readonly List<IDisposable> _packets = [];
    private readonly ISocialService _social = Substitute.For<ISocialService>();
    private readonly ISessionTransportRegistry _transports = Substitute.For<ISessionTransportRegistry>();

    public VerbHandlerTests() => _transports.ResolveLogicalConnectionId(Arg.Any<IConnection>()).Returns(Sender);

    [Fact]
    public async Task FriendVerbs_ReachTheFriendService()
    {
        FriendHandlers handlers = new(_social, _transports);

        await handlers.HandleRequestFriendAsync(this.Context<RequestFriend>(p => { p.TargetName = "Bob"; })).ConfigureAwait(true);
        await handlers.HandleRemoveFriendAsync(this.Context<RemoveFriend>(p => { p.TargetName = "Cid"; })).ConfigureAwait(true);

        await _social.Friends.Received(1).RequestAsync(Sender, "Bob").ConfigureAwait(true);
        await _social.Friends.Received(1).RemoveAsync(Sender, "Cid").ConfigureAwait(true);
    }

    [Fact]
    public async Task GuildVerbs_ReachTheirServices()
    {
        GuildHandlers handlers = new(_social, _transports);

        await handlers.HandleFoundGuildAsync(this.Context<FoundGuild>(p => { p.GuildName = "Wolves"; p.GuildTag = "WW"; })).ConfigureAwait(true);
        await handlers.HandleInviteToGuildAsync(this.Context<InviteToGuild>(p => { p.TargetName = "a"; })).ConfigureAwait(true);
        await handlers.HandleSetGuildNoticeAsync(this.Context<SetGuildNotice>(p => { p.Notice = "n"; })).ConfigureAwait(true);
        await handlers.HandleLeaveGuildAsync(this.Context<LeaveGuild>()).ConfigureAwait(true);
        await handlers.HandleKickGuildMemberAsync(this.Context<KickGuildMember>(p => { p.TargetName = "b"; })).ConfigureAwait(true);
        await handlers.HandlePromoteGuildMemberAsync(this.Context<PromoteGuildMember>(p => { p.TargetName = "c"; })).ConfigureAwait(true);
        await handlers.HandleDemoteGuildMemberAsync(this.Context<DemoteGuildMember>(p => { p.TargetName = "d"; })).ConfigureAwait(true);
        await handlers.HandleHandOverGuildLeadAsync(this.Context<HandOverGuildLead>(p => { p.TargetName = "e"; })).ConfigureAwait(true);
        await handlers.HandleDisbandGuildAsync(this.Context<DisbandGuild>()).ConfigureAwait(true);
        await handlers.HandleApplyToGuildAsync(this.Context<ApplyToGuild>(p => { p.GuildTag = "f"; })).ConfigureAwait(true);
        await handlers.HandleCancelGuildApplicationAsync(this.Context<CancelGuildApplication>(p => { p.GuildTag = "g"; })).ConfigureAwait(true);
        await handlers.HandleAcceptGuildApplicationAsync(this.Context<AcceptGuildApplication>(p => { p.TargetName = "h"; })).ConfigureAwait(true);
        await handlers.HandleDeclineGuildApplicationAsync(this.Context<DeclineGuildApplication>(p => { p.TargetName = "i"; })).ConfigureAwait(true);

        await _social.Guilds.Received(1).FoundAsync(Sender, "Wolves", "WW").ConfigureAwait(true);
        await _social.Guilds.Received(1).InviteAsync(Sender, "a").ConfigureAwait(true);
        await _social.Guilds.Received(1).SetNoticeAsync(Sender, "n").ConfigureAwait(true);
        await _social.Membership.Received(1).LeaveAsync(Sender).ConfigureAwait(true);
        await _social.Membership.Received(1).KickAsync(Sender, "b").ConfigureAwait(true);
        await _social.Membership.Received(1).PromoteAsync(Sender, "c").ConfigureAwait(true);
        await _social.Membership.Received(1).DemoteAsync(Sender, "d").ConfigureAwait(true);
        await _social.Membership.Received(1).HandOverLeadAsync(Sender, "e").ConfigureAwait(true);
        await _social.Membership.Received(1).DisbandAsync(Sender).ConfigureAwait(true);
        await _social.Applications.Received(1).ApplyAsync(Sender, "f").ConfigureAwait(true);
        await _social.Applications.Received(1).CancelAsync(Sender, "g").ConfigureAwait(true);
        await _social.Applications.Received(1).AcceptAsync(Sender, "h").ConfigureAwait(true);
        await _social.Applications.Received(1).DeclineAsync(Sender, "i").ConfigureAwait(true);
    }

    [Fact]
    public async Task VaultVerbs_ReachTheVault_WithTheirOperation()
    {
        GuildVaultHandlers handlers = new(_social, _transports);

        await handlers.HandleOpenGuildVaultAsync(this.Context<OpenGuildVault>()).ConfigureAwait(true);
        await handlers.HandleDepositInGuildVaultAsync(this.Context<DepositInGuildVault>(p => { p.BagSlot = 3; p.VaultSlot = 4; p.Quantity = 5; p.ExpectedItemId = 6; })).ConfigureAwait(true);
        await handlers.HandleWithdrawFromGuildVaultAsync(this.Context<WithdrawFromGuildVault>(p => { p.VaultSlot = 8; p.BagSlot = 9; p.Quantity = 1; p.ExpectedItemId = 2; })).ConfigureAwait(true);
        await handlers.HandleDonateToGuildAsync(this.Context<DonateToGuild>(p => { p.Gold = 500L; })).ConfigureAwait(true);

        await _social.Vault.Received(1).OpenAsync(Sender).ConfigureAwait(true);
        await _social.Vault.Received(1).DepositAsync(Sender, 3, 4, 5, 6).ConfigureAwait(true);
        await _social.Vault.Received(1).WithdrawAsync(Sender, 8, 9, 1, 2).ConfigureAwait(true);
        await _social.Vault.Received(1).DonateAsync(Sender, 500L).ConfigureAwait(true);
    }

    [Fact]
    public async Task WarVerbs_ReachTheWar()
    {
        IWorldGuildWarService wars = Substitute.For<IWorldGuildWarService>();
        GuildWarHandlers handlers = new(_transports, wars);

        await handlers.HandleChallengeGuildAsync(this.Context<ChallengeGuild>(p => { p.TargetTag = "KN"; })).ConfigureAwait(true);
        await handlers.HandleAcceptGuildWarAsync(this.Context<AcceptGuildWar>()).ConfigureAwait(true);
        await handlers.HandleDeclineGuildWarAsync(this.Context<DeclineGuildWar>()).ConfigureAwait(true);
        await handlers.HandleSignUpForGuildWarAsync(this.Context<SignUpForGuildWar>()).ConfigureAwait(true);
        await handlers.HandleLeaveGuildWarAsync(this.Context<LeaveGuildWar>()).ConfigureAwait(true);

        await wars.Received(1).SubmitGuildWarCommandAsync(Sender, GuildWarAction.Challenge, "KN").ConfigureAwait(true);
        await wars.Received(1).SubmitGuildWarCommandAsync(Sender, GuildWarAction.Accept, string.Empty).ConfigureAwait(true);
        await wars.Received(1).SubmitGuildWarCommandAsync(Sender, GuildWarAction.Decline, string.Empty).ConfigureAwait(true);
        await wars.Received(1).SubmitGuildWarCommandAsync(Sender, GuildWarAction.SignUp, string.Empty).ConfigureAwait(true);
        await wars.Received(1).SubmitGuildWarCommandAsync(Sender, GuildWarAction.Leave, string.Empty).ConfigureAwait(true);
    }

    [Fact]
    public void PartyVerbs_ReachThePartyService()
    {
        IPartyService parties = Substitute.For<IPartyService>();
        IPartyPingService pings = Substitute.For<IPartyPingService>();
        PartyHandlers handlers = new(parties, pings, _transports);

        handlers.HandleInviteToParty(this.Context<InviteToParty>(p => { p.TargetName = "a"; }));
        handlers.HandleLeaveParty(this.Context<LeaveParty>());
        handlers.HandleKickPartyMember(this.Context<KickPartyMember>(p => { p.TargetName = "b"; }));
        handlers.HandlePromotePartyMember(this.Context<PromotePartyMember>(p => { p.TargetName = "c"; }));
        handlers.HandleDisbandParty(this.Context<DisbandParty>());

        parties.Received(1).Invite(Sender, "a");
        parties.Received(1).Leave(Sender);
        parties.Received(1).Kick(Sender, "b");
        parties.Received(1).Promote(Sender, "c");
        parties.Received(1).Disband(Sender);

        handlers.HandlePingParty(this.Context<PingParty>(p => { (p.TileX, p.TileY, p.Kind) = (3, -4, PartyPingKind.Danger); }));
        pings.Received(1).Ping(Sender, 3, -4, PartyPingKind.Danger);
    }

    [Fact]
    public async Task DuelVerbs_ReachTheDuelsOfTheSendersWorld()
    {
        IWorldDuelService duels = Substitute.For<IWorldDuelService>();
        IConnectionPort<IWorldDuelService> port = Substitute.For<IConnectionPort<IWorldDuelService>>();
        port.Resolve(Sender).Returns(duels);
        DuelHandlers handlers = new(port, _transports);

        await handlers.HandleInviteToDuelAsync(this.Context<InviteToDuel>(p => { p.TargetNetworkId = 11UL; })).ConfigureAwait(true);
        await handlers.HandleAcceptDuelAsync(this.Context<AcceptDuel>(p => { p.TargetNetworkId = 12UL; })).ConfigureAwait(true);
        await handlers.HandleDeclineDuelAsync(this.Context<DeclineDuel>(p => { p.TargetNetworkId = 13UL; })).ConfigureAwait(true);
        await handlers.HandleForfeitDuelAsync(this.Context<ForfeitDuel>()).ConfigureAwait(true);

        await duels.Received(1).SubmitDuelCommandAsync(Sender, DuelAction.Invite, 11UL).ConfigureAwait(true);
        await duels.Received(1).SubmitDuelCommandAsync(Sender, DuelAction.Accept, 12UL).ConfigureAwait(true);
        await duels.Received(1).SubmitDuelCommandAsync(Sender, DuelAction.Decline, 13UL).ConfigureAwait(true);
        await duels.Received(1).SubmitDuelCommandAsync(Sender, DuelAction.Forfeit, 0UL).ConfigureAwait(true);
    }

    [Fact]
    public async Task PetVerbs_ReachTheStableOfTheSendersWorld()
    {
        IWorldPetService pets = Substitute.For<IWorldPetService>();
        IConnectionPort<IWorldPetService> port = Substitute.For<IConnectionPort<IWorldPetService>>();
        port.Resolve(Sender).Returns(pets);
        PetHandlers handlers = new(port, _transports);

        await handlers.HandleSummonPetAsync(this.Context<SummonPet>(p => { p.Slot = 1; })).ConfigureAwait(true);
        await handlers.HandleDismissPetAsync(this.Context<DismissPet>()).ConfigureAwait(true);
        await handlers.HandleFeedPetAsync(this.Context<FeedPet>(p => { p.Slot = 2; p.BagSlot = 3; })).ConfigureAwait(true);
        await handlers.HandleReleasePetAsync(this.Context<ReleasePet>(p => { p.Slot = 4; })).ConfigureAwait(true);

        await pets.Received(1).SubmitPetCommandAsync(Sender, PetAction.Summon, 1, 0).ConfigureAwait(true);
        await pets.Received(1).SubmitPetCommandAsync(Sender, PetAction.Dismiss, 0, 0).ConfigureAwait(true);
        await pets.Received(1).SubmitPetCommandAsync(Sender, PetAction.Feed, 2, 3).ConfigureAwait(true);
        await pets.Received(1).SubmitPetCommandAsync(Sender, PetAction.Release, 4, 0).ConfigureAwait(true);
    }

    public void Dispose()
    {
        foreach (IDisposable packet in _packets)
        {
            packet.Dispose();
        }
    }

    private IPacketContext<TPacket> Context<TPacket>(Action<TPacket>? fill = null)
        where TPacket : PacketBase<TPacket>, IPacketStaticOpcode, new()
    {
        TPacket packet = new();
        _packets.Add(packet);
        fill?.Invoke(packet);
        IPacketContext<TPacket> context = Substitute.For<IPacketContext<TPacket>>();
        _ = context.Packet.Returns(packet);
        _ = context.Connection.Returns(Substitute.For<IConnection>());
        _ = context.Sender.Returns(Substitute.For<IPacketSender>());
        return context;
    }
}
