using System.Windows.Input;

namespace StickyPosts.Core;

public readonly record struct Hotkey(ModifierKeys Modifiers, Key Key);
