using System;
using System.Linq;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        void RegisterContentActors()
        {
            const string people = "content.actors", states = "content.states", social = "content.social";
            Page("인물", people, "인물 생성·성장", "현재 지역의 인물을 이름이나 UID로 찾아 레벨, 종족, 직업을 편집합니다.", CtSelection);
            Page("인물", states, "특성·상태 효과", "특성 레벨, 효과의 강도와 지속 값을 확인하고 편집합니다.", CtSelection);
            Page("인물", social, "행동 AI·관계", "이동과 교전 목표를 지정하고 플레이어와의 관계를 시험합니다.", CtSelection);

            Cmd(people, "ct.actor.create", "인물 소환", "선택 좌표와 가장 가까운 빈 칸에 배치합니다.", true, a =>
            {
                if (!EClass.sources.charas.map.ContainsKey(a[0])) throw CtError("인물 원본을 선택하세요.");
                int lv = CtInt(a[1], "생성 레벨", 1, 1000);
                Point p = TargetPoint.GetNearestPoint(false, false, false);
                if (!p.IsInBounds || p.IsBlocked || p.HasChara || p.Installed != null) throw CtError("배치 가능한 빈 칸이 없습니다.");
                var c = CharaGen.Create(a[0], lv); EClass._zone.AddCard(c, p);
                return CtLabel(c) + " 소환 · Lv." + c.LV + " · " + CtPosition(c.pos);
            }, new Arg("인물 원본", "putty", "", "ct.charas"), new Arg("생성 레벨", "1", "생성 결과는 원본의 레벨 규칙을 따릅니다."));
            Cmd(people, "ct.actor.list", "주변 인물", "플레이어와 가까운 순으로 인물과 좌표를 표시합니다.", false, a =>
            {
                int radius = CtInt(a[0], "반경", 0, 500);
                return CtRows(CtActors().Where(c => c.Dist(EClass.pc) <= radius).OrderBy(c => c.Dist(EClass.pc)).Select(c => CtLabel(c) + " · " + CtPosition(c.pos) + " · HP " + CtHealth(c)));
            }, new Arg("반경(칸)", "8"));
            Cmd(people, "ct.actor.inspect", "인물 상세", "생명력, 자원, 성장 정보와 현재 행동을 조회합니다.", false, a =>
            {
                var c = CtActor(a[0]);
                return CtLabel(c) + " [" + c.id + "] · " + CtPosition(c.pos) + "\nLv." + c.LV + " · " + c.race.GetName() + " · " + c.job.GetName() +
                    "\nHP " + CtHealth(c) + " · MP " + c.mana.value + "/" + c.mana.max + " · 스태미나 " + c.stamina.value + "/" + c.stamina.max +
                    "\n행동 " + c.ai.GetType().Name + " · 전술 " + c.tactics.source.GetName() + " · 소지품 " + c.things.Count + "묶음";
            }, CtActorArg());
            Cmd(people, "ct.actor.level", "레벨 설정", "게임의 레벨 변경 처리를 적용합니다.", true, a =>
            {
                var c = CtActor(a[0]); int old = c.LV; c.SetLv(CtInt(a[1], "레벨", 1, 1000)); c.Refresh();
                return CtLabel(c) + " · Lv." + old + " → " + c.LV;
            }, CtActorArg(), new Arg("새 레벨", "10"));
            Cmd(people, "ct.actor.job", "직업 변경", "기존 직업 보정을 제거하고 새 직업을 적용합니다.", true, a =>
            {
                var c = CtActor(a[0]); if (!EClass.sources.jobs.map.ContainsKey(a[1])) throw CtError("직업을 선택하세요.");
                string old = c.job.GetName(); if (c.job.id != a[1]) { c.ChangeJob(a[1]); c.Refresh(); }
                return CtLabel(c) + " · " + old + " → " + c.job.GetName();
            }, CtActorArg(), new Arg("새 직업", "", "", "ct.jobs"));
            Cmd(people, "ct.actor.race", "종족 변경", "신체 부위와 종족 보정을 다시 적용합니다.", true, a =>
            {
                var c = CtActor(a[0]); if (!EClass.sources.races.map.ContainsKey(a[1])) throw CtError("종족을 선택하세요.");
                string old = c.race.GetName(); if (c.race.id != a[1]) { CtChangeRace(c, a[1]); c.Refresh(); }
                return CtLabel(c) + " · " + old + " → " + c.race.GetName();
            }, CtActorArg(), new Arg("새 종족", "", "", "ct.races"));
            Cmd(people, "ct.actor.heal", "완전 회복", "HP, MP, 스태미나를 채우고 게임의 완전 회복 효과를 적용합니다.", true, a =>
            {
                var c = CtActor(a[0]); var hp = CtHealth(c); c.HealAll();
                return CtLabel(c) + " · HP " + hp + " → " + CtHealth(c) + " · MP " + c.mana.value + " · 스태미나 " + c.stamina.value;
            }, CtActorArg("회복 대상", "pc"));
            Cmd(people, "ct.actor.attribute", "능력치·기술 기본값 설정", "경험치와 잠재력을 유지하며 기본값만 바꿉니다. 장비·종족 보정은 최종값에 반영됩니다.", true, a =>
            {
                var c = CtActor(a[0]); var r = CtElement(a[1]);
                if (!r.isAttribute && !r.isSkill) throw CtError("능력치 또는 기술 항목을 선택하세요.");
                // A curse or a mutation can leave the base below zero; stepping up from there stays allowed.
                int old = c.elements.GetElement(r.id)?.vBase ?? 0; int value = CtInt(a[2], "새 기본값", Math.Min(0, old), 9999);
                c.elements.ModBase(r.id, value - old); c.Refresh();
                return CtLabel(c) + " · " + r.GetName() + " 기본값 " + old + " → " + value + " · 최종값 " + c.Evalue(r.id);
            }, CtActorArg(), new Arg("능력치·기술", "STR", "", "ct.skills"), new Arg("새 기본값", "20"));
            Catalog("ct.skills", () => CtElements(r => r.isAttribute || r.isSkill));

            Cmd(states, "ct.states.list", "걸린 상태 조회", "현재 적용 중인 상태의 강도와 남은 값을 확인합니다.", false, a =>
            {
                var c = CtActor(a[0]); return CtLabel(c) + "\n" + CtRows(c.conditions.Select(v => v.Name + " [" + v.source.alias + "] · 강도 " + v.power + " · 지속 값 " + v.value));
            }, CtActorArg());
            Cmd(states, "ct.states.apply", "상태 효과 적용", "게임의 저항과 중첩 처리를 거칩니다. 강도는 지속 시간과 별개입니다.", true, a =>
            {
                var c = CtActor(a[0]); SourceStat.Row r;
                if (!EClass.sources.stats.alias.TryGetValue(a[1], out r) || !CtIsCondition(r)) throw CtError("적용할 상태를 선택하세요.");
                var result = c.AddCondition(a[1], CtInt(a[2], "강도", 1, 10000));
                var actual = c.conditions.FirstOrDefault(v => v.id == r.id);
                return CtLabel(c) + " · " + r.GetName() + (actual == null ? " · 적용되지 않음" : " · 현재 강도 " + actual.power + " · 지속 값 " + actual.value) + (result == null && actual != null ? " (기존 효과)" : "");
            }, CtActorArg(), new Arg("상태 효과", "ConWet", "", "ct.stats"), new Arg("강도", "100"));
            Cmd(states, "ct.states.duration", "상태 지속 값 설정", "이미 적용된 효과의 남은 값을 조정합니다. 상태에 따라 단위와 상한이 다릅니다.", true, a =>
            {
                var c = CtActor(a[0]); var v = c.conditions.FirstOrDefault(i => i.source.alias == a[1]);
                if (v == null) throw CtError("현재 적용 중인 상태를 선택하세요.");
                int n = CtInt(a[2], "지속 값", 1, v.MaxDuration > 0 ? v.MaxDuration : 99999);
                int old = v.value; v.Mod(n - old, true);
                return CtLabel(c) + " · " + v.Name + " · " + old + " → " + v.value;
            }, CtActorArg(), new Arg("상태 효과", "ConWet", "", "ct.stats"), new Arg("새 지속 값", "5"));
            Cmd(states, "ct.states.clear", "지정 상태 해제", "일치하는 효과의 종료 처리를 실행합니다.", true, a =>
            {
                var c = CtActor(a[0]); var match = c.conditions.Where(v => v.source.alias == a[1]).ToArray();
                if (match.Length == 0) throw CtError("이 인물에게 해당 상태가 없습니다.");
                foreach (var v in match) v.Kill();
                return CtLabel(c) + " · " + a[1] + " 남은 효과 " + c.conditions.Count(v => v.source.alias == a[1]) + "개";
            }, CtActorArg(), new Arg("해제할 상태", "ConWet", "", "ct.stats"));
            Cmd(states, "ct.feat.list", "보유 특성 조회", "특성별 최종 레벨과 원본 ID를 확인합니다.", false, a =>
            {
                var c = CtActor(a[0]); return CtRows(c.elements.dict.Values.Where(e => e is Feat && e.Value != 0).OrderBy(e => e.id).Select(e => e.Name + " [" + e.source.alias + "] · " + e.Value));
            }, CtActorArg());
            Cmd(states, "ct.feat.set", "특성 레벨 설정", "0을 입력하면 직접 부여한 특성을 해제합니다.", true, a =>
            {
                var c = CtActor(a[0]); var r = CtElement(a[1]); if (r.category != "feat") throw CtError("특성을 선택하세요.");
                int n = CtInt(a[2], "특성 레벨", 0, r.max > 0 ? r.max : 100);
                int old = c.Evalue(r.id); c.SetFeat(r.id, n);
                return CtLabel(c) + " · " + r.GetName() + " " + old + " → " + c.Evalue(r.id);
            }, CtActorArg(), new Arg("특성", "", "", "ct.feats"), new Arg("새 레벨", "1"));

            Cmd(social, "ct.ai.inspect", "행동·관계 조회", "전술, 교전 상대, 호감도, 동행 상태를 표시합니다.", false, a =>
            {
                var c = CtActor(a[0]); return CtLabel(c) + " · " + c.ai.GetType().Name + " · " + c.tactics.source.GetName() +
                    "\n교전 상대 " + (c.enemy == null ? "없음" : CtLabel(c.enemy)) + " · 태도 " + CtHostility(c.hostility) +
                    "\n호감도 " + c._affinity + " (" + c.affinity.Name + ") · 파티 " + (c.IsPCParty ? "동행 중" : "미가입");
            }, CtActorArg());
            Cmd(social, "ct.ai.goto", "선택 좌표로 이동 지시", "현재 행동을 교체하고 길 찾기를 시작합니다.", true, a =>
            {
                var c = CtActor(a[0]); var p = TargetPoint.Copy();
                if (!p.IsInBounds || p.IsBlocked) throw CtError("이동 가능한 좌표를 선택하세요.");
                c.SetAI(new AI_Goto(p, 0));
                return CtLabel(c) + " · 목적지 " + CtPosition(p) + " · 현재 행동 " + c.ai.GetType().Name;
            }, CtActorArg());
            Cmd(social, "ct.ai.engage", "교전 지시", "인물이 지정한 상대를 공격 목표로 삼습니다.", true, a =>
            {
                var c = CtActor(a[0]); var other = CtActor(a[1]); if (c == other) throw CtError("서로 다른 인물을 선택하세요.");
                c.SetEnemy(other); c.SetAIAggro();
                return CtLabel(c) + " → " + CtLabel(other) + " · " + c.ai.GetType().Name;
            }, CtActorArg("행동할 인물"), CtActorArg("상대", "pc"));
            Cmd(social, "ct.ai.cancel", "현재 행동 중단", "교전 상대와 행동 목표를 지웁니다. 다음 턴에 AI가 새 목표를 정할 수 있습니다.", true, a =>
            {
                var c = CtActor(a[0]); c.SetEnemy(); c.SetAI(new NoGoal());
                return CtLabel(c) + " · " + c.ai.GetType().Name;
            }, CtActorArg());
            Cmd(social, "ct.social.affinity", "호감도 증감", "플레이어에 대한 호감도를 조정합니다. 실제 변화량에는 게임 보정이 적용됩니다.", true, a =>
            {
                var c = CtNpc(a[0]); int old = c._affinity; c.ModAffinity(EClass.pc, CtInt(a[1], "변화량", -10000, 10000));
                return CtLabel(c) + " · 호감도 " + old + " → " + c._affinity + " (" + c.affinity.Name + ")";
            }, CtActorArg(), new Arg("변화량", "10", "감소는 음수"));
            Cmd(social, "ct.social.hostility", "기본 태도 설정", "인물의 현재 태도와 원래 태도를 함께 변경합니다.", true, a =>
            {
                var c = CtNpc(a[0]); int n = CtInt(a[1], "태도", 1, 8); if (!Enum.IsDefined(typeof(Hostility), n)) throw CtError("목록의 태도를 선택하세요.");
                var old = c.hostility; c.SetHostility((Hostility)n);
                return CtLabel(c) + " · " + CtHostility(old) + " → " + CtHostility(c.hostility);
            }, CtActorArg(), new Arg("태도", "3", "", "ct.hostility"));
            Cmd(social, "ct.social.join", "동료로 영입", "플레이어 세력과 파티에 영입합니다. 현지 주민에게는 게임의 대체 주민 처리가 적용될 수 있습니다.", true, a =>
            {
                var c = CtNpc(a[0]); if (!c.IsPCParty) c.MakeAlly();
                return CtLabel(c) + " · " + (c.IsPCParty ? "동행 중" : "미가입");
            }, CtActorArg());
        }

        // The player has two body parts of its own behind the race's: the light (45) and the tool
        // belt (44). The game's race change takes them off first so that they stay last, puts the
        // belt back on and rebuilds the equipment widget; an open inventory would show the old body.
        static void CtChangeRace(Chara c, string id)
        {
            if (!c.IsPC) { c.ChangeRace(id); return; }
            var body = c.body;
            Thing belt = body.GetEquippedThing(44), light = body.GetEquippedThing(45);
            body.RemoveBodyPart(45); body.RemoveBodyPart(44);
            c.ChangeRace(id);
            if (EClass.ui.IsInventoryOpen) EClass.ui.ToggleInventory();
            body.AddBodyPart(45); body.AddBodyPart(44);
            if (belt != null) body.Equip(belt);
            if (light != null) body.Equip(light);
            body.RefreshBodyParts();
            WidgetEquip.OnChangeBodyPart();
        }

        Chara CtNpc(string key)
        {
            var c = CtActor(key);
            if (c.IsPC) throw CtError("플레이어 이외의 인물을 선택하세요.");
            return c;
        }

        static string CtHostility(Hostility h)
        {
            switch (h)
            {
                case Hostility.Enemy: return "적대";
                case Hostility.Friend: return "우호";
                case Hostility.Ally: return "동맹";
                default: return "중립";
            }
        }
    }
}
