using System;
using System.Collections.Generic;
using System.Linq;

namespace HamElinKit
{
    public sealed partial class Lab
    {
        private const string WQuest = "world.quest", WEvent = "world.event", WFaith = "world.faith";

        private static IEnumerable<Quest> WOffers()
        {
            var qm = EClass.game.quests;
            return EClass._map.charas.Where(c => c.IsAliveInCurrentZone && c.quest != null)
                .Select(c => c.quest).Where(q => q.IsRandomQuest && !q.UseInstanceZone && !q.isComplete && !q.IsExpired &&
                    qm.Get(q.uid) == null && q.chara != null && q.IsVisibleOnQuestBoard()).Distinct();
        }

        private static Quest WActiveQuest(string id)
        {
            return WFind(EClass.game.quests.list, q => q.uid.ToString() == id, "진행 중인 퀘스트");
        }

        private static string WEventName(ZoneEvent ev)
        {
            if (ev is ZoneEventPhone) return "전화벨";
            SourceQuest.Row source;
            return !string.IsNullOrEmpty(ev.id) && EClass.sources.quests.map.TryGetValue(ev.id, out source) ?
                source.GetName() : ev.GetType().Name;
        }

        private void RegisterWorldStory()
        {
            Catalog("world.questRows", () => EClass.sources.quests.rows.Select(q => new Choice(q.id, q.GetName(), q.group + " · " + q.type)));
            WWorldCatalog("world.activeQuests", () => EClass.game.quests.list.Select(q => new Choice(q.uid.ToString(), q.GetTitle(), q.id + " · 단계 " + q.phase)));
            WWorldCatalog("world.offeredQuests", () => WOffers().Select(q => new Choice(q.uid.ToString(), q.GetTitle(), q.chara.Name)));
            WWorldCatalog("world.religions", () => EClass.game.religions.list.Select(r => new Choice(r.id, r.Name, r.CanJoin ? "개종 가능" : "개종 불가")));
            Page("이야기", WQuest, "퀘스트·의뢰", "퀘스트 원본과 실제 진행 인스턴스를 구분해 조회합니다.");
            var active = new Arg("진행 퀘스트 UID", "", "", "world.activeQuests");
            Cmd(WQuest, "world.quest.journal", "퀘스트 일지", "진행 중인 퀘스트, 대기 중인 전역 퀘스트, 완료 이력을 조회합니다.", false, a =>
            {
                var m = EClass.game.quests;
                return "진행 중 " + m.list.Count + "\n" + WLines(m.list.Select(q => "#" + q.uid + " · " + q.GetTitle() + " · 단계 " + q.phase)) +
                    "\n전역 대기 " + m.globalList.Count + "\n" + WLines(m.globalList.Select(q => q.id + " · UID " + q.uid)) +
                    "\n완료 " + m.completedIDs.Count + "\n" + WLines(m.completedIDs.OrderBy(s => s));
            });
            Cmd(WQuest, "world.quest.source", "퀘스트 원본 검사", "종류, 생성 그룹, 기본 보상과 의뢰 조건을 조회합니다.", false, a =>
            {
                var r = WFind(EClass.sources.quests.rows, q => q.id == a[0], "퀘스트 원본");
                return r.GetName() + " [" + r.id + "] · " + r.type + "\n그룹 " + r.group + " · 기본 보상 " + r.money +
                    " · 최소 명성 " + r.minFame + "\n지역 " + r.idZone + " · 드라마 " + string.Join(", ", r.drama ?? new string[0]);
            }, new Arg("원본 ID", "", "", "world.questRows"));
            Cmd(WQuest, "world.quest.detail", "진행 상세", "대상 의뢰의 일지 본문과 현재 단계입니다.", false, a =>
            {
                var q = WActiveQuest(a[0]);
                return q.GetTitle() + " · 단계 " + q.phase + " · 의뢰인 " + (q.chara == null ? "없음" : q.chara.Name) +
                    "\n기한 " + (q.deadline == 0 ? "없음" : q.TextDeadline) + "\n" + q.GetDetail(true);
            }, active);
            Cmd(WQuest, "world.quest.accept", "지역 의뢰 수락", "게시판 조건을 만족하며 별도 인스턴스 이동이 필요 없는 무작위 의뢰를 시작합니다.", true, a =>
            {
                var m = EClass.game.quests;
                if (m.CountRandomQuest() >= QuestManager.MaxRandomQuest) throw new InvalidOperationException("동시 의뢰 한도에 도달했습니다.");
                var q = WFind(WOffers(), o => o.uid.ToString() == a[0], "수락 가능한 지역 의뢰");
                string title = q.GetTitle(); m.Start(q);
                return title + " 수락";
            }, new Arg("게시판 의뢰 UID", "", "", "world.offeredQuests"));
            Cmd(WQuest, "world.quest.next", "퀘스트 한 단계 진행", "현재 진행 중인 이야기 퀘스트의 다음 단계 콜백을 실행합니다. 분기와 보상이 바뀔 수 있습니다.", true, a =>
            {
                var q = WActiveQuest(a[0]);
                if (!(q is QuestSequence) || q.isComplete || q.phase >= Quest.PhaseComplete - 1 ||
                    !q.CanAutoAdvance || !EClass.sources.quests.map.ContainsKey(q.id + (q.phase + 1)))
                    throw new InvalidOperationException("다음 단계 데이터가 있는 순차 진행형 이야기 퀘스트를 선택하세요.");
                string title = q.GetTitle(); q.NextPhase();
                return title + " · 단계 " + q.phase;
            }, active);
            Cmd(WQuest, "world.quest.complete", "의뢰 완료 처리", "선택한 일반 무작위 의뢰를 완료하고 원래의 보상·카르마·후속 처리를 실행합니다.", true, a =>
            {
                var q = WActiveQuest(a[0]);
                if (!q.IsRandomQuest || q.UseInstanceZone || q.isComplete || q.chara == null || !q.chara.IsAliveInCurrentZone)
                    throw new InvalidOperationException("현재 지역에 의뢰인이 있는 일반 무작위 의뢰를 선택하세요.");
                string title = q.GetTitle(); EClass.game.quests.Complete(q);
                // Quest.Complete leaves the escorted character in the party; the game lets it go right after (QuestEscort.OnEnterZone).
                if (q is QuestEscort escort) escort.ReleaseEscort();
                return title + " 완료";
            }, active);
            Cmd(WQuest, "world.quest.board", "게시판 의뢰 교체", "마을 지상층 또는 거점에서 미수락 의뢰를 새로 생성합니다.", true, a =>
            {
                var z = EClass._zone;
                if (!z.IsPCFaction && (!(z is Zone_Town) || z.lv != 0)) throw new InvalidOperationException("마을 지상층 또는 거점이 필요합니다.");
                z.UpdateQuests(true); return "지역 의뢰 갱신 · 현재 수락 가능한 일반 의뢰 " + WOffers().Count();
            });

            Page("이야기", WEvent, "지역 이벤트", "진행 중인 이벤트를 조회하고 공성전이나 전화벨을 재현합니다.");
            Cmd(WEvent, "world.event.list", "이벤트 검사", "지역 이벤트와 다음 입장 시 실행할 대기 이벤트입니다.", false, a =>
            {
                var m = EClass._zone.events;
                return "현재 " + m.list.Count + "\n" + WLines(m.list.Select(e => WEventName(e) + " · " + e.GetType().Name +
                    " · " + e.rounds + "라운드 · " + e.hoursElapsed + "시간")) +
                    "\n입장 대기 " + m.listPreEnter.Count + "\n" + WLines(m.listPreEnter.Select(e => e.GetType().Name));
            });
            Cmd(WEvent, "world.event.siege", "공성전 시작", "게임의 공성전 이벤트가 적을 순차 소환합니다. 마지막 적을 처치하면 보상이 생성됩니다.", true, a =>
            {
                var z = EClass._zone; var m = z.events;
                if (z.IsRegion || z.IsInstance || m.GetEvent<ZoneEventSiege>() != null) throw new InvalidOperationException("진행 중인 공성전이 없는 일반 지역이 필요합니다.");
                var e = new ZoneEventSiege { lv = WNumber(a[0], "위험도", 1, 200), max = WNumber(a[1], "적 수", 1, 50) };
                m.Add(e); return m.list.Contains(e) ? "공성전 시작 · 위험도 " + e.lv + " · 적 " + e.max : "게임이 이벤트 추가를 건너뛰었습니다.";
            }, new Arg("위험도", "5"), new Arg("적 수", "3"));
            Cmd(WEvent, "world.event.phone", "선택한 전화 울리기", "전화기가 설치된 칸에서 게임의 전화벨 이벤트를 시작합니다.", true, a =>
            {
                var p = WPoint(true); var m = EClass._zone.events;
                if (m.GetEvent<ZoneEventPhone>() != null) return "이 지역에 이미 전화벨 이벤트가 있습니다.";
                var phone = WFind(p.Things, t => t.IsInstalled && t.trait is TraitPhone, "전화기가 설치된 칸");
                var e = new ZoneEventPhone { uidPhone = phone.uid }; m.Add(e);
                return m.list.Contains(e) ? WPos(p) + " 전화벨 이벤트 시작" : "게임이 이벤트 추가를 건너뛰었습니다.";
            });

            Page("이야기", WFaith, "신앙·신", "플레이어의 신앙과 신의 상태를 조회하고 기도나 개종을 실행합니다.");
            var deity = new Arg("신 ID", "", "", "world.religions");
            Cmd(WFaith, "world.faith.inspect", "플레이어 신앙", "신앙 기술, 경건도, 신앙 기간과 기도 사용 상태입니다.", false, a =>
            {
                var c = EClass.pc;
                return c.faith.Name + " [" + c.faith.id + "]\n신앙 기술 " + c.Evalue(306) + " · 경건도 " + c.GetPietyValue() +
                    " · 신앙 기간 " + c.c_daysWithGod + "일\n기도 사용 " + WFlag(EClass.player.prayed) + " · 선물 단계 " + c.faith.giftRank;
            });
            Cmd(WFaith, "world.faith.deity", "신 상세", "선택한 신의 기분, 관계와 개종 가능 여부를 확인합니다.", false, a =>
            {
                var r = WFind(EClass.game.religions.list, v => v.id == a[0], "신");
                return r.Name + " · " + r.id + " · " + r.TextType + "\n기분 " + r.TextMood + " (" + r.mood + ") · 관계 " + r.relation +
                    "\n개종 가능 " + WFlag(r.CanJoin);
            }, deity);
            Cmd(WFaith, "world.faith.join", "플레이어 개종", "이전 신을 떠날 때의 벌과 신앙 변화, 새 신의 가입 효과를 적용합니다.", true, a =>
            {
                var r = WFind(EClass.game.religions.list, v => v.id == a[0], "신");
                if (!r.CanJoin) throw new InvalidOperationException("이 신에게 개종할 수 없습니다.");
                if (EClass.pc.faith == r) return "이미 " + r.Name + " 신앙입니다.";
                r.JoinFaith(EClass.pc); return "현재 신앙 · " + EClass.pc.faith.Name;
            }, deity);
            Cmd(WFaith, "world.faith.pray", "기도하기", "게임의 일반 기도 처리를 실행합니다. 응답과 보상은 현재 신앙 상태에 따릅니다.", true, a =>
            {
                ActPray.TryPray(EClass.pc); return EClass.pc.faith.Name + " · 기도 처리 완료";
            });
        }
    }
}
