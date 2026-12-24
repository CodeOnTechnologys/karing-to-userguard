using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Accessibility;

// A display-only label owned by our Flutter window. It follows the requested
// row rather than using fixed screen coordinates. No input is accepted.
internal sealed class AboutName : Form {
    sealed class OwnerWindow : IWin32Window {
        public IntPtr Handle { get; private set; }
        public OwnerWindow(IntPtr handle) { Handle = handle; }
    }
    readonly OwnerWindow owner;
    readonly bool version;
    readonly HashSet<string> headings = new HashSet<string>();
    readonly HashSet<string> names = new HashSet<string>();
    [DllImport("user32.dll")] static extern IntPtr GetDC(IntPtr window);
    [DllImport("user32.dll")] static extern int ReleaseDC(IntPtr window, IntPtr dc);
    [DllImport("gdi32.dll")] static extern uint GetPixel(IntPtr dc,int x,int y);
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr window);
    [DllImport("user32.dll")] static extern IntPtr GetForegroundWindow();
    [DllImport("oleacc.dll")] static extern int AccessibleChildren(IAccessible node,int start,int count,
        [Out,MarshalAs(UnmanagedType.LPArray,SizeParamIndex=2)] object[] items,out int got);
    [DllImport("oleacc.dll")] static extern int AccessibleObjectFromWindow(IntPtr window, uint id,
        ref Guid iid, [MarshalAs(UnmanagedType.Interface)] out IAccessible root);

    public AboutName(IntPtr window,bool version=false) {
        this.version=version;
        owner = new OwnerWindow(window);
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("AboutLabels"))
        using (var reader = new StreamReader(stream)) {
            string line;
            while ((line = reader.ReadLine()) != null) {
                var parts = line.Split('\t');
                headings.Add(parts[0]);
                names.Add(parts[1]);
            }
        }
        FormBorderStyle = FormBorderStyle.None;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.Manual;
        AutoScaleMode = AutoScaleMode.None;
        DoubleBuffered = true;
        AccessibleName = version ? Application.ProductVersion : "UserGuard VPN";
    }
    protected override bool ShowWithoutActivation { get { return true; } }
    protected override CreateParams CreateParams {
        get {
            var cp=base.CreateParams;
            cp.ExStyle |= 0x08000000 | 0x80 | 0x20; // no activate, tool window, transparent
            return cp;
        }
    }
    protected override void WndProc(ref Message m) {
        if (m.Msg == 0x84) { m.Result = new IntPtr(-1); return; }
        base.WndProc(ref m);
    }
    protected override void OnPaint(PaintEventArgs e) {
        float size = Math.Min(Height * 0.53f, Width / 7.4f);
        using (var font=new Font("Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel)) {
            TextRenderer.DrawText(e.Graphics, AccessibleName, font, ClientRectangle,
                ForeColor, TextFormatFlags.Right | TextFormatFlags.VerticalCenter |
                TextFormatFlags.SingleLine | TextFormatFlags.NoPadding);
        }
    }
    static Rectangle LocationOf(IAccessible node) {
        int x,y,w,h;
        node.accLocation(out x,out y,out w,out h,0);
        return new Rectangle(x,y,w,h);
    }
    bool about;
    Rectangle row, viewport;
    void Inspect(IAccessible node,int depth) {
        if (node==null || depth>12 || !row.IsEmpty) return;
        int role=Convert.ToInt32(node.get_accRole(0));
        if (role==41) {
            var label=(node.get_accName(0)??"").Trim();
            if (depth==5 && headings.Contains(label)) about=true;
            if (about && depth>5) {
                if(version){
                    if(System.Text.RegularExpressions.Regex.IsMatch(label,@"\s(?:1\.2\.29[.+]3211|0\.0\.0?2(?:[.+]0)?)$"))
                        row=LocationOf(node);
                }else if(label.EndsWith("Karing",StringComparison.Ordinal)
                    && names.Contains(label.Substring(0,label.Length-6).Trim())) row=LocationOf(node);
            }
        }
        if (!about && depth>=5) return;
        if (depth==5 && role==20 && about) viewport=LocationOf(node);
        int n=Math.Min(60,node.accChildCount), got;
        if(n<=0)return;
        var items=new object[n];
        if(AccessibleChildren(node,0,n,items,out got)<0)return;
        for(int i=0;i<got && row.IsEmpty;i++) Inspect(items[i] as IAccessible,depth+1);
    }
    public void RefreshName(IntPtr view) {
        if (view==IntPtr.Zero || GetForegroundWindow()!=owner.Handle) {Hide();return;}
        Guid id=typeof(IAccessible).GUID; IAccessible root;
        if(AccessibleObjectFromWindow(view,unchecked((uint)-4),ref id,out root)!=0 || root==null) { Hide();return; }
        about=false; row=Rectangle.Empty; viewport=Rectangle.Empty;
        Inspect(root,0);
        double scale=GetDpiForWindow(owner.Handle)/96.0;
        if(!about || row.Height<44*scale || row.Width<175*scale || !viewport.Contains(row)) {Hide();return;}
        int width=Math.Min(row.Width/2,(int)(130*scale));
        int height=(int)Math.Round(27*scale);
        var target=new Rectangle(row.Right-width-(int)(5*scale),row.Top+(row.Height-height)/2,width,height);
        var origin=LocationOf(root);
        var dc=GetDC(view);
        uint color=GetPixel(dc,target.Left-origin.Left-2,target.Top-origin.Top+2);
        ReleaseDC(view,dc);
        if(color==0xffffffff) {Hide();return;}
        var bg=ColorTranslator.FromWin32((int)color);
        BackColor=bg;
        ForeColor=bg.GetBrightness()>0.5 ? Color.FromArgb(25,32,34) : Color.WhiteSmoke;
        if(Bounds!=target)Bounds=target;
        if(!Visible)Show(owner);
    }
}
