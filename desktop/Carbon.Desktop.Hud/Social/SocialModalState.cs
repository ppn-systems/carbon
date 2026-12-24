// Copyright (c) 2026 PPN Systems. All rights reserved.

using System;
using System.Collections.Generic;
using System.Numerics;
using Carbon.Contracts.Social;
using Carbon.Desktop.Hud.Social.Tabs;

namespace Carbon.Desktop.Hud.Social;

/// <summary>
/// UI state for the Social hub modal (ADR-060, ADR-066): active tab, scroll offsets, search/sort filters,
/// selected rows, text inputs, confirmation dialog, and legacy menu state. Needs no GL context.
/// </summary>
public sealed class SocialModalState
{
    /// <summary>Seconds a two-step confirm waits when armed programmatically.</summary>
    public const float ConfirmSeconds = 3f;

    private readonly List<SocialMenuAction> _menuItems = new(8);
    private readonly SocialTextInput[] _allInputs;
    private float _directorySearchDelay;

    /// <summary>Initializes a new instance of the <see cref="SocialModalState"/> class.</summary>
    public SocialModalState()
    {
        this.FriendSearchInput = new SocialTextInput(ChatLimits.MaxNameLength);
        this.AddFriendInput = new SocialTextInput(ChatLimits.MaxNameLength);
        this.MemberSearchInput = new SocialTextInput(ChatLimits.MaxNameLength);
        this.InviteMemberInput = new SocialTextInput(ChatLimits.MaxNameLength);
        this.NoticeInput = new SocialTextInput(SocialLimits.MaxGuildNoticeLength);
        this.DirectorySearchInput = new SocialTextInput(SocialLimits.MaxGuildSearchLength);
        this.CreateNameInput = new SocialTextInput(SocialLimits.MaxGuildNameLength);
        this.CreateTagInput = new SocialTextInput(SocialLimits.MaxGuildTagLength, asciiUpperOnly: true);
        _allInputs =
        [
            this.FriendSearchInput,
            this.AddFriendInput,
            this.MemberSearchInput,
            this.InviteMemberInput,
            this.NoticeInput,
            this.DirectorySearchInput,
            this.CreateNameInput,
            this.CreateTagInput,
        ];
    }

    /// <summary>Gets whether the panel is open.</summary>
    public bool IsOpen { get; private set; }

    /// <summary>Gets the active primary tab.</summary>
    public SocialTab ActiveTab { get; private set; }

    /// <summary>Gets or sets the active sub-mode when not in a guild.</summary>
    public SocialGuildBrowserMode GuildBrowserMode { get; set; }

    /// <summary>Gets or sets how many rows the current primary list is scrolled down.</summary>
    public int ScrollRows { get; set; }

    /// <summary>Gets or sets how many rows the Invites tab's second column (Guild Applications) is scrolled down.</summary>
    public int SecondaryScrollRows { get; set; }

    /// <summary>Gets or sets the row under the mouse (-1 when none).</summary>
    public int HoverRow { get; set; } = -1;

    /// <summary>Gets or sets whether Friends list filters to online players only.</summary>
    public bool FriendsOnlineOnly { get; set; }

    /// <summary>Gets or sets whether Guild members list filters to online members only.</summary>
    public bool GuildOnlineOnly { get; set; }

    /// <summary>Gets or sets the active directory/leaderboard sort order.</summary>
    public GuildDirectorySort DirectorySort { get; set; }

    /// <summary>Gets or sets the current zero-based directory page.</summary>
    public ushort DirectoryPage { get; set; }

    /// <summary>Gets or sets whether a directory refresh packet should be sent.</summary>
    public bool DirectoryRefreshPending { get; set; }

    /// <summary>Gets or sets the currently selected friend character name.</summary>
    public string SelectedFriendName { get; set; } = string.Empty;

    /// <summary>Gets or sets the currently selected guild member character name.</summary>
    public string SelectedMemberName { get; set; } = string.Empty;

    /// <summary>Gets or sets the name the window asked to invite to the party; the scene sends it and clears it.</summary>
    public string PendingPartyInvite { get; set; } = string.Empty;

