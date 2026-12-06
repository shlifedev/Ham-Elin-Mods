using System;
using System.Linq;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        void RegisterContentCombat()
        {
            const string fight = "content.combat", magic = "content.magic";
            Page("전투", fight, "공격·피해 시험", "현재 위치와 실제 장비를 사용합니다. 대상의 HP와 사망 여부를 결과에서 확인하세요.", CtSelection);
            Page("전투", magic, "주문·전투 기술", "주문 습득, 사용 횟수 보충, 시전, 재사용 대기시간을 시험합니다.", CtSelection);
            Cmd(fight, "ct.fight.melee", "근접 공격 1회", "게임의 사거리, 명중, 회피, 반격 판정을 적용합니다.", true,
                a => CtStrike(a, false), CtActorArg("공격자", "pc"), CtActorArg("방어자"));
            Cmd(fight, "ct.fight.ranged", "원거리 공격 1회", "장착한 원거리 무기와 탄약으로 사격합니다.", true,
                a => CtStrike(a, true), CtActorArg("공격자", "pc"), CtActorArg("방어자"));
            Cmd(fight, "ct.fight.damage", "속성 피해 적용", "방어자에게 피해를 가합니다. 속성을 비우면 무속성이며 저항과 엄호는 게임이 계산합니다.", true, a =>
            {
                var c = CtActor(a[0]); int n = CtInt(a[1], "입력 피해", 1, 999999); int ele = 0;
                if (!string.IsNullOrWhiteSpace(a[2]))
                {
                    var r = CtElement(a[2]);
                    if (!CtDamageType(r)) throw CtError("피해 속성을 선택하세요.");
                    ele = r.id;
                }
                var label = CtLabel(c); var hp = CtHealth(c);
                c.DamageHP(n, ele, ele == 0 ? 0 : 100);
                return label + " · 입력 피해 " + n + " · HP " + hp + " → " + CtHealth(c);
            }, CtActorArg("방어자"), new Arg("입력 피해", "10"), new Arg("피해 속성", "", "비우면 무속성", "ct.resists"));
            Cmd(fight, "ct.fight.heal", "HP 회복", "입력량만큼 회복하고 실제 HP 변화를 확인합니다.", true, a =>
            {
                var c = CtActor(a[0]); string hp = CtHealth(c); c.HealHP(CtInt(a[1], "회복량", 1, 999999));
                return CtLabel(c) + " · HP " + hp + " → " + CtHealth(c);
            }, CtActorArg(), new Arg("회복량", "10"));
            Cmd(magic, "ct.spell.learn", "주문 습득·보충", "게임의 주문 학습 규칙으로 레벨과 사용 횟수를 얻습니다.", true, a =>
            {
                var c = CtActor(a[0]); var r = CtElement(a[1]); if (!CtIsSpell(r)) throw CtError("주문을 선택하세요.");
                int old = c.elements.GetElement(r.id)?.vPotential ?? 0; c.GainAbility(r.id, CtInt(a[2], "보충 배율", 1, 10000));
                return CtLabel(c) + " · " + r.GetName() + " · 사용 횟수 " + old + " → " + c.elements.GetElement(r.id).vPotential;
            }, CtActorArg("학습자", "pc"), new Arg("주문", "", "", "ct.spells"), new Arg("보충 배율(%)", "100"));
            Cmd(magic, "ct.spell.book", "주문서 생성", "선택한 주문과 남은 독서 횟수를 가진 마법서를 플레이어 가방에 넣습니다.", true, a =>
            {
                var r = CtAct(a[0]);
                if (!CtIsSpell(r)) throw CtError("주문을 선택하세요.");
                var book = ThingGen.CreateSpellbook(r.id, 1, CtInt(a[1], "독서 횟수", 1, 999));
                CtCheckDestination(book, EClass.pc);
                book = EClass.pc.AddThing(book);
                return CtLabel(book) + " · " + r.GetName() + " · 남은 독서 횟수 " + book.c_charges;
            }, new Arg("주문", "", "", "ct.spells"), new Arg("독서 횟수", "3"));
            Cmd(magic, "ct.ability.add", "고유 전투 능력 추가", "인물의 능력 목록에 등록합니다. NPC는 전투 AI에서 이 능력을 사용할 수 있습니다.", true, a =>
            {
                var c = CtActor(a[0]); var r = CtAct(a[1]); if (!c.ability.Has(r.id)) c.ability.Add(r.id, 50, false, true);
                return CtLabel(c) + " · " + r.GetName() + " · " + (c.ability.Has(r.id) ? "보유 중" : "미등록");
            }, CtActorArg(), CtActArg());
            Cmd(magic, "ct.ability.remove", "추가한 전투 능력 회수", "직접 추가된 단일 대상 능력을 목록에서 제거합니다.", true, a =>
            {
                var c = CtActor(a[0]); var r = CtAct(a[1]);
                if (c._listAbility == null || !c._listAbility.Contains(r.id)) throw CtError("이 인물에게 직접 추가된 능력이 없습니다.");
                c.ability.Remove(r.id, true);
                return CtLabel(c) + " · " + r.GetName() + " · " + (c.ability.Has(r.id) ? "다른 경로로 보유 중" : "회수됨");
            }, CtActorArg(), CtActArg());
            Cmd(magic, "ct.ability.list", "주문·능력 현황", "배운 주문의 횟수와 인물 고유 능력을 확인합니다.", false, a =>
            {
                var c = CtActor(a[0]); var spells = c.elements.dict.Values.Where(e => e is Spell).OrderBy(e => e.id).Select(e => e.Name + " [" + e.source.alias + "] · 횟수 " + e.vPotential);
                // Building an NPC's ability table for the first time can roll new permanent abilities.
                var acts = c._ability != null ? c._ability.list.items.Select(i => i.act.source.alias) :
                    c.source.actCombat.Select(s => s.Split('/')[0]).Concat((c._listAbility ?? new System.Collections.Generic.List<int>())
                    .Where(id => EClass.sources.elements.map.ContainsKey(Math.Abs(id))).Select(id => EClass.sources.elements.map[Math.Abs(id)].alias));
                var names = acts.Where(alias => !string.IsNullOrEmpty(alias)).Select(alias => EClass.sources.elements.alias.TryGetValue(alias, out var row) ? row.GetName() + " [" + alias + "]" : alias);
                return CtLabel(c) + "\n배운 주문\n" + CtRows(spells) + "\n고유 능력\n" + CtRows(names);
            }, CtActorArg("인물", "pc"));
            Cmd(magic, "ct.ability.cast", "주문·기술 발동", "시전자, 대상, 능력을 지정합니다. 대상에 point를 입력하면 선택 좌표를 지정합니다.", true, a =>
            {
                var c = CtActor(a[0]); var r = CtAct(a[1]); var t = a[2] == "point" ? null : CtActor(a[2]);
                var p = t == null ? TargetPoint.Copy() : t.pos.Copy();
                if (!p.IsInBounds) throw CtError("지도 안의 좌표를 선택하세요.");
                var act = c.elements.GetElement(r.id)?.act ?? ACT.Create(r);
                var mana = c.mana.value; string hp = t == null ? "" : CtHealth(t);
                var ok = act.CanPerform(c, t, p);
                // Short of MP, the game asks the player first (or, with the warning switched off, casts
                // at once) and ends the turn outside this command, while UseAbility returns false.
                if (ok && c.IsPC && !EClass.debug.godMode && !c.HasCooldown(act.id))
                {
                    var cost = act.GetCost(c);
                    if (cost.type == Act.CostType.MP && cost.cost > 0)
                    {
                        // The same reduction as Chara.UseAbility for a single target.
                        int need = cost.cost, saving = c.Evalue(483);
                        if (saving > 0) need = need * 100 / (100 + (int)UnityEngine.Mathf.Sqrt(saving * 10) * 3);
                        if (c.mana.value < need) throw CtError("MP가 부족합니다. 필요 " + need + " · 현재 " + c.mana.value);
                    }
                }
                ok = ok && c.UseAbility(act, t, p);
                return r.GetName() + (ok ? " · 발동 처리" : " · 발동 거절") + " · MP " + mana + " → " + c.mana.value +
                    (t == null ? " · 좌표 " + CtPosition(p) : " · 대상 HP " + hp + " → " + CtHealth(t)) + " · 대기 " + c.GetCooldown(r.id) + "턴";
            }, CtActorArg("시전자", "pc"), CtActArg(), new Arg("대상", "target", "pc / target / point / 인물 UID", "ct.castTargets"));
            Cmd(magic, "ct.ability.cooldown", "재사용 대기시간 설정", "0을 입력하면 대기시간을 해제합니다.", true, a =>
            {
                var c = CtActor(a[0]); var r = CtAct(a[1]); int before = c.GetCooldown(r.id);
                c.SetCooldown(r.id, CtInt(a[2], "남은 턴", 0, 999));
                return CtLabel(c) + " · " + r.GetName() + " · " + before + " → " + c.GetCooldown(r.id) + "턴";
            }, CtActorArg("인물", "pc"), CtActArg(), new Arg("남은 턴", "0"));
        }

        static bool CtDamageType(SourceElement.Row row)
        {
            return row.id >= SKILL.eleFire && row.id <= SKILL.eleCat;
        }

        static SourceElement.Row CtAct(string key)
        {
            var r = CtElement(key);
            if (!CtIsAct(r) || !ACT.dict.ContainsKey(r.alias)) throw CtError("사용 가능한 주문이나 전투 기술을 선택하세요.");
            return r;
        }

        string CtStrike(string[] args, bool ranged)
        {
            var c = CtActor(args[0]); var target = CtActor(args[1]);
            if (c == target) throw CtError("서로 다른 공격자와 방어자를 선택하세요.");
            string name = CtLabel(target); string hp = CtHealth(target); string self = CtHealth(c);
            bool ok = ranged ? ACT.Ranged.Perform(c, target, target.pos) : ACT.Melee.Perform(c, target, target.pos);
            return (ok ? "공격 처리" : "공격 불가 · 거리, 시야, 무기 상태를 확인하세요.") + " · " + name + " HP " + hp + " → " + CtHealth(target) +
                " · 공격자 HP " + self + " → " + CtHealth(c);
        }
    }
}
