using System;
using System.Collections.Generic;
using BepInEx.Configuration;
using UnityEngine;

namespace HamShared {
    // Hotkeys of the Ham mods: a key alone or with Shift, Ctrl and Alt. A hotkey answers only
    // while exactly its modifiers are held: L does nothing while Shift is down, so Shift+L can be
    // a key of its own.
    internal static class HamKeys {
        const int Shift = 1, Ctrl = 2, Alt = 4;

        static int Family(KeyCode key) {
            switch (key) {
                case KeyCode.LeftShift: case KeyCode.RightShift: return Shift;
                case KeyCode.LeftControl: case KeyCode.RightControl: return Ctrl;
                case KeyCode.LeftAlt: case KeyCode.RightAlt: return Alt;
            }
            return 0;
        }

        internal static bool IsModifier(KeyCode key) { return Family(key) != 0; }

        // Set only by a QA step: modifiers taken as held. A test window does not get the state of
        // Shift, Ctrl and Alt from posted key messages.
        internal static KeyCode[] TestHeld = null;

        static int Held() {
            if (TestHeld != null) {
                int forced = 0;
                foreach (var key in TestHeld) forced |= Family(key);
                return forced;
            }
            return (Input.GetKey(KeyCode.LeftShift) || Input.GetKey(KeyCode.RightShift) ? Shift : 0)
                | (Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl) ? Ctrl : 0)
                | (Input.GetKey(KeyCode.LeftAlt) || Input.GetKey(KeyCode.RightAlt) ? Alt : 0);
        }

        static int Needed(KeyboardShortcut shortcut) {
            int needed = 0;
            foreach (var modifier in shortcut.Modifiers) needed |= Family(modifier);
            return needed;
        }

        // The key went down this frame with exactly the modifiers of the shortcut held, and the
        // player is not typing.
        internal static bool Down(KeyboardShortcut shortcut) {
            if (shortcut.MainKey == KeyCode.None || !Input.GetKeyDown(shortcut.MainKey)) return false;
            if (TestHeld == null && Typing()) return false;
            return (Held() & ~Family(shortcut.MainKey)) == Needed(shortcut);
        }

        // The player types in a text field the game knows nothing of: a field of an IMGUI window,
        // such as Elin Kit's, holds the keyboard, or an input method is composing a character.
        // The game's own fields are for each mod to check (EInput.isInputFieldActive). A window
        // that hides while its field has the keyboard must give the keyboard up, or this stays true.
        internal static bool Typing() {
            return GUIUtility.keyboardControl != 0 || !string.IsNullOrEmpty(Input.compositionString);
        }

        // The key with the modifiers held right now, as the key dialog stores it.
        internal static KeyboardShortcut WithHeld(KeyCode key) {
            int held = Held() & ~Family(key);
            var modifiers = new List<KeyCode>();
            if ((held & Shift) != 0) modifiers.Add(KeyCode.LeftShift);
            if ((held & Ctrl) != 0) modifiers.Add(KeyCode.LeftControl);
            if ((held & Alt) != 0) modifiers.Add(KeyCode.LeftAlt);
            return new KeyboardShortcut(key, modifiers.ToArray());
        }

        // The name of a key as the player reads it in the settings.
        internal static string Name(KeyCode key) {
            switch (key) {
                case KeyCode.None: return "-";
                case KeyCode.LeftShift: return "Shift";
                case KeyCode.RightShift: return "RShift";
                case KeyCode.LeftControl: return "Ctrl";
                case KeyCode.RightControl: return "RCtrl";
                case KeyCode.LeftAlt: return "Alt";
                case KeyCode.RightAlt: return "RAlt";
                case KeyCode.Comma: return ",";
                case KeyCode.Period: return ".";
            }
            return key.ToString();
        }

