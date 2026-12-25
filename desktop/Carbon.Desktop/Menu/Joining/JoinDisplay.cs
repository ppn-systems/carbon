// Copyright (c) 2026 PPN Systems. All rights reserved.

using Carbon.Desktop.Ui.Menu.Forms;

namespace Carbon.Desktop.Menu.Joining;

/// <summary>What the join card shows: its step and focus, the status line, and the way back from "Change Name".</summary>
internal sealed class JoinDisplay
{
    private ServerJoinMode _stepBeforeChangeName = ServerJoinMode.Login;
    private bool _canReturnFromChangeName;
    private JoinFieldsChange _fields;

    public ServerJoinForm Form { get; } = new();

    public ServerJoinMode Step => this.Form.Mode;

    public string Status { get; private set; } = string.Empty;

    public bool StatusIsError { get; private set; }

    /// <summary>Gets whether nothing is to be done on the card but wait.</summary>
    public bool Waiting => this.Step is ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld;

    /// <summary>Gets what the fields have to be made to hold since the last call.</summary>
    public JoinFieldsChange TakeFieldsChange()
    {
        JoinFieldsChange change = _fields;
        _fields = default;
        return change;
    }

    public void Say(string message, bool isError)
    {
        this.Status = message;
        this.StatusIsError = isError;
    }

    public void ShowWaiting(ServerJoinMode step) => this.Form.ResetForMode(step);

    public void ShowSignIn(bool registers, string? notice)
    {
        this.ClearSecrets();
        this.Form.ResetForMode(registers ? ServerJoinMode.Register : ServerJoinMode.Login);
        this.Say(notice ?? string.Empty, isError: notice is not null);
    }

    public void ShowError(string message)
    {
        this.Form.ResetForMode(ServerJoinMode.Error);
        this.Say(message, isError: true);
    }

    /// <summary>Says a failure; a card that only waits gives way to the one with Retry and Back.</summary>
    public void ShowFailure(string message)
    {
        if (this.Waiting)
        {
            this.Form.ResetForMode(ServerJoinMode.Error);
        }

        this.Say(message, isError: true);
    }

    /// <summary>Shows "Change Name" with <paramref name="name"/> in its field.</summary>
    public void ShowChangeName(string name, bool canReturn, string message, bool isError)
    {
        _canReturnFromChangeName = canReturn;
        if (canReturn)
        {
            _stepBeforeChangeName = this.Step;
        }

        this.Form.ResetForMode(ServerJoinMode.ChangeName);
        _fields = _fields with { Name = name };
        this.Say(message, isError);
    }

    /// <summary>Takes away the way back from "Change Name".</summary>
    public void ForgetWayBack() => _canReturnFromChangeName = false;

    /// <summary>Goes back from "Change Name" to the card it was opened on, if it was opened on one.</summary>
    public bool TryReturn()
    {
        if (this.Step != ServerJoinMode.ChangeName || !_canReturnFromChangeName)
        {
            return false;
        }

        this.Form.ResetForMode(_stepBeforeChangeName);
        this.Say(string.Empty, isError: false);
        return true;
    }

    public void ClearSecrets() => _fields = _fields with { ClearSecrets = true };
}
