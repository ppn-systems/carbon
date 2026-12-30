// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Application.World.Replication.Visibility;

/// <summary>Resolves the <see cref="SpawnIdentity"/> of a replicated entity.</summary>
internal delegate SpawnIdentity SpawnIdentityResolver(ulong networkId);
