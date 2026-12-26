using System;
using System.IO;
namespace SView {
    static class OfflineTests {
        static void Reject(Action test) {
            try { test(); } catch(Friendly) {return;}
            throw new Exception("Paramètre accepté à tort.");
        }
        static void Require(bool b){if(!b)throw new Exception("Vérification incorrecte.");}
        static void Main() {
            var json=Json.Create();
            var lws=Sessions.ParseHosts("{\"code\":200,\"data\":[{\"domain\":\"vps.example\",\"date_expiration\":\"2028-05-19\",\"owner\":254,\"package\":\"Web\"},{\"domain\":\"vps2.example\",\"date_expiration\":\"2028-02-31\"}]}");
            string objs=json.Serialize(lws);
            Require(objs.Contains("2028-05-19")&&!objs.Contains("owner")&&!objs.Contains("2028-02-31"));
            Reject(()=>Sessions.ParseHosts("{\"code\":500,\"data\":[]}"));
            Reject(()=>Sessions.FolderUrl("http://cloud.example",null));
            Reject(()=>Sessions.FolderUrl("https://a:pass@cloud.example",null));
            Reject(()=>Sessions.FolderUrl("https://cloud.example",new[]{".."}));
            var uri=Sessions.FolderUrl("https://cloud.example/dav/user",new[]{"Mes copies"});
            Require(uri.AbsolutePath=="/dav/user/Mes%20copies/");
            var header="<d:multistatus xmlns:d=\"DAV:\">";
            var collection="<d:response><d:href>/dav/user/Mes%20copies/</d:href><d:propstat><d:prop><d:resourcetype><d:collection/></d:resourcetype><d:quota-used-bytes>1400</d:quota-used-bytes><d:quota-available-bytes>200</d:quota-available-bytes></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>";
            var file="<d:response><d:href>/dav/user/Mes%20copies/sauvegarde%20de%20nuit.zip</d:href><d:propstat><d:prop><d:resourcetype/><d:getlastmodified>Thu, 01 Jan 2026 00:00:00 GMT</d:getlastmodified><d:getcontentlength>900</d:getcontentlength></d:prop><d:status>HTTP/1.1 200 OK</d:status></d:propstat></d:response>";
            var content=json.Serialize(Sessions.ParseDav(header+collection+file+"</d:multistatus>",uri));
            Require(content.Contains("sauvegarde de nuit.zip")&&content.Contains("1767225600000")&&content.Contains("1400"));
            var parsed=json.Serialize(Ssh.Parse("LWSMETRICS 1024 88 12 0.67\n"));
            Require(parsed.Contains("1024")&&parsed.Contains("88")&&parsed.Contains("0.67"));
            Reject(()=>Ssh.Parse("LWSMETRICS 1 101 2 0.1"));
            foreach(var bad in new[]{"a b","-q","x%h","x@y","x/y"})Reject(()=>Ssh.Validate(new Target{host=bad,user="suivi",port=22}));
            foreach(var valid in new[]{"2001:db8::1","192.0.2.10","app.example"})Ssh.Validate(new Target{host=valid,user="suivi",port=2222});
            Console.WriteLine("OK - analyse des données LWS et Nextcloud, métriques et validation SSH hors ligne.");
        }
    }
}
