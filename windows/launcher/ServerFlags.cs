using System;
using System.Globalization;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Text.RegularExpressions;

internal static class ServerFlags {
    static readonly Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
    static readonly Bitmap atlas;
    static ServerFlags(){
        using(var stream=Assembly.GetExecutingAssembly().GetManifestResourceStream("Flags.png"))
        using(var source=Image.FromStream(stream))atlas=new Bitmap(source);
        foreach(var culture in CultureInfo.GetCultures(CultureTypes.SpecificCultures)){
            try{
                var region=new RegionInfo(culture.Name);
                var code=region.TwoLetterISORegionName;
                if(code.Length==2)names[Normalize(region.EnglishName)]=code;
            }catch(ArgumentException){}
        }
        foreach(var group in new[]{"GB UK Britain England London","US USA America","JP Tokyo Osaka","SG Singapore","DE Germany Frankfurt","NL Netherlands Holland Amsterdam","FR Paris","HK HongKong","KR Korea Seoul","TW Taiwan Taipei","AE UAE Dubai","IN India Mumbai","CA Toronto","AU Sydney","TH Bangkok","VN Vietnam","RU Russia","TR Turkey Türkiye Istanbul","CZ Czechia","MO Macau","BD Dhaka","CH Zurich","SE Stockholm","FI Helsinki","PL Warsaw","ES Madrid","IT Milan","BR Brazil","ID Jakarta"}){
            var entries=group.Split(' ');
            for(int i=1;i<entries.Length;i++)names[entries[i]]=entries[0];
        }
        names["South Korea"]="KR";names["North Korea"]="KP";
        names["United States"]="US";names["United Kingdom"]="GB";names["Hong Kong"]="HK";
        names["New York"]="US";names["Los Angeles"]="US";names["San Francisco"]="US";
    }
    static string Normalize(string value){return Regex.Replace(value,@"[^\p{L}]+"," ").Trim();}
    internal static string Resolve(string value){
        var emoji=Regex.Match(value,@"\uD83C([\uDDE6-\uDDFF])\uD83C([\uDDE6-\uDDFF])");
        if(emoji.Success)return new string(new[]{(char)(emoji.Groups[1].Value[0]-0xDDE6+'A'),(char)(emoji.Groups[2].Value[0]-0xDDE6+'A')});
        var words=Normalize(value).Split(' ');
        string code;
        for(int i=0;i<words.Length;i++){
            for(int count=Math.Min(6,words.Length-i);count>0;count--)
                if(names.TryGetValue(String.Join(" ",words,i,count),out code))return code;
        }
        foreach(string word in words){
            if(!Regex.IsMatch(word,"^[A-Z]{2}$") || word=="HY" || word=="SS" || word=="WS" || word=="IP" || word=="VM" || word=="MB")continue;
            if(word=="GB" && Regex.IsMatch(value,@"\d\s*GB\b"))continue;
            if(atlas.GetPixel((word[0]-'A')*72+36,(word[1]-'A')*52+26).A!=0)return word;
        }
        return null;
    }
    internal static bool Draw(Graphics g,string server){
        return Draw(g,server,new Rectangle(35,423,40,29));
    }
    internal static bool Draw(Graphics g,string server,Rectangle destination){
        var code=Resolve(server);
        if(code==null||!Regex.IsMatch(code,"^[A-Z]{2}$"))return false;
        int x=(code[0]-'A')*72,y=(code[1]-'A')*52;
        if(atlas.GetPixel(x+36,y+26).A==0)return false;
        g.DrawImage(atlas,destination,x,y,72,52,GraphicsUnit.Pixel);
        return true;
    }
}
