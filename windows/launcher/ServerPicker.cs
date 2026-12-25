using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using Accessibility;

internal sealed partial class Dashboard {
    internal sealed class PickerRow {
        public Rectangle bounds, protocol, latency;
        public string name, type="", ping="", query="", note="";
        public bool search, focused, server;
        public ProfileCard profile;
        public string Title {
            get {return Regex.Replace(name,@"^\d+\s*\n","").Split('\n')[0].Trim();}
        }
        public bool IsGroup {
            get {return !search && profile==null && !server && Title.Contains("[");}
        }
    }

    Snapshot picker;
    PickerRow downRow;
    DateTime scrollingUntil;

    // Match ServerConfig.getServersCount(false). Flutter only exposes visible
    // rows, and the same node can appear again under Recent or Recommended.
    sealed class ProfileList { public NodeGroup[] items {get;set;} }
    sealed class Traffic { public string expire {get;set;} }
    sealed class Node { public string tag {get;set;} }
    sealed class NodeGroup {
        public bool enable {get;set;}
        public string remark {get;set;}
        public string urlOrPath {get;set;}
        public Node[] servers {get;set;}
        public Traffic traffic {get;set;}
    }
    internal sealed class ProfileSummary {
        public string nodes, server;
        public DateTime? expiry;
        public string[] remote=new string[0];
    }
    internal static bool IsRemoteUrl(string url){
        return !String.IsNullOrEmpty(url) &&
            (url.StartsWith("http://",StringComparison.OrdinalIgnoreCase) ||
             url.StartsWith("https://",StringComparison.OrdinalIgnoreCase));
    }
    internal static ProfileSummary ReadSummary(string json,string server){
        var profiles=new JavaScriptSerializer{MaxJsonLength=Int32.MaxValue}.Deserialize<ProfileList>(json);
        if(profiles==null || profiles.items==null)throw new InvalidDataException();
        int total=0,groups=0,matches=0;
        NodeGroup only=null,matched=null;
        var remote=new List<string>();
        foreach(var group in profiles.items){
            if(group==null)continue;
            if(group.enable && !String.IsNullOrEmpty(group.remark) && IsRemoteUrl(group.urlOrPath))remote.Add(group.remark);
            if(!group.enable || group.servers==null || group.servers.Length==0)continue;
            total+=group.servers.Length;
            groups++;
            only=group;
            foreach(var node in group.servers){
                if(node==null || String.IsNullOrEmpty(node.tag))continue;
                if(server==node.tag || (server.StartsWith("Auto Select[",StringComparison.Ordinal) &&
                   server.EndsWith("["+node.tag+"]",StringComparison.Ordinal))){
                    matched=group;
                    matches++;
                    break;
                }
            }
        }
        var result=new ProfileSummary{server=server,nodes=total.ToString("N0")+(total==1?" node total":" nodes total"),
            remote=remote.ToArray()};
        var selected=groups==1?only:matches==1?matched:null;
        DateTime date;
        if(selected!=null && selected.traffic!=null &&
           DateTime.TryParseExact(selected.traffic.expire,"yyyy-MM-dd",CultureInfo.InvariantCulture,
                                  DateTimeStyles.None,out date))result.expiry=date;
        return result;
    }
    DateTime nextCountCheck,profileWrite;
    int counting;
    volatile ProfileSummary profileSummary=new ProfileSummary{nodes=""};
    void RefreshProfileSummary(){
        if(DateTime.UtcNow<nextCountCheck || Interlocked.CompareExchange(ref counting,1,0)!=0)return;
        nextCountCheck=DateTime.UtcNow.AddSeconds(1);
        string server=data.server;
        ThreadPool.QueueUserWorkItem(delegate {
            try{
                string path=Path.Combine(Path.GetDirectoryName(settings),"karing_subscribe.json");
                var stamp=File.GetLastWriteTimeUtc(path);
                if(stamp==profileWrite && server==profileSummary.server)return;
                profileSummary=ReadSummary(File.ReadAllText(path),server);
                profileWrite=stamp;
            }catch(FileNotFoundException){profileSummary=new ProfileSummary{nodes="0 nodes total"};profileWrite=DateTime.MinValue;}
             catch(IOException){}catch(UnauthorizedAccessException){}
             catch(ArgumentException){}catch(InvalidOperationException){}catch(InvalidDataException){}
            finally{Interlocked.Exchange(ref counting,0);}
        });
    }
    bool IsRemoteGroup(string title){
        var match=Regex.Match(title,@"^(.+?)\[\d+\]");
        string name=(match.Success?match.Groups[1].Value:title).Trim();
        foreach(var remark in profileSummary.remote)
            if(String.Equals(remark,name,StringComparison.Ordinal))return true;
        return false;
    }
    static void ReadGroupHeader(IAccessible node,PickerRow row){
        int count=Math.Min(6,node.accChildCount),got;
        if(count<=0)return;
        object[] children=new object[count];
        if(AccessibleChildren(node,0,count,children,out got)<0)return;
        string title=null,expire="";
        for(int i=0;i<got;i++){
            var child=children[i] as IAccessible;
            if(child==null)continue;
            string name=(child.get_accName(0)??"").Trim();
            if(Regex.IsMatch(name,@"^(.*?\[\d+\])(?:\. .*)?$"))title=name;
            else if(name.EndsWith(". Refresh Traffic",StringComparison.Ordinal))expire=Clean(name,"Refresh Traffic");
        }
        if(title==null)return;
        row.note=(row.name+"   "+expire).Trim();
        row.name=title;
    }
    static void ReadPickerRow(IAccessible node, Snapshot page){
        var box=Rect(node);
        if(box.Bottom<=page.body.Top || box.Top>=page.body.Bottom ||
           box.Width<page.area.Width/2 || box.Height<=0)return;
        int role=Convert.ToInt32(node.get_accRole(0));
        if(role!=20 && role!=41 && role!=42 && role!=43)return;
        var row=new PickerRow{bounds=box,search=role==42,name=(node.get_accName(0)??"").Trim()};
        if(row.search){
            row.query=node.get_accValue(0)??"";
            row.focused=(Convert.ToInt32(node.get_accState(0)) & 4)!=0;
        }else if(page.profiles && role==20){
            row.profile=ReadProfileCard(node,row);
        }
        if(role==20 && !row.search && row.profile==null && !Regex.IsMatch(row.name,@"^\d+\s*\n"))ReadGroupHeader(node,row);
        if(!row.search && row.profile==null && row.name=="")return;
        // Numbered rows expose the protocol and latency as separate cells.
        // Headers and Direct/Block use different semantics and have no index.
        row.server=row.profile==null && Regex.IsMatch(row.name,@"^\d+\s*\n");
        if(row.server){
            int count=Math.Min(4,node.accChildCount),got;
            object[] cells=new object[count];
            if(count>0 && AccessibleChildren(node,0,count,cells,out got)>=0){
                for(int i=0;i<got;i++){
                    var cell=cells[i] as IAccessible;
                    if(cell==null)continue;
                    var rect=Rect(cell);
                    if(rect.Left<page.area.Left+page.area.Width/2)continue;
                    string text=(cell.get_accName(0)??"").Trim();
                    if(i==0){row.type=text;row.protocol=rect;}
                    else {row.ping=text;row.latency=rect;}
                }
            }
            int cy=box.Top+box.Height/2-page.area.Top;
            if(!row.protocol.IsEmpty && cy>box.Height*1.3 && cy<page.area.Height-box.Height/3)
                page.rows[cy]=row.name;
        }
        page.servers.Add(row);
    }

