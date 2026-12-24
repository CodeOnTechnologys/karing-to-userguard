using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using Accessibility;

internal sealed partial class Dashboard {
    internal sealed class LinkControl {
        internal Rectangle bounds,target;
        internal string label="",value="";
        internal int role;
        internal bool edit,toggle,on,focused;
    }

    static void ReadLinkField(IAccessible node,Snapshot page){
        if(Convert.ToInt32(node.get_accRole(0))!=42)return;
        var rect=Rect(node);
        if(rect.Width<page.area.Width/2 || rect.Height<20)return;
        page.linkFields.Add(new LinkControl{
            bounds=rect,target=rect,role=42,edit=true,
            label=(node.get_accName(0)??"").Trim(),value=node.get_accValue(0)??"",
            focused=(Convert.ToInt32(node.get_accState(0))&4)!=0
        });
    }

    static void ReadLinkControl(IAccessible node,Snapshot page){
        var box=Rect(node);
        if(box.Width<page.area.Width/2 || box.Height<=0)return;
        int role=Convert.ToInt32(node.get_accRole(0));
        if(role!=20 && role!=41 && role!=42 && role!=43 && role!=44)return;
        string name=(node.get_accName(0)??"").Trim();
        if(name=="" && role!=44)return;
        int state=Convert.ToInt32(node.get_accState(0));
        var c=new LinkControl{
            bounds=box,target=box,role=role,label=name,value="",
            on=(state&16)!=0,focused=(state&4)!=0
        };
        if(role==42){
            c.edit=true;
            c.value=node.get_accValue(0)??"";
        }else if(role==44){
            c.toggle=true;
            int width=Math.Max(box.Height*4/3,60);
            if(width<box.Width)c.target=new Rectangle(box.Right-width,box.Top,width,box.Height);
        }else{
            int count=Math.Min(4,node.accChildCount),got;
            if(count>0){
                object[] children=new object[count];
                if(AccessibleChildren(node,0,count,children,out got)>=0){
                    for(int i=0;i<got;i++){
                        var child=children[i] as IAccessible;
                        if(child==null)continue;
                        if(Convert.ToInt32(child.get_accRole(0))==44){
                            c.toggle=true;c.target=Rect(child);
                            c.on=(Convert.ToInt32(child.get_accState(0))&16)!=0;
                            break;
                        }
                    }
                }
            }
            if(!c.toggle){
                int split=name.IndexOf('\n');
                if(split>=0){
                    c.label=name.Substring(0,split).Trim();
                    c.value=name.Substring(split+1).Trim();
                }
            }
        }
        if(c.label=="" && c.value=="")return;
        page.linkRows.Add(c);
    }

    static bool CanShowLink(Snapshot page){
        if(page==null || !page.link || page.linkFields.Count<2 || page.area.Width<=0)return false;
        foreach(var field in page.linkFields)
            if(field.bounds.Width<page.area.Width/2 || field.bounds.Height<20)return false;
        return true;
    }

    void ActivateLink(Snapshot page,string key){
        if(!CanShowLink(page))return;
        float dpi=GetDpiForWindow(host.Handle)/96f;
        if(key=="save"){
            Tap(page.area.Width-(int)(25*dpi),(int)(35*dpi));
            refresh=DateTime.MinValue;
            return;
        }
        LinkControl shown=null,live=null;
        int index;
        if(key.Length<2 || !int.TryParse(key.Substring(1),out index))return;
        if(key[0]=='f'){
            if(index<0 || index>=page.linkFields.Count || index>=picker.linkFields.Count)return;
            live=page.linkFields[index];shown=picker.linkFields[index];
        }else if(key[0]=='r'){
            if(index<0 || index>=page.linkRows.Count || index>=picker.linkRows.Count)return;
            live=page.linkRows[index];shown=picker.linkRows[index];
        }else return;
        if(live.label!=shown.label || live.role!=shown.role || live.bounds!=shown.bounds)return;
        Rectangle target=live.toggle && !live.target.IsEmpty?live.target:live.bounds;
        Rectangle box=Rectangle.Intersect(target,page.body);
        if(box.IsEmpty || box.Height<6)return;
        Tap(box.Left+box.Width/2-page.area.Left,box.Top+box.Height/2-page.area.Top);
        refresh=DateTime.MinValue;
    }

