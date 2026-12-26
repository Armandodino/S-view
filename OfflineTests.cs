using System;
using System.IO;
namespace SView {
    static class OfflineTests {
        static void Reject(Action test) {
            try { test(); } catch(Friendly) {return;}
            throw new Exception("Paramètre accepté à tort.");
        }
        static void Require(bool b){if(!b)throw new Exception("Vérification incorrecte.");}
        static void Terminal(){
            var t=new Vt(20,4);
            t.Feed("un\r\ndeux\r\ntrois\r\nquatre\r\ncinq");
            Require(t.Back.Count==1&&t.Text(3)=="cinq"&&t.X==4&&t.Y==3);
            t.Feed("\x1b[2J\x1b[H\x1b[1;31mrouge\x1b[0m \x1b[38;5;200mx\x1b[48;2;1;2;3my");
            Require(t.Text(0)=="rouge xy"&&t.At(t.Back.Count)[0].fg==1&&t.At(t.Back.Count)[0].style==1&&t.At(t.Back.Count)[6].fg==200&&t.At(t.Back.Count)[7].bg==0x1010203);
            t.Feed("\x1b[1;3H\x1b[K");Require(t.Text(0)=="ro");
            t.Feed("\x1b[?1049h\x1b[Hplein écran");Require(t.Alternate&&t.Text(0)=="plein écran");
            t.Feed("\x1b[?1049l");Require(!t.Alternate&&t.Text(0)=="ro");
            t.Feed("\x1b[2;3r\x1b[2;1Ha\r\nb\r\nc\x1b[r");Require(t.Text(1)=="b"&&t.Text(2)=="c");
            t.Feed("\x1b[H\x1b[J\x1b]0;titre\x07é\x1b(0qq\x1b(Bz");Require(t.Title=="titre"&&t.Text(0)=="é──z");
            t.Feed("\x1b[4;1H12345678901234567890");Require(t.Y==3);t.Feed("A");Require(t.Text(3)=="A");
            string reply="";t.Reply=s=>reply+=s;t.Feed("\x1b[2;5H\x1b[6n");Require(reply=="\x1b[2;5R");
            byte[] e=System.Text.Encoding.UTF8.GetBytes("\r\x1b[Kà");t.Feed(e,e.Length-1);t.Feed(new[]{e[e.Length-1]},1);Require(t.Text(1)=="à");
            var r=new Random(7);var junk=new byte[60000];r.NextBytes(junk);for(int i=0;i<junk.Length;i+=3)junk[i]=(byte)"\x1b[;0123456789HJKLMPSTrm@h?"[r.Next(26)];
            t.Feed(junk,junk.Length);t.Resize(7,30);t.Feed(junk,junk.Length);t.Resize(120,3);t.Feed(junk,junk.Length);
            for(int y=0;y<t.Total;y++)Require(t.At(y).Length>0);
            Require(TerminalView.KeyText(System.Windows.Forms.Keys.Up,true)=="\x1bOA"&&TerminalView.Clean("a\r\nb\x1b",true)=="\x1b[200~a\rb\x1b[201~");
            if(Environment.OSVersion.Platform!=PlatformID.Win32NT)return;
            var got=new System.Text.StringBuilder();var end=new System.Threading.ManualResetEvent(false);uint code=99;
            var p=new Pty();p.Received=(d,n)=>{lock(got)got.Append(System.Text.Encoding.UTF8.GetString(d,0,n));};p.Exited=c=>{code=c;end.Set();};
            p.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/q",80,25);
            System.Threading.Thread.Sleep(1500);p.Resize(100,30);
            p.Write(System.Text.Encoding.UTF8.GetBytes("set /a 6*7\r"));System.Threading.Thread.Sleep(1500);
            p.Write(System.Text.Encoding.UTF8.GetBytes("exit 5\r"));
            Require(end.WaitOne(15000));Require(code==5);lock(got)Require(got.ToString().Contains("42"));
            var q=new Pty();q.Start(Path.Combine(Environment.SystemDirectory,"cmd.exe"),"/q",80,25);System.Threading.Thread.Sleep(500);q.Dispose();System.Threading.Thread.Sleep(500);
            Console.WriteLine("OK - terminal intégré : console Windows, saisie, taille et fermeture.");
        }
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
            foreach(var pasted in new[]{"cloud.example","https://cloud.example/","https://cloud.example/login?redirect=1","https://cloud.example/index.php/apps/files/","https://cloud.example/apps/files/files?dir=/","https://cloud.example/settings/user/security"})
                Require(Sessions.CloudBase(pasted)=="https://cloud.example");
            Require(Sessions.CloudBase("https://site.example/nuage/apps/files")=="https://site.example/nuage");
            Require(Sessions.CloudFolder("cloud.example","jean dupont")=="https://cloud.example/remote.php/dav/files/jean%20dupont/");
            Require(Sessions.CloudFolder("https://cloud.example/remote.php/dav/files/jean","autre")=="https://cloud.example/remote.php/dav/files/jean/");
            Reject(()=>Sessions.CloudBase("http://cloud.example"));
            Require(Sessions.ParseUser("{\"ocs\":{\"meta\":{},\"data\":{\"id\":\"nx-1\"}}}")=="nx-1"&&Sessions.ParseUser("{\"ocs\":{\"data\":[]}}")==null);
            Terminal();
            var full=Ssh.ReadMetrics("LWSMETRICS 1 2 3 0.1\nSVNET 1 2 3 4\nSVDISK 91 100 200 /\nSVPROC 1.5 0.2 mon programme\nSVFAIL web.service\nSVCORE 4\n",0);
            Require(full.disks.Count==1&&full.disks[0].percent==91&&full.disks[0].total==204800&&full.processes[0].name=="mon programme"&&full.failed[0]=="web.service"&&full.cores==4);
            Require(Ssh.Shell(new Record{host="srv.example",user="suivi",shell="root",port=2222,key=@"C:\cles\id"})=="-t -i \"C:\\cles\\id\" -o IdentitiesOnly=yes -o ServerAliveInterval=30 -p 2222 -l root -- srv.example");
            Reject(()=>Ssh.Shell(new Record{host="srv.example",user="suivi",key="a\" -o ProxyCommand=x"}));
            Reject(()=>Ssh.Shell(new Record{host="-oProxyCommand=x",user="suivi"}));
            Require(Sessions.LocalName("a:b?.txt")=="a_b_.txt"&&Sessions.LocalName("CON.txt")=="_CON.txt"&&Sessions.LocalName("..")=="_");
            Require(Sessions.ParseShare("{\"ocs\":{\"data\":{\"url\":\"https://cloud.example/s/x\"}}}")=="https://cloud.example/s/x");
            Vault.Memory=new System.Collections.Generic.Dictionary<string,Login>();
            Vault.Write("a",new Login{user="u",key="k",url="https://cloud.example/x"});
            Require(Vault.Read("a","https://CLOUD.example/y").key=="k"&&Vault.Read("a","https://autre.example/")==null);
            Vault.Delete("a");Require(Vault.Read("a","https://cloud.example/")==null);
            if(Environment.OSVersion.Platform==PlatformID.Win32NT){
                Vault.Memory=null;
                string essai="essai-"+Guid.NewGuid().ToString("N");
                try{
                    Vault.Write(essai,new Login{user="é@exemple.com",key="clé fictive",url="https://cloud.example/"});
                    var lu=Vault.Read(essai,"https://cloud.example/apps/files");
                    Require(lu!=null&&lu.user=="é@exemple.com"&&lu.key=="clé fictive"&&Vault.Read(essai,"https://autre.example/")==null);
                    // Avec un mot de passe S-view : lisible avec la clé, illisible sans elle ou avec une autre.
                    var cle=Guard.Random(32);Vault.Key=cle;
                    Vault.Write(essai,new Login{user="u",key="secret chiffré",url="https://cloud.example/"});
                    Require(Vault.Read(essai,"https://cloud.example/").key=="secret chiffré");
                    Vault.Key=null;Require(Vault.Read(essai,"https://cloud.example/")==null);
                    Vault.Key=Guard.Random(32);Require(Vault.Read(essai,"https://cloud.example/")==null);
                    Vault.Key=null;
                }finally{Vault.Key=null;Vault.Delete(essai);}
                Require(Vault.Read(essai,"https://cloud.example/")==null);
            }
            Require(Sites.Address("exemple.com")=="https://exemple.com/"&&Sites.Address(" ")=="");
            Reject(()=>Sites.Address("http://exemple.com"));Reject(()=>Sites.Address("file:///c:/x"));Reject(()=>Sites.Address("https://a:b@exemple.com"));
            Require(Sites.Describe(200,120,60,null).ok&&Sites.Describe(403,1,null,null).ok);
            Require(!Sites.Describe(200,1,9,null).ok&&!Sites.Describe(500,1,60,null).ok&&Sites.Describe(0,1,null,"Hors ligne").text=="Hors ligne");
            Console.WriteLine("OK - analyse des données LWS et Nextcloud, métriques et validation SSH hors ligne.");
        }
    }
}
