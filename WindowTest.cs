using System;
using System.IO;
using System.Linq;
using System.Drawing;
using System.Windows.Forms;
using SView;
public class WindowTest {
  static void Shot(ScaledForm w,string file){
    using(var img=new Bitmap(w.Width,w.Height)){
      w.DrawToBitmap(img,new Rectangle(0,0,w.Width,w.Height));
      img.Save(Path.Combine(Environment.CurrentDirectory,"native-"+file+".png"),System.Drawing.Imaging.ImageFormat.Png);
    }
  }
  const System.Reflection.BindingFlags Hidden=System.Reflection.BindingFlags.NonPublic|System.Reflection.BindingFlags.Instance|System.Reflection.BindingFlags.Static;
  // Simule une version déjà téléchargée et vérifiée. Aucun programme n’est lancé.
  static void Offer(MainWindow f,string version){
    var m=typeof(MainWindow).GetField("manager",Hidden).GetValue(f);var t=typeof(UpdateManager);
    t.GetField("path",Hidden).SetValue(m,"essai.exe");t.GetField("asset",Hidden).SetValue(m,new ReleaseFile());t.GetField("version",Hidden).SetValue(m,new Version(version));
    t.GetMethod("Notify",Hidden).Invoke(m,new object[]{"essai"});
  }
  static void Assert(bool ok,string message){if(!ok)throw new Exception(message);}
  static void Layout(ScaledForm w){Layout(w,w);}
  static void Layout(ScaledForm w,Control box){
    var all=box.Controls.Cast<Control>().Where(c=>c.Visible).ToArray();
    foreach(Control c in all){
      Assert(box.ClientRectangle.Contains(c.Bounds),w.Text+" débordement "+c.GetType().Name+" "+c.Text+" "+c.Name+" "+c.Bounds+" zone "+box.ClientRectangle);
      if(c is Panel&&!(c is FlowLayoutPanel))Layout(w,c);
      if(c is Button||c is CheckBox||c is ComboBox){
        var lines=c is ComboBox?((ComboBox)c).Items.Cast<string>().ToArray():new string[]{c.Text};
        foreach(var text in lines){
          var sz=TextRenderer.MeasureText(text,c.Font,Size.Empty,TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
          Assert(sz.Width+w.Px(c is ComboBox?25:c is CheckBox?26:10)<=c.Width&&sz.Height+2<=c.Height,"Libellé tronqué "+text+" "+c.Bounds+" "+sz);
        }
      }
      if(c is Label&&c.Text.Length>0){
        var sz=TextRenderer.MeasureText(c.Text,c.Font,new Size(c.Width,5000),TextFormatFlags.WordBreak|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix);
        Assert(sz.Height<=c.Height+2,"Libellé trop haut "+c.Text+" "+c.Bounds+" "+sz);
      }
      if(c is DataGridView){
        foreach(DataGridViewColumn col in ((DataGridView)c).Columns){
          var sz=TextRenderer.MeasureText(col.HeaderText,((DataGridView)c).ColumnHeadersDefaultCellStyle.Font,Size.Empty,TextFormatFlags.NoPadding);
          Assert(sz.Width+w.Px(13)<=col.Width,"En-tête tronqué "+col.HeaderText);
        }
      }
      foreach(Control other in all){
        if(c==other)continue;
        Assert(!c.Bounds.IntersectsWith(other.Bounds),"Chevauchement "+c.GetType().Name+" "+c.Text+" "+c.Bounds+" / "+other.GetType().Name+" "+other.Text+" "+other.Bounds+" dans "+box.Name);
      }
    }
  }
  static void Scales(ScaledForm d,string name){
    d.MaximumSize=new Size(3000,2000);
    foreach(int dpi in new[]{100,125,150,175,200}){
      d.Fit(dpi/100f,new Rectangle(0,0,2560,1600),true);d.Update();Layout(d);if(dpi==150)Console.WriteLine(name+" zoom demandé 150, obtenu "+d.Factor+" / "+d.ClientSize+" / "+d.Size);
      if(dpi==150)Shot(d,name);
    }
    d.Fit(1.5f,new Rectangle(0,0,1366,728),true);Layout(d);
    d.Fit(2f,new Rectangle(0,0,1100,720),true);Layout(d);
    d.Fit(1f,new Rectangle(0,0,1366,728),true);
  }
  static System.Collections.Generic.IEnumerable<Control> All(Control c){foreach(Control x in c.Controls){yield return x;foreach(var y in All(x))yield return y;}}
  static void Dialog(MainWindow f,string caption,string name){
    Exception error=null;
    bool done=false;
    using(var tick=new Timer{Interval=50}){
      tick.Tick+=delegate{
        var w=Application.OpenForms.OfType<ScaledForm>().FirstOrDefault(d=>d!=f);
        if(w==null)return;
        tick.Stop();w.Opacity=0;
        try{Scales(w,name);done=true;}catch(Exception e){error=e;}finally{w.Close();}
      };
      tick.Start();All(f).OfType<Button>().First(c=>c.Visible&&c.Text.Contains(caption)).PerformClick();
    }
    if(error!=null)throw error;
    Assert(done,"Dialogue absent "+caption);
  }
  [STAThread] public static int Main(){
    try{return Test();}
    catch(Exception e){Console.Error.WriteLine(e.ToString());return 1;}
  }
  static void Wait(Func<bool> done,string what){var s=System.Diagnostics.Stopwatch.StartNew();while(!done()){Application.DoEvents();System.Threading.Thread.Sleep(10);Assert(s.ElapsedMilliseconds<30000,"Attente : "+what);}}
  static void Click(Control c){typeof(Control).GetMethod("OnClick",Hidden).Invoke(c,new object[]{EventArgs.Empty});Application.DoEvents();}
  // Chaque page et chaque îlot de la barre du bas gardent la taille de la fenêtre.
  static void Steady(MainWindow f){
    foreach(var wanted in new[]{new Size(1260,780),new Size(1400,800)}){
      f.ClientSize=wanted;Application.DoEvents();var size=f.Size;var at=f.Location;float factor=f.Factor;
      foreach(var c in All(f).Where(c=>c is Island&&c.AccessibleName!="Verrouiller"||c is NavButton).ToArray()){
        for(int i=0;i<3;i++)Click(c);
        Assert(f.Size==size&&f.Location==at&&f.Factor==factor,"Fenêtre redimensionnée par "+c.Text+" : "+size+" / "+f.Size);
        Layout(f);
      }
    }
  }
  static void Locks(string folder){
    var key=Guard.Random(32);byte[] data=System.Text.Encoding.UTF8.GetBytes("accès d’essai"),box=Guard.Seal(key,data);
    Assert(Guard.Open(key,box).SequenceEqual(data)&&Guard.Open(Guard.Random(32),box)==null&&Guard.Open(null,box)==null,"Chiffrement");
    for(int i=0;i<box.Length;i+=7){var bad=(byte[])box.Clone();bad[i]^=1;Assert(Guard.Open(key,bad)==null,"Données modifiées acceptées");}
    try{Directory.CreateDirectory(folder);Guard.Write(folder,"court",key);throw new Exception("Mot de passe trop court accepté");}catch(Friendly){}
    Guard.Write(folder,"essai-Été-1",key);
    Assert(Guard.Unlock(folder,"essai-Été-2")==null&&Guard.Unlock(folder,"essai-Été-1").SequenceEqual(key),"Mot de passe");
    Assert(!File.ReadAllText(Path.Combine(folder,"verrou.json")).Contains("essai"),"Mot de passe écrit sur le disque");
    using(var f=new MainWindow(folder)){
      f.ShowInTaskbar=false;f.Opacity=0;f.Show();Application.DoEvents();
      Func<int> open=()=>f.Controls.Cast<Control>().Count(c=>c.Visible&&!(c is Veil));
      Assert(open()==0,"Interface visible avant le mot de passe");Scales(f,"verrou");Assert(open()==0,"Interface visible après redimensionnement");
      var veil=f.Controls.OfType<Veil>().First();var field=All(veil).OfType<TextBox>().First();var go=All(veil).OfType<Button>().First(b=>b.Text=="Déverrouiller");
      field.Text="faux-mot";go.PerformClick();Wait(()=>veil.Asking,"refus");Assert(open()==0,"Mauvais mot de passe accepté");
      field.Text="essai-Été-1";go.PerformClick();Wait(()=>!veil.Visible,"ouverture");Assert(open()>3&&f.PageName=="Accueil","Ouverture");Layout(f);
      f.Go("Paramètres");Dialog(f,"Mot de passe","verrouillage");
      f.LockNow();Assert(open()==0&&veil.Visible&&field.Text=="","Verrouillage");
      f.Close();
    }
    Vault.Key=null;
  }
  static void Lws(){
    var list=new System.Collections.Generic.List<Record>{
      new Record{name="VPS FOAD",host="192.0.2.1",user="suivi",shell="root"},new Record{name="Nextcloud",type="cloud",web="https://cloud.example/"},
      new Record{name="manuel.example",type="domain",date="2030-01-01"}};
    var vps=Sessions.ParseServers("{\"data\":[{\"vmid\":\"1\",\"name\":\"vps1\",\"commercial_name\":\"VPS KVM L\",\"ipv4\":\"192.0.2.1\",\"expires_at\":\"2027-06-14T00:30:00+02:00\",\"expired\":false},{\"vmid\":\"2\",\"name\":\"vps2\",\"ipv4\":\"192.0.2.9\",\"expires_at\":null}],\"meta\":{}}");
    Assert(MainWindow.Merge(list,vps)==2&&list[0].date=="2027-06-14"&&list[0].plan=="VPS KVM L"&&list[0].shell=="root"&&list[0].name=="VPS FOAD"&&list[3].name=="vps2","VPS LWS");
    Assert(MainWindow.Merge(list,vps)==2&&list.Count==4,"Doublon VPS");
    var rows=Json.Create().Deserialize<Hosting[]>(Json.Create().Serialize(Sessions.ParseHosts("{\"code\":200,\"data\":[{\"domain\":\"cloud.example\",\"date_expiration\":\"2027-09-01\",\"package\":\"Cloud\",\"autorenew\":{\"payment\":\"aucun\"}},{\"domain\":\"manuel.example\",\"date_expiration\":\"2027-02-02\"},{\"domain\":\"neuf.example\",\"date_expiration\":\"2027-03-03\",\"autorenew\":{\"payment\":\"cb\"}}]}")));
    Assert(MainWindow.Merge(list,rows)==2&&list[1].date=="2027-09-01"&&list[1].mode=="manual"&&list[2].date=="2030-01-01"&&list[4].mode=="auto","Domaines LWS");
    foreach(string bad in new[]{"","[]","{}","{\"data\":{}}"})try{Sessions.ParseServers(bad);throw new Exception("Réponse VPS invalide acceptée");}catch(Friendly){}
    for(int i=0;i<40;i++)list.Add(new Record{name="Service (n° "+i+") avec un nom vraiment très long pour la colonne",type="other",plan="Offre \\ spéciale"});
    File.WriteAllBytes("rapport.pdf",Pdf.Report(list,new DateTime(2026,12,26),r=>"Serveur",r=>"À vérifier"));
  }
  static void Screens(){
    var t=new Vt(20,5);
    t.Feed("\x1b[5 q");Assert(t.Shape==2&&t.Blink,"Curseur barre");t.Feed("\x1b[2 q");Assert(t.Shape==0&&!t.Blink,"Curseur fixe");
    t.Feed("\x1b[?1002;1006h");Assert(t.Mouse==2&&t.MouseSgr,"Souris");t.Feed("\x1b[?1002l");Assert(t.Mouse==0,"Souris relâchée");
    t.Feed("\x1b[3;9mA\x1b[23;29mB");Assert(t.At(t.Back.Count)[0].style==48&&t.At(t.Back.Count)[1].style==0,"Italique et barré");
    Assert(Ssh.Shell(new Record{host="192.0.2.1",user="suivi",shell="root",key=@"C:\cle"}).StartsWith("-t -i \"C:\\cle\" -o IdentitiesOnly=yes"),"Commande SSH");
  }
  static int Test(){
    Screens();Lws();
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
    // Comme dans l’application : la suite d’une action asynchrone revient sur le fil de l’interface.
    WindowsFormsSynchronizationContext.AutoInstall=false;System.Threading.SynchronizationContext.SetSynchronizationContext(new WindowsFormsSynchronizationContext());
    var sample=Ssh.ReadMetrics("LWSMETRICS 83241 43 61 0.46\nSVNET 21 4230 579 0\nSVFILE ok\nSVFILE empty\n",2);
    Assert(sample.rx==4230&&sample.tx==579&&sample.cpu==21&&Reading.Status(sample).Contains("fichiers"),"Relevé");
    try{Ssh.Paths("/tmp/name'unsafe");throw new Exception("Chemin invalide");}catch(Friendly){}
    try{Ssh.ReadMetrics("LWSMETRICS 123 40 10 0.2\nSVNET 108 1 2 0\n",0);throw new Exception("CPU invalide");}catch(Friendly){}
    var after=Ssh.ReadMetrics("LWSMETRICS 225 37 41 0.4\nSVNET 24 4 5 0\nSVCOUNT 225.00 888 333 50100 41500 6\n",0);
    Reading.Interval(new Metrics{stamp=215,received=100,sent=1500,lost=5},after);
    Assert(after.rx==5000&&after.tx==4000&&after.errors==1,"Intervalle de trafic");
    Reading.Interval(new Metrics{stamp=214,received=80000,sent=100000},after);
    Assert(after.rx==5000,"Compteur réinitialisé");
    var points=new System.Collections.Generic.List<Reading>();
    for(int i=0;i<=18;i++){
      points.Add(new Reading{time=DateTime.UtcNow.AddSeconds((i-18)*10),data=new Metrics{load=0.56,ram=48+i/3,disk=64,cpu=16+i%7*6,rx=20000+i%5*20000,tx=100000+i%3*30000,uptime=832400,files=new[]{"ok","empty"}}});
    }
    Vault.Memory=new System.Collections.Generic.Dictionary<string,Login>();
    foreach(bool light in new[]{true,false}){
      UI.Apply(light);
      foreach(bool strong in new[]{true,false})foreach(int state in new[]{0,1,2,3}){
        Color back,ink;RoundButton.Colors(strong,state!=3,state==1,state==2,out back,out ink);
        double k=Draw.Contrast(back,ink);Assert(k>=4.5,"Contraste bouton "+light+" "+strong+" "+state+" "+k);
      }
      foreach(var back in new[]{UI.Bg,UI.Panel,UI.Btn,UI.Hover,UI.Select})foreach(var ink in new[]{UI.Ink,UI.Soft,UI.Alert,UI.Good})
        Assert(Draw.Contrast(back,ink)>=4.5,"Contraste "+light+" "+back+" / "+ink+" "+Draw.Contrast(back,ink));
      Assert(Draw.Contrast(UI.Alert,UI.OnAlert)>=4.5&&Draw.Contrast(UI.Term,UI.Ink)>=7,"Contraste alerte");
    }
    var where=Path.Combine(Environment.CurrentDirectory,"essai-"+Guid.NewGuid().ToString("N").Substring(0,7));
    var db=new Inventory(where);
    var r=new Record{name="Serveur de test",user="suivi",host="192.0.2.1",date="2027-01-03",plan="VPS KVM",provider="Hébergeur",files="/srv/test"};
    db.Write(r,null);
    db.Write(new Record{name="domaine.example",type="domain",mode="auto",date="2027-03-01"},null);
    db.Write(new Record{name="Nextcloud",type="cloud",date="2027-05-02",plan="https://cloud.example"},null);
    db=new Inventory(where);
    if(db.Rows.Count!=3||db.Rows[0].name!=r.name||db.Rows[0].provider!="Hébergeur"||db.Rows[0].files!="/srv/test"||db.Rows[2].web!="https://cloud.example/"||db.Rows[2].plan!="")throw new Exception("Record error");
    var transfer=new Inventory(Path.Combine(where,"other"));
    if(transfer.Import(Path.Combine(where,"registre.json"))!=3||transfer.Import(Path.Combine(where,"registre.json"))!=0)throw new Exception("Import");
    var mine=Path.Combine(where,"import.json");Func<Record,string> give=x=>{File.WriteAllText(mine,"{\"version\":1,\"demo\":false,\"records\":["+Json.Create().Serialize(x)+"]}");return mine;};
    var first=transfer.Rows[0];give(new Record{id=first.id,name="Serveur renommé",type="vps",date="19/02/2027",user="suivi",host="192.0.2.1"});
    Assert(transfer.Differences(mine)==1&&transfer.Import(mine)==0&&transfer.Rows[0].name==first.name,"Import sans mise à jour");
    Assert(transfer.Import(mine,true)==0&&transfer.Rows.Count==3&&transfer.Rows[0].name=="Serveur renommé"&&transfer.Rows[0].date=="2027-02-19"&&transfer.Rows[0].files=="/srv/test"&&transfer.Differences(mine)==0,"Import avec mise à jour");
    give(new Record{name="Stockage",type="cloud",plan="Offre L · https://stockage.example · manuel",date="1/1/2027"});
    Assert(transfer.Import(mine)==1&&transfer.Rows[3].web=="https://stockage.example/"&&transfer.Rows[3].date=="2027-01-01","Import préparé à la main");
    string cal=MainWindow.Calendar(db.Rows);
    if(!cal.Contains("BEGIN:VALARM")||!cal.Contains("20270103"))throw new Exception("Calendrier");
    using(var f=new MainWindow(where)){
      f.ShowInTaskbar=false;f.Opacity=0;f.Show();
      Application.DoEvents();if(f.Count!=3||f.Text!="S-view"||f.PageName!="Accueil")throw new Exception("UI");
      foreach(var name in new[]{"Accueil","Serveurs","Terminal","Cloud","Sites","Abonnements","Paramètres"}){
        f.Go(name);Application.DoEvents();Scales(f,"page-"+name);
        foreach(var size in new[]{new Size(940,560),new Size(1250,630),new Size(1000,720),new Size(1440,850),new Size(941,561),new Size(1260,780)}){
          f.ClientSize=size;Application.DoEvents();Layout(f);
          Assert(All(f).OfType<Island>().Count(i=>i.Visible)==5,"Indicateurs masqués "+name);
          if(name=="Serveurs")Assert(All(f).OfType<DataGridView>().Count(i=>i.Visible)==4,"Tableau serveur masqué");
        }
        f.WindowState=FormWindowState.Minimized;Application.DoEvents();
        f.WindowState=FormWindowState.Maximized;Application.DoEvents();Layout(f);
        f.WindowState=FormWindowState.Normal;Application.DoEvents();Layout(f);
      }
      Steady(f);
      bool light=UI.IsLight;
      f.SetTheme(light?"dark":"light");Assert(UI.IsLight!=light&&f.BackColor==UI.Bg,"Thème");
      foreach(var c in All(f).Where(c=>c is Label))Assert(c.ForeColor==UI.Ink||c.ForeColor==UI.Soft||c.ForeColor==UI.OnAccent||c.ForeColor==UI.Alert||c.ForeColor==UI.Good,"Couleur oubliée "+c.Text);
      f.Go("Accueil");f.SetTheme(light?"light":"dark");Assert(UI.IsLight==light&&f.BackColor==UI.Bg,"Retour du thème");
      f.Go("Abonnements");Dialog(f,"Ajouter","fiche");
      f.Go("Paramètres");Dialog(f,"Mises à jour","versions");Dialog(f,"Aide","aide");Dialog(f,"Modifier","lws");
      f.Go("Cloud");Dialog(f,"Connecter","cloud");f.Go("Terminal");Dialog(f,"Compte","compte");
      f.Go("Serveurs");Dialog(f,"Contrôles","controles");
      f.Go("Abonnements");
      var b=All(f).OfType<TextBox>().First();b.Text="Nextcloud";Application.DoEvents();if(f.Count!=1)throw new Exception("Recherche");
      b.Text="";if(f.Count!=3)throw new Exception("Recherche");
      f.Close();
    }
    using(var f=new MainWindow(where)){
      f.ShowInTaskbar=false;f.Opacity=0;f.Show();Offer(f,"9.8.7");
      var go=All(f).OfType<RoundButton>().First(b=>b.Text=="Installer la version 9.8.7");
      Assert(go.Visible&&TextRenderer.MeasureText(go.Text,go.Font).Width<go.Width,"Bouton de mise à jour");
      go.PerformClick();Application.DoEvents();
      Assert(f.IsDisposed&&typeof(UpdateManager).GetField("pending",Hidden).GetValue(null)!=null,"Mise à jour en un clic");
    }
    using(var quiet=new MainWindow(where,false,true)){
      quiet.Show();Application.DoEvents();
      Assert(!quiet.Visible&&!quiet.ShowInTaskbar&&!quiet.IsDisposed,"Démarrage discret");
      typeof(MainWindow).GetMethod("RestoreWindow",Hidden).Invoke(quiet,null);
      Assert(quiet.Visible&&quiet.ShowInTaskbar&&quiet.Opacity==1,"Retour depuis le démarrage discret");
      Layout(quiet);quiet.Close();
    }
    Locks(Path.Combine(where,"lock"));
    using(var blank=new MainWindow(Path.Combine(where,"empty"))){
      blank.ShowInTaskbar=false;blank.Opacity=0;blank.Show();Scales(blank,"vide");Shot(blank,"accueil");
      var a=new Record{name="A",host="a.example"};var b=new Record{name="B",host="b.example"};
      blank.Records.Add(a);blank.Records.Add(b);
      var states=(System.Collections.Generic.Dictionary<string,string>)typeof(MainWindow).GetField("measures",Hidden).GetValue(blank);
      states[a.id]="OK";blank.Go("Accueil");
      Assert(All(blank).OfType<Tile>().Any(t=>t.AccessibleDescription!=null&&t.AccessibleDescription.Contains("1 en attente")),"Contrôle partiel");
      states[b.id]="Échec";blank.Prefs.notify=false;
      typeof(MainWindow).GetMethod("Flag",Hidden).Invoke(blank,new object[]{b,false});
      blank.Series(b).Add(new Reading{data=sample});blank.Series(b).Add(new Reading());
      Assert(blank.PriorityServer()==b&&blank.Latest(b)==null,"Priorité et mesure indisponible");
      typeof(MainWindow).GetMethod("Flag",Hidden).Invoke(blank,new object[]{b,true});
      Assert(!blank.IsAlert(b),"Rétablissement");
      typeof(MainWindow).GetField("tray",Hidden).SetValue(blank,new NotifyIcon());
      typeof(MainWindow).GetField("explained",Hidden).SetValue(blank,true);
      blank.Close();Application.DoEvents();
      Assert(!blank.IsDisposed&&!blank.Visible&&((Timer)typeof(MainWindow).GetField("clock",Hidden).GetValue(blank)).Enabled,"Arrière-plan");
      typeof(MainWindow).GetMethod("RestoreWindow",Hidden).Invoke(blank,null);
      Assert(blank.Visible,"Restauration");
      typeof(MainWindow).GetMethod("ExitFromTray",Hidden).Invoke(blank,null);
      Assert(blank.IsDisposed,"Arrêt explicite");
    }
    Console.WriteLine("OK - 100/125/150/175/200 %, 7 pages, 9 dialogues, verrouillage, LWS, rapport, thèmes, vide, fenêtre native, lecture et enregistrement, import, doublons, recherche et rappels.");return 0;
  }
}
