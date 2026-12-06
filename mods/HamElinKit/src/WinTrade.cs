using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;

namespace HamElinKit {
    // Shops and economy window (page world.trade). A header with the zone's economy numbers, the
    // merchants of the current zone on the left and the selected merchant's stock on the right.
    // The game state is read here for display only; every change runs a registered world.trade.* command.
    public sealed partial class Lab {
        sealed class TradeShop {
            internal Chara Chara;
            internal Thumb Pic;
            internal int Uid,Level,Invest,Cost,Have,Stock;
            internal string Name,Type,Kind,Sub,Currency,CurrencyId,Restock;
            internal bool CanInvest,CanRestock,NoRestock;
            internal CurrencyType Money;
            internal PriceType Pricing;
        }
        sealed class TradeItem {
            internal Thing Thing;
            internal Thumb Pic;
            internal string Name,Count,PriceText;
            internal int Price;
        }
        readonly List<TradeShop> tradeShops=new List<TradeShop>();
        readonly List<TradeItem> tradeItems=new List<TradeItem>();
        TradeShop tradeCur;
        Zone tradeZone;
        Chara tradeSeen;
        string tradeZoneName,tradeNote,tradeBefore,tradeWaitLabel;
        int tradeUid,tradeInfluence,tradeDevelopment,tradeMoney,tradeNoteKind;
        bool tradeCanDevelop,tradeGrid,tradeFactWrap;
        float tradeAt;
        Vector2 tradeShopScroll,tradeItemScroll;
        GUIStyle sTradeSmallR,sTradeSmallC,sTradeNum,sTradeNote,sTradeSeg,tradeStyleBase;
        static readonly int[] tradeSteps={-10,-1,1,10};
        static readonly Color32 kTradeBand=new Color32(49,49,49,255),kTradeTile=new Color32(44,44,44,255),kTradeSelSub=new Color32(205,222,240,255);

        partial void RegisterTradeWindow() { Window("world.trade",720,470,DrawTradeWindow); }

        void TradeStyles() {
            if(tradeStyleBase==sSmall&&sTradeSmallR!=null)return;
            tradeStyleBase=sSmall;
            sTradeSmallR=new GUIStyle(sSmall){alignment=TextAnchor.MiddleRight};
            sTradeSmallC=new GUIStyle(sSmall){alignment=TextAnchor.MiddleCenter};
            sTradeNum=new GUIStyle(sLabel){alignment=TextAnchor.MiddleRight};
            sTradeNote=new GUIStyle(sDimWrap){alignment=TextAnchor.UpperCenter};
            sTradeSeg=new GUIStyle(sSeg){fixedHeight=RH};
        }
        static string TradeNumber(int n)=>n.ToString("#,0",CultureInfo.InvariantCulture);
        // Width of text that is already in display form (numbers, game names, formatted lines).
        static float TradeWidth(string display,GUIStyle style)=>style.CalcSize(new GUIContent(display)).x;