        internal static string Name(KeyboardShortcut shortcut) {
            if (shortcut.MainKey == KeyCode.None) return "-";
            int needed = Needed(shortcut);
            return ((needed & Ctrl) != 0 ? "Ctrl+" : "") + ((needed & Alt) != 0 ? "Alt+" : "") + ((needed & Shift) != 0 ? "Shift+" : "") + Name(shortcut.MainKey);
        }
    }

    // The dialog that asks for a key. The game's own key dialog takes one key and has no button,
    // so this is a plain dialog of the game with our own reading of the keyboard: a key pressed
    // with Shift, Ctrl or Alt held becomes a combination, and a modifier pressed and released
    // alone becomes a key of its own. The dialog has a button that clears the key and the game's
    // Cancel button; Cancel, Esc and a right-click keep the old key. Esc and Enter cannot be
    // chosen, and the text the mod passes in should say so.
    // The mod that shows it calls Tick every frame and leaves its hotkeys alone while Busy.
    internal static class HamKeyDialog {
        static Dialog dialog;
        static Action<KeyboardShortcut> picked;
        static bool single, settled;
        static KeyCode lone;
        static int openFrame, busyFrame;
        static KeyCode[] keyboard;

        // True while a key is being chosen, and for the frame it was chosen in, so no hotkey
        // answers that key press.
        internal static bool Busy { get { return dialog || Time.frameCount == busyFrame; } }

        // text and clearLabel come from the mod's own catalog. oneKey: the entry is one key that
        // is held, such as a repeat key, so a modifier is taken the moment it goes down and
        // nothing is combined.
        internal static void Show(string text, string clearLabel, bool oneKey, Action<KeyboardShortcut> onPick) {
            if (dialog) return;
            picked = onPick;
            single = oneKey;
            lone = KeyCode.None;
            openFrame = Time.frameCount;
            settled = false;
            var mine = Dialog.Choice(text, d => {
                d.AddButton(clearLabel, () => Finish(new KeyboardShortcut(KeyCode.None)), false);
                d.AddButton(Lang.Get("cancel"));
            });
            dialog = mine;
            mine.SetOnKill(() => { if (ReferenceEquals(dialog, mine)) { dialog = null; picked = null; } });
        }

        internal static void Tick() {
            if (!dialog) return;
            busyFrame = Time.frameCount;
            // The game numbers the buttons of a dialog and presses them on that number key.
            // Every key here is a candidate, so the numbers go.
            foreach (var pair in dialog.list.buttons) {
                var button = pair.component as UIButton;
                if (button && button.keyText && button.keyText.text != "") button.keyText.text = "";
            }
            if (settled || Time.frameCount <= openFrame + 1 || EClass.ui.GetTopLayer() != dialog) return;
            if (keyboard == null) {
                // Esc cancels, and Enter presses the selected button of the dialog before this
                // reads it, so neither can be chosen as a key.
                var keys = new List<KeyCode>();
                foreach (KeyCode key in Enum.GetValues(typeof(KeyCode)))
                    if (key > KeyCode.None && key < KeyCode.Mouse0 && key != KeyCode.Escape && key != KeyCode.Return && key != KeyCode.KeypadEnter
                        && !keys.Contains(key)) keys.Add(key);
                keyboard = keys.ToArray();
            }
            foreach (var key in keyboard)
                if (Input.GetKeyDown(key) && Pressed(key)) return;
            if (lone != KeyCode.None && Input.GetKeyUp(lone)) Released(lone);
        }

        // A key went down while the dialog waits. True when that settled the choice. A QA step
        // calls this and Released for the modifier keys, which a test window cannot be sent.
        internal static bool Pressed(KeyCode key) {
            if (!dialog || settled) return false;
            if (HamKeys.IsModifier(key) && !single) { lone = key; return false; }
            Finish(single ? new KeyboardShortcut(key) : HamKeys.WithHeld(key));
            return true;
        }

        internal static void Released(KeyCode key) {
            if (dialog && !settled && key == lone && key != KeyCode.None) Finish(new KeyboardShortcut(key));
        }

        // The dialog closes on the next frame. The key that settled the choice still counts as
        // going down in this frame, and every mod leaves its hotkeys alone while a window is
        // open, also the Ham mods that hold their own copy of this class.
        static void Finish(KeyboardShortcut shortcut) {
            if (settled) return;
            var done = picked;
            var open = dialog;
            picked = null;
            settled = true;
            EClass.core.actionsNextFrame.Add(() => { if (open) open.Close(); });
            EInput.WaitReleaseKey();
            if (done != null) done(shortcut);
        }
    }
}
