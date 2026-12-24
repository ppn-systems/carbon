// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using Carbon.Infrastructure.Persistence;
using Carbon.Abstractions.Persistence;
using FluentAssertions;
using Nalix.Abstractions.Primitives;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>The pets column of the character record (ADR-104 D8, migration 0041) through the SQLite store.</summary>
public sealed class PetStoreTests
{
    [Theory]
    [OnEachProvider]
    public async Task Pets_AreSavedByInsertAndByUpdate_AndReadBackByFindAndList(DatabaseProvider provider)
    {
        using TestDatabase database = TestDatabase.Create(provider);
        using PersistenceStores stores = database.Open();
        await stores.Migrator.MigrateAsync();
        IAccountStore accounts = database.Accounts;
        ICharacterStore characters = database.Characters;
        Guid accountId = Guid.NewGuid();
        DateTimeOffset at = DateTimeOffset.UnixEpoch;
        _ = await accounts.TryCreateAsync(new AccountRecord(accountId, "tamer", "TAMER", Bytes32.Zero, [1], at, false));
        CharacterRecord hero = new(Guid.NewGuid(), accountId, "Tamer", 1, default, 0f, 0f, 100f, 100f, 0, [], at, Pets: [1, 0, 0, 0]);

        (await characters.TryCreateAsync(hero)).Should().BeTrue();
        (await characters.FindByIdAsync(hero.Id))!.Pets.Should().Equal(1, 0, 0, 0);

        await characters.SaveBatchAsync([hero with { Pets = [1, 2, 3, 4] }]);
        IReadOnlyList<CharacterRecord> listed = await characters.ListByAccountAsync(accountId);
        listed.Should().ContainSingle().Which.Pets.Should().Equal(1, 2, 3, 4);

        await characters.SaveBatchAsync([hero with { Pets = null }]);
        (await characters.FindByIdAsync(hero.Id))!.Pets.Should().BeNull();
    }
}
