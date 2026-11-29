// Copyright (c) 2026 PPN Systems. All rights reserved.


namespace Carbon.Maps.Building.Placement;

/// <summary>
/// Server-side policy deciding who may modify (deliver to, build, cancel, deconstruct) an owned structure or site.
/// </summary>
public interface IBuildPermissions
{
    /// <summary>Evaluates whether <paramref name="actorId"/> may modify something owned by <paramref name="ownerId"/>.</summary>
    /// <param name="actorId">Acting player id.</param>
    /// <param name="ownerId">Owner player id (0 = unowned).</param>
    /// <returns><c>true</c> when allowed.</returns>
    bool CanModify(ulong actorId, ulong ownerId);
}
