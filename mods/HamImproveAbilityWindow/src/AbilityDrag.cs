using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace HamImproveAbilityWindow {
    // Dragging an ability out of the window onto the game's own slots, the way the game places one:
    // the bar of numbered slots at the bottom, a slot of the character's inventory, or a hot bar the
    // player added. While the drag lasts the window fades and lets the pointer through, the game marks
    // the slots that take an ability and shows the icon at the pointer, as it does for its own widget.
    internal sealed partial class AbilityWindow {
        const float DragFade = .22f;

        static readonly List<RaycastResult> dropHits = new List<RaycastResult>();
        string dragAlias;
        ButtonAbility dragSource;
        bool dragBars, dragScripted;
        int dragEndFrame = -1;
        Image shade;
        CanvasGroup windowFade;

        internal bool Dragging => dragAlias != null;
        internal string DragAlias => dragAlias;
        // True in the frame a drag ended, when the same release or key press must do nothing more.
        internal bool DragJustEnded => dragEndFrame == Time.frameCount;

        // Starts the drag. icon is the picture that follows the pointer; the detail panel's when null.
        // A scripted drag (tests) has no mouse button held and ends with DropOn or CancelDrag.
        internal void BeginDrag(string alias, Image icon, bool scripted = false) {
            var entry = Find(alias);
            if (entry == null || Dragging) return;
            Select(alias);
            dragAlias = alias;
            dragScripted = scripted;
            Say("", false);
            // The game marks the slots that take an ability while its ability widget has one picked up
            // (LayerAbility.hotElement). A hidden stand-in for that widget's button gives the same cue.
            var holder = new GameObject("DragSource");
            holder.SetActive(false);
            holder.transform.SetParent(transform, false);
            dragSource = holder.AddComponent<ButtonAbility>();
            dragSource.source = entry.Row;
            // The window does not open while the game's list has an ability picked up. Should one be
            // held all the same, the game drops it its own way, which also takes its mark off the list.
            if (LayerAbility.hotElement) LayerAbility.ClearHotElement();
            LayerAbility.hotElement = dragSource;
            LayerInventory.SetDirtyAll();
            EClass.ui.hud.SetDragImage(icon ? icon : headIcon);
            if (shade) shade.enabled = false;
            if (windowFade) { windowFade.alpha = DragFade; windowFade.blocksRaycasts = false; }
            // Hot bars the player added take an ability through the game's register layer, which
            // brings them to the front, as when an ability is dragged from the game's widget.
            if (HasUserBar() && !EClass.ui.GetLayer<LayerRegisterHotbar>()) {
                var bars = Layer.Create<LayerRegisterHotbar>();
                if (bars) {
                    // The game opens it over the map; over this window it must not close the window.
                    bars.closeOthers = false;
                    EClass.ui.AddLayer(bars);
                    bars.SetItem(entry.Row);
                    dragBars = true;
                }
            }
        }

        static bool HasUserBar() {
            foreach (var widget in EClass.ui.widgets.list)
                if (widget is WidgetHotbar bar && bar.CanRegisterItem && !bar.hotbar.IsLocked) return true;
            return false;
        }

        // Runs every frame from Update while an ability is being dragged.
        void TrackDrag() {
            // The game drops its picked-up ability on a right-click, and Esc closes the register layer.
            bool lost = LayerAbility.hotElement != dragSource || dragBars && !EClass.ui.GetLayer<LayerRegisterHotbar>();
            if (lost || !dragScripted && (Input.GetMouseButtonDown(1) || Input.GetKeyDown(KeyCode.Escape))) { CancelDrag(); return; }
            if (dragScripted) return;
            var target = DropTarget();
            bool takes = target && Accepts(target);
            EClass.ui.hud.SetDragText(takes ? "hotitemRegister" : "");
            if (target && !takes) CursorSystem.SetCursor(CursorSystem.Invalid, 100);
            if (!Input.GetMouseButton(0)) DropOn(target);
        }

        // The slot under the pointer: a slot of the bottom bar or an inventory (ButtonGrid) or of a hot
        // bar (ButtonHotItem). Anything else in front of a slot hides it.
        Component DropTarget() {
            var system = EventSystem.current;
            if (!system) return null;
            dropHits.Clear();
            system.RaycastAll(new PointerEventData(system) { position = Input.mousePosition }, dropHits);
            var bars = dragBars ? EClass.ui.GetLayer<LayerRegisterHotbar>() : null;
            var picture = EClass.ui.hud.imageDrag ? EClass.ui.hud.imageDrag.transform : null;
            foreach (var hit in dropHits) {
                var at = hit.gameObject.transform;
                if (at.IsChildOf(transform) || picture && at.IsChildOf(picture)) continue;
                var hot = at.GetComponentInParent<ButtonHotItem>();
                if (hot) return hot;
                var grid = at.GetComponentInParent<ButtonGrid>();
                if (grid) return grid;
                // The register layer itself, apart from the hot bars it holds, is no obstacle.
                if (bars && at.IsChildOf(bars.transform)) continue;
                return null;
            }
            return null;
        }

        internal static bool Accepts(Component target) {
            if (target is ButtonHotItem hot)
                return WidgetHotbar.registering && hot.widget && hot.widget.CanRegisterItem && !hot.widget.hotbar.IsLocked;
            return target is ButtonGrid grid && Belt.Accepts(grid);
        }

        // Ends the drag on a slot, or on nothing. Returns whether the ability was placed.
        internal bool DropOn(Component target) {
            if (!Dragging) return false;
            var entry = Find(dragAlias);
            bool placed = false;
            if (entry != null && target && Accepts(target)) {
                if (target is ButtonHotItem hot) {
                    // The game's own registration: sets the slot and closes the register layer.
                    hot.RegisterHotbar();
                    Say(Tr.T("{0}: 칸에 넣었다.", entry.Name), false);
                } else {
                    var grid = (ButtonGrid)target;
                    int key = Belt.KeyOf(grid);
                    Belt.Put(grid, entry.Alias);
                    SE.Equip();
                    Say(key >= 0 ? Tr.T("{0}: 단축바 {1}번에 넣었다.", entry.Name, key.ToString()) : Tr.T("{0}: 칸에 넣었다.", entry.Name), false);
                }
                placed = true;
            } else if (target) {
                SE.BeepSmall();
                Say(Tr.T("그 칸에는 넣을 수 없다."), true);
            }
            StopDrag();
            Redraw(false);
            return placed;
        }

        internal void CancelDrag() {
            if (!Dragging) return;
            StopDrag();
        }

        // Puts everything back: the game's picked-up ability, the icon at the pointer, the register
        // layer and the window's own look. Safe to call when the window is going away.
        void StopDrag() {
            dragAlias = null;
            dragEndFrame = Time.frameCount;
            // Also redraws the game's slots, hides the icon at the pointer and swallows this frame's input.
            if (LayerAbility.hotElement == dragSource) LayerAbility.ClearHotElement();
            else LayerInventory.SetDirtyAll();
            if (dragSource) Destroy(dragSource.gameObject);
            dragSource = null;
            EClass.ui.hud.SetDragImage(null);
            if (dragBars) EClass.ui.RemoveLayer<LayerRegisterHotbar>();
            dragBars = false;
            if (shade) shade.enabled = true;
            if (windowFade) { windowFade.alpha = 1f; windowFade.blocksRaycasts = true; }
        }
    }
}
