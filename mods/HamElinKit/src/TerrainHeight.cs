using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Terrain height brush. One command call equals one 0.1 s tick of the game's build-mode
    // terrain tool (AM_Terrain): flatten, raise or lower every tile in a sphere brush.
    public sealed partial class Lab {
        const string HeightPage="world.height",HeightCommand="world.tile.height";
        const int HeightMaxRadius=12;
        const float HeightInterval=0.1f;
        static readonly string[] heightModes={"flatten","up","down"},heightModeNames={"평탄화","올리기","내리기"};
        Point heightStroke;
        Vector2 heightPress;
        bool heightDragging;
        float heightTimer;

        void RegisterHeight() {
            Catalog("world.heightModes",()=>heightModes.Select((id,i)=>new Choice(id,heightModeNames[i])));
            Page("지도·월드",HeightPage,"지형 높이","건설 모드의 지형 도구와 같은 규칙으로 땅을 평탄화하거나 올리고 내립니다.",DrawHeightTool);
            Cmd(HeightPage,HeightCommand,"지형 높이 바꾸기","대상 칸을 중심으로 브러시 범위에 한 번 적용합니다. 높이 도구로 지도를 누르고 있으면 0.1초마다 반복합니다.",true,a=>{
                var center=WPoint(true).Copy();
                int mode=Array.IndexOf(heightModes,a[0]);
                if(mode<0)throw new ArgumentException("평탄화, 올리기, 내리기 중에서 고르세요.");
                int radius=WNumber(a[1],"브러시 반경",1,HeightMaxRadius);
                if(a[2]!="0"&&a[2]!="1")throw new ArgumentException("한 단계씩 값은 0 또는 1이어야 합니다.");
                int changed=ShapeHeight(center,mode,radius,a[2]=="1");
                return WPos(center)+" · "+heightModeNames[mode]+" · 브러시 반경 "+radius+" · "+changed+"칸 변경";
            },new Arg("모드","up","","world.heightModes"),new Arg("브러시 반경","4").Int(1,HeightMaxRadius),new Arg("한 단계씩","0").Bool());
        }

        // Same arithmetic as AM_Terrain.OnProcessTiles. Shift in the game equals step here.
        static int ShapeHeight(Point center,int mode,int radius,bool step) {
            var origin=center.cell;
            int max=EClass.setting.maxGenHeight,changed=0;
            EClass._map.ForeachSphere(center.x,center.z,radius,p=>{
                var cell=p.cell;
                int distance=p.Distance(center),delta;
                if(mode==0) {
                    if(cell.IsFloorWater!=origin.IsFloorWater)return;
                    int gap=cell.height-origin.height;
                    if(!step)gap=gap>=0?Mathf.Clamp(radius-distance,1,gap):Mathf.Clamp(distance-radius,gap,-1);
                    delta=-gap;
                } else {
                    delta=step?1:radius-distance;
                    if(mode==2)delta=-delta;
                    delta=Mathf.Clamp(cell.height+delta,0,max)-cell.height;
                }
                if(delta==0)return;
                cell.height=(byte)(cell.height+delta);
                if(cell._bridge!=0)cell.bridgeHeight=(byte)Mathf.Clamp(cell.bridgeHeight+delta,0,255);
                changed++;
                p.RefreshNeighborTiles();
                if(cell.room!=null)cell.room.SetDirty();
            });
            return changed;
        }

        int HeightRadius() {
            int.TryParse(commands[HeightCommand].Values[1],NumberStyles.Integer,CultureInfo.InvariantCulture,out int r);
            return Mathf.Clamp(r,1,HeightMaxRadius);
        }
        int HeightMode()=>Math.Max(0,Array.IndexOf(heightModes,commands[HeightCommand].Values[0]));
        string HeightSummary()=>string.Format(KitText.Display("{0} · 반경 {1}"),KitText.Display(heightModeNames[HeightMode()]),HeightRadius());
        static bool ShiftHeld=>Input.GetKey(KeyCode.LeftShift)||Input.GetKey(KeyCode.RightShift);

        // Called by SceneAct on press. Holding still keeps the brush on the pressed tile,
        // like the game's fixed pointer. Dragging makes it follow the cursor.
        void StartHeightStroke(Point p) {
            heightStroke=null;heightDragging=false;heightTimer=0f;heightPress=GuiMouse();
            if(ApplyHeight(p))heightStroke=p;
        }
        void DragHeightStroke() {
            float limit=S(6);
            if(heightStroke!=null&&(GuiMouse()-heightPress).sqrMagnitude>limit*limit)heightDragging=true;
        }
        void HeightTick() {
            if(heightStroke==null)return;
            if(tool!=Tool.Terrain||!sceneDown||!Input.GetMouseButton(0)||dialog!=null||PopupOpen){heightStroke=null;return;}
            heightTimer+=Time.unscaledDeltaTime;
            if(heightTimer<HeightInterval)return;
            heightTimer=0f;
            var p=heightDragging?hoverPoint:heightStroke;
            if(p==null)return;
            p=p.Copy();
            if(!ApplyHeight(p))heightStroke=null;
            else heightStroke=p;
        }
        bool ApplyHeight(Point p) {
            if(dialog!=null||!WorldReady||p==null||!p.IsValid)return false;
            var values=commands[HeightCommand].Values;
            SetTarget(p,null);
            return Do(HeightCommand,values[0],values[1],values[2]=="1"||ShiftHeld?"1":"0");
        }
        Point HeightBrushCenter()=>heightStroke!=null&&!heightDragging?heightStroke:hoverPoint;

        void DrawHeightTool() {
            if(EClass._zone.IsRegion){Hint("월드 지도에서는 지형을 바꿀 수 없습니다.");return;}
            bool active=tool==Tool.Terrain;
            Help("지도를 누르고 있으면 0.1초마다 적용됩니다. 누른 채 끌면 브러시가 따라가고, Shift를 누르는 동안에는 한 단계씩 바뀝니다. 평탄화는 브러시 중심 칸의 높이에 맞춥니다.",IcInfo);
            ButtonRow((IcTerrain,active?"지도를 누르고 있으세요…":"높이 도구 들기",active?"클릭하면 선택 도구로 돌아갑니다.":"지도에서 누르거나 끌어서 높이를 바꿉니다. 우클릭이나 Esc로 끝냅니다.",
                ()=>tool=active?Tool.Select:Tool.Terrain,1,true));
            var p=TargetPoint;
            if(p!=null&&p.IsValid)ReadRow("대상 칸 높이",p.cell.height+" / "+EClass.setting.maxGenHeight,null,"현재 높이 / 건설 모드 최대 높이");
        }
    }
}
