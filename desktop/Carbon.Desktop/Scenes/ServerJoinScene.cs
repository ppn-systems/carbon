// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using Carbon.Desktop.Abstractions.Configuration.Servers;
using Carbon.Desktop.Menu;
using Carbon.Desktop.Menu.Joining;
using Carbon.Desktop.Scenes.Joining;
using Carbon.Desktop.Ui.Menu.Forms;
using Carbon.Desktop.Ui.Menu.Widgets;
using Carbon.Desktop.Ui.Skin;
using Carbon.Graphics.Batching.Common;
using Carbon.Graphics.Batching.Geometry;
using Carbon.Graphics.Batching.Sprites;
using Carbon.Graphics.Fonts.Rendering;
using Carbon.Graphics.Scenes.Director;
using Carbon.Graphics.Windowing.Input;
using Silk.NET.Input;

namespace Carbon.Desktop.Scenes;

/// <summary>
/// Direct multiplayer join &amp; in-world profile authentication gate (ADR-075):
/// probes the selected server with the name of the player's hero over encrypted TCP,
/// enters automatically on a matching Remember-Me token, or shows a compact floating Register / Login /
/// Change Name dialog directly over the title scene. It wires input to <see cref="JoinState"/> and
/// <see cref="JoinRunner"/>, and draws the card of the step.
/// </summary>
internal sealed class ServerJoinScene : MenuScene
{
    private static readonly ColorRgba s_backdropScrim = new(6, 10, 18, 96);

    private readonly JoinState _state;
    private readonly JoinRunner _runner;
    private readonly JoinCardFrame _frame = new();
    private readonly WaitingJoinCard _waiting;
    private readonly FailedJoinCard _failed;
    private readonly ChangeNameJoinCard _changeName;
    private readonly SignInJoinCard _signIn;
    private ServerJoinMode? _openStep;

    public ServerJoinScene(MenuFlow flow)
        : base(nameof(ServerJoinScene), flow, "server_join")
    {
        _state = new JoinState(flow.Target.SelectedServer);
        _runner = new JoinRunner(flow, _state);
        _waiting = new WaitingJoinCard(_state, _frame);
        _failed = new FailedJoinCard(_state, _frame);
        _changeName = new ChangeNameJoinCard(_state, _frame);
        _signIn = new SignInJoinCard(_state, _frame);
    }

    internal ServerJoinMode Mode => _state.Display.Step;

    internal ServerJoinFocus Focus => _state.Display.Form.Focus;

    internal MenuTextField NameField => _changeName.NameField;

    internal MenuTextField PasswordField => _signIn.PasswordField;

    internal MenuTextField ConfirmField => _signIn.ConfirmField;

    internal RectangleF PrimaryButtonBounds => _frame.PrimaryButton.Bounds;

    internal RectangleF BackButtonBounds => _frame.BackButton.Bounds;

    internal System.Threading.Tasks.Task PendingTask => _runner.PendingTask;

    /// <inheritdoc/>
    protected override bool ShowGlobalTitle => false;

    /// <inheritdoc/>
    protected override bool ShowCardWindow => true;

    /// <inheritdoc/>
    protected override bool UseFullWidthBandLayout => false;

    /// <inheritdoc/>
    protected override ColorRgba BackdropScrim => s_backdropScrim;

    /// <inheritdoc/>
    protected override string? FooterHint => null;

    /// <inheritdoc/>
    protected override string? Header => this.Card.Title;

    private JoinCard Card => this.Mode switch
    {
        ServerJoinMode.Login or ServerJoinMode.Register => _signIn,
        ServerJoinMode.ChangeName => _changeName,
        ServerJoinMode.Error => _failed,
        ServerJoinMode.Connecting or ServerJoinMode.EnteringWorld or _ => _waiting,
    };

    /// <inheritdoc/>
    public override void Enter(SceneContext context)
    {
        ArgumentNullException.ThrowIfNull(context);
        string? fileWarning = this.Flow.Notice.Take();
        base.Enter(context);
        this.AttachSounds(
            _signIn.RememberedRow.ContinueButton,
            _signIn.RememberedRow.ForgetButton,
            _signIn.Identity.ChangeNameButton,
            _frame.PrimaryButton,
            _frame.BackButton);

        GameServer server = this.Flow.Target.SelectedServer;
        _openStep = null;
        _ = this.Run(_state.Entered(
            server,
            this.Flow.Files.Heroes.Profile.Name,
            this.Flow.Accounts.LoadForServer(server.Host, server.Port),
            fileWarning,
            signOutRunning: !this.Flow.Leaving.IsCompleted));
    }

    /// <inheritdoc/>
    public override void Leave(SceneContext context)
    {
        _runner.Cancel();
        base.Leave(context);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _runner.Dispose();
        }

