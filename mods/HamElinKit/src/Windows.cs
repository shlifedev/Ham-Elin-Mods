using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Tool windows. A selected page shows in the Inspector, with its purpose-built view if it has one.
    // On request, any page that is not a bottom-dock tab also floats in its own closable window, so several
    // pages stay visible at once. A window closes with Esc while it has focus. A page with a purpose-built window draws that
    // instead of its command forms; the forms stay available in the Inspector. Purpose-built windows
    // live in Win*.cs and register through the hooks below.
    public sealed partial class Lab {
        static string WinId(string pageId)=>"win:"+pageId;

        // Gives a page a purpose-built window of the given default size (unscaled pixels).
        // `draw` receives the window body below the title bar, in the same coordinates as a dock panel.
        Section Window(string pageId,float width,float height,Action<Rect> draw) {
            var p=pages.First(x=>x.Id==pageId);
            p.Window=draw;p.WindowW=width;p.WindowH=height;
            return p;
        }

        // One hook per purpose-built window. A hook without an implementation compiles to nothing,
        // so each Win*.cs file can be added or removed on its own.
        partial void RegisterHomeWindow();
        partial void RegisterQuestWindow();
        partial void RegisterTradeWindow();
        partial void RegisterFactionWindow();
        partial void RegisterInventoryWindow();
        partial void RegisterTraitsWindow();
        partial void RegisterSpellsWindow();
        void RegisterToolWindows() {
            RegisterHomeWindow();RegisterQuestWindow();RegisterTradeWindow();RegisterFactionWindow();RegisterInventoryWindow();
            RegisterTraitsWindow();RegisterSpellsWindow();
        }

        bool CanOpenWindow(Section p)=>p!=null&&!p.Wide;
        bool WindowOpen(string pageId)=>prefs.OpenWindows.Contains(WinId(pageId));
        void OpenWindow(string pageId) {
            if(CanOpenWindow(pages.FirstOrDefault(p=>p.Id==pageId)))ShowPanel(WinId(pageId));
        }
        // The frame keeps drawing until the next layout pass drops it from the open list.
        void CloseWindow(string pageId) {
            if(prefs.OpenWindows.Remove(WinId(pageId)))MarkPrefs();
        }
        // First opening: default size, cascaded from the top left of the game view. A window the player
        // docked reopens in that dock.
        void PlaceWindow(Panel p) {
            var pos=Position(p);
            if(pos.Width<=0){pos.Width=p.DefaultW;pos.Height=p.DefaultH;}
            if(pos.Dock==Dock.Floating&&pos.X==0&&pos.Y==0) {
                int step=(prefs.OpenWindows.Count-1)%6;
                pos.X=(viewRect.x+S(18))/ui+step*24;
                pos.Y=(viewRect.y+S(18))/ui+step*24;
            }
        }
        // The floating panel that last took a click or was opened; Esc closes it when it is a tool window.
        Panel focusFloat;
        bool CloseFocusedWindow() {
            var p=focusFloat;focusFloat=null;
            if(p==null||!p.Window||!floats.Contains(p)||!prefs.OpenWindows.Remove(p.Id))return false;
            MarkPrefs();return true;
        }
        void DrawWindowBody(Section page,Rect body) {
            if(page.Window==null){DrawWidePanel(page,body);return;}
            if(WorldReady){page.Window(body);return;}
            GUILayout.BeginArea(body);
            Gap(6);Help("게임을 불러오면 사용할 수 있습니다.",IcInfo);
            GUILayout.EndArea();
        }
    }
}
