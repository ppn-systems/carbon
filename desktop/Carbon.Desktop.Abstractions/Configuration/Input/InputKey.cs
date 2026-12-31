// Copyright (c) 2026 PPN Systems. All rights reserved.

namespace Carbon.Desktop.Abstractions.Configuration.Input;

/// <summary>
/// The keyboard keys a binding can name. Names and values are those of the windowing library, which these assemblies do
/// not reference, so the client converts between the two by value.
/// </summary>
public enum InputKey
{
    /// <summary>No key.</summary>
    Unknown = -1,

    /// <summary>The space key.</summary>
    Space = 32,

    /// <summary>The apostrophe key.</summary>
    Apostrophe = 39,

    /// <summary>The comma key.</summary>
    Comma = 44,

    /// <summary>The minus key.</summary>
    Minus = 45,

    /// <summary>The period key.</summary>
    Period = 46,

    /// <summary>The slash key.</summary>
    Slash = 47,

    /// <summary>The number 0 key.</summary>
    Number0 = 48,

    /// <summary>The number 1 key.</summary>
    Number1 = 49,

    /// <summary>The number 2 key.</summary>
    Number2 = 50,

    /// <summary>The number 3 key.</summary>
    Number3 = 51,

    /// <summary>The number 4 key.</summary>
    Number4 = 52,

    /// <summary>The number 5 key.</summary>
    Number5 = 53,

    /// <summary>The number 6 key.</summary>
    Number6 = 54,

    /// <summary>The number 7 key.</summary>
    Number7 = 55,

    /// <summary>The number 8 key.</summary>
    Number8 = 56,

    /// <summary>The number 9 key.</summary>
    Number9 = 57,

    /// <summary>The semicolon key.</summary>
    Semicolon = 59,

    /// <summary>The equal key.</summary>
    Equal = 61,

    /// <summary>The a key.</summary>
    A = 65,

    /// <summary>The b key.</summary>
    B = 66,

    /// <summary>The c key.</summary>
    C = 67,

    /// <summary>The d key.</summary>
    D = 68,

    /// <summary>The e key.</summary>
    E = 69,

    /// <summary>The f key.</summary>
    F = 70,

    /// <summary>The g key.</summary>
    G = 71,

    /// <summary>The h key.</summary>
    H = 72,

    /// <summary>The i key.</summary>
    I = 73,

    /// <summary>The j key.</summary>
    J = 74,

    /// <summary>The k key.</summary>
    K = 75,

    /// <summary>The l key.</summary>
    L = 76,

    /// <summary>The m key.</summary>
    M = 77,

    /// <summary>The n key.</summary>
    N = 78,

    /// <summary>The o key.</summary>
    O = 79,

    /// <summary>The p key.</summary>
    P = 80,

    /// <summary>The q key.</summary>
    Q = 81,

    /// <summary>The r key.</summary>
    R = 82,

    /// <summary>The s key.</summary>
    S = 83,

    /// <summary>The t key.</summary>
    T = 84,

    /// <summary>The u key.</summary>
    U = 85,

    /// <summary>The v key.</summary>
    V = 86,

    /// <summary>The w key.</summary>
    W = 87,

    /// <summary>The x key.</summary>
    X = 88,

    /// <summary>The y key.</summary>
    Y = 89,

    /// <summary>The z key.</summary>
    Z = 90,

    /// <summary>The left bracket key.</summary>
    LeftBracket = 91,

    /// <summary>The back slash key.</summary>
    BackSlash = 92,

    /// <summary>The right bracket key.</summary>
    RightBracket = 93,

    /// <summary>The grave accent key.</summary>
    GraveAccent = 96,

    /// <summary>The world 1 key.</summary>
    World1 = 161,

    /// <summary>The world 2 key.</summary>
    World2 = 162,

    /// <summary>The escape key.</summary>
    Escape = 256,

    /// <summary>The enter key.</summary>
    Enter = 257,

    /// <summary>The tab key.</summary>
    Tab = 258,

    /// <summary>The backspace key.</summary>
    Backspace = 259,

    /// <summary>The insert key.</summary>
    Insert = 260,

    /// <summary>The delete key.</summary>
    Delete = 261,

    /// <summary>The right key.</summary>
    Right = 262,

    /// <summary>The left key.</summary>
    Left = 263,

    /// <summary>The down key.</summary>
    Down = 264,

    /// <summary>The up key.</summary>
    Up = 265,