    static void TextBlock(Graphics g,string value,float x,float y,float width,float height,
                          float size,Color color,bool bold){
        using(var font=new Font(bold?"Segoe UI Semibold":"Segoe UI",size,FontStyle.Regular,GraphicsUnit.Pixel))
        using(var brush=new SolidBrush(color))
        using(var fmt=new StringFormat()){
            fmt.Alignment=StringAlignment.Near;fmt.LineAlignment=StringAlignment.Near;
            fmt.Trimming=StringTrimming.EllipsisCharacter;
            fmt.FormatFlags=StringFormatFlags.LineLimit|StringFormatFlags.NoClip;
            g.DrawString(value,font,brush,new RectangleF(x,y,width,height),fmt);
        }
    }

    static string LinkIcon(string label){
        if(label.StartsWith("Website",StringComparison.OrdinalIgnoreCase))return "\uE774";
        if(label.StartsWith("UserAgent",StringComparison.OrdinalIgnoreCase))return "\uE77B";
        if(label.StartsWith("X-HWID",StringComparison.OrdinalIgnoreCase))return "\uE72E";
        if(label.IndexOf("password",StringComparison.OrdinalIgnoreCase)>=0)return "\uE72E";
        if(label.Equals("Filter",StringComparison.OrdinalIgnoreCase))return "\uE71C";
        if(label.IndexOf("diversion",StringComparison.OrdinalIgnoreCase)>=0)return "\uE8AB";
        if(label.IndexOf("download",StringComparison.OrdinalIgnoreCase)>=0)return "\uE896";
        if(label.IndexOf("interval",StringComparison.OrdinalIgnoreCase)>=0)return "\uE823";
        if(label.IndexOf("reload",StringComparison.OrdinalIgnoreCase)>=0)return "\uE72C";
        if(label.IndexOf("latency",StringComparison.OrdinalIgnoreCase)>=0)return "\uE945";
        if(label.IndexOf("remove",StringComparison.OrdinalIgnoreCase)>=0)return "\uE74D";
        if(label.IndexOf("dns",StringComparison.OrdinalIgnoreCase)>=0)return "\uE774";
        return "\uE8A7";
    }

    void DrawLinkInput(Graphics g,RectangleF rect,string label,string value,string placeholder,
                       bool focused,bool compact,string key){
        Box(g,rect.X,rect.Y,rect.Width,rect.Height,compact?11:14,
            focused?C(0x122c4a):Card,focused?Blue:Line);
        TextAt(g,label,rect.X+13,rect.Y+(compact?10:14),rect.Width-26,compact?10.5f:11.5f,
            focused?Blue:Muted,true);
        string display=value==""?placeholder:value;
        TextBlock(g,display,rect.X+13,rect.Y+(compact?20:27),rect.Width-26,
            Math.Max(11,rect.Height-(compact?22:32)),compact?12:13,
            value==""?Muted:Ink,false);
        hits[key]=new RectangleF(rect.X,rect.Y,rect.Width,rect.Height);
    }

