using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SView {
  public sealed class CloudPage : Page {
    readonly ComboBox pick;readonly Button connect,up,refresh,send,get,folder,rename,delete,share,cancel;
    readonly Label where,space,progress;readonly DataGridView list;readonly ProgressBar bar;
    List<Record> clouds=new List<Record>();List<string> path=new List<string>();Record current;
    bool busy,filling;CancellationTokenSource stop;string shown="";
    public CloudPage(MainWindow w):base(w,"Cloud","Vos fichiers Nextcloud, avec les actions directes. Glissez des fichiers ici pour les envoyer."){
      pick=UI.Combo(this,new[]{"Aucun cloud"},0,28,90,250);
      pick.SelectedIndexChanged+=delegate{if(!filling&&pick.SelectedIndex<clouds.Count)Choose(clouds[pick.SelectedIndex]);};
      connect=UI.Button(this,"Connecter",0,0,110,Connect);
      up=UI.Button(this,"↑  Dossier parent",0,0,150,()=>Run(()=>path.Count==0?Task.FromResult(0):Load(path.Take(path.Count-1).ToList())));
      refresh=UI.Button(this,"Actualiser",0,0,104,()=>Run(()=>Load(path)));
      send=UI.Button(this,"Envoyer",0,0,96,ChooseFiles,true);
      get=UI.Button(this,"Télécharger",0,0,112,Download);
      folder=UI.Button(this,"Nouveau dossier",0,0,146,NewFolder);
      rename=UI.Button(this,"Renommer",0,0,102,Rename);
      share=UI.Button(this,"Lien public",0,0,104,Share);
      delete=UI.Button(this,"Supprimer",0,0,100,Delete);
      where=UI.Label(this,"",28,172,500,26,10.5f,true);space=UI.Label(this,"",600,172,300,26,10,false);space.TextAlign=ContentAlignment.MiddleRight;
      list=Table(this,new[]{"Nom","Taille","Modification"},new[]{58,16,26},new[]{200,90,140});list.MultiSelect=true;list.AllowDrop=true;
      list.CellDoubleClick+=delegate(object o,DataGridViewCellEventArgs e){
        if(e.RowIndex<0||busy)return;var x=(Sessions.Entry)list.Rows[e.RowIndex].Tag;
        if(x.folder)Run(()=>Load(path.Concat(new[]{x.name}).ToList()));else try{Download();}catch(Exception ex){UI.Error(this,ex);}
      };
      list.KeyDown+=delegate(object o,KeyEventArgs e){
        try{
          if(e.KeyCode==Keys.Delete){e.Handled=true;Delete();}else if(e.KeyCode==Keys.F2){e.Handled=true;Rename();}
          else if(e.KeyCode==Keys.F5){e.Handled=true;Run(()=>Load(path));}
          else if(e.KeyCode==Keys.Back&&path.Count>0){e.Handled=true;Run(()=>Load(path.Take(path.Count-1).ToList()));}
        }catch(Exception x){UI.Error(this,x);}
      };
      list.DragEnter+=delegate(object o,DragEventArgs e){e.Effect=!busy&&Ready&&e.Data.GetDataPresent(DataFormats.FileDrop)?DragDropEffects.Copy:DragDropEffects.None;};
      list.DragDrop+=delegate(object o,DragEventArgs e){var f=e.Data.GetData(DataFormats.FileDrop) as string[];if(f!=null)BeginInvoke((Action)delegate{Send(f);});};
      bar=new ProgressBar{Maximum=1000,Visible=false};Controls.Add(bar);
      progress=UI.Label(this,"",28,0,600,26,10,false);
      cancel=UI.Button(this,"Annuler",0,0,90,()=>{if(stop!=null)stop.Cancel();});cancel.Visible=false;
      W.Describe(share,"Crée un lien en lecture seule. Toute personne qui a le lien peut ouvrir l’élément.");
      Buttons();
    }
    bool Ready{get{return current!=null&&W.Cloud.Has(current.id);}}
    public override void Arrange(int w,int h){
      Put(pick,28,90,250,30);Put(connect,288,86,110,36);Put(refresh,w-28-104,86,104,36);Put(up,w-28-104-160,86,150,36);
      int x=28;foreach(var b in new[]{send,get,folder,rename,share,delete}){int bw=b==send?96:b==get?112:b==folder?146:b==rename?102:b==share?104:100;Put(b,x,130,bw,36);x+=bw+8;}
      Put(where,28,172,w-56-290,28);Put(space,w-28-280,172,280,28);
      Put(list,28,204,w-56,h-204-54);Put(progress,28,h-44,w-56-330,32);Put(bar,w-28-320,h-34,220,12);Put(cancel,w-28-90,h-46,90,34);
    }
    public override void Arrive(){
      filling=true;clouds=W.Records.Where(r=>r.type=="cloud").OrderBy(r=>r.name).ToList();
      pick.Items.Clear();foreach(var r in clouds)pick.Items.Add(r.name);
      if(clouds.Count==0)pick.Items.Add("Aucun cloud enregistré");
      var next=clouds.FirstOrDefault(r=>current!=null&&r.id==current.id)??clouds.FirstOrDefault();
      pick.SelectedIndex=next==null?0:clouds.IndexOf(next);filling=false;
      if(next==null){current=null;list.Rows.Clear();path.Clear();where.Text="Ajoutez votre premier cloud avec « Connecter ».";space.Text="";Buttons();}
      else if(current==null||current.id!=next.id||shown!=next.id)Choose(next);
      else{current=next;Buttons();}
    }
    void Choose(Record r){
      if(busy){filling=true;pick.SelectedIndex=clouds.IndexOf(current);filling=false;return;}
      current=r;path.Clear();list.Rows.Clear();space.Text="";Buttons();
      if(!W.CanOpen(r)){where.Text="Cloud non connecté. Cliquez sur « Connecter ».";return;}
      if(W.Live||Ready)Run(()=>Load(path));
    }
    void Connect(){
      if(busy)return;
      if(W.ConnectCloud(current)){shown="";Arrive();}
    }
    void Buttons(){
      bool on=Ready&&!busy;foreach(var b in new[]{send,get,folder,rename,share,delete,up,refresh})b.Enabled=on;
      connect.Enabled=pick.Enabled=!busy;connect.Text=current!=null&&W.CanOpen(current)?"Reconnecter":"Connecter";cancel.Visible=bar.Visible=busy&&stop!=null;
    }
    async Task Load(List<string> to){
      if(busy||current==null)return;
      busy=true;Buttons();where.Text="Lecture du dossier…";var r=current;
      try{
        var f=await W.ReadFolder(r,to.ToArray());
        if(IsDisposed||r!=current)return;
        path=to;shown=r.id;Fill(f);
      }catch{if(!IsDisposed)where.Text="Lecture impossible.   "+Name2();throw;}
      finally{busy=false;if(!IsDisposed)Buttons();}
    }
    string Name2(){return "/"+String.Join("/",path);}
    public void Fill(Folder f){
      where.Text=(current==null?"":current.name+"   ")+Name2()+"   ·   "+f.entries.Count+" élément"+(f.entries.Count>1?"s":"");
      if(f.used.HasValue)space.Text=MainWindow.SizeOf(f.used)+" utilisés"+(f.free.HasValue?"   ·   "+MainWindow.SizeOf(f.free)+" libres":"");
      list.Rows.Clear();
      foreach(var x in f.entries.OrderByDescending(x=>x.folder).ThenBy(x=>x.name,StringComparer.CurrentCultureIgnoreCase)){
        var row=list.Rows[list.Rows.Add((x.folder?"›   ":"")+x.name,x.folder?"Dossier":MainWindow.SizeOf(x.size),x.modified.HasValue?DateTimeOffset.FromUnixTimeMilliseconds(x.modified.Value).LocalDateTime.ToString("dd/MM/yyyy HH:mm"):"—")];
        row.Tag=x;row.Cells[0].ToolTipText=x.name;
      }
      list.ClearSelection();
    }
    Sessions.Entry[] Picked(){return list.SelectedRows.Cast<DataGridViewRow>().OrderBy(r=>r.Index).Select(r=>(Sessions.Entry)r.Tag).ToArray();}
    Sessions.Entry One(){var p=Picked();if(p.Length!=1)throw new Friendly("Sélectionnez un seul élément dans la liste.");return p[0];}
    static string Checked(string name){
      name=(name??"").Trim();
      if(name==""||name=="."||name==".."||name.IndexOfAny(new[]{'/','\\'})>=0||name.Length>250)throw new Friendly("Ce nom n’est pas valable.");
      return name;
    }
    string Ask(string title,string label,string value,string action){
      string result=null;
      using(var d=UI.Popup(title,214)){
        UI.Label(d,label,24,64,460,22,10,false);var t=UI.Input(d,value,24,92,461);
        d.AcceptButton=UI.Button(d,action,357,155,128,delegate{result=Checked(t.Text);d.Close();},true);
        d.Shown+=delegate{t.Focus();int dot=value.LastIndexOf('.');t.Select(0,dot>0?dot:value.Length);};d.ShowDialog(W);
      }
      return result;
    }
    // Une action courte, puis relecture du dossier.
    async Task Do(string text,Func<Task> work){
      if(busy||!Ready)return;
      busy=true;Buttons();progress.Text=text;
      try{await work();progress.Text="";}
      catch{if(!IsDisposed)progress.Text="Action non terminée.";throw;}
      finally{busy=false;if(!IsDisposed)Buttons();}
      if(!IsDisposed)await Load(path);
    }
    void NewFolder(){string n=Ask("Nouveau dossier","Nom du dossier","","Créer");if(n!=null)Run(()=>Do("Création…",()=>W.Cloud.MakeFolder(current.id,path.ToArray(),n)));}
    void Rename(){
      var x=One();string n=Ask("Renommer","Nouveau nom",x.name,"Renommer");
      if(n!=null&&n!=x.name)Run(()=>Do("Modification…",()=>W.Cloud.Move(current.id,path.ToArray(),x.name,path.ToArray(),n)));
    }
    void Delete(){
      if(busy||!Ready)return;
      var p=Picked();if(p.Length==0)throw new Friendly("Sélectionnez d’abord les éléments à supprimer.");
      bool trash=W.Cloud.HasTrash(current.id);
      string what=String.Join("\n",p.Take(6).Select(x=>"•  "+x.name+(x.folder?"  (dossier et son contenu)":"")))+(p.Length>6?"\n…et "+(p.Length-6)+" autre(s)":"");
      if(MessageBox.Show(this,"Supprimer du cloud ?\n\n"+what+"\n\n"+(trash?"Les éléments vont dans « Fichiers supprimés » de Nextcloud, où ils restent récupérables un certain temps si la corbeille est active.":"Cette suppression peut être définitive."),"S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
      Run(()=>Do("Suppression…",async delegate{foreach(var x in p)await W.Cloud.Delete(current.id,path.ToArray(),x.name);}));
    }
    void Share(){
      var x=One();
      if(MessageBox.Show(this,"Créer un lien public pour « "+x.name+" » ?\n\nToute personne qui reçoit le lien pourra ouvrir cet élément, sans mot de passe. Vous pourrez retirer le partage dans Nextcloud.","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
      Run(async delegate{
        if(busy)return;busy=true;Buttons();progress.Text="Création du lien…";
        try{string link=await W.Cloud.Share(current.id,path.ToArray(),x.name);Clipboard.SetText(link);progress.Text="Lien copié : "+link;}
        catch{progress.Text="Lien non créé.";throw;}
        finally{busy=false;Buttons();}
      });
    }
    void ChooseFiles(){
      using(var d=new OpenFileDialog{Title="Envoyer vers "+Name2(),Multiselect=true,RestoreDirectory=true})if(d.ShowDialog(W)==DialogResult.OK)Send(d.FileNames);
    }
    void Send(string[] files){
      if(busy||!Ready)return;
      if(files.Any(Directory.Exists)){UI.Error(this,new Friendly("L’envoi de dossiers entiers n’est pas encore possible. Sélectionnez des fichiers."));return;}
      var there=new HashSet<string>(list.Rows.Cast<DataGridViewRow>().Select(r=>((Sessions.Entry)r.Tag).name),StringComparer.Ordinal);
      var same=files.Where(f=>there.Contains(Path.GetFileName(f))).ToArray();bool replace=false;
      if(same.Length>0){
        var a=MessageBox.Show(this,same.Length+" fichier(s) existe(nt) déjà ici :\n\n"+String.Join("\n",same.Take(6).Select(f=>"•  "+Path.GetFileName(f)))+"\n\nOui : remplacer.   Non : envoyer seulement les autres.","S-view",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
        if(a==DialogResult.Cancel)return;
        if(a==DialogResult.Yes)replace=true;else files=files.Except(same).ToArray();
      }
      if(files.Length==0)return;
      long total=files.Sum(f=>new FileInfo(f).Length);
      Run(()=>Transfer("Envoi",files.Length,total,true,async (i,moved,token)=>{
        for(int k=0;k<files.Length;k++){i(k,Path.GetFileName(files[k]));await W.Cloud.Upload(current.id,path.ToArray(),files[k],replace&&same.Contains(files[k]),moved,token);}
      }));
    }
    void Download(){
      if(busy||!Ready)return;
      var p=Picked();if(p.Length==0)throw new Friendly("Sélectionnez d’abord les fichiers à télécharger.");
      if(p.Any(x=>x.folder))throw new Friendly("Le téléchargement d’un dossier entier n’est pas encore possible. Ouvrez-le et choisissez les fichiers.");
      var to=new string[p.Length];
      if(p.Length==1){
        using(var d=new SaveFileDialog{FileName=Sessions.LocalName(p[0].name),OverwritePrompt=true,RestoreDirectory=true,Filter="Tous les fichiers|*.*"}){if(d.ShowDialog(W)!=DialogResult.OK)return;to[0]=d.FileName;}
      }else using(var d=new FolderBrowserDialog{Description="Dossier où enregistrer les "+p.Length+" fichiers"}){
        if(d.ShowDialog(W)!=DialogResult.OK)return;
        for(int k=0;k<p.Length;k++)to[k]=Path.Combine(d.SelectedPath,Sessions.LocalName(p[k].name));
        int exist=to.Count(File.Exists);
        if(exist>0&&MessageBox.Show(this,exist+" fichier(s) existe(nt) déjà dans ce dossier. Les remplacer ?","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
      }
      long total=p.Sum(x=>x.size??0);var at=path.ToArray();
      Run(()=>Transfer("Téléchargement",p.Length,total,false,async (i,moved,token)=>{
        for(int k=0;k<p.Length;k++){i(k,p[k].name);await W.Cloud.Download(current.id,at,p[k].name,to[k],moved,token);}
      }));
    }
    async Task Transfer(string verb,int count,long total,bool reload,Func<Action<int,string>,Action<int>,CancellationToken,Task> work){
      long done=0;string text="";stop=new CancellationTokenSource();busy=true;bar.Value=0;Buttons();
      var tick=new System.Windows.Forms.Timer{Interval=250};var watch=System.Diagnostics.Stopwatch.StartNew();
      tick.Tick+=delegate{
        long d=Interlocked.Read(ref done);bar.Value=total<=0?0:(int)Math.Min(1000,d*1000/total);
        progress.Text=text+"   ·   "+MainWindow.SizeOf(d)+" sur "+MainWindow.SizeOf(total)+(watch.ElapsedMilliseconds>1500?"   ·   "+Reading.Rate(d*1000.0/watch.ElapsedMilliseconds):"");
      };
      tick.Start();string end="";
      try{
        await work((k,name)=>{text=verb+" "+(k+1)+"/"+count+"   "+name;},n=>Interlocked.Add(ref done,n),stop.Token);
        end=verb+" terminé   ·   "+count+" fichier"+(count>1?"s":"")+", "+MainWindow.SizeOf(Interlocked.Read(ref done));
      }catch(OperationCanceledException){end=verb+" annulé.";}
      catch{end=verb+" interrompu.";throw;}
      finally{tick.Dispose();stop.Dispose();stop=null;busy=false;if(!IsDisposed){progress.Text=end;Buttons();}}
      if(reload&&!IsDisposed)await Load(path);
    }
    public bool Busy{get{return stop!=null;}}
    public void Cancel(){if(stop!=null)stop.Cancel();}
  }
}
