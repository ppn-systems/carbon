// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Ui.Menu.Forms;

namespace Carbon.Desktop.Scenes.Joining;

/// <summary>The four cards of joining and which of them a step shows.</summary>
internal sealed class JoinCards
{
    private readonly JoinState _state;
    private ServerJoinMode? _openStep;

    public JoinCards(JoinState state)
    {
        _state = state ?? throw new ArgumentNullException(nameof(state));
        this.Waiting = new WaitingJoinCard(state, this.Frame);
        this.Failed = new FailedJoinCard(state, this.Frame);
        this.ChangeName = new ChangeNameJoinCard(state, this.Frame);
        this.SignIn = new SignInJoinCard(state, this.Frame);
    }

    public JoinCardFrame Frame { get; } = new();

    public WaitingJoinCard Waiting { get; }

    public FailedJoinCard Failed { get; }

    public ChangeNameJoinCard ChangeName { get; }

    public SignInJoinCard SignIn { get; }

    /// <summary>Gets the card of the step the state is at.</summary>
    public JoinCard Current => _state.Display.Step switch
    {
        ServerJoinMode.Login or ServerJoinMode.Register => this.SignIn,
        ServerJoinMode.ChangeName => this.ChangeName,
        ServerJoinMode.Error => this.Failed,
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld or _ => this.Waiting,
    };

    /// <summary>Tells the state what the player pressed on <paramref name="card"/>, and returns what is to be done next.</summary>
    public JoinRequest Ask(JoinCard card, JoinCardAction action)
    {
        ArgumentNullException.ThrowIfNull(card);
        ServerJoinEntry entry = card.Entry;
        return action switch
        {
            JoinCardAction.Submit => _state.Submit(in entry),
            JoinCardAction.Retry => _state.Retry(),
            JoinCardAction.ChangeName => _state.ChangeName(),
            JoinCardAction.ContinueAs => _state.ContinueAs(),
            JoinCardAction.Forget => _state.Forget(),
            JoinCardAction.None or _ => JoinRequest.None,
        };
    }

    /// <summary>Forgets which step was shown, so that the next one is opened again.</summary>
    public void Close() => _openStep = null;

    /// <summary>Brings the cards up to the state: what the fields hold, the words of a step just reached, and focus.</summary>
    public void Sync()
    {
        JoinDisplay display = _state.Display;
        JoinFieldsChange change = display.TakeFieldsChange();
        if (change.ClearSecrets)
        {
            this.SignIn.Secrets.Clear();
        }

        if (change.Name is { } name)
        {
            this.ChangeName.NameField.Text = name;
        }

        JoinCard card = this.Current;
        if (_openStep != display.Step)
        {
            _openStep = display.Step;
            card.Open();
        }

        card.SyncFocus();
    }
}
