// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Threading.Tasks;
using Carbon.Abstractions.World;
using Carbon.Application.World;
using Carbon.Application.World.Commands;
using Carbon.Application.World.Persistence.Handover;
using Carbon.Handlers.Identity;
using Carbon.Runtime.Security;
using FluentAssertions;
using Xunit;

namespace Carbon.Host.Tests;

/// <summary>
/// A queue of requests that wait for an answer is <see cref="AnsweredQueue{TRequest, TAnswer}"/> (prompt 364): each
/// hand-written one before it left the request that arrived after the close unanswered.
/// </summary>
public sealed class AnsweredQueueGuardTests
{
    private const string Remedy =
        "keep requests that wait for an answer in Carbon.Application.World.Commands.AnsweredQueue<TRequest, TAnswer>: " +
        "it answers what arrives after the close and takes the drain's budget when it starts";

    // The shared queue, and HeldCommitQueue, whose summary says why it stays apart. Types, so a namesake elsewhere is not exempt.
    private static readonly Type[] s_apart = [typeof(AnsweredQueue<,>), typeof(HeldCommitQueue<>)];

    private static readonly Type[] s_queues = [typeof(Queue<>), typeof(ConcurrentQueue<>), typeof(ConcurrentStack<>), typeof(ConcurrentBag<>)];

    [Fact]
    public void ServerQueues_OfPendingAnswers_AreTheOneSharedQueue()
    {
        Assembly[] server =
        [
            typeof(IWorldSessionGateway).Assembly,
            typeof(AuthoritativeWorld).Assembly,
            typeof(Pbkdf2PasswordHasher).Assembly,
            typeof(SignInHandlers).Assembly,
            typeof(Program).Assembly,
        ];

        string[] found = [.. server.SelectMany(static assembly => assembly.GetTypes()).SelectMany(QueuesOfAnswers)];

        found.Should().BeEmpty(Remedy);
    }

    [Fact]
    public void Guard_FindsAHandWrittenQueueOfAnswers()
    {
        QueuesOfAnswers(typeof(HandWritten)).Should().HaveCount(2, "a tuple and a type of its own both hide the completion");
        QueuesOfAnswers(typeof(WithoutAnswers)).Should().BeEmpty();
        QueuesOfAnswers(typeof(HeldCommitQueue)).Should().ContainSingle("only the server's own type of that name stays apart");
    }

    private static IEnumerable<string> QueuesOfAnswers(Type owner) =>
        s_apart.Contains(owner)
            ? []
            : Fields(owner)
                .Where(static field => field.FieldType.IsGenericType &&
                    s_queues.Contains(field.FieldType.GetGenericTypeDefinition()) &&
                    HoldsCompletion(field.FieldType.GetGenericArguments()[0], []))
                .Select(field => $"{owner.FullName}.{field.Name}");

    private static bool HoldsCompletion(Type type, HashSet<Type> seen)
    {
        if (type == typeof(TaskCompletionSource) ||
            (type.IsGenericType && type.GetGenericTypeDefinition() == typeof(TaskCompletionSource<>)))
        {
            return true;
        }

        if (!seen.Add(type))
        {
            return false;
        }

        if (type.IsGenericType && type.GetGenericArguments().Any(argument => HoldsCompletion(argument, seen)))
        {
            return true;
        }

        return type.Namespace?.StartsWith("Carbon.", StringComparison.Ordinal) == true &&
            Fields(type).Any(field => HoldsCompletion(field.FieldType, seen));
    }

    private static FieldInfo[] Fields(Type type) =>
        type.GetFields(BindingFlags.Instance | BindingFlags.Static | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly);

    private sealed class Waiting
    {
        public TaskCompletionSource<bool> Completion { get; } = new();
    }

#pragma warning disable CA1823, IDE0051, CS0169
    private sealed class HandWritten
    {
        private readonly Queue<(int Request, TaskCompletionSource Done)>? _tuples;
        private readonly ConcurrentQueue<Waiting>? _own;
    }

    private sealed class WithoutAnswers
    {
        private readonly ConcurrentQueue<int>? _moves;
    }

    private sealed class HeldCommitQueue
    {
        private readonly ConcurrentQueue<Waiting>? _completions;
    }
#pragma warning restore CA1823, IDE0051, CS0169
}
