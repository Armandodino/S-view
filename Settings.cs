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
    Preferences prefs;
    string folder;
    bool probing;
    DateTime lastSites;

    Form Front(){return Form.ActiveForm??this;}
    static CheckBox Check(Control p,string text,bool value,int x,int y,int width){
      var c=new CheckBox{Text=text,Checked=value,Location=new Point(x,y),Size=new Size(width,28),Font=UI.Font(10),ForeColor=UI.Ink,UseMnemonic=false};
      p.Controls.Add(c);return c;
    }
    static void OpenSite(string url){
      string safe=Sites.Address(url);
      if(safe!="")Process.Start(new ProcessStartInfo(safe){UseShellExecute=true});
    }
    static string Reason(Exception e){return e is Friendly?e.Message:"Opération impossible. Vérifiez la connexion et réessayez.";}

    async Task CheckSites(){
      if(probing)return;
      probing=true;lastSites=DateTime.UtcNow;
      try{
        var list=inventory.Rows.Where(r=>r.web!=""&&r.type!="vps").ToArray();
        var results=await Task.WhenAll(list.Select(r=>{string url=r.web;return Task.Run(()=>Sites.Check(url));}));
        if(IsDisposed)return;
        for(int i=0;i<list.Length;i++){
          if(!inventory.Rows.Contains(list[i]))continue;
          measures[list[i].id]=results[i].text;details[list[i].id]=results[i].detail;
          if(results[i].ok)alerts.Remove(list[i].id);else alerts.Add(list[i].id);
        }
        RefreshRows();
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
      }catch(Exception e){if(!IsDisposed)footer.Text=Reason(e);}
    }

    const string LwsAddress="https://api.lws.net/";
    Login CloudLogin(Record r){
      var a=Vault.Read(r.id,r.web);
      if(a==null||r.user=="")return null;
      a.url=Sessions.CloudFolder(r.web,r.user);return a;
    }
    async Task<Folder> ReadFolder(Record r,string[] path){
      Login a=sessions.Has(r.id)?null:CloudLogin(r);
      if(a==null&&!sessions.Has(r.id))throw new Friendly("Indiquez d’abord le mot de passe d’application de ce cloud.");
      return ConvertData<Folder>(await sessions.Dav(r.id,a,path));
    }
    void ConnectCloud(Record r,bool open=true){
      Folder first=null;Record saved=null;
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
            first=f;saved=v;d.Close();
          }catch(Exception e){if(!d.IsDisposed){state.ForeColor=UI.Alert;state.Text=Reason(e);go.Enabled=true;}}
        },true);
        d.AcceptButton=go;
        d.Shown+=delegate{if(addr.Text=="")addr.Focus();else if(user.Text=="")user.Focus();else key.Focus();};
        d.ShowDialog(Front());
      }
      if(saved==null||IsDisposed)return;
      RefreshRows();footer.Text="Cloud connecté. Consultation uniquement.";
      if(open)Browse(saved,first);
    }
    void OpenCloud(Record r){
      if(sessions.Has(r.id)||CloudLogin(r)!=null)Browse(r);else ConnectCloud(r);
    }
    void CloudPanel(){
      var list=inventory.Rows.Where(r=>r.type=="cloud").ToList();
      if(list.Count==0){ConnectCloud(null);return;}
      if(list.Count==1){OpenCloud(list[0]);return;}
      Record chosen=null;
      using(var d=UI.Popup("Choisir un cloud",330)){
        var box=new ListBox{HorizontalScrollbar=true,Left=24,Top=70,Width=461,Height=170,BackColor=UI.Panel,ForeColor=UI.Ink,BorderStyle=BorderStyle.FixedSingle,Font=UI.Font(10)};
        foreach(var r in list)box.Items.Add(r.name);
        box.SelectedIndex=0;d.Controls.Add(box);
        Action pick=delegate{if(box.SelectedIndex>=0){chosen=list[box.SelectedIndex];d.Close();}};
        d.AcceptButton=UI.Button(d,"Ouvrir",357,271,128,pick,true);
        box.DoubleClick+=delegate{pick();};
        d.ShowDialog(this);
      }
      if(chosen!=null)OpenCloud(chosen);
    }
    void ConnectLws(){
      using(var d=UI.Popup("Connecter LWS",426)){
        var state=UI.Label(d,"Utilisez votre numéro client sans LWS- et votre clé API de production, depuis une adresse IP autorisée.",24,55,460,62,10,false);
        var known=Vault.Read("lws",LwsAddress);
        UI.Label(d,"Numéro client LWS",24,130,460,23,10,false);var user=UI.Input(d,known==null?"":known.user,24,156,461);
        UI.Label(d,known==null?"Clé API LWS":"Clé API LWS (vide : garder l’actuelle)",24,200,460,23,10,false);var key=UI.Input(d,"",24,226,461);key.UseSystemPasswordChar=true;
        d.Describe(user,"Numéro de compte LWS sans le préfixe LWS-.");
        d.Describe(key,"Clé API du compte LWS, créée dans votre espace client.");
        var keep=Check(d,"Mémoriser dans le coffre de Windows",true,24,276,400);
        d.Describe(keep,"La clé est chiffrée par Windows pour votre compte. Décochez pour la garder seulement jusqu’à la fermeture.");
        Button go=null;
        go=UI.Button(d,"Connexion",357,367,128,async delegate{
          go.Enabled=false;state.ForeColor=UI.Soft;state.Text="Connexion en cours…";
          try{
            string secret=key.Text!=""?key.Text:known!=null?known.key:"";
            if(secret=="")throw new Friendly("Saisissez la clé API.");
            var a=new Login{user=user.Text.Trim(),key=secret,url=LwsAddress};
            string problem=await SyncLws(a,false);
            if(d.IsDisposed||IsDisposed)return;
            if(problem!=null)throw new Friendly(problem);
            key.Clear();
            if(keep.Checked)Vault.Write("lws",a);else Vault.Delete("lws");
            d.Close();
          }catch(Exception e){if(!d.IsDisposed){state.ForeColor=UI.Alert;state.Text=Reason(e);go.Enabled=true;}}
        },true);
        d.AcceptButton=go;d.ShowDialog(Front());
      }
    }
    void ShowSettings(){
      using(var d=new ScaledForm()){
        UI.Window(d,"Paramètres — S-view",680,560);
        d.FormBorderStyle=FormBorderStyle.FixedDialog;d.MaximizeBox=false;d.MinimizeBox=false;d.ShowInTaskbar=false;
        UI.Label(d,"Paramètres",24,15,400,37,15,true);
        UI.Label(d,"Vos connexions. Double-cliquez sur une ligne pour la modifier.",24,54,630,26,10,false);
        var table=UI.Table(d,24,88,632,236,new[]{"Connexion","Type","État"},new[]{40,22,38});
        Action fill=delegate{
          int at=table.CurrentRow==null?0:table.CurrentRow.Index;
          table.Rows.Clear();
          table.Rows.Add("Compte LWS","Hébergeur",hasLws?"Connecté":Vault.Read("lws",LwsAddress)!=null?"Mémorisé":"À configurer");
          foreach(var r in inventory.Rows.Where(x=>x.type=="vps"||x.type=="cloud").OrderBy(x=>x.type).ThenBy(x=>x.name)){
            string s;
            if(r.type=="cloud")s=sessions.Has(r.id)?"Connecté":CloudLogin(r)!=null?"Mémorisé":"À configurer";
            else if(r.host=="")s="À configurer";
            else if(!measures.TryGetValue(r.id,out s))s="Non testé";
            table.Rows[table.Rows.Add(r.name,r.type=="cloud"?"Cloud":"Serveur",s)].Tag=r;
          }
          if(at<table.RowCount)table.CurrentCell=table.Rows[at].Cells[0];
        };
        fill();
        var note=UI.Label(d,"Les mots de passe mémorisés sont dans le coffre de Windows, jamais dans le registre.",24,374,632,40,10,false);
        Func<Record> current=()=>table.CurrentRow==null?null:(Record)table.CurrentRow.Tag;
        Action configure=delegate{
          if(table.CurrentRow==null)return;
          var r=current();
          if(r==null)ConnectLws();else if(r.type=="cloud")ConnectCloud(r,false);else Edit(r);
          fill();
        };
        table.CellDoubleClick+=delegate(object o,DataGridViewCellEventArgs e){if(e.RowIndex>=0)try{configure();}catch(Exception ex){UI.Error(d,ex);}};
        UI.Button(d,"Modifier",24,334,96,configure);
        Button test=null;
        test=UI.Button(d,"Tester",130,334,86,async delegate{
          if(table.CurrentRow==null)return;
          var r=current();test.Enabled=false;note.ForeColor=UI.Soft;note.Text="Test en cours…";
          string result;bool good=true;
          try{
            if(r==null){
              var a=Vault.Read("lws",LwsAddress);
              if(a==null&&!hasLws)throw new Friendly("Configurez d’abord le compte LWS.");
              string problem=await SyncLws(a,false);if(problem!=null)throw new Friendly(problem);
              result="Compte LWS : connexion réussie.";
            }else if(r.type=="cloud"){
              var f=await ReadFolder(r,new string[0]);
              result=r.name+" : connexion réussie, "+f.entries.Count+" élément(s), "+SizeOf(f.used)+" utilisés.";
            }else{
              if(r.host=="")throw new Friendly("Renseignez l’adresse et l’utilisateur de ce serveur.");
              if(checking)throw new Friendly("Un contrôle est déjà en cours. Réessayez dans un instant.");
              await Scan(r);
              good=!alerts.Contains(r.id);result=r.name+" : "+(measures.ContainsKey(r.id)?measures[r.id]:"aucun relevé");
            }
          }catch(Exception e){good=false;result=Reason(e);}
          if(d.IsDisposed)return;
          note.ForeColor=good?UI.Ink:UI.Alert;note.Text=result;test.Enabled=true;fill();
        });
        UI.Button(d,"Oublier l’accès",226,334,132,delegate{
          if(table.CurrentRow==null)return;
          var r=current();
          if(r!=null&&r.type=="vps"){note.ForeColor=UI.Soft;note.Text="Ce serveur utilise une clé SSH. S-view n’enregistre aucun mot de passe pour lui.";return;}
          string key=r==null?"lws":r.id;
          Vault.Delete(key);sessions.Disconnect(key);if(r==null)hasLws=false;
          note.ForeColor=UI.Soft;note.Text="Accès oublié sur cet ordinateur. La fiche est conservée.";fill();
        });
        UI.Button(d,"+  Cloud",438,334,98,delegate{ConnectCloud(null,false);fill();});
        UI.Button(d,"+  Serveur",546,334,110,delegate{Edit(null);fill();});
        var sites=Check(d,"Vérifier les sites à l’ouverture, puis toutes les 5 minutes",prefs.sites,24,424,520);
        var servers=Check(d,"Contrôler les serveurs à l’ouverture, puis toutes les 60 secondes",prefs.servers,24,456,560);
        d.Describe(sites,"Ouvre la page publique de chaque fiche avec une adresse. Aucun identifiant n’est envoyé.");
        d.Describe(servers,"Relevé SSH en lecture seule avec votre clé.");
        Action apply=delegate{prefs.sites=sites.Checked;prefs.servers=servers.Checked;watching=servers.Checked;prefs.Save(folder);};
        sites.CheckedChanged+=delegate{try{apply();}catch(Exception e){UI.Error(d,e);}};
        servers.CheckedChanged+=delegate{try{apply();}catch(Exception e){UI.Error(d,e);}};
        d.CancelButton=UI.Button(d,"Fermer",546,506,110,d.Close,true);
        d.ShowDialog(this);
      }
      RefreshRows();
    }
  }
}
