using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Accessibility;

internal sealed partial class Dashboard {
    sealed class ImportAction {
        internal readonly string label, detail, icon;
        internal readonly Color color;
        internal ImportAction(string label,string detail,string icon,int color){
            this.label=label;
            this.detail=detail;
            this.icon=icon;
            this.color=C(color);
        }
    }

    static readonly ImportAction[] imports={
        new ImportAction("Add Profile Link","Enter a subscription URL or profile text","\uE71B",0x68bfff),
        new ImportAction("Import From Clipboard","Use a link or configuration you copied","\uE77F",0x54e5c4),
        new ImportAction("Import Profile File","Choose a local configuration file","\uE8B7",0xffc875),
        new ImportAction("Scan QR Code","Read a profile from a QR code","",0xb9a4ff),
        new ImportAction("Custom","Create a profile for manual setup","\uE710",0x68bfff),
        new ImportAction("WARP","Create a WARP profile","\uE753",0xffab6a),
        new ImportAction("Backup and Sync","Manage backups and sync your settings","\uE895",0x54e5c4)
    };

    static void ReadImportAction(IAccessible node,Snapshot page){
        if(Convert.ToInt32(node.get_accRole(0))!=41)return;
        string name=(node.get_accName(0)??"").Trim();
        if(name!="")page.buttons[name]=Rect(node);
    }

    // The file import screen is also titled Add Profile. Require the actual
    // option rows before treating an Add Profile heading as this page.
    static bool IsImportPage(Snapshot page){
        if(page==null || !page.addHeading)return false;
        int count=0;
        foreach(var item in imports)
            if(page.buttons.ContainsKey(item.label))count++;
        return count==page.buttons.Count && page.buttons.ContainsKey("Add Profile Link") &&
            page.buttons.ContainsKey("Backup and Sync");
    }

    // Keep the native page if an update introduces other options or a small
    // viewport clips the actions. Never substitute a position for a label.
    static bool CanShowImports(Snapshot page){
        if(!IsImportPage(page))return false;
        foreach(var item in imports){
            Rectangle box;
            if(!page.buttons.TryGetValue(item.label,out box))continue;
            if(!page.body.Contains(box) || box.Height<20 || box.Width<page.area.Width/2)return false;
        }
        return true;
    }

    void ActivateImport(Snapshot page,string key){
        Rectangle shown,live;
        if(!CanShowImports(page) || !picker.buttons.TryGetValue(key,out shown) ||
           !page.buttons.TryGetValue(key,out live) || shown!=live)return;
        Tap(live.Left+live.Width/2-page.area.Left,live.Top+live.Height/2-page.area.Top);
        leavingImportUntil=DateTime.UtcNow.AddMilliseconds(1200);
        refresh=DateTime.MinValue;
    }

    static void DrawQrIcon(Graphics g,float x,float y,Color color){
        using(var pen=new Pen(color,1.6f))
        using(var brush=new SolidBrush(color)){
            foreach(var point in new[]{new Point(-9,-9),new Point(2,-9),new Point(-9,2)}){
                g.DrawRectangle(pen,x+point.X,y+point.Y,7,7);
                g.FillRectangle(brush,x+point.X+2.5f,y+point.Y+2.5f,2,2);
            }
            g.FillRectangle(brush,x+2,y+2,3,3);
            g.FillRectangle(brush,x+7,y+2,3,5);
            g.FillRectangle(brush,x+2,y+7,5,3);
        }
    }

    void PaintImports(Graphics g){
        int count=picker.buttons.Count;
        scale=Math.Min(GetDpiForWindow(host.Handle)/96f,Math.Min(Width/340f,Height/(126f+count*62)));
        ox=oy=0;
        g.ScaleTransform(scale,scale);
        float w=Width/scale,h=Height/scale;
        Glow(g,w*.25f,0,w*.65f,Color.FromArgb(58,C(0x125297)));
        PickerTool(g,"back","\uE72B",30,31);
        TextAt(g,"Add Profile",56,31,w-120,19,Ink,true);
        g.DrawImage(logo,w-50,15,32,32);
        LineAt(g,Line,1,14,61,w-14,61);
        float step=Math.Min(79,(h-126)/count);
        float y=76;
        foreach(var item in imports){
            if(!picker.buttons.ContainsKey(item.label))continue;
            bool primary=item==imports[0],backup=item==imports[imports.Length-1];
            if(backup){
                LineAt(g,Line,1,19,y+5,w-19,y+5);
                y+=19;
            }
            bool hot=hover==item.label,down=pressed==item.label;
            float height=step-8+(primary?8:0),cy=y+height/2;
            var rect=new RectangleF(15,y,w-30,height);
            hits[item.label]=rect;
            Color edge=hot?item.color:primary?C(0x316db0):Line;
            Box(g,rect.X,rect.Y,rect.Width,rect.Height,15,down?C(0x20416a):hot?C(0x1b3251):primary?C(0x123058):Card,edge);
            if(primary){
                using(var path=Rounded(rect.X+1,y+1,rect.Width-2,height-2,14))
                using(var fill=new LinearGradientBrush(rect,Color.FromArgb(90,C(0x1264bd)),Color.Transparent,0f))
                    g.FillPath(fill,path);
            }
            float size=primary?21:19;
            Box(g,48-size,cy-size,2*size,2*size,12,Color.FromArgb(primary?52:23,item.color),Color.FromArgb(54,item.color));
            if(item.icon=="")DrawQrIcon(g,48,cy,item.color);
            else Glyph(g,item.icon,48,cy,primary?21:18,item.color);
            TextAt(g,item.label,81,cy-10,w-130,primary?15:14,Ink,true);
            TextAt(g,item.detail,81,cy+11,w-128,11.5f,primary?C(0xc9e5ff):Muted);
            Glyph(g,"\uE76C",w-36,cy,13,hot||primary?item.color:Muted);
            y+=height+8;
        }
        if(y+32<h){
            Glyph(g,"\uE72E",w/2-114,y+18,13,Muted);
            TextAt(g,"Keep your subscription link private.",w/2-105,y+18,224,12,Muted,false,true);
        }
    }
}
