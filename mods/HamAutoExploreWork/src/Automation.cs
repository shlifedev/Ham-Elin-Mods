using System.Linq;
using UnityEngine;

namespace HamAutoExploreWork {
    // Test entry for the QA harness (scripts/qa: `call|HamAutoExploreWork.Automation|Run|<step>`).
    // It builds small test sites on a save copy and starts acts the way a click or a key does. It never runs on its own.
    public static class Automation {
        static Point site;
        static int plant;
        static readonly System.Collections.Generic.List<Chara> herd = new System.Collections.Generic.List<Chara>();
        static readonly System.Collections.Generic.List<Chara> foes = new System.Collections.Generic.List<Chara>();
        static Chara friend;
        static Thing load;

        // The id of the first item whose trait is of this class, such as ToolShears for TraitToolShears.
        // The ids of tools are data of the game, and the trait is what the game's rules ask for.
        static string ByTrait(string name, System.Func<Thing, bool> fits = null) {
            var game = typeof(Trait).Assembly;
            var want = game.GetType("Trait" + name);
            if (want == null) return null;
            // The trait itself first, then one that derives from it.
            for (int pass = 0; pass < 2; pass++) foreach (var row in EClass.sources.things.rows) {
                if (row.trait == null || row.trait.Length == 0) continue;
                if (pass == 0 ? row.trait[0] != name : row.trait[0] == name) continue;
                var type = game.GetType("Trait" + row.trait[0]);
                if (type == null || !want.IsAssignableFrom(type)) continue;
                if (fits == null) return row.id;
                var sample = ThingGen.Create(row.id);
                bool ok = fits(sample);
                sample.Destroy();
                if (ok) return row.id;
            }
            return null;
        }

        // An item id as a step names it: the id itself, or trait:<name> for the first item with that trait.
        static string ItemId(string text) { return text.StartsWith("trait:") ? ByTrait(text.Substring(6)) : text; }

        static Point At(string dx, string dz) { return new Point(site.x + int.Parse(dx), site.z + int.Parse(dz)); }
        static Point Near(string dx, string dz) { return new Point(EClass.pc.pos.x + int.Parse(dx), EClass.pc.pos.z + int.Parse(dz)); }

        static string Path(Transform t) {
            string path = t.name;
            for (var up = t.parent; up != null; up = up.parent) path = up.name + "/" + path;
            return path;
        }

