// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Abstractions.Identity;
using Carbon.Desktop.Abstractions.Localization;
using Carbon.Desktop.Ui.Menu.Forms;

namespace Carbon.Desktop.Menu.Joining;

/// <summary>
/// The state of joining a server (ADR-075): the name joined with, what is in flight and what each thing the player does
/// leads to; <see cref="Answers"/> says the same for what the server and the disk answer. It holds no request itself, it
/// returns what is to be done next.
/// </summary>
internal sealed class JoinState
{
    private string? _fileWarning;
    private string? _refusal;

    public JoinState(GameServer server)
    {
        this.Server = server ?? throw new ArgumentNullException(nameof(server));
        this.Answers = new JoinAnswers(this);
    }

    /// <summary>Gets what each answer leads to.</summary>
    public JoinAnswers Answers { get; }

    public JoinDisplay Display { get; } = new();

    public GameServer Server { get; private set; }

    /// <summary>Gets the name joined with.</summary>
    public string Name { get; private set; } = HeroProfile.DefaultName;

    public JoinInFlight InFlight { get; private set; }

    public RememberedAccount? Remembered { get; private set; }

    /// <summary>Gets whether the server has signed this visit in.</summary>
    public bool SignedIn { get; private set; }

    /// <summary>Gets whether "Remember me" was ticked when the password was sent.</summary>
    public bool RememberChosen { get; private set; }

    public bool Busy => this.InFlight != JoinInFlight.Nothing;

    public bool CanGoBack => !this.Busy || this.Display.Waiting;

    /// <summary>Gets whether the sign-in in flight is one with a remembered token.</summary>
    public bool ByToken => this.InFlight is JoinInFlight.SavedToken or JoinInFlight.ContinueAs;

    /// <summary>Gets the remembered account, when it is another one than the name joined with.</summary>
    public RememberedAccount? OtherAccount => this.Remembered is { } account && !this.IsName(account.Username) ? account : null;

    private bool SigningIn => this.ByToken || this.InFlight is JoinInFlight.Password or JoinInFlight.Registration
        or JoinInFlight.Remember or JoinInFlight.WorldEntry;

    public JoinRequest Entered(
        GameServer server, string savedName, RememberedAccount? remembered, string? fileWarning, bool signOutRunning)
    {
        this.Server = server ?? throw new ArgumentNullException(nameof(server));
        this.Name = savedName;
        this.Remembered = remembered;
        _fileWarning = fileWarning;
        this.Display.ForgetWayBack();
        if (signOutRunning)
        {
            this.Display.ShowWaiting(ServerJoinMode.Connecting);
            this.InFlight = JoinInFlight.SignOut;
            return new JoinRequest.AwaitSignOut();
        }

        return this.Join();
    }

    public JoinRequest SignOutEnded() => this.Join();

    public JoinRequest Retry() => this.Join();

    /// <summary>Sends what the card holds, if the rules of its step take it.</summary>
    public JoinRequest Submit(in ServerJoinEntry entry)
    {
        ServerJoinMode step = this.Display.Step;
        if (this.Busy || step is not (ServerJoinMode.ChangeName or ServerJoinMode.Login or ServerJoinMode.Register))
        {
            return JoinRequest.None;
        }

        ServerJoinForm form = this.Display.Form;
        form.MarkSubmitAttempted();
        if (form.Validate(in entry) is { } errorKey)
        {
            this.Display.Say(GameText.Get(errorKey), isError: true);
            form.FocusRefused(in entry);
            return JoinRequest.None;
        }

        if (step == ServerJoinMode.ChangeName)
        {
            string name = entry.Name.Trim();
            return IsDefaultName(name) ? this.AskForName() : new JoinRequest.SaveHeroName(name);
        }

        bool registers = step == ServerJoinMode.Register;
        this.RememberChosen = entry.RememberMe;
        this.InFlight = registers ? JoinInFlight.Registration : JoinInFlight.Password;
        this.Display.Say(GameText.Get(registers ? "login.status.registering" : "login.status.signing_in"), isError: false);
        return new JoinRequest.PasswordSignIn(this.Server, this.Name, entry.Password, registers);
    }

    public JoinRequest NameSaved(string name)
    {
        this.Name = name;
        this.Display.ForgetWayBack();
        return this.Join();
    }

