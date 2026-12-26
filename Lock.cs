using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SView {
  // Mot de passe de S-view. Il n'est jamais enregistré : il ouvre une clé aléatoire, et cette clé
  // chiffre les accès placés dans le coffre de Windows.
  public static class Guard {
    public sealed class Data {public int version=1,rounds;public string salt,box;}
    public const int Rounds=300000,Shortest=6;
    static string File1(string folder){return Path.Combine(folder,"verrou.json");}
    public static bool Exists(string folder){return File.Exists(File1(folder));}
    public static byte[] Random(int n){var b=new byte[n];using(var r=RandomNumberGenerator.Create())r.GetBytes(b);return b;}
    static byte[] Derive(string password,byte[] salt,int rounds){
      using(var d=new Rfc2898DeriveBytes(Encoding.UTF8.GetBytes(password.Normalize()),salt,rounds,HashAlgorithmName.SHA256))return d.GetBytes(32);
    }
    static byte[] Part(byte[] key,string use){using(var h=new HMACSHA256(key))return h.ComputeHash(Encoding.ASCII.GetBytes(use));}
    static Aes Cipher(byte[] key){var a=Aes.Create();a.KeySize=256;a.Mode=CipherMode.CBC;a.Padding=PaddingMode.PKCS7;a.Key=Part(key,"s-view chiffrement");return a;}
    /// AES-256 puis HMAC-SHA256 : vecteur, données chiffrées, empreinte.
    public static byte[] Seal(byte[] key,byte[] plain){
      using(var a=Cipher(key)){
        a.GenerateIV();byte[] body;using(var e=a.CreateEncryptor())body=e.TransformFinalBlock(plain,0,plain.Length);
        var head=a.IV.Concat(body).ToArray();
        using(var h=new HMACSHA256(Part(key,"s-view integrite")))return head.Concat(h.ComputeHash(head)).ToArray();
      }
    }
    /// Null si la clé est mauvaise ou les données modifiées.
    public static byte[] Open(byte[] key,byte[] data){
      if(key==null||data==null||data.Length<64||(data.Length-48)%16!=0)return null;
      var head=data.Take(data.Length-32).ToArray();byte[] sum;
      using(var h=new HMACSHA256(Part(key,"s-view integrite")))sum=h.ComputeHash(head);
      int diff=0;for(int i=0;i<32;i++)diff|=sum[i]^data[head.Length+i];
      if(diff!=0)return null;
      using(var a=Cipher(key)){a.IV=head.Take(16).ToArray();using(var d=a.CreateDecryptor())return d.TransformFinalBlock(head,16,head.Length-16);}
    }
    public static void Write(string folder,string password,byte[] key){
      if((password??"").Length<Shortest)throw new Friendly("Choisissez un mot de passe d’au moins "+Shortest+" caractères.");
      var salt=Random(16);
      var d=new Data{rounds=Rounds,salt=Convert.ToBase64String(salt),box=Convert.ToBase64String(Seal(Derive(password,salt,Rounds),key))};
      string file=File1(folder),tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
      System.IO.File.WriteAllText(tmp,Json.Create().Serialize(d),new UTF8Encoding(false));
      if(System.IO.File.Exists(file))System.IO.File.Replace(tmp,file,null);else System.IO.File.Move(tmp,file);
    }
    /// Renvoie la clé des accès, ou null si le mot de passe est incorrect.
    public static byte[] Unlock(string folder,string password){
      try{
        var d=Json.Create().Deserialize<Data>(System.IO.File.ReadAllText(File1(folder)));
        if(d==null||d.version!=1||d.rounds<1000||d.rounds>5000000||d.salt==null||d.box==null)return null;
        return Open(Derive(password??"",Convert.FromBase64String(d.salt),d.rounds),Convert.FromBase64String(d.box));
      }catch(ArgumentException){return null;}catch(InvalidOperationException){return null;}catch(FormatException){return null;}
    }
    public static void Remove(string folder){System.IO.File.Delete(File1(folder));}
    [StructLayout(LayoutKind.Sequential)] struct LastInput{public uint size,time;}
    [DllImport("user32.dll")] static extern bool GetLastInputInfo(ref LastInput i);
    /// Temps écoulé sans clavier ni souris sur cet ordinateur.
    public static TimeSpan Idle(){
      var i=new LastInput{size=8};
      return GetLastInputInfo(ref i)?TimeSpan.FromMilliseconds(unchecked((uint)Environment.TickCount-i.time)):TimeSpan.Zero;
    }
  }

  // Écran qui couvre S-view : mot de passe ou chargement.
  public sealed class Veil : Panel {
    readonly TextBox field;readonly Button go;readonly Button lost;readonly Label title,note;
    readonly Timer spin=new Timer{Interval=16};float angle;bool busy;int misses;DateTime until;
    readonly MainWindow w;
    public Func<string,Task<bool>> Try;public Action Forgot;
    public bool Asking{get{return Visible&&!busy;}}
    public Veil(MainWindow window){
      w=window;Visible=false;BackColor=UI.Bg;Name="Verrou";
      SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);
      title=UI.Label(this,"S-view",0,0,420,42,20,true);title.TextAlign=ContentAlignment.MiddleCenter;
      note=UI.Label(this,"",0,50,420,48,10.5f,false);note.TextAlign=ContentAlignment.MiddleCenter;
      field=UI.Input(this,"",0,100,300);field.UseSystemPasswordChar=true;field.AccessibleName="Mot de passe de S-view";
      go=UI.Button(this,"Déverrouiller",0,150,300,Submit,true);
      lost=UI.Button(this,"Mot de passe oublié",0,200,200,()=>Forgot());
      field.KeyDown+=delegate(object o,KeyEventArgs e){if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;Submit();}};
      spin.Tick+=delegate{angle=(angle+7)%360;Invalidate();};Disposed+=delegate{spin.Dispose();};
    }
    void Mode(bool loading,string text){
      busy=loading;note.ForeColor=UI.Soft;note.Text=text;field.Visible=go.Visible=lost.Visible=!loading;
      if(loading)spin.Start();else spin.Stop();Invalidate();
    }
    public void Load(string text){Mode(true,text);}
    public void Ask(string text){field.Clear();Mode(false,text);if(IsHandleCreated)BeginInvoke((Action)(()=>field.Focus()));}
    public void Give(){field.Focus();}
    async void Submit(){
      if(busy)return;
      if(DateTime.UtcNow<until){Bad("Trop d’essais. Attendez "+Math.Ceiling((until-DateTime.UtcNow).TotalSeconds)+" secondes.");return;}
      if(field.Text=="")return;
      string p=field.Text;field.Clear();Load("Vérification…");bool good=false;
      try{good=await Try(p);}catch(Exception){good=false;}
      if(IsDisposed)return;
      if(good){misses=0;return;}
      if(++misses>=5)until=DateTime.UtcNow.AddSeconds(Math.Min(300,15*Math.Pow(2,misses-5)));
      Ask("");Bad("Mot de passe incorrect.");
    }
    void Bad(string s){note.ForeColor=UI.Alert;note.Text=s;}
    public void Arrange(int width,int height){
      int x=width/2,y=Math.Max(120,height/2-90);
      w.Place(title,x-210,y,420,42);w.Place(note,x-210,y+44,420,48);
      w.Place(field,x-150,y+104,300,34);w.Place(go,x-150,y+150,300,38);w.Place(lost,x-100,y+206,200,34);Invalidate();
    }
    protected override void OnPaint(PaintEventArgs e){
      base.OnPaint(e);
      var g=e.Graphics;float u=w.Factor,d=72*u,x=Width/2f-d/2,y=title.Top-d-10*u;g.SmoothingMode=SmoothingMode.AntiAlias;
      if(busy){
        using(var t=new Pen(UI.Track,5*u))g.DrawEllipse(t,x+4*u,y+4*u,d-8*u,d-8*u);
        using(var p=new Pen(UI.Accent,5*u){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawArc(p,x+4*u,y+4*u,d-8*u,d-8*u,angle,95);
      }else{using(var b=new SolidBrush(UI.Accent))g.FillEllipse(b,x,y,d,d);Draw.Icon(g,UI.OnAccent,7,x+d/2-15.3f*u,y+d/2-15.3f*u,1.7f*u);}
    }
  }

  public partial class MainWindow {
    Veil veil;bool covered,started;Island lockIsland;
    static readonly string[] Safe={"lws","lws-vps"};
    public bool Locked{get{return covered&&Guard.Exists(folder);}}
    void BuildLock(){
      veil=new Veil(this);Controls.Add(veil);
      veil.Try=async p=>{
        var key=await Task.Run(()=>Guard.Unlock(folder,p));
        if(key==null)return false;
        Vault.Key=key;await Begin();return true;
      };
      veil.Forgot=()=>{
        if(MessageBox.Show(this,"Ce mot de passe ne peut pas être retrouvé.\n\nS-view peut l’enlever et effacer les accès mémorisés sur cet ordinateur (Nextcloud et LWS). Vos fiches sont conservées, et il faudra saisir de nouveau ces accès.\n\nContinuer ?","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
        foreach(string k in Keys1()){Vault.Delete(k);sessions.Disconnect(k);}
        hasLws=hasKvm=false;spaces.Clear();Vault.Key=null;Guard.Remove(folder);Later(Begin());
      };
      if(Guard.Exists(folder)){Cover(true);veil.Ask("Saisissez votre mot de passe pour ouvrir S-view.");}
      else if(Live){Cover(true);veil.Load("Chargement de vos services…");}
    }
    string[] Keys1(){return Safe.Concat(inventory.Rows.Select(r=>r.id)).ToArray();}
    static async void Later(Task t){await t;}
    void Cover(bool on){
      covered=on;
      if(on){
        foreach(Control c in Controls)if(c!=veil)c.Visible=false;
        veil.Visible=true;veil.BringToFront();Reflow();
      }else{
        dock.Visible=footer.Visible=author.Visible=page.Visible=true;install.Visible=manager.Ready;
        veil.Visible=false;Reflow();
      }
    }
    /// Après l’ouverture : charge les services, puis montre l’interface.
    async Task Begin(){
      if(!started){
        started=true;
        if(Live){
          veil.Load("Chargement de vos services…");manager.Schedule();
          await Task.WhenAny(Resume(),Task.Delay(4500));
          if(IsDisposed)return;
        }
      }
      Cover(false);RefreshRows();page.Arrive();
      OfferPassword();
    }
    void OfferPassword(){
      if(Live&&Visible&&!covered&&!Guard.Exists(folder)&&!prefs.lockAsked){prefs.lockAsked=true;SavePrefs();BeginInvoke((Action)SetPassword);}
    }
    public void LockNow(){
      if(covered)return;
      if(!Guard.Exists(folder)){SetPassword();return;}
      foreach(Form f in Application.OpenForms.Cast<Form>().Where(f=>f!=this).ToArray())f.Close();
      page.Quit();Cover(true);veil.Ask("S-view est verrouillé. Vos services restent surveillés.");
    }
    void SessionSwitch(object o,Microsoft.Win32.SessionSwitchEventArgs e){if(e.Reason==Microsoft.Win32.SessionSwitchReason.SessionLock||e.Reason==Microsoft.Win32.SessionSwitchReason.ConsoleDisconnect)Away();}
    void PowerSwitch(object o,Microsoft.Win32.PowerModeChangedEventArgs e){if(e.Mode==Microsoft.Win32.PowerModes.Suspend)Away();}
    void Away(){if(IsHandleCreated&&!IsDisposed)BeginInvoke((Action)delegate{if(prefs.lockSession&&Guard.Exists(folder))LockNow();});}
    void CheckIdle(){if(!covered&&prefs.lockIdle>0&&Guard.Exists(folder)&&Guard.Idle().TotalMinutes>=prefs.lockIdle)LockNow();}
    /// Récrit les accès mémorisés avec la nouvelle clé (null : sans mot de passe).
    void Rekey(byte[] key){
      var all=Keys1().Select(k=>new{k,a=Vault.ReadRaw(k)}).Where(x=>x.a!=null).ToArray();
      var old=Vault.Key;Vault.Key=key;
      try{foreach(var x in all)Vault.Write(x.k,x.a);}
      catch{Vault.Key=old;foreach(var x in all)Vault.Write(x.k,x.a);throw;}
    }
    public void SetPassword(){
      bool set=Guard.Exists(folder);
      using(var d=UI.Popup(set?"Verrouillage":"Protéger S-view",set?560:500)){
        var state=UI.Label(d,set?"S-view demande déjà un mot de passe. Vous pouvez le changer ou l’enlever ici.":"Choisissez un mot de passe pour S-view. Il sera demandé à chaque ouverture.",24,56,462,44,10,false);
        int y=set?108:44;TextBox old=null;
        if(set){UI.Label(d,"Mot de passe actuel",24,y,460,22,10,false);old=UI.Input(d,"",24,y+24,461);old.UseSystemPasswordChar=true;}
        UI.Label(d,set?"Nouveau mot de passe (vide : garder l’actuel)":"Mot de passe, 6 caractères au minimum",24,y+66,460,22,10,false);var a=UI.Input(d,"",24,y+90,461);a.UseSystemPasswordChar=true;
        UI.Label(d,"Le même, une deuxième fois",24,y+132,460,22,10,false);var b=UI.Input(d,"",24,y+156,461);b.UseSystemPasswordChar=true;
        var session=Check(d,"Verrouiller quand Windows se verrouille ou se met en veille",prefs.lockSession,24,y+206,461);
        UI.Label(d,"Verrouiller sans activité",24,y+244,210,30,10,false);
        int[] minutes={0,5,15,30,60};
        var idle=UI.Combo(d,new[]{"Jamais","Après 5 minutes","Après 15 minutes","Après 30 minutes","Après 1 heure"},Math.Max(0,Array.IndexOf(minutes,prefs.lockIdle)),250,y+244,235);
        UI.Label(d,"Notez ce mot de passe en lieu sûr : S-view ne peut pas le retrouver. Il protège aussi vos accès Nextcloud et LWS mémorisés.",24,y+284,461,46,9.7f,false);
        Button go=null,drop=null;
        Func<Task<byte[]>> check=async delegate{
          if(!set)return Guard.Random(32);
          string p=old.Text;var k=await Task.Run(()=>Guard.Unlock(folder,p));
          if(k==null)throw new Friendly("Le mot de passe actuel est incorrect.");
          return k;
        };
        Func<Func<Task>,Task> work=async f=>{
          go.Enabled=false;if(drop!=null)drop.Enabled=false;state.ForeColor=UI.Soft;state.Text="Un instant…";
          try{await f();if(!d.IsDisposed)d.Close();}
          catch(Exception e){if(!d.IsDisposed){state.ForeColor=UI.Alert;state.Text=Reason(e);go.Enabled=true;if(drop!=null)drop.Enabled=true;}}
        };
        go=UI.Button(d,"Enregistrer",357,set?501:441,128,async delegate{
          await work(async delegate{
            if(a.Text!=b.Text)throw new Friendly("Les deux saisies sont différentes.");
            if(!set||a.Text!=""){
              if(a.Text.Length<Guard.Shortest)throw new Friendly("Choisissez un mot de passe d’au moins "+Guard.Shortest+" caractères.");
              var key=await check();string p=a.Text;
              await Task.Run(()=>Guard.Write(folder,p,key));
              if(!set)Rekey(key);
            }
            prefs.lockSession=session.Checked;prefs.lockIdle=minutes[idle.SelectedIndex];SavePrefs();
            footer.Text=set?"Verrouillage mis à jour.":"S-view est protégé. Ctrl+L le verrouille tout de suite.";
          });
        },true);
        if(set)drop=UI.Button(d,"Enlever",24,501,100,async delegate{
          await work(async delegate{await check();Rekey(null);Guard.Remove(folder);footer.Text="S-view s’ouvre maintenant sans mot de passe.";});
        });
        else ((Button)d.CancelButton).Text="Plus tard";
        d.AcceptButton=go;d.Shown+=delegate{(old??a).Focus();};d.ShowDialog(this);
      }
      if(!covered&&page is SettingsPage)page.Arrive();
    }
  }
}
