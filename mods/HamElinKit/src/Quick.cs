using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Click-first panels shown above the forms on pages where picking beats typing.
    public sealed partial class Lab {
        string zoneFilter="";
        List<Choice> zoneList;
        float zoneListAt;

        void AttachQuickPanels() {
            foreach(var p in pages) {
                if(p.Id=="world.weather")p.Render=DrawWeatherQuick;
                else if(p.Id=="world.zone")p.Render=DrawZoneQuick;
            }
        }
        // Grid of picture buttons. Returns the index that was clicked, or -1.
        int IconButtons(IList<(Thumb thumb,string label,string tip,bool on)> items,int perRow,float height) {
            int hit=-1;
            for(int start=0;start<items.Count;start+=perRow) {
                var row=GUILayoutUtility.GetRect(10,height+S(4),GUILayout.ExpandWidth(true));
                float gap=S(3),w=(row.width-S(8)-gap*(perRow-1))/perRow;
                for(int k=0;k<perRow&&start+k<items.Count;k++) {
                    var item=items[start+k];
                    var r=new Rect(Mathf.Round(row.x+S(4)+k*(w+gap)),row.y+S(2),Mathf.Round(w),height);
                    var style=new GUIStyle(item.on?sSegOn:sButton){fixedHeight=height};
                    if(item.tip!=null)Tip(r,item.tip);
                    if(UnityEngine.GUI.Button(r,"",style))hit=start+k;
                    float icon=Mathf.Min(S(22),height-S(18));
                    DrawThumb(new Rect(Mathf.Round(r.center.x-icon*0.5f),r.y+S(3),icon,icon),item.thumb);
                    Text(new Rect(r.x,r.yMax-S(17),r.width,S(16)),Fit(item.label,sCell,r.width),sCell,item.on?Color.white:(Color)kText);
                }
            }
            return hit;
        }
        void DrawWeatherQuick() {
            var weather=EClass.world.weather;
            ReadRow("지금",WDate()+"   ·   "+weather.GetName()+"   ·   남은 "+weather.duration+"시간");
            bool locked=EClass._map.config.fixedCondition!=Weather.Condition.None;
            if(Fold("wq.weather","날씨 바꾸기",IcCloud)) {
                if(locked)Hint("이 지역은 날씨가 고정되어 있습니다.");
                List<Choice> options;
                try { options=catalogs["world.weatherTypes"]().ToList(); } catch(Exception) { options=new List<Choice>(); }
                string current=weather.CurrentCondition.ToString();
                UnityEngine.GUI.enabled=!locked;
                int hit=IconButtons(options.Select(o=>(Icon(WeatherGlyph(o.Id),o.Id==current?Color.white:(Color)kWarn),o.Label,o.Label+"  ·  12시간 동안",o.Id==current)).ToList(),4,S(42));
                UnityEngine.GUI.enabled=true;
                if(hit>=0)Do("world.weather.set",options[hit].Id,"12");
            }
            if(Fold("wq.time","시간 보내기",IcClock)) {
                ButtonRow((IcClock,"+10분",null,()=>Do("world.time.advance","10"),0,true),(IcClock,"+1시간",null,()=>Do("world.time.advance","60"),0,true),
                    (IcClock,"+6시간",null,()=>Do("world.time.advance","360"),0,true),(IcMoon,"+1일","지역 시뮬레이션과 의뢰 기한도 함께 진행됩니다.",()=>Do("world.time.advance","1440"),0,true));
            }
        }
        void DrawZoneQuick() {
            if(!Fold("zq.list","등록된 지역",IcMap))return;
            var search=GUILayoutUtility.GetRect(10,RH+S(6),GUILayout.ExpandWidth(true));
            zoneFilter=SearchField(new Rect(search.x+S(4),search.y+S(3),search.width-S(8),RH),zoneFilter,"지역 검색","lab.zone.search");
            if(zoneList==null||Time.realtimeSinceStartup>zoneListAt) {
                zoneListAt=Time.realtimeSinceStartup+2f;
                try { zoneList=catalogs["world.zones"]().ToList(); } catch(Exception) { zoneList=new List<Choice>(); }
            }
            string f=zoneFilter.Trim();
            string here=EClass._zone.uid.ToString();
            int shown=0;
            foreach(var z in zoneList) {
                if(f.Length>0&&!Matches(z.Label,f)&&!Matches(z.Detail,f))continue;
                if(++shown>80){Hint("처음 80곳만 표시합니다. 검색으로 좁혀 보세요.");break;}
                var r=GUILayoutUtility.GetRect(10,RH+S(1),GUILayout.ExpandWidth(true));
                bool current=z.Id==here;
                if(current)Fill(r,new Color32(52,74,98,255));else if(Over(r))Fill(r,kHover);
                Glyph(new Rect(r.x+S(4),r.y,S(18),r.height),current?IcTarget:IcMap,current?(Color)kAccent:(Color)kDim);
                float bw=S(46),x=r.x+S(hasIcons?24:6);
                Text(new Rect(x,r.y,r.xMax-x-bw-S(8),r.height),Fit(z.Label+"   "+z.Detail,sLabel,r.xMax-x-bw-S(8)),sLabel);
                if(current)Text(new Rect(r.xMax-bw-S(4),r.y,bw,r.height),"현재",sRight);
                else if(UnityEngine.GUI.Button(new Rect(r.xMax-bw-S(4),r.y+1,bw,r.height-2),KitText.Display("이동"),new GUIStyle(sSeg){fixedHeight=r.height-2}))Do("world.zone.travel",z.Id);
            }
            if(shown==0)Hint("조건에 맞는 지역이 없습니다.");
        }
    }
}