        base.Dispose(disposing);
    }

    /// <inheritdoc/>
    protected override RectangleF Layout(int width, int height) => _frame.Layout(width, height, this.StatusMessage.Length > 0, this.Card);

    /// <inheritdoc/>
    protected override void DrawSkins(SpriteBatch spriteBatch, NineSliceUiSkin skin)
    {
        _frame.DrawSkins(spriteBatch, skin);
        this.Card.DrawSkins(spriteBatch, skin);
    }

    /// <inheritdoc/>
    protected override void DrawGeometry(GeometryBatch geometry, BitmapFont font)
    {
        _frame.DrawGeometry(geometry);
        this.Card.DrawGeometry(geometry, font, this.Elapsed);
    }

    /// <inheritdoc/>
    protected override void DrawTexts(SpriteBatch spriteBatch, BitmapFont font)
    {
        _frame.DrawTexts(spriteBatch, font, _state.Server);
        this.Card.DrawTexts(spriteBatch, font);
    }

    /// <inheritdoc/>
    protected override void UpdateMenu(SceneContext context, float dt)
    {
        JoinExit arrived = _runner.Poll();
        this.Sync();
        if (arrived == JoinExit.World)
        {
            this.EnteringWorld = true;
            ChangeTo(context, () => new WorldGameplayScene(this.Flow));
            return;
        }

        KeyboardSnapshot kb = context.Input.Keyboard;
        MouseSnapshot mouse = context.Input.Mouse;
        bool canGoBack = _state.CanGoBack;
        if (kb.IsKeyPressed(Key.Escape) && canGoBack)
        {
            this.GoBack(context);
            return;
        }

        ServerJoinForm form = _state.Display.Form;
        if (kb.IsKeyPressed(Key.Tab) && canGoBack)
        {
            bool reverse = kb.IsKeyDown(Key.ShiftLeft) || kb.IsKeyDown(Key.ShiftRight);
            form.Focus = JoinTabRing.Next(this.Mode, _state.OtherAccount is not null, form.Focus, reverse);
        }

        JoinCardInput input = new(
            this.PointerPosition(in mouse),
            mouse.IsButtonDown(MouseButton.Left),
            mouse.IsButtonPressed(MouseButton.Left),
            dt,
            Enter: kb.IsKeyPressed(Key.Enter) || kb.IsKeyPressed(Key.KeypadEnter),
            Space: kb.IsKeyPressed(Key.Space),
            this.CapsLock.IsOn);
        JoinCard card = this.Card;
        card.SyncFocus();

        MenuButton back = _frame.BackButton;
        back.IsEnabled = canGoBack;
        if (back.Update(input.Pointer, input.LeftDown, input.LeftPressed, dt) ||
            (input.Activate && back.IsEnabled && form.Focus == ServerJoinFocus.Back))
        {
            this.GoBack(context);
            return;
        }

        this.Answer(card, card.Update(in input));
    }

    /// <inheritdoc/>
    protected override void OnCharacter(char ch)
    {
        if (!_state.Busy)
        {
            this.Card.Type(ch);
        }
    }

    /// <inheritdoc/>
    protected override void OnBackspace()
    {
        if (!_state.Busy)
        {
            this.Card.Backspace();
        }
    }

    private void Answer(JoinCard card, JoinCardAction action)
    {
        if (action == JoinCardAction.None)
        {
            return;
        }

        ServerJoinEntry entry = card.Entry;
        _ = this.Run(action switch
        {
            JoinCardAction.Submit => _state.Submit(in entry),
            JoinCardAction.Retry => _state.Retry(),
            JoinCardAction.ChangeName => _state.ChangeName(),
            JoinCardAction.ContinueAs => _state.ContinueAs(),
            JoinCardAction.Forget => _state.Forget(),
            JoinCardAction.None or _ => JoinRequest.None,
        });

        // A send that left the card in place shows at once what is wrong with its fields.
        if (action == JoinCardAction.Submit && _state.Display.Form.SubmitAttempted)
        {
            card.Refresh(this.CapsLock.IsOn);
            card.SyncFocus();
        }
    }

    private void GoBack(SceneContext context)
    {
        if (this.Run(_state.Back()) == JoinExit.ServerList)
        {
            ChangeTo(context, () => new ServerSelectScene(this.Flow));
        }
    }

    private JoinExit Run(JoinRequest request)
    {
        JoinExit exit = _runner.Run(request);
        this.Sync();
        return exit;
    }

    // Brings the screen up to what the state shows: its fields, status line, button words and focus.
    private void Sync()
    {
        JoinDisplay display = _state.Display;
        JoinFieldsChange change = display.TakeFieldsChange();
        if (change.ClearSecrets)
        {
            _signIn.ClearSecrets();
        }

        if (change.Name is { } name)
        {
            _changeName.NameField.Text = name;
        }

        this.SetStatus(display.Status, display.StatusIsError);
        JoinCard card = this.Card;
        if (_openStep != display.Step)
        {
            _openStep = display.Step;
            card.Open();
        }

        card.SyncFocus();
    }
}
