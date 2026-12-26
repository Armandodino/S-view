using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SView {
  // Paramètres, connexions mémorisées et état des sites.
  public partial class MainWindow {
    readonly Dictionary<string,string> details=new Dictionary<string,string>();
    readonly HashSet<string> alerts=new HashSet<string>();
    readonly Dictionary<string,SiteState> siteStates=new Dictionary<string,SiteState>();
    readonly Dictionary<string,long[]> spaces=new Dictionary<string,long[]>();
    Dictionary<string,List<SitePoint>> siteHistory=new Dictionary<string,List<SitePoint>>();
    string HistoryFile{get{return System.IO.Path.Combine(folder,"historique-sites.json");}}
    void LoadHistory(){
      try{if(System.IO.File.Exists(HistoryFile))siteHistory=Json.Create().Deserialize<Dictionary<string,List<SitePoint>>>(System.IO.File.ReadAllText(HistoryFile))??siteHistory;}
      catch(Exception e){if(!(e is System.IO.IOException||e is UnauthorizedAccessException||e is ArgumentException||e is InvalidOperationException))throw;}
    }
    void SaveHistory(){
      foreach(string id in siteHistory.Keys.Where(k=>!inventory.Rows.Any(r=>r.id==k)).ToArray())siteHistory.Remove(id);
      try{System.IO.File.WriteAllText(HistoryFile,Json.Create().Serialize(siteHistory));}catch(System.IO.IOException){}catch(UnauthorizedAccessException){}
    }
    // Ce dont les pages ont besoin.
    public List<Record> Records{get{return inventory.Rows;}}
    public Sessions Cloud{get{return sessions;}}
    public bool IsAlert(Record r){return alerts.Contains(r.id);}
    public string State(Record r){string s;return measures.TryGetValue(r.id,out s)?s:null;}
    public string Detail(Record r){string s;return details.TryGetValue(r.id,out s)?s:State(r)??"";}
    public SiteState SiteOf(string id){SiteState s;return siteStates.TryGetValue(id,out s)?s:null;}
    public List<SitePoint> HistoryOf(string id){List<SitePoint> s;return siteHistory.TryGetValue(id,out s)?s:null;}
    public bool Space(out long used,out long free){used=spaces.Values.Sum(v=>v[0]);free=spaces.Values.Sum(v=>v[1]);return spaces.Count>0;}
    public bool CanOpen(Record r){return sessions.Has(r.id)||CloudLogin(r)!=null;}
    public void OpenTerminal(Record r){Go("Terminal");terminal.Start(r);}
    public Preferences Prefs{get{return prefs;}}
    public void SavePrefs(){watching=prefs.servers;prefs.Save(folder);}
    /// Prévient une seule fois quand un service passe de bon à mauvais.
    void Flag(Record r,bool good){
      if(good){
        if(alerts.Remove(r.id)&&prefs.notify)Notify(Locked?"S-view":r.name,"Retour à la normale.");
        return;
      }
      if(alerts.Add(r.id)&&prefs.notify)Notify(Locked?"S-view":r.name,Locked?"Incident détecté. Déverrouillez S-view pour consulter le détail.":Detail(r));
    }
    Preferences prefs;
    string folder;
    bool probing;
    DateTime lastSites;

    Form Front(){return Form.ActiveForm??this;}
    static CheckBox Check(Control p,string text,bool value,int x,int y,int width){
      var c=new Toggle{Text=text,Checked=value,Location=new Point(x,y),Size=new Size(width,28),Font=UI.Font(10),ForeColor=UI.Ink,UseMnemonic=false};
      p.Controls.Add(c);return c;
    }
    public static void OpenSite(string url){
      string safe=Sites.Address(url);
      if(safe!="")Process.Start(new ProcessStartInfo(safe){UseShellExecute=true});
    }
    static string Reason(Exception e){return e is Friendly?e.Message:"Opération impossible. Vérifiez la connexion et réessayez.";}

    public async Task CheckSites(){
      if(probing)return;
      probing=true;lastSites=DateTime.UtcNow;
      try{
        var list=inventory.Rows.Where(r=>r.web!=""&&r.type!="vps").ToArray();
        var results=await Task.WhenAll(list.Select(r=>{string url=r.web;return Task.Run(()=>Sites.Check(url));}));
        if(IsDisposed)return;
        for(int i=0;i<list.Length;i++){
          if(!inventory.Rows.Contains(list[i]))continue;
          measures[list[i].id]=results[i].text;details[list[i].id]=results[i].detail;
          siteStates[list[i].id]=results[i];
          List<SitePoint> h;if(!siteHistory.TryGetValue(list[i].id,out h))siteHistory[list[i].id]=h=new List<SitePoint>();
          h.Add(new SitePoint{at=DateTimeOffset.UtcNow.ToUnixTimeSeconds(),ms=results[i].ms,ok=results[i].ok||results[i].text.StartsWith("Certificat :",StringComparison.Ordinal)});
          if(h.Count>2016)h.RemoveRange(0,h.Count-2016);
          Flag(list[i],results[i].ok);
        }
        SaveHistory();RefreshRows();if(page is SitesPage)page.Arrive();
        int bad=results.Count(x=>!x.ok);
        if(list.Length>0)footer.Text="Sites vérifiés à "+DateTime.Now.ToString("HH:mm")+"    ·    "+(list.Length-bad)+" en ligne"+(bad>0?"    ·    "+bad+" à vérifier":"");
      }catch(Exception e){if(!IsDisposed)footer.Text=Reason(e);}
      finally{probing=false;}
    }
    // Reprend les connexions mémorisées à l’ouverture.
    async Task Resume(){
      try{
        if(prefs.sites)await CheckSites();
        if(IsDisposed)return;
        if(prefs.servers){watching=true;await Scan();}
        if(IsDisposed)return;
        var saved=Vault.Read("lws",LwsAddress);
        if(saved!=null)await SyncLws(saved,false);
        if(IsDisposed)return;
        var vps=Vault.Read("lws-vps",KvmAddress);
        if(vps!=null)await SyncVps(vps.key);
        foreach(var r in inventory.Rows.Where(x=>x.type=="cloud"&&!sessions.Has(x.id)).ToArray()){
          if(IsDisposed)return;
          if(CloudLogin(r)!=null)try{await ReadFolder(r,new string[0]);}catch(Friendly e){measures[r.id]=e.Message;}
        }
        if(!IsDisposed)RefreshRows();
      }catch(Exception e){if(!IsDisposed)footer.Text=Reason(e);}
    }

    const string LwsAddress="https://api.lws.net/";
    Login CloudLogin(Record r){
      var a=Vault.Read(r.id,r.web);
      if(a==null||r.user=="")return null;
      a.url=Sessions.CloudFolder(r.web,r.user);return a;
    }
    public async Task<Folder> ReadFolder(Record r,string[] path){
      Login a=sessions.Has(r.id)?null:CloudLogin(r);
      if(a==null&&!sessions.Has(r.id))throw new Friendly("Indiquez d’abord le mot de passe d’application de ce cloud.");
      var f=ConvertData<Folder>(await sessions.Dav(r.id,a,path));
      if(path.Length==0&&f.used.HasValue)spaces[r.id]=new[]{f.used.Value,f.free??0};
      return f;
    }
    public bool ConnectCloud(Record r){
      Record saved=null;
      using(var d=UI.Popup(r==null?"Ajouter un cloud":"Connecter le cloud",520)){
        var state=UI.Label(d,"Collez l’adresse de votre Nextcloud, telle que vous l’ouvrez dans le navigateur.",24,56,460,44,10,false);
        UI.Label(d,"Nom",24,104,460,22,10,false);var name=UI.Input(d,r==null?"Nextcloud":r.name,24,128,461);
        UI.Label(d,"Adresse",24,166,460,22,10,false);var addr=UI.Input(d,r==null?"":r.web,24,190,461);
        var known=r==null?null:Vault.Read(r.id,r.web);
        UI.Label(d,"Identifiant",24,228,460,22,10,false);var user=UI.Input(d,known!=null?known.user:r==null?"":r.user,24,252,461);
        UI.Label(d,known!=null?"Mot de passe d’application (vide : garder l’actuel)":"Mot de passe d’application",24,290,460,22,10,false);
        var key=UI.Input(d,"",24,314,461);key.UseSystemPasswordChar=true;
        d.Describe(addr,"Par exemple https://cloud.exemple.com. S-view trouve seul l’adresse WebDAV.");
        d.Describe(key,"Mot de passe créé dans Nextcloud, page Sécurité. Il se révoque sans changer votre mot de passe principal.");
        UI.Button(d,"Créer un mot de passe d’application",24,354,282,delegate{OpenSite(Sessions.CloudBase(addr.Text)+"/settings/user/security");});
        var keep=Check(d,"Mémoriser dans le coffre de Windows",true,24,404,400);
        d.Describe(keep,"Le mot de passe est chiffré par Windows pour votre compte. Décochez pour le garder seulement jusqu’à la fermeture.");
        Button go=null;
        go=UI.Button(d,"Connexion",357,461,128,async delegate{
          go.Enabled=false;state.ForeColor=UI.Soft;state.Text="Connexion en cours…";
          try{
            var v=r==null?new Record{type="cloud"}:new Record{id=r.id,type="cloud",plan=r.plan,date=r.date,mode=r.mode,source=r.source,provider=r.provider};
            v.name=name.Text;v.web=Sessions.CloudBase(addr.Text);
            string secret=key.Text;
            if(secret==""){
              var old=r==null?null:Vault.Read(r.id,v.web);
              if(old==null)throw new Friendly("Saisissez le mot de passe d’application de ce cloud.");
              secret=old.key;
            }
            var a=new Login{user=user.Text.Trim(),key=secret,url=v.web};
            v.user=await sessions.CloudUser(a);
            var f=ConvertData<Folder>(await sessions.Dav(v.id,new Login{user=a.user,key=a.key,url=Sessions.CloudFolder(v.web,v.user)},new string[0]));
            if(d.IsDisposed||IsDisposed)return;
            inventory.Write(v,r);
            key.Clear();
            if(keep.Checked)Vault.Write(v.id,a);else Vault.Delete(v.id);
            if(f.used.HasValue)spaces[v.id]=new[]{f.used.Value,f.free??0};
            saved=v;d.Close();
          }catch(Exception e){if(!d.IsDisposed){state.ForeColor=UI.Alert;state.Text=Reason(e);go.Enabled=true;}}
        },true);
        d.AcceptButton=go;
        d.Shown+=delegate{if(addr.Text=="")addr.Focus();else if(user.Text=="")user.Focus();else key.Focus();};
        d.ShowDialog(Front());
      }
      if(saved==null||IsDisposed)return false;
      RefreshRows();footer.Text="Cloud connecté.";return true;
    }
    void ConnectLws(){
      using(var d=UI.Popup("Connecter LWS",600)){
        var state=UI.Label(d,"Deux clés, à créer dans votre espace LWS. Vous pouvez n’en remplir qu’une. Votre mot de passe LWS n’est jamais demandé.",24,55,460,48,10,false);
        var known=Vault.Read("lws",LwsAddress);var knownVps=Vault.Read("lws-vps",KvmAddress);
        UI.Label(d,"VPS",24,110,200,26,11.5f,true);
        UI.Label(d,knownVps==null?"Clé API du panel VPS, en lecture seule":"Clé API du panel VPS (vide : garder l’actuelle)",24,138,460,22,10,false);
        var token=UI.Input(d,"",24,162,310);token.UseSystemPasswordChar=true;
        d.Describe(token,"Page API / MCP du panel VPS. Choisissez le niveau « lecture seule » et autorisez votre adresse IP.");
        UI.Button(d,"Créer la clé",345,161,140,()=>OpenSite(KvmAddress+"kvm/api"));
        UI.Label(d,"Domaines et hébergements",24,216,300,26,11.5f,true);
        UI.Label(d,"Numéro client",24,244,156,22,10,false);var user=UI.Input(d,known==null?"":known.user,24,268,150);
        UI.Label(d,known==null?"Clé API de production":"Clé API (vide : garder l’actuelle)",190,244,290,22,10,false);var key=UI.Input(d,"",190,268,295);key.UseSystemPasswordChar=true;
        d.Describe(user,"Numéro de compte LWS, sans le préfixe LWS-.");
        d.Describe(key,"Page Api LWS de votre espace client : cliquez sur votre numéro LWS en haut à droite.");
        UI.Button(d,"Ouvrir l’espace client",24,314,200,()=>OpenSite("https://panel.lws.fr/"));
        UI.Label(d,"LWS n’accepte que les adresses Internet autorisées. Ajoutez la vôtre sur les deux pages. Si votre connexion change d’adresse, il faudra l’ajouter aussi.",24,366,460,66,9.7f,false);
        var keep=Check(d,"Mémoriser dans le coffre de Windows",true,24,442,400);
        d.Describe(keep,"Les clés sont chiffrées pour votre compte Windows. Décochez pour les garder seulement jusqu’à la fermeture.");
        Button go=null;
        go=UI.Button(d,"Connexion",357,541,128,async delegate{
          go.Enabled=false;state.ForeColor=UI.Soft;state.Text="Connexion en cours…";
          try{
            string secret=key.Text!=""?key.Text.Trim():known!=null&&user.Text.Trim()==known.user?known.key:"",vps=token.Text!=""?token.Text.Trim():knownVps!=null?knownVps.key:"";
            if(secret==""&&vps=="")throw new Friendly("Saisissez au moins une des deux clés.");
            if(vps!=""){
              string problem=await SyncVps(vps);if(d.IsDisposed||IsDisposed)return;
              if(problem!=null)throw new Friendly("VPS : "+problem);
              if(keep.Checked)Vault.Write("lws-vps",new Login{user="vps",key=vps,url=KvmAddress});else Vault.Delete("lws-vps");
            }
            if(secret!=""){
              var a=new Login{user=user.Text.Trim(),key=secret,url=LwsAddress};
              string problem=await SyncLws(a,false);if(d.IsDisposed||IsDisposed)return;
              if(problem!=null)throw new Friendly("Domaines : "+problem);
              if(keep.Checked)Vault.Write("lws",a);else Vault.Delete("lws");
            }
            d.Close();
          }catch(Exception e){if(!d.IsDisposed){state.ForeColor=UI.Alert;state.Text=Reason(e);go.Enabled=true;}}
        },true);
        d.AcceptButton=go;d.ShowDialog(Front());
      }
    }
  }
  public sealed class SubscriptionsPage : Page {
    public SubscriptionsPage(MainWindow w,Action<Page> build):base(w,"Abonnements","Échéances de vos serveurs, domaines, clouds et autres contrats."){build(this);}
    public override void Arrange(int w,int h){W.ArrangeSubscriptions(w,h);}
  }
  public partial class MainWindow {
    public sealed class SettingsPage : Page {
      readonly DataGridView table;readonly Label note,look,auto,about,credits;readonly ComboBox theme;readonly CheckBox sites,servers,notify;readonly Button[] left;readonly Button addCloud,addServer,site,help,password,lockNow;bool filling;
      public SettingsPage(MainWindow w):base(w,"Paramètres","Connexions, apparence et contrôles automatiques."){
        table=Table(this,new[]{"Connexion","Type","État"},new[]{40,20,40},new[]{140,90,140});
        note=UI.Label(this,"Les mots de passe mémorisés sont dans le coffre de Windows, jamais dans le registre.",28,0,632,26,10,false);
        table.CellDoubleClick+=delegate(object o,DataGridViewCellEventArgs e){if(e.RowIndex>=0)try{Configure();}catch(Exception x){UI.Error(this,x);}};
        left=new[]{UI.Button(this,"Modifier",0,0,96,Configure),UI.Button(this,"Tester",0,0,86,()=>Run(Test)),UI.Button(this,"Oublier l’accès",0,0,132,Forget)};
        addCloud=UI.Button(this,"+  Cloud",0,0,98,()=>{W.ConnectCloud(null);Arrive();});
        addServer=UI.Button(this,"+  Serveur",0,0,110,()=>{W.Edit(null);Arrive();});
        look=UI.Label(this,"Apparence",0,0,300,28,12,true);
        theme=UI.Combo(this,new[]{"Comme Windows","Thème clair","Thème sombre"},0,0,0,220);
        theme.SelectedIndexChanged+=delegate{if(filling)return;W.SetTheme(new[]{"auto","light","dark"}[theme.SelectedIndex]);Save();};
        auto=UI.Label(this,"Contrôles automatiques",0,0,300,28,12,true);
        sites=Check(this,"Vérifier les sites toutes les 5 minutes",true,0,0,420);
        servers=Check(this,"Contrôler les serveurs toutes les 60 secondes",true,0,0,420);
        notify=Check(this,"Signaler les incidents et les rétablissements",true,0,0,420);
        W.Describe(sites,"Ouvre la page publique de chaque fiche avec une adresse. Aucun identifiant n’est envoyé.");
        W.Describe(servers,"Relevé SSH en lecture seule avec votre clé.");
        EventHandler change=delegate{if(!filling)Save();};sites.CheckedChanged+=change;servers.CheckedChanged+=change;notify.CheckedChanged+=change;
        password=UI.Button(this,"Mot de passe",0,0,130,W.SetPassword);lockNow=UI.Button(this,"Verrouiller",0,0,120,W.LockNow);
        W.Describe(password,"Protéger S-view par un mot de passe, demandé à l’ouverture et après un verrouillage.");
        about=UI.Label(this,"À propos",0,0,300,28,12,true);
        credits=UI.Label(this,"S-view "+MainWindow.Current.ToString(3)+"\nConçu et développé par Armando ANZAN\n© 2026 Armando ANZAN",0,0,420,66,10,false);
        site=UI.Button(this,"Page du projet",0,0,130,()=>MainWindow.OpenSite("https://github.com/"+UpdateManager.Source));
        help=UI.Button(this,"Aide",0,0,70,W.ShowHelp);W.updates=UI.Button(this,"Mises à jour",0,0,130,()=>W.manager.Show(W));
      }
      public override void Arrange(int w,int h){
        int th=Math.Max(104,h-88-46-34-212);
        Put(table,28,88,w-56,th);int y=88+th+10,x=28;
        foreach(var b in left){int bw=b==left[0]?96:b==left[1]?86:132;Put(b,x,y,bw,36);x+=bw+10;}
        Put(addServer,w-28-110,y,110,36);Put(addCloud,w-28-110-108,y,98,36);
        y+=40;Put(note,30,y,w-58,26);y+=32;
        int half=(w-56-24)/2,r=28+half+24;
        Put(auto,28,y,half,26);Put(sites,28,y+30,half,28);Put(servers,28,y+62,half,28);Put(notify,28,y+94,half,28);Put(password,28,y+130,134,34);Put(lockNow,170,y+130,116,34);
        Put(look,r,y,120,26);Put(theme,r+124,y-3,Math.Min(200,half-124),32);
        Put(about,r,y+36,half,26);Put(credits,r,y+64,half,62);
        Put(W.updates,r,y+130,120,34);Put(site,r+128,y+130,120,34);Put(help,r+256,y+130,60,34);
      }
      void Save(){var p=W.Prefs;p.sites=sites.Checked;p.servers=servers.Checked;p.notify=notify.Checked;p.theme=new[]{"auto","light","dark"}[theme.SelectedIndex];W.SavePrefs();}
      public override void Arrive(){
        filling=true;var p=W.Prefs;sites.Checked=p.sites;servers.Checked=p.servers;notify.Checked=p.notify;theme.SelectedIndex=p.theme=="light"?1:p.theme=="dark"?2:0;filling=false;
        int at=table.CurrentRow==null?0:table.CurrentRow.Index;table.Rows.Clear();
        lockNow.Enabled=Guard.Exists(W.folder);
        table.Rows.Add("Compte LWS","Hébergeur",W.hasLws||W.hasKvm?"Connecté":Vault.Read("lws",LwsAddress)!=null||Vault.Read("lws-vps",KvmAddress)!=null?"Mémorisé":"À configurer");
        foreach(var r in W.Records.Where(x=>x.type=="vps"||x.type=="cloud").OrderBy(x=>x.type).ThenBy(x=>x.name)){
          string s=r.type=="cloud"?(W.sessions.Has(r.id)?"Connecté":W.CloudLogin(r)!=null?"Mémorisé":"À configurer"):r.host==""?"À configurer":W.State(r)??"Non testé";
          table.Rows[table.Rows.Add(r.name,r.type=="cloud"?"Cloud":"Serveur",s)].Tag=r;
        }
        if(at<table.RowCount)table.CurrentCell=table.Rows[at].Cells[0];
      }
      Record Current(){return table.CurrentRow==null?null:(Record)table.CurrentRow.Tag;}
      void Configure(){
        if(table.CurrentRow==null)return;
        var r=Current();if(r==null)W.ConnectLws();else if(r.type=="cloud")W.ConnectCloud(r);else W.Edit(r);
        Arrive();
      }
      void Forget(){
        var r=Current();note.ForeColor=UI.Soft;
        if(r!=null&&r.type=="vps"){note.Text="Ce serveur utilise une clé SSH. S-view n’enregistre aucun mot de passe pour lui.";return;}
        string key=r==null?"lws":r.id;Vault.Delete(key);W.sessions.Disconnect(key);W.spaces.Remove(key);if(r==null){W.hasLws=W.hasKvm=false;W.kvm=null;Vault.Delete("lws-vps");}
        note.Text="Accès oublié sur cet ordinateur. La fiche est conservée.";Arrive();
      }
      async Task Test(){
        if(table.CurrentRow==null)return;
        var r=Current();left[1].Enabled=false;note.ForeColor=UI.Soft;note.Text="Test en cours…";string result;bool good=true;
        try{
          if(r==null){
            var a=Vault.Read("lws",LwsAddress);var b=Vault.Read("lws-vps",KvmAddress);
            if(a==null&&!W.hasLws&&b==null&&!W.hasKvm)throw new Friendly("Configurez d’abord le compte LWS.");
            string problem=a!=null||W.hasLws?await W.SyncLws(a,false):null;if(problem!=null)throw new Friendly("Domaines : "+problem);
            if(b!=null||W.hasKvm)problem=await W.SyncVps(b==null?null:b.key);if(problem!=null)throw new Friendly("VPS : "+problem);
            result="Compte LWS : connexion réussie.";
          }else if(r.type=="cloud"){
            var f=await W.ReadFolder(r,new string[0]);
            result=r.name+" : connexion réussie, "+f.entries.Count+" élément(s), "+SizeOf(f.used)+" utilisés.";
          }else{
            if(r.host=="")throw new Friendly("Renseignez l’adresse et l’utilisateur de ce serveur.");
            if(W.checking)throw new Friendly("Un contrôle est déjà en cours. Réessayez dans un instant.");
            await W.Scan(r);good=!W.IsAlert(r);result=r.name+" : "+(W.State(r)??"aucun relevé");
          }
        }catch(Exception e){good=false;result=Reason(e);}
        if(IsDisposed)return;
        left[1].Enabled=true;note.ForeColor=good?UI.Good:UI.Alert;note.Text=result;Arrive();
      }
    }
  }
}
