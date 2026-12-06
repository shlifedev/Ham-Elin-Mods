using System;
using System.Collections.Generic;
using System.Linq;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        WeakReference ctLastCraft, ctLastCrafter;
        Dictionary<string, long> ctBeforeCraft;
        string ctCraftName;

        void RegisterContentCraft()
        {
            const string craft = "content.craft", data = "content.database";
            Page("콘텐츠", craft, "레시피·실제 제작", "게임의 제작창에서 재료를 선택하고 제작 행동을 시작합니다. 제작이 끝나면 가방의 변화를 확인할 수 있습니다.", CtSelection);
            Page("콘텐츠", data, "원본 데이터 검색", "입력칸의 목록에서 이름이나 ID를 검색한 뒤 원본 데이터의 세부 내용을 확인하세요.");
            Cmd(craft, "ct.recipe.inspect", "재료·기술 조회", "필요한 재료, 주변 재고, 제작 도구와 습득 레벨을 확인합니다.", false, a =>
            {
                var src = CtRecipe(a[0]); var r = Recipe.Create(src); r.BuildIngredientList();
                int level; EClass.player.recipes.knownRecipes.TryGetValue(src.id, out level);
                var skill = src.GetReqSkill();
                return src.Name + " [" + src.id + "] · " + src.NameFactory + " · 습득 Lv." + level + "\n요구 기술 " + skill.Name + " " + skill.Value + " · 보유 " + EClass.pc.Evalue(skill.id) +
                    "\n" + CtRows(r.ingredients.Select(i => (i.optional ? "선택 " : "필수 ") + i.GetName() + " × " + i.req + " · 주변 재고 " + EClass._map.Stocked.ListThingStack(i, StockSearchMode.AroundPC).count));
            }, CtRecipeArg());
            Cmd(craft, "ct.recipe.learn", "레시피 학습", "처음이면 해금하고 이미 알고 있으면 숙련 레벨을 한 단계 올립니다.", true, a =>
            {
                var src = CtRecipe(a[0]); int before; EClass.player.recipes.knownRecipes.TryGetValue(src.id, out before);
                EClass.player.recipes.Add(src.id);
                return src.Name + " · 레시피 Lv." + before + " → " + EClass.player.recipes.knownRecipes[src.id];
            }, CtRecipeArg());
            Cmd(craft, "ct.recipe.start", "재료를 사용해 제작", "습득한 레시피와 게임이 고른 재료로 제작합니다. 맨손 레시피는 작업대를 비우고, 작업대 제작은 인접한 작업대나 소지한 제작 도구를 선택하세요.", true, CtStartCraft,
                CtRecipeArg(), new Arg("제작 횟수", "1"), new Arg("작업대·도구 UID", "", "비우면 선택한 작업대 또는 맨손", "ct.stations"));
            Cmd(craft, "ct.recipe.result", "마지막 제작 관찰", "제작 시작 시점과 현재 가방을 비교합니다. 그동안 주운 물건이나 사용한 재료도 차이에 포함됩니다.", false, a =>
            {
                if (ctLastCrafter == null || ctLastCrafter.Target != EClass.pc || ctBeforeCraft == null) throw CtError("이 플레이어로 시작한 제작 기록이 없습니다.");
                var action = ctLastCraft.Target as AI_UseCrafter;
                var now = CtBagCounts(); var ids = ctBeforeCraft.Keys.Union(now.Keys).OrderBy(x => x);
                var changes = new List<string>();
                foreach (var id in ids)
                {
                    long old, current; ctBeforeCraft.TryGetValue(id, out old); now.TryGetValue(id, out current);
                    if (old != current) changes.Add(EClass.sources.things.map[id].GetName() + " [" + id + "] · " + old + " → " + current);
                }
                var state = action != null && EClass.pc.ai == action && action.IsRunning ? "진행 중" :
                    action != null && action.status == AIAct.Status.Fail ? "중단됨" : "현재 제작 행동 종료";
                return ctCraftName + " · " + state + "\n" + (changes.Count == 0 ? "가방 수량 변화 없음" : CtRows(changes));
            });
            Cmd(data, "ct.db.thing", "아이템 원본 조회", "분류, 기본 무게, 레벨과 제작 구성 요소를 확인합니다.", false, a =>
            {
                SourceThing.Row r; if (!EClass.sources.things.map.TryGetValue(a[0], out r)) throw CtError("아이템을 선택하세요.");
                return r.GetName() + " [" + r.id + "] · " + r.Category.GetName() + " · Lv." + r.LV + "\n기본 무게 " + r.weight + " · 태그 " + CtJoin(r.tag) + "\n제작 구성 " + CtJoin(r.components) + "\n" + r.GetDetail();
            }, new Arg("아이템", "log", "", "ct.things"));
            Cmd(data, "ct.db.actor", "인물 원본 조회", "종족, 직업, 전술과 기본 전투 행동을 확인합니다.", false, a =>
            {
                SourceChara.Row r; if (!EClass.sources.charas.map.TryGetValue(a[0], out r)) throw CtError("인물 원본을 선택하세요.");
                return r.GetName() + " [" + r.id + "] · Lv." + r.LV + "\n종족 " + r.race + " · 직업 " + r.job + " · 전술 " + r.tactics + "\n전투 행동 " + CtJoin(r.actCombat) + "\n" + r.GetDetail();
            }, new Arg("인물 원본", "putty", "", "ct.charas"));
            Cmd(data, "ct.db.element", "능력·특성 원본 조회", "ID, 내부 분류, 대상과 설명을 확인합니다.", false, a =>
            {
                var r = CtElement(a[0]); return r.GetName() + " [" + r.alias + " / " + r.id + "]\n" + r.group + " · " + r.category + " · " + r.categorySub +
                    "\n대상 " + r.target + " · 재사용 " + r.cooldown + "턴 · 태그 " + CtJoin(r.tag) + "\n" + r.GetText("detail");
            }, new Arg("능력·특성", "STR", "", "ct.elements"));
            Cmd(data, "ct.db.material", "재질 원본 조회", "경도, 무게·가치 보정과 대표 자원을 확인합니다.", false, a =>
            {
                SourceMaterial.Row r; if (!EClass.sources.materials.alias.TryGetValue(a[0], out r)) throw CtError("재질을 선택하세요.");
                return r.GetName() + " [" + r.alias + " / " + r.id + "] · " + r.category + "\n경도 " + r.hardness + " · 무게 보정 " + r.weight + " · 가치 보정 " + r.value + "\n원재료 " + r.thing + " · 태그 " + CtJoin(r.tag);
            }, new Arg("재질", "iron", "", "ct.materials"));
        }

        static string CtJoin(string[] values) { return values == null || values.Length == 0 ? "없음" : string.Join(", ", values); }

        static RecipeSource CtRecipe(string id)
        {
            RecipeManager.BuildList();
            RecipeSource r;
            if (!RecipeManager.dict.TryGetValue(id, out r) || r.isChara || !r.ShouldList() || !r.IsCraftable()) throw CtError("제작 가능한 레시피를 선택하세요.");
            return r;
        }

        static Dictionary<string, long> CtBagCounts()
        {
            return EClass.pc.things.List(t => true).GroupBy(t => t.id).ToDictionary(g => g.Key, g => g.Sum(t => (long)t.Num));
        }

        string CtStartCraft(string[] a)
        {
            var src = CtRecipe(a[0]); int num = CtInt(a[1], "횟수", 1, 999);
            if (EClass._zone.IsRegion || !EClass.player.waitingInput || !EClass.pc.HasNoGoal) throw CtError("지역 안에서 플레이어가 행동을 마칠 때까지 기다리세요.");
            Thing station = null;
            if (!string.IsNullOrWhiteSpace(a[2])) station = CtItem(a[2]);
            else if (!src.IsQuickCraft) station = TargetCard as Thing;
            if (station != null)
            {
                var factory = station.trait as TraitFactory;
                if (factory == null || !factory.Contains(src)) throw CtError("이 레시피를 제작할 수 있는 작업대를 선택하세요.");
                if (!(station.ExistsOnMap && EClass.pc.Dist(station) <= 1) && !(station.GetRootCard() == EClass.pc && factory.CanUseFromInventory))
                    throw CtError("작업대 옆으로 이동하거나 소지한 제작 도구를 선택하세요.");
            }
            if (!EClass.player.recipes.ListSources(station).Contains(src)) throw CtError("이 작업 환경에서 사용할 수 없는 레시피입니다. 습득 여부와 작업대를 확인하세요.");
            var ui = LayerCraft.Instance;
            if (ui && ui.factory != station) throw CtError("열려 있는 다른 제작창을 먼저 닫으세요.");
            if (!ui) { ui = EClass.ui.AddLayer<LayerCraft>(); ui.SetFactory(station); }
            var recipe = ui.list.objects.OfType<Recipe>().FirstOrDefault(r => r.id == src.id && r.idSkin == 0);
            if (recipe == null) throw CtError("제작창의 전체 목록에서 레시피를 찾을 수 없습니다.");
            if (recipe.ingredients.Count == 0) recipe.BuildIngredientList();
            ui.recipe = recipe;
            ui.RefreshRecipe(true);
            foreach (var ing in recipe.ingredients)
                if (!ing.optional && (ing.thing == null || ing.thing.isDestroyed)) throw CtError(ing.GetName() + " 재료가 부족합니다. 제작창에서 재료를 확인하세요.");
            var used = recipe.ingredients.Where(i => i.thing != null).GroupBy(i => i.thing);
            foreach (var g in used)
                if (g.Sum(i => (long)i.req) * num > g.Key.Num) throw CtError(CtStack(g.Key) + " · 제작에 필요한 수량이 부족합니다.");
            if (num > recipe.GetMaxCount()) throw CtError("선택한 재료로 만들 수 있는 횟수는 " + recipe.GetMaxCount() + "회입니다.");
            ui.inputNum.Num = num;
            if (ui.inputNum.Num != num) throw CtError("제작창에서 입력한 횟수를 사용할 수 없습니다.");
            var baseline = CtBagCounts();
            ui.OnClickCraft();
            var ai = EClass.pc.ai as AI_UseCrafter;
            if (ai == null || ai.recipe != recipe) throw CtError("제작 행동이 시작되지 않았습니다. 재료 선택을 확인하세요.");
            ctBeforeCraft = baseline;
            ctLastCrafter = new WeakReference(EClass.pc);
            ctLastCraft = new WeakReference(ai);
            ctCraftName = src.Name;
            return ctCraftName + " × " + ai.num + " 제작 시작 · " + src.NameFactory + " · 완료 후 ‘마지막 제작 관찰’에서 확인하세요.";
        }
    }
}
