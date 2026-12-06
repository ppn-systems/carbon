// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using Carbon.Application.World;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

public sealed class PostLockBufferTests
{
    [Fact]
    public void CopyFrom_WhenListFitsTheStack_CopiesIntoTheStackBuffer()
    {
        Span<int> stack = stackalloc int[4];
        PostLockBuffer<int> buffer = new(stack);
        try
        {
            buffer.CopyFrom([1, 2, 3]);

            buffer.Count.Should().Be(3);
            buffer.Items.ToArray().Should().Equal([1, 2, 3]);
            stack[2].Should().Be(3, "a copy that fits stays on the caller's stack");
        }
        finally
        {
            buffer.Dispose();
        }
    }

    [Fact]
    public void CopyFrom_WhenListOutgrowsTheStack_RentsAndKeepsEveryItem()
    {
        List<int> source = [];
        for (int i = 0; i < 40; i++)
        {
            source.Add(i);
        }

        PostLockBuffer<int> buffer = new(stackalloc int[4]);
        try
        {
            buffer.CopyFrom(source);

            buffer.Count.Should().Be(40);
            buffer.Items.ToArray().Should().Equal(source);
        }
        finally
        {
            buffer.Dispose();
        }

        buffer.Count.Should().Be(0, "a disposed buffer is empty");
    }

    [Fact]
    public void CopyFrom_EmptyList_LeavesNothing()
    {
        PostLockBuffer<int> buffer = new(stackalloc int[4]);
        buffer.CopyFrom([7]);
        buffer.CopyFrom([]);

        buffer.Count.Should().Be(0);
        buffer.Items.IsEmpty.Should().BeTrue();
        buffer.Dispose();
    }
}