        // Reads the zone, its merchants and the selected merchant's stock. Called from Layout only.
        void TradeRefresh() {
            tradeAt=Time.realtimeSinceStartup+0.5f;
            var zone=EClass._zone;
            if(!ReferenceEquals(zone,tradeZone)) {
                tradeZone=zone;tradeUid=0;tradeSeen=null;tradeNote=null;tradeWaitLabel=null;tradeShopScroll=tradeItemScroll=Vector2.zero;
            }
            tradeZoneName=zone.Name;tradeInfluence=zone.influence;tradeDevelopment=zone.development;
            tradeCanDevelop=zone.IsTown||zone.IsPCFaction;
            tradeMoney=EClass.pc.GetCurrency();
            tradeShops.Clear();tradeItems.Clear();
            foreach(var c in WShops()) {
                var trait=c.trait;
                var money=trait.CurrencyType;
                string id=Currency.ToID(money);
                var chest=c.things.Find("chest_merchant");
                int expire=c.c_dateStockExpire;
                int hours=expire==0?0:EClass.world.date.GetRemainingHours(expire);
                // The merchant's title ("general store owner") comes localized from the game; the shop type is the fallback.
                string kind=trait.ShopType.ToString(),aka=c.Aka;
                var s=new TradeShop{Chara=c,Pic=CardThumb(c),Uid=c.uid,Name=c.Name,Kind=kind,Type=string.IsNullOrWhiteSpace(aka)?kind:aka,
                    Level=trait.ShopLv,Invest=c.c_invest,CanInvest=trait.CanInvest,CanRestock=trait.RestockDay>=0&&trait.CostRerollShop>0,
                    NoRestock=trait.RestockDay<0,Money=money,Pricing=trait.PriceType,CurrencyId=id,Have=EClass.pc.GetCurrency(id),
                    Stock=chest==null?-1:chest.things.Count};
                s.Sub=s.Type+" · Lv "+s.Level;
                s.Cost=s.CanInvest?CalcMoney.InvestShop(EClass.pc,c):0;
                s.Currency=money==CurrencyType.Influence?"influence".lang():EClass.sources.things.map.TryGetValue(id,out var row)?row.GetName():id;
                s.Restock=hours>0?Date.GetText(hours):null;
                tradeShops.Add(s);
            }
            tradeShops.Sort((a,b)=>{int t=string.CompareOrdinal(a.Kind,b.Kind);return t!=0?t:a.Uid.CompareTo(b.Uid);});
            // A merchant picked on the map or in the hierarchy becomes the shown merchant.
            var picked=sel.Kind==SelKind.Card?sel.Card as Chara:null;
            if(!ReferenceEquals(picked,tradeSeen)) {
                tradeSeen=picked;
                if(picked!=null&&tradeShops.Any(s=>s.Chara==picked))tradeUid=picked.uid;
            }
            tradeCur=tradeShops.FirstOrDefault(s=>s.Uid==tradeUid)??(tradeShops.Count>0?tradeShops[0]:null);
            tradeUid=tradeCur==null?0:tradeCur.Uid;
            var stock=tradeCur?.Chara.things.Find("chest_merchant");
            if(stock==null)return;
            foreach(var t in stock.things) {
                if(t==null||t.isDestroyed)continue;
                int price;
                // The shop's own buy price; a price formula patched by another mod can fail, and the row then shows no price.
                try { price=t.GetPrice(tradeCur.Money,false,tradeCur.Pricing); } catch(Exception) { price=-1; }
                tradeItems.Add(new TradeItem{Thing=t,Pic=CardThumb(t),Name=t.GetName(NameStyle.FullNoArticle,1),Count=t.Num>1?"×"+t.Num:"",Price=price,
                    PriceText=price>0?TradeNumber(price):"—"});
            }
        }
        // Runs a page command. A write may wait for the save gate, so the result line is picked up
        // when the status bar next names this command.
        void TradeRun(string id,params string[] values) {
            tradeBefore=status;
            tradeWaitLabel=commands.TryGetValue(id,out var c)?c.Label:null;
            Do(id,values);
            TradeCatchNote();
            tradeAt=0;
        }
        void TradeCatchNote() {
            if(tradeWaitLabel==null||ReferenceEquals(status,tradeBefore)||status==null||!status.Contains(tradeWaitLabel))return;
            tradeNote=status;tradeNoteKind=statusKind;tradeWaitLabel=null;tradeAt=0;
        }

        void DrawTradeWindow(Rect body) {
            TradeStyles();
            if(Event.current.type==EventType.Layout) {
                TradeCatchNote();
                if(Time.realtimeSinceStartup>=tradeAt||!ReferenceEquals(EClass._zone,tradeZone))TradeRefresh();
            }
            if(tradeZone==null)return;
            var area=TradeHeader(body);
            float fh=S(20);
            if((tradeShops.Count>0||tradeNote!=null)&&area.height>fh+S(40)){TradeFooter(new Rect(area.x,area.yMax-fh,area.width,fh));area.height-=fh;}
            if(tradeShops.Count==0||tradeCur==null){TradeNoShops(area);return;}
            float lw=Mathf.Clamp(Mathf.Round(area.width*0.34f),S(112),S(250));
            var left=new Rect(area.x,area.y,lw,area.height);
            TradeShopList(left);
            Fill(new Rect(left.xMax-1,left.y,1,left.height),kLine);
            TradeDetail(new Rect(left.xMax,area.y,area.xMax-left.xMax,area.height),tradeCur);
        }