        public static string Run(string step) {
            var p = (step ?? "").Split('|');
            var pc = EClass.pc;
            var map = EClass._map;
            switch (p[0]) {
                // options|step: the test entry of the settings window every Ham mod shares (HamOptionsWindow.Automate):
                // open[|path], close, state, rows, parts, select|path, fold|modId, press|label, slide|label|value, reset,
                // reset-ask, expect|text and expect-row|label|value.
                case "options": return HamShared.HamOptions.Automate(p.Length < 2 ? "state" : step.Substring(step.IndexOf('|') + 1));
                // options-scroll|position: scroll the page of the open settings window, 1 at the top and 0 at the bottom.
                case "options-scroll": {
                    var window = GameObject.Find("HamOptionsWindow");
                    if (!window) return "ERROR the settings window is not open";
                    foreach (var scroll in window.GetComponentsInChildren<UnityEngine.UI.ScrollRect>()) {
                        if (scroll.name != "Page") continue;
                        scroll.verticalNormalizedPosition = float.Parse(p[1], System.Globalization.CultureInfo.InvariantCulture);
                        return "page at " + scroll.verticalNormalizedPosition;
                    }
                    return "ERROR the settings window has no page";
                }
                // guide|step: the test entry of the guide window (HamGuideWindow.Automate) with this mod's guide:
                // open[|page], close, state, books, book|id[|page], menu[|off], seen[|clear], doors, lang[|code], clips and more.
                case "guide": return HamShared.HamGuideWindow.Automate(Guide.Book, p.Length < 2 ? "state" : step.Substring(step.IndexOf('|') + 1));
                // ui-dump: where the game draws its own hints, for laying out the mod's cues beside them.
                case "ui-dump": {
                    var text = new System.Text.StringBuilder();
                    System.Action<string, Component> dump = (name, c) => {
                        if (!c) { text.Append(name).Append("=null; "); return; }
                        var rect = c.transform as RectTransform;
                        var label = c as UnityEngine.UI.Text;
                        text.Append(name).Append(" path=").Append(Path(c.transform)).Append(" active=").Append(c.gameObject.activeInHierarchy);
                        if (rect) text.Append(" pos=").Append(rect.position).Append(" anchored=").Append(rect.anchoredPosition).Append(" size=").Append(rect.rect.size)
                            .Append(" pivot=").Append(rect.pivot).Append(" amin=").Append(rect.anchorMin).Append(" amax=").Append(rect.anchorMax).Append(" scale=").Append(rect.lossyScale);
                        if (label) text.Append(" font=").Append(label.font ? label.font.name : "none").Append(" fontSize=").Append(label.fontSize).Append(" align=").Append(label.alignment)
                            .Append(" color=").Append(label.color).Append(" text='").Append(label.text).Append("'");
                        text.Append(" comps=").Append(string.Join(",", c.GetComponents<Component>().Select(x => x.GetType().Name)));
                        text.Append("; ");
                    };
                    var hud = EClass.ui.hud;
                    dump("transRight", hud.transRight);
                    dump("textLeft", hud.textLeft);
                    dump("textRight", hud.textRight);
                    dump("textWheel", hud.textWheel);
                    dump("textMiddle", hud.textMiddle);
                    dump("imageRight", hud.imageRight);
                    text.Append("leftTextPos=").Append(hud.leftTextPos).Append(" rightTextPos=").Append(hud.rightTextPos).Append(" wheelTextPos=").Append(hud.wheelTextPos)
                        .Append(" wheelTextPos2=").Append(hud.wheelTextPos2).Append(" zoom=").Append(EClass.screen.Zoom).Append(" uiScale=").Append(EClass.core.uiScale)
                        .Append(" screen=").Append(Screen.width).Append("x").Append(Screen.height).Append("; ");
                    var turn = EClass.ui.autoTurn;
                    dump("autoTurn", turn);
                    if (turn) {
                        dump("gauge", turn.gauge);
                        if (turn.gauge) { dump("gaugeText", turn.gauge.textNow); dump("gaugeBar", turn.gauge.bar); }
                        dump("gaugeIcon", turn.icon);
                    }
                    Plugin.Note("UI DUMP " + text);
                    return text.ToString();
                }
                // center: move the character to the middle of the map. A zone is entered at its edge, where sites would fall outside the playable area.
                case "center": {
                    var middle = map.bounds.GetCenterPos().GetNearestPoint(false, false);
                    pc.Teleport(middle, true, true);
                    return "at " + pc.pos + " in bounds=" + map.bounds.Contains(pc.pos.x, pc.pos.z);
                }
                // hold|thingId|count: put a tool or an item in the character's hand. hold|none empties the hand.
                // hold|trait:ToolShears takes the first item of the game with that trait.
                case "hold": {
                    if (p[1] == "none") { EClass.player.SetCurrentHotItem(EClass.player.hotItemNoItem); return "holding nothing"; }
                    string id = ItemId(p[1]);
                    if (id == null) return "ERROR no item for " + p[1];
                    var tool = pc.things.Find(id) ?? pc.AddThing(ThingGen.Create(id));
                    if (p.Length > 2) tool.SetNum(int.Parse(p[2]));
                    EClass.player.SetCurrentHotItem(new HotItemHeld(tool));
                    return "holding " + (pc.Tool != null ? pc.Tool.id + " x" + pc.Tool.Num : "nothing");
                }
                // stack|count: one more stack of what the character holds, in the bag, apart from the one in hand.
                case "stack": {
                    var held = pc.held as Thing;
                    if (held == null) return "ERROR holding nothing";
                    var copy = held.Duplicate(int.Parse(p[1]));
                    pc.AddThing(copy, false);
                    return "stack " + copy.id + " x" + copy.Num + " apart=" + !ReferenceEquals(copy, held) + " carried=" + (copy.GetRootCard() == pc)
                        + " next=" + ReferenceEquals(Carry.NextStack(held), copy);
                }
                // burden|thingId: fill the bag with this until the character is overweight. burden|thingId|0 takes it away again.
                case "burden": {
                    if (p.Length > 2 && p[2] == "0") {
                        var gone = new System.Collections.Generic.List<Thing>();
                        pc.things.Foreach(t => { if (t.id == p[1]) gone.Add(t); }, true);
                        foreach (var t in gone) t.Destroy();
                        pc.SetDirtyWeight();
                        pc.CalcBurden();
                        return "removed " + gone.Count + " stacks, phase=" + pc.burden.GetPhase();
                    }
                    load = pc.AddThing(ThingGen.Create(p[1]), false);
                    for (int n = 1; n < 200000 && !Carry.Heavy(); n *= 2) {
                        load.SetNum(n);
                        pc.SetDirtyWeight();
                        pc.CalcBurden();
                    }
                    return "burden " + load.id + " x" + load.Num + " phase=" + pc.burden.GetPhase() + " heavy=" + Carry.Heavy();
                }
                // dump-chest|dx|dz: a container of the base whose rule takes what it already holds, with one of the
                // burden step's items in it. The game's dump command puts the rest of them there. The tool in hand is
                // marked as important, so that no container of the save's own base takes it.
                case "dump-chest": {
                    if (load == null || load.isDestroyed) return "ERROR no burden to put away";
                    var chest = ThingGen.Create("chest3");
                    chest.things.DestroyAll();
                    chest.c_lockLv = 0;
                    chest.AddThing(load.Duplicate(1), false);
                    chest.c_windowSaveData = new Window.SaveData { autodump = AutodumpFlag.existing };
                    EClass._zone.AddCard(chest, Near(p[1], p[2])).Install();
                    if (pc.Tool != null) pc.Tool.c_isImportant = true;
                    return "dump chest at " + chest.pos + " takes=" + new TaskDump().ListThingsToPut(chest).Count + " can=" + Carry.CanDump(pc.Tool)
                        + " home=" + EClass._zone.IsPCFactionOrTent;
                }
                // expect-unloaded: the burden is no longer in the character's bag.
                case "expect-unloaded": {
                    bool gone = load == null || load.isDestroyed || load.GetRootCard() != pc;
                    pc.CalcBurden();
                    return gone ? "ok put away, phase=" + pc.burden.GetPhase() : "ERROR still carrying " + load.id + " x" + load.Num + ", phase=" + pc.burden.GetPhase();
                }
                // water|dx|dz|width|depth: a pool next to the character.
                case "water": {
                    var floor = EClass.sources.floors.rows.First(r => r.id > 0 && r.tileType.IsWater);
                    site = Near(p[1], p[2]);
                    for (int x = 0; x < int.Parse(p[3]); x++) for (int z = 0; z < int.Parse(p[4]); z++) {
                        int cx = site.x + x, cz = site.z + z;
                        if (map.cells[cx, cz].HasBlock) map.SetBlock(cx, cz);
                        if (map.cells[cx, cz].HasObj) map.SetObj(cx, cz, 0);
                        map.SetFloor(cx, cz, floor.DefaultMaterial.id, floor.id);
                        map.cells[cx, cz].isClearSnow = true;
                    }
                    return "water " + floor.alias + " " + p[3] + "x" + p[4] + " at " + site + " fishable=" + site.cell.IsTopWaterAndNoSnow;
                }
                // fish|dx|dz: start fishing at a tile of the site with a rod and bait, as a click on the water would.
                case "fish": {
                    string rodId = ByTrait("ToolFishing"), baitId = ByTrait("Bait");
                    if (rodId == null || baitId == null) return "ERROR no rod or bait in the game data: " + rodId + ", " + baitId;
                    var rod = pc.things.Find(rodId) ?? pc.AddThing(ThingGen.Create(rodId));
                    EClass.player.SetCurrentHotItem(new HotItemHeld(rod));
                    var bait = pc.things.Find(baitId) ?? pc.AddThing(ThingGen.Create(baitId));
                    bait.SetNum(50);
                    EClass.player.eqBait = bait;
                    var fishing = new AI_Fish { pos = At(p[1], p[2]) };
                    pc.SetAIImmediate(fishing);
                    if (!fishing.IsRunning) return "ERROR the game refused to fish at " + fishing.pos;
                    return "fishing at " + fishing.pos + " with " + rod.id + " and " + bait.id + " x" + bait.Num;
                }
                // food|count: prepared food in the bag, which the game's own auto eating takes too.
                case "food": {
                    string id = ByTrait("FoodPrepared", t => pc.CanEat(t, true));
                    if (id == null) return "ERROR no prepared food in the game data";
                    var meal = pc.AddThing(ThingGen.Create(id));
                    if (p.Length > 1) meal.SetNum(int.Parse(p[1]));
                    return "food " + meal.id + " x" + meal.Num + " chosen=" + (Carry.Food() != null);
                }
                // hungry: the character gets hungry. expect-fed: it is no longer.
                case "hungry": {
                    for (int v = pc.hunger.value; v <= pc.hunger.max && pc.hunger.GetPhase() < StatsHunger.Hungry; v += 2) pc.hunger.value = v;
                    return "hunger=" + pc.hunger.value + " phase=" + pc.hunger.GetPhase();
                }
                case "expect-fed": {
                    int phase = pc.hunger.GetPhase();
                    return phase < StatsHunger.Hungry ? "ok hunger phase " + phase : "ERROR still hungry, phase " + phase + " value " + pc.hunger.value;
                }
                // stamina|percent: set the character's stamina to a share of its maximum.
                case "stamina": pc.stamina.value = pc.stamina.max * int.Parse(p[1]) / 100; return "stamina=" + pc.stamina.value + "/" + pc.stamina.max;
                // animals|dx|dz|count|charaId|own: creatures with grown fur in a row next to the character, two tiles apart.
                // own=1 makes them residents of the base.
                case "animals": {
                    site = Near(p[1], p[2]);
                    herd.Clear();
                    bool own = p.Length > 5 && p[5] == "1";
                    if (own && EClass.Branch == null) return "ERROR this map is no base of the player";
                    for (int i = 0; i < int.Parse(p[3]); i++) {
                        var animal = CharaGen.Create(p[4]);
                        EClass._zone.AddCard(animal, new Point(site.x + i * 2, site.z).GetNearestPoint(false, false));
                        if (own) EClass.Branch.AddMemeber(animal);
                        animal.c_fur = 30;
                        herd.Add(animal);
                    }
                    var first = herd[0];
                    return "animals " + herd.Count + " of " + first.Name + " at " + site + " shearable=" + first.CanBeSheared() + " own=" + first.IsPCFaction
                        + " interest=" + first.interest + " hostile=" + first.IsHostile();
                }
                // shear|index, brush|index: start the act on a creature of the animals step with the repeat armed, as a click would.
                case "shear": case "brush": {
                    bool shearing = p[0] == "shear";
                    string id = ByTrait(shearing ? "ToolShears" : "ToolBrush");
                    if (id == null) return "ERROR no tool for " + p[0];
                    var tool = pc.things.Find(id) ?? pc.AddThing(ThingGen.Create(id));
                    EClass.player.SetCurrentHotItem(new HotItemHeld(tool));
                    var animal = herd[int.Parse(p[1])];
                    Repeat.ForceArmed = true;
                    AIAct act;
                    if (shearing) act = new AI_Shear { target = animal }; else act = new AI_TendAnimal { target = animal };
                    pc.SetAIImmediate(act);
                    if (!act.IsRunning) return "ERROR the game refused to " + p[0] + " " + animal.Name;
                    return p[0] + " " + animal.Name + " with " + tool.id;
                }
                // expect-sheared|count: creatures of the animals step without fur now.
                case "expect-sheared": {
                    int count = herd.Count(c => c.c_fur < 0);
                    return count.ToString() == p[1] ? "ok " + count : "ERROR sheared " + count + ", expected " + p[1];
                }
                // ally|dx|dz|charaId: a creature that joins the party. ally-hurt: it is critically wounded. ally-leave: it is gone.
                case "ally": {
                    friend = CharaGen.Create(p[3]);
                    EClass._zone.AddCard(friend, Near(p[1], p[2]));
                    friend.MakeAlly(false);
                    return "ally " + friend.Name + " at " + friend.pos + " party=" + pc.party.members.Count + " hp=" + friend.hp + "/" + friend.MaxHP;
                }
                case "ally-hurt": {
                    if (friend == null) return "ERROR no ally";
                    friend.hp = 0;
                    return "ally hp=" + friend.hp + "/" + friend.MaxHP + " critical=" + friend.IsCriticallyWounded();
                }
                case "ally-leave": {
                    if (friend == null) return "ERROR no ally";
                    pc.party.RemoveMember(friend);
                    friend.Destroy();
                    friend = null;
                    return "party=" + pc.party.members.Count;
                }
                // item-menu|thingId: the entries of the menu of this item in the bag. item-menu|thingId|text presses the
                // entry that starts with the text. The bag has to show the item.
                case "item-menu": {
                    var thing = pc.things.Find(p[1]);
                    if (thing == null) return "ERROR not carrying " + p[1];
                    ButtonGrid shown = null;
                    foreach (var button in Object.FindObjectsOfType<ButtonGrid>()) if (ReferenceEquals(button.card, thing) && button.invOwner != null) { shown = button; break; }
                    if (shown == null) return "ERROR the bag does not show " + p[1];
                    var entries = shown.invOwner.ListInteractions(shown, true);
                    string names = string.Join(" / ", entries.Select(e => e.name));
                    if (p.Length < 3) return names;
                    var entry = entries.FirstOrDefault(e => e.name.StartsWith(p[2]));
                    if (entry == null) return "ERROR no entry starts with " + p[2] + " in: " + names;
                    entry.action();
                    return "pressed " + entry.name + " ignored=" + Ignore.Has(thing.id);
                }
                // expect-ignored|thingId|0·1: whether exploring leaves this kind of item alone.
                case "expect-ignored": {
                    bool ignored = Ignore.Has(p[1]);
                    return ignored == (p[2] == "1") ? "ok ignored=" + ignored : "ERROR ignored=" + ignored + " for " + p[1] + ", list: " + string.Join(",", Ignore.Entries().ToArray());
                }
                // site|dx|dz: the origin of the following steps, relative to the character.
                case "site": site = Near(p[1], p[2]); return "site " + site;
                // walls|dx|dz|width|depth|material|built: a block of walls next to the character. built=1 marks them as placed by the player.
                case "walls": {
                    var block = EClass.sources.blocks.rows.First(r => r.id > 0 && r.tileType.IsFullBlock);
                    int mat = EClass.sources.materials.alias[p[5]].id;
                    site = Near(p[1], p[2]);
                    int width = int.Parse(p[3]), depth = int.Parse(p[4]);
                    for (int x = 0; x < width; x++) for (int z = 0; z < depth; z++) {
                        map.SetBlock(site.x + x, site.z + z, mat, block.id);
                        map.cells[site.x + x, site.z + z].isModified = p.Length > 6 && p[6] == "1";
                    }
                    return "walls " + width + "x" + depth + " of " + p[5] + " at " + site;
                }
                // count-walls|dx|dz|width|depth: walls left in a rectangle of the site.
                case "count-walls": {
                    int count = 0;
                    for (int x = 0; x < int.Parse(p[3]); x++) for (int z = 0; z < int.Parse(p[4]); z++)
                        if (map.cells[site.x + int.Parse(p[1]) + x, site.z + int.Parse(p[2]) + z].HasBlock) count++;
                    return count.ToString();
                }
                // expect-walls|dx|dz|width|depth|count
                case "expect-walls": {
                    string left = Run("count-walls|" + string.Join("|", p.Skip(1).Take(4)));
                    if (left == p[5]) return "ok " + left;
                    // Say why each remaining wall is not a target.
                    var why = new System.Text.StringBuilder();
                    for (int x = 0; x < int.Parse(p[3]); x++) for (int z = 0; z < int.Parse(p[4]); z++) {
                        var at = new Point(site.x + int.Parse(p[1]) + x, site.z + int.Parse(p[2]) + z);
                        var cell = at.cell;
                        if (!cell.HasBlock) continue;
                        why.Append("  ").Append(at).Append(" block=").Append(cell._block).Append(" mat=").Append(cell._blockMat).Append(" seen=").Append(cell.isSeen)
                            .Append(" modified=").Append(cell.isModified).Append(" canMine=").Append(TaskMine.CanMine(at, pc.Tool)).Append(" surrounded=").Append(cell.isSurrounded)
                            .Append(" pc=").Append(pc.pos);
                    }
                    return "ERROR walls left " + left + ", expected " + p[5] + why;
                }
                // mine|dx|dz|armed: start mining a wall of the site as a click would, with the hold key down (1) or up (0).
                case "mine": {
                    var target = At(p[1], p[2]);
                    if (!TaskMine.CanMine(target, pc.Tool)) return "ERROR cannot mine " + target + " with " + (pc.Tool != null ? pc.Tool.id : "nothing");
                    Repeat.ForceArmed = p.Length > 3 && p[3] == "1";
                    AM_Adv.actCount = 0;
                    var from = pc.pos.Copy();
                    var task = new TaskMine { pos = target };
                    pc.SetAIImmediate(task);
                    // The game ends an act at once when it finds no path. Report that as a failed step, not as a mod result.
                    if (!task.IsRunning) return "ERROR the game refused to mine " + target + " from " + from;
                    return "mining " + target + " from " + from + " armed=" + Repeat.ForceArmed;
                }
                // plants|dx|dz|width: a row of weeds next to the character.
                case "plants": {
                    var weed = EClass.sources.objs.rows.First(r => r.growth is GrowSystemWeed);
                    site = Near(p[1], p[2]);
                    plant = weed.id;
                    for (int x = 0; x < int.Parse(p[3]); x++) map.SetObj(site.x + x, site.z, weed.id, 1, 0);
                    return "plants " + p[3] + " of " + weed.GetName() + " at " + site;
                }
                // trees|dx|dz|width: a row of young trees next to the character, of two species in turn.
                case "trees": {
                    var kinds = EClass.sources.objs.rows.Where(r => r.growth != null && r.growth.GetType() == typeof(GrowSystemTree)).Take(2).ToList();
                    if (kinds.Count < 2) return "ERROR the game has fewer than two tree species";
                    site = Near(p[1], p[2]);
                    for (int x = 0; x < int.Parse(p[3]); x++) {
                        int cx = site.x + x;
                        if (map.cells[cx, site.z].HasBlock) map.SetBlock(cx, site.z);
                        map.SetObj(cx, site.z, kinds[x % 2].id, 1, 0);
                    }
                    return "trees " + p[3] + " of " + kinds[0].GetName() + " and " + kinds[1].GetName() + " at " + site;
                }
                // aim|dx: point at a tile of the site with the repeat armed, as the pointer and the hold key would. aim|off ends it.
                case "aim": {
                    if (p[1] == "off") { Preview.Forced = null; Repeat.ForceArmed = false; return "aim off"; }
                    Preview.Forced = new Point(site.x + int.Parse(p[1]), site.z);
                    Repeat.ForceArmed = true;
                    return "aiming at " + Preview.Forced;
                }
                // expect-objs|width|count: map objects of any kind still standing in the row of the site.
                case "expect-objs": {
                    int count = 0;
                    for (int x = 0; x < int.Parse(p[1]); x++) if (map.cells[site.x + x, site.z].HasObj) count++;
                    return count.ToString() == p[2] ? "ok " + count : "ERROR objects left " + count + ", expected " + p[2];
                }
                // expect-plants|width|count: plants of the site that are still standing.
                case "expect-plants": {
                    int count = 0;
                    for (int x = 0; x < int.Parse(p[1]); x++) if (map.cells[site.x + x, site.z].obj == plant) count++;
                    return count.ToString() == p[2] ? "ok " + count : "ERROR plants left " + count + ", expected " + p[2];
                }
                // harvest|dx|armed: start harvesting a plant of the site as a click would.
                case "harvest": {
                    var target = new Point(site.x + int.Parse(p[1]), site.z);
                    var task = TaskHarvest.TryGetAct(pc, target);
                    if (task == null) return "ERROR cannot harvest " + target + " with " + (pc.Tool != null ? pc.Tool.id : "nothing");
                    Repeat.ForceArmed = p.Length > 2 && p[2] == "1";
                    AM_Adv.actCount = 0;
                    pc.SetAIImmediate(task);
                    return "harvesting " + target.cell.GetObjName() + " at " + target + " armed=" + Repeat.ForceArmed;
                }
                // soil|dx|dz|width|depth|floor: clear a rectangle next to the character and lay a floor on it, such as soil or a plowed field.
                case "soil": {
                    // soil: ground a hoe can plow. field: ground that is already plowed.
                    var floor = p.Length > 5 && p[5] == "field" ? EClass.sources.floors.map[4]
                        : EClass.sources.floors.rows.First(r => r.id > 0 && r.tag.Contains("soil") && r.Category.id != "floor_field");
                    site = Near(p[1], p[2]);
                    for (int x = 0; x < int.Parse(p[3]); x++) for (int z = 0; z < int.Parse(p[4]); z++) {
                        int cx = site.x + x, cz = site.z + z;
                        if (map.cells[cx, cz].HasBlock) map.SetBlock(cx, cz);
                        if (map.cells[cx, cz].HasObj) map.SetObj(cx, cz, 0);
                        map.SetFloor(cx, cz, floor.DefaultMaterial.id, floor.id);
                        map.cells[cx, cz].isModified = false;
                    }
                    return "floor " + floor.alias + " " + p[3] + "x" + p[4] + " at " + site + " field=" + site.cell.IsFarmField;
                }
                // expect-fields|dx|dz|width|depth|count: plowed tiles in a rectangle of the site.
                case "expect-fields": {
                    int count = 0;
                    for (int x = 0; x < int.Parse(p[3]); x++) for (int z = 0; z < int.Parse(p[4]); z++)
                        if (map.cells[site.x + int.Parse(p[1]) + x, site.z + int.Parse(p[2]) + z].IsFarmField) count++;
                    return count.ToString() == p[5] ? "ok " + count : "ERROR fields " + count + ", expected " + p[5];
                }
                // expect-things|dx|dz|width|depth|thingId|count: things with this id lying or installed in a rectangle of the site.
                case "expect-things": {
                    int count = 0;
                    for (int x = 0; x < int.Parse(p[3]); x++) for (int z = 0; z < int.Parse(p[4]); z++) {
                        var things = map.cells[site.x + int.Parse(p[1]) + x, site.z + int.Parse(p[2]) + z].Things;
                        if (things != null) count += things.Count(t => t.id == p[5]);
                    }
                    return count.ToString() == p[6] ? "ok " + count : "ERROR things " + count + ", expected " + p[6];
                }
                // area|dx0|dz0|dx1|dz1: mark the corners of an area in the site, as the area key and two clicks do.
                case "area": {
                    Area.Begin(At(p[1], p[2]), true);
                    Area.Extend(At(p[3], p[4]));
                    return Area.Describe() + " / " + (Area.Status() ?? "(hidden)").Replace("\n", " / ");
                }
                // expect-area|targets|guarded
                case "expect-area": {
                    string state = Area.Describe();
                    string want = "targets=" + p[1] + " guarded=" + p[2];
                    return state.EndsWith(want) ? "ok " + state : "ERROR expected " + want + " in: " + state;
                }
                case "area-confirm": return Area.Confirm();
                case "area-cancel": Area.Cancel(); return "cancelled";
                // drop|dx|dz|thingId|count|rare: an item lying loose next to the character. rare makes it a legendary one.
                case "drop": {
                    var thing = ThingGen.Create(p[3]);
                    if (p.Length > 4) thing.SetNum(int.Parse(p[4]));
                    if (p.Length > 5 && p[5] == "rare") { thing.rarity = Rarity.Legendary; thing.c_IDTState = 0; }
                    EClass._zone.AddCard(thing, Near(p[1], p[2]));
                    return "dropped " + thing.id + " x" + thing.Num + " at " + thing.pos + " state=" + thing.placeState + " rarity=" + thing.rarity
                        + " overload=" + Carry.WouldOverload(thing);
                }
                // chest|dx|dz|thingId|lock: a container next to the character with one item in it.
                case "chest": {
                    var chest = ThingGen.Create("chest3");
                    chest.things.DestroyAll();
                    chest.AddThing(ThingGen.Create(p[3]));
                    chest.c_lockLv = p.Length > 4 ? int.Parse(p[4]) : 0;
                    EClass._zone.AddCard(chest, Near(p[1], p[2])).Install();
                    return "chest at " + chest.pos + " lock=" + chest.c_lockLv + " holds=" + chest.things.Count;
                }
                // hostile|dx|dz|charaId: a hostile creature next to the character.
                case "hostile": {
                    var foe = CharaGen.Create(p[3]);
                    EClass._zone.AddCard(foe, Near(p[1], p[2]));
                    foe.hostility = foe.c_originalHostility = Hostility.Enemy;
                    // A test creature falls to one hit, whatever the character of the save is like.
                    foe.hp = 1;
                    // aggro: it is after the character from the start, as one that has noticed the party is.
                    // strong, weak: its level is far above the character's, or 1.
                    string kind = p.Length > 4 ? p[4] : "";
                    if (kind == "aggro") foe.enemy = pc;
                    if (kind == "strong") { foe.SetLv(pc.LV * 2 + 10); foe.hp = 1; }
                    if (kind == "weak") { foe.SetLv(1); foe.hp = 1; }
                    foes.Add(foe);
                    return "hostile " + foe.Name + " at " + foe.pos + " hp=" + foe.hp + " lv=" + foe.LV + " (character " + pc.LV + ") aggro=" + (foe.enemy == pc);
                }
                // clear-hostiles: the creatures of the hostile step are gone.
                case "clear-hostiles": {
                    int gone = 0;
                    foreach (var foe in foes) if (foe != null && !foe.isDestroyed) { foe.Destroy(); gone++; }
                    foes.Clear();
                    return "removed " + gone;
                }
                // bag|0·1: close or open the character's bag, whose buttons the item-menu step needs.
                case "bag": {
                    bool open = p.Length < 2 || p[1] != "0";
                    if (EClass.ui.IsInventoryOpen != open) EClass.ui.ToggleInventory();
                    return "bag open=" + EClass.ui.IsInventoryOpen;
                }
                // expect-fights|minimum: fights that repeat and area jobs have started since the game started.
                case "expect-fights": return WorkJob.Fights >= int.Parse(p[1]) ? "ok " + WorkJob.Fights : "ERROR fights " + WorkJob.Fights + ", expected at least " + p[1];
                // have|thingId: how many the character carries. expect-have-max|thingId|maximum
                case "have": return Have(p[1]).ToString();
                case "expect-have-max": {
                    int have = Have(p[1]);
                    return have <= int.Parse(p[2]) ? "ok " + have : "ERROR has " + have + " of " + p[1] + ", expected at most " + p[2];
                }
                // expect-have|thingId|minimum
                case "expect-have": {
                    int have = Have(p[1]);
                    return have >= int.Parse(p[2]) ? "ok " + have : "ERROR has " + have + " of " + p[1] + ", expected at least " + p[2];
                }
                // fog|radius: forget the map beyond this distance, so there is something to explore on a map without fog.
                // fog|off: the whole map is seen again.
                case "fog": {
                    if (p[1] == "off") {
                        ExploreJob.ForceFog = false;
                        map.bounds.ForeachCell(cell => { cell.isSeen = true; });
                        return "fog off";
                    }
                    int radius = int.Parse(p[1]), outer = p.Length > 2 ? int.Parse(p[2]) : int.MaxValue, hidden = 0;
                    ExploreJob.ForceFog = true;
                    map.bounds.ForeachCell(cell => {
                        int gap = Mathf.Max(Mathf.Abs(cell.x - pc.pos.x), Mathf.Abs(cell.z - pc.pos.z));
                        if (gap <= radius || gap > outer) return;
                        cell.isSeen = false;
                        hidden++;
                    });
                    return "hidden " + hidden + " tiles";
                }
                // unseen: open tiles of the map the character has not seen.
                case "unseen": {
                    int count = 0;
                    map.bounds.ForeachCell(cell => { if (!cell.isSeen && !cell.blocked) count++; });
                    return count.ToString();
                }
                // away|0·1: let exploring treat the player's land as a place away from home, where containers, traps and shrines count.
                case "away": ExploreJob.ForceAway = p[1] == "1"; return "away=" + ExploreJob.ForceAway;
                // fit: full health, mana and stamina, no hunger and no sleepiness, so a scenario does not depend on the
                // state of the save. A sleepy character is not sent to rest, because the game would let it fall asleep.
                case "fit": {
                    pc.hp = pc.MaxHP;
                    pc.mana.value = pc.mana.max;
                    pc.stamina.value = pc.stamina.max;
                    pc.hunger.value = 30;
                    pc.sleepiness.value = 0;
                    return "hp=" + pc.hp + " mana=" + pc.mana.value + " stamina=" + pc.stamina.value + " hunger=" + pc.hunger.GetPhase()
                        + " sleepy=" + pc.sleepiness.GetPhase() + " can-sleep=" + pc.CanSleep() + " manabody=" + pc.Evalue(1421);
                }
                // tidy: exploring leaves alone everything that lies on the map of the save now, loose or in a container,
                // and does not stop at a locked container of the save, so a scenario only meets what it puts down itself.
                case "tidy": {
                    int marked = 0;
                    foreach (var thing in map.things) {
                        if (thing.placeState == PlaceState.roaming) { thing.ignoreAutoPick = true; marked++; }
                        foreach (var inside in thing.things) { inside.ignoreAutoPick = true; marked++; }
                        // A locked container of the save is not the one a scenario puts down.
                        if (thing.c_lockLv > 0) { ExploreJob.MarkNoted(thing.uid); marked++; }
                    }
                    return "left alone " + marked;
                }
                // hurt|percent: set the character's health to a share of its maximum.
                case "hurt": pc.hp = Mathf.Max(1, pc.MaxHP * int.Parse(p[1]) / 100); return "hp=" + pc.hp + "/" + pc.MaxHP;
                // drain|percent: set the character's mana to a share of its maximum.
                case "drain": pc.mana.value = pc.mana.max * int.Parse(p[1]) / 100; return "mana=" + pc.mana.value + "/" + pc.mana.max;
                // manabody|0·1: take the Mana Body feat away or give it, on the save copy of the test.
                case "manabody": pc.SetFeat(1421, int.Parse(p[1])); return "manabody=" + Safety.ManaBody() + " hp=" + pc.hp + "/" + pc.MaxHP + " mana=" + pc.mana.value + "/" + pc.mana.max;
                // expect-living|charaId|count: creatures with this id alive on the map.
                case "expect-living": {
                    int count = map.charas.Count(c => c.id == p[1] && !c.isDead);
                    return count.ToString() == p[2] ? "ok " + count : "ERROR living " + p[1] + " " + count + ", expected " + p[2];
                }
                case "explore": Explore.Toggle(); return State();
                case "explore-mode": Explore.CycleMode(); return "gather=" + Plugin.Instance.ExploreGather.Value + " mine=" + Plugin.Instance.ExploreMine.Value;
                case "pickup": Explore.TogglePickUp(); return "pickup=" + Plugin.Instance.ExplorePickUp.Value;
                case "stairs": Explore.WalkToStairs(p.Length < 2 || p[1] != "up"); return State();
                // system-menu: open the game's Esc menu and unfold Ham in it, or fail when the entry of the settings window is missing.
                case "system-menu": {
                    HotItemContext.Show("system", new Vector3(Screen.width * .5f, Screen.height * .5f, 0f));
                    var menu = EClass.ui.contextMenu.currentMenu;
                    if (!menu) return "ERROR the system menu did not open";
                    UIContextMenuPopper ham = null;
                    foreach (var popper in menu.GetComponentsInChildren<UIContextMenuPopper>(true))
                        if (popper.id == HamShared.HamMenu.Label && ReferenceEquals(popper.parent, menu)) ham = popper;
                    if (!ham) return "ERROR no " + HamShared.HamMenu.Label + " in the system menu";
                    ham.Pop();
                    var labels = new System.Collections.Generic.List<string>();
                    foreach (var item in ham.menu.GetComponentsInChildren<UIContextMenuItem>(true))
                        if (item.textName && item.textName.text != "") labels.Add(item.textName.text);
                    string door = HamShared.HamOptions.Caption();
                    if (labels.Count(label => label == door) != 1) return "ERROR " + HamShared.HamMenu.Label + " has no single entry " + door + ": " + string.Join(", ", labels.ToArray());
                    // The children of the submenu in their order, which is also the order they are drawn and hit in.
                    var order = new System.Collections.Generic.List<string>();
                    foreach (Transform child in ham.menu.transform)
                        order.Add(child.name + (child.gameObject.activeSelf ? "" : "(off)") + (child.tag == "Untagged" ? "" : "[" + child.tag + "]"));
                    return "system menu with " + HamShared.HamMenu.Label + " > " + string.Join(", ", labels.ToArray()) + " / children: " + string.Join(", ", order.ToArray());
                }
                // menu-click|text: after system-menu, press the entry under Ham whose label starts with the text.
                case "menu-click": {
                    var root = EClass.ui.contextMenu.currentMenu;
                    if (!root) return "ERROR no menu is open";
                    var menus = new System.Collections.Generic.List<UIContextMenu> { root };
                    for (int i = 0; i < menus.Count; i++)
                        foreach (var popper in menus[i].GetComponentsInChildren<UIContextMenuPopper>(true))
                            if (popper.menu && !menus.Contains(popper.menu)) menus.Add(popper.menu);
                    foreach (var menu in menus)
                        foreach (var item in menu.GetComponentsInChildren<UIContextMenuItem>(true)) {
                            if (!item.textName || !item.button || !item.textName.text.StartsWith(p[1])) continue;
                            string label = item.textName.text;
                            // The step stands for a click of the player, so a pointer has to reach the entry.
                            string over = Covered(item.transform as RectTransform);
                            if (over != null) return "ERROR a pointer does not reach " + label + ": it hits " + over;
                            item.button.onClick.Invoke();
                            return "clicked " + label + " / " + UiState();
                        }
                    return "ERROR no menu entry starts with " + p[1];
                }
                // menu-pop|label: after system-menu, unfold the submenu with this label, such as another Ham mod's.
                case "menu-pop": {
                    var root = EClass.ui.contextMenu.currentMenu;
                    if (!root) return "ERROR no menu is open";
                    var menus = new System.Collections.Generic.List<UIContextMenu> { root };
                    for (int i = 0; i < menus.Count; i++)
                        foreach (var popper in menus[i].GetComponentsInChildren<UIContextMenuPopper>(true)) {
                            if (popper.id == p[1]) {
                                popper.Pop();
                                return "unfolded " + p[1] + ", entries=" + popper.menu.GetComponentsInChildren<UIContextMenuItem>(true).Length;
                            }
                            if (popper.menu && !menus.Contains(popper.menu)) menus.Add(popper.menu);
                        }
                    return "ERROR no submenu " + p[1];
                }
                // expect-ui|text: the line about the open menu and the top window must contain the text.
                case "expect-ui": {
                    string ui = UiState();
                    return ui.Contains(p[1]) ? "ok " + ui : "ERROR expected " + p[1] + " in: " + ui;
                }
                // held|LeftShift,LeftControl or held|off: modifiers taken as held, which a test window cannot be sent.
                case "held": {
                    HamShared.HamKeys.TestHeld = p.Length < 2 || p[1] == "off" ? null
                        : p[1].Split(',').Select(name => (KeyCode)System.Enum.Parse(typeof(KeyCode), name)).ToArray();
                    return "held=" + (HamShared.HamKeys.TestHeld == null ? "off" : p[1]);
                }
                // tap|LeftShift: a key pressed and released while the key dialog waits.
                case "tap": {
                    var key = (KeyCode)System.Enum.Parse(typeof(KeyCode), p[1]);
                    if (!HamShared.HamKeyDialog.Pressed(key)) HamShared.HamKeyDialog.Released(key);
                    return "tapped " + key + " / " + UiState();
                }
                case "keys": return Settings.KeyHelp().Replace("\n", " / ").Replace("\r", "");
                // expect-keys|text: the key guide must contain the text.
                case "expect-keys": {
                    string keys = Settings.KeyHelp().Replace("\n", " / ").Replace("\r", "");
                    return keys.Contains(p[1]) ? "ok " + keys : "ERROR expected " + p[1] + " in: " + keys;
                }
                // growth|dx|dz: the growth text for a tile of the site.
                case "growth": return Farming.Growth(At(p[1], p[2]).cell) ?? "(none)";
                case "hooks": return Plugin.HookFailures.Count == 0 ? "ok all hooks applied" : "ERROR failed hooks: " + string.Join(", ", Plugin.HookFailures.ToArray());
                case "disarm": Repeat.ForceArmed = false; return "disarmed";
                // scripted: the real keyboard and pointer of the machine no longer stop a job. For unattended runs only.
                case "scripted": Safety.Scripted = p.Length < 2 || p[1] != "0"; return "scripted=" + Safety.Scripted;
                case "stop": Safety.ForceStop = Auto.Active != null; return Safety.ForceStop ? "stop requested" : "ERROR no job is running";
                // config|name|value: a setting by its key in the config file, or one of the short names of the first scenario.
                case "config": {
                    var plugin = Plugin.Instance;
                    switch (p[1]) {
                        case "range": plugin.Range.Value = int.Parse(p[2]); return "range=" + p[2];
                        case "stamina": plugin.StopStaminaPercent.Value = int.Parse(p[2]); return "stamina=" + p[2];
                        case "protect": plugin.ProtectOwned.Value = p[2] == "1"; return "protect=" + p[2];
                        case "danger": plugin.StopOnDanger.Value = p[2] == "1"; return "danger=" + p[2];
                    }
                    foreach (var definition in plugin.Config.Keys) {
                        if (definition.Key != p[1] && definition.Section + "." + definition.Key != p[1]) continue;
                        plugin.Config[definition].SetSerializedValue(p[2]);
                        return definition.Section + "." + definition.Key + "=" + plugin.Config[definition].GetSerializedValue();
                    }
                    return "ERROR unknown setting " + p[1];
                }
                // expect-config|Section.Key|value: the setting must have this value, written as the config file writes it.
                case "expect-config": {
                    var plugin = Plugin.Instance;
                    foreach (var definition in plugin.Config.Keys) {
                        if (definition.Key != p[1] && definition.Section + "." + definition.Key != p[1]) continue;
                        string value = plugin.Config[definition].GetSerializedValue();
                        string name = definition.Section + "." + definition.Key;
                        return value == p[2] ? "ok " + name + "=" + value : "ERROR " + name + "=" + value + ", expected " + p[2];
                    }
                    return "ERROR unknown setting " + p[1];
                }
                case "state": return State();
                // expect|text: the state line must contain the text.
                case "expect": {
                    string state = State();
                    return state.Contains(p[1]) ? "ok " + state : "ERROR expected " + p[1] + " in: " + state;
                }
                // expect-status|text: the status line on screen must contain the text.
                case "expect-status": {
                    string status = Indicator.Current ?? "(hidden)";
                    return status.Contains(p[1]) ? "ok " + status.Replace("\n", " / ") : "ERROR expected " + p[1] + " in: " + status.Replace("\n", " / ");
                }
                case "status": return (Indicator.Current ?? "(hidden)").Replace("\n", " / ");
                // said: the last line the character said in its speech bubble, how many it has said, and the lines before.
                // expect-said|text: the last line must contain the text. expect-said|text|recent: one of the last six lines.
                case "said": return Said() + "  recent: " + Speech.History;
                case "expect-said": {
                    bool recent = p.Length > 2 && p[2] == "recent";
                    string said = recent ? Speech.History : Said();
                    return said.Contains(p[1]) ? "ok " + said : "ERROR expected " + p[1] + " in: " + said;
                }
                // balloon|0 or balloon|1: the game's speech balloon setting, which picks the bubble colors. Changes the copied config only.
                case "balloon": EClass.core.config.ui.balloonBG = p[1] == "1"; return "balloonBG=" + EClass.core.config.ui.balloonBG;
                // summary, expect-summary|text: the line the last job left when it stopped, which the screen shows for a few seconds.
                case "summary": return Auto.LastSummary ?? "(none)";
                case "expect-summary": {
                    string summary = Auto.LastSummary ?? "(none)";
                    return summary.Contains(p[1]) ? "ok " + summary : "ERROR expected " + p[1] + " in: " + summary;
                }
            }
            return "ERROR unknown step " + p[0];
        }

