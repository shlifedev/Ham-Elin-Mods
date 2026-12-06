using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    public sealed partial class Lab {
        sealed class FloorCell {
            internal int X,Z,Floor,Mat,Dir,Object;
            internal bool Watered,Modified;
            internal FloorCell(int x,int z,Cell c) {
                X=x;Z=z;Floor=c._floor;Mat=c._floorMat;Dir=c.floorDir;Object=c.obj;Watered=c.isWatered;Modified=c.isModified;
            }
            internal bool Unchanged(Cell c)=>Floor==c._floor && Mat==c._floorMat && Dir==c.floorDir && Object==c.obj && Watered==c.isWatered;
        }
        Zone areaZone;
        Game areaGame;
        List<FloorCell> areaCells;
        int areaWidth,areaHeight,areaFloor,areaMat;
        string areaName;
        void RegisterArea() {
            const string id="world.area";
            Page("지도·월드",id,"범위 바닥 편집","선택한 칸을 왼쪽 위 모서리로 삼습니다. 배치할 범위를 확인한 뒤 적용하세요.",DrawArea);
            Cmd(id,"area.prepare","적용 범위 미리보기","지도 경계, 식물과 오브젝트를 확인하고 현재 바닥을 기록합니다.",false,a=>{
                areaCells=null;var p=WPoint(true);
                int width=WNumber(a[0],"너비",1,12),height=WNumber(a[1],"높이",1,12);
                var floor=WFind(EClass.sources.floors.rows,r=>r.id>0 && r.id.ToString()==a[2],"바닥");
                var material=WMaterial(floor,a[3]);var cells=new List<FloorCell>();
                for(int z=p.z;z<p.z+height;z++)for(int x=p.x;x<p.x+width;x++){
                    var point=new Point(x,z);
                    if(!point.IsInBounds)throw new ArgumentException("범위가 지도 경계를 벗어납니다.");
                    if(point.HasObj && point.sourceObj.tileType.RemoveOnFloorChange)throw new ArgumentException(WPos(point)+"에 바닥 교체 시 제거되는 오브젝트가 있습니다.");
                    cells.Add(new FloorCell(x,z,point.cell));
                }
                areaGame=EClass.game;areaZone=EClass._zone;areaCells=cells;areaWidth=width;areaHeight=height;
                areaFloor=floor.id;areaMat=material;areaName=floor.GetName();
                return width+" × "+height+"칸  →  "+areaName;
            },new Arg("너비","3"),new Arg("높이","3"),new Arg("바닥 ID","1","","world.floors"),WMatArg());
            Cmd(id,"area.apply","미리본 범위에 적용","점검한 지형 또는 대상이 바뀌면 미리보기를 다시 만들어야 합니다.",true,a=>{
                if(!AreaValid() || TargetPoint.x!=areaCells[0].X || TargetPoint.z!=areaCells[0].Z)
                    throw new InvalidOperationException("현재 대상의 범위를 먼저 미리보세요.");
                var map=EClass._map;
                if(areaCells.Any(v=>!v.Unchanged(map.cells[v.X,v.Z])))throw new InvalidOperationException("범위의 지형이 변경되었습니다.");
                int count=0;
                try {
                    foreach(var v in areaCells) {count++;map.SetFloor(v.X,v.Z,areaMat,areaFloor,v.Dir);map.cells[v.X,v.Z].isModified=true;}
                } catch {
                    foreach(var v in areaCells.Take(count)){map.SetFloor(v.X,v.Z,v.Mat,v.Floor,v.Dir);var cell=map.cells[v.X,v.Z];cell.isWatered=v.Watered;cell.isModified=v.Modified;}
                    throw;
                }
                areaCells=null;return count+"칸 바닥 변경 · "+areaName;
            });
        }
        bool AreaValid()=>areaCells!=null && WorldReady && ReferenceEquals(areaGame,EClass.game) && ReferenceEquals(areaZone,EClass._zone);
        void DrawArea() {
            if(!AreaValid())return;
            GUILayout.BeginVertical(card);
            var start=areaCells[0];var end=areaCells[areaCells.Count-1];
            GUILayout.Label("("+start.X+", "+start.Z+")  →  ("+end.X+", "+end.Z+")    ·    "+areaName,eyebrow);
            GUILayout.Label(KitText.Display("각 칸의 숫자는 기존 바닥 ID입니다."),subtitle);
            for(int z=0;z<areaHeight;z++){
                GUILayout.BeginHorizontal();for(int x=0;x<areaWidth;x++)GUILayout.Label(areaCells[z*areaWidth+x].Floor.ToString(),selectedNav,GUILayout.Width(37));
                GUILayout.FlexibleSpace();GUILayout.EndHorizontal();
            }
            GUILayout.EndVertical();
        }
    }
}