        // Two rows: the zone with the player's money, then influence and development with its steppers.
        Rect TradeHeader(Rect body) {
            float rh=S(24);
            var head=new Rect(body.x,body.y,body.width,Mathf.Min(body.height,rh*2+1));
            Fill(head,kTradeBand);Fill(new Rect(head.x,head.yMax-1,head.width,1),kLine);
            var refresh=new Rect(head.xMax-S(25),head.y+S(2),S(22),RH);
            if(IconButton(refresh,IcRefresh,"↻","목록 새로 고침"))tradeAt=0;
            string money=TradeNumber(tradeMoney);
            float mw=TradeWidth(money,sTradeNum)+S(20);
            var mr=new Rect(Mathf.Max(head.x+S(60),refresh.x-mw-S(4)),head.y,mw,rh);
            DrawThumb(new Rect(mr.x,mr.y+S(3),S(18),S(18)),ThumbFor("thing","money"));
            DrawLiteral(new Rect(mr.x+S(18),mr.y,mr.width-S(18),rh),money,sTradeNum,kBright);
            Tip(mr,"소지금");
            Glyph(new Rect(head.x+S(3),head.y,S(20),rh),IcWorld,new Color32(170,196,222,255));
            float nx=head.x+S(hasIcons?24:6);
            DrawName(new Rect(nx,head.y,mr.x-nx-S(6),rh),tradeZoneName,sBold);

            float y=head.y+rh,bw=S(34),sw=bw*tradeSteps.Length,gap=S(10);
            string influence=TradeNumber(tradeInfluence),development=TradeNumber(tradeDevelopment);
            float v1=TradeWidth(influence,sLabel),v2=TradeWidth(development,sLabel);
            float l1=TextWidth("영향력",sDim),l2=TextWidth("발전도",sDim);
            // Labels give way first when the window is narrow; values and steppers keep their size.
            float room=head.width-S(12)-v1-v2-sw-gap-S(4),need=l1+l2;
            if(need>room){float k=Mathf.Max(0,room)/need;l1=Mathf.Floor(l1*k);l2=Mathf.Floor(l2*k);}
            float x=head.x+S(6);
            var r1=new Rect(x,y,l1+v1,rh);
            Text(new Rect(x,y,l1,rh),Fit("영향력",sDim,l1),sDim);
            DrawLiteral(new Rect(x+l1,y,v1,rh),influence,sLabel,kBright);
            Tip(r1,"이 지역에서 쌓은 영향력입니다. 상점에 투자할 때마다 1 오릅니다.");
            x=r1.xMax+gap;
            var r2=new Rect(x,y,l2+v2,rh);
            Text(new Rect(x,y,l2,rh),Fit("발전도",sDim,l2),sDim);
            DrawLiteral(new Rect(x+l2,y,v2,rh),development,sLabel,kBright);
            Tip(r2,"지역 발전도입니다. 10 오를 때마다 이 지역의 상점 레벨이 1 오릅니다.");
            x=r2.xMax+S(4);
            int scale=Event.current.shift?10:1;
            for(int i=0;i<tradeSteps.Length;i++) {
                int n=tradeSteps[i]*scale;
                bool ok=tradeCanDevelop&&(long)tradeDevelopment+n>=0;
                var b=new Rect(x+i*bw,y+S(2),bw,RH);
                string label=(n>0?"+":"−")+Math.Abs(n);
                UnityEngine.GUI.enabled=ok;
                if(UnityEngine.GUI.Button(b,label,sTradeSeg))TradeRun("world.trade.development",n.ToString(CultureInfo.InvariantCulture));
                UnityEngine.GUI.enabled=true;
                Tip(b,!tradeCanDevelop?"마을이나 거점에서만 발전도를 바꿀 수 있습니다.":!ok?"발전도는 0 아래로 내릴 수 없습니다."
                    :string.Format(KitText.Display("발전도 {0} · Shift를 누르면 10배"),label));
            }
            x+=sw+S(8);
            string shops=string.Format(KitText.Display("상점 {0}곳"),tradeShops.Count);
            if(head.xMax-S(6)-x>=TradeWidth(shops,sTradeSmallR))DrawLiteral(new Rect(x,y,head.xMax-S(6)-x,rh),shops,sTradeSmallR,kDim);
            return new Rect(body.x,head.yMax,body.width,body.yMax-head.yMax);
        }