    /// <summary>Gets or sets the currently selected directory guild tag.</summary>
    public string SelectedDirectoryTag { get; set; } = string.Empty;

    /// <summary>Gets or sets whether the officer/leader notice editor is active.</summary>
    public bool IsEditingNotice { get; set; }

    /// <summary>Gets the active confirmation modal kind.</summary>
    public SocialConfirmKind ConfirmKind { get; private set; }

    /// <summary>Gets the target name for the active confirmation dialog.</summary>
    public string ConfirmTarget { get; private set; } = string.Empty;

    /// <summary>Gets whether a confirmation dialog is open.</summary>
    public bool HasConfirmDialog => this.ConfirmKind != SocialConfirmKind.None;

    /// <summary>Gets the friend search input box.</summary>
    public SocialTextInput FriendSearchInput { get; }

    /// <summary>Gets the inline add-friend input box.</summary>
    public SocialTextInput AddFriendInput { get; }

    /// <summary>Gets the guild member search input box.</summary>
    public SocialTextInput MemberSearchInput { get; }

    /// <summary>Gets the inline guild invite input box.</summary>
    public SocialTextInput InviteMemberInput { get; }

    /// <summary>Gets the guild notice editor input box.</summary>
    public SocialTextInput NoticeInput { get; }

    /// <summary>Gets the guild directory search input box.</summary>
    public SocialTextInput DirectorySearchInput { get; }

    /// <summary>Gets the create-guild name input box.</summary>
    public SocialTextInput CreateNameInput { get; }

    /// <summary>Gets the create-guild tag input box.</summary>
    public SocialTextInput CreateTagInput { get; }

    /// <summary>Gets the currently focused input box, if any.</summary>
    public SocialTextInput? FocusedInput
    {
        get
        {
            for (int i = 0; i < _allInputs.Length; i++)
            {
                if (_allInputs[i].IsFocused)
                {
                    return _allInputs[i];
                }
            }

            return null;
        }
    }

    /// <summary>Gets whether any text input inside the Social modal currently captures keyboard input.</summary>
    public bool IsCapturingText => this.IsOpen && this.FocusedInput is not null;

    /// <summary>Gets the name the context menu acts on (empty when closed).</summary>
    public string MenuName { get; private set; } = string.Empty;

    /// <summary>Gets the context menu's top-left corner.</summary>
    public Vector2 MenuAnchor { get; private set; }

    /// <summary>Gets whether the context menu is open.</summary>
    public bool IsMenuOpen => this.MenuName.Length > 0;

    /// <summary>Gets the seconds left in which a second click on an armed button confirms it.</summary>
    public float ConfirmLeft { get; private set; }

    /// <summary>Gets how many times the window has been opened.</summary>
    public int OpenCount { get; private set; }

    /// <summary>Opens or closes the panel.</summary>
    public void Toggle()
    {
        if (this.IsOpen)
        {
            this.Close();
        }
        else
        {
            this.Open(this.ActiveTab);
        }
    }

    /// <summary>Opens the modal on a tab.</summary>
    public void Open(SocialTab tab)
    {
        if (!this.IsOpen)
        {
            this.OpenCount++;
        }

        this.IsOpen = true;
        this.SelectTab(tab);
    }

    /// <summary>Closes the modal, clearing focus and dialogs.</summary>
    public void Close()
    {
        this.IsOpen = false;
        this.CloseMenu();
        this.CloseConfirm();
        this.BlurAllInputs();
        this.IsEditingNotice = false;
        this.ConfirmLeft = 0f;
        this.HoverRow = -1;
    }

    /// <summary>Switches to <paramref name="tab"/>.</summary>
    public void SelectTab(SocialTab tab)
    {
        this.ActiveTab = tab;
        this.ScrollRows = 0;
        this.SecondaryScrollRows = 0;
        this.ConfirmLeft = 0f;
        this.HoverRow = -1;
        this.CloseMenu();
        this.CloseConfirm();
        this.BlurAllInputs();
        this.IsEditingNotice = false;
        if (tab == SocialTab.Guild && this.GuildBrowserMode == SocialGuildBrowserMode.Directory)
        {
            this.DirectoryRefreshPending = true;
        }
    }

