// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Contracts.Common;

/// <summary>
/// Global Carbon wire protocol metadata shared across all modules.
/// </summary>
public static class WireProtocol
{
    /// <summary>
    /// Current wire protocol version negotiated during authentication. 2: <c>CharacterCreate</c> no longer carries a
    /// starting class (ADR-030). 3: <c>StatusEffectSync</c> carries a level per entry and <c>CombatHit</c> the pulsing
    /// effect's level (ADR-036). 4: the dead opcodes <c>0x1101</c>, <c>0x1110</c>,
    /// <c>0x1130</c>, <c>0x4007</c>, <c>0x4008</c>, <c>0x4041</c> and <c>0x4042</c> are retired (ADR-038). 5: the never-read fields of ADR-038
    /// batch 2 leave their packets. 6: <c>EntityDeltaBatch</c> no longer carries <c>DirtyMasks</c>
    /// (ADR-038 batch 3). 7: <c>MapChunkDelta</c> and <c>MapPropChanged</c> carry the tree growth stage, and
    /// <c>MapChunkDelta</c> the trees players planted (ADR-040). 8: the packed appearance byte leaves
    /// <c>CharacterCreate</c>, <c>CharacterSummary</c> and <c>CharacterEnterWorld</c> for a structured look (race id, body
    /// type, option choices), which <c>EntitySpawn</c> also carries for players (ADR-042). 9: active skill bar slot
    /// assignment (<c>EntityEquipSkill</c>, <c>PlayerStatsSync.EquippedSkillIds</c>), skill rank visual evolution
    /// (<c>SkillCastBroadcast.SkillRank</c>), per-attack monster VFX (<c>EntityAttackPhase.VisualVfxId</c>), and monster
    /// elite ranks (<c>EntitySpawn.MonsterRank</c>) (ADR-048). 10: entity jump input (<c>EntityMoveInput.Jump</c>)
    /// and airborne heights (<c>EntityDeltaBatch.JumpHeights</c>) (ADR-049). 11: <c>RespawnRequest.Mode</c> adds
    /// in-place diamond revival alongside sanctuary respawn. 12: multi-world zone metadata on
    /// <c>CharacterEnterWorld</c>, <c>PortalInteract</c> (<c>0x110C</c>), and <c>WorldZoneTransfer</c>
    /// (<c>0x1134</c>) (ADR-050). 13: furnace smelting, <c>FurnaceOpen</c> (<c>0x40B0</c>), <c>FurnaceTransfer</c>
    /// (<c>0x40B1</c>) and <c>FurnaceStatus</c> (<c>0x40B4</c>) (ADR-053). 14: item enchantments (ADR-052): <c>InventorySlotItem</c> and
    /// <c>InventorySlotChanged</c> carry the enchant lines and count, <c>EntitySpawn</c> and <c>EntityEquipmentChanged</c>
    /// the weapon's line count, and <c>EnchantItemRequest</c> (<c>0x40B8</c>) / <c>EnchantItemResult</c> (<c>0x40B9</c>) run the
    /// Enchanting panel. 15: <c>EntitySpawn.WeaponEnchantLines</c> and <c>EntityEquipmentChanged.WeaponEnchantLines</c> carry a
    /// packed enchant glow (line count in bits 0-2, dominant category in bits 4-6) instead of the bare line count; same byte,
    /// same order, new meaning (ADR-054). 16: <c>EntitySpawn</c> and <c>EntityEquipmentChanged</c> append the forge level and packed
    /// enchant glow of each worn armour piece (head, chest, legs, feet; 8 bytes) so other players see the armour effects (ADR-055). 17: chat and system notices, <c>ChatSend</c> (<c>0x5001</c>),
    /// <c>ChatBlockRequest</c> (<c>0x5002</c>), <c>SystemNoticeAnswer</c> (<c>0x5003</c>), <c>ChatMessage</c> (<c>0x5010</c>),
    /// <c>SystemNotice</c> (<c>0x5011</c>) and <c>ChatSettings</c> (<c>0x5012</c>) (ADR-058). 18: player-to-player trade, <c>PlayerTradeRequest</c> (<c>0x40C0</c>),
    /// <c>PlayerTradeRespond</c> (<c>0x40C1</c>), <c>PlayerTradeOffer</c> (<c>0x40C2</c>), <c>PlayerTradeCommand</c> (<c>0x40C3</c>),
    /// <c>PlayerTradeInvite</c> (<c>0x40C8</c>) and <c>PlayerTradeStatus</c> (<c>0x40C9</c>) (ADR-059). 19: friends and guilds, <c>FriendCommand</c> (<c>0x5004</c>),
    /// <c>GuildCommand</c> (<c>0x5005</c>), <c>FriendList</c> (<c>0x5013</c>), <c>FriendPresence</c> (<c>0x5014</c>),
    /// <c>GuildInfo</c> (<c>0x5015</c>) and <c>GuildTagSync</c> (<c>0x5016</c>), and the Guild chat channel opens (ADR-060). 20: slash commands, RBAC, and world environment sync,
    /// <c>CommandExecute</c> (<c>0x5006</c>), <c>CommandTreeSync</c> (<c>0x5017</c>), <c>CommandFeedback</c> (<c>0x5018</c>), and <c>WorldEnvironmentSync</c> (<c>0x1135</c>) (ADR-065). 21: social hub,
    /// presence metadata (<c>Level</c>, <c>ClassId</c>, <c>LastOnlineUnixSeconds</c>), guild notice/created date, synced block list (<c>BlockedList</c> <c>0x5019</c>),
    /// guild directory &amp; leaderboard (<c>GuildDirectoryRequest</c> <c>0x5007</c>, <c>GuildDirectorySync</c> <c>0x501A</c>), and join applications (<c>GuildApplicationsSync</c> <c>0x501B</c>) (ADR-066). 22: <c>EntitySpawn.VisualEffects</c>,
    /// <c>EntityDeltaBatch.VisualEffects</c> (<c>ActorVisualEffectMask</c>), and <c>MapStructureChanged.IsDamaged</c> (ADR-067). 23: lunar cycle, Blood Moon events,
    /// and moon override metadata on <c>WorldEnvironmentSync</c>, plus <c>MoonQuery</c>/<c>MoonSet</c>/<c>NightEventUpdated</c> feedback codes (ADR-068).
    /// 24: <c>skills.json</c>/<c>npcs.json</c> synced documents, <c>ModList</c>, and <c>ModScriptMessage</c> feedback codes for community modding (ADR-069).
    /// 25: relocate account remember-token and entity death/respawn/status/oxygen/stamina packets from <c>Carbon.Contracts.Items</c>
    /// into <c>IdentityOpCode</c> (<c>0x0107–0x0109</c>, <c>0x0112</c>) and <c>EntityOpCode</c> (<c>0x1207</c>, <c>0x1239–0x123C</c>), retiring the old <c>0x40xx</c> ids (ADR-070).
    /// 26: server-to-client mod asset sync (<c>ModAssetRequest</c> <c>0x0202</c>, <c>ModAssetManifest</c> <c>0x0211</c>,
    /// <c>ModAssetChunk</c> <c>0x0221</c>) (ADR-071). 27: storage chests (<c>ChestOpen</c> <c>0x40D0</c>,
    /// <c>ChestTransfer</c> <c>0x40D1</c>, <c>ChestStatus</c> <c>0x40D4</c>) (ADR-072).
    /// </summary>
    public const ushort Version = 27;
}
