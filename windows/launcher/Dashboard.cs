using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.IO;
using System.Runtime.InteropServices;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Accessibility;

internal sealed partial class Dashboard : Form {
    delegate void WinEvent(IntPtr hook,uint type,IntPtr window,int obj,int child,uint thread,uint time);
    [DllImport("user32.dll")] static extern IntPtr SetWinEventHook(uint first,uint last,IntPtr module,WinEvent callback,uint process,uint thread,uint flags);
    [DllImport("user32.dll")] static extern bool UnhookWinEvent(IntPtr hook);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern IntPtr FindWindowEx(IntPtr parent,IntPtr child,string cls,string title);
    [DllImport("user32.dll")] static extern uint GetWindowThreadProcessId(IntPtr h,out int pid);
    [DllImport("user32.dll")] static extern bool IsIconic(IntPtr h);
    [DllImport("user32.dll")] static extern bool IsWindowVisible(IntPtr h);
    [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h,int msg,IntPtr w,IntPtr l);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr h);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr h,uint obj,ref Guid id,[MarshalAs(UnmanagedType.Interface)] out IAccessible root);
    [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible node,int start,int count,[Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)] object[] items,out int got);
    sealed class Host : IWin32Window {
        public IntPtr Handle {get;set;}
    }
    readonly Host host;
    readonly SubscriptionInfo info=new SubscriptionInfo();
    string announcement="";
    sealed class FlagStrip : Form {
        public Dictionary<int,string> rows;
        public FlagStrip(){
            FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
            AutoScaleMode=AutoScaleMode.None; StartPosition=FormStartPosition.Manual;
            BackColor=TransparencyKey=Color.Magenta; DoubleBuffered=true;
        }
        protected override bool ShowWithoutActivation {get{return true;}}
        protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x080800A0;return cp;}}
        protected override void OnPaint(PaintEventArgs e){
            int h=Width*26/36;
            foreach(var row in rows)
                ServerFlags.Draw(e.Graphics,row.Value,new Rectangle(0,row.Key-h/2,Width,h));
        }
    }
    readonly FlagStrip flags=new FlagStrip();
    readonly Image logo;
    readonly ToolTip hint=new ToolTip();
    readonly Dictionary<string,RectangleF> hits=new Dictionary<string,RectangleF>();
    readonly Dictionary<string,string> tips=new Dictionary<string,string> {
        {"settings","Settings"},{"power","Connect or disconnect"},{"server","Select server"},
        {"profiles","My Profiles"},{"add","Add Profile"},{"classic","Show all original controls"},
        {"rule","Route traffic according to your rules"},{"global","Route all traffic through the selected server"},
        {"modern","Return to modern dashboard"},
        {"info","Read the full subscription announcement"}
    };
    internal sealed class Snapshot {
        public bool picker;
        public bool profiles {get{return heading=="My Profiles";}}
        public bool addHeading {get{return heading=="Add Profile";}}
        public bool adding {get{return IsImportPage(this);}}
        public bool link {get{return heading=="Add Profile Link";}}
        public readonly List<LinkControl> linkFields=new List<LinkControl>();
        public readonly List<LinkControl> linkRows=new List<LinkControl>();
        public readonly List<PickerRow> servers=new List<PickerRow>();
        public string heading="";
        public Rectangle body;
        public bool Settled {
            get {
                if(body.IsEmpty)return false;
                if(link){
                    int left=body.Left-area.Left,right=area.Right-body.Right;
                    return left>=0 && right>=0 && left<=area.Width/6 && right<=area.Width/6 &&
                        Math.Abs(left-right)<=2;
                }
                return Math.Abs(body.Left-area.Left)<=1 && Math.Abs(body.Right-area.Right)<=1;
            }
        }
        public Dictionary<int,string> rows=new Dictionary<int,string>();
        public string status="",duration="—",down="—",up="—",received="—",sent="—",server="";
        public Rectangle area;
        public Dictionary<string,Rectangle> buttons=new Dictionary<string,Rectangle>();
        public Dictionary<string,IAccessible> controls=new Dictionary<string,IAccessible>();
        public bool global;
        public bool Ready { get {return status!="" && buttons.ContainsKey("power") && buttons.ContainsKey("server") && area.Width>0;}}
    }
    internal Snapshot data=new Snapshot();
    string hover="",pressed="";
    float scale,ox,oy;
    bool classic;
    IntPtr view;
    DateTime refresh,transitionLimit,lastHome;
    string destination="",settledPage="";
    bool returning;
    readonly WinEvent pageEvent;
    IntPtr eventHook;
    DateTime noticeDeadline,leavingImportUntil;
    DateTime configTime;
    bool global;
    readonly string settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"UserGuard\UserGuard VPN\karing_setting.json");
    internal Dashboard(IntPtr window,string path) {
        host=new Host{Handle=window};
        FormBorderStyle=FormBorderStyle.None; ShowInTaskbar=false;
        AutoScaleMode=AutoScaleMode.None; StartPosition=FormStartPosition.Manual;
        DoubleBuffered=true; BackColor=Color.FromArgb(8,16,34);
        AccessibleName="UserGuard VPN dashboard";
        using(var stream=File.OpenRead(path))using(var img=Image.FromStream(stream))logo=new Bitmap(img,128,128);
        int pid;
        GetWindowThreadProcessId(window,out pid);
        // Flutter can report accessibility changes with a null HWND. The hook
        // is limited to this runner process. Never call MSAA inside the callback.
        pageEvent=delegate(IntPtr hook,uint type,IntPtr source,int obj,int child,uint thread,uint time){
            if(source==IntPtr.Zero || source==view || source==host.Handle)refresh=DateTime.MinValue;
        };
        if(pid>0)eventHook=SetWinEventHook(0x800B,0x800C,IntPtr.Zero,pageEvent,(uint)pid,0,0);
    }
    protected override bool ShowWithoutActivation {get{return true;}}
    protected override CreateParams CreateParams {get{var cp=base.CreateParams;cp.ExStyle|=0x08000000|0x80;return cp;}}
    protected override void WndProc(ref Message m){
        if(m.Msg==0x20A && picker!=null){
            pressed="";
            downRow=null;
            scrollingUntil=DateTime.UtcNow.AddMilliseconds(300);
            PostMessage(view,m.Msg,m.WParam,m.LParam);
            refresh=DateTime.MinValue;
            return;
        }
        if(m.Msg==0x21){m.Result=new IntPtr(3);return;}
        base.WndProc(ref m);
    }
    protected override void Dispose(bool disposing){
        if(disposing){
            if(eventHook!=IntPtr.Zero){UnhookWinEvent(eventHook);eventHook=IntPtr.Zero;}
            flags.Dispose();hint.Dispose();if(logo!=null)logo.Dispose();
        }
        base.Dispose(disposing);
    }
    static Rectangle Rect(IAccessible a){int x,y,w,h;a.accLocation(out x,out y,out w,out h,0);return new Rectangle(x,y,w,h);}
    static string Clean(string text,string label){
        var suffix=". "+label;
        if(text.EndsWith(suffix))text=text.Substring(0,text.Length-suffix.Length);
        return text.Trim().TrimStart('↑','↓').Trim();
    }
    static void Read(IAccessible a,int d,Snapshot s){
        if(a==null || d>9)return;
        if(d==5){
            int pageRole=Convert.ToInt32(a.get_accRole(0));
            if(pageRole==41){
                s.heading=(a.get_accName(0)??"").Trim();
                s.picker=s.heading=="Select Server" || s.profiles || s.addHeading || s.link;
                return;
            }
            if(pageRole==20){
                var body=Rect(a);
                if(body.Height>s.area.Height/2)s.body=body;
            }
            if(pageRole!=43 && !(s.picker && pageRole==20))return;
            if(!s.picker){
            string state=(a.get_accName(0)??"").Split('.')[0].Trim();
            if(state!="Disconnected" && state!="Connected" && state!="Connecting" && state!="Disconnecting")return;
            s.status=state;
            }
        }
        if(s.link && d==6 && Convert.ToInt32(a.get_accRole(0))==42){
            ReadLinkField(a,s);
            return;
        }
        if(s.addHeading && d==9){
            ReadImportAction(a,s);
            return;
        }
        if(s.link && d==9){
            ReadLinkControl(a,s);
            return;
        }
        if(s.picker && !s.addHeading && !s.link && d==7){
            ReadPickerRow(a,s);
            return;
        }
        if(!s.picker && d>=6){
            int role=Convert.ToInt32(a.get_accRole(0));
            // Flutter groups the server row with its latency control when a ping is available.
            if(role==41 || role==43 || (d==6 && role==20)){
                var text=(a.get_accName(0)??"").Trim();
                var lines=text.Split('\n');var label=lines[0].Split('.')[0].Trim();
                string key=null;
                if(d==6 && role==43 && label==s.status)key="power";
                if(d==6 && (role==41 || role==20)){
                    var row=Rect(a);
                    if(row.Width>=s.area.Width/2 && row.Top>=s.area.Top+s.area.Height*0.7 && row.Height>0){
                        key="server";
                        s.server=Clean(lines[0].Trim(),"Select Server");
                        if(s.server=="")s.server="Select server";
                    }
                }
                if(d==7 && label=="My Profiles")key="profiles";
                if(d==7 && label=="Add Profile")key="add";
                if(d==8 && (label=="Rule"||label=="Global"))key=label.ToLowerInvariant();
                if(key!=null){s.buttons[key]=Rect(a);s.controls[key]=a;}
                if(d==7 && lines.Length>1 && label=="Run Duration")s.duration=Clean(lines[1],label);
                if(d==7 && lines.Length>2 && label=="Speed"){s.up=Clean(lines[1],label);s.down=Clean(lines[2],label);}
                if(d==7 && lines.Length>2 && label=="Total Traffic"){s.sent=Clean(lines[1],label);s.received=Clean(lines[2],label);}
            }
        }
        if(d==8 && !s.addHeading && !s.link)return;
        int n=Math.Min(a.accChildCount,90),got;if(n<=0)return;
        object[] children=new object[n];
        if(AccessibleChildren(a,0,n,children,out got)<0)return;
        for(int i=0;i<got;i++)Read(children[i] as IAccessible,d+1,s);
    }
    Snapshot ReadDashboard(){
        IAccessible root;Guid id=typeof(IAccessible).GUID;var s=new Snapshot();
        if(view==IntPtr.Zero || AccessibleObjectFromWindow(view,unchecked((uint)-4),ref id,out root)!=0 || root==null)return s;
        s.area=Rect(root);Read(root,0,s);
        if(s.Ready){
            var stamp=File.GetLastWriteTimeUtc(settings);
            if(stamp!=configTime){
                try{
                    var cfg=new JavaScriptSerializer().Deserialize<Dictionary<string,object>>(File.ReadAllText(settings));
                    global=cfg.ContainsKey("proxy_all") && true.Equals(cfg["proxy_all"]);configTime=stamp;
                }catch(IOException){}catch(ArgumentException){}
            }
            s.global=global;
        }
        return s;
    }
    static IAccessible FindNotice(IAccessible node,int depth,ref bool settingsPage){
        if(node==null || depth>9)return null;
        if(depth==5 && Convert.ToInt32(node.get_accRole(0))==41){
            settingsPage=(node.get_accName(0)??"").Trim()=="Settings";
            return null;
        }
        if(depth>=5 && !settingsPage)return null;
        if(depth==9){
            string label=(node.get_accName(0)??"").Trim();
            return label=="Notice" || label=="Notice. Notice" ? node : null;
        }
        int n=Math.Min(node.accChildCount,80),got;
        if(n<=0)return null;
        object[] items=new object[n];
        if(AccessibleChildren(node,0,n,items,out got)<0)return null;
        for(int i=0;i<got;i++){
            var row=FindNotice(items[i] as IAccessible,depth+1,ref settingsPage);
            if(row!=null)return row;
        }
        return null;
    }
    void OpenNotices(){
        IAccessible root;Guid id=typeof(IAccessible).GUID;bool settingsPage=false;
        if(AccessibleObjectFromWindow(view,unchecked((uint)-4),ref id,out root)!=0 || root==null)return;
        var row=FindNotice(root,0,ref settingsPage);
        if(row==null)return;
        var area=Rect(root);var r=Rect(row);
        if(!area.Contains(r)||r.Height<20||r.Width<80)return;
        noticeDeadline=DateTime.MinValue;
        Tap(r.Left-area.Left+r.Width/2,r.Top-area.Top+r.Height/2);
    }
    void Tick(){
        var h=host.Handle;
        if(!IsWindowVisible(h)||IsIconic(h)){flags.Hide();Hide();return;}
        view=FindWindowEx(h,IntPtr.Zero,"FLUTTERVIEW",null);
        var next=ReadDashboard();
        var now=DateTime.UtcNow;
        if(destination!=""){
            // Keep the rendered home in front until the incoming page fills
            // the view. An incomplete accessibility tree is not a new page.
            if(now<transitionLimit){
                if(now<noticeDeadline){
                    if(next.heading=="Settings" && next.Settled)OpenNotices();
                    return;
                }
                if(next.heading!=destination || !next.Settled)return;
            }
            destination="";
        }
        if(!classic && !next.Ready && data.Ready){
            // On Back the outgoing page moves right before the home controls
            // reappear in MSAA. Reuse the last painted dashboard during that gap.
            // Import Profile File is also titled Add Profile: it is not the
            // options page, so never treat entering it as a Back transition.
            bool leavingOptions=next.addHeading && (now<leavingImportUntil || !next.adding);
            if(!returning && settledPage!="" && !leavingOptions && (next.heading==settledPage || next.heading=="") &&
                next.body.Left>next.area.Left+2 && Math.Abs(next.body.Right-next.area.Right)<=1){
                returning=true;
                SetPicker(null);
                transitionLimit=now.AddSeconds(1);
                flags.Hide();
                Bounds=next.area;
                if(!Visible)Show(host);
                Refresh();
            }
            if(returning && now<transitionLimit)return;
            if(next.heading=="" && Visible && (now-lastHome).TotalMilliseconds<350)return;
        }
        returning=false;
        if(next.Ready)nativeProfileTools=false;
        settledPage=next.Settled && (next.heading=="Select Server" || next.heading=="Settings" ||
            next.heading=="My Profiles" || (next.adding && CanShowImports(next))) ? next.heading : "";
        if(!classic && next.picker && next.Settled &&
            (next.adding?CanShowImports(next):next.link?CanShowLink(next):next.servers.Count>0) &&
            !(next.profiles && nativeProfileTools)){
            flags.Hide();
            SetPicker(next);
            if(Bounds!=next.area)Bounds=next.area;
            if(!Visible)Show(host);
            Invalidate();
            return;
        }
        SetPicker(null);
        if(next.picker && next.rows.Count>0){
            Hide();
            float dpi=GetDpiForWindow(h)/96f;
            flags.rows=next.rows;
            flags.Bounds=new Rectangle(next.area.Left+(int)(3*dpi),next.area.Top,(int)(25*dpi),next.area.Height);
            if(!flags.Visible)flags.Show(host);
            flags.Invalidate();return;
        }
        flags.Hide();
        if(!next.Ready || next.area.Width<240 || next.area.Height<340){Hide();return;}
        lastHome=now;
        data=next;
        RefreshProfileSummary();
        info.Refresh();
        if(pressed=="")announcement=info.Message;
        var target=data.area;
        if(classic){
            float f=GetDpiForWindow(h)/96f;
            target=new Rectangle(target.Right-(int)(110*f),target.Top+(int)(17*f),(int)(98*f),(int)(36*f));
        }
        if(Bounds!=target)Bounds=target;
        if(!Visible){Show(host);Refresh();}
        else Invalidate();
    }
    void Tap(int x,int y){
        IntPtr pos=new IntPtr(x|(y<<16));
        PostMessage(view,0x200,IntPtr.Zero,pos);PostMessage(view,0x201,new IntPtr(1),pos);PostMessage(view,0x202,IntPtr.Zero,pos);
    }
    void Activate(string key){
        if(destination!="" || returning)return;
        if(picker!=null){ActivatePicker(key,false);return;}
        if(key=="info"){
            MessageBox.Show(this,announcement,"UserGuard VPN  ·  Subscription info",MessageBoxButtons.OK,MessageBoxIcon.Information);
            return;
        }
        if(key=="classic"||key=="modern"){classic=!classic;hover="";hint.Hide(this);Tick();Refresh();return;}
        var s=ReadDashboard();if(!s.Ready){refresh=DateTime.MinValue;return;}
        if(key=="settings"){
            double f=GetDpiForWindow(host.Handle)/96.0;
            Navigate("Settings");
            Tap((int)(25*f),(int)(35*f));return;
        }
        if(!s.buttons.ContainsKey(key)){refresh=DateTime.MinValue;return;}
        if(key=="power" && (s.status!=data.status || (s.status!="Connected" && s.status!="Disconnected")))return;
        if(key=="rule"||key=="global"){
            if((key=="global")==s.global)return;
        }
        if(key=="power"||key=="add"||key=="profiles"){
            if(key!="power")Navigate(key=="add"?"Add Profile":"My Profiles");
            s.controls[key].accDoDefaultAction(0);
        }else{
            Rectangle r=s.buttons[key];
            if(!s.area.Contains(r)||r.Height<12){refresh=DateTime.MinValue;return;}
            if(key=="server")Navigate("Select Server");
            Tap(r.Left-s.area.Left+r.Width/2,r.Top-s.area.Top+r.Height/2);
        }
        refresh=DateTime.MinValue;
    }
    void Navigate(string title){
        destination=title;
        transitionLimit=DateTime.UtcNow.AddMilliseconds(title=="Notice"?3000:1400);
        hover="";
        hint.Hide(this);
        refresh=DateTime.MinValue;
    }
    string Hit(Point p){
        if(scale<=0)return "";
        foreach(var b in hits)if(b.Value.Contains((p.X-ox)/scale,(p.Y-oy)/scale))return b.Key;
        return "";
    }
    protected override void OnMouseMove(MouseEventArgs e){
        string id=Hit(e.Location);if(hover==id)return;
        hover=id;Cursor=id==""?Cursors.Default:Cursors.Hand;
        string tip;hint.SetToolTip(this,tips.TryGetValue(id,out tip)?tip:null);Invalidate();
    }
    protected override void OnMouseLeave(EventArgs e){hover="";pressed="";Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){if(e.Button==MouseButtons.Left){pressed=Hit(e.Location);downRow=RowFor(picker,pressed);Invalidate();}}
    protected override void OnMouseUp(MouseEventArgs e){
        if(e.Button==MouseButtons.Right && picker!=null){
            try{ActivatePicker(Hit(e.Location),true);}catch(COMException){refresh=DateTime.MinValue;}
            return;
        }
        string id=pressed;pressed="";Invalidate();
        if(id!=""&&id==Hit(e.Location)){
            try{Activate(id);}catch(COMException){refresh=DateTime.MinValue;}
        }
    }
    public static void Start(string app){
        var thread=new Thread(delegate(){
            try {
            using(var mutex=new Mutex(false,@"Local\UserGuardVPNModernHome")){
                try{if(!mutex.WaitOne(0))return;}catch(AbandonedMutexException){}
                try{
                    for(int i=0;i<120;i++){
                        var h=FindWindowEx(IntPtr.Zero,IntPtr.Zero,"FLUTTER_RUNNER_WIN32_WINDOW","UserGuard VPN");
                        if(h==IntPtr.Zero){Thread.Sleep(200);continue;}
                        int pid; GetWindowThreadProcessId(h,out pid);
                        using(var process=Process.GetProcessById(pid)){
                            if(!String.Equals(process.MainModule.FileName,app,StringComparison.OrdinalIgnoreCase))return;
                            using(var version=new AboutName(h,true))
                            using(var panel=new Dashboard(h,Path.Combine(Path.GetDirectoryName(app),@"data\flutter_assets\assets\images\app_icon_128.png"))){
                                DateTime nextTrayCheck=DateTime.MinValue;
                                string trayState=null;
                                while(!process.HasExited && !panel.IsDisposed){
                                    Application.DoEvents();
                                    if(panel.IsDisposed)break;
                                    if(DateTime.UtcNow>=nextTrayCheck || trayState!=panel.data.status){
                                        trayState=panel.data.status;
                                        // Retry while the runtime starts, and restore the tooltip after Explorer restarts.
                                        nextTrayCheck=DateTime.UtcNow.AddSeconds(TrayLabel.Apply(pid)?30:2);
                                    }
                                    if(DateTime.UtcNow>=panel.refresh){
                                        try{
                                            panel.Tick();
                                            if(panel.Visible||panel.flags.Visible||!IsWindowVisible(h)||IsIconic(h))version.Hide();
                                            else version.RefreshName(panel.view);
                                        }catch(COMException){version.Hide();panel.flags.Hide();}catch(ArgumentException){version.Hide();panel.flags.Hide();}
                                        int delay=panel.picker!=null ? (DateTime.UtcNow<panel.scrollingUntil?12:panel.picker.link?32:65) :
                                            panel.destination!="" || panel.returning || panel.settledPage!="" ? 32 :
                                            version.Visible?75:panel.flags.Visible?95:panel.Visible?310:180;
                                        panel.refresh=DateTime.UtcNow.AddMilliseconds(delay);
                                    }
                                    Thread.Sleep(IsIconic(h)||!IsWindowVisible(h)?80:12);
                                }
                            }
                        }
                        return;
                    }
                }finally{mutex.ReleaseMutex();}
            }
            } catch (Exception ex) {
                Debug.WriteLine(ex.Message);
            }
        });
        thread.SetApartmentState(ApartmentState.STA);thread.Start();
    }
    static Color C(int rgb){return Color.FromArgb(unchecked((int)0xff000000)|rgb);}
    static readonly Color Ink=C(0xf2f7ff),Muted=C(0x9caec9),Line=C(0x233450),Card=C(0x111f36),Blue=C(0x68bfff),Mint=C(0x54e5c4);
    static GraphicsPath Rounded(float x,float y,float w,float h,float r){
        var path=new GraphicsPath();float z=2*r;
        path.AddArc(x,y,z,z,180,90);path.AddArc(x+w-z,y,z,z,270,90);
        path.AddArc(x+w-z,y+h-z,z,z,0,90);path.AddArc(x,y+h-z,z,z,90,90);path.CloseFigure();return path;
    }
    static void Box(Graphics g,float x,float y,float w,float h,float r,Color fill,Color edge){
        using(var path=Rounded(x,y,w,h,r))using(var b=new SolidBrush(fill))using(var p=new Pen(edge,0.9f)){
            g.FillPath(b,path);g.DrawPath(p,path);
        }
    }
    static void TextAt(Graphics g,string value,float x,float cy,float width,float size,Color color,bool bold=false,bool center=false){
        using(var f=new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var b=new SolidBrush(color))using(var fmt=new StringFormat()){
            fmt.Alignment=center?StringAlignment.Center:StringAlignment.Near;fmt.LineAlignment=StringAlignment.Center;
            fmt.Trimming=StringTrimming.EllipsisCharacter;fmt.FormatFlags=StringFormatFlags.NoWrap;
            g.DrawString(value,f,b,new RectangleF(x,cy-size,width,size*2),fmt);
        }
    }
    static void LineAt(Graphics g,Color c,float width,params float[] xy){
        using(var p=new Pen(c,width)){p.StartCap=p.EndCap=LineCap.Round;p.LineJoin=LineJoin.Round;
            var pts=new PointF[xy.Length/2];for(int i=0;i<pts.Length;i++)pts[i]=new PointF(xy[2*i],xy[2*i+1]);g.DrawLines(p,pts);
        }
    }
    static void Circle(Graphics g,float x,float y,float radius,Color fill,Color edge,float thickness=1){
        using(var b=new SolidBrush(fill))using(var p=new Pen(edge,thickness)){
            g.FillEllipse(b,x-radius,y-radius,2*radius,2*radius);g.DrawEllipse(p,x-radius,y-radius,2*radius,2*radius);
        }
    }
    static void Glyph(Graphics g,string s,float x,float y,float size,Color c){
        using(var f=new Font("Segoe MDL2 Assets",size,GraphicsUnit.Pixel))using(var b=new SolidBrush(c))
        using(var fmt=new StringFormat{Alignment=StringAlignment.Center,LineAlignment=StringAlignment.Center}){
            g.DrawString(s,f,b,new PointF(x,y),fmt);
        }
    }
    static void Glow(Graphics g,float x,float y,float radius,Color c){
        using(var path=new GraphicsPath()){
            path.AddEllipse(x-radius,y-radius,2*radius,2*radius);
            using(var brush=new PathGradientBrush(path)){
                brush.CenterColor=c;brush.SurroundColors=new[]{Color.FromArgb(0,c)};g.FillPath(brush,path);
            }
        }
    }
    void Landscape(Graphics g,bool active){
        var st=g.Save();g.SetClip(new RectangleF(0,0,384,270));
        Glow(g,192,158,168,Color.FromArgb(98,active?C(0x007e89):C(0x1054b7)));
        for(int i=0;i<76;i++){
            int x=(i*127+13)%384,y=(i*i*31+71*i+37)%139+68;
            float radius=i%6==0?0.98f:0.48f;
            using(var b=new SolidBrush(Color.FromArgb(55+i%5*20,Blue)))g.FillEllipse(b,x,y,radius*2,radius*2);
        }
        for(int side=0;side<2;side++){
            for(int j=0;j<35;j++){
                float t=j/34f;
                var pts=new PointF[80];
                for(int k=0;k<pts.Length;k++){
                    double x=k*3.1;
                    double wave= Math.Sin(x/37+t*2+side*2)*16+Math.Cos(x/19-t*2+side)*7;
                    double y=133+t*109+0.38*x+wave*(1-t*0.55)-32*Math.Exp(-Math.Pow((x-55-45*t)/36,2));
                    pts[k]=new PointF((float)(side==0?x:384-x),(float)y);
                }
                using(var p=new Pen(Color.FromArgb((int)(104*(1-t)+7),active?Mint:side==0?C(0x457fff):C(0x48ceff)),0.74f))
                    g.DrawLines(p,pts);
            }
        }
        using(var fade=new LinearGradientBrush(new RectangleF(0,170,384,101),Color.FromArgb(0,BackColor),BackColor,90f))g.FillRectangle(fade,0,170,384,100);
        g.Restore(st);
    }
    void InfoCard(Graphics g){
        hits["info"]=new RectangleF(19,178,346,113);
        Color gold=C(0xffce76);
        Box(g,19,178,346,113,15,hover=="info"?C(0x2a3040):C(0x1b2538),hover=="info"?gold:C(0x554937));
        Glyph(g,"\uE7BA",42,198,15,gold);
        TextAt(g,"Info",55,198,120,14,gold,true);
        LineAt(g,Muted,1.5f,340,194,344,198,340,202);
        string text=System.Text.RegularExpressions.Regex.Replace(announcement,@"^(?:📢|⚠|️|\s)+","");
        using(var font=new Font("Segoe UI",13,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(Ink))
        using(var fmt=StringFormat.GenericTypographic){
            float x=35;int y=212;
            foreach(string word in text.Split(new[]{' '},StringSplitOptions.RemoveEmptyEntries)){
                bool flag=System.Text.RegularExpressions.Regex.IsMatch(word,@"^(?:\uD83C[\uDDE6-\uDDFF]){2}$");
                float width=flag?18:g.MeasureString(word,font,10000,fmt).Width;
                if(x+width>349 && x>35){x=35;y+=18;}
                if(y>266)break;
                if(flag)ServerFlags.Draw(g,word,new Rectangle((int)x,y+3,18,13));
                else g.DrawString(word,font,brush,new RectangleF(x,y,349-x,19),fmt);
                x+=width+3.6f;
            }
        }
    }
    void Power(Graphics g,bool online,Color accent){
        float x=192,y=151;
        hits["power"]=new RectangleF(x-66,y-66,132,132);
        Glow(g,x,y,100,Color.FromArgb(hover=="power"?178:118,online?Mint:C(0x167aff)));
        Circle(g,x,y,80,Color.Transparent,Color.FromArgb(50,accent),0.8f);
        Circle(g,x,y,72,Color.FromArgb(180,BackColor),Color.FromArgb(100,accent),1);
        for(int i=0;i<60;i++){
            double a=i*Math.PI/30;
            float r=i%5==0?69:67;
            LineAt(g,Color.FromArgb(i%5==0?180:72,accent),1,
                 x+65*(float)Math.Cos(a),y+65*(float)Math.Sin(a),x+r*(float)Math.Cos(a),y+r*(float)Math.Sin(a));
        }
        float size=pressed=="power"?53:hover=="power"?60:57;
        var rect=new RectangleF(x-size,y-size,size*2,size*2);
        using(var b=new LinearGradientBrush(rect,online?C(0x22d1ae):C(0x439fff),online?C(0x007c81):C(0x2257db),70f))
        using(var p=new Pen(Color.FromArgb(176,Ink),1.2f)){
            g.FillEllipse(b,rect);g.DrawEllipse(p,rect);
        }
        using(var p=new Pen(Color.White,4.2f)){p.StartCap=p.EndCap=LineCap.Round;
            g.DrawArc(p,x-19,y-17,38,38,-55,290);g.DrawLine(p,x,y-22,x,y-1);
        }
    }
    void Rate(Graphics g,bool up,float x){
        Color c=up?C(0xb19aff):Blue;
        float y=320;
        float a=up?-1:1;
        LineAt(g,c,1.7f,x+7,y-6*a,x+7,y+6*a);
        LineAt(g,c,1.7f,x+2,y+a,x+7,y+6*a,x+12,y+a);
        TextAt(g,up?"Upload":"Download",x+19,y,111,12,Muted,true);
        string rate=up?data.up:data.down;
        TextAt(g,rate,x-2,348,143,rate.Length>11?16:20,Ink,true);
        TextAt(g,(up?data.sent:data.received)+" total",x-1,372,136,11.5f,Muted);
    }
    void ActionCard(Graphics g,string key,float x,string icon,string text){
        hits[key]=new RectangleF(x,540,168,54);
        Box(g,x,540,168,54,14,hover==key?C(0x1b3354):Card,hover==key?Blue:Line);
        Glyph(g,icon,x+26,567,17,Blue);
        var summary=profileSummary;
        if(key=="profiles" && summary.server==data.server && summary.expiry.HasValue){
            var date=summary.expiry.Value;
            int days=(date-DateTime.Today).Days;
            string label=(days<0?"Expired ":"Expires ")+date.ToString("d MMM yyyy",System.Globalization.CultureInfo.InvariantCulture);
            TextAt(g,text,x+42,557,121,13,Ink,true);
            TextAt(g,label,x+42,577,121,11.5f,days<0?C(0xff899b):days<=7?C(0xffcb67):Mint,true);
        }else TextAt(g,text,x+42,567,121,13,Ink,true);
    }
    protected override void OnPaint(PaintEventArgs e){
        var g=e.Graphics;g.Clear(BackColor);
        g.SmoothingMode=SmoothingMode.AntiAlias;g.TextRenderingHint=TextRenderingHint.AntiAliasGridFit;
        hits.Clear();
        if(picker!=null){
            if(picker.adding)PaintImports(g);
            else if(picker.link)PaintLink(g);
            else PaintPicker(g);
            return;
        }
        scale=Math.Min(Width/(classic?98f:384),Height/(classic?36f:660));
        ox=(Width-scale*(classic?98:384))/2;oy=(Height-scale*(classic?36:660))/2;
        g.TranslateTransform(ox,oy);g.ScaleTransform(scale,scale);
        if(classic){
            hits["modern"]=new RectangleF(0,0,98,36);
            Glyph(g,"\uE80F",15,18,14,Blue);TextAt(g,"Modern",29,18,68,13,Ink,true);return;
        }
        bool live=data.status=="Connected";Color accent=live?Mint:Blue;
        Landscape(g,live);
        var state=g.Save();
        using(var path=new GraphicsPath()){path.AddEllipse(20,17,34,34);g.SetClip(path);g.DrawImage(logo,new RectangleF(20,17,34,34));}
        g.Restore(state);
        TextAt(g,"UserGuard",63,33,117,19,Ink,true);
        TextAt(g,"VPN",164,34,65,16,Blue,true);
        hits["settings"]=new RectangleF(324,13,42,42);
        Box(g,326,15,38,38,12,hover=="settings"?C(0x1d3859):Card,Line);
        Glyph(g,"\uE713",345,34,19,Ink);
        string detail=live?"Connected for "+data.duration:data.status=="Disconnected"?"Press power to connect":"Please wait…";
        if(announcement.Length>0){
            var saved=g.Save();
            g.TranslateTransform(78,116);g.ScaleTransform(.67f,.67f);g.TranslateTransform(-192,-151);
            Power(g,live,accent);g.Restore(saved);
            hits["power"]=new RectangleF(32,70,92,92);
            TextAt(g,data.status,144,104,217,23,live?Mint:Ink,true);
            TextAt(g,detail,144,133,217,13,Ink);
            InfoCard(g);
        }else{
            Power(g,live,accent);
            TextAt(g,data.status,10,250,364,24,live?Mint:Ink,true,true);
            TextAt(g,detail,10,277,364,13,Muted,false,true);
        }
        Box(g,19,300,346,90,17,Card,Line);
        LineAt(g,Line,1,192,318,192,372);Rate(g,false,36);Rate(g,true,209);
        hits["server"]=new RectangleF(19,404,346,67);
        Box(g,19,404,346,67,16,hover=="server"?C(0x183054):Card,hover=="server"?Blue:Line);
        if(!ServerFlags.Draw(g,data.server)){Circle(g,55,437,20,C(0x17365c),C(0x224570));Glyph(g,"\uE774",55,437,21,Blue);}
        TextAt(g,"Current server",86,425,202,11.5f,Muted);
        TextAt(g,data.server,85,447,233,15,Ink,true);
        LineAt(g,Muted,1.7f,338,432,343,437,338,442);
        Box(g,19,484,346,44,13,Card,Line);
        for(int i=0;i<2;i++){
            bool sel=data.global==(i==1);float x=24+i*170;
            var key=i==0?"rule":"global";hits[key]=new RectangleF(x,487,166,38);
            if(sel||hover==key)Box(g,x,489,166,34,10,sel?C(0x194171):C(0x1b2b47),sel?C(0x2a5b91):Line);
            Glyph(g,i==0?"\uE8FD":"\uE774",x+54,506,14,sel?Blue:Muted);
            TextAt(g,i==0?"Rule":"Global",x+67,506,89,13,sel?Ink:Muted,true);
        }
        ActionCard(g,"profiles",19,"\uE8F1","My profiles");
        ActionCard(g,"add",197,"\uE710","Add profile");
        hits["classic"]=new RectangleF(97,603,190,49);
        Glyph(g,"\uE80A",139,626,14,hover=="classic"?Blue:Muted);
        TextAt(g,"Classic view",154,626,105,12.5f,hover=="classic"?Blue:Muted,true);
        LineAt(g,Line,1,23,626,104,626);LineAt(g,Line,1,280,626,361,626);
    }
}

