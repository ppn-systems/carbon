// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;

namespace WireAudit;

/// <summary>Carries marks along the edges of a graph.</summary>
internal static class Spread
{
    /// <summary>
    /// Carries each seed's mark to every node that <paramref name="next"/> leads to, with a work list until no
    /// node gains a mark.
    /// </summary>
    public static Dictionary<TNode, HashSet<TMark>> Run<TNode, TMark>(
        IEnumerable<(TNode Node, TMark Mark)> seeds,
        Func<TNode, IEnumerable<TNode>> next,
        IEqualityComparer<TNode> comparer)
        where TNode : notnull
    {
        Dictionary<TNode, HashSet<TMark>> marks = new(comparer);
        Queue<(TNode Node, TMark Mark)> work = new(seeds);
        while (work.TryDequeue(out (TNode Node, TMark Mark) item))
        {
            if (!marks.TryGetValue(item.Node, out HashSet<TMark>? set))
            {
                set = [];
                marks[item.Node] = set;
            }

            if (!set.Add(item.Mark))
            {
                continue;
            }

            foreach (TNode node in next(item.Node))
            {
                work.Enqueue((node, item.Mark));
            }
        }

        return marks;
    }
}
