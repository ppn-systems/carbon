// Copyright (c) 2026 PPN Systems. All rights reserved.

using System.Collections.Generic;
using Carbon.Maps.Navigation;
using FluentAssertions;
using Xunit;

namespace Carbon.Maps.Tests;

public sealed class PathOpenHeapTests
{
    [Fact]
    public void TryPop_EqualTotalCost_TakesTheNodeNearerTheGoalFirst()
    {
        PathOpenHeap heap = new(8);
        heap.PushOrRaise(0, f: 10f, h: 6f);
        heap.PushOrRaise(1, f: 10f, h: 2f);
        heap.PushOrRaise(2, f: 9f, h: 9f);
        heap.PushOrRaise(3, f: 10f, h: 4f);

        Drain(heap).Should().Equal(2, 1, 3, 0);
    }

    // The order of nodes that are equal in every cost decides which of two equal paths a creature walks.
    [Fact]
    public void TryPop_EqualInEveryCost_KeepsTheOrderOfTheHeap()
    {
        PathOpenHeap heap = new(8);
        heap.PushOrRaise(0, f: 1f, h: 1f);
        heap.PushOrRaise(1, f: 1f, h: 1f);
        heap.PushOrRaise(2, f: 1f, h: 1f);

        Drain(heap).Should().Equal(0, 2, 1);
    }

    [Fact]
    public void PushOrRaise_OpenNodeWithALowerCost_MovesItForwardOnce()
    {
        PathOpenHeap heap = new(8);
        heap.PushOrRaise(0, f: 1f, h: 0f);
        heap.PushOrRaise(1, f: 5f, h: 0f);

        heap.PushOrRaise(1, f: 0.5f, h: 0f);

        Drain(heap).Should().Equal(1, 0);
    }

    [Fact]
    public void Clear_WithOpenNodes_ForgetsThem()
    {
        PathOpenHeap heap = new(8);
        heap.PushOrRaise(0, f: 1f, h: 0f);
        heap.PushOrRaise(1, f: 2f, h: 0f);

        heap.Clear();
        heap.PushOrRaise(1, f: 3f, h: 0f);

        Drain(heap).Should().Equal(1);
    }

    private static List<int> Drain(PathOpenHeap heap)
    {
        List<int> nodes = [];
        while (heap.TryPop(out int node))
        {
            nodes.Add(node);
        }

        return nodes;
    }
}
