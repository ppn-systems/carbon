// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Application.Data.Stores.Identity;

namespace Carbon.Runtime.Composition.Accounts;

/// <summary>Where accounts, their characters and their remembered sign-ins are kept.</summary>
internal sealed record AccountStores(AccountStore Accounts, CharacterStore Characters, RememberTokenStore RememberTokens);
