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
  static int Test(){
    Application.EnableVisualStyles();
    Application.SetCompatibleTextRenderingDefault(false);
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
    string cal=MainWindow.Calendar(db.Rows);
    if(!cal.Contains("BEGIN:VALARM")||!cal.Contains("20270103"))throw new Exception("Calendrier");
    using(var f=new MainWindow(where)){
      f.ShowInTaskbar=false;f.Opacity=0;f.Show();
      Application.DoEvents();if(f.Count!=3||f.Text!="S-view"||f.PageName!="Accueil")throw new Exception("UI");
      foreach(var name in new[]{"Accueil","Serveurs","Terminal","Cloud","Sites","Abonnements","Paramètres"}){
        f.Go(name);Application.DoEvents();Scales(f,"page-"+name);
        f.ClientSize=new Size(940,560);Layout(f);f.ClientSize=new Size(1260,780);
      }
      bool light=UI.IsLight;
      f.SetTheme(light?"dark":"light");Assert(UI.IsLight!=light&&f.BackColor==UI.Bg,"Thème");
      foreach(var c in All(f).Where(c=>c is Label))Assert(c.ForeColor==UI.Ink||c.ForeColor==UI.Soft||c.ForeColor==UI.OnAccent||c.ForeColor==UI.Alert||c.ForeColor==UI.Good,"Couleur oubliée "+c.Text);
      f.Go("Accueil");f.SetTheme(light?"light":"dark");Assert(UI.IsLight==light&&f.BackColor==UI.Bg,"Retour du thème");
      f.Go("Abonnements");Dialog(f,"Ajouter","fiche");
      f.Go("Paramètres");Dialog(f,"Mises à jour","versions");Dialog(f,"Aide","aide");Dialog(f,"Modifier","lws");
      f.Go("Cloud");Dialog(f,"Connecter","cloud");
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
    using(var blank=new MainWindow(Path.Combine(where,"empty"))){
      blank.ShowInTaskbar=false;blank.Opacity=0;blank.Show();Scales(blank,"vide");Shot(blank,"accueil");blank.Close();
    }
    Console.WriteLine("OK - 100/125/150/175/200 %, 7 pages, 7 dialogues, thèmes, vide, fenêtre native, lecture et enregistrement, import, doublons, recherche et rappels.");return 0;
  }
}
