using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Threading.Tasks;
using System.Text.RegularExpressions;
using System.Xml;
using System.Xml.Linq;

namespace SView {
    public sealed class Sessions : IDisposable {
        Login lws;
        int lwsVersion;
        readonly Dictionary<string,Login> clouds=new Dictionary<string,Login>();
        static readonly HttpClient Http=new HttpClient(new HttpClientHandler {
            AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false
        }){Timeout=TimeSpan.FromSeconds(22),MaxResponseContentBufferSize=8*1024*1024};
        static readonly XNamespace D="DAV:";
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public void Dispose(){Disconnect("lws");clouds.Clear();}
        public bool Has(string cloud){return clouds.ContainsKey(cloud);}
        /// « lws » pour le compte LWS, sinon l’identifiant d’une fiche cloud.
        public void Disconnect(string service) {
            if(service=="lws"){lws=null;lwsVersion++;}
            else clouds.Remove(service);
        }
        static void Validate(Login a) {
            if(a==null) throw new Friendly("Reconnectez le service.");
            if(String.IsNullOrWhiteSpace(a.user)||String.IsNullOrWhiteSpace(a.key)||
               a.user.Length>255||a.key.Length>1024||a.user.Any(char.IsControl)||a.key.Any(char.IsControl))
                throw new Friendly("Identifiants non valides.");
        }
        static async Task<string> Read(HttpRequestMessage r,int expected) {
            try {
                using(var response=await Http.SendAsync(r,HttpCompletionOption.ResponseContentRead)) {
                    int code=(int)response.StatusCode;
                    if(code==401||code==403)throw new Friendly("Accès refusé. Vérifiez l’identifiant et le mot de passe d’application ou la clé.");
                    if(code==405)throw new Friendly("Cette adresse ne donne pas accès aux fichiers. Indiquez l’adresse d’accueil de votre Nextcloud.");
                    if(code>=300&&code<400)throw new Friendly("Redirection refusée. Vérifiez l’adresse HTTPS finale.");
                    if(code==404)throw new Friendly("Service ou dossier introuvable.");
                    if(code==429)throw new Friendly("Trop de demandes. Veuillez réessayer plus tard.");
                    if(code!=expected)throw new Friendly("Réponse inattendue du service (HTTP "+code+").");
                    return await response.Content.ReadAsStringAsync();
                }
            }catch(TaskCanceledException){throw new Friendly("Délai de connexion dépassé.");}
            catch(HttpRequestException){throw new Friendly("Lecture HTTPS impossible. Vérifiez le réseau, le certificat et la taille du dossier (8 Mio maximum).");}
        }
        public async Task<object> Hosting(Login input) {
            int version=lwsVersion;
            var a=input??lws;
            Validate(a);
            if(!Regex.IsMatch(a.user,@"\A[0-9]{1,20}\z"))throw new Friendly("Indiquez le numéro LWS sans le préfixe LWS-.");
            using(var r=new HttpRequestMessage(HttpMethod.Get,"https://api.lws.net/v1/hosting/0/list")){
                r.Headers.Add("X-Auth-Login",a.user);
                r.Headers.Add("X-Auth-Pass",a.key);
                var json=await Read(r,200);
                object result=await Task.Run(()=>ParseHosts(json));
                if(version!=lwsVersion)throw new Friendly("Session expirée.");
                if(input!=null){lws=input;lwsVersion++;}
                return result;
            }
        }
        public static object ParseHosts(string json) {
            var obj=Json.Create().DeserializeObject(json) as Dictionary<string,object>;
            if(obj==null||!obj.ContainsKey("code")||Convert.ToString(obj["code"],Inv)!="200"||
               !obj.ContainsKey("data")||!(obj["data"] is object[]))
                throw new Friendly("Liste LWS inattendue. Vérifiez votre accès à l’API.");
            var results=new List<object>();
            foreach(object item in (object[])obj["data"]){
                var row=item as Dictionary<string,object>;
                if(row==null||!row.ContainsKey("domain"))throw new Friendly("Domaine absent de la réponse LWS.");
                string domain=row["domain"] as string;
                if(String.IsNullOrWhiteSpace(domain)||domain.Length>253||domain.Any(char.IsControl))
                    throw new Friendly("Nom de domaine non valide dans la réponse LWS.");
                string date=row.ContainsKey("date_expiration") ? row["date_expiration"] as string:null;
                DateTime parsed;
                if(!DateTime.TryParseExact(date,"yyyy-MM-dd",Inv,DateTimeStyles.None,out parsed))date=null;
                string plan=row.ContainsKey("package")?row["package"] as string:null;
                results.Add(new {domain=domain,date_expiration=date,package=plan});
            }
            return results;
        }
        public static Uri FolderUrl(string url,string[] parts) {
            Uri u;
            if(url==null||url.Length>2048||url.Any(char.IsControl)||!Uri.TryCreate(url,UriKind.Absolute,out u)
               ||u.Scheme!="https"||u.HostNameType!=UriHostNameType.Dns||u.Port!=443
               ||u.UserInfo!=""||u.Query!=""||u.Fragment!=""||u.IsLoopback)
                throw new Friendly("Utilisez l’URL WebDAV HTTPS complète de votre serveur, sans identifiants ni paramètres.");
            string address=u.AbsoluteUri.TrimEnd('/')+"/";
            foreach(string part in parts??new string[0]) {
                if(String.IsNullOrEmpty(part)||part=="."||part==".."||part.Contains("/")||part.Contains(@"\")||part.Any(char.IsControl)||part.Length>1024)
                    throw new Friendly("Nom de sous-dossier invalide.");
                address+=Uri.EscapeDataString(part)+"/";
            }
            return new Uri(address);
        }
        static bool IsFolder(string path){return path.IndexOf("/remote.php/",StringComparison.OrdinalIgnoreCase)>=0||Regex.IsMatch(path,"/(web)?dav(/|$)",RegexOptions.IgnoreCase);}
        /// Adresse d’accueil déduite de ce qui est collé : page des fichiers, page de connexion ou dossier WebDAV complet.
        public static string CloudBase(string text){
            text=(text??"").Trim();
            if(text.Length>0&&text.IndexOf("://",StringComparison.Ordinal)<0)text="https://"+text;
            int cut=text.IndexOfAny(new[]{'?','#'});
            if(cut>=0)text=text.Substring(0,cut);
            Uri u=FolderUrl(text,null);
            string path=u.AbsolutePath;
            if(!IsFolder(path))path=Regex.Replace(path,@"/(?:index\.php|status\.php|apps|login|settings|core)(?:/.*)?$","");
            return u.GetLeftPart(UriPartial.Authority)+path.TrimEnd('/');
        }
        public static string CloudFolder(string address,string id){
            string home=CloudBase(address);
            return IsFolder(new Uri(home+"/").AbsolutePath)?home+"/":home+"/remote.php/dav/files/"+Uri.EscapeDataString(id)+"/";
        }
        static void Sign(HttpRequestMessage r,Login a){
            r.Headers.Authorization=new AuthenticationHeaderValue("Basic",Convert.ToBase64String(Encoding.UTF8.GetBytes(a.user+":"+a.key)));
        }
        public static string ParseUser(string json){
            var o=Json.Create().DeserializeObject(json) as Dictionary<string,object>;
            foreach(string k in new[]{"ocs","data"}){
                object next;
                if(o==null||!o.TryGetValue(k,out next))return null;
                o=next as Dictionary<string,object>;
            }
            object id;
            string value=o!=null&&o.TryGetValue("id",out id)?id as string:null;
            return String.IsNullOrEmpty(value)||value.Length>255||value.Any(char.IsControl)?null:value;
        }
        /// L’identifiant interne peut différer du nom de connexion, par exemple avec une adresse e-mail.
        public async Task<string> CloudUser(Login a){
            Validate(a);
            if(a.user.Contains(":"))throw new Friendly("Identifiant invalide.");
            string home=CloudBase(a.url);
            if(IsFolder(new Uri(home+"/").AbsolutePath))return a.user;
            using(var r=new HttpRequestMessage(HttpMethod.Get,home+"/ocs/v2.php/cloud/user?format=json")){
                Sign(r,a);r.Headers.Add("OCS-APIRequest","true");
                string json=await Read(r,200);
                string id=null;
                try{id=ParseUser(json);}catch(ArgumentException){}catch(InvalidOperationException){}
                if(id==null)throw new Friendly("Aucun Nextcloud reconnu à cette adresse.");
                return id;
            }
        }
        public async Task<object> Dav(string cloud,Login input,string[] path) {
            Login a=input;
            if(a==null)clouds.TryGetValue(cloud,out a);
            Validate(a);
            if(a.user.Contains(":"))throw new Friendly("Identifiant WebDAV invalide.");
            Uri uri=FolderUrl(a.url,path);
            using(var r=new HttpRequestMessage(new HttpMethod("PROPFIND"),uri)){
                Sign(r,a);
                r.Headers.Add("Depth","1");
                r.Content=new StringContent("<d:propfind xmlns:d=\"DAV:\"><d:prop><d:resourcetype/><d:getcontentlength/><d:getlastmodified/><d:quota-used-bytes/><d:quota-available-bytes/></d:prop></d:propfind>",Encoding.UTF8,"application/xml");
                var xml=await Read(r,207);
                object result=await Task.Run(()=>ParseDav(xml,uri));
                if(input!=null)clouds[cloud]=input;
                return result;
            }
        }
        public sealed class Entry {public string name;public bool folder;public long? modified,size;}
        static long? Number(IEnumerable<XElement> props,string key) {
            var p=props.FirstOrDefault(x=>x.Name==D+key);
            long n;
            return p!=null&&Int64.TryParse(p.Value,out n)&&n>=0?(long?)n:null;
        }
        public static object ParseDav(string xml,Uri folder) {
            var settings=new XmlReaderSettings {DtdProcessing=DtdProcessing.Prohibit,XmlResolver=null,MaxCharactersInDocument=8*1024*1024};
            XDocument x;
            using(var reader=XmlReader.Create(new StringReader(xml),settings))x=XDocument.Load(reader);
            if(x.Root==null||x.Root.Name!=D+"multistatus")throw new Friendly("Réponse WebDAV non reconnue.");
            bool root=false;
            string basis=Uri.UnescapeDataString(folder.AbsolutePath.TrimEnd('/'));
            var files=new List<Entry>();
            long? used=null,free=null;
            foreach(var r in x.Root.Elements(D+"response")) {
                string href=(string)r.Element(D+"href");
                Uri item;
                if(String.IsNullOrEmpty(href)||!Uri.TryCreate(folder,href,out item)||!String.Equals(item.Authority,folder.Authority,StringComparison.OrdinalIgnoreCase)||item.Scheme!="https")continue;
                string name=Uri.UnescapeDataString(item.AbsolutePath.TrimEnd('/'));
                var props=r.Elements(D+"propstat").Where(p=>Regex.IsMatch((string)p.Element(D+"status")??"",@"^HTTP/\S+\s+200(\s|$)"))
                    .Elements(D+"prop").Elements().ToArray();
                var type=props.FirstOrDefault(p=>p.Name==D+"resourcetype");
                if(type==null)throw new Friendly("Certaines propriétés WebDAV sont inaccessibles.");
                bool isDir=type.Element(D+"collection")!=null;
                if(name==basis) {
                    root=isDir; used=Number(props,"quota-used-bytes");free=Number(props,"quota-available-bytes");continue;
                }
                if(!name.StartsWith(basis+"/",StringComparison.Ordinal))continue;
                name=name.Substring(basis.Length+1);
                if(name.Length==0||name.Contains("/")||name.Contains(@"\")||name.Any(char.IsControl))continue;
                string time=(string)props.FirstOrDefault(p=>p.Name==D+"getlastmodified");
                DateTimeOffset dt;
                long? modified=null;
                if(DateTimeOffset.TryParse(time,Inv,DateTimeStyles.AssumeUniversal,out dt)) modified=dt.ToUnixTimeMilliseconds();
                files.Add(new Entry{name=name,folder=isDir,modified=modified,size=Number(props,"getcontentlength")});
            }
            if(!root)throw new Friendly("Dossier non reconnu. Vérifiez l’adresse WebDAV complète du dossier.");
            return new {used=used,free=free,entries=files.OrderByDescending(v=>v.modified).ToArray()};
        }
    }
    public sealed class SiteState {public bool ok;public string text="",detail="";}
    /// Ouverture simple de la page publique, sans identifiant ni cookie.
    public static class Sites {
        public static string Address(string text){
            text=(text??"").Trim();
            if(text=="")return "";
            if(text.IndexOf("://",StringComparison.Ordinal)<0)text="https://"+text;
            Uri u;
            if(text.Length>2048||text.Any(char.IsControl)||!Uri.TryCreate(text,UriKind.Absolute,out u)||u.Scheme!="https"||u.UserInfo!="")
                throw new Friendly("L’adresse du site doit commencer par https:// et ne contenir aucun mot de passe.");
            return u.AbsoluteUri;
        }
        public static SiteState Describe(int code,long ms,int? days,string failure){
            var s=new SiteState();
            bool reached=code>=200&&code<400||code==401||code==403;
            string cert=days.HasValue?" · certificat valable "+days+" jour"+(days>1?"s":""):"";
            if(!reached){s.text=failure??"Problème (erreur "+code+")";s.detail=s.text;}
            else if(days.HasValue&&days<14){s.text="Certificat : "+days+" jour"+(days>1?"s":"");s.detail="En ligne"+cert+". À renouveler.";}
            else{s.ok=true;s.text="En ligne";s.detail="En ligne · réponse en "+ms+" ms"+cert;}
            return s;
        }
        static SiteState Once(string url){
            var watch=System.Diagnostics.Stopwatch.StartNew();
            int code=0;string failure=null;int? days=null;
            var r=(System.Net.HttpWebRequest)System.Net.WebRequest.Create(url);
            r.Timeout=15000;r.ReadWriteTimeout=15000;r.UserAgent="S-view";r.MaximumAutomaticRedirections=5;r.UseDefaultCredentials=false;r.KeepAlive=false;
            try{using(var a=(System.Net.HttpWebResponse)r.GetResponse())code=(int)a.StatusCode;}
            catch(System.Net.WebException e){
                var a=e.Response as System.Net.HttpWebResponse;
                if(a!=null){code=(int)a.StatusCode;a.Close();}
                else failure=e.Status==System.Net.WebExceptionStatus.TrustFailure?"Certificat refusé":e.Status==System.Net.WebExceptionStatus.Timeout?"Pas de réponse":
                    e.Status==System.Net.WebExceptionStatus.NameResolutionFailure?"Adresse introuvable":"Hors ligne";
            }
            var cert=r.ServicePoint.Certificate;
            if(cert!=null)days=(int)Math.Floor((new System.Security.Cryptography.X509Certificates.X509Certificate2(cert).NotAfter-DateTime.Now).TotalDays);
            return Describe(code,watch.ElapsedMilliseconds,days,failure);
        }
        public static SiteState Check(string url){
            var s=Once(url);
            if(s.ok||s.text.StartsWith("Certificat",StringComparison.Ordinal))return s;
            System.Threading.Thread.Sleep(2500);
            return Once(url);
        }
    }
}
