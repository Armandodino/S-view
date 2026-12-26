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
  public class MainWindow : ScaledForm {
    string[] kinds={"vps","domain","cloud","other"},kindNames={"Serveur","Domaine","Sauvegarde","Autre service"},renews={"unknown","manual","auto"},renewNames={"À vérifier","Manuel","Automatique"};
    CultureInfo fr=CultureInfo.GetCultureInfo("fr-FR");
    Inventory inventory;
    Sessions sessions=new Sessions();
    Dictionary<string,string> measures=new Dictionary<string,string>();
    DataGridView grid;
    Label next,info,footer;
    TextBox search;
    ComboBox filter;
    Button add,export,import,ssh,lws,cloud,alarm;
    System.Windows.Forms.Timer clock;
    bool watching,hasLws,hasCloud,checking,syncing;
    DateTime lastLws;
    Button updates,help;
    Label separator;
    readonly UpdateManager manager;
    public MainWindow(string path,bool onlineUpdates=false) {
      UI.Window(this,"S-view",1110,680);StartPosition=FormStartPosition.CenterScreen;
      inventory=new Inventory(path);
      UI.Label(this,"S-view",28,15,320,42,21,true);
      UI.Label(this,"Serveurs, sauvegardes et abonnements",29,57,390,24,10.5f,false);
      add=UI.Button(this,"+  Ajouter",0,30,126,()=>Edit(null),true);
      export=UI.Button(this,"Exporter",0,30,110,()=>Export(false));
      import=UI.Button(this,"Importer",0,30,110,Import);
      separator=UI.Label(this,"",28,94,1000,1,1,false);separator.BackColor=UI.Line;
      next=UI.Label(this,"",28,107,370,38,11.5f,true);
      search=UI.Input(this,"",0,112,222,true);
      search.TextChanged+=delegate{RefreshRows();};
      filter=UI.Combo(this,new[]{"Tous les services","Serveurs","Domaines","Sauvegardes","Autres services","Sous 30 jours","Dates dépassées","Sans date"},0,0,112,186);
      filter.SelectedIndexChanged+=delegate{RefreshRows();};
      grid=UI.Table(this,28,156,1000,320,new[]{"Service","Type","Expiration","Délai","Renouvellement","État SSH"},new[]{22,14,15,13,17,19});
      grid.CellClick+=delegate(object o,DataGridViewCellEventArgs e){if(e.RowIndex>=0)Edit((Record)grid.Rows[e.RowIndex].Tag);};
      grid.KeyDown+=delegate(object o,KeyEventArgs e){if(e.KeyCode==Keys.Enter&&grid.CurrentRow!=null){e.SuppressKeyPress=true;Edit((Record)grid.CurrentRow.Tag);}};
      string[] tips={"Nom et offre de la fiche. Cliquez pour voir les détails.","Serveur, domaine, sauvegarde ou autre abonnement.","Échéance enregistrée. LWS fournit la date de l’hébergement associé.","Nombre de jours restants, ou date déjà passée.","Indication locale. Vérifiez l’option chez votre fournisseur.","Dernier contrôle de la mémoire vive et du disque racine."};
      for(int i=0;i<tips.Length;i++)grid.Columns[i].ToolTipText=tips[i];
      grid.Paint+=PaintEmpty;
      info=UI.Label(this,"",28,490,600,38,9.7f,false);
      alarm=UI.Button(this,"Exporter les rappels",0,500,183,()=>Export(true));
      lws=UI.Button(this,"Connexion LWS",28,562,157,()=>LoginTo(false));
      ssh=UI.Button(this,"Serveurs SSH",195,562,142,SshPanel);
      cloud=UI.Button(this,"WebDAV",347,562,130,()=>LoginTo(true));
      footer=UI.Label(this,"Registre local   ·   Accès distants en lecture seule",28,624,720,34,9.7f,false);
      help=UI.Button(this,"Aide",0,0,78,ShowHelp);
      manager=new UpdateManager(path);
      updates=UI.Button(this,"Mises à jour",0,0,137,()=>manager.Show(this));
      if(onlineUpdates){
        tray=new NotifyIcon{Icon=Icon,Text="S-view · Supervision",Visible=true};
        tray.DoubleClick+=delegate{RestoreWindow();};
        tray.BalloonTipClicked+=delegate{RestoreWindow();if(Enabled&&manager.Ready)manager.Show(this);};
      }
      manager.Changed+=delegate{
        if(IsDisposed)return;
        updates.Text=manager.Ready?"Installer "+manager.Available:"Mises à jour";
        updates.BackColor=manager.Ready?UI.Ink:Color.FromArgb(53,53,53);
        updates.ForeColor=manager.Ready?UI.Bg:UI.Ink;
        updates.FlatAppearance.MouseOverBackColor=manager.Ready?Color.White:Color.FromArgb(70,70,70);
        Text=manager.Ready?"S-view  ·  Mise à jour "+manager.Available+" disponible":"S-view";
        if(manager.Ready&&notified!=manager.Available){
          notified=manager.Available;
          if(tray!=null)try{tray.ShowBalloonTip(15000,"S-view "+notified+" est disponible","Téléchargement vérifié. Cliquez pour ouvrir les mises à jour.",ToolTipIcon.Info);}catch(System.ComponentModel.Win32Exception){}
        }
      };
      Describe(import,"Ajouter les fiches d’un fichier JSON S-view. Les doublons de même nom et de même type sont ignorés.");
      Describe(export,"Conserver une copie JSON de toutes les fiches, y compris les chemins, adresses et utilisateurs SSH. Gardez-la privée.");
      Describe(add,"Enregistrer un service chez le fournisseur de votre choix avec sa date d’expiration.");
      Describe(search,"Rechercher par nom, fournisseur, offre ou adresse de serveur.");
      Describe(filter,"Filtrer par service ou échéance. Les dates dépassées figurent aussi dans « Sous 30 jours ».");
      Describe(lws,"Importer les hébergements LWS et leurs dates. La date d’un contrat de domaine distinct doit être vérifiée.");
      Describe(ssh,"Lire les mesures des serveurs Linux par clé SSH ou activer un contrôle toutes les 60 secondes.");
      Describe(cloud,"Afficher les fichiers du dossier WebDAV, leurs tailles et leurs dates de modification.");
      Describe(alarm,"Créer un fichier de calendrier avec des rappels 30, 7 et 1 jour avant les échéances renseignées.");
      Describe(updates,"Voir la version installée et rechercher les versions publiées sur GitHub.");
      Describe(help,"Lire le guide de démarrage et la description de chaque fonction (F1).");
      KeyPreview=true;
      KeyDown+=delegate(object sender,KeyEventArgs e){if(e.KeyCode==Keys.F1){e.SuppressKeyPress=true;ShowHelp();}};
      RefreshRows();
      clock=new System.Windows.Forms.Timer{Interval=60000};
      clock.Tick+=async delegate{
        if(onlineUpdates)manager.Schedule();
        if(!Enabled)return;
        RefreshRows();
        if(watching)await Scan();
        if(hasLws&&(DateTime.UtcNow-lastLws).TotalHours>=6)await SyncLws(null);
      };clock.Start();
      footer.TextChanged+=delegate{Reflow();Tips.SetToolTip(footer,footer.Text);};
      if(onlineUpdates)Shown+=delegate{manager.Schedule();};
      FormClosed+=delegate{clock.Dispose();if(tray!=null)tray.Dispose();sessions.Dispose();manager.Finish();};
    }
    NotifyIcon tray;
    string notified;
    void RestoreWindow(){
      if(WindowState==FormWindowState.Minimized)WindowState=FormWindowState.Normal;
      Activate();
    }
    void ShowHelp(){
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
      if(grid==null||updates==null||IsDisposed)return;
      int w=(int)(ClientSize.Width/Factor),h=(int)(ClientSize.Height/Factor);
      int right=w-28;
      Place(add,right-126,29,126,38);
      Place(export,right-246,29,110,38);
      Place(import,right-366,29,110,38);
      Place(separator,28,94,w-56,1);
      Place(filter,right-184,113,184,30);
      int sw=Math.Min(245,w-665);
      Place(search,right-196-sw,113,sw,30);
      Place(next,28,106,right-239-sw,39);
      int top=154,end=h-122;
      Place(grid,28,top,w-56,end-top);
      Place(info,28,h-111,w-255,36);
      Place(alarm,right-183,h-111,183,36);
      Place(lws,28,h-61,157,37);
      Place(ssh,195,h-61,142,37);
      Place(cloud,347,h-61,130,37);
      Place(help,right-238,h-61,78,37);
      Place(updates,right-150,h-61,150,37);
      Place(footer,28,h-109,w-263,32);
      footer.Visible=footer.Text!="Registre local   ·   Accès distants en lecture seule";
      info.Visible=!footer.Visible;
    }
    void PaintEmpty(object sender,PaintEventArgs e){
      if(grid.RowCount!=0)return;
      int x=grid.ClientSize.Width/2,top=grid.ColumnHeadersHeight,mid=(grid.ClientSize.Height+top)/2;
      bool first=inventory.Rows.Count==0;
      int offset=first&&grid.ClientSize.Height-top>Px(164)?Px(15):0;
      if(offset>0){
        using(var pen=new Pen(Color.FromArgb(161,165,169),Math.Max(1,Px(1.3f)))){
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
        TextRenderer.DrawText(e.Graphics,first?"Cliquez sur « Ajouter » pour saisir une échéance.\nVous pouvez aussi importer un registre ou connecter un service.":"Essayez un autre nom ou sélectionnez « Tous les services ».",body,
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
        if((r.name+" "+r.provider+" "+r.plan+" "+r.host).IndexOf(search.Text.Trim(),StringComparison.CurrentCultureIgnoreCase)<0)continue;
        string wait=!r.Due.HasValue?"—":day<0?"Dépassée":day==0?"Aujourd’hui":day==1?"Demain":day+" jours";
        string stat;
        if(!measures.TryGetValue(r.id,out stat))stat=r.type!="vps"?"—":r.host==""?"À configurer":"Non testé";
        var row=grid.Rows[grid.Rows.Add(r.name+(r.provider==""?"":"  ·  "+r.provider),kindNames[Array.IndexOf(kinds,r.type)],r.Due.HasValue?r.Due.Value.ToString("dd MMM yyyy",fr):"À préciser",wait,renewNames[Array.IndexOf(renews,r.mode)],stat)];
        row.Tag=r;row.Cells[0].ToolTipText=String.Join("  ·  ",new[]{r.name,r.provider,r.plan}.Where(t=>!String.IsNullOrEmpty(t)));
        row.Cells[5].ToolTipText=stat;
        if(day<=30)row.Cells[3].Style.ForeColor=day<0?Color.LightSalmon:UI.Alert;
      }
      grid.ClearSelection();
      grid.Invalidate();
      info.Text=total==0?"Registre local   ·   Accès distants en lecture seule":"Cliquez sur une ligne pour consulter ou modifier une fiche.";
    }
    void ResetRows(){search.Clear();filter.SelectedIndex=0;RefreshRows();}
    void Edit(Record r){
      var a=r??new Record();
      using(var d=UI.Popup(r==null?"Ajouter un abonnement":"Détails de l’abonnement",528)){
        UI.Label(d,"Type de service",24,63,210,22,10,false);var type=UI.Combo(d,kindNames,Array.IndexOf(kinds,a.type),24,89,217);
        UI.Label(d,"Renouvellement",260,63,220,22,10,false);var mode=UI.Combo(d,renewNames,Array.IndexOf(renews,a.mode),260,89,225);
        UI.Label(d,"Nom du service",24,126,215,22,10,false);var name=UI.Input(d,a.name,24,152,217);
        UI.Label(d,"Fournisseur",260,126,220,22,10,false);
        var provider=UI.Input(d,a.provider==""&&a.source=="lws"?"LWS":a.provider,260,152,225);
        provider.MaxLength=80;d.Describe(provider,"Nom libre de l’hébergeur ou du prestataire. Vous pouvez laisser ce champ vide.");
        UI.Label(d,"Offre ou description",24,192,210,23,10,false);var plan=UI.Input(d,a.plan,24,218,217);
        UI.Label(d,"Expiration (facultative)",260,192,222,23,10,false);
        var date=new DateTimePicker {Font=UI.Font(11),Left=260,Top=218,Width=225,ShowCheckBox=true,Format=DateTimePickerFormat.Custom,CustomFormat="dd/MM/yyyy",Value=a.Due??DateTime.Today,Checked=a.Due.HasValue};d.Controls.Add(date);
        var title=UI.Label(d,"Accès SSH facultatif",24,264,461,29,11,true);
        var caption=UI.Label(d,"Adresse du serveur",24,304,210,21,10,false);
        var host=UI.Input(d,a.host,24,329,212);
        var userCaption=UI.Label(d,"Utilisateur",249,304,145,21,10,false);
        var user=UI.Input(d,a.user,249,329,145);
        var portCaption=UI.Label(d,"Port",406,304,78,21,10,false);
        var port=UI.Input(d,a.port.ToString(),406,329,79);
        d.Describe(name,"Nom unique pour ce type de service. Pour un domaine, utilisez le nom complet.");
        d.Describe(type,"Sélectionnez le contrat à suivre. Seuls les serveurs Linux proposent un accès SSH.");
        d.Describe(mode,"Indication de suivi. Pour changer le renouvellement effectif, ouvrez votre espace client.");
        d.Describe(plan,"Nom de l’offre ou remarque. Ne saisissez aucun mot de passe.");
        d.Describe(date,"Cochez pour enregistrer l’expiration de l’abonnement. Une date inconnue peut rester décochée.");
        d.Describe(host,"Nom DNS ou adresse IP du serveur Linux que vous administrez.");
        d.Describe(user,"Utilisateur Linux autorisé à lire les indicateurs de ce serveur par clé SSH.");
        d.Describe(port,"Port SSH du serveur, généralement 22.");
        Action adjust=delegate{foreach(Control c in new Control[]{title,caption,host,userCaption,user,portCaption,port})c.Visible=type.SelectedIndex==0;};
        adjust();type.SelectedIndexChanged+=delegate{adjust();};
        UI.Label(d,a.source=="lws"?"Source LWS · date de l’hébergement associé. Une date modifiée devient manuelle.":"Saisissez la date de votre contrat. Décochez la date si elle est inconnue.",24,383,460,55,9.7f,false);
        if(r!=null)UI.Button(d,"Retirer",24,469,94,delegate{
          if(MessageBox.Show(d,"Retirer uniquement cette fiche du registre local ? Le contrat distant ne sera pas modifié.","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question)==DialogResult.Yes){
            inventory.Save(inventory.Rows.Where(x=>x!=r).ToList());measures.Remove(r.id);d.Close();RefreshRows();}
        });
        d.AcceptButton=UI.Button(d,"Enregistrer",357,469,128,delegate{
          int n;if(!Int32.TryParse(port.Text,out n))n=0;
          var v=new Record {type=kinds[type.SelectedIndex],name=name.Text,provider=provider.Text,files=a.files,plan=plan.Text,mode=renews[mode.SelectedIndex],
            date=date.Checked?date.Value.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture):"",user=user.Text,host=host.Text,port=n};
          if(a.source=="lws"&&v.type==a.type&&v.name==a.name&&v.date==a.date)v.source="lws";
          inventory.Write(v,r);
          if(v.host!=a.host||v.port!=a.port||v.user!=a.user){history.Remove(v.id);watching=false;measures.Remove(v.id);}
          d.Close();ResetRows();
        },true);
        d.Shown+=delegate{name.Focus();};d.ShowDialog(this);
      }
    }

void Import(){
      using(var d=new OpenFileDialog{Title="Importer un registre S-view",Filter="Registre S-view (*.json)|*.json",RestoreDirectory=true}){
        if(d.ShowDialog(this)!=DialogResult.OK)return;
        watching=false;int count=inventory.Import(d.FileName);ResetRows();
        footer.Text=count+" fiche(s) ajoutée(s). Les doublons sont ignorés. Supervision SSH suspendue.";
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
    void LoginTo(bool dav){
      if(dav&&hasCloud){Browse();return;}
      if(!dav&&hasLws){
         using(var d=UI.Popup("Hébergements LWS",220)){
           UI.Label(d,"Dernière lecture le "+lastLws.ToLocalTime().ToString("g",fr)+".",24,64,450,39,10,false);
           UI.Button(d,"Déconnecter",24,161,132,delegate{sessions.Disconnect("lws");hasLws=false;lws.Text="Connexion LWS";d.Close();footer.Text="Compte LWS déconnecté.";});
           UI.Button(d,"Actualiser",357,161,128,async delegate{d.Close();await SyncLws(null);},true);
           d.ShowDialog(this);
         }
         return;
      }
      using(var d=UI.Popup(dav?"Connexion WebDAV":"Connecter LWS",426)){
         UI.Label(d,dav?"Vérifiez l’adresse du dossier avant de saisir votre mot de passe d’application.":"Utilisez votre numéro client sans LWS- et votre clé API de production depuis une adresse IP autorisée.",24,55,460,60,10,false);
         var addr=UI.Input(d,"",24,142,461);addr.Visible=dav;d.Describe(addr,"Adresse WebDAV HTTPS complète du dossier à consulter.");
         UI.Label(d,"URL HTTPS WebDAV du dossier",24,115,459,22,10,false).Visible=dav;
         UI.Label(d,dav?"Identifiant WebDAV":"Numéro client LWS",24,180,460,23,10,false);var user=UI.Input(d,"",24,208,461);
         UI.Label(d,dav?"Mot de passe d’application":"Clé API LWS",24,247,460,23,10,false);var key=UI.Input(d,"",24,274,461);key.UseSystemPasswordChar=true;
         d.Describe(user,dav?"Identifiant du compte WebDAV, par exemple Nextcloud.":"Numéro de compte LWS sans le préfixe LWS-.");
         d.Describe(key,dav?"Mot de passe d’application du service WebDAV.":"Clé API du compte LWS. Elle reste en mémoire pendant la session.");
         UI.Label(d,"Le secret reste en mémoire pour cette session.",24,312,460,31,9.4f,false);
         d.AcceptButton=UI.Button(d,"Connexion",357,367,128,async delegate{
           var a=new Login{user=user.Text.Trim(),url=addr.Text.Trim(),key=key.Text};key.Clear();d.Close();
           if(!dav){await SyncLws(a);return;}
           cloud.Enabled=false;footer.Text="Lecture WebDAV…";
           try{
             var result=await ReadFolder(a,new string[0]);hasCloud=true;
             footer.Text="WebDAV connecté. Lecture des métadonnées uniquement.";
             if(!IsDisposed)Browse(result);
           }catch(Exception e){if(!IsDisposed)UI.Error(this,e);footer.Text="Lecture WebDAV impossible.";}
           finally{if(!IsDisposed)cloud.Enabled=true;}
         },true);
         d.ShowDialog(this);
      }
    }
    static T ConvertData<T>(object value){var json=Json.Create();return json.Deserialize<T>(json.Serialize(value));}
    async Task SyncLws(Login input){
      if(syncing)return;
      syncing=true;lws.Enabled=false;footer.Text="Lecture des hébergements LWS…";
      try{
        var rows=ConvertData<Hosting[]>(await sessions.Hosting(input));if(IsDisposed)return;
        var list=inventory.Rows.ToList();
        int changed=0;
        foreach(var row in rows){
           var old=list.FirstOrDefault(r=>r.type=="domain"&&String.Equals(r.name,row.domain,StringComparison.OrdinalIgnoreCase));
           if(old!=null&&old.source!="lws")continue;
           var v=new Record{type="domain",date=row.date_expiration??"",plan=row.package??"",source="lws",provider="LWS",name=row.domain};
           if(old!=null){v.id=old.id;v.mode=old.mode;if(old.provider!="")v.provider=old.provider;list.Remove(old);}v.Validate();list.Add(v);changed++;
        }
        inventory.Save(list);lastLws=DateTime.UtcNow;hasLws=true;lws.Text="Compte LWS";
        ResetRows();footer.Text=changed+" hébergement(s) actualisé(s). Les fiches manuelles sont conservées.";
      }catch(Exception e){
        if(input!=null){sessions.Disconnect("lws");hasLws=false;}
        lastLws=DateTime.UtcNow;
        if(!IsDisposed){footer.Text="Lecture LWS impossible. Vérifiez vos accès.";if(input!=null)UI.Error(this,e);}
      }finally{syncing=false;if(!IsDisposed)lws.Enabled=true;}
    }
    async Task<Folder> ReadFolder(Login a,string[] path){return ConvertData<Folder>(await sessions.Dav(a,path));}
    static string SizeOf(long? n){
      if(!n.HasValue)return "—";
      double s=n.Value;int u=0;while(s>=1000&&u<4){u++;s/=1000;}
      return s.ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"))+" "+new[]{"o","Ko","Mo","Go","To"}[u];
    }
    void Browse(Folder initial=null){
      using(var d=new ScaledForm()){
        UI.Window(d,"S-view — WebDAV",816,540);d.FormBorderStyle=FormBorderStyle.FixedDialog;d.MaximizeBox=false;
        UI.Label(d,"Sauvegardes WebDAV",24,16,390,42,16,true);
        var space=UI.Label(d,"",411,20,380,38,10,false);space.TextAlign=ContentAlignment.MiddleRight;
        var status=UI.Label(d,"",24,64,755,33,10,false);
        var table=UI.Table(d,24,106,766,351,new[]{"Dossier ou fichier","Taille","Modification"},new[]{58,16,26});
        var path=new List<string>();bool loading=false;
        Action<Folder> paint=delegate(Folder f){
          space.Text=SizeOf(f.used)+" utilisés    ·    "+SizeOf(f.free)+" libres";
          status.Text="/"+String.Join("/",path)+"    ·    "+f.entries.Count+" élément(s)    ·    "+DateTime.Now.ToString("HH:mm");
          table.Rows.Clear();
          foreach(var entry in f.entries){
            int idx=table.Rows.Add((entry.folder?"›   ":"")+entry.name,entry.folder?"Dossier":SizeOf(entry.size),entry.modified.HasValue?DateTimeOffset.FromUnixTimeMilliseconds(entry.modified.Value).LocalDateTime.ToString("g",fr):"—");
            table.Rows[idx].Tag=entry;
          }
          table.ClearSelection();
        };
        Func<List<string>,Task> load=async delegate(List<string> target){
          if(loading)return;loading=true;status.Text="Lecture du dossier…";
          try{var result=await ReadFolder(null,target.ToArray());if(!d.IsDisposed){path=target;paint(result);}}
          catch(Exception e){if(!d.IsDisposed){status.Text="Échec de lecture. Dernier relevé conservé.";UI.Error(d,e);}}
          finally{loading=false;}
        };
        table.CellDoubleClick+=async delegate(object sender,DataGridViewCellEventArgs e){
          if(e.RowIndex<0)return;var item=(Sessions.Entry)table.Rows[e.RowIndex].Tag;
          if(item.folder)await load(path.Concat(new[]{item.name}).ToList());
        };
        UI.Button(d,"Dossier parent",24,481,141,async delegate{if(path.Count>0)await load(path.Take(path.Count-1).ToList());});
        UI.Button(d,"Actualiser",176,481,110,async delegate{await load(path);});
        UI.Button(d,"Déconnecter",534,481,130,delegate{sessions.Disconnect("cloud");hasCloud=false;footer.Text="WebDAV déconnecté.";d.Close();});
        d.CancelButton=UI.Button(d,"Fermer",676,481,114,d.Close,true);
        using(var timer=new System.Windows.Forms.Timer{Interval=300000}){
            timer.Tick+=async delegate{await load(path);};timer.Start();
            if(initial!=null)paint(initial);else d.Shown+=async delegate{await load(path);};
            d.ShowDialog(this);
        }
      }
    }
    void SshPanel(){
      var list=inventory.Rows.Where(r=>r.type=="vps"&&r.host!="").ToList();
      if(list.Count==0)throw new Friendly("Ajoutez d’abord une fiche serveur avec une adresse SSH et un utilisateur.");
      using(var d=UI.Popup("Contrôle des serveurs SSH",370)){
        UI.Label(d,"OpenSSH utilise vos clés existantes et exige une empreinte déjà vérifiée. Contrôle Linux en lecture seule.",24,57,462,58,10,false);
        var listbox=new ListBox{HorizontalScrollbar=true,Left=24,Top=120,Width=461,Height=132,BackColor=UI.Panel,ForeColor=UI.Ink,BorderStyle=BorderStyle.FixedSingle};
        foreach(var v in list)listbox.Items.Add(v.name+"   ·   "+v.user+"@"+v.host+":"+v.port);
        listbox.SelectedIndex=0;d.Controls.Add(listbox);
        UI.Button(d,watching?"Suspendre":"Tous les 60 s",24,311,122,async delegate{watching=!watching;d.Close();if(watching)await Scan();else footer.Text="Contrôles périodiques suspendus.";});
        UI.Button(d,"Tout vérifier",24,259,133,async delegate{d.Close();await Scan();});
        UI.Button(d,"Vue en direct",357,311,128,delegate{d.Tag=list[listbox.SelectedIndex];d.Close();},true);
        listbox.DoubleClick+=delegate{if(listbox.SelectedIndex>=0){d.Tag=list[listbox.SelectedIndex];d.Close();}};
        d.ShowDialog(this);
        var selected=d.Tag as Record;
        if(selected!=null){
          var series=Series(selected);
          using(var live=new Dashboard(selected,series,()=>Scan(selected),()=>ChooseFiles(selected))){
            live.ShowDialog(this);
          }
        }
      }
    }
    readonly Dictionary<string,List<Reading>> history=new Dictionary<string,List<Reading>>();
    List<Reading> Series(Record r){
      List<Reading> data;
      if(!history.TryGetValue(r.id,out data))history[r.id]=data=new List<Reading>();
      return data;
    }
    void Remember(Record r,Metrics m){
      var data=Series(r);if(data.Count>0)Reading.Interval(data.Last().data,m);data.Add(new Reading{data=m});
      if(data.Count>90)data.RemoveAt(0);
    }
    void ChooseFiles(Record r){
      using(var d=UI.Popup("Fichiers à surveiller",408)){
        UI.Label(d,"Un chemin absolu par ligne, 16 maximum. Par exemple /srv/backup/base.sql. Seuls le type, la présence, la lisibilité et la taille non nulle sont contrôlés.",24,55,462,72,10,false);
        var field=new TextBox{Multiline=true,AcceptsReturn=true,ScrollBars=ScrollBars.Both,WordWrap=false,BackColor=UI.Panel,ForeColor=UI.Ink,Font=UI.Font(10),Bounds=new Rectangle(24,136,462,196),Text=r.files.Replace("\n","\r\n")};
        d.Controls.Add(field);
        UI.Button(d,"Enregistrer",357,349,128,delegate{
          var value=String.Join("\n",Ssh.Paths(field.Text));
          if(value!=r.files){
            var old=r.files;r.files=value;
            try{inventory.Save(inventory.Rows.ToList());}catch{r.files=old;throw;}
            Series(r).Clear();measures.Remove(r.id);
          }
          d.Close();
        },true);
        d.ShowDialog(Form.ActiveForm??this);
      }
    }
    async Task Scan(Record single=null){
      if(checking)return;checking=true;ssh.Enabled=false;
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
          }catch(Exception e){failed++;Remember(v,null);measures[v.id]=e is Friendly?e.Message:"Échec du contrôle";}
          RefreshRows();
        }
        footer.Text="SSH à "+DateTime.Now.ToString("HH:mm")+"    ·    "+ok+" accès confirmé(s)    ·    "+failed+" échec(s)"+(watching?"    ·    Toutes les 60 s":"");
      }finally{checking=false;if(!IsDisposed)ssh.Enabled=true;}
    }
  }
  static class Program {
    [STAThread] public static void Main(){
      bool first;
      using(var mutex=new System.Threading.Mutex(true,@"Local\SView.Wpf.Production.01",out first)){
        if(!first){MessageBox.Show("S-view est déjà ouvert.","S-view");return;}
        Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);
        try{
          string root=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"S-view","Registre");
          Application.Run(new MainWindow(root,true));
        }catch(Exception e){MessageBox.Show("S-view ne peut pas ouvrir le registre local. Vos données sont conservées.\n"+e.GetType().Name,"S-view");}
      }
      UpdateManager.InstallAfterExit();
    }
  }
}
