using System;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // One-line scripting surface used by the screenshot harness (scripts/qa/UiShots.ps1). Each verb drives
    // the same methods as the matching click, so a captured screen reflects the real code path.
    public sealed partial class Lab {
        internal string Automate(string line) {
            var p=(line??"").Split('|');
            string A(int i)=>i<p.Length?p[i]:"";
            int N(int i)=>int.Parse(A(i),CultureInfo.InvariantCulture);
            switch(p[0]) {
                case "dockpoint": {
                    Vector2 m;
                    if(A(1)=="canvas")m=viewRect.center;
                    else if(A(1)=="language-button")m=languageButtonRect.center;
                    else if(A(1)=="language-choice"){
                        if(popup==null || !popup.Languages)throw new InvalidOperationException("Language selector is closed");
                        int index=A(2)=="auto"?0:Array.FindIndex(KitLanguage.All,l=>l.Code==A(2))+1;
                        if(index==0 && A(2)!="auto")throw new ArgumentException("Unknown language "+A(2));
                        m=new Vector2(popup.Rect.center.x,popup.Rect.y+S(3)+(index+.5f)*RH-popup.Scroll.y);
                    }
                    else if(A(1)=="divider") {
                        m=(A(2)=="side"?sideDivider:A(2)=="inner"?innerDivider:bottomDivider).center;
                        if(p.Length>3)m+=new Vector2(S(N(3)),S(N(4)));
                    }
                    else if(A(1)=="split-edge")m=new Vector2(primaryRect.xMax-S(7),primaryRect.center.y);
                    else if(A(1)=="firstasset"){
                        var assets=PanelById("assets");
                        var body=PanelRect(assets);
                        var host=Position(assets).Dock;
                        if(host!=Dock.Floating)body.y+=dockHeaders[(int)host].height-S(24);
                        float facets=Mathf.Min(S(150),body.width*.24f);
                        m=body.width-2<S(550)?new Vector2(body.x+S(24),body.y+S(102)):new Vector2(body.x+S(96)+facets+S(24),body.y+S(77));
                    }
                    else if(A(1)=="layout-option")m=new Vector2(popup.Rect.center.x,popup.Rect.yMax-S(3)-RH/2);
                    else if(A(1)=="target")m=DropTarget((Dock)Enum.Parse(typeof(Dock),A(2))).center;
                    else if(A(1)=="palette")m=new Vector2(paletteRect.x+S(4)+(S(hasIcons?28:42)+S(2))*N(2)+S(13),paletteRect.center.y);
                    else {var panel=PanelById(A(1));m=panel.TabBounds.center;}
                    return Mathf.RoundToInt(m.x)+","+Mathf.RoundToInt(m.y);
                }
                case "assert-dock": {
                    var panel=PanelById(A(1));
                    if(Position(panel).Dock.ToString()!=A(2) || !IsPanelVisible(panel.Id))
                        throw new InvalidOperationException(panel.Title+" dock="+Position(panel).Dock+" visible="+IsPanelVisible(panel.Id));
                    if(!string.IsNullOrEmpty(lastGuiError))throw new Exception(lastGuiError);
                    return "ok";
                }
                case "assert-tool": if(tool.ToString()!=A(1))throw new Exception("tool "+tool);return "ok";
                case "assert-tab-row": {
                    var panel=PanelById(A(1));
                    var header=dockHeaders[(int)Position(panel).Dock];
                    int row=Mathf.RoundToInt((panel.TabBounds.y-header.y)/S(24))+1;
                    if(row!=N(2) || !header.Contains(panel.TabBounds.center))throw new Exception(panel.Id+" tab row "+row);
                    return "ok";
                }
                // guide|step: the test entry of the guide window (HamGuideWindow.Automate) with Elin Kit's guide:
                // open[|page], close, state, expect|text, books, book|id[|page], clips, lang[|code] and more.
                case "guide": return HamShared.HamGuideWindow.Automate(Guide.Book,p.Length<2?"state":line.Substring(line.IndexOf('|')+1));
                case "open": SetVisible(true);return "visible";
                case "close": SetVisible(false);return "hidden";
                case "go": Go(A(1));return "page "+selectedPage;
                case "home": Select(new Sel{Kind=SelKind.None});return "home";
                case "tab": ShowPanel(panels.Where(t=>t.Home==(A(1)=="left"?Dock.Primary:Dock.Bottom)).ElementAt(N(2)).Id);return "tab";
                case "dock": prefs.ShowLeft=A(1)!="0";prefs.ShowBottom=A(2)!="0";prefs.ShowRight=A(3)!="0";return "dock";
                case "scale": prefs.Scale=float.Parse(A(1),CultureInfo.InvariantCulture);return "scale";
                // widths|<first column>|<Inspector> sets the left column widths in unscaled pixels.
                case "widths": prefs.PrimaryWidth=N(1);prefs.RightW=N(2);return "widths "+N(1)+" "+N(2);
                case "icon": prefs.IconSize=N(1);return "icon";
                case "kind": ShowPanel("assets");SetBrowserKind(A(1));return "kind "+browserKind;
                case "facet": browserFacet[browserKind]=A(1);browserScroll=Vector2.zero;return "facet";
                case "query": browserQuery=A(1);browserScroll=Vector2.zero;return "query";
                case "asset": {
                    var a=FindAsset(A(1),A(2));
                    if(a==null)throw new InvalidOperationException("asset "+A(1)+":"+A(2));
                    SetBrowserKind(a.Kind);Select(new Sel{Kind=SelKind.Asset,Asset=a});ArmBrush(a);return "asset "+a.Name;
                }
                case "use": QuickUse(sel.Asset);return status;
                case "pc": SelectCard(EClass.pc);return "pc";
                case "card": {
                    var c=A(1)=="chara"?EClass._map.charas.FirstOrDefault(x=>!x.IsPC&&(A(2).Length==0||x.id==A(2))):(Card)EClass._map.things.FirstOrDefault(x=>A(2).Length==0||x.id==A(2));
                    if(c==null)throw new InvalidOperationException("no card "+A(2));
                    SelectCard(c);return "card "+c.Name;
                }
                case "bagitem": {
                    var t=EClass.pc.things.FirstOrDefault(x=>A(1).Length==0||x.id==A(1));
                    if(t==null)throw new InvalidOperationException("no bag item");
                    SelectCard(t);return "item "+t.Name;
                }
                case "tile": Select(new Sel{Kind=SelKind.Tile,Tile=new Point(EClass.pc.pos.x+N(1),EClass.pc.pos.z+N(2))});return "tile";
                case "tool": tool=(Tool)Enum.Parse(typeof(Tool),A(1),true);return "tool "+tool;
                case "act": SceneAct(new Point(EClass.pc.pos.x+N(1),EClass.pc.pos.z+N(2)));return status;
                case "dragact": DragPaint(new Point(EClass.pc.pos.x+N(1),EClass.pc.pos.z+N(2)));return status;
                case "menu": OpenSceneMenu(new Point(EClass.pc.pos.x+N(1),EClass.pc.pos.z+N(2)),new Vector2(viewRect.center.x,viewRect.y+S(40)));return "menu";
                case "picker": OpenPicker(new Rect(PanelRect(PanelById("inspector")).x+S(120),PanelRect(PanelById("inspector")).y+S(140),PanelRect(PanelById("inspector")).width-S(130),RH),A(1),A(2),c=>Note("pick "+c.Id),null,null,false);return "picker "+(popup!=null?popup.All.Count:0);
                case "assetmenu": OpenAssetMenu(sel.Asset,new Vector2(PanelRect(PanelById("assets")).center.x,PanelRect(PanelById("assets")).y+S(40)));return "assetmenu";
                case "gate": OpenWriteGate();return "gate";
                case "dismiss": dialog=null;popup=null;return "dismiss";
                // dialog-press|n presses the n-th button of the open dialog, as a click on it does.
                case "dialog-press": {
                    if(dialog==null)throw new InvalidOperationException("no dialog");
                    var b=dialog.Buttons[N(1)];
                    dialog=null;b.Run?.Invoke();
                    return "pressed "+b.Label;
                }
                case "capture": forceCapture=A(1)=="1";return "capture "+forceCapture;
                case "unlock": ArmSandbox(SandboxOperation.Unlock);sandboxQueued=SandboxOperation.Unlock;return "unlock queued";
                case "filter": treeFilter=A(1);treeRows.Clear();return "filter";
                // nav|<category id> selects a category of the tools panel; navcheck verifies that every page has one.
                case "nav": SetToolCat(A(1));BuildToolNav();return "nav "+A(1)+" pages="+catPages[A(1)].Count;
                case "navcheck": return CheckToolNav();
                // window|<page id>|1 opens the tool window of a page, window|<page id>|0 closes it; windows lists the open ones.
                case "window": {
                    var page=pages.FirstOrDefault(x=>x.Id==A(1));
                    if(!CanOpenWindow(page))throw new InvalidOperationException("no window for "+A(1));
                    if(A(2)=="0")CloseWindow(page.Id);else OpenWindow(page.Id);
                    return "window "+page.Id+(WindowOpen(page.Id)?" open":" closed")+(page.Window!=null?" built":" generic");
                }
                case "windows": return "windows "+string.Join(",",prefs.OpenWindows.OrderBy(x=>x).Select(id=>id+"@"+Position(PanelById(id)).Dock));
                // float|<panel id> detaches a panel as a dragged-out tab would; escape presses Esc once.
                case "float": ArrangePanel(PanelById(A(1)),Dock.Floating,viewRect.center-new Vector2(S(160),S(120)));return "float "+A(1);
                // forms|<page id>|1 shows the command forms of a page with a purpose-built view, 0 the view.
                case "forms": if(A(2)=="0")pageForms.Remove(A(1));else pageForms.Add(A(1));return "forms "+A(1)+" "+A(2);
                case "escape": return "escape "+(CancelOne(guiKeyboard!=0)?"handled":"passed");
                // star|<page or command id> toggles a favorite; stars lists them in order.
                case "star": ToggleStar(A(1));return "stars "+string.Join(",",prefs.Stars);
                case "stars": return "stars "+string.Join(",",ShownStars());
                // treemenu|<id> opens the tool tree menu of that favorite, as a right click on its row would.
                case "treemenu": {
                    var page=pages.FirstOrDefault(p=>p.Id==A(1));
                    if(page==null&&commands.TryGetValue(A(1),out var cmd))page=pages.First(p=>p.Id==cmd.Page);
                    if(page==null)throw new InvalidOperationException("no page or command "+A(1));
                    var tree=PanelRect(PanelById("tools"));
                    OpenTreeMenu(new TreeRow{Depth=1,Page=page,Cmd=page.Id==A(1)?null:commands[A(1)],Star=prefs.Stars.Contains(A(1))},A(1),new Vector2(tree.x+S(40),tree.y+S(60)));
                    return "treemenu "+(popup?.Menu?.Count??0);
                }
                case "fold": if(A(2)=="1"){prefs.Folded.Remove(A(1));prefs.Unfolded.Add(A(1));}else{prefs.Folded.Add(A(1));prefs.Unfolded.Remove(A(1));}return "fold";
                case "scenario": return AutomateScenario(A(1), A(2));
                case "do": return Do(A(1),p.Skip(2).ToArray())?status:"FAILED "+status;
                // assert-state|text fails unless the state line contains the text, such as popup=- or kb=0 hot=.
                case "assert-state": { string now=Automate("state"); if(!now.Contains(A(1)))throw new Exception("state "+now); return "ok"; }
                case "state": return "visible="+visible+" tool="+tool+" sel="+sel.Kind+(sel.Kind==SelKind.Card?":"+sel.Card.Name:sel.Kind==SelKind.Asset?":"+sel.Asset.Id:sel.Kind==SelKind.Tile?":"+sel.Tile:sel.Kind==SelKind.Page?":"+sel.Page:"")+" kind="+browserKind+" brush="+(brush?.Id??"-")+" popup="+(popup!=null?(popup.Languages?"languages":popup.Menu!=null?"menu"+popup.Menu.Count:"picker"+popup.Hits.Count):dialog!=null?"dialog":"-")+" capFull="+capFull+" capMouse="+capMouse+" hover="+(hoverPoint!=null?hoverPoint.ToString():"-")+" leftW="+prefs.RightW+" filter="+treeFilter+"/"+browserQuery+" hits="+browserHits.Count+" kb="+guiKeyboard+" hot="+guiHot+" icons="+hasIcons+" ui="+ui+" err="+lastGuiError+" status="+status;
            }
            throw new InvalidOperationException("unknown verb "+p[0]);
        }
    }
}
