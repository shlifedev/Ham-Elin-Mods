using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Player and party cheats that are not covered by the actor commands (level, attributes, feats,
    // affinity already exist there). Every change goes through the game's own setters where one exists
    // so messages, criminal status and mutation removal behave as in play.
    public sealed partial class Lab {
        int deadAllyCount;

        void RegisterCheatPlayer() {
            const string page=CheatPlayerPage;
            Cmd(page,"cheat.needs.fill","생존 수치 채우기","배고픔을 배부름으로, 졸림과 광기를 0으로, 스태미나·방광·위생을 최대로 맞춥니다.",true,a=>{
                var c=CtActor(a[0]);
                string before=NeedsLine(c);
                FillNeeds(c);
                return CtLabel(c)+"\n"+before+"\n→ "+NeedsLine(c);
            },CtActorArg("대상","pc"));
            Cmd(page,"cheat.ether.cure","에테르 병 정화","에테르 병 수치를 없애고 에테르 변이를 게임 방식대로 모두 되돌립니다.",true,a=>{
                var c=CtActor(a[0]);
                int before=c.corruption,mutations=EtherMutations(c);
                c.ModCorruption(-100000);
                // The game keeps the remainder of the old value, which can go negative. Show a clean zero.
                if(c.corruption<0)c.corruption=0;
                c.Refresh();
                return CtLabel(c)+" · 에테르 병 "+before+" → "+c.corruption+" · 에테르 변이 "+mutations+" → "+EtherMutations(c);
            },CtActorArg("대상","pc"));
            Cmd(page,"cheat.pc.karma","카르마 지정","게임의 카르마 변경 처리로 맞춥니다. 0 미만이면 범죄자가 됩니다.",true,a=>{
                int value=CtInt(a[0],"카르마",-100,100),before=EClass.player.karma;
                EClass.player.ModKarma(value-before);
                return "카르마 "+before+" → "+EClass.player.karma;
            },new Arg("카르마","0").Int(-100,100));
            Cmd(page,"cheat.pc.fame","명성 지정","게임의 명성 변경 처리로 맞춥니다. 모험가 면허가 없으면 게임이 5,000에서 멈춥니다.",true,a=>{
                int value=CtInt(a[0],"명성",0,100000000),before=EClass.player.fame;
                EClass.player.ModFame(value-before);
                int after=EClass.player.fame;
                return "명성 "+before.ToString("#,0")+" → "+after.ToString("#,0")+(after!=value?" · 게임 제한 때문에 요청한 값에 닿지 못했습니다.":"");
            },new Arg("명성","1000").Int(0,100000000));
            Cmd(page,"cheat.feat.points","특성 포인트 지정","특성을 배울 때 쓰는 포인트를 지정합니다.",true,a=>{
                var c=CtActor(a[0]);
                int value=CtInt(a[1],"특성 포인트",0,9999),before=c.feat;
                c.feat=value;
                return CtLabel(c)+" · 특성 포인트 "+before+" → "+c.feat;
            },CtActorArg("대상","pc"),new Arg("특성 포인트","10").Int(0,9999));
            Cmd(CheatPartyPage,"cheat.party.heal","동료 전원 회복","플레이어를 포함해 함께 다니는 동료 모두에게 완전 회복을 적용합니다.",true,a=>{
                var members=EClass.pc.party.members.Where(c=>c!=null&&!c.isDead&&c.IsAliveInCurrentZone).ToList();
                foreach(var c in members)c.HealAll();
                return "완전 회복 "+members.Count+" · "+string.Join(", ",members.Select(c=>c.NameSimple));
            });
            Cmd(CheatPartyPage,"cheat.party.revive","쓰러진 동료 부활","죽은 동료를 대기 시간과 비용 없이 되살리고 완전 회복합니다. 동행할 수 없는 주민은 게임 규칙대로 집으로 돌아갑니다.",true,a=>{
                var dead=DeadAllies().ToList();
                if(dead.Count==0)return "쓰러진 동료가 없습니다.";
                foreach(var c in dead) {
                    c.GetRevived();
                    if(!c.isDead)c.HealAll();
                }
                deadAllyCount=DeadAllies().Count();
                return "부활 "+dead.Count(c=>!c.isDead)+"/"+dead.Count+" · "+string.Join(", ",dead.Select(c=>c.NameSimple));
            });
            Cmd(CheatWorldPage,"cheat.turns.wait","턴 넘기기","플레이어가 제자리에서 정한 턴만큼 기다립니다. 적이 보이거나 공격받으면 게임이 대기를 멈출 수 있습니다.",true,a=>{
                int turns=CtInt(a[0],"넘길 턴 수",1,1000);
                EClass.pc.SetAI(new AI_Wait{count=turns});
                return "대기 시작 · 남은 턴 "+turns+" · 누적 턴 "+EClass.player.stats.turns;
            },new Arg("넘길 턴 수","10").Int(1,1000));
        }

        // Same filter as the healer's revive list, without the death lock and the fee.
        static IEnumerable<Chara> DeadAllies()=>EClass.game.cards.globalCharas.Values.Where(c=>c!=null&&c.isDead&&!c.IsPC&&!c.isSummon&&c.faction==EClass.pc.faction);
        static int EtherMutations(Chara c)=>c.elements.dict.Values.Count(e=>e.source.category=="ether"&&e.Value!=0);

        static void FillNeeds(Chara c) {
            // Hunger counts up; the lowest value in the "filled" band lasts longest without the bloated penalty.
            var hunger=c.hunger;
            int keep=hunger.value,filled=-1;
            for(int v=0;v<=hunger.max;v++){hunger.value=v;if(hunger.GetPhase()==StatsHunger.Filled){filled=v;break;}}
            hunger.value=filled>=0?filled:Mathf.Min(keep,hunger.max/5);
            c.sleepiness.value=0;
            c.stamina.value=c.stamina.max;
            c.bladder.value=c.bladder.max;
            c.hygiene.value=c.hygiene.max;
            c.SAN.value=0;
            c.Refresh();
        }
        static string NeedsLine(Chara c) {
            return "배고픔 "+c.hunger.value+" · 졸림 "+c.sleepiness.value+" · 스태미나 "+c.stamina.value+"/"+c.stamina.max+
                " · 방광 "+c.bladder.value+" · 위생 "+c.hygiene.value+" · 광기 "+c.SAN.value;
        }

        void DrawCheatPlayer() {
            var pc=EClass.pc;var player=EClass.player;
            ButtonFlow(cheatWidth,(IcHeart,"완전 회복","HP·MP·스태미나를 채웁니다.",()=>Do("ct.actor.heal","pc"),0,true),
                (IcBag,"오렌 +1만","가방에 10,000 오렌을 추가합니다.",()=>Do("lab.pc.currency","money","10000"),0,true));
            ButtonFlow(cheatWidth,(IcPulse,"생존 수치 채우기","배고픔·졸림·스태미나·방광·위생·광기를 좋은 상태로 맞춥니다.",()=>Do("cheat.needs.fill","pc"),0,true),
                (IcShield,"에테르 병 정화","에테르 병 수치와 에테르 변이를 없앱니다.",()=>Do("cheat.ether.cure","pc"),0,true));
            LiveInt("cheat.karma","카르마",player.karma,-100,100,v=>Do("cheat.pc.karma",v.ToString()),
                "0 미만이면 범죄자로 취급됩니다. 라벨을 좌우로 끌거나 −/+를 누르세요.",new[]{-100,0,100});
            LiveInt("cheat.fame","명성",player.fame,0,100000000,v=>Do("cheat.pc.fame",v.ToString()),
                "모험가 면허가 없으면 게임이 5,000에서 멈춥니다. 라벨을 좌우로 끌면 값이 바뀝니다. Shift ×10");
            LiveInt("cheat.feat","특성 포인트",pc.feat,0,9999,v=>Do("cheat.feat.points","pc",v.ToString()),
                "특성을 배울 때 쓰는 포인트입니다. 라벨을 좌우로 끌면 값이 바뀝니다. Shift ×10");
            ReadRow("에테르 병",pc.corruption+" · "+string.Format(KitText.Display("변이 {0}개"),EtherMutations(pc)));
        }

        void DrawCheatParty() {
            ButtonFlow(cheatWidth,(IcHeart,"동료 전원 회복","플레이어를 포함해 함께 다니는 동료 모두를 완전 회복합니다.",()=>Do("cheat.party.heal"),0,true),
                (IcUndo,deadAllyCount>0?string.Format(KitText.Display("부활 ({0}명)"),deadAllyCount):"쓰러진 동료 부활",
                    "죽은 동료를 대기 시간과 비용 없이 되살립니다.",()=>Do("cheat.party.revive"),deadAllyCount>0?1:0,deadAllyCount>0));
        }
    }
}