        void TradeFooter(Rect foot) {
            Fill(foot,new Color32(46,46,46,255));Fill(new Rect(foot.x,foot.y,foot.width,1),kLine);
            float x=foot.x+S(6);
            if(tradeNote==null) {
                Text(new Rect(x,foot.y,foot.xMax-x-S(4),foot.height),Fit("상인이나 물건을 클릭하면 인스펙터에서 선택합니다.",sSmall,foot.xMax-x-S(4)),sSmall);
                return;
            }
            bool bad=tradeNoteKind==2;
            if(hasIcons){Glyph(new Rect(foot.x+S(2),foot.y,S(18),foot.height),bad?IcError:IcCheck,bad?(Color)kBad:(Color)kGood);x=foot.x+S(21);}
            string line=KitText.Display(tradeNote).Replace("\n","  ");
            DrawLiteral(new Rect(x,foot.y,foot.xMax-x-S(4),foot.height),FitLiteral(line,sSmall,foot.xMax-x-S(4)),sSmall,bad?(Color)kBad:(Color)kText);
            Tip(foot,tradeNote);
        }

        // A zone without merchants: say so and offer the travel page.
        void TradeNoShops(Rect area) {
            float w=Mathf.Min(area.width-S(24),S(380)),x=Mathf.Round(area.center.x-w*0.5f);
            float y=area.y+Mathf.Max(S(6),Mathf.Round(area.height*0.5f)-S(64));
            if(area.height>=S(150)){Glyph(new Rect(x,y,w,S(34)),IcCart,new Color32(110,110,110,255),true);y+=S(40);}
            Text(new Rect(x,y,w,S(20)),Fit("이 지역에는 상점이 없습니다.",sCenter,w),sCenter,kBright);y+=S(22);
            string hint=FitLines("상인이 있는 마을이나 거점에서 열면 상점과 재고가 표시됩니다.",sTradeNote,w,2);
            float hh=Mathf.Ceil(sTradeNote.CalcHeight(new GUIContent(hint),w));
            if(y+hh<=area.yMax){DrawLiteral(new Rect(x,y,w,hh),hint,sTradeNote,kDim);y+=hh+S(8);}
            float bw=Mathf.Min(w,TextWidth("지역·여행 열기",sLabel)+S(hasIcons?40:22));
            var b=new Rect(Mathf.Round(area.center.x-bw*0.5f),y,bw,RH);
            if(b.yMax<=area.yMax&&IconTextButton(b,IcWorld,Fit("지역·여행 열기",sLabel,bw-S(hasIcons?22:6)),"다른 지역으로 이동하는 페이지를 엽니다."))Go("world.zone");
        }

