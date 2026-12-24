using System;
using System.Drawing;
using System.Text.RegularExpressions;
using Accessibility;

internal sealed partial class Dashboard {
    bool nativeProfileTools;

    internal sealed class ProfileCard {
        public string title, count, usage="", updated="", expires="";
        public Rectangle header, update, toggle;
        public bool enabled;
    }

    // The Flutter profile group owns the traffic label. Its children describe
    // the title, switch and optional update and expiry actions.
    static ProfileCard ReadProfileCard(IAccessible node,PickerRow row){
        int n=Math.Min(8,node.accChildCount),got;
        if(n<2 || Regex.IsMatch(row.name,@"^\d+\s*\n"))return null;
        var children=new object[n];
        if(AccessibleChildren(node,0,n,children,out got)<0)return null;
        var card=new ProfileCard();
        for(int i=0;i<got;i++){
            var child=children[i] as IAccessible;
            if(child==null)continue;
            int role=Convert.ToInt32(child.get_accRole(0));
            if(role==44){
                card.toggle=Rect(child);
                card.enabled=(Convert.ToInt32(child.get_accState(0)) & 16)!=0;
            }else if(role==41){
                string text=(child.get_accName(0)??"").Trim();
                if(i==0){
                    var match=Regex.Match(text,@"(?:^|\n)([^\n]+?)\[(\d+)\](?:\. |$)");
                    if(!match.Success)return null;
                    card.title=match.Groups[1].Value.Trim();
                    card.count=match.Groups[2].Value;
                    card.header=Rect(child);
                }else{
                    var date=Regex.Match(text,@"^\d{1,4}[/.-]\d{1,2}[/.-]\d{1,4}(?:\s+\d{1,2}:\d{2})?");
                    if(date.Success && date.Value.Contains(":")){
                        card.updated=date.Value;
                        card.update=Rect(child);
                    }else if(date.Success)card.expires=date.Value;
                }
            }
        }
        if(card.header.IsEmpty || card.toggle.IsEmpty)return null;
        if(Regex.IsMatch(row.name,@"^[↑↓\d.,/\sA-Za-z-]+$"))card.usage=row.name;
        return card;
    }

    void ActivateProfile(Snapshot page,PickerRow row,PickerRow shown,char action){
        var a=shown.profile;
        var b=row.profile;
        if(a==null || b==null || a.title!=b.title || a.count!=b.count ||
           a.enabled!=b.enabled || a.header!=b.header || a.toggle!=b.toggle)return;
        Rectangle cell;
        switch(action){
            case 'v':case 'r':cell=b.header;break;
            case 'e':cell=b.toggle;break;
            case 'u':if(a.update!=b.update)return;cell=b.update;break;
            case 't':ShowProfileTools();return;
            default:return;
        }
        if(cell.IsEmpty || !page.body.Contains(cell))return;
        Tap(cell.Left+cell.Width/2-page.area.Left,cell.Top+cell.Height/2-page.area.Top);
        refresh=DateTime.MinValue;
    }

    void ShowProfileTools(){
        nativeProfileTools=true;
        SetPicker(null);
        Hide();
    }

    // Expand the cards into spare space only when the complete list fits.
    // For a scrollable list, retain the native viewport and row positions.
    bool PaintProfileOverview(Graphics g,float w,float top){
        var rows=picker.servers;
        if(!rows[0].search || rows[0].bounds.Top!=picker.body.Top)return false;
        for(int i=1;i<rows.Count;i++){
            if(rows[i].profile==null || rows[i].bounds.Bottom>=picker.body.Bottom-1)return false;
        }
        float start=top+66;
        const float step=186;
        if(start+(rows.Count-1)*step+52>Height/scale)return false;
        DrawPickerRow(g,rows[0],0,w,top+30,40);
        if(rows.Count==1){
            Glyph(g,"\uE8B7",w/2,start+59,36,Blue);
            TextAt(g,"No profiles",16,start+103,w-32,17,Ink,true,true);
            TextAt(g,"Use the three dots above to add a profile.",16,start+133,w-32,13,Muted,false,true);
            return true;
        }
        for(int i=1;i<rows.Count;i++)
            DrawProfileCard(g,rows[i],i,w,start+(i-1)*step,174,true);
        float toolsY=start+(rows.Count-1)*step+16;
        hits["tools"]=new RectangleF(w/2-80,toolsY-17,160,34);
        Glyph(g,"\uE90F",w/2-56,toolsY,14,Blue);
        TextAt(g,"Classic tools",w/2-46,toolsY,112,13,hover=="tools"?Blue:Muted,true,true);
        return true;
    }

