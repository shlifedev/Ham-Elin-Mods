using System;
using System.Linq;
using UnityEngine;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        void RegisterContentItems()
        {
            const string items = "content.items", bags = "content.inventory";
            Page("콘텐츠", items, "아이템 생성·편집", "원본 데이터에서 물건을 만들고 재질, 수량, 강화 상태를 조절합니다.", CtSelection);
            Page("콘텐츠", bags, "가방·보관함·장비", "UID로 물건을 구분합니다. 플레이어 가방, 선택한 대상의 소지품과 선택 좌표의 물건을 찾을 수 있습니다.", CtSelection);
            Cmd(items, "ct.item.create", "아이템 생성", "보관 위치에 pc, ground(선택 좌표), target 또는 보관함·인물 UID를 입력하세요.", true, a =>
            {
                if (!EClass.sources.things.map.ContainsKey(a[0])) throw CtError("목록에서 아이템 원본을 선택하세요.");
                int n = CtInt(a[1], "수량", 1, 9999);
                var owner = a[3] == "ground" ? null : CtOwner(a[3]);
                var point = TargetPoint;
                if (owner == null && !point.IsInBounds) throw CtError("지도 안의 좌표를 선택하세요.");
                if (!string.IsNullOrEmpty(a[2]) && !EClass.sources.materials.alias.ContainsKey(a[2])) throw CtError("재질 ID를 확인하세요.");
                var thing = ThingGen.Create(a[0], a[2]);
                CtCheckStack(thing, n);
                thing.SetNum(n);
                if (owner == null) EClass._zone.AddCard(thing, point);
                else { CtCheckDestination(thing, owner); thing = owner.AddThing(thing); }
                return "생성 " + n + "개 · 현재 " + CtStack(thing) + " · " + CtPlace(thing);
            }, new Arg("아이템", "log", "이름이나 ID 검색", "ct.things"), new Arg("수량", "1"), new Arg("재질", "", "비우면 기본 재질", "ct.materials"), new Arg("보관 위치", "pc", "바닥은 ground", "ct.dest"));

            Cmd(items, "ct.item.inspect", "아이템 상세", "원본 ID, UID, 수량, 재질, 장비와 보관 상태를 확인합니다.", false, a =>
            {
                var t = CtItem(a[0]);
                return CtStack(t) + " [" + t.id + "] · " + CtPlace(t) + "\n분류 " + t.category.GetName() + " · 재질 " + t.material.GetName() + " · 무게(내부 단위) " + t.ChildrenAndSelfWeight +
                    "\n희귀도 " + t.rarity + " · 강화 " + t.encLV + " · 축복 " + (int)t.blessedState + " · 충전 " + t.c_charges + " · 장착 " + (t.isEquipped ? "예" : "아니요") +
                    "\n동작 유형 " + t.trait.GetType().Name + " · 내부 물건 " + t.things.Count + "묶음";
            }, CtItemArg());

            Cmd(items, "ct.item.count", "묶음 수량 설정", "선택한 묶음의 수량을 변경합니다.", true, a =>
            {
                var t = CtItem(a[0]); int n = CtInt(a[1], "수량", 1, 9999);
                CtCheckStack(t, n); int old = t.Num; t.SetNum(n);
                return CtLabel(t) + " · 수량 " + old + " → " + t.Num;
            }, CtItemArg(), new Arg("새 수량", "1"));
            Cmd(items, "ct.item.material", "재질 교체", "고정 재질을 포함해 선택한 물건의 재질을 교체합니다.", true, a =>
            {
                var t = CtItem(a[0]); SourceMaterial.Row m;
                if (!EClass.sources.materials.alias.TryGetValue(a[1], out m)) throw CtError("재질을 선택하세요.");
                string old = t.material.GetName(); t.ChangeMaterial(m, true);
                return CtLabel(t) + " · " + old + " → " + t.material.GetName();
            }, CtItemArg(), new Arg("새 재질", "", "재질 검색", "ct.materials"));
            Cmd(items, "ct.item.enhance", "강화 수치 설정", "게임의 강화 계산을 적용합니다.", true, a =>
            {
                var t = CtItem(a[0]); int old = t.encLV; t.SetEncLv(CtInt(a[1], "강화 수치", -100, 100));
                return CtLabel(t) + " · 강화 " + old + " → " + t.encLV;
            }, CtItemArg(), new Arg("새 강화 수치", "1"));
            Cmd(items, "ct.item.bless", "축복·저주 설정", "목록에서 축복 상태를 선택하세요.", true, a =>
            {
                var t = CtItem(a[0]); var old = t.blessedState; t.SetBlessedState((BlessedState)CtInt(a[1], "축복 단계", -2, 1));
                return CtLabel(t) + " · 축복 단계 " + (int)old + " → " + (int)t.blessedState;
            }, CtItemArg(), new Arg("축복 단계", "1", "1 축복 · 0 일반 · -1 저주 · -2 타락", "ct.bless"));
            Cmd(items, "ct.item.charge", "충전량 설정", "충전식 도구 또는 연료 장치에 적용합니다.", true, a =>
            {
                var t = CtItem(a[0]); if (!t.trait.HasCharges && !t.trait.IsRequireFuel) throw CtError("충전식 도구나 연료 장치를 선택하세요.");
                var old = t.c_charges; t.SetCharge(CtInt(a[1], "충전량", 0, 99999));
                return CtLabel(t) + " · 충전 " + old + " → " + t.c_charges;
            }, CtItemArg(), new Arg("새 충전량", "10"));
            Cmd(items, "ct.item.identify", "완전 감정", "선택한 물건의 감정 상태를 갱신합니다.", true, a =>
            {
                var t = CtItem(a[0]); string label = CtLabel(t); t.Identify(false, IDTSource.SuperiorIdentify);
                return label + " · 감정 단계 " + t.c_IDTState + (t.isDestroyed ? " · 기존 묶음에 합쳐짐" : "");
            }, CtItemArg());

            Cmd(items, "ct.item.enchant", "장비에 무작위 마법 부여", "장비 종류와 저주 상태에 맞는 효과를 게임의 부여 표에서 뽑습니다.", true, a =>
            {
                var t = CtItem(a[0]);
                if (!t.IsEquipmentOrRangedOrAmmo) throw CtError("장비나 탄약을 선택하세요.");
                var e = t.AddEnchant(CtInt(a[1], "부여 레벨", 1, 1000));
                LayerInventory.SetDirty(t);
                return CtLabel(t) + (e == null ? " · 적용 가능한 효과 없음" : " · " + e.Name + " · 현재 값 " + e.Value);
            }, CtItemArg(), new Arg("부여 레벨", "10"));
            Cmd(items, "ct.item.effects", "물건의 효과 목록", "재질과 원본에서 물려받은 효과를 포함해 현재 물건의 요소를 확인합니다.", false, a =>
            {
                var t = CtItem(a[0]);
                return CtLabel(t) + "\n" + CtRows(t.elements.dict.Values.Where(e => e.Value != 0).OrderBy(e => e.id)
                    .Select(e => e.Name + " [" + e.source.alias + "] · " + e.Value));
            }, CtItemArg());
            Cmd(bags, "ct.inv.list", "소지품 목록", "선택한 인물이나 보관함의 바로 아래 물건을 확인합니다.", false, a =>
            {
                var c = CtOwner(a[0]); return CtLabel(c) + " · " + c.things.Count + "묶음\n" + CtRows(c.things.Select(t => CtStack(t) + " [" + t.id + "]" + (t.isEquipped ? " · 장착 중" : "")));
            }, new Arg("인물·보관함", "pc", "", "ct.owners"));
            Cmd(bags, "ct.inv.move", "물건 옮기기", "일부 수량을 옮기면 묶음을 나눕니다. 보낼 곳에 ground를 입력하면 선택 좌표에 내려놓습니다.", true, a =>
            {
                var t = CtItem(a[0]);
                int n = string.IsNullOrWhiteSpace(a[2]) ? t.Num : CtInt(a[2], "옮길 수량", 1, t.Num);
                if (t.isEquipped || t.IsInstalled) throw CtError("장착 또는 설치를 먼저 해제하세요.");
                var dst = a[1] == "ground" ? null : CtOwner(a[1]);
                // The game never lets such a thing leave its carrier: a punish ball, a tent inside a tent.
                if (!t.trait.CanBeDropped && (dst == null || (t.GetRootCard() is Chara && dst.GetRootCard() != t.GetRootCard())))
                    throw CtError("게임에서 내려놓거나 넘길 수 없는 물건입니다.");
                var p = TargetPoint;
                if (dst != null)
                {
                    if (dst == t.parent) return CtStack(t) + " · 이미 이곳에 있습니다.";
                    CtCheckDestination(t, dst);
                }
                else if (!p.IsInBounds) throw CtError("지도 안의 좌표를 선택하세요.");
                var moved = t.Split(n);
                if (dst == null) EClass._zone.AddCard(moved, p); else moved = dst.AddThing(moved);
                return n + "개 이동 · 도착지 " + CtPlace(moved) + " · 현재 " + CtStack(moved);
            }, CtItemArg(), new Arg("보낼 곳", "pc", "pc / target / ground / UID", "ct.dest"), new Arg("옮길 수량", "", "비우면 전부"));
            Cmd(bags, "ct.inv.slots", "장비 슬롯 조회", "신체 부위별 착용 장비와 빈 슬롯을 확인합니다.", false, a =>
            {
                var c = CtActor(a[0]);
                return CtLabel(c) + "\n" + CtRows(c.body.slots.Select(slot => slot.name + " · " + (slot.thing == null ? "비어 있음" : CtStack(slot.thing))));
            }, CtActorArg("착용자", "pc"));
            Cmd(bags, "ct.inv.equip", "장비 착용", "이미 소지한 장비를 알맞은 신체 부위에 장착합니다.", true, a =>
            {
                var c = CtActor(a[0]); var t = CtItem(a[1]);
                if (t.GetRootCard() != c || t.isEquipped) throw CtError("이 인물이 소지한 미장착 장비를 선택하세요.");
                bool ok = c.body.Equip(t);
                return CtLabel(c) + " · " + CtLabel(t) + (ok ? " 장착 · 슬롯 " + t.c_equippedSlot : " 장착 실패");
            }, CtActorArg("착용자", "pc"), CtItemArg());
            Cmd(bags, "ct.inv.unequip", "장비 해제", "선택한 장비의 착용을 해제해 소지품으로 돌립니다.", true, a =>
            {
                var t = CtItem(a[0]); var c = t.parent as Chara;
                if (!t.isEquipped || c == null) throw CtError("장착 중인 물건을 선택하세요.");
                c.body.Unequip(t); return CtLabel(t) + " · " + (t.isEquipped ? "장착 중" : "해제됨");
            }, CtItemArg());
        }

        static void CtCheckStack(Thing thing, int count)
        {
            if (count > 1 && (!thing.trait.CanStack || thing.IsContainer || thing.things.Count > 0 || thing.isEquipped))
                throw CtError("이 물건은 한 묶음으로 만들 수 없습니다. 수량을 1로 지정하세요.");
        }

        static void CtCheckDestination(Thing thing, Card dest)
        {
            for (Card p = dest; p != null; p = p.parent as Card)
                if (p == thing) throw CtError("물건을 자신이나 내부 보관함으로 옮길 수 없습니다.");
            if (dest.things.IsFull(thing, false)) throw CtError("도착지에 빈 칸이 없습니다.");
        }
    }
}
