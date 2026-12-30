// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.AI.Steering;

/// <summary>
/// Stack-local per-tick A* pathfinding CPU budget and search telemetry.
/// </summary>
internal struct AiPathBudget
{
    public int MaxSearchesPerTick;
    public int MaxNodesPerSearch;
    public int SearchesUsed;
    public int SearchesDeferred;

    public AiPathBudget(int maxSearchesPerTick, int maxNodesPerSearch)
    {
        this.MaxSearchesPerTick = maxSearchesPerTick;
        this.MaxNodesPerSearch = maxNodesPerSearch;
        this.SearchesUsed = 0;
        this.SearchesDeferred = 0;
    }
}
