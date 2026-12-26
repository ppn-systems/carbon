// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Abstractions.Social;

namespace Carbon.Testing.Persistence;

/// <summary>One double that stands for the three social stores, so a test sees the writes of all of them in order.</summary>
public interface ISocialStoreDouble : IFriendStore, IGuildStore, IGuildApplicationStore;

/// <summary>Hands a double to the code under test as the stores it asks for.</summary>
public static class SocialStoreDoubles
{
    /// <summary>The double as all three stores, or <see langword="null"/> for none.</summary>
    public static SocialStores? AsStores(this ISocialStoreDouble? store) => store is null ? null : new SocialStores(store, store, store);
}