        void TradeShopList(Rect left) {
            var cap=new Rect(left.x,left.y,left.width-1,S(20));
            Fill(cap,new Color32(52,52,52,255));Fill(new Rect(cap.x,cap.yMax-1,cap.width,1),kLine);
            string count=tradeShops.Count.ToString(CultureInfo.InvariantCulture);
            float cw=TradeWidth(count,sTradeSmallR)+S(4);
            Text(new Rect(cap.x+S(5),cap.y,cap.width-cw-S(8),cap.height),Fit("상인",sSection,cap.width-cw-S(8)),sSection);
            DrawLiteral(new Rect(cap.xMax-cw-S(3),cap.y,cw,cap.height),count,sTradeSmallR,kDim);
            var list=new Rect(left.x,cap.yMax,left.width-1,left.yMax-cap.yMax);
            tradeShopScroll=VirtualList(list,tradeShopScroll,tradeShops.Count,S(38),TradeShopRow);
        }
        void TradeShopRow(int i,Rect r) {
            if(i>=tradeShops.Count)return;
            var s=tradeShops[i];
            bool on=s.Uid==tradeUid,hover=Over(r);
            if(on)Fill(r,kSel);else if(hover)Fill(r,kHover);
            if(!on)Fill(new Rect(r.x+S(4),r.yMax-1,r.width-S(8),1),new Color32(255,255,255,9));
            var pic=new Rect(r.x+S(3),r.y+S(3),S(32),S(32));
            if(!on)Fill(pic,kTradeTile);
            DrawThumb(pic,s.Pic);
            float tx=pic.xMax+S(4),tw=r.xMax-tx-S(3);
            DrawName(new Rect(tx,r.y+S(2),tw,S(18)),s.Name,sLabel,on?Color.white:(Color)kBright);
            string invest=s.CanInvest||s.Invest>0?string.Format(KitText.Display("투자 {0}"),s.Invest):null;
            float iw=invest==null?0:TradeWidth(invest,sTradeSmallR);
            if(iw>tw*0.55f){invest=null;iw=0;}
            Color sub=on?(Color)kTradeSelSub:(Color)kDim;
            DrawName(new Rect(tx,r.y+S(19),tw-iw,S(16)),s.Sub,sSmall,sub);
            if(invest!=null)DrawLiteral(new Rect(r.xMax-iw-S(3),r.y+S(19),iw,S(16)),invest,sTradeSmallR,s.Invest>0?(Color)kGood:sub);
            if(Painting&&hover)Tip(r,s.Name+"\n"+s.Chara.id+"  #"+s.Uid+"   "+s.Kind+" · Lv "+s.Level+"\n"+KitText.Display("클릭: 인스펙터에서 선택"));
            if(Pressed(r)) {
                tradeUid=s.Uid;tradeAt=0;tradeItemScroll=Vector2.zero;
                SelectCard(s.Chara);
            }
        }