    /// <summary>Focuses one input while blurring all others.</summary>
    public void FocusInput(SocialTextInput? target)
    {
        for (int i = 0; i < _allInputs.Length; i++)
        {
            _allInputs[i].IsFocused = ReferenceEquals(_allInputs[i], target);
        }
    }

    /// <summary>Removes focus from all text inputs.</summary>
    public void BlurAllInputs()
    {
        for (int i = 0; i < _allInputs.Length; i++)
        {
            _allInputs[i].IsFocused = false;
        }
    }

    /// <summary>Opens a confirmation dialog.</summary>
    public void OpenConfirm(SocialConfirmKind kind, string target = "")
    {
        this.BlurAllInputs();
        this.ConfirmKind = kind;
        this.ConfirmTarget = target ?? string.Empty;
    }

    /// <summary>Closes the confirmation dialog.</summary>
    public void CloseConfirm()
    {
        this.ConfirmKind = SocialConfirmKind.None;
        this.ConfirmTarget = string.Empty;
    }

    /// <summary>Marks directory search dirty with a brief debounce.</summary>
    public void ScheduleDirectorySearchRefresh()
    {
        this.DirectoryPage = 0;
        _directorySearchDelay = 0.28f;
    }

    /// <summary>Appends a typed character to the focused input.</summary>
    public bool AppendChar(char ch)
    {
        SocialTextInput? focused = this.FocusedInput;
        if (focused is null || !focused.AppendChar(ch))
        {
            return false;
        }

        if (ReferenceEquals(focused, this.DirectorySearchInput))
        {
            this.ScheduleDirectorySearchRefresh();
        }

        return true;
    }

    /// <summary>Deletes one grapheme cluster from the focused input.</summary>
    public bool Backspace()
    {
        SocialTextInput? focused = this.FocusedInput;
        if (focused is null || !focused.Backspace())
        {
            return false;
        }

        if (ReferenceEquals(focused, this.DirectorySearchInput))
        {
            this.ScheduleDirectorySearchRefresh();
        }

        return true;
    }

    /// <summary>Cycles Tab between Create Guild name and tag inputs when active.</summary>
    public bool CycleCreateInputs()
    {
        if (this.ActiveTab != SocialTab.Guild || this.GuildBrowserMode != SocialGuildBrowserMode.Create)
        {
            return false;
        }

        if (this.CreateNameInput.IsFocused)
        {
            this.FocusInput(this.CreateTagInput);
            return true;
        }

        if (this.CreateTagInput.IsFocused)
        {
            this.FocusInput(this.CreateNameInput);
            return true;
        }

        return false;
    }

    /// <summary>Opens the legacy context menu (compatibility helper).</summary>
    public void OpenMenu(string name, Vector2 anchor, ReadOnlySpan<SocialMenuAction> items)
    {
        _menuItems.Clear();
        foreach (SocialMenuAction item in items)
        {
            _menuItems.Add(item);
        }

        this.MenuName = _menuItems.Count > 0 ? name ?? string.Empty : string.Empty;
        this.MenuAnchor = anchor;
    }

    /// <summary>Closes the context menu.</summary>
    public void CloseMenu()
    {
        this.MenuName = string.Empty;
        _menuItems.Clear();
    }

    /// <summary>Arms a confirmation timer or confirms if already armed.</summary>
    public bool ArmOrConfirm()
    {
        if (this.ConfirmLeft > 0f)
        {
            this.ConfirmLeft = 0f;
            return true;
        }

        this.ConfirmLeft = ConfirmSeconds;
        return false;
    }

    /// <summary>Advances focus caret blink, confirmation timers, and search debounce.</summary>
    public void Step(float dt)
    {
        float safeDt = Math.Max(0f, dt);
        this.ConfirmLeft = Math.Max(0f, this.ConfirmLeft - safeDt);
        this.FocusedInput?.Step(safeDt);

        if (_directorySearchDelay > 0f)
        {
            _directorySearchDelay -= safeDt;
            if (_directorySearchDelay <= 0f)
            {
                _directorySearchDelay = 0f;
                this.DirectoryRefreshPending = true;
            }
        }
    }
}
