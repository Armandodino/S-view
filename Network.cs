using System;
using System.IO;
using System.Text;
using System.Collections.Generic;
using System.Linq;
using System.Globalization;
using System.Net;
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
        static async Task<string> Read(HttpRequestMessage r,int expected,string refused=null) {
            try {
                using(var response=await Http.SendAsync(r,HttpCompletionOption.ResponseContentRead)) {
                    int code=(int)response.StatusCode;
                    if(code==401||code==403)throw new Friendly(refused!=null?code==403?"LWS refuse l’adresse Internet de cet ordinateur. Ajoutez-la dans les adresses autorisées, puis réessayez.":refused:"Accès refusé. Vérifiez l’identifiant et le mot de passe d’application ou la clé.");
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
                var json=await Read(r,200,"LWS refuse cette clé. Vérifiez le numéro client et la clé API.");
                object result=await Task.Run(()=>ParseHosts(json));
                if(version!=lwsVersion)throw new Friendly("Session expirée.");
                if(input!=null){lws=input;lwsVersion++;}
                return result;
            }
        }
        /// VPS du compte LWS, avec une clé en lecture seule.
        public async Task<List<Vps>> Servers(string token){
            if(String.IsNullOrWhiteSpace(token)||token.Length>1024||token.Any(c=>c<=32||c>126))throw new Friendly("Clé VPS non valide.");
            using(var r=new HttpRequestMessage(HttpMethod.Get,"https://panelkvm.lws.net/api/v1/servers?per_page=100")){
                r.Headers.Authorization=new AuthenticationHeaderValue("Bearer",token);
                r.Headers.Accept.ParseAdd("application/json");
                string json=await Read(r,200,"LWS refuse cette clé VPS. Vérifiez-la et vérifiez que l’accès API est activé.");
                return ParseServers(json);
            }
        }
        public static List<Vps> ParseServers(string json){
            Dictionary<string,object> o=null;
            try{o=Json.Create().DeserializeObject(json) as Dictionary<string,object>;}catch(ArgumentException){}catch(InvalidOperationException){}
            if(o==null||!o.ContainsKey("data")||!(o["data"] is object[]))throw new Friendly("Liste des VPS LWS inattendue.");
            var list=new List<Vps>();
            foreach(object item in (object[])o["data"]){
                var row=item as Dictionary<string,object>;if(row==null)continue;
                Func<string,string> get=k=>{object v;string s=row.TryGetValue(k,out v)?v as string:null;return s==null?"":new string(s.Where(c=>!char.IsControl(c)).ToArray()).Trim();};
                DateTimeOffset end;string raw=get("expires_at");
                IPAddress ip;string host=IPAddress.TryParse(get("ipv4"),out ip)?ip.ToString():"";
                string name=get("name"),plan=get("commercial_name");if(name=="")name="VPS "+get("vmid");
                list.Add(new Vps{name=name.Length>100?name.Substring(0,100):name,plan=plan.Length>160?plan.Substring(0,160):plan,ip=host,
                    date=DateTimeOffset.TryParse(raw,Inv,DateTimeStyles.None,out end)?end.ToString("yyyy-MM-dd",Inv):""});
            }
            return list;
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
                string renew=null;var auto=row.ContainsKey("autorenew")?row["autorenew"] as Dictionary<string,object>:null;
                if(auto!=null&&auto.ContainsKey("payment")&&auto["payment"] is string&&(string)auto["payment"]!="")renew=(string)auto["payment"]=="aucun"?"manual":"auto";
                results.Add(new {domain=domain,date_expiration=date,package=plan,renew=renew});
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
        // ---- Actions sur les fichiers
        const int Chunk=20*1024*1024;
        static readonly HttpClient Transfer=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false}){Timeout=System.Threading.Timeout.InfiniteTimeSpan};
        sealed class Counted : Stream {
            readonly Stream inner;readonly long limit;readonly Action<int> moved;long done;
            public Counted(Stream s,long max,Action<int> progress){inner=s;limit=max;moved=progress;}
            public override int Read(byte[] b,int o,int n){n=(int)Math.Min(n,limit-done);if(n<=0)return 0;n=inner.Read(b,o,n);done+=n;if(n>0)moved(n);return n;}
            public override bool CanRead{get{return true;}} public override bool CanSeek{get{return false;}} public override bool CanWrite{get{return false;}}
            public override long Length{get{return limit;}} public override long Position{get{return done;}set{throw new NotSupportedException();}}
            public override void Flush(){} public override long Seek(long a,SeekOrigin b){throw new NotSupportedException();}
            public override void SetLength(long a){throw new NotSupportedException();} public override void Write(byte[] a,int b,int c){throw new NotSupportedException();}
        }
        Login Open(string cloud){Login a;if(!clouds.TryGetValue(cloud,out a))throw new Friendly("Reconnectez ce cloud.");return a;}
        static string FileUrl(Login a,string[] path,string name){return FolderUrl(a.url,path.Concat(new[]{name}).ToArray()).AbsoluteUri.TrimEnd('/');}
        static void Explain(int code){
            if(code>=200&&code<300)return;
            if(code==401)throw new Friendly("Accès refusé. Vérifiez le mot de passe d’application.");
            if(code==403)throw new Friendly("Le cloud interdit cette action ici.");
            if(code==404)throw new Friendly("Élément introuvable. Actualisez le dossier.");
            if(code==405||code==412)throw new Friendly("Un élément porte déjà ce nom.");
            if(code==409)throw new Friendly("Le dossier de destination n’existe pas.");
            if(code==413)throw new Friendly("Le cloud refuse un envoi de cette taille.");
            if(code==423)throw new Friendly("Cet élément est utilisé par quelqu’un. Réessayez plus tard.");
            if(code==507)throw new Friendly("L’espace du cloud est plein.");
            throw new Friendly("Le cloud n’a pas pu terminer l’action (erreur "+code+").");
        }
        static async Task<HttpResponseMessage> Go(HttpRequestMessage r,System.Threading.CancellationToken stop){
            try{return await Transfer.SendAsync(r,HttpCompletionOption.ResponseHeadersRead,stop).ConfigureAwait(false);}
            catch(HttpRequestException){throw new Friendly("Connexion interrompue. Vérifiez le réseau et réessayez.");}
        }
        static async Task Do(string method,string url,Login a,System.Threading.CancellationToken stop,Action<HttpRequestMessage> more=null){
            using(var r=new HttpRequestMessage(new HttpMethod(method),url)){
                Sign(r,a);if(more!=null)more(r);
                using(var x=await Go(r,stop).ConfigureAwait(false))Explain((int)x.StatusCode);
            }
        }
        static System.Threading.CancellationToken Limit(){return new System.Threading.CancellationTokenSource(120000).Token;}
        public Task MakeFolder(string cloud,string[] path,string name){var a=Open(cloud);return Do("MKCOL",FolderUrl(a.url,path.Concat(new[]{name}).ToArray()).AbsoluteUri,a,Limit());}
        public Task Delete(string cloud,string[] path,string name){var a=Open(cloud);return Do("DELETE",FileUrl(a,path,name),a,Limit());}
        public Task Move(string cloud,string[] path,string name,string[] toPath,string toName){
            var a=Open(cloud);string to=FileUrl(a,toPath,toName);
            return Do("MOVE",FileUrl(a,path,name),a,Limit(),r=>{r.Headers.Add("Destination",to);r.Headers.Add("Overwrite","F");});
        }
        public bool HasTrash(string cloud){return Open(cloud).url.IndexOf("/remote.php/dav/files/",StringComparison.Ordinal)>0;}
        public async Task Upload(string cloud,string[] path,string file,bool replace,Action<int> moved,System.Threading.CancellationToken stop){
            var a=Open(cloud);string to=FileUrl(a,path,Path.GetFileName(file));
            using(var input=new FileStream(file,FileMode.Open,FileAccess.Read,FileShare.Read,81920,true)){
                long size=input.Length;
                int mark=a.url.IndexOf("/remote.php/dav/files/",StringComparison.Ordinal);
                if(size<=Chunk||mark<0){
                    await Put(to,a,input,size,replace,moved,stop).ConfigureAwait(false);return;
                }
                // Envoi par morceaux de Nextcloud : le fichier n'apparaît qu'une fois complet.
                string id=a.url.Substring(mark+22).Split('/')[0],room=a.url.Substring(0,mark)+"/remote.php/dav/uploads/"+id+"/s-view-"+Guid.NewGuid().ToString("N");
                Action<HttpRequestMessage> target=r=>r.Headers.Add("Destination",to);
                await Do("MKCOL",room,a,stop,target).ConfigureAwait(false);
                bool done=false;
                try{
                    int n=0;
                    for(long at=0;at<size;at+=Chunk){
                        stop.ThrowIfCancellationRequested();n++;
                        await Put(room+"/"+n.ToString("00000",Inv),a,input,Math.Min(Chunk,size-at),true,moved,stop,to,size).ConfigureAwait(false);
                    }
                    await Do("MOVE",room+"/.file",a,stop,r=>{r.Headers.Add("Destination",to);r.Headers.Add("OC-Total-Length",size.ToString(Inv));r.Headers.Add("Overwrite",replace?"T":"F");}).ConfigureAwait(false);
                    done=true;
                }finally{if(!done){Do("DELETE",room,a,Limit()).ContinueWith(t=>{var ignored=t.Exception;});}}
            }
        }
        static async Task Put(string url,Login a,Stream s,long size,bool replace,Action<int> moved,System.Threading.CancellationToken stop,string destination=null,long total=0){
            using(var r=new HttpRequestMessage(HttpMethod.Put,url)){
                Sign(r,a);
                r.Content=new StreamContent(new Counted(s,size,moved),81920);r.Content.Headers.ContentLength=size;
                r.Content.Headers.ContentType=new MediaTypeHeaderValue("application/octet-stream");
                if(!replace)r.Headers.TryAddWithoutValidation("If-None-Match","*");
                if(destination!=null){r.Headers.Add("Destination",destination);r.Headers.Add("OC-Total-Length",total.ToString(Inv));}
                using(var x=await Go(r,stop).ConfigureAwait(false))Explain((int)x.StatusCode);
            }
        }
        public async Task Download(string cloud,string[] path,string name,string file,Action<int> moved,System.Threading.CancellationToken stop){
            var a=Open(cloud);string part=file+".partiel";bool done=false;
            using(var r=new HttpRequestMessage(HttpMethod.Get,FileUrl(a,path,name))){
                Sign(r,a);
                using(var x=await Go(r,stop).ConfigureAwait(false)){
                    Explain((int)x.StatusCode);
                    try{
                        long got=0;
                        using(var from=await x.Content.ReadAsStreamAsync().ConfigureAwait(false))
                        using(var to=new FileStream(part,FileMode.Create,FileAccess.Write,FileShare.None,81920,true)){
                            var b=new byte[81920];int n;
                            while((n=await from.ReadAsync(b,0,b.Length,stop).ConfigureAwait(false))>0){await to.WriteAsync(b,0,n,stop).ConfigureAwait(false);got+=n;moved(n);}
                        }
                        if(x.Content.Headers.ContentLength.HasValue&&x.Content.Headers.ContentLength.Value!=got)throw new Friendly("Téléchargement incomplet. Réessayez.");
                        if(File.Exists(file))File.Delete(file);
                        File.Move(part,file);done=true;
                    }finally{if(!done&&File.Exists(part))File.Delete(part);}
                }
            }
        }
        /// Nom de fichier accepté par Windows, quel que soit celui du cloud.
        public static string LocalName(string name){
            var bad=Path.GetInvalidFileNameChars().Concat("<>:\"/\\|?*").ToArray();
            string s=new string(name.Select(c=>bad.Contains(c)?'_':c).ToArray()).TrimEnd('.',' ');
            if(s==""||Regex.IsMatch(s,@"\A(CON|PRN|AUX|NUL|COM[0-9]|LPT[0-9])(\.|\z)",RegexOptions.IgnoreCase))s="_"+s;
            return s;
        }
        public static string ParseShare(string json){
            var o=Json.Create().DeserializeObject(json) as Dictionary<string,object>;object v;
            foreach(string k in new[]{"ocs","data"}){if(o==null||!o.TryGetValue(k,out v))return null;o=v as Dictionary<string,object>;}
            return o!=null&&o.TryGetValue("url",out v)&&v is string&&((string)v).StartsWith("https://",StringComparison.Ordinal)?(string)v:null;
        }
        /// Crée un lien public en lecture seule.
        public async Task<string> Share(string cloud,string[] path,string name){
            var a=Open(cloud);int mark=a.url.IndexOf("/remote.php/dav/files/",StringComparison.Ordinal);
            if(mark<0)throw new Friendly("Le partage par lien demande un Nextcloud.");
            using(var r=new HttpRequestMessage(HttpMethod.Post,a.url.Substring(0,mark)+"/ocs/v2.php/apps/files_sharing/api/v1/shares?format=json")){
                Sign(r,a);r.Headers.Add("OCS-APIRequest","true");
                r.Content=new FormUrlEncodedContent(new Dictionary<string,string>{{"path","/"+String.Join("/",path.Concat(new[]{name}))},{"shareType","3"},{"permissions","1"}});
                string link=ParseShare(await Read(r,200));
                if(link==null)throw new Friendly("Le cloud n’a pas créé le lien.");
                return link;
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
    public sealed class SiteState {public bool ok;public string text="",detail="";public long ms;public int? days;}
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
            var s=new SiteState{ms=ms,days=days};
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