        static string Said() {
            if (Speech.Last == null) return "(nothing)";
            return Speech.Last.Replace("\n", " / ") + "  (" + Speech.Said + " said, " + (Time.unscaledTime - Speech.LastTime).ToString("0.0") + "s ago)";
        }

        static int Have(string id) {
            int count = 0;
            EClass.pc.things.Foreach(t => { if (t.id == id) count += t.Num; }, true);
            return count;
        }

        // Whether a context menu is open, the window on top, and whether the key dialog is waiting.
        // What a pointer over the middle of this rectangle hits instead of it, or null when it hits
        // the rectangle. The harness cannot move the real pointer, so the event system is asked
        // directly, as it is for a hover and a click.
        static string Covered(RectTransform rect) {
            var events = UnityEngine.EventSystems.EventSystem.current;
            if (!rect || !events) return "no event system";
            var canvas = rect.GetComponentInParent<Canvas>();
            if (canvas) canvas = canvas.rootCanvas;
            Camera camera = canvas && canvas.renderMode != RenderMode.ScreenSpaceOverlay ? canvas.worldCamera : null;
            var corners = new Vector3[4];
            rect.GetWorldCorners(corners);
            Vector2 point = RectTransformUtility.WorldToScreenPoint(camera, (corners[0] + corners[2]) * .5f);
            var hits = new System.Collections.Generic.List<UnityEngine.EventSystems.RaycastResult>();
            events.RaycastAll(new UnityEngine.EventSystems.PointerEventData(events) { position = point }, hits);
            if (hits.Count == 0) return "nothing at " + point;
            var hit = hits[0].gameObject.transform;
            if (hit.IsChildOf(rect)) return null;
            string path = hit.name;
            for (var at = hit.parent; at && path.Length < 160; at = at.parent) path = at.name + "/" + path;
            return path + " (sibling " + hit.GetSiblingIndex() + ", tag " + hit.tag + ")";
        }

