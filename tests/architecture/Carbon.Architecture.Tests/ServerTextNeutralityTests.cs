// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Xunit;

namespace Carbon.Architecture.Tests;

/// <summary>
/// The server stays language-neutral (ADR-023 D4): server-to-client packets carry codes, enums and stable ids, and the
/// client localizes them. A new <c>string</c> field on an S2C packet is where translated prose would creep in.
/// </summary>
public sealed class ServerTextNeutralityTests
{
    /// <summary>S2C string fields that are not prose. Entry format: <c>Packet.Property</c>. Do NOT add prose fields.</summary>
    private static readonly HashSet<string> s_allowlist = new(StringComparer.Ordinal)
    {
        // Config document names (identifiers such as "items").
        "FetchConfigDocumentsReply.Name",
        "ConfigManifestChangedEvent.Names",

        // Server-synced community mod identifiers, manifest names/versions, and canonical asset paths (ADR-071).
        "FetchModAssetsReply.Path",
        "ModAssetManifestChangedEvent.ModIds",
        "ModAssetManifestChangedEvent.ModNames",
        "ModAssetManifestChangedEvent.ModVersions",
        "ModAssetManifestChangedEvent.Paths",

        // World zone and generator identifiers (ADR-050; localized on client via worlds/biomes).
        "SelectCharacterReply.WorldId",
        "PartyVitalsChangedEvent.WorldId",
        "SelectCharacterReply.GeneratorKind",
        "WorldZoneTransferredEvent.WorldId",
        "WorldZoneTransferredEvent.GeneratorKind",

        // Waystones (ADR-126): names their owners chose, and world ids the client localizes.
        "ListWaystonesReply.Names",
        "ListWaystonesReply.WorldIds",

        // Names players chose.
        "ListCharactersReply.Name",
        "EnhancementAnnouncedEvent.PlayerName",
        "PlayerTradeInvitedEvent.RequesterName",
        "PlayerTradeChangedEvent.PartnerName",

        // Player names; for monsters, NPCs and loot only the English fallback, since the client localizes those from ArchetypeId.
        "EntityEnteredViewEvent.Name",

        // Chat (ADR-058): the sender's chosen name and the line the player typed, relayed as-is (cleaned and masked).
        "ChatMessageEvent.SenderName",
        "ChatMessageEvent.Text",

        // System notice arguments (ADR-058): player names, numbers, monster ids and operator announcements; the client
        // localizes the sentence from SystemNotice.Kind.
        "SystemNoticeEvent.Args",

        // Friends and guilds (ADR-060, ADR-066): character names, guild names/tags/notices chosen by players.
        "FriendListChangedEvent.Names",
        "FriendPresenceChangedEvent.Name",
        "GuildChangedEvent.Name",
        "GuildChangedEvent.Tag",
        "GuildChangedEvent.MemberNames",
        "PartyChangedEvent.Names",

        // A party ping (ADR-122 D4): the character name of the member who pinged.
        "PartyPingedEvent.SenderName",
        "RiftChangedEvent.Member0",
        "RiftChangedEvent.Member1",
        "RiftChangedEvent.Member2",
        "RiftChangedEvent.Member3",
        "RiftChangedEvent.Member4",
        "GuildChangedEvent.Notice",
        "GuildTagsChangedEvent.Names",
        "GuildTagsChangedEvent.Tags",
        "BlockedListChangedEvent.Names",
        "GuildDirectoryChangedEvent.Names",
        "GuildDirectoryChangedEvent.Tags",
        "GuildDirectoryChangedEvent.LeaderNames",
        "GuildDirectoryChangedEvent.Notices",
        "GuildDirectoryChangedEvent.AppliedGuildTags",
        "GuildApplicationsChangedEvent.ApplicantNames",
        "GuildVaultLogChangedEvent.Names",
        "GuildWarChangedEvent.OpponentName",
        "GuildWarChangedEvent.OpponentTag",

        // Achievements and titles (ADR-108 D6): achievement and title ids, and character names players chose.
        "AchievementsChangedEvent.EarnedIds",
        "AchievementsChangedEvent.TitleId",
        "PlayerTitlesChangedEvent.Names",
        "PlayerTitlesChangedEvent.TitleIds",

        // Auction sellers (ADR-086 D8): character names players chose.
        "ListAuctionsReply.SellerNames",

        // Mail (ADR-110 D2): the sender's chosen name and the message they typed, cleaned and masked.
        "ListMailReply.SenderNames",
        "ListMailReply.Texts",

        // Slash commands (ADR-065): non-prose command tree syntax descriptors and numeric/identifier arguments
        // formatted from CommandFeedbackCode on the client.
        "CommandTreeChangedEvent.Entries",
        "CommandFeedbackEvent.Args",
    };

    [Fact]
    public void ServerToClientPackets_ShouldNotGainTextFields()
    {
        Violations.ShouldBeEmpty(
            FindStringFields().Where(f => !s_allowlist.Contains(f)),
            "send a code, enum or stable id and localize it on the client (ADR-023 D4)");
    }

    [Fact]
    public void Allowlist_ShouldNotContainStaleEntries()
    {
        HashSet<string> found = [.. FindStringFields()];
        Violations.ShouldBeEmpty(s_allowlist.Where(e => !found.Contains(e)), "removed fields must be removed from the allowlist");
    }

    private static IEnumerable<string> FindStringFields()
    {
        foreach ((string path, Microsoft.CodeAnalysis.SyntaxTree tree) in LocalizationStore.ParseSources("contracts"))
        {
            if (!path.Contains("/S2C/", StringComparison.Ordinal))
            {
                continue;
            }

            foreach (PropertyDeclarationSyntax property in tree.GetRoot().DescendantNodes().OfType<PropertyDeclarationSyntax>())
            {
                string type = property.Type.ToString().TrimEnd('?');
                if (type is "string" or "string[]" or "String" or "IReadOnlyList<string>" or "List<string>")
                {
                    string owner = property.Ancestors().OfType<TypeDeclarationSyntax>().First().Identifier.Text;
                    yield return $"{owner}.{property.Identifier.Text}";
                }
            }
        }
    }
}