    void DrawProfileCard(Graphics g,PickerRow row,int index,float w,float y,float h,bool full){
        if(h<20)return;
        var card=row.profile;
        string id="r"+index;
        float left=28,right=w-28;
        Color accent=card.enabled?Mint:Muted;
        Box(g,14,y,w-28,h,Math.Min(16,h/2),Card,hover==id?Blue:Line);
        float cy=y+(full?34:24);
        Circle(g,45,cy,17,C(0x183859),C(0x254f76));
        Glyph(g,"\uE774",45,cy,18,Blue);
        string title=Regex.IsMatch(card.title,@"(?i)://|/s/")?"VPN profile":card.title;
        TextAt(g,title,72,cy-9,w-156,15,Ink,true);
        TextAt(g,card.count+(card.count=="1"?" node":" nodes")+
            (card.enabled?"  \u00B7  Enabled":"  \u00B7  Disabled"),72,cy+11,w-150,11.5f,accent,true);
        if(picker.body.Contains(card.toggle)){
            hits["e"+index]=new RectangleF(right-43,cy-17,47,34);
            Box(g,right-38,cy-11,38,22,11,card.enabled?Mint:C(0x394963),hover=="e"+index?Ink:Line);
            float x=right-(card.enabled?11:27);
            Circle(g,x,cy,8,card.enabled?BackColor:Ink,Color.Transparent);
        }
        bool expanded=index+1<picker.servers.Count && picker.servers[index+1].server;
        if(picker.body.Contains(card.header))
            hits[id]=new RectangleF(left,y+4,w-105,full?56:40);
        if(!full){
            if(h>=69)TextAt(g,card.usage!=""?card.usage:card.updated,left,y+56,w-146,11.5f,Muted);
            if(h>=86 && card.expires!="")TextAt(g,"Expires "+card.expires,left,y+76,w-146,11,Muted);
            if(h>=65){
                TextAt(g,"Tools",right-88,y+55,52,12,Blue,true,true);
                hits["t"+index]=new RectangleF(right-88,y+42,52,26);
                Glyph(g,expanded?"\uE70E":"\uE70D",right-14,y+55,13,Blue);
                if(picker.body.Contains(card.header))
                    hits["v"+index]=new RectangleF(right-31,y+42,33,26);
            }
            return;
        }
        LineAt(g,Line,1,left,y+62,right,y+62);
        if(card.usage!=""){
            Glyph(g,"\uE9D9",left+7,y+81,14,Blue);
            TextAt(g,card.usage,left+22,y+81,w-82,12,Ink,true);
        }
        if(card.updated!="")TextAt(g,"Updated "+card.updated,left,y+105,w*.54f,11,Muted);
        if(card.expires!="")TextAt(g,"Expires "+card.expires,w*.615f,y+105,w*.385f-20,11,Muted,false,true);
        float by=y+141;
        bool refreshable=!card.update.IsEmpty && picker.body.Contains(card.update);
        float bw=refreshable?(w-66)/2:w-56;
        Box(g,left,by-17,bw,34,10,hover=="v"+index?C(0x205386):C(0x16385c),C(0x245783));
        Glyph(g,"\uE70D",left+bw/2-46,by,12,Blue);
        TextAt(g,"Show nodes",left+12,by,bw-12,12.5f,Ink,true,true);
        hits["v"+index]=new RectangleF(left,by-17,bw,34);
        if(refreshable){
            Box(g,right-bw,by-17,bw,34,10,hover=="u"+index?C(0x1c3351):Card,Line);
            Glyph(g,"\uE72C",right-bw/2-35,by,13,Blue);
            TextAt(g,"Refresh",right-bw+12,by,bw-12,12.5f,Blue,true,true);
            hits["u"+index]=new RectangleF(right-bw,by-17,bw,34);
        }
    }
}
