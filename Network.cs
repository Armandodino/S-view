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
        Login lws,cloud;
        int lwsVersion,cloudVersion;
        static readonly HttpClient Http=new HttpClient(new HttpClientHandler {
            AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false
        }){Timeout=TimeSpan.FromSeconds(22),MaxResponseContentBufferSize=8*1024*1024};
        static readonly XNamespace D="DAV:";
        static readonly CultureInfo Inv=CultureInfo.InvariantCulture;
        public void Dispose(){Disconnect("lws");Disconnect("cloud");}
        public void Disconnect(string service) {
            if(service=="lws"){lws=null;lwsVersion++;}
            else if(service=="cloud"){cloud=null;cloudVersion++;}
            else throw new Friendly("Service inconnu.");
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
                    if(code==401||code==403)throw new Friendly("Accès refusé. Vérifiez le compte, la clé et les adresses IP autorisées.");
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
        public async Task<object> Dav(Login input,string[] path) {
            int version=cloudVersion;
            var a=input??cloud;
            Validate(a);
            if(a.user.Contains(":"))throw new Friendly("Identifiant WebDAV invalide.");
            Uri uri=FolderUrl(a.url,path);
            using(var r=new HttpRequestMessage(new HttpMethod("PROPFIND"),uri)){
                string key=Convert.ToBase64String(Encoding.UTF8.GetBytes(a.user+":"+a.key));
                r.Headers.Authorization=new AuthenticationHeaderValue("Basic",key);
                r.Headers.Add("Depth","1");
                r.Content=new StringContent("<d:propfind xmlns:d=\"DAV:\"><d:prop><d:resourcetype/><d:getcontentlength/><d:getlastmodified/><d:quota-used-bytes/><d:quota-available-bytes/></d:prop></d:propfind>",Encoding.UTF8,"application/xml");
                var xml=await Read(r,207);
                object result=await Task.Run(()=>ParseDav(xml,uri));
                if(version!=cloudVersion)throw new Friendly("Session expirée.");
                if(input!=null){cloud=input;cloudVersion++;}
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
}