        void TradeDetail(Rect r,TradeShop s) {
            float pad=S(6),x=r.x+pad,right=r.xMax-pad,y=r.y+S(4);
            bool portrait=r.width>=S(280);
            // Portrait beside the name and facts when there is room for it.
            if(portrait) {
                var pic=new Rect(x,y,S(40),S(40));
                Fill(pic,kTradeTile);Outline(pic,new Color32(34,34,34,255));
                DrawThumb(new Rect(pic.x+S(2),pic.y+S(2),pic.width-S(4),pic.height-S(4)),s.Pic);
                Tip(pic,"클릭: 인스펙터에서 선택");
                if(Pressed(pic))SelectCard(s.Chara);
                x=pic.xMax+S(6);
            }
            DrawName(new Rect(x,y,right-x,S(20)),s.Name,sBold);
            y+=S(20);
            float fx=x;
            // A short window keeps the facts on one line so the stock keeps its room.
            tradeFactWrap=r.height>=S(220);
            TradeFact(ref fx,ref y,x,right,"상점 레벨",TradeNumber(s.Level),kBright,"상점 레벨은 지역 발전도와 투자 횟수로 정해지고, 높을수록 좋은 물건이 들어옵니다.");
            TradeFact(ref fx,ref y,x,right,"투자 횟수",TradeNumber(s.Invest),s.Invest>0?(Color)kGood:(Color)kBright,"이 상점에 투자한 횟수입니다.");
            TradeFact(ref fx,ref y,x,right,"화폐",s.Currency,kBright,string.Format(KitText.Display("이 상점에서 물건값으로 받는 화폐입니다. 보유 {0}"),TradeNumber(s.Have)));
            TradeFact(ref fx,ref y,x,right,"재입고",s.Restock??KitText.Display(s.NoRestock&&s.Stock>=0?"없음":"준비됨"),s.Restock==null?(Color)kDim:(Color)kBright,
                "남은 시간이 지나면 다음 거래 때 판매함이 새로 채워집니다.");
            y=Mathf.Max(y+S(18),portrait?r.y+S(46):0)+S(2);

            // Actions on the left; the stock count and the list/grid switch on the right.
            var bar=new Rect(r.x,y,r.width,S(26));
            Fill(bar,kTradeBand);Fill(new Rect(bar.x,bar.y,bar.width,1),kLine);Fill(new Rect(bar.x,bar.yMax-1,bar.width,1),kLine);
            float by=bar.y+S(3);
            var grid=new Rect(bar.xMax-S(25),by,S(22),RH);
            var rows=new Rect(grid.x-S(22),by,S(22),RH);
            if(IconButton(rows,IcList,"≡","목록으로 보기",!tradeGrid)&&tradeGrid){tradeGrid=false;tradeItemScroll=Vector2.zero;}
            if(IconButton(grid,IcGrid,"▦","격자로 보기",tradeGrid)&&!tradeGrid){tradeGrid=true;tradeItemScroll=Vector2.zero;}
            bool afford=s.CanInvest&&s.Cost>=0&&tradeMoney>=s.Cost;
            string restock=KitText.Display("재고 갱신"),invest=s.CanInvest?string.Format(KitText.Display("투자 ({0})"),TradeNumber(s.Cost)):KitText.Display("투자");
            float extra=S(hasIcons?30:14),w1=TradeWidth(restock,sLabel)+extra,w2=TradeWidth(invest,sLabel)+extra;
            float room=rows.x-S(6)-(bar.x+pad)-S(4);
            if(w1+w2>room){float k=Mathf.Max(0,room)/(w1+w2);w1=Mathf.Floor(w1*k);w2=Mathf.Floor(w2*k);}
            var b1=new Rect(bar.x+pad,by,w1,RH);
            var b2=new Rect(b1.xMax+S(4),by,w2,RH);
            string uid=s.Uid.ToString(CultureInfo.InvariantCulture);
            UnityEngine.GUI.enabled=s.CanRestock;
            if(IconTextButton(b1,IcSync,FitLiteral(restock,sLabel,w1-S(hasIcons?22:6)),s.CanRestock?"판매함을 비용 없이 다시 채웁니다.":"이 상점은 재고 갱신을 지원하지 않습니다."))
                TradeRun("world.trade.restock",uid);
            UnityEngine.GUI.enabled=afford;
            string investTip=!s.CanInvest?"이 상인은 투자를 받지 않습니다.":!afford?string.Format(KitText.Display("소지금이 부족합니다. 투자 비용 {0}"),TradeNumber(s.Cost))
                :string.Format(KitText.Display("투자 비용 {0}을 내고 상점 레벨을 올립니다. 지역 영향력도 1 오릅니다."),TradeNumber(s.Cost));
            if(IconTextButton(b2,IcChart,FitLiteral(invest,sLabel,w2-S(hasIcons?22:6)),investTip))TradeRun("world.trade.invest",uid);
            UnityEngine.GUI.enabled=true;
            if(s.Stock>=0) {
                string kinds=string.Format(KitText.Display("재고 {0}종"),s.Stock);
                float kx=b2.xMax+S(6),kw=rows.x-S(6)-kx;
                if(kw>=TradeWidth(kinds,sTradeSmallR))DrawLiteral(new Rect(kx,bar.y,kw,bar.height),kinds,sTradeSmallR,kDim);
            }
            var stock=new Rect(r.x,bar.yMax,r.width,r.yMax-bar.yMax);
            if(stock.height<S(20))return;
            if(tradeItems.Count==0)TradeNoStock(stock,s,uid);
            else if(tradeGrid)TradeStockGrid(stock,s);
            else TradeStockTable(stock,s);
        }
        // One "label value" pair in a wrapping line of facts. The value is display text already.
        void TradeFact(ref float x,ref float y,float left,float right,string label,string value,Color tint,string tip) {
            float lw=TextWidth(label,sSmall),vw=TradeWidth(value,sLabel),w=lw+vw;
            if(x>left&&x+w>right) {
                if(!tradeFactWrap){x=right;return;}
                x=left;y+=S(18);
            }
            w=Mathf.Min(w,right-x);
            var r=new Rect(x,y,w,S(18));
            Text(new Rect(x,y,Mathf.Min(lw,w),S(18)),Fit(label,sSmall,Mathf.Min(lw,w)),sSmall);
            if(w>lw)DrawName(new Rect(x+lw,y,w-lw,S(18)),value,sLabel,tint);
            Tip(r,tip);
            x+=w+S(10);
        }

