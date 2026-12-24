using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;

internal sealed class SubscriptionInfo {
    public sealed class Profiles {public Profile[] items {get;set;}}
    public sealed class Profile {
        public bool enable {get;set;}
        public string urlOrPath {get;set;}
    }
    readonly string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),@"UserGuard\UserGuard VPN\karing_subscribe.json");
    DateTime next,expires;
    volatile string message="";
    Uri source;
    int busy;
    internal string Message {get{return message;}}
    internal static string Decode(string text){
        if(String.IsNullOrWhiteSpace(text))return "";
        if(text.StartsWith("base64:",StringComparison.OrdinalIgnoreCase))
            text=new UTF8Encoding(false,true).GetString(Convert.FromBase64String(text.Substring(7)));
        text=Regex.Replace(text,@"[\s\p{Cc}\p{Cf}]+"," ").Trim();
        if(text.Length>4096 || Regex.IsMatch(text,@"(?i)https?://|/s/[^ ]+"))return "";
        return text;
    }
    Uri FindSource(){
        if(!File.Exists(file))return null;
        var profiles=new JavaScriptSerializer{MaxJsonLength=16777216}.Deserialize<Profiles>(File.ReadAllText(file));
        if(profiles!=null && profiles.items!=null)
            foreach(var p in profiles.items){
                if(p==null || !p.enable || String.IsNullOrEmpty(p.urlOrPath))continue;
                if(Regex.IsMatch(p.urlOrPath,@"\Ahttps://vpn\.userguard\.net/s/[A-Za-z0-9_.-]+/?\z"))
                    return new Uri(p.urlOrPath);
            }
        return null;
    }
    internal void Refresh(){
        if(DateTime.UtcNow<next || Interlocked.CompareExchange(ref busy,1,0)!=0)return;
        next=DateTime.UtcNow.AddSeconds(15);
        ThreadPool.QueueUserWorkItem(delegate {
            try{
                var uri=FindSource();
                if(source!=uri){message="";source=uri;expires=DateTime.MinValue;}
                if(uri==null || DateTime.UtcNow<expires)return;
                expires=DateTime.UtcNow.AddMinutes(3);
                ServicePointManager.SecurityProtocol=SecurityProtocolType.Tls12;
                var request=(HttpWebRequest)WebRequest.Create(uri);
                request.Method="HEAD";request.AllowAutoRedirect=false;
                request.Timeout=9000;request.ReadWriteTimeout=9000;
                request.UserAgent="UserGuardVPN/0.0.02 (Windows)";
                using(var response=(HttpWebResponse)request.GetResponse()){
                    if(response.StatusCode!=HttpStatusCode.OK)return;
                    string value=Decode(response.Headers["announce"]);
                    if(FindSource()==uri)message=value;
                    expires=DateTime.UtcNow.AddMinutes(30);
                }
            }catch(WebException error){if(error.Response!=null)error.Response.Close();}
             catch(IOException){}catch(UnauthorizedAccessException){}catch(ArgumentException){}
             catch(InvalidOperationException){}catch(FormatException){}
            finally{Interlocked.Exchange(ref busy,0);}
        });
    }
}



