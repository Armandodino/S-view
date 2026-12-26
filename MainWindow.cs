using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Net;
using System.Diagnostics;

namespace SView {
  public partial class MainWindow : ScaledForm {
    string[] kinds={"vps","domain","cloud","other"},kindNames={"Serveur","Domaine","Sauvegarde","Autre service"},renews={"unknown","manual","auto"},renewNames={"À vérifier","Manuel","Automatique"};
    CultureInfo fr=CultureInfo.GetCultureInfo("fr-FR");
    Inventory inventory;
    Sessions sessions=new Sessions();
    Dictionary<string,string> measures=new Dictionary<string,string>();
    DataGridView grid;
    Label next,info,footer;
    TextBox search;
    ComboBox filter;
    Button export,import,alarm,updates,install;bool updateNotice;
    System.Windows.Forms.Timer clock;
    bool watching,hasLws,checking,syncing;
    DateTime lastLws;
    readonly UpdateManager manager;
    Panel dock;
    Label author;
    Island cpu,ram,siteIsland,time;
    readonly List<Page> pages=new List<Page>();
    readonly List<NavButton> nav=new List<NavButton>();
    Page page;
    TerminalPage terminal;
    CloudPage cloudPage;
    /// Faux pendant les tests : aucun accès au réseau n’est déclenché.
    public readonly bool Live;
    public static Version Current{get{return typeof(MainWindow).Assembly.GetName().Version;}}
    bool background;
    public MainWindow(string path,bool online=false,bool backgroundStart=false) {
      background=backgroundStart;
      if(background){Opacity=0;ShowInTaskbar=false;}
      Live=online;folder=path;prefs=Preferences.Load(path);UI.Apply(UI.Wanted(prefs.theme));
      UI.Window(this,"S-view",1260,780);StartPosition=FormStartPosition.CenterScreen;
      inventory=new Inventory(path);LoadHistory();
      dock=new Panel{BackColor=UI.Panel,Name="cadre"};Controls.Add(dock);
      cpu=new Island("CPU",()=>Go("Serveurs"));ram=new Island("RAM",()=>Go("Serveurs"));
      siteIsland=new Island("sites",()=>Go("Sites"));time=new Island("",()=>Go("Accueil"));
      lockIsland=new Island("",LockNow,7);lockIsland.AccessibleName="Verrouiller";Describe(lockIsland,"Verrouiller S-view (Ctrl+L)");
      Controls.AddRange(new Control[]{cpu,ram,siteIsland,time,lockIsland});
      author=UI.Label(this,"S-view "+Current.ToString(3)+"   ·   Armando ANZAN",0,0,260,24,9.2f,false);author.TextAlign=ContentAlignment.MiddleRight;
      manager=new UpdateManager(path);
      footer=UI.Label(this,"",0,0,700,26,9.5f,false);
      terminal=new TerminalPage(this);cloudPage=new CloudPage(this);
      AddPage(new HomePage(this));AddPage(new ServersPage(this));AddPage(terminal);AddPage(cloudPage);AddPage(new SitesPage(this));
      AddPage(new SubscriptionsPage(this,BuildSubscriptions));AddPage(new SettingsPage(this));
      if(online){
        tray=new NotifyIcon{Icon=Icon,Text="S-view",Visible=true};
        var menu=new ContextMenuStrip();menu.Items.Add("Ouvrir S-view",null,delegate{RestoreWindow();});menu.Items.Add("Verrouiller",null,delegate{if(Enabled||Guard.Exists(folder)){RestoreWindow();LockNow();}});menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("Quitter S-view",null,delegate{ExitFromTray();});
        tray.ContextMenuStrip=menu;
        tray.DoubleClick+=delegate{RestoreWindow();};
        tray.BalloonTipClicked+=delegate{
          // Seule la notification de mise à jour installe : les alertes de panne ouvrent simplement S-view.
          bool update=updateNotice;RestoreWindow();if(update&&Enabled&&!covered)manager.InstallNow(this);
        };
      }
      install=UI.Button(this,"",0,0,250,()=>manager.InstallNow(this),true);install.Visible=false;
      Describe(install,"Ferme S-view, installe la nouvelle version et rouvre l’application.");
      manager.Changed+=delegate{
        if(IsDisposed)return;
        if(manager.Ready)install.Text="Installer la version "+manager.Available;
        if(!covered&&install.Visible!=manager.Ready){install.Visible=manager.Ready;install.BringToFront();}
        updates.Text=manager.Ready?"Installer "+manager.Available:"Mises à jour";
        ((RoundButton)updates).Active=manager.Ready;
        Text=manager.Ready?"S-view  ·  Mise à jour "+manager.Available+" disponible":"S-view";
        if(manager.Ready&&notified!=manager.Available){
          notified=manager.Available;
          Notify("S-view "+notified+" est disponible","Cliquez ici pour l’installer. S-view se ferme puis se rouvre tout seul.");updateNotice=true;
        }
      };
      Describe(updates,"Voir la version installée et rechercher les versions publiées sur GitHub.");
      KeyPreview=true;
      KeyDown+=delegate(object sender,KeyEventArgs e){
        if(covered)return;
        if(e.Control&&!e.Alt&&!e.Shift&&e.KeyCode==Keys.L&&page!=terminal){e.SuppressKeyPress=true;LockNow();return;}
        if(page==terminal)return;
        if(e.KeyCode==Keys.F1){e.SuppressKeyPress=true;ShowHelp();}
        else if(e.Control&&!e.Alt&&e.KeyCode>=Keys.D1&&e.KeyCode<=Keys.D7){e.SuppressKeyPress=true;Go(pages[e.KeyCode-Keys.D1].Name);}
      };
      RefreshRows();Go("Accueil");
      BuildLock();
      var second=new System.Windows.Forms.Timer{Interval=5000};second.Tick+=delegate{CheckIdle();Islands();if(page is HomePage)((HomePage)page).Tick();};second.Start();Disposed+=delegate{second.Dispose();};
      clock=new System.Windows.Forms.Timer{Interval=60000};
      clock.Tick+=async delegate{
        try{
          if(!Live)return;
          if(!started&&!backgroundStart)return;
          manager.Schedule();
          if(prefs.servers)await Scan();
          if(prefs.sites&&(DateTime.UtcNow-lastSites).TotalMinutes>=5)await CheckSites();
          if(started&&(hasLws||hasKvm)&&(DateTime.UtcNow-lastLws).TotalHours>=6){if(hasLws)await SyncLws(null,false);if(hasKvm&&!IsDisposed)await SyncVps(null);}
        }catch(Exception e){if(!IsDisposed)footer.Text=Reason(e);}
      };clock.Start();
      footer.TextChanged+=delegate{Tips.SetToolTip(footer,footer.Text);};
      Shown+=async delegate{
        if(background)Hide();
        if(!Live)return;
        if(!Guard.Exists(folder)){await Begin();return;}
        if(!background){veil.Give();return;}
        // Les contrôles sans coffre restent indépendants du déverrouillage.
        try{
          manager.Schedule();
          watching=prefs.servers;
          await Task.WhenAll(prefs.servers?Scan():Task.FromResult(0),prefs.sites?CheckSites():Task.FromResult(0));
        }catch(Exception ex){if(!IsDisposed)footer.Text=Reason(ex);}
      };
      if(Live){Microsoft.Win32.SystemEvents.SessionSwitch+=SessionSwitch;Microsoft.Win32.SystemEvents.PowerModeChanged+=PowerSwitch;Microsoft.Win32.SystemEvents.UserPreferenceChanged+=SystemTheme;}
      FormClosing+=delegate(object o,FormClosingEventArgs e){
        if(e.CloseReason!=CloseReason.UserClosing)return;
        if(tray!=null&&!quitting&&!manager.Installing){
          e.Cancel=true;
          if(!Visible)return;
          if(Guard.Exists(folder))LockNow();
          Hide();
          if(!explained&&!updateNotice){
            explained=true;
            Notify("S-view reste actif","Contrôles selon vos paramètres. Double-cliquez sur l’icône près de l’horloge pour revenir. Clic droit pour quitter.");
          }
          return;
        }
        int open=terminal.Open_Count;string busy=cloudPage.Busy?"Un transfert de fichiers est en cours.":open>0?open+" session(s) de terminal encore ouverte(s).":"";
        if(busy!=""&&MessageBox.Show(this,busy+" Fermer S-view quand même ?","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)e.Cancel=true;
        else cloudPage.Cancel();
      };
      FormClosed+=delegate{if(Live){Microsoft.Win32.SystemEvents.UserPreferenceChanged-=SystemTheme;Microsoft.Win32.SystemEvents.SessionSwitch-=SessionSwitch;Microsoft.Win32.SystemEvents.PowerModeChanged-=PowerSwitch;}clock.Dispose();if(tray!=null)tray.Dispose();sessions.Dispose();manager.Finish();};
    }
    void AddPage(Page p){
      pages.Add(p);Controls.Add(p);
      var b=new NavButton(p.Name,pages.Count-1,()=>Go(p.Name));b.Font=UI.Font(8.5f);nav.Add(b);dock.Controls.Add(b);
    }
    public void Go(string name){
      var next=pages.First(p=>p.Name==name);
      if(page!=null&&page!=next)page.Quit();
      page=next;
      foreach(var p in pages)p.Visible=p==next&&!covered;
      for(int i=0;i<pages.Count;i++){nav[i].Selected=pages[i]==next;nav[i].Invalidate();}
      next.BringToFront();next.Arrive();
    }
    // Même priorité sur l’accueil et dans les indicateurs permanents.
    public Record PriorityServer(){
      return inventory.Rows.Where(x=>x.type=="vps"&&x.host!="")
        .OrderByDescending(x=>IsAlert(x)?(Latest(x)==null?3:2):State(x)==null?0:1)
        .FirstOrDefault();
    }
    public Metrics Latest(Record r){
      var point=r==null?null:Series(r).LastOrDefault();
      return point==null?null:point.data;
    }
    void Islands(){
      var r=PriorityServer();
      var last=Latest(r);
      string source=r==null?"Aucun serveur":r.name+" · "+(State(r)??"En attente");
      Tips.SetToolTip(cpu,source);Tips.SetToolTip(ram,source);
      if(last==null){cpu.Set("—",0,false);ram.Set("—",0,false);}
      else{cpu.Set(last.cpu+" %",last.cpu/100.0,last.cpu>=90);ram.Set(last.ram+" %",last.ram/100.0,last.ram>=90);}
      var web=inventory.Rows.Where(x=>x.type!="vps"&&x.web!="").ToList();int up=web.Count(x=>SiteOf(x.id)!=null&&!IsAlert(x));
      siteIsland.Set(web.Count==0?"—":up+"/"+web.Count,web.Count==0?0:(double)up/web.Count,up<web.Count);
      time.Set(DateTime.Now.ToString("HH:mm"),-1,false);time.Text=DateTime.Now.ToString("ddd d",fr);
    }
    public string PageName{get{return page.Name;}}
    void SystemTheme(object o,Microsoft.Win32.UserPreferenceChangedEventArgs e){if(prefs.theme=="auto"&&IsHandleCreated)BeginInvoke((Action)delegate{SetTheme("auto");});}
    public void SetTheme(string theme){
      prefs.theme=theme;
      if(UI.Apply(UI.Wanted(theme))){RefreshRows();page.Arrive();}
    }
    void Notify(string title,string text){updateNotice=false;if(tray!=null)try{tray.ShowBalloonTip(15000,title,text,ToolTipIcon.Info);}catch(System.ComponentModel.Win32Exception){}}
    void BuildSubscriptions(Page p){
      UI.Button(p,"+  Ajouter",28,86,126,()=>Edit(null),true);
      import=UI.Button(p,"Importer",164,86,100,Import);
      export=UI.Button(p,"Exporter",274,86,100,()=>Export(false));
      alarm=UI.Button(p,"Exporter les rappels",384,86,183,()=>Export(true));
      var pdf=UI.Button(p,"Rapport PDF",577,86,118,Report);var lws=UI.Button(p,"Actualiser LWS",705,86,138,RefreshLws);
      Describe(pdf,"Tableau des services et de leurs échéances, prêt à montrer ou à imprimer.");
      Describe(lws,"Lit les dates d’expiration de vos VPS, domaines et hébergements chez LWS.");
      next=UI.Label(p,"",28,132,370,30,11.5f,true);
      search=UI.Input(p,"",0,134,222,true);
      search.TextChanged+=delegate{RefreshRows();};
      filter=UI.Combo(p,new[]{"Tous les services","Serveurs","Domaines","Sauvegardes","Autres services","Sous 30 jours","Dates dépassées","Sans date"},0,0,134,186);
      filter.SelectedIndexChanged+=delegate{RefreshRows();};
      grid=UI.Table(p,28,174,1000,320,new[]{"Service","Type","Expiration","Délai","Renouvellement","État","Site"},new[]{22,13,13,11,15,18,8});
      grid.Tag=new[]{128,100,110,90,132,140,72};
      grid.CellClick+=delegate(object o,DataGridViewCellEventArgs e){
        if(e.RowIndex<0)return;
        var r=(Record)grid.Rows[e.RowIndex].Tag;
        try{if(e.ColumnIndex==6&&r.web!="")OpenSite(r.web);else Edit(r);}catch(Exception ex){UI.Error(this,ex);}
      };
      grid.KeyDown+=delegate(object o,KeyEventArgs e){if(e.KeyCode==Keys.Enter&&grid.CurrentRow!=null){e.SuppressKeyPress=true;Edit((Record)grid.CurrentRow.Tag);}};
      string[] tips={"Nom et offre de la fiche. Cliquez pour voir les détails.","Serveur, domaine, sauvegarde ou autre abonnement.","Échéance enregistrée. LWS fournit la date de l’hébergement associé.","Nombre de jours restants, ou date déjà passée.","Indication locale. Vérifiez l’option chez votre fournisseur.","Sites : page publique joignable et certificat valable. Serveurs : dernier relevé.","Ouvrir le site dans votre navigateur."};
      for(int i=0;i<tips.Length;i++)grid.Columns[i].ToolTipText=tips[i];
      grid.Paint+=PaintEmpty;
      info=UI.Label(p,"",28,490,600,28,9.7f,false);
      Describe(import,"Ajouter les fiches d’un fichier JSON S-view. Les doublons de même nom et de même type sont ignorés.");
      Describe(export,"Conserver une copie JSON de toutes les fiches, y compris les chemins, adresses et utilisateurs SSH. Gardez-la privée.");
      Describe(search,"Rechercher par nom, fournisseur, offre ou adresse de serveur.");
      Describe(filter,"Filtrer par service ou échéance. Les dates dépassées figurent aussi dans « Sous 30 jours ».");
      Describe(alarm,"Créer un fichier de calendrier avec des rappels 30, 7 et 1 jour avant les échéances renseignées.");
    }
    public void ArrangeSubscriptions(int w,int h){
      int right=w-28;
      Place(filter,right-186,134,186,30);int sw=w<900?170:222;Place(search,right-186-12-sw,133,sw,30);Place(next,28,132,w-56-186-sw-30,32);
      Place(grid,28,174,w-56,h-174-30);Place(info,32,h-27,w-60,26);
    }
    NotifyIcon tray;
    string notified;
    bool quitting,explained;
    void ExitFromTray(){
      if(!Enabled)return;
      if(!Visible&&(cloudPage.Busy||terminal.Open_Count>0))RestoreWindow();
      quitting=true;
      try{Close();}finally{quitting=false;}
    }
    internal void RestoreWindow(){
      if(!Visible){
        if(background){background=false;ShowInTaskbar=true;Opacity=1;}
        Show();
        if(!covered){page.Arrive();OfferPassword();}
        else veil.Give();
      }
      if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
      Activate();
    }
    public void ShowHelp(){
      using(var d=new ScaledForm()){
        UI.Window(d,"Aide — S-view",690,526);
        d.FormBorderStyle=FormBorderStyle.FixedDialog;d.MaximizeBox=false;d.MinimizeBox=false;
        UI.Label(d,"Guide de S-view",24,15,600,37,15,true);
        string guide;
        using(var reader=new StreamReader(typeof(MainWindow).Assembly.GetManifestResourceStream("Guide.txt"),Encoding.UTF8))guide=reader.ReadToEnd();
        var body=new TextBox{Multiline=true,ReadOnly=true,ScrollBars=ScrollBars.Vertical,WordWrap=true,BackColor=UI.Panel,ForeColor=UI.Ink,BorderStyle=BorderStyle.FixedSingle,Font=UI.Font(11),Bounds=new Rectangle(24,66,642,380),Text=guide.Replace("\r","").Replace("\n","\r\n")};
        d.Controls.Add(body);
        d.CancelButton=UI.Button(d,"Fermer",545,466,121,d.Close,true);
        d.Shown+=delegate{body.Select(0,0);};d.ShowDialog(this);
      }
    }
    public int Count {get{return grid.RowCount;}}
    protected override void Reflow(){
      if(dock==null||page==null||IsDisposed||WindowState==FormWindowState.Minimized||ClientSize.Width<Px(930)||ClientSize.Height<Px(550))return;
      int w=(int)Math.Round(ClientSize.Width/Factor),h=(int)Math.Round(ClientSize.Height/Factor);
      if(covered){veil.Bounds=ClientRectangle;veil.Arrange(w,h);return;}
      const int item=86;int bar=item*nav.Count+20,left=(w-bar)/2,y=h-82;
      Place(dock,left,y,bar,72);
      for(int i=0;i<nav.Count;i++)nav[i].SetBounds(Px(i*item),0,Px(item-2),dock.ClientSize.Height);
      bool wide=left>=28+282;
      foreach(var x in new[]{cpu,ram,siteIsland,time,lockIsland})x.Visible=true;
      if(!wide){
        Place(cpu,left-140,y,132,34);Place(ram,left-140,y+38,132,34);
        Place(siteIsland,left+bar+8,y,136,34);Place(time,left+bar+8,y+38,96,34);
        Place(lockIsland,left+bar+110,y+38,34,34);
      }
      if(wide){Place(cpu,left-256,y+14,118,44);Place(ram,left-128,y+14,118,44);Place(siteIsland,left+bar+10,y+14,110,44);Place(time,left+bar+128,y+14,110,44);Place(lockIsland,left+bar+246,y+14,44,44);}
      foreach(var p in pages){p.SetBounds(0,0,ClientSize.Width,Px(h-118)+2);p.Compose(w,h-118);}
      Place(install,w-28-250,14,250,36);install.BringToFront();
      Place(footer,30,h-112,w-60-270,24);Place(author,w-30-260,h-112,260,24);
    }
    void PaintEmpty(object sender,PaintEventArgs e){
      if(grid.RowCount!=0)return;
      int x=grid.ClientSize.Width/2,top=grid.ColumnHeadersHeight,mid=(grid.ClientSize.Height+top)/2;
      bool first=inventory.Rows.Count==0;
      int offset=first&&grid.ClientSize.Height-top>Px(164)?Px(15):0;
      if(offset>0){
        using(var pen=new Pen(UI.Soft,Math.Max(1,Px(1.3f)))){
          for(int i=0;i<2;i++){
            int y=mid-Px(61)+i*Px(13);
            e.Graphics.DrawRectangle(pen,x-Px(16),y,Px(32),Px(9));
            e.Graphics.DrawLine(pen,x-Px(11),y+Px(4),x-Px(7),y+Px(4));
          }
        }
      }
      var flags=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.WordBreak;
      using(var heading=UI.Font(13,true,Factor))
      using(var body=UI.Font(10.5f,false,Factor)){
        TextRenderer.DrawText(e.Graphics,first?"Aucun abonnement enregistré":"Aucun résultat",heading,
          new Rectangle(0,mid+offset-Px(36),x*2,Px(33)),UI.Ink,flags);
        TextRenderer.DrawText(e.Graphics,first?"Cliquez sur « Ajouter » pour saisir une échéance.\nVous pouvez aussi importer un registre ou connecter LWS dans Paramètres.":"Essayez un autre nom ou sélectionnez « Tous les services ».",body,
          new Rectangle(0,mid+offset,x*2,Px(48)),UI.Soft,flags);
      }
    }
    void RefreshRows(){
      if(IsDisposed||grid==null)return;
      DateTime today=DateTime.Today;
      int total=inventory.Rows.Count;
      int soon=inventory.Rows.Count(r=>r.Due.HasValue&&r.Due.Value<=today.AddDays(30));
      next.Text=total==0?"Mes abonnements":total+" abonnement"+(total>1?"s":"")+"    ·    "+soon+" sous 30 jours";
      grid.Rows.Clear();
      foreach(var r in inventory.Rows.OrderBy(r=>r.Due??DateTime.MaxValue).ThenBy(r=>r.name)){
        int day=r.Due.HasValue?(int)(r.Due.Value-today).TotalDays:Int32.MaxValue;
        int i=filter.SelectedIndex;
        if(i>0&&i<5&&kinds[i-1]!=r.type||i==5&&day>30||i==6&&day>=0||i==7&&r.Due.HasValue)continue;
        if((r.name+" "+r.provider+" "+r.plan+" "+r.host+" "+r.web).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)<0)continue;
        string wait=!r.Due.HasValue?"—":day<0?"Dépassée":day==0?"Aujourd’hui":day==1?"Demain":day+" jours";
        string stat;
        if(!measures.TryGetValue(r.id,out stat))stat=r.type!="vps"?(r.web==""?"—":"Non testé"):r.host==""?"À configurer":"Non testé";
        var row=grid.Rows[grid.Rows.Add(r.name+(r.provider==""?"":"  ·  "+r.provider),kindNames[Array.IndexOf(kinds,r.type)],r.Due.HasValue?r.Due.Value.ToString("dd MMM yyyy",fr):"À préciser",wait,renewNames[Array.IndexOf(renews,r.mode)],stat,r.web==""?"":"Ouvrir")];
        row.Tag=r;row.Cells[0].ToolTipText=String.Join("  ·  ",new[]{r.name,r.provider,r.plan}.Where(t=>!String.IsNullOrEmpty(t)));
        string detail;
        row.Cells[5].ToolTipText=details.TryGetValue(r.id,out detail)?detail:stat;
        row.Cells[6].ToolTipText=r.web;
        if(alerts.Contains(r.id))row.Cells[5].Style.ForeColor=UI.Alert;
        if(day<=30)row.Cells[3].Style.ForeColor=UI.Alert;
      }
      grid.ClearSelection();
      grid.Invalidate();
      if(page is HomePage)((HomePage)page).Fill();
      Islands();
      info.Text=total==0?"Registre local":"Cliquez sur une ligne pour consulter ou modifier une fiche.";
    }
    void ResetRows(){search.Clear();filter.SelectedIndex=0;RefreshRows();}
    public void Edit(Record r,string kind="vps"){
      var a=r??new Record{type=kind};
      using(var d=UI.Popup(r==null?"Ajouter un abonnement":"Détails de l’abonnement",604)){
        UI.Label(d,"Type de service",24,63,210,22,10,false);var type=UI.Combo(d,kindNames,Array.IndexOf(kinds,a.type),24,89,217);
        UI.Label(d,"Renouvellement",260,63,220,22,10,false);var mode=UI.Combo(d,renewNames,Array.IndexOf(renews,a.mode),260,89,225);
        UI.Label(d,"Nom du service",24,126,215,22,10,false);var name=UI.Input(d,a.name,24,152,217);
        UI.Label(d,"Fournisseur",260,126,220,22,10,false);
        var provider=UI.Input(d,a.provider==""&&a.source=="lws"?"LWS":a.provider,260,152,225);
        provider.MaxLength=80;d.Describe(provider,"Nom libre de l’hébergeur ou du prestataire. Vous pouvez laisser ce champ vide.");
        UI.Label(d,"Offre ou description",24,192,210,23,10,false);var plan=UI.Input(d,a.plan,24,218,217);
        UI.Label(d,"Expiration, jj/mm/aaaa (facultative)",260,192,222,23,10,false);
        var date=UI.Input(d,a.Due.HasValue?a.Due.Value.ToString("dd/MM/yyyy",CultureInfo.InvariantCulture):"",260,218,225);
        var title=UI.Label(d,"Accès SSH facultatif",24,264,461,29,11,true);
        var caption=UI.Label(d,"Adresse du serveur",24,304,210,21,10,false);
        var host=UI.Input(d,a.host,24,329,212);
        var userCaption=UI.Label(d,"Utilisateur",249,304,145,21,10,false);
        var user=UI.Input(d,a.user,249,329,145);
        var portCaption=UI.Label(d,"Port",406,304,78,21,10,false);
        var port=UI.Input(d,a.port.ToString(),406,329,79);
        var webCaption=UI.Label(d,"Adresse du site (facultative)",24,304,460,21,10,false);
        var web=UI.Input(d,a.web,24,329,461);
        d.Describe(web,"Adresse https:// à surveiller et à ouvrir depuis le tableau. Aucun identifiant n’est envoyé.");
        var shellCaption=UI.Label(d,"Compte du terminal (facultatif)",24,364,215,21,10,false);
        var shell=UI.Input(d,a.shell,24,389,212);
        var keyCaption=UI.Label(d,"Fichier de clé SSH (facultatif)",249,364,236,21,10,false);
        var keyPath=UI.Input(d,a.key,249,389,188);
        var browse=UI.Button(d,"…",445,386,40,delegate{
          using(var o=new OpenFileDialog{Title="Clé SSH privée",InitialDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh"),Filter="Tous les fichiers|*.*",RestoreDirectory=true})
            if(o.ShowDialog(d)==DialogResult.OK)keyPath.Text=o.FileName;
        });
        d.Describe(shell,"Par exemple root. Vide : le même compte que la lecture des mesures.");
        d.Describe(keyPath,"Clé utilisée par le terminal. Vide : clés habituelles d’OpenSSH. Seul le chemin est enregistré.");
        d.Describe(name,"Nom unique pour ce type de service. Pour un domaine, utilisez le nom complet.");
        d.Describe(type,"Sélectionnez le contrat à suivre. Seuls les serveurs Linux proposent un accès SSH.");
        d.Describe(mode,"Indication de suivi. Pour changer le renouvellement effectif, ouvrez votre espace client.");
        d.Describe(plan,"Nom de l’offre ou remarque. Ne saisissez aucun mot de passe.");
        d.Describe(date,"Par exemple 31/12/2027. Laissez vide si la date est inconnue.");
        d.Describe(host,"Nom DNS ou adresse IP du serveur Linux que vous administrez.");
        d.Describe(user,"Utilisateur Linux autorisé à lire les indicateurs de ce serveur par clé SSH.");
        d.Describe(port,"Port SSH du serveur, généralement 22.");
        Action adjust=delegate{foreach(Control c in new Control[]{title,caption,host,userCaption,user,portCaption,port,shellCaption,shell,keyCaption,keyPath,browse})c.Visible=type.SelectedIndex==0;
          title.Visible=true;title.Text=type.SelectedIndex==0?"Accès SSH facultatif":"Site web";webCaption.Visible=web.Visible=type.SelectedIndex!=0;};
        adjust();type.SelectedIndexChanged+=delegate{adjust();};
        UI.Label(d,a.source=="lws"?"Source LWS · date de l’hébergement associé. Une date modifiée devient manuelle.":"Laissez la date vide si elle est inconnue.",24,446,460,55,9.7f,false);
        if(r!=null)UI.Button(d,"Retirer",24,545,94,delegate{
          if(MessageBox.Show(d,"Retirer uniquement cette fiche du registre local ? Le contrat distant ne sera pas modifié.","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
            inventory.Save(inventory.Rows.Where(x=>x!=r).ToList());measures.Remove(r.id);details.Remove(r.id);alerts.Remove(r.id);Vault.Delete(r.id);sessions.Disconnect(r.id);d.Close();RefreshRows();}
        });
        d.AcceptButton=UI.Button(d,"Enregistrer",357,545,128,delegate{
          int n;if(!Int32.TryParse(port.Text,out n))n=0;
          string due="";DateTime day;
          if(date.Text.Trim()!=""){
            if(!DateTime.TryParseExact(date.Text.Trim(),new[]{"d/M/yyyy","d-M-yyyy","d.M.yyyy","yyyy-MM-dd"},CultureInfo.InvariantCulture,DateTimeStyles.None,out day))throw new Friendly("Écrivez la date sous la forme jj/mm/aaaa, par exemple 31/12/2027.");
            due=day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
          }
          var v=new Record {type=kinds[type.SelectedIndex],name=name.Text,provider=provider.Text,files=a.files,plan=plan.Text,mode=renews[mode.SelectedIndex],
            date=due,user=user.Text,host=host.Text,port=n};
          if(v.type=="cloud")v.user=a.type=="cloud"?a.user:"";
          if(v.type=="vps"){v.shell=shell.Text;v.key=keyPath.Text;}
          v.web=v.type=="vps"?a.web:Sites.Address(web.Text);
          if(a.source=="lws"&&v.type==a.type&&v.name==a.name&&v.date==a.date)v.source="lws";
          inventory.Write(v,r);
          if(v.host!=a.host||v.port!=a.port||v.user!=a.user){history.Remove(v.id);watching=prefs.servers;measures.Remove(v.id);alerts.Remove(v.id);}
          if(v.web!=a.web){siteStates.Remove(v.id);measures.Remove(v.id);details.Remove(v.id);alerts.Remove(v.id);sessions.Disconnect(v.id);lastSites=DateTime.MinValue;}
          d.Close();ResetRows();
        },true);
        d.Shown+=delegate{name.Focus();};d.ShowDialog(Front());
      }
    }

void Import(){
      using(var d=new OpenFileDialog{Title="Importer un registre S-view",Filter="Registre S-view (*.json)|*.json",RestoreDirectory=true}){
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        int known=inventory.Differences(d.FileName);
        bool update=known>0&&MessageBox.Show(this,known+" fiche(s) de ce fichier existent déjà avec des informations différentes. Les mettre à jour ?\n\nNon : seules les nouvelles fiches sont ajoutées.","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes;
        int count=inventory.Import(d.FileName,update);ResetRows();
        footer.Text=count+" fiche(s) ajoutée(s)"+(update?", "+known+" mise(s) à jour.":". Les fiches déjà présentes sont inchangées.");lastSites=DateTime.MinValue;
      }
    }
    static string CalendarText(string s){return s.Replace("\\","\\\\").Replace(",","\\,").Replace(";","\\;");}
    public static string Calendar(List<Record> records){
        var l=new List<string>{"BEGIN:VCALENDAR","VERSION:2.0","PRODID:-//S-view//Echeances//FR","CALSCALE:GREGORIAN"};
        foreach(var r in records.Where(v=>v.Due.HasValue)){
            l.Add("BEGIN:VEVENT");l.Add("UID:"+r.id+"@suivi-lws.local");
            l.Add("DTSTAMP:"+DateTime.UtcNow.ToString("yyyyMMdd'T'HHmmss'Z'",CultureInfo.InvariantCulture));
            l.Add("DTSTART;VALUE=DATE:"+r.date.Replace("-",""));l.Add("SUMMARY:Échéance · "+CalendarText(r.name));
            foreach(int days in new[]{30,7,1}){
                l.Add("BEGIN:VALARM");l.Add("TRIGGER:-P"+days+"D");l.Add("ACTION:DISPLAY");
                l.Add("DESCRIPTION:"+CalendarText(r.name)+" · échéance dans "+days+" j");l.Add("END:VALARM");
            }
            l.Add("END:VEVENT");
        }
        l.Add("END:VCALENDAR");
        var buffer=new StringBuilder();
        foreach(string line in l){
            int width=0;var chars=StringInfo.GetTextElementEnumerator(line);
            while(chars.MoveNext()){
                string c=chars.GetTextElement();int n=Encoding.UTF8.GetByteCount(c);
                if(width+n>75){buffer.Append("\r\n ");width=1;}
                buffer.Append(c);width+=n;
            }
            buffer.Append("\r\n");
        }
        return buffer.ToString();
    }
    void Export(bool cal){
      if(cal&&!inventory.Rows.Any(v=>v.Due.HasValue))throw new Friendly("Renseignez au moins une date d’expiration.");
      using(var d=new SaveFileDialog{FileName=cal?"S-view-Echeances.ics":"S-view-Abonnements.json",RestoreDirectory=true,OverwritePrompt=true,
         Filter=cal?"Calendrier (*.ics)|*.ics":"Registre (*.json)|*.json"}){
         if(d.ShowDialog(this)!=DialogResult.OK)return;
         if(!String.Equals(Path.GetExtension(d.FileName),cal?".ics":".json",StringComparison.OrdinalIgnoreCase))throw new Friendly("Extension incorrecte.");
         File.WriteAllText(d.FileName,cal?Calendar(inventory.Rows):inventory.ToJson(),new UTF8Encoding(false));
         footer.Text=cal?"Fichier prêt à importer dans votre agenda. Rappels à 30, 7 et 1 jour.":"Registre exporté. Gardez cette copie dans un dossier privé.";
      }
    }
    static T ConvertData<T>(object value){var json=Json.Create();return json.Deserialize<T>(json.Serialize(value));}
    /// Renvoie null en cas de réussite, sinon le motif.
    /// Complète une fiche avec les informations du fournisseur. Une date saisie à la main n’est jamais remplacée.
    static bool Fill(Record v,string date,string plan,string renew){
      if(v.source!="lws"&&v.date!="")return false;
      if(!String.IsNullOrEmpty(date)){v.date=date;v.source="lws";}
      if(!String.IsNullOrEmpty(plan)&&(v.plan==""||v.source=="lws"&&v.type=="domain"))v.plan=plan;
      if(!String.IsNullOrEmpty(renew)&&(v.mode=="unknown"||v.source=="lws"))v.mode=renew;
      if(v.provider=="")v.provider="LWS";
      return true;
    }
    static string HostOf(string web){Uri u;return Uri.TryCreate(web,UriKind.Absolute,out u)?u.Host:"";}
    public static int Merge(List<Record> list,Hosting[] rows){
      int changed=0;
      foreach(var row in rows){
        int at=list.FindIndex(r=>r.type=="domain"&&String.Equals(r.name,row.domain,StringComparison.OrdinalIgnoreCase));
        if(at<0)at=list.FindIndex(r=>r.type!="vps"&&String.Equals(HostOf(r.web),row.domain,StringComparison.OrdinalIgnoreCase));
        var v=at<0?new Record{type="domain",source="lws",name=row.domain}:ConvertData<Record>(list[at]);
        if(!Fill(v,row.date_expiration,row.package,row.renew))continue;
        v.Validate();if(at<0)list.Add(v);else list[at]=v;changed++;
      }
      return changed;
    }
    public static int Merge(List<Record> list,List<Vps> rows){
      int changed=0;
      foreach(var row in rows){
        int at=row.ip==""?-1:list.FindIndex(r=>r.type=="vps"&&r.host==row.ip);
        if(at<0)at=list.FindIndex(r=>r.type=="vps"&&String.Equals(r.name,row.name,StringComparison.OrdinalIgnoreCase));
        var v=at<0?new Record{type="vps",source="lws",name=row.name}:ConvertData<Record>(list[at]);
        if(!Fill(v,row.date,row.plan,null))continue;
        v.Validate();if(at<0)list.Add(v);else list[at]=v;changed++;
      }
      return changed;
    }
    // Les pages gardent la fiche affichée : elles sont rouvertes après une mise à jour.
    void Synced(string text){RefreshRows();if(!covered)page.Arrive();footer.Text=text;}
    async Task<string> SyncLws(Login input,bool alert){
      if(syncing)return "Une lecture LWS est déjà en cours.";
      syncing=true;footer.Text="Lecture des domaines et hébergements LWS…";
      try{
        var rows=ConvertData<Hosting[]>(await sessions.Hosting(input));if(IsDisposed)return null;
        var list=inventory.Rows.ToList();int changed=Merge(list,rows);
        inventory.Save(list);lastLws=DateTime.UtcNow;hasLws=true;
        Synced(changed+" domaine(s) ou hébergement(s) LWS à jour. Vos dates saisies à la main sont conservées.");
        return null;
      }catch(Exception e){
        if(input!=null){sessions.Disconnect("lws");hasLws=false;}
        lastLws=DateTime.UtcNow;
        if(!IsDisposed){footer.Text="Lecture LWS impossible. "+Reason(e);if(alert)UI.Error(Front(),e);}
        return Reason(e);
      }finally{syncing=false;}
    }
    bool hasKvm;string kvm;
    const string KvmAddress="https://panelkvm.lws.net/";
    async Task<string> SyncVps(string token){
      if(syncing)return "Une lecture LWS est déjà en cours.";
      syncing=true;footer.Text="Lecture des VPS LWS…";
      try{
        var rows=await sessions.Servers(token??kvm);if(IsDisposed)return null;
        var list=inventory.Rows.ToList();int changed=Merge(list,rows);
        inventory.Save(list);lastLws=DateTime.UtcNow;hasKvm=true;if(token!=null)kvm=token;
        Synced(changed+" VPS LWS à jour.");
        return null;
      }catch(Exception e){
        lastLws=DateTime.UtcNow;if(token!=null)hasKvm=false;
        if(!IsDisposed)footer.Text="Lecture des VPS impossible. "+Reason(e);
        return Reason(e);
      }finally{syncing=false;}
    }
    /// Bouton « Actualiser LWS » : domaines, hébergements et VPS.
    async void RefreshLws(){
      if(!hasLws&&!hasKvm){ConnectLws();return;}
      string a=hasLws?await SyncLws(null,false):null,b=hasKvm&&!IsDisposed?await SyncVps(null):null;
      if(!IsDisposed&&!covered&&(a??b)!=null)UI.Error(Front(),new Friendly(a??b));
    }
    void Report(){
      if(inventory.Rows.Count==0)throw new Friendly("Ajoutez d’abord un abonnement.");
      using(var d=new SaveFileDialog{FileName="Etat des abonnements "+DateTime.Today.ToString("yyyy-MM-dd")+".pdf",RestoreDirectory=true,OverwritePrompt=true,Filter="Document PDF (*.pdf)|*.pdf"}){
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        File.WriteAllBytes(d.FileName,Pdf.Report(inventory.Rows,DateTime.Today,r=>kindNames[Array.IndexOf(kinds,r.type)],r=>renewNames[Array.IndexOf(renews,r.mode)]));
        footer.Text="Rapport enregistré : "+Path.GetFileName(d.FileName);
        Process.Start(new ProcessStartInfo(d.FileName){UseShellExecute=true});
      }
    }
    /// Demande le compte et la clé du terminal. Renvoie la fiche à jour, ou null.
    public Record AskShell(Record r){
      Record saved=null;var keys=Ssh.Keys();
      using(var d=UI.Popup("Compte du terminal",420)){
        UI.Label(d,"Un vrai terminal demande un compte Linux autorisé à ouvrir une session. Le compte « "+r.user+" » sert aux mesures"+(r.user=="sview"?", en lecture seule.":"."),24,56,462,46,10,false);
        UI.Label(d,"Compte Linux",24,112,460,22,10,false);var user=UI.Input(d,r.shell!=""?r.shell:"root",24,136,461);
        UI.Label(d,"Clé SSH",24,182,460,22,10,false);
        var choices=new List<string>{""};choices.AddRange(keys);if(r.key!=""&&!choices.Contains(r.key))choices.Add(r.key);
        var key=UI.Combo(d,choices.Select(k=>k==""?"Clés habituelles d’OpenSSH":Path.GetFileName(k)).ToArray(),Math.Max(0,choices.IndexOf(r.key)),24,208,350);
        UI.Button(d,"Parcourir",385,206,100,delegate{
          using(var o=new OpenFileDialog{Title="Clé SSH privée",InitialDirectory=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh"),Filter="Tous les fichiers|*.*",RestoreDirectory=true})
            if(o.ShowDialog(d)==DialogResult.OK){choices.Add(o.FileName);key.Items.Add(Path.GetFileName(o.FileName));key.SelectedIndex=choices.Count-1;}
        });
        UI.Label(d,"Seuls le nom du compte et le chemin de la clé sont enregistrés. Le mot de passe ou la phrase secrète se tape ensuite dans le terminal.",24,256,461,50,9.7f,false);
        d.AcceptButton=UI.Button(d,"Continuer",357,361,128,delegate{
          if(user.Text.Trim()=="")throw new Friendly("Indiquez le compte Linux.");
          var v=ConvertData<Record>(r);v.shell=user.Text.Trim();v.key=choices[key.SelectedIndex];
          inventory.Write(v,r);saved=v;d.Close();
        },true);
        d.Shown+=delegate{user.Focus();user.SelectAll();};d.ShowDialog(Front());
      }
      if(saved!=null)RefreshRows();
      return saved;
    }
    public static string SizeOf(long? n){
      if(!n.HasValue)return "—";
      double s=n.Value;int u=0;while(s>=1000&&u<4){u++;s/=1000;}
      return s.ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"))+" "+new[]{"o","Ko","Mo","Go","To"}[u];
    }
    readonly Dictionary<string,List<Reading>> history=new Dictionary<string,List<Reading>>();
    public List<Reading> Series(Record r){
      List<Reading> data;
      if(!history.TryGetValue(r.id,out data))history[r.id]=data=new List<Reading>();
      return data;
    }
    void Remember(Record r,Metrics m){
      var data=Series(r);if(data.Count>0)Reading.Interval(data.Last().data,m);data.Add(new Reading{data=m});
      if(data.Count>360)data.RemoveAt(0);
    }
    public void ChooseFiles(Record r){
      using(var d=UI.Popup("Fichiers à surveiller",408)){
        UI.Label(d,"Un chemin absolu par ligne, 16 maximum. Par exemple /srv/backup/base.sql. Seuls le type, la présence, la lisibilité et la taille non nulle sont contrôlés.",24,55,462,72,10,false);
        var field=new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Both,WordWrap=false,BackColor=UI.Panel,ForeColor=UI.Ink,Font=UI.Font(10),Bounds=new Rectangle(24,136,462,196),Text=r.files.Replace("\n","\r\n")};
        d.Controls.Add(field);
        UI.Button(d,"Enregistrer",357,349,128,delegate{
          var value=String.Join("\n",Ssh.Paths(field.Text));
          if(value!=r.files){
            var old=r.files;r.files=value;
            try{inventory.Save(inventory.Rows.ToList());}catch{r.files=old;throw;}
            Series(r).Clear();measures.Remove(r.id);alerts.Remove(r.id);
          }
          d.Close();
        },true);
        d.ShowDialog(Front());
      }
    }
    public async Task Scan(Record single=null){
      if(checking)return;checking=true;
      int ok=0,failed=0;
      try{
        foreach(var v in inventory.Rows.Where(r=>r.type=="vps"&&r.host!=""&&(single==null||r==single)).ToArray()){
          if(IsDisposed)return;
          if(!inventory.Rows.Contains(v))continue;
          footer.Text="Contrôle SSH de "+v.name+"…";
          try {
            var m=await Task.Run(()=>Ssh.Measure(v.Access(),v.files));
            if(IsDisposed)return;
            if(!inventory.Rows.Contains(v))continue;
            Remember(v,m);
            measures[v.id]=Reading.Status(m)=="Aucun seuil dépassé"?"CPU "+m.cpu+" % · RAM "+m.ram+" %":Reading.Status(m);ok++;
            Flag(v,Reading.Status(m)=="Aucun seuil dépassé");
          }catch(Exception e){if(IsDisposed||!inventory.Rows.Contains(v))continue;failed++;Remember(v,null);measures[v.id]=e is Friendly?e.Message:"Échec du contrôle";Flag(v,false);}
          RefreshRows();
        }
        footer.Text="SSH à "+DateTime.Now.ToString("HH:mm")+"    ·    "+ok+" accès confirmé(s)    ·    "+failed+" échec(s)"+(watching?"    ·    Toutes les 60 s":"");
      }finally{checking=false;}
    }
  }
  static class Program {
    [STAThread] public static void Main(string[] args){
      bool background=args.Contains("--background");
      bool first;
      using(var mutex=new System.Threading.Mutex(true,@"Local\SView.Wpf.Production.01",out first)){
        using(var wake=new System.Threading.EventWaitHandle(false,System.Threading.EventResetMode.AutoReset,@"Local\SView.Show.01")){
        if(!first){if(!background)wake.Set();return;}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
          string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"S-view","Registre");
          using(var window=new MainWindow(root,true,background))
          using(var timer=new System.Windows.Forms.Timer{Interval=500}){
            timer.Tick+=delegate{if(wake.WaitOne(0)&&!window.IsDisposed)window.RestoreWindow();};
            timer.Start();Application.Run(window);
          }
        }catch(Exception e){MessageBox.Show("S-view ne peut pas ouvrir le registre local. Vos données sont conservées.\n"+e.GetType().Name,"S-view");}
      }
      }
      UpdateManager.InstallAfterExit();
    }
  }
}