        void TradeNoStock(Rect area,TradeShop s,string uid) {
            float w=Mathf.Min(area.width-S(20),S(320)),x=Mathf.Round(area.center.x-w*0.5f);
            float y=area.y+Mathf.Max(S(4),Mathf.Round(area.height*0.5f)-S(54));
            if(area.height>=S(130)){Glyph(new Rect(x,y,w,S(30)),IcBox,new Color32(110,110,110,255),true);y+=S(34);}
            string title=s.Stock<0?"아직 판매함이 채워지지 않았습니다.":"판매함이 비어 있습니다.";
            Text(new Rect(x,y,w,S(20)),Fit(title,sCenter,w),sCenter,kBright);y+=S(22);
            string hint=FitLines(s.CanRestock?"재고 갱신을 누르면 판매함을 채웁니다.":"이 상인과 거래를 시작하면 판매함이 채워집니다.",sTradeNote,w,2);
            float hh=Mathf.Ceil(sTradeNote.CalcHeight(new GUIContent(hint),w));
            if(y+hh<=area.yMax){DrawLiteral(new Rect(x,y,w,hh),hint,sTradeNote,kDim);y+=hh+S(8);}
            if(!s.CanRestock)return;
            float bw=Mathf.Min(w,TextWidth("재고 갱신",sBold)+S(hasIcons?44:26));
            var b=new Rect(Mathf.Round(area.center.x-bw*0.5f),y,bw,RH);
            if(b.yMax<=area.yMax&&IconTextButton(b,IcSync,Fit("재고 갱신",sBold,bw-S(hasIcons?22:6)),"판매함을 비용 없이 다시 채웁니다.",sPrimary))
                TradeRun("world.trade.restock",uid);
        }
        void TradeStockTable(Rect area,TradeShop s) {
            float rh=S(22),bar=tradeItems.Count*rh>area.height-S(18)?skin.verticalScrollbar.fixedWidth:0;
            bool narrow=area.width<S(250);
            float pw=S(narrow?58:76),cw=Mathf.Clamp(TextWidth("수량",sTradeSmallR)+S(4),S(narrow?34:46),S(narrow?56:80));
            var cap=new Rect(area.x,area.y,area.width,S(18));
            Fill(cap,kDark);Fill(new Rect(cap.x,cap.yMax-1,cap.width,1),kLine);
            float px=cap.xMax-bar-pw-S(4),cx=px-cw,nx=cap.x+rh+S(6);
            Text(new Rect(nx,cap.y,cx-nx,cap.height),Fit("이름",sSmall,cx-nx),sSmall);
            Text(new Rect(cx,cap.y,cw,cap.height),Fit("수량",sTradeSmallR,cw),sTradeSmallR);
            // The price heading carries the shop's currency coin.
            float coin=S(14),lw=Mathf.Min(TextWidth("가격",sTradeSmallR),pw-coin-S(2));
            Text(new Rect(px+pw-lw,cap.y,lw,cap.height),Fit("가격",sTradeSmallR,lw),sTradeSmallR);
            DrawThumb(new Rect(px+pw-lw-coin-S(1),cap.y+S(2),coin,coin),ThumbFor("thing",s.CurrencyId));
            Tip(new Rect(px,cap.y,pw,cap.height),s.Currency);
            var list=new Rect(area.x,cap.yMax,area.width,area.yMax-cap.yMax);
            tradeItemScroll=VirtualList(list,tradeItemScroll,tradeItems.Count,rh,(i,r)=>{
                if(i>=tradeItems.Count)return;
                var it=tradeItems[i];
                bool on=sel.Kind==SelKind.Card&&ReferenceEquals(sel.Card,it.Thing),hover=Over(r);
                if(on)Fill(r,kSel);else if(hover)Fill(r,kHover);else if((i&1)==1)Fill(r,new Color32(255,255,255,6));
                DrawThumb(new Rect(r.x+S(3),r.y+1,rh-2,rh-2),it.Pic);
                float tx=r.x+rh+S(4),ex=r.xMax-pw-S(4),qx=ex-cw;
                DrawName(new Rect(tx,r.y,qx-tx,r.height),it.Name,sLabel,on?Color.white:(Color)kText);
                DrawLiteral(new Rect(qx,r.y,cw,r.height),it.Count,sTradeNum,on?(Color)kTradeSelSub:(Color)kDim);
                DrawLiteral(new Rect(ex,r.y,pw,r.height),FitLiteral(it.PriceText,sTradeNum,pw),sTradeNum,TradeInk(it,s,on));
                TradeItemInput(it,s,r,hover);
            });
        }
        void TradeStockGrid(Rect area,TradeShop s) {
            // 48-pixel thumbnails draw item sprites at their native size, so the pixel art stays sharp.
            float ch=S(72),min=S(64);
            int cols=Mathf.Max(1,Mathf.FloorToInt(area.width/min));
            // The scrollbar takes width, which can cost a column.
            if(Mathf.CeilToInt(tradeItems.Count/(float)cols)*ch>area.height)cols=Mathf.Max(1,Mathf.FloorToInt((area.width-skin.verticalScrollbar.fixedWidth)/min));
            int lines=Mathf.CeilToInt(tradeItems.Count/(float)cols);
            tradeItemScroll=VirtualList(area,tradeItemScroll,lines,ch,(line,r)=>{
                float cw=Mathf.Floor(r.width/cols);
                for(int j=0;j<cols;j++) {
                    int i=line*cols+j;
                    if(i>=tradeItems.Count)break;
                    var it=tradeItems[i];
                    var cell=new Rect(r.x+j*cw+S(2),r.y+S(2),cw-S(3),ch-S(3));
                    bool on=sel.Kind==SelKind.Card&&ReferenceEquals(sel.Card,it.Thing),hover=Over(cell);
                    Fill(cell,on?(Color)kSel:hover?(Color)kHover:(Color)kTradeTile);
                    float n=S(48);
                    DrawThumb(new Rect(Mathf.Round(cell.center.x-n*0.5f),cell.y+S(2),n,n),it.Pic);
                    if(it.Count.Length>0)DrawLiteral(new Rect(cell.x,cell.y+S(1),cell.width-S(2),S(14)),it.Count,sTradeSmallR,kBright);
                    DrawLiteral(new Rect(cell.x,cell.yMax-S(18),cell.width,S(16)),FitLiteral(it.PriceText,sTradeSmallC,cell.width),sTradeSmallC,TradeInk(it,s,on));
                    TradeItemInput(it,s,cell,hover);
                }
            });
        }
        // Prices the player cannot pay are red.
        static Color TradeInk(TradeItem it,TradeShop s,bool on)=>it.Price<=0?(Color)kDim:it.Price>s.Have?(Color)kBad:on?Color.white:(Color)kBright;
        void TradeItemInput(TradeItem it,TradeShop s,Rect r,bool hover) {
            if(Painting&&hover)Tip(r,it.Name+(it.Count.Length>0?"  "+it.Count:"")+(it.Price>0?"\n"+it.PriceText+" "+s.Currency:"")+
                "\n"+it.Thing.id+"  #"+it.Thing.uid+"\n"+KitText.Display("클릭: 인스펙터에서 선택"));
            if(Pressed(r))SelectCard(it.Thing);
        }
    }
}
