// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Persistence;

namespace Carbon.Host.Composition;

/// <summary>Where accounts, their characters and their remembered sign-ins are kept.</summary>
internal sealed record AccountStores(IAccountStore Accounts, ICharacterStore Characters, IRememberTokenStore RememberTokens);
