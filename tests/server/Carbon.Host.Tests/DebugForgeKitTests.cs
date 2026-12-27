// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.IO;
using System.Threading.Tasks;
using Carbon.Abstractions.Identity;
using Carbon.Application.Identity;
using Carbon.Contracts.Common.Wire;
using Carbon.Infrastructure.Persistence.Schema;
using Carbon.Infrastructure.Persistence.Sql;
using Carbon.Infrastructure.Persistence.Sqlite;
using Carbon.Infrastructure.Security;
using Carbon.Items.Catalog;
using Carbon.Items.Containers;
using Carbon.Items.Serialization;
using FluentAssertions;
using Microsoft.Data.Sqlite;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The Debug-host forge review kit (<c>CARBON_DEBUG_FORGE_KIT</c>) used by the forge screenshot scenarios (ADR-024).</summary>
public sealed class DebugForgeKitTests
{
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public async Task CreateCharacterAsync_DebugForgeKit_GrantsAPlusEightSwordScrollsAndGoldOnlyWhenEnabled(bool enabled)
    {
        string dbPath = Path.Combine(Path.GetTempPath(), $"carbon-forgekit-test-{Guid.NewGuid():N}.db");
        try
        {
            using SqliteConnectionFactory factory = new($"Data Source={dbPath}");
            await new DatabaseSchema(factory).EnsureAsync().ConfigureAwait(true);
            using TestAccounts auth = new(new SqlAccountStore(new SqliteDatabase(factory)), new SqlCharacterStore(new SqliteDatabase(factory)), new Pbkdf2PasswordHasher(),
                debugKit: new DebugStarterKit { ForgeKit = enabled });
            AuthOutcome account = await auth.Registration.RegisterAsync("smith", "secret-pass", WireProtocol.Version, clientAddress: null).ConfigureAwait(true);

            CharacterCreateOutcome created = await auth.Characters.CreateCharacterAsync(account.AccountId, "smith", TestLooks.Human, 0f, 0f).ConfigureAwait(true);

            created.Succeeded.Should().BeTrue();
            InventoryContainer bag = new(PlayerInventoryLayout.TotalCapacity);
            InventoryBinaryCodec.TryDeserializeInto(created.Character!.InventoryBlob, bag).Should().BeTrue();
            ItemRules rules = ItemRules.LoadShippedDefaults();
            ItemSlot held = bag.GetSlot(created.Character.SelectedHotbarSlot);
            if (enabled)
            {
                held.ItemId.Should().Be(rules.ItemCatalog.ResolveId("iron_sword"));
                held.UpgradeLevel.Should().Be(8);
                bag.CountItem(rules.ItemCatalog.ResolveId("blessed_forge_scroll")).Should().BeGreaterThan(0);
                created.Character.Gold.Should().BeGreaterThan(0);
            }
            else
            {
                held.UpgradeLevel.Should().Be(0, "normal characters start without enhanced gear");
                bag.CountItem(rules.ItemCatalog.ResolveId("blessed_forge_scroll")).Should().Be(0);
                created.Character.Gold.Should().Be(0);
            }
        }
        finally
        {
            SqliteConnection.ClearAllPools();
            if (File.Exists(dbPath))
            {
                File.Delete(dbPath);
            }
        }
    }
}
