using System;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    public sealed partial class Lab {
        void RegisterActivities() {
            const string page="activities.minigames";
            Page("콘텐츠",page,"미니게임·카지노","게임이 제공하는 미니게임을 직접 열고 플레이 전후의 코인을 검사합니다.");
            Catalog("activity.games",()=>Enum.GetValues(typeof(MiniGame.Type)).Cast<MiniGame.Type>()
                .Where(HasMinigame).Select(t=>new Choice(t.ToString(),ActivityName(t))));
            Cmd(page,"activity.open","미니게임 열기","준비된 미니게임을 시작하고 조작할 수 있도록 도구 창을 닫습니다.",true,a=>{
                if(!Enum.TryParse(a[0],true,out MiniGame.Type t)||!HasMinigame(t))throw new ArgumentException("현재 등록된 미니게임을 선택하세요.");
                if(EClass.ui.GetLayer<LayerMiniGame>())throw new InvalidOperationException("현재 미니게임을 먼저 종료하세요.");
                MiniGame.Activate(t);
                var layer=EClass.ui.GetLayer<LayerMiniGame>();
                if(!layer || layer.mini==null)throw new InvalidOperationException("게임이 미니게임을 열지 못했습니다.");
                SetVisible(false);return ActivityName(t)+" 시작";
            },new Arg("미니게임","Blackjack","등록된 게임만 표시합니다.","activity.games"));
            Cmd(page,"activity.balance","코인·미니게임 상태","현재 지갑과 플레이 중인 미니게임의 정산 전 변동량을 검사합니다.",false,a=>{
                var layer=EClass.ui.GetLayer<LayerMiniGame>();
                return "카지노 코인 "+EClass.pc.GetCurrency("casino_coin")+" · "+(layer && layer.mini!=null?ActivityName(layer.type)+" / 변동 "+layer.mini.balance.changeCoin:"대기 중");
            });
        }
        static bool HasMinigame(MiniGame.Type t)=>t==MiniGame.Type.Basket||t==MiniGame.Type.Blackjack||MiniGame.minigames.ContainsKey(t.ToString());
        static string ActivityName(MiniGame.Type t) {
            switch(t) {case MiniGame.Type.Slot:return "슬롯 머신";case MiniGame.Type.Blackjack:return "블랙잭";case MiniGame.Type.Basket:return "농구";default:return t.ToString();}
        }
    }
}