    public JoinRequest ChangeName()
    {
        this.Display.ShowChangeName(this.Name, canReturn: true, string.Empty, isError: false);
        return JoinRequest.None;
    }

    public JoinRequest ContinueAs()
    {
        if (this.OtherAccount is not { } account)
        {
            return JoinRequest.None;
        }

        this.Name = account.Username;
        this.InFlight = JoinInFlight.ContinueAs;
        this.SayContinuing(account);
        return new JoinRequest.TokenSignIn(account.ServerHost, account.ServerPort, account.Token);
    }

    public JoinRequest Forget()
    {
        if (this.OtherAccount is not { } account)
        {
            return JoinRequest.None;
        }

        this.Display.Form.Focus = ServerJoinFocus.Password;
        return new JoinRequest.Forget(account);
    }

    public JoinRequest Back() => this.Display.TryReturn()
        ? JoinRequest.None
        : new JoinRequest.ServerList(this.SigningIn || this.SignedIn, this.SigningIn);

    /// <summary>Asks the server what the name is to it.</summary>
    public JoinRequest Probe()
    {
        this.Display.ShowWaiting(ServerJoinMode.Connecting);
        this.InFlight = JoinInFlight.Probe;
        this.Display.Say(string.Empty, isError: false);
        return new JoinRequest.Probe(this.Server, this.Name);
    }

    /// <summary>Nothing is in flight any more.</summary>
    public void Answered() => this.InFlight = JoinInFlight.Nothing;

    /// <summary>
    /// Takes what the next sign-in card says: why the last sign-in was refused, which is said once, or else which file
    /// could not be written.
    /// </summary>
    public string? TakeNotice()
    {
        string? notice = _refusal ?? _fileWarning;
        _refusal = null;
        return notice;
    }

    /// <summary>Asks the server again after "Continue as" was refused; its card will say <paramref name="refusal"/>.</summary>
    public JoinRequest ProbeAfterRefusal(string refusal)
    {
        _refusal = refusal;
        return this.Probe();
    }

    /// <summary>Offers no remembered account any more.</summary>
    public void DropRemembered() => this.Remembered = null;

    /// <summary>Drops a remembered account whose token was rejected; <paramref name="fileWarning"/> says why it stays on disk.</summary>
    public void DropRejected(string? fileWarning)
    {
        _fileWarning = fileWarning;
        this.Remembered = null;
    }

    /// <summary>The server has taken the sign-in.</summary>
    public void MarkSignedIn()
    {
        this.SignedIn = true;
        this.Display.ClearSecrets();
    }

    /// <summary>Has the sign-in that has just succeeded kept.</summary>
    public JoinRequest KeepSignIn()
    {
        this.InFlight = JoinInFlight.Remember;
        return new JoinRequest.Remember(this.Server, this.Name);
    }

    public JoinRequest EnterWorld()
    {
        this.Display.ShowWaiting(ServerJoinMode.EnteringWorld);
        this.InFlight = JoinInFlight.WorldEntry;
        this.Display.Say(string.Empty, isError: false);
        return new JoinRequest.EnterWorld(this.Name);
    }

    // Everybody starts with the same name: registering it, or being asked for its owner's password, helps nobody.
    private static bool IsDefaultName(string name) => string.Equals(name, HeroProfile.DefaultName, StringComparison.OrdinalIgnoreCase);

    private bool IsName(string name) => string.Equals(name, this.Name, StringComparison.OrdinalIgnoreCase);

    private JoinRequest Join()
    {
        if (this.Remembered is { } account && this.IsName(account.Username))
        {
            this.Display.ShowWaiting(ServerJoinMode.Connecting);
            this.InFlight = JoinInFlight.SavedToken;
            this.SayContinuing(account);
            return new JoinRequest.TokenSignIn(this.Server.Host, this.Server.Port, account.Token);
        }

        return IsDefaultName(this.Name) ? this.AskForName() : this.Probe();
    }

    private JoinRequest AskForName()
    {
        this.InFlight = JoinInFlight.Nothing;
        this.Display.ShowChangeName(string.Empty, canReturn: false, GameText.Get("server_join.choose_name"), isError: true);
        return JoinRequest.None;
    }

    private void SayContinuing(RememberedAccount account) =>
        this.Display.Say(GameText.Format("login.status.continuing", new TextArg("name", account.Username)), isError: false);
}
