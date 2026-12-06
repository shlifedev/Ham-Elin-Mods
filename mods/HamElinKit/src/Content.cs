using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        void RegisterContent()
        {
            Catalog("ct.things", () => EClass.sources.things.rows.Select(r => new Choice(r.id, r.GetName(), r.category + " · Lv." + r.LV)));
            Catalog("ct.charas", () => EClass.sources.charas.rows.Select(r => new Choice(r.id, r.GetName(), r.race + " · " + r.job + " · Lv." + r.LV)));
            Catalog("ct.materials", () => EClass.sources.materials.rows.Select(r => new Choice(r.alias, r.GetName(), r.category + " · 경도 " + r.hardness)));
            Catalog("ct.elements", () => CtElements(r => true));
            Catalog("ct.feats", () => CtElements(r => r.category == "feat"));
            Catalog("ct.acts", () => CtElements(CtIsAct));
            Catalog("ct.spells", () => CtElements(CtIsSpell));
            Catalog("ct.resists", () => CtElements(CtDamageType));
            Catalog("ct.stats", () => EClass.sources.stats.rows.Where(CtIsCondition).Select(r => new Choice(r.alias, r.GetName(), r.group + " · " + r.id)));
            Catalog("ct.races", () => EClass.sources.races.rows.Select(r => new Choice(r.id, r.GetName())));
            Catalog("ct.jobs", () => EClass.sources.jobs.rows.Select(r => new Choice(r.id, r.GetName())));
            Catalog("ct.recipes", () => CtRecipes().Select(r => new Choice(r.id, r.Name, r.NameFactory + " · Lv." + r.row.LV)));
            Catalog("ct.items", () => new[] { new Choice("target", "현재 선택한 물건") }.Concat(CtItems().Select(t => new Choice(t.uid.ToString(), t.Name, CtPlace(t) + " · " + t.id))));
            Catalog("ct.actors", CtActorChoices);
            Catalog("ct.castTargets", () => new[] { new Choice("point", "선택한 지도 좌표") }.Concat(CtActorChoices()));
            Catalog("ct.owners", CtOwnerChoices);
            Catalog("ct.dest", () => new[] { new Choice("ground", "선택한 좌표의 바닥") }.Concat(CtOwnerChoices()));
            Catalog("ct.stations", () => CtItems().Where(t => t.trait is TraitFactory).Select(t => new Choice(t.uid.ToString(), t.Name, CtPlace(t))));
            Catalog("ct.bless", () => new[] { new Choice("1", "축복"), new Choice("0", "일반"), new Choice("-1", "저주"), new Choice("-2", "타락") });
            Catalog("ct.hostility", () => new[] { new Choice("1", "적대"), new Choice("3", "중립"), new Choice("5", "우호"), new Choice("8", "동맹") });
            RegisterContentItems();
            RegisterContentActors();
            RegisterContentCombat();
            RegisterContentCraft();
        }

        static IEnumerable<Choice> CtElements(Func<SourceElement.Row, bool> filter)
        {
            return EClass.sources.elements.rows.Where(filter).Select(r => new Choice(r.alias, r.GetName(), r.group + " · " + r.id));
        }

        static bool CtIsAct(SourceElement.Row row)
        {
            return (row.group == "ABILITY" || row.group == "SPELL") && row.aliasRef != "mold";
        }

        static bool CtIsSpell(SourceElement.Row row)
        {
            return CtIsAct(row) && ACT.dict.TryGetValue(row.alias, out var act) && act is Spell;
        }

        static bool CtIsCondition(SourceStat.Row row)
        {
            return !string.IsNullOrEmpty(row.group) && row.group != "Stats"
                && typeof(Condition).IsAssignableFrom(typeof(Condition).Assembly.GetType(string.IsNullOrEmpty(row.type) ? row.alias : row.type));
        }

        static IEnumerable<RecipeSource> CtRecipes()
        {
            RecipeManager.BuildList();
            return RecipeManager.list.Where(r => !r.isChara && r.ShouldList() && r.IsCraftable());
        }

        IEnumerable<Chara> CtActors()
        {
            if (!WorldReady) return Enumerable.Empty<Chara>();
            return EClass._map.charas.Where(c => c != null && c.IsAliveInCurrentZone);
        }

        // Limit the live item picker to the inventories and tile currently under inspection.
        IEnumerable<Thing> CtItems()
        {
            if (!WorldReady) yield break;
            var seen = new HashSet<int>();
            var pending = new Stack<Thing>(EClass.pc.things);
            var chosen = TargetCard;
            if (chosen != null && !chosen.isDestroyed)
            {
                if (chosen is Thing) pending.Push((Thing)chosen);
                else foreach (var child in chosen.things) pending.Push(child);
            }
            var point = TargetPoint;
            if (point != null && point.IsInBounds && point.Things != null)
                foreach (var thing in point.Things) pending.Push(thing);
            while (pending.Count != 0)
            {
                var thing = pending.Pop();
                if (thing == null || thing.isDestroyed || !seen.Add(thing.uid)) continue;
                yield return thing;
                foreach (var child in thing.things) pending.Push(child);
            }
        }

        IEnumerable<Card> CtOwners()
        {
            return CtActors().Cast<Card>().Concat(CtItems().Where(t => t.IsContainer));
        }

        IEnumerable<Choice> CtActorChoices()
        {
            yield return new Choice("pc", "플레이어");
            yield return new Choice("target", "현재 선택한 인물");
            foreach (var c in CtActors().Where(c => !c.IsPC))
                yield return new Choice(c.uid.ToString(), c.Name, c.id + " · " + CtPosition(c.pos));
        }

        IEnumerable<Choice> CtOwnerChoices()
        {
            yield return new Choice("pc", "플레이어 가방");
            yield return new Choice("target", "현재 선택한 인물·보관함");
            foreach (var c in CtOwners().Where(c => !c.IsPC))
                yield return new Choice(c.uid.ToString(), c.Name, c.id + " · " + CtPlace(c));
        }

        static string CtPosition(Point p) { return "(" + p.x + ", " + p.z + ")"; }
        static string CtPlace(Card card)
        {
            var parent = card.parent as Card;
            return parent != null ? parent.NameSimple + " #" + parent.uid : CtPosition(card.pos);
        }

        static Arg CtActorArg(string label = "인물", string value = "target")
        {
            return new Arg(label, value, "pc = 플레이어 · target = 선택한 인물 · 목록에서 UID 선택", "ct.actors");
        }

        static Arg CtItemArg() { return new Arg("물건", "target", "선택한 물건 또는 목록의 UID", "ct.items"); }
        static Arg CtActArg() { return new Arg("주문·기술", "", "이름이나 ID로 검색", "ct.acts"); }
        static Arg CtRecipeArg() { return new Arg("레시피", "workbench", "결과물 이름이나 ID로 검색", "ct.recipes"); }

        static InvalidOperationException CtError(string s) { return new InvalidOperationException(s); }
        static int CtInt(string s, string label, int min, int max)
        {
            int n;
            if (!int.TryParse(s, NumberStyles.Integer, CultureInfo.InvariantCulture, out n) || n < min || n > max)
                throw CtError(label + "에 " + min + "부터 " + max + " 사이의 정수를 입력하세요.");
            return n;
        }

        Chara CtActor(string key)
        {
            if (key == "pc") return EClass.pc;
            var c = key == "target" ? TargetCard as Chara : CtActors().FirstOrDefault(x => x.uid.ToString() == key);
            if (c == null || !c.IsAliveInCurrentZone) throw CtError("현재 지역의 인물을 선택하세요.");
            return c;
        }

        Thing CtItem(string key)
        {
            var t = key == "target" ? TargetCard as Thing : CtItems().FirstOrDefault(x => x.uid.ToString() == key);
            if (t == null || t.isDestroyed) throw CtError("플레이어 가방이나 선택한 대상·좌표에서 물건을 선택하세요.");
            return t;
        }

        Card CtOwner(string key)
        {
            if (key == "pc") return EClass.pc;
            var c = key == "target" ? TargetCard : CtOwners().FirstOrDefault(x => x.uid.ToString() == key);
            if (c == null || c.isDestroyed || (!(c is Chara) && !c.IsContainer)) throw CtError("인물이나 보관함을 선택하세요.");
            return c;
        }

        static SourceElement.Row CtElement(string key)
        {
            SourceElement.Row r;
            int id;
            if (EClass.sources.elements.alias.TryGetValue(key, out r) ||
                (int.TryParse(key, out id) && EClass.sources.elements.map.TryGetValue(id, out r))) return r;
            throw CtError("등록된 능력 또는 특성 ID를 선택하세요.");
        }

        static string CtLabel(Card c) { return c.NameSimple + " #" + c.uid; }
        static string CtStack(Thing t) { return CtLabel(t) + " × " + t.Num; }
        static string CtHealth(Chara c) { return c.hp + "/" + c.MaxHP + (c.isDead ? " (사망)" : ""); }
        static string CtRows(IEnumerable<string> rows)
        {
            var page = rows.Take(41).ToArray();
            return page.Length == 0 ? "해당 항목이 없습니다." : string.Join("\n", page.Take(40).ToArray()) + (page.Length > 40 ? "\n… 처음 40개 표시" : "");
        }

        void CtSelection()
        {
            if (!WorldReady) return;
            var c = TargetCard;
            GUILayout.Label(KitText.Display("선택 좌표 " + CtPosition(TargetPoint) + (c == null ? "   ·   대상 없음" : "   ·   " + CtLabel(c) + " [" + c.id + "]")));
        }
    }
}