    void SetPicker(Snapshot next){
        if((next==null)!=(picker==null) || (next!=null && next.heading!=picker.heading)){
            hint.Hide(this);pressed=hover="";downRow=null;hits.Clear();
            AccessibleName=next==null?"UserGuard VPN dashboard":"UserGuard VPN - "+next.heading;
            tips["back"]="Back";
            tips["groups"]="Expand or collapse all groups";
            tips["test"]="Test server latency";
            tips["options"]=next!=null && next.profiles?"More profile actions":"Server list settings";
            tips["tools"]="Show original profile controls until you return home";
            tips["save"]="Save profile";
        }
        picker=next;
        if(next!=null && !next.adding && !next.link)RefreshProfileSummary();
    }
    static PickerRow RowFor(Snapshot page,string key){
        int index;
        if(page==null || key.Length<2 || !int.TryParse(key.Substring(1),out index) ||
            index<0 || index>=page.servers.Count)return null;
        return page.servers[index];
    }
    void ActivatePicker(string key,bool secondary){
        var current=ReadDashboard();
        if(current.heading!=picker.heading || !current.Settled || current.area!=picker.area)return;
        if(current.adding && key!="back"){
            if(!secondary)ActivateImport(current,key);
            return;
        }
        if(current.link && key!="back"){
            if(!secondary)ActivateLink(current,key);
            return;
        }
        var pane=current.area;
        float dpi=GetDpiForWindow(host.Handle)/96f;
        int y=(int)(35*dpi),x;
        var row=RowFor(current,key);
        if(row==null){
            if(secondary)return;
            switch(key){
                case "back":x=(int)(25*dpi);break;
                case "groups":x=(int)(65*dpi);break;
                case "test":x=pane.Width-(int)(75*dpi);break;
                case "options":x=pane.Width-(int)(25*dpi);break;
                case "tools":
                    if(current.profiles)ShowProfileTools();
                    return;
                default:return;
            }
        }else{
            // Recheck the live row on release. Latency updates can reorder
            // recommendations between mouse-down and mouse-up.
            var shown=secondary?RowFor(picker,key):downRow;
            if(shown==null || shown.name!=row.name || shown.search!=row.search ||
               shown.type!=row.type || (key[0]=='c' && shown.query!=row.query) ||
               Math.Abs(shown.bounds.Top-row.bounds.Top)>2)return;
            if(shown.profile!=null || row.profile!=null){
                if(!secondary)ActivateProfile(current,row,shown,key[0]);
                return;
            }
            var box=Rectangle.Intersect(row.bounds,current.body);
            if(box.Height<8)return;
            y=box.Top+box.Height/2-pane.Top;
            x=pane.Width/3;
            if(row.IsGroup){
                // A profile group item is the title line plus the traffic line
                // below it, so aim at the title line instead of the item centre.
                if(row.bounds.Top<current.body.Top)return;
                y=row.bounds.Top-pane.Top+(int)(13*dpi);
                if(key[0]=='u'){
                    // Flutter's update icon sits 69 logical px from the right
                    // edge (15 gap, 26 bolt, 5 gap, 10 pad, 26 icon).
                    if(!IsRemoteGroup(row.Title))return;
                    x=pane.Width-(int)(69*dpi);
                }
            }
            if(key[0]=='p' || key[0]=='f'){
                var cell=key[0]=='p'?row.latency:row.protocol;
                if(cell.IsEmpty){
                    // An untested server can have no latency text node yet.
                    // Never treat a press on the badge as a server selection.
                    if(key[0]!='p' || row.protocol.IsEmpty ||
                       pane.Right-row.protocol.Right<35*dpi)return;
                    x=(row.protocol.Right+pane.Right)/2-pane.Left;
                }else x=cell.Left+cell.Width/2-pane.Left;
            }
            if(key[0]=='c')x=pane.Width-(int)(25*dpi);
            if(secondary){
                if(!row.server)return;
                var pos=new IntPtr(x|(y<<16));
                PostMessage(view,0x200,IntPtr.Zero,pos);
                PostMessage(view,0x204,new IntPtr(2),pos);
                PostMessage(view,0x205,IntPtr.Zero,pos);
                return;
            }
        }
        if(x<0 || x>=pane.Width || y<0 || y>=pane.Height)return;
        Tap(x,y);
        refresh=DateTime.MinValue;
    }
    void PickerTool(Graphics g,string key,string icon,float x,float y){
        hits[key]=new RectangleF(x-18,y-18,36,36);
        Box(g,x-16,y-16,32,32,10,hover==key?C(0x1d3859):Card,hover==key?Blue:Line);
        Glyph(g,icon,x,y,16,key=="test"?Mint:Blue);
    }
    void PaintPicker(Graphics g){
        scale=Math.Min(GetDpiForWindow(host.Handle)/96f,Width/320f);
        ox=oy=0;g.ScaleTransform(scale,scale);
        float width=Width/scale;
        float top=(picker.body.Top-picker.area.Top)/scale;
        float mid=top/2;
        Glow(g,width*.25f,0,width*.65f,Color.FromArgb(58,C(0x125297)));
        PickerTool(g,"back","\uE72B",30,mid);
        string summary=profileSummary.nodes;
        TextAt(g,picker.heading,56,mid-(summary==""?0:8),width-192,18,Ink,true);
        if(summary!="")TextAt(g,summary,56,mid+12,width-192,12,Mint,true);
        PickerTool(g,"groups","\uE8CB",width-110,mid);
        PickerTool(g,"test","\uE945",width-70,mid);
        PickerTool(g,"options",picker.profiles?"\uE712":"\uE713",width-30,mid);
        LineAt(g,Line,1,14,top-1,width-14,top-1);
        g.SetClip(new RectangleF(0,top,width,Height/scale-top));
        if(picker.profiles && PaintProfileOverview(g,width,top))return;
        for(int i=0;i<picker.servers.Count;i++){
            var row=picker.servers[i];
            float y=(row.bounds.Top-picker.area.Top)/scale;
            float end=(row.bounds.Bottom-picker.area.Top)/scale;
            if(i+1<picker.servers.Count)end=Math.Min(end,(picker.servers[i+1].bounds.Top-picker.area.Top)/scale);
            if(end-y<10 || end<=top)continue;
            float height=end-y,cy=y+height/2;
            var state=g.Save();
            g.SetClip(new RectangleF(0,y,width,height),CombineMode.Intersect);
            if(row.profile!=null)DrawProfileCard(g,row,i,width,y+2,height-4,false);
            else DrawPickerRow(g,row,i,width,cy,Math.Min(56,Math.Max(42,height-5)));
            g.Restore(state);
        }
    }

