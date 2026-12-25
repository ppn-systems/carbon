// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Contracts.Social;
using Carbon.Desktop.Abstractions.Social;
using Carbon.Desktop.Abstractions.World;
using Carbon.Desktop.Hud;
using Carbon.Desktop.Hud.Codex;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;

namespace Carbon.ScreenshotTool;

/// <summary>
/// Opens the windows a player reaches only at a place or through a character, with sample contents where the server would
/// send them: <c>vault</c>, <c>vault_log</c>, <c>wheel</c>, <c>codex_compendium</c>, <c>codex_bestiary</c>, <c>bounty</c>,
/// <c>tower</c>, <c>waystone</c>, <c>gems</c> and <c>skill_master</c>.
/// </summary>
internal static class CaptureWindowSamples
{
    private const int VaultSize = 54;

    /// <summary>Opens the window <paramref name="modal"/> names; <see langword="false"/> when it is none of these.</summary>
    public static bool TryOpen(HudOverlayRenderer hud, IWorldReadModel world, string modal)
    {
        HudUiState state = hud.State;
        switch (modal)
        {
            case "vault":
            case "vault_log":
            case "vault_donate":
                state.GuildVault = Vault(world.Items.Rules.ItemCatalog);
                state.GuildVaultView.ShowLog = modal == "vault_log";
                state.GuildVaultView.ConfirmDonate = modal == "vault_donate" ? 2 : -1;
                return true;
            case "wheel":
                state.OpenLuckyWheel(0UL);
                return true;
            case "codex_compendium":
            case "codex_bestiary":
                hud.Input.OpenCodexModal();
                state.Codex.ActiveTab = modal == "codex_bestiary" ? CodexModalTab.Bestiary : CodexModalTab.Compendium;
                return true;
            case "bounty":
                state.CloseAllModals();
                state.ShowBountyBoardModal = true;
                return true;
            case "tower":
                state.OpenTower(0UL);
                return true;
            case "waystone":
                state.OpenWaystone(0, 0);
                return true;
            case "gems":
                state.CloseAllModals();
                state.ShowForgeModal = true;
                hud.ForgeSocketMode = true;
                return true;
            case "skill_master":
                state.CloseAllModals();
                state.ShowSkillMasterModal = true;
                return true;
            default:
                return false;
        }
    }

    // A level 2 guild's vault with a few stacks and a few lines of its log.
    private static GuildVaultContents Vault(ItemCatalog catalog)
    {
        ItemSlot[] slots = new ItemSlot[VaultSize];
        slots[0] = new ItemSlot(catalog.ResolveId("iron_sword"), 1, Durability: 90f, UpgradeLevel: 4);
        slots[1] = new ItemSlot(catalog.ResolveId("iron_ingot"), 42);
        slots[2] = new ItemSlot(catalog.ResolveId("crystal_crown"), 1, Durability: 400f, UpgradeLevel: 10);
        slots[9] = new ItemSlot(catalog.ResolveId("bread"), 18);
        slots[10] = new ItemSlot(catalog.ResolveId("leather_tunic"), 1, Durability: 30f);
        return new GuildVaultContents(
            Level: 2,
            SlotCount: 36,
            Donated: 1840L,
            LevelGold: 1000L,
            NextLevelGold: 5000L,
            WithdrawalsLeft: 3,
            slots,
            [
                new GuildVaultLine("Lan", GuildVaultLogKind.Deposit, catalog.ResolveId("iron_ingot"), 42L, 1_780_000_000L),
                new GuildVaultLine("Minh", GuildVaultLogKind.Withdraw, catalog.ResolveId("bread"), 2L, 1_780_000_600L),
                new GuildVaultLine("Quỳnh", GuildVaultLogKind.Donate, 0U, 250L, 1_780_001_200L),
            ]);
    }
}
