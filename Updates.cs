using System;
using System.IO;
using System.Diagnostics;
using System.Drawing;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Net;
using System.Net.Http;
using System.Security.Cryptography;
using System.Text.RegularExpressions;
using System.Windows.Forms;
using System.Linq;
using System.Globalization;

namespace SView {
  public sealed class ReleaseFile {
    public string name, state, digest, browser_download_url;
    public long size;
  }
  public sealed class ReleaseData {
    public string tag_name,html_url;
    public bool draft,prerelease;
    public ReleaseFile[] assets;
  }
  public sealed class RepositoryInfo {public long id;public string full_name;}
  public sealed class UpdatePreferences {public bool enabled=true;public long trustedRepository;}
  public class UpdateManager {
    public const string Source="Armandodino/S-view";
    public const string Asset="S-view-Setup-x64.exe";
    const string Api="https://api.github.com/repos/"+Source;
    const string Website="https://github.com/"+Source;
    const int MaxBytes=64*1024*1024;
    static readonly Version Current=new Version(typeof(UpdateManager).Assembly.GetName().Version.ToString(3));
    readonly string preferences,cache;
    readonly CancellationTokenSource cancel=new CancellationTokenSource();
    UpdatePreferences prefs=new UpdatePreferences();
    DateTime next;
    bool busy,closing,requested;
    public bool Installing{get{return requested;}}
    long repository;
    string note="La recherche automatique s’effectue à l’ouverture puis toutes les 30 minutes.";
    string path;
    Version version;
    ReleaseFile asset;
    static UpdateManager pending;
    public string Available {get{return version==null?"":version.ToString();}}
    public bool Ready {get{return path!=null&&asset!=null;}}
    public event Action Changed;
    void Notify(string text){note=text;if(!closing&&Changed!=null)Changed();}
    public UpdateManager(string directory){
      preferences=Path.Combine(directory,"update-settings.json");
      cache=Path.Combine(directory,"update-cache");
      try {
        if(File.Exists(preferences))prefs=Json.Create().Deserialize<UpdatePreferences>(File.ReadAllText(preferences))??new UpdatePreferences();
      } catch {prefs=new UpdatePreferences{enabled=false};note="Réglages illisibles. Réactivez la recherche pour les réinitialiser.";}
    }
    void Save(bool enabled,long trusted){
      var pref=new UpdatePreferences{enabled=enabled,trustedRepository=trusted};
      string tmp=preferences+"."+Guid.NewGuid().ToString("N")+".tmp";
      File.WriteAllText(tmp,Json.Create().Serialize(pref));
      if(File.Exists(preferences))File.Replace(tmp,preferences,null);else File.Move(tmp,preferences);
      prefs=pref;
    }
    public static Version Newer(ReleaseData r,Version current){
      Version v;
      if(r==null||r.draft||r.prerelease||!Regex.IsMatch(r.tag_name??"",@"\Av(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})\.(0|[1-9]\d{0,3})\z")
           ||!Version.TryParse(r.tag_name.Substring(1),out v)||v<=current)return null;
      return v;
    }
    public static ReleaseFile Select(ReleaseData r){
      var candidates=(r.assets??new ReleaseFile[0]).Where(x=>x!=null&&x.name==Asset).ToArray();
      if(candidates.Length!=1)throw new Friendly("Le programme d’installation Windows manque ou apparaît plusieurs fois.");
      var a=candidates[0];
      if(a.state!="uploaded"||a.size<1||a.size>MaxBytes||!Regex.IsMatch(a.digest??"",@"\Asha256:[0-9a-fA-F]{64}\z")
        ||!String.Equals(r.html_url,Website+"/releases/tag/"+r.tag_name,StringComparison.OrdinalIgnoreCase)
        ||!String.Equals(a.browser_download_url,Website+"/releases/download/"+r.tag_name+"/"+Asset,StringComparison.OrdinalIgnoreCase))
        throw new Friendly("Les informations de publication sont incomplètes ou inattendues. Installation refusée.");
      return a;
    }
    public static bool Allowed(Uri u){
      return u!=null&&u.IsAbsoluteUri&&u.Scheme=="https"&&u.Port==443&&u.UserInfo.Length==0
        &&(u.Host=="release-assets.githubusercontent.com"||u.Host=="objects.githubusercontent.com"||u.Host=="github.com"||u.Host=="github-releases.githubusercontent.com");
    }
    public static bool Match(Stream input,ReleaseFile a){
      if(input.Length!=a.size||input.Length>MaxBytes)return false;
      input.Position=0;
      using(var sha=SHA256.Create()){
        var actual=BitConverter.ToString(sha.ComputeHash(input)).Replace("-","");
        return String.Equals(a.digest,"sha256:"+actual,StringComparison.OrdinalIgnoreCase);
      }
    }
    public static bool VerifiedFile(string file,ReleaseFile a,Version v){
      if(!File.Exists(file))return false;
      using(var data=File.OpenRead(file)){
        if(!Match(data,a))return false;
        var info=FileVersionInfo.GetVersionInfo(file);
        return (info.ProductName??"").Trim()=="S-view"&&info.FileMajorPart==v.Major&&info.FileMinorPart==v.Minor&&info.FileBuildPart==v.Build&&info.FilePrivatePart==0;
      }
    }
    static async Task CopyBounded(HttpContent body,Stream output,long limit,CancellationToken token){
      if(body.Headers.ContentLength>limit)throw new Friendly("Taille de téléchargement excessive.");
      using(var s=await body.ReadAsStreamAsync().ConfigureAwait(false)){
        using(token.Register(()=>s.Dispose())){
          var buffer=new byte[32768];
          int read;
          while((read=await s.ReadAsync(buffer,0,buffer.Length,token).ConfigureAwait(false))>0){
            if(output.Length+read>limit)throw new Friendly("La taille reçue dépasse celle annoncée.");
            await output.WriteAsync(buffer,0,read,token).ConfigureAwait(false);
          }
        }
      }
    }
    static async Task<T> ReadApi<T>(HttpClient http,string endpoint,CancellationToken token){
      using(var response=await http.GetAsync(Api+endpoint,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false)){
        if(response.StatusCode==HttpStatusCode.NotFound)throw new Friendly("Aucune version publique accessible sur "+Source+". Vérifiez le dépôt et sa première publication.");
        if(response.StatusCode==HttpStatusCode.Forbidden)throw new Friendly("GitHub limite les requêtes. Réessayez plus tard.");
        if(response.StatusCode!=HttpStatusCode.OK)throw new Friendly("GitHub est indisponible. Réessayez plus tard.");
        using(var mem=new MemoryStream()){
          await CopyBounded(response.Content,mem,1024*1024,token).ConfigureAwait(false);
          return Json.Create().Deserialize<T>(Encoding.UTF8.GetString(mem.ToArray()));
        }
      }
    }
    static async Task Download(HttpClient http,ReleaseFile a,string to,Version v,CancellationToken token){
      if(VerifiedFile(to,a,v))return;
      var uri=new Uri(a.browser_download_url);
      for(int i=0;i<5&&Allowed(uri);i++){
        using(var res=await http.GetAsync(uri,HttpCompletionOption.ResponseHeadersRead,token).ConfigureAwait(false)){
          if(res.StatusCode==HttpStatusCode.OK){
            var tmp=to+"."+Guid.NewGuid().ToString("N")+".part";
            try{
              using(var dest=new FileStream(tmp,FileMode.CreateNew,FileAccess.Write,FileShare.None,32768,true)){
                await CopyBounded(res.Content,dest,a.size,token).ConfigureAwait(false);
              }
              if(!VerifiedFile(tmp,a,v))throw new Friendly("Fichier refusé. La taille, l’empreinte SHA-256 ou la version ne correspond pas.");
              if(File.Exists(to))File.Replace(tmp,to,null);else File.Move(tmp,to);
              return;
            }finally{if(File.Exists(tmp))File.Delete(tmp);}
          }
          int status=(int)res.StatusCode;
          if(!(status==301||status==302||status==303||status==307||status==308)||res.Headers.Location==null)break;
          uri=new Uri(uri,res.Headers.Location);
        }
      }
      throw new Friendly("Le téléchargement depuis GitHub n’a pas abouti. Aucune installation lancée.");
    }
    public async void Schedule(){
      if(prefs.enabled&&!busy&&!Ready&&DateTime.UtcNow>=next)await Check();
    }
    async Task Check(){
      if(busy||closing)return;
      busy=true;next=DateTime.UtcNow.AddMinutes(30);
      path=null;asset=null;repository=0;version=null;
      Notify("Recherche d’une version stable sur GitHub…");
      try{
        using(var http=new HttpClient(new HttpClientHandler{AllowAutoRedirect=false,UseCookies=false,UseDefaultCredentials=false}))
        using(var timeout=CancellationTokenSource.CreateLinkedTokenSource(cancel.Token)){
          timeout.CancelAfter(TimeSpan.FromMinutes(2));
          http.DefaultRequestHeaders.UserAgent.ParseAdd("S-view/"+Current);
          var repo=await ReadApi<RepositoryInfo>(http,"",timeout.Token);
          if(repo==null||repo.id!=1512263726||!String.Equals(repo.full_name,Source,StringComparison.OrdinalIgnoreCase)||
            (prefs.trustedRepository!=0&&repo.id!=prefs.trustedRepository))
            throw new Friendly("L’identité du dépôt a changé. Mise à jour bloquée.");
          repository=repo.id;
          var r=await ReadApi<ReleaseData>(http,"/releases/latest",timeout.Token);
          var v=Newer(r,Current);
          if(v==null){Notify("Aucune version stable plus récente que la version "+Current+" n’a été trouvée.");return;}
          var a=Select(r);
          Notify("Téléchargement de la version "+v+" et vérification du fichier…");
          Directory.CreateDirectory(cache);
          string local=Path.Combine(cache,"S-view-"+v+".exe");
          await Download(http,a,local,v,timeout.Token);
          if(closing)return;
          path=local;asset=a;version=v;
          Notify("Version "+v+" téléchargée et vérifiée. "+(prefs.enabled&&prefs.trustedRepository==repository?"Installation prévue en quittant S-view.":"Cliquez sur « Installer ». S-view se ferme, se met à jour et se rouvre."));
        }
      }catch(Friendly ex){Notify(ex.Message);}
       catch(Exception){Notify("Recherche impossible. Vérifiez l’accès à GitHub ou réessayez plus tard. La version installée reste utilisable.");}
      finally{busy=false;Notify(note);}
    }
    public void Show(Form parent){
      using(var d=UI.Popup("Mises à jour",426)){
        UI.Label(d,"Version installée   "+Current+"   ·   Windows x64",24,56,462,30,10.6f,true);
        UI.Label(d,"Source GitHub   "+Source,24,89,462,25,10.5f,false);
        var state=UI.Label(d,note,24,119,462,81,10.5f,false);
        var auto=new Toggle{Text="Rechercher et télécharger automatiquement",Bounds=new Rectangle(24,204,462,32),Checked=prefs.enabled,Font=UI.Font(10.5f)};
        var apply=new Toggle{Text="Installer en quittant S-view",Bounds=new Rectangle(24,240,462,32),Checked=prefs.trustedRepository>0,Font=UI.Font(10.5f)};
        d.Controls.Add(auto);d.Controls.Add(apply);
        d.Describe(auto,"Recherche au démarrage puis toutes les 30 minutes. Seules les versions stables plus récentes sont téléchargées.");
        d.Describe(apply,"Vérifiez d’abord que le dépôt indiqué vous appartient. Ce choix autorise ses programmes à s’installer en quittant S-view.");
        var locked=UI.Label(d,"Installer en quittant S-view",44,240,440,32,10.5f,false);
        var warning=UI.Label(d,"",24,278,462,67,9.7f,false);
        var close=(Button)d.CancelButton;close.Text="Fermer";
        var check=UI.Button(d,"Vérifier",24,367,135,async delegate{await Check();});
        var install=UI.Button(d,"Installer",357,367,128,delegate{
          if(!Ready)return;
          d.Close();parent.BeginInvoke((Action)(()=>InstallNow(parent)));
        },true);
        Action paint=delegate{
          if(d.IsDisposed)return;
          state.Text=note;check.Enabled=!busy;install.Enabled=Ready&&!busy;
          apply.Enabled=auto.Checked&&!busy&&(repository>0||prefs.trustedRepository!=0);
          apply.Visible=apply.Enabled;locked.Visible=!apply.Enabled;
          install.Visible=Ready;auto.Enabled=true;
          check.Visible=!busy;
          warning.Text=!auto.Checked?"Utilisez « Vérifier » pour chercher une mise à jour manuellement.":
            !apply.Enabled?"Après une vérification du dépôt, vous pourrez autoriser l’installation en quittant S-view.":
            apply.Checked?"Les versions vérifiées seront installées quand vous quitterez S-view. Votre registre sera conservé.":
            "L’installation demande votre accord. N’autorisez l’installation automatique que si vous faites confiance à ce dépôt.";
        };
        bool editing=false;
        EventHandler save=delegate{
          if(editing)return;
          editing=true;
          try{
            if(!auto.Checked)apply.Checked=false;
            Save(auto.Checked,apply.Checked?(repository>0?repository:prefs.trustedRepository):0);
            if(Ready)note="Version "+version+" vérifiée. "+(apply.Checked?"Installation prévue en quittant S-view.":"Cliquez sur « Installer » pour mettre à jour S-view.");
          }catch(Exception ex){auto.Checked=prefs.enabled;apply.Checked=prefs.trustedRepository>0;UI.Error(d,ex);}
          finally{editing=false;paint();}
        };
        auto.CheckedChanged+=save;apply.CheckedChanged+=save;
        Changed+=paint;paint();
        try{d.ShowDialog(parent);}finally{Changed-=paint;}
      }
    }
    /// Ferme S-view, installe la version vérifiée puis rouvre l’application. La fermeture peut encore être annulée si un travail est en cours.
    public void InstallNow(Form parent){
      if(!Ready||busy||closing)return;
      requested=true;parent.Close();
      if(!closing)requested=false;
    }
    public static string Arguments(string directory,bool reopen){return "/SILENT /NORESTART /SP- "+(reopen?"/RELANCE=1 ":"")+"/DIR=\""+directory+"\"";}
    public void Finish(){
      closing=true;cancel.Cancel();
      if(Ready&&(requested||(prefs.enabled&&repository>0&&prefs.trustedRepository==repository)))pending=this;
    }
    // Le programme d'installation ne doit être lancé qu'après libération du mutex.
    public static void InstallAfterExit(){
      var m=pending;
      if(m==null)return;
      try {
        using(var hold=File.Open(m.path,FileMode.Open,FileAccess.Read,FileShare.Read)){
          if(!VerifiedFile(m.path,m.asset,m.version))throw new InvalidDataException();
          Process.Start(new ProcessStartInfo(m.path,Arguments(Application.StartupPath,m.requested)){
            WorkingDirectory=Application.StartupPath,UseShellExecute=false
          });
        }
      }catch{MessageBox.Show("Installation bloquée. Rouvrez S-view pour vérifier à nouveau la mise à jour.","S-view",MessageBoxButtons.OK,MessageBoxIcon.Warning);}
    }
  }
}
