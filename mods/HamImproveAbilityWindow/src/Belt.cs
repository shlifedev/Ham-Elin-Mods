namespace HamImproveAbilityWindow {
    // The bar of numbered slots at the bottom of the screen (WidgetCurrentTool). An ability sits there
    // as a thing with TraitAbility in the player's inventory at invY = 1, invX = slot + 10 * page,
    // the same way the game puts one there when the player clicks an ability and then a slot.
    internal static class Belt {
        internal static int Slots {
            get {
                var widget = WidgetCurrentTool.Instance;
                return widget ? UnityEngine.Mathf.Clamp(widget.maxSlots, 1, WidgetCurrentTool.SlotsPerPage) : 9;
            }
        }

        // The page of the bar in view. The game turns it on Ctrl and with the button on the bar.
        internal static int Page {
            get {
                var widget = WidgetCurrentTool.Instance;
                return widget ? widget.page : EClass.player.hotbarPage;
            }
        }

        static Thing At(int x) {
            foreach (var thing in EClass.pc.things)
                if (thing.invY == 1 && thing.invX == x) return thing;
            return null;
        }

        // Whether a slot of the game takes an ability, by the game's own rule for an ability picked up
        // from its widget: a slot of the character's bar or inventory that is empty or holds an ability.
        internal static bool Accepts(ButtonGrid grid) =>
            grid && grid.invOwner != null && grid.invOwner.owner == EClass.pc && !(grid.invOwner is InvOwnerEquip)
            && (grid.card == null || grid.card.trait is TraitAbility);

        // The number key of a slot of the bar on the page in view (1-9, 0), or -1 for any other slot.
        internal static int KeyOf(ButtonGrid grid) {
            if (!grid || !(grid.invOwner is InvOwnerHotbar)) return -1;
            int slot = grid.index - Page * WidgetCurrentTool.SlotsPerPage;
            return slot < 0 || slot >= Slots ? -1 : (slot + 1) % 10;
        }

        // Puts the ability in a slot that Accepts() it, as the game does: an "ability" thing in the
        // slot's container, in the bar's row (invY 1) or the inventory's (invY 0).
        internal static void Put(ButtonGrid grid, string alias) {
            if (grid.card != null) grid.card.Destroy();
            CardBlueprint.SetNormalRarity();
            var thing = ThingGen.Create("ability");
            int y = grid.invOwner is InvOwnerHotbar ? 1 : 0;
            grid.invOwner.Container.AddThing(thing, false, grid.index, y);
            thing.c_idAbility = alias;
            thing.invY = y;
            thing.invX = grid.index;
            WidgetCurrentTool.dirty = true;
        }

        // The game's button for a slot (0-based) of the bar on the page in view, or null.
        internal static ButtonGrid Button(int slot) {
            var widget = WidgetCurrentTool.Instance;
            if (!widget || slot < 0 || slot >= widget.list.buttons.Count) return null;
            return widget.list.buttons[slot].component as ButtonGrid;
        }

        // The slot (0-based, on the page in view) that holds this ability, or -1.
        internal static int SlotOf(string alias) {
            int first = Page * WidgetCurrentTool.SlotsPerPage;
            foreach (var thing in EClass.pc.things)
                if (thing.invY == 1 && thing.trait is TraitAbility && thing.c_idAbility == alias && thing.invX >= first && thing.invX < first + Slots)
                    return thing.invX - first;
            return -1;
        }

        internal enum Result { Placed, Cleared, Tool, NoSlot }

        // Puts the ability in a slot, or takes it out when the slot already holds it. A slot with a
        // tool is left alone, as in the game. The ability moves when it already sits in another slot.
        internal static Result Toggle(string alias, int slot) {
            if (slot < 0 || slot >= Slots) return Result.NoSlot;
            int x = slot + Page * WidgetCurrentTool.SlotsPerPage;
            var current = At(x);
            if (current != null && !(current.trait is TraitAbility)) return Result.Tool;
            if (current != null && current.c_idAbility == alias) {
                current.Destroy();
                WidgetCurrentTool.dirty = true;
                return Result.Cleared;
            }
            current?.Destroy();
            int old = SlotOf(alias);
            if (old >= 0) At(old + Page * WidgetCurrentTool.SlotsPerPage)?.Destroy();
            CardBlueprint.SetNormalRarity();
            var thing = ThingGen.Create("ability");
            EClass.pc.AddThing(thing, false, x, 1);
            thing.c_idAbility = alias;
            thing.invY = 1;
            thing.invX = x;
            WidgetCurrentTool.dirty = true;
            return Result.Placed;
        }
    }
}