    void DrawPickerRow(Graphics g,PickerRow row,int i,float w,float cy,float h){
        string id="r"+i,title=row.Title;
        bool auto=!row.server && title=="Auto Select",direct=!row.server && title=="Direct",block=!row.server && title=="Block";
        bool active=auto?data.server.StartsWith("Auto Select",StringComparison.Ordinal):
            String.Equals(title,data.server,StringComparison.Ordinal);
        bool hot=hover==id || hover=="f"+i || hover=="p"+i || hover=="u"+i;
        float y=cy-h/2;
        var bounds=new RectangleF(14,y,w-28,h);
        if(row.search){
            Box(g,14,cy-20,w-28,40,13,Card,row.focused?Blue:Line);
            Glyph(g,"\uE721",34,cy,15,Muted);
            TextAt(g,row.query==""?(row.focused?"Type to search":"Search servers"):row.query,
                   52,cy,w-110,13,row.query==""?Muted:Ink);
            Glyph(g,row.query==""?"\uE76C":"\uE711",w-35,cy,13,Muted);
            hits["c"+i]=new RectangleF(w-53,cy-20,39,40);
            hits[id]=bounds;
            return;
        }
        if(!auto && !direct && !block && !row.server){
            if(title=="Recommend")title="Recommended";
            if(title.Contains("[")){
                // The accessible name carries the title tooltip twice; keep only
                // the "Name[count]" part so the row matches the profile remark.
                var named=Regex.Match(title,@"^(.*?\[\d+\])(?:\. .*)?$");
                if(named.Success)title=named.Groups[1].Value;
                bool update=IsRemoteGroup(title);
                // Title and update button sit on the first line of a profile
                // group item; the traffic line is drawn below them.
                float line=(row.bounds.Top-picker.area.Top)/scale+13;
                Glyph(g,"\uE8B7",29,line,15,Blue);
                if(update){
                    // Registered before the row hit so the button wins Hit().
                    hits["u"+i]=new RectangleF(w-86,line-17,34,34);
                    Box(g,w-86,line-17,34,34,11,hover=="u"+i?C(0x1d3859):Card,hover=="u"+i?Blue:Line);
                    Glyph(g,"\uE896",w-69,line,16,hover=="u"+i?Ink:Blue);
                }
                hits[id]=bounds;
                TextAt(g,title,47,line,w-47-(update?62:20),13,hot?Blue:Muted,true);
                if(row.note!="" && h>=54)TextAt(g,row.note,47,line+26,w-62,11.5f,Muted);
                return;
            }
            TextAt(g,title,19,cy,w-39,13,hot?Blue:Muted,true);
            return;
        }
        var accent=auto?Mint:block?C(0xff899b):Blue;
        Box(g,14,y,w-28,h,14,active?C(0x103547):hot?C(0x1c3351):Card,active?Mint:hot?Blue:Line);
        if(active)LineAt(g,Mint,2.5f,16,cy-10,16,cy+10);
        bool flag=row.server && ServerFlags.Draw(g,title,new Rectangle(27,(int)cy-10,28,20));
        if(!flag){
            Circle(g,41,cy,16,Color.FromArgb(25,accent),Color.FromArgb(52,accent));
            Glyph(g,auto?"\uE945":block?"\uE711":direct?"\uE72A":"\uE774",41,cy,16,accent);
        }
        string sub=auto?"Lowest latency":direct?"Bypass the VPN":block?"Block traffic":row.type;
        string name=Regex.Replace(title,@"^(?:\uD83C[\uDDE6-\uDDFF]){2}\s*","");
        float textWidth=w-(row.server?179:124);
        TextAt(g,name,67,cy-(sub==""?0:9),textWidth,14,Ink,true);
        if(sub!="")TextAt(g,sub,67,cy+10,textWidth,11.5f,active?Mint:Muted);
        if(row.server){
            if(!row.protocol.IsEmpty){
                hits["f"+i]=new RectangleF(w-114,cy-17,31,34);
                Glyph(g,"\uE734",w-99,cy,14,hover=="f"+i?C(0xffcb67):Muted);
            }
            int ms;
            bool timed=int.TryParse(Regex.Replace(row.ping,@"\s*ms$",""),out ms);
            Color shade=!timed?Muted:ms<150?Mint:ms<300?C(0xffcb67):C(0xff899b);
            Box(g,w-81,cy-13,59,26,10,Color.FromArgb(24,shade),hover=="p"+i?shade:Color.Transparent);
            TextAt(g,row.ping==""?"--":row.ping,w-81,cy,59,11.5f,shade,true,true);
            hits["p"+i]=new RectangleF(w-81,cy-16,59,32);
        }else{
            Circle(g,w-38,cy,10,active?Mint:Card,active?Mint:Muted);
            if(active)Glyph(g,"\uE73E",w-38,cy,12,BackColor);
        }
        hits[id]=bounds;
    }
}