    void PaintLink(Graphics g){
        scale=Math.Min(GetDpiForWindow(host.Handle)/96f,Width/340f);
        ox=oy=0;
        g.ScaleTransform(scale,scale);
        float w=Width/scale,h=Height/scale;
        float top=(picker.body.Top-picker.area.Top)/scale;
        float bottom=(picker.body.Bottom-picker.area.Top)/scale;
        if(top<48)top=62;
        if(bottom<=top+100 || bottom>h)bottom=h;
        float mid=top/2;
        Glow(g,w*.25f,0,w*.65f,Color.FromArgb(58,C(0x125297)));
        PickerTool(g,"back","\uE72B",30,mid);
        TextAt(g,"Add Profile Link",56,mid,w-180,19,Ink,true);
        var save=new RectangleF(w-94,mid-16,80,32);
        hits["save"]=save;
        Box(g,save.X,save.Y,save.Width,save.Height,11,
            hover=="save"?C(0x1b4d86):pressed=="save"?C(0x173d6b):C(0x14345b),
            hover=="save"?Blue:C(0x2b5f9c));
        Glyph(g,"\uE73E",save.X+20,mid,13,hover=="save"?Ink:Blue);
        TextAt(g,"Save",save.X+30,mid,save.Width-38,13,Ink,true);
        LineAt(g,Line,1,14,top-1,w-14,top-1);
        g.SetClip(new RectangleF(0,top,w,Math.Max(0,bottom-top)));
        var viewport=new RectangleF(0,top,w,Math.Max(0,bottom-top));
        for(int i=0;i<picker.linkFields.Count;i++){
            var field=picker.linkFields[i];
            float y=(field.bounds.Top-picker.area.Top)/scale;
            float fh=field.bounds.Height/scale;
            var rect=new RectangleF(15,y,w-30,fh);
            if(rect.Bottom<=top || rect.Top>=bottom)continue;
            string placeholder=i==0
                ?"Paste a subscription URL or profile text"
                :"Required";
            string key="f"+i;
            DrawLinkInput(g,rect,field.label,field.value,placeholder,field.focused,false,key);
            RectangleF visible=RectangleF.Intersect(rect,viewport);
            if(visible.Height>=6)hits[key]=visible;else hits.Remove(key);
        }
        for(int i=0;i<picker.linkRows.Count;i++){
            var row=picker.linkRows[i];
            float nativeY=(row.bounds.Top-picker.area.Top)/scale;
            float natural=row.bounds.Height/scale;
            float rh=Math.Min(38,Math.Max(22,natural-6));
            float y=nativeY+2;
            var rect=new RectangleF(15,y,w-30,rh);
            if(rect.Bottom<=top || rect.Top>=bottom)continue;
            string key="r"+i;
            if(row.edit){
                DrawLinkInput(g,rect,row.label,row.value,"Optional",row.focused,true,key);
                RectangleF editVisible=RectangleF.Intersect(rect,viewport);
                if(editVisible.Height>=6)hits[key]=editVisible;else hits.Remove(key);
                continue;
            }
            bool hot=hover==key,down=pressed==key;
            Box(g,rect.X,rect.Y,rect.Width,rect.Height,12,
                down?C(0x20416a):hot?C(0x1b3251):Card,hot?Blue:Line);
            float cy=y+rh/2;
            Color accent=row.toggle?(row.on?Mint:C(0xb9a4ff)):Blue;
            Box(g,29,cy-15,30,30,10,Color.FromArgb(23,accent),Color.FromArgb(54,accent));
            Glyph(g,LinkIcon(row.label),44,cy,14,accent);
            if(row.toggle){
                float right=w-28;
                TextBlock(g,row.label,68,y+5,right-64-68,rh-10,11.5f,Ink,true);
                Box(g,right-38,cy-11,38,22,11,row.on?Mint:C(0x394963),
                    hot?Ink:Line);
                float knob=right-(row.on?11:27);
                Circle(g,knob,cy,8,row.on?BackColor:Ink,Color.Transparent);
            }else if(row.value!=""){
                float valueWidth=150;
                float valueX=w-46-valueWidth;
                TextAt(g,row.label,68,cy-8,Math.Max(50,valueX-76),12,Ink,true);
                TextAt(g,RegexValue(row.value),valueX,cy+9,valueWidth,10.5f,Muted,false,true);
                Glyph(g,"\uE76C",w-31,cy,12,hot?Blue:Muted);
            }else{
                TextAt(g,row.label,68,cy,w-68-48,12.5f,Ink,true);
                Glyph(g,"\uE76C",w-31,cy,12,hot?Blue:Muted);
            }
            RectangleF visible=RectangleF.Intersect(rect,viewport);
            if(visible.Height>=6)hits[key]=visible;
        }
        float fadeTop=Math.Max(top,bottom-26);
        if(bottom-fadeTop>2){
            using(var fade=new LinearGradientBrush(new RectangleF(0,fadeTop,w,bottom-fadeTop),
                Color.FromArgb(0,BackColor),BackColor,90f))
                g.FillRectangle(fade,0,fadeTop,w,bottom-fadeTop);
        }
    }

    static string RegexValue(string value){
        return value.Replace("\r","").Replace("\n"," \u00B7 ");
    }
}