        static string UiState() {
            var menu = EClass.ui.contextMenu.currentMenu;
            var top = EClass.ui.GetTopLayer();
            return "menu=" + (menu && menu.gameObject.activeInHierarchy ? "open" : "closed") + " top=" + (top ? top.GetType().Name : "none")
                + " key-dialog=" + (HamShared.HamKeyDialog.Busy ? "open" : "closed");
        }

        static string State() {
            var job = Auto.Active;
            var pc = EClass.pc;
            string ai = pc.ai == null ? "none" : pc.ai.GetType().Name + (pc.ai.IsRunning ? "" : "(ended)");
            string tail = " ai=" + ai + " hp=" + pc.hp + " stamina=" + pc.stamina.value + " pos=" + pc.pos + " frame=" + Time.frameCount;
            var work = job as WorkJob;
            if (work != null) return "running " + (work.IsArea ? "area" : "repeat") + " done=" + work.Done + " misses=" + work.Misses + " target=" + work.Target + tail;
            var fishing = job as FishJob;
            if (fishing != null) return "running fishing step=" + fishing.Step + " quiet=" + fishing.Quiet + tail;
            if (job is AnimalJob) return "running animals done=" + job.Done + tail;
            if (job is WatchJob) return "running watch" + tail;
            var explore = job as ExploreJob;
            if (explore != null) return "running explore picked=" + explore.Picked + " opened=" + explore.Opened + " done=" + explore.Done + " step=" + explore.Doing + tail;
            return "idle last=" + (Auto.LastStop ?? "none") + tail;
        }
    }
}
