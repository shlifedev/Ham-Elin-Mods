using BepInEx.Configuration;
using HamShared;
using UnityEngine;

namespace HamAutoExploreWork {
    // The mod's hotkeys. They are ignored while the player types, and while a window or a menu is open.
    // A hotkey is a key alone or with Shift, Ctrl and Alt (shared/HamMenu/HamKeys.cs).
    internal static class Keys {
        static bool Down(ConfigEntry<KeyboardShortcut> entry) { return HamKeys.Down(entry.Value); }

        internal static void Tick() {
            Repeat.TickKey();
            if (HamKeyDialog.Busy || EInput.isInputFieldActive) return;
            var plugin = Plugin.Instance;
            if (EClass.ui.IsActive) return;
            if (Down(plugin.ExploreKey)) { Explore.Toggle(); return; }
            if (Down(plugin.ExploreModeKey)) { Explore.CycleMode(); return; }
            if (Down(plugin.PickUpKey)) { Explore.TogglePickUp(); return; }
            if (Down(plugin.StairsDownKey)) { Explore.WalkToStairs(true); return; }
            if (Down(plugin.StairsUpKey)) { Explore.WalkToStairs(false); return; }
            if (plugin.ExamineCrop.Value && EInput.action == EAction.Examine && !EClass.ui.isPointerOverUI) Farming.Examine();
        }

        // The name of a key as the player reads it in the status line and the settings.
        internal static string Name(KeyCode key) { return HamKeys.Name(key); }
        internal static string Name(KeyboardShortcut shortcut) { return HamKeys.Name(shortcut); }

        // Asks for a key for the setting with this name. oneKey: a key that is held, without combinations.
        internal static void Ask(string name, bool oneKey, System.Action<KeyboardShortcut> onPick) {
            string text = AutoText.T("'{0}'에 쓸 키를 누른다", name);
            if (!oneKey) text += "\n" + AutoText.T("Shift, Ctrl, Alt와 함께 눌러도 된다");
            text += "\n" + AutoText.T("Enter는 쓸 수 없다");
            HamKeyDialog.Show(text, AutoText.T("키 지우기"), oneKey, onPick);
        }
    }
}