    /// <summary>The page up key.</summary>
    PageUp = 266,

    /// <summary>The page down key.</summary>
    PageDown = 267,

    /// <summary>The home key.</summary>
    Home = 268,

    /// <summary>The end key.</summary>
    End = 269,

    /// <summary>The caps lock key.</summary>
    CapsLock = 280,

    /// <summary>The scroll lock key.</summary>
    ScrollLock = 281,

    /// <summary>The num lock key.</summary>
    NumLock = 282,

    /// <summary>The print screen key.</summary>
    PrintScreen = 283,

    /// <summary>The pause key.</summary>
    Pause = 284,

    /// <summary>The f1 key.</summary>
    F1 = 290,

    /// <summary>The f2 key.</summary>
    F2 = 291,

    /// <summary>The f3 key.</summary>
    F3 = 292,

    /// <summary>The f4 key.</summary>
    F4 = 293,

    /// <summary>The f5 key.</summary>
    F5 = 294,

    /// <summary>The f6 key.</summary>
    F6 = 295,

    /// <summary>The f7 key.</summary>
    F7 = 296,

    /// <summary>The f8 key.</summary>
    F8 = 297,

    /// <summary>The f9 key.</summary>
    F9 = 298,

    /// <summary>The f10 key.</summary>
    F10 = 299,

    /// <summary>The f11 key.</summary>
    F11 = 300,

    /// <summary>The f12 key.</summary>
    F12 = 301,

    /// <summary>The f13 key.</summary>
    F13 = 302,

    /// <summary>The f14 key.</summary>
    F14 = 303,

    /// <summary>The f15 key.</summary>
    F15 = 304,

    /// <summary>The f16 key.</summary>
    F16 = 305,

    /// <summary>The f17 key.</summary>
    F17 = 306,

    /// <summary>The f18 key.</summary>
    F18 = 307,

    /// <summary>The f19 key.</summary>
    F19 = 308,

    /// <summary>The f20 key.</summary>
    F20 = 309,

    /// <summary>The f21 key.</summary>
    F21 = 310,

    /// <summary>The f22 key.</summary>
    F22 = 311,

    /// <summary>The f23 key.</summary>
    F23 = 312,

    /// <summary>The f24 key.</summary>
    F24 = 313,

    /// <summary>The f25 key.</summary>
    F25 = 314,

    /// <summary>The keypad 0 key.</summary>
    Keypad0 = 320,

    /// <summary>The keypad 1 key.</summary>
    Keypad1 = 321,

    /// <summary>The keypad 2 key.</summary>
    Keypad2 = 322,

    /// <summary>The keypad 3 key.</summary>
    Keypad3 = 323,

    /// <summary>The keypad 4 key.</summary>
    Keypad4 = 324,

    /// <summary>The keypad 5 key.</summary>
    Keypad5 = 325,

    /// <summary>The keypad 6 key.</summary>
    Keypad6 = 326,

    /// <summary>The keypad 7 key.</summary>
    Keypad7 = 327,

    /// <summary>The keypad 8 key.</summary>
    Keypad8 = 328,

    /// <summary>The keypad 9 key.</summary>
    Keypad9 = 329,

    /// <summary>The keypad decimal key.</summary>
    KeypadDecimal = 330,

    /// <summary>The keypad divide key.</summary>
    KeypadDivide = 331,

    /// <summary>The keypad multiply key.</summary>
    KeypadMultiply = 332,

    /// <summary>The keypad subtract key.</summary>
    KeypadSubtract = 333,

    /// <summary>The keypad add key.</summary>
    KeypadAdd = 334,

    /// <summary>The keypad enter key.</summary>
    KeypadEnter = 335,

    /// <summary>The keypad equal key.</summary>
    KeypadEqual = 336,

    /// <summary>The shift left key.</summary>
    ShiftLeft = 340,

    /// <summary>The control left key.</summary>
    ControlLeft = 341,

    /// <summary>The alt left key.</summary>
    AltLeft = 342,

    /// <summary>The super left key.</summary>
    SuperLeft = 343,

    /// <summary>The shift right key.</summary>
    ShiftRight = 344,

    /// <summary>The control right key.</summary>
    ControlRight = 345,

    /// <summary>The alt right key.</summary>
    AltRight = 346,

    /// <summary>The super right key.</summary>
    SuperRight = 347,

    /// <summary>The menu key.</summary>
    Menu = 348,
}
