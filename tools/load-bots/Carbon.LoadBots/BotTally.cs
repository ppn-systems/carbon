// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Threading;

namespace Carbon.LoadBots;

/// <summary>What the bots did and saw. Written only by the driver's frame loop and its connect tasks, under the lock.</summary>
internal sealed class BotTally
{
    private readonly Lock _gate = new();
    private readonly Dictionary<string, int> _refusals = new(StringComparer.Ordinal);
    private readonly HashSet<int> _entered = [];

    public int Registered { get; private set; }

    public int Entries { get; private set; }

    public int Reconnects { get; private set; }

    public int UnexpectedDisconnects { get; private set; }

    /// <summary>Connections that were still open when the tool closed them.</summary>
    public int ClosedByTool { get; private set; }

    public int FailedSignIns { get; private set; }

    /// <summary>
    /// Failed sign-ins whose connection had ended before the tool could close it, so it is not in
    /// <see cref="ClosedByTool"/>.
    /// </summary>
    public int FailedOnClosedConnections { get; private set; }

    public int Attacks { get; private set; }

    public int ChatsSent { get; private set; }

    /// <summary>Chat lines a bot received from another bot.</summary>
    public int ChatsHeard { get; private set; }

    private readonly HashSet<int> _sawWalking = [];

    /// <summary>Bots the server has told that another player is moving.</summary>
    public int BotsThatSawWalking
    {
        get
        {
            lock (_gate)
            {
                return _sawWalking.Count;
            }
        }
    }

    public int BotsEntered
    {
        get
        {
            lock (_gate)
            {
                return _entered.Count;
            }
        }
    }

    public IReadOnlyDictionary<string, int> Refusals => _refusals;

    public void Register() => this.Add(static t => t.Registered++);

    public void Enter(int bot, bool again) => this.Add(t =>
    {
        t.Entries++;
        t.Reconnects += again ? 1 : 0;
        _ = t._entered.Add(bot);
    });

    public void Disconnect() => this.Add(static t => t.UnexpectedDisconnects++);

    public void FailSignIn(string reason)
    {
        this.Add(static t => t.FailedSignIns++);
        this.Refuse(reason);
    }

    public void Close() => this.Add(static t => t.ClosedByTool++);

    public void FailOnClosedConnection() => this.Add(static t => t.FailedOnClosedConnections++);

    public void Attack() => this.Add(static t => t.Attacks++);

    public void Chat() => this.Add(static t => t.ChatsSent++);

    public void Hear() => this.Add(static t => t.ChatsHeard++);

    public void SeeWalking(int bot) => this.Add(t => _ = t._sawWalking.Add(bot));

    /// <summary>Counts one refusal or warning the client would show, by its text.</summary>
    public void Refuse(string text) => this.Add(t => t._refusals[text] = t._refusals.GetValueOrDefault(text) + 1);

    private void Add(Action<BotTally> change)
    {
        lock (_gate)
        {
            change(this);
        }
    }
}
