using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace SView {
  // Une page de la fenêtre principale. Les coordonnées sont logiques, à 96 ppp.
  public abstract class Page : Panel {
    protected readonly MainWindow W;
    readonly Label subtitleLabel;
    public void Compose(int w,int h){Put(subtitleLabel,29,53,w-57,24);Arrange(w,h);}
    protected Page(MainWindow w,string title,string subtitle){
      W=w;BackColor=UI.Bg;Visible=false;DoubleBuffered=true;Name=title;
      UI.Label(this,title,28,14,420,38,19,true);
      subtitleLabel=UI.Label(this,subtitle,29,53,760,24,10,false);
    }
    public abstract void Arrange(int w,int h);
    public virtual void Arrive(){}
    public virtual void Quit(){}
    protected void Put(Control c,int x,int y,int w,int h){W.Place(c,x,y,w,h);}
    /// Action asynchrone lancée par un bouton : une erreur s'affiche au lieu de fermer l'application.
    protected async void Run(Func<Task> work){
      try{await work();}
      catch(OperationCanceledException){}
      catch(Exception e){if(!IsDisposed)UI.Error(this,e);}
    }
    protected static DataGridView Table(Control p,string[] names,int[] weights,int[] minima){
      var t=UI.Table(p,0,0,300,200,names,weights);t.Tag=minima;return t;
    }
  }
  public sealed class NavButton : Control {
    readonly int icon;bool over;
    public bool Selected;
    public NavButton(string text,int icon,Action go){
      Text=text;this.icon=icon;Cursor=Cursors.Hand;BackColor=UI.Side;ForeColor=UI.Ink;TabStop=true;AccessibleRole=AccessibleRole.PushButton;AccessibleName=text;
      SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.Selectable,true);
      Click+=delegate{go();};
    }
    public void Press(){OnClick(EventArgs.Empty);}
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){e.Handled=true;OnClick(EventArgs.Empty);}base.OnKeyDown(e);}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(UI.Side);g.SmoothingMode=SmoothingMode.AntiAlias;
      float u=Height/38f;
      if(Selected||over)using(var b=new SolidBrush(Selected?UI.Select:UI.Hover))using(var p=Round(new RectangleF(0,1,Width-1,Height-3),7*u))g.FillPath(b,p);
      if(Focused&&!Selected)using(var p=new Pen(UI.BtnLine))using(var r=Round(new RectangleF(0,1,Width-1,Height-3),7*u))g.DrawPath(p,r);
      using(var pen=new Pen(Selected?UI.Accent:UI.Soft,1.6f*u){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})Icon(g,pen,icon,12*u,Height/2f-9*u,u);
      TextRenderer.DrawText(g,Text,Font,new Rectangle((int)(42*u),0,Width-(int)(46*u),Height-1),UI.Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
    }
    public static GraphicsPath Round(RectangleF r,float d){
      var p=new GraphicsPath();d*=2;
      p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    // Pictogrammes dessinés sur une grille de 18 × 18.
    static void Icon(Graphics g,Pen p,int n,float x,float y,float u){
      Func<float,float,PointF> a=(i,j)=>new PointF(x+i*u,y+j*u);
      Action<float,float,float,float> box=(i,j,w,h)=>g.DrawRectangle(p,x+i*u,y+j*u,w*u,h*u);
      if(n==0){g.DrawLines(p,new[]{a(1,9),a(9,2),a(17,9)});g.DrawLines(p,new[]{a(3.5f,8),a(3.5f,16),a(14.5f,16),a(14.5f,8)});}
      else if(n==1){box(2,2,14,5.5f);box(2,10.5f,14,5.5f);g.DrawLine(p,a(5,4.8f),a(6,4.8f));g.DrawLine(p,a(5,13.3f),a(6,13.3f));}
      else if(n==2){box(1.5f,2.5f,15,13);g.DrawLines(p,new[]{a(4.5f,6.5f),a(7.5f,9),a(4.5f,11.5f)});g.DrawLine(p,a(9,12),a(13,12));}
      else if(n==3){using(var c=new GraphicsPath()){c.AddArc(x+1*u,y+7*u,8*u,8*u,90,170);c.AddArc(x+4.5f*u,y+2.5f*u,8.5f*u,8.5f*u,190,150);c.AddArc(x+10*u,y+7*u,7*u,8*u,280,170);c.CloseFigure();g.DrawPath(p,c);}}
      else if(n==4){g.DrawEllipse(p,x+1.5f*u,y+1.5f*u,15*u,15*u);g.DrawEllipse(p,x+5.8f*u,y+1.5f*u,6.4f*u,15*u);g.DrawLine(p,a(1.5f,9),a(16.5f,9));}
      else if(n==5){box(2,3.5f,14,12.5f);g.DrawLine(p,a(2,7.5f),a(16,7.5f));g.DrawLine(p,a(6,1.5f),a(6,4.5f));g.DrawLine(p,a(12,1.5f),a(12,4.5f));}
      else{float[] at={11.5f,6,12.5f};for(int i=0;i<3;i++){float j=4+i*5;g.DrawLine(p,a(1.5f,j),a(16.5f,j));using(var b=new SolidBrush(p.Color))g.FillEllipse(b,x+(at[i]-2)*u,y+(j-2)*u,4*u,4*u);}}
    }
  }
  public sealed class Tile : Control,ISelfScaled {
    string value="—",note="";bool alert;float f=1;
    public Tile(string title,Action go){Text=title;AccessibleName=title;BackColor=UI.Panel;Cursor=Cursors.Hand;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Click+=delegate{go();};}
    public void Rescale(float factor){f=factor;Invalidate();}
    public void Set(string v,string n,bool bad){value=v;note=n;alert=bad;AccessibleDescription=v+". "+n;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(UI.Bg);g.SmoothingMode=SmoothingMode.AntiAlias;
      using(var b=new SolidBrush(UI.Panel))using(var l=new Pen(UI.Line))using(var p=NavButton.Round(new RectangleF(0,0,Width-1,Height-1),9*f)){g.FillPath(b,p);g.DrawPath(l,p);}
      int x=(int)(16*f),w=Width-2*x;var t=TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
      using(var a=UI.Font(9.8f,false,f))using(var b=UI.Font(19,true,f)){
        TextRenderer.DrawText(g,Text,a,new Rectangle(x,(int)(13*f),w,(int)(20*f)),UI.Soft,t);
        TextRenderer.DrawText(g,value,b,new Rectangle(x,(int)(34*f),w,(int)(36*f)),alert?UI.Alert:UI.Ink,t);
        TextRenderer.DrawText(g,note,a,new Rectangle(x,(int)(74*f),w,(int)(20*f)),UI.Soft,t);
      }
    }
  }
  public sealed class SitePoint {public long at,ms;public bool ok;}
  public sealed class LatencyChart : Control,ISelfScaled {
    List<SitePoint> data=new List<SitePoint>();float u=1;
    public LatencyChart(){BackColor=UI.Panel;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);}
    public void Rescale(float f){u=f;Font=UI.Font(9.6f,false,f);}
    public void Set(string title,List<SitePoint> points){Text=title;data=points??new List<SitePoint>();Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(UI.Panel);g.SmoothingMode=SmoothingMode.AntiAlias;
      int left=(int)(16*u),right=Width-left,top=(int)(54*u),bottom=Height-(int)(32*u);
      using(var h=UI.Font(11,true,u))TextRenderer.DrawText(g,Text==""?"Temps de réponse":Text,h,new Rectangle(left,(int)(12*u),right-left,(int)(24*u)),UI.Ink,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
      var good=data.Where(p=>p.ok).ToArray();
      double max=Math.Max(200,good.Select(p=>(double)p.ms).DefaultIfEmpty(0).Max()*1.1);
      using(var l=new Pen(UI.Line))for(int i=0;i<=4;i++){float y=top+(bottom-top)*i/4f;g.DrawLine(l,left,y,right,y);}
      if(data.Count<2){TextRenderer.DrawText(g,"La courbe apparaît dès la deuxième vérification.",Font,new Rectangle(left,top,right-left,bottom-top),UI.Soft,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);return;}
      double t0=data[0].at,range=Math.Max(1,data.Last().at-t0);PointF? prev=null;
      using(var pen=new Pen(UI.Accent,1.8f*u))using(var bad=new SolidBrush(UI.Alert))foreach(var p in data){
        float x=left+(float)((right-left)*(p.at-t0)/range);
        if(!p.ok){g.FillRectangle(bad,x-1.5f*u,top,3*u,bottom-top);prev=null;continue;}
        var q=new PointF(x,bottom-(float)((bottom-top)*p.ms/max));if(prev.HasValue)g.DrawLine(pen,prev.Value,q);prev=q;
      }
      double up=100.0*good.Length/data.Count;
      string info="Moyenne "+(good.Length==0?"—":((long)good.Average(p=>p.ms))+" ms")+"   ·   Disponible "+up.ToString("0.#",CultureInfo.GetCultureInfo("fr-FR"))+" %";
      TextRenderer.DrawText(g,info,Font,new Rectangle(left,(int)(13*u),right-left,(int)(22*u)),UI.Soft,TextFormatFlags.Right);
      Func<long,string> when=s=>DateTimeOffset.FromUnixTimeSeconds(s).LocalDateTime.ToString("dd/MM HH:mm");
      var r=new Rectangle(left,bottom+(int)(6*u),right-left,(int)(22*u));
      TextRenderer.DrawText(g,when(data[0].at),Font,r,UI.Soft,TextFormatFlags.Left);TextRenderer.DrawText(g,when(data.Last().at),Font,r,UI.Soft,TextFormatFlags.Right);
    }
  }

  public sealed class HomePage : Page {
    readonly Tile servers,sites,cloud,due;readonly DataGridView todo;readonly Trend res;readonly Label heading;
    public HomePage(MainWindow w):base(w,"Accueil","L’état de vos services en un coup d’œil."){
      servers=new Tile("Serveurs",()=>W.Go("Serveurs"));sites=new Tile("Sites en ligne",()=>W.Go("Sites"));
      cloud=new Tile("Espace cloud",()=>W.Go("Cloud"));due=new Tile("Échéances sous 30 jours",()=>W.Go("Abonnements"));
      Controls.AddRange(new Control[]{servers,sites,cloud,due});
      heading=UI.Label(this,"À traiter",28,210,300,28,12,true);
      todo=Table(this,new[]{"Service","Constat"},new[]{40,60},new[]{120,140});
      todo.CellClick+=delegate(object o,DataGridViewCellEventArgs e){if(e.RowIndex>=0){var r=todo.Rows[e.RowIndex].Tag as Record;if(r!=null)W.Go(r.type=="vps"?"Serveurs":W.IsAlert(r)?"Sites":"Abonnements");}};
      res=new Trend(new List<Reading>(),false);Controls.Add(res);
    }
    public override void Arrange(int w,int h){
      int gap=14,t=(w-56-3*gap)/4;int i=0;
      foreach(var x in new[]{servers,sites,cloud,due})Put(x,28+(i++)*(t+gap),92,t,104);
      int half=(w-56-gap)/2;
      Put(heading,28,212,half,30);Put(todo,28,246,half,h-246-16);Put(res,28+half+gap,246,half,Math.Min(300,h-246-16));
    }
    public override void Arrive(){Fill();}
    public void Fill(){
      var rows=W.Records;
      var vps=rows.Where(r=>r.type=="vps"&&r.host!="").ToList();int bad=vps.Count(W.IsAlert),known=vps.Count(r=>W.State(r)!=null);
      servers.Set(vps.Count==0?"—":known==0?vps.Count.ToString():(known-bad)+" / "+vps.Count,vps.Count==0?"Ajoutez un serveur":known==0?"Contrôle en attente":bad==0?"Tout va bien":bad+" à vérifier",bad>0);
      var web=rows.Where(r=>r.type!="vps"&&r.web!="").ToList();int down=web.Count(W.IsAlert),seen=web.Count(r=>W.State(r)!=null);
      sites.Set(web.Count==0?"—":seen==0?web.Count.ToString():(seen-down)+" / "+web.Count,web.Count==0?"Ajoutez l’adresse d’un site":seen==0?"Vérification en attente":down==0?"Tous répondent":down+" à vérifier",down>0);
      long used,free;bool any=W.Space(out used,out free);
      cloud.Set(any?MainWindow.SizeOf(used):"—",any?(free>0?MainWindow.SizeOf(free)+" libres":"Espace libre non communiqué"):"Connectez un cloud",any&&free>0&&free<(used+free)/10);
      int soon=rows.Count(r=>r.Due.HasValue&&r.Due.Value<=DateTime.Today.AddDays(30));
      due.Set(soon.ToString(),soon==0?"Rien d’urgent":"À renouveler ou vérifier",soon>0);
      todo.Rows.Clear();
      foreach(var r in rows.Where(W.IsAlert))Add(r,W.Detail(r));
      foreach(var r in rows.Where(r=>r.Due.HasValue&&r.Due.Value<=DateTime.Today.AddDays(30)).OrderBy(r=>r.Due)){
        int d=(int)(r.Due.Value-DateTime.Today).TotalDays;Add(r,d<0?"Échéance dépassée":d==0?"Expire aujourd’hui":"Expire dans "+d+" jour"+(d>1?"s":""));}
      if(todo.RowCount==0)todo.Rows.Add("Rien à signaler","Tout va bien pour le moment");
      todo.ClearSelection();
      var first=vps.FirstOrDefault();res.Visible=first!=null;if(first!=null){res.Points=W.Series(first);res.Title=first.name;}
    }
    void Add(Record r,string s){var row=todo.Rows[todo.Rows.Add(r.name,s)];row.Tag=r;row.Cells[1].Style.ForeColor=UI.Alert;row.Cells[1].ToolTipText=s;}
  }

  public sealed class ServersPage : Page {
    readonly DataGridView list,disks,procs,checks;readonly Label name,state,empty;readonly Trend net,res;
    readonly Button term,refresh,edit,files,add;readonly System.Windows.Forms.Timer poll=new System.Windows.Forms.Timer{Interval=10000};
    Record current;bool reading,narrow;
    public ServersPage(MainWindow w):base(w,"Serveurs","Mesures en direct par SSH, en lecture seule."){
      list=Table(this,new[]{"Serveur","État"},new[]{52,48},new[]{90,90});
      add=UI.Button(this,"+  Serveur",0,0,120,()=>{W.Edit(null,"vps");Arrive();});
      name=UI.Label(this,"",300,84,400,32,14,true);state=UI.Label(this,"",300,116,500,24,10,false);
      term=UI.Button(this,"Terminal",0,0,104,()=>{if(current!=null)W.OpenTerminal(current);},true);
      refresh=UI.Button(this,"Actualiser",0,0,104,()=>Run(Read));
      edit=UI.Button(this,"Modifier",0,0,96,()=>{if(current!=null){W.Edit(current);Arrive();}});
      files=UI.Button(this,"Contrôles",0,0,104,()=>{if(current!=null){W.ChooseFiles(current);Show(current);}});
      W.Describe(files,"Choisir les fichiers dont la présence est vérifiée sur ce serveur.");
      net=new Trend(new List<Reading>(),true);res=new Trend(new List<Reading>(),false);Controls.Add(net);Controls.Add(res);
      disks=Table(this,new[]{"Disque","Utilisé"},new[]{42,58},new[]{74,104});
      procs=Table(this,new[]{"Programme","CPU","RAM"},new[]{52,24,24},new[]{104,54,54});
      checks=Table(this,new[]{"Contrôle","État"},new[]{62,38},new[]{110,70});
      empty=UI.Label(this,"Aucun serveur. Cliquez sur « + Serveur » pour ajouter une adresse et un utilisateur SSH.",300,150,560,50,11,false);
      list.SelectionChanged+=delegate{if(list.CurrentRow!=null&&list.CurrentRow.Tag is Record&&list.CurrentRow.Tag!=current)Show((Record)list.CurrentRow.Tag);};
      poll.Tick+=delegate{if(Visible&&current!=null)Run(Read);};Disposed+=delegate{poll.Dispose();};
    }
    public override void Arrange(int w,int h){
      int side=Math.Max(210,Math.Min(270,w/4)),x=28+side+18,r=w-28,cw=r-x;
      Put(list,28,88,side,h-88-16-46);Put(add,28,h-16-36,side,36);
      bool tight=cw<680;int by=tight?144:84,left=tight?x:r-426,top=tight?190:152;
      Put(name,x,84,tight?cw:cw-440,32);Put(state,x,tight?117:123,cw,24);
      Put(term,left,by,104,36);Put(refresh,left+112,by,104,36);Put(edit,left+224,by,96,36);Put(files,left+328,by,98,36);
      int half=(cw-14)/2,ch=Math.Max(140,Math.Min(240,(h-top-16)*52/100));
      Put(res,x,top,half,ch);Put(net,x+half+14,top,half,ch);
      int y=top+ch+14,t=(cw-28)/3,bh=h-y-16;
      narrow=cw<600;procs.Visible=current!=null&&!narrow;
      if(narrow){Put(disks,x,y,half,bh);Put(procs,x,y,half,bh);Put(checks,x+half+14,y,half,bh);}
      else{Put(disks,x,y,t,bh);Put(procs,x+t+14,y,t,bh);Put(checks,x+2*(t+14),y,cw-2*(t+14),bh);}
      Put(empty,x,150,cw,60);
    }
    public override void Arrive(){
      var keep=current;current=null;list.Rows.Clear();
      foreach(var r in W.Records.Where(r=>r.type=="vps").OrderBy(r=>r.name)){var row=list.Rows[list.Rows.Add(r.name,W.State(r)??"Non testé")];row.Tag=r;if(W.IsAlert(r))row.Cells[1].Style.ForeColor=UI.Alert;}
      var all=list.Rows.Cast<DataGridViewRow>().ToList();
      var pick=all.FirstOrDefault(r=>keep!=null&&((Record)r.Tag).id==keep.id)??all.FirstOrDefault();
      if(pick!=null){list.CurrentCell=pick.Cells[0];Show((Record)pick.Tag);}else Show(null);
      if(Visible)poll.Start();
      if(Visible&&W.Live&&current!=null&&current.host!="")Run(Read);
    }
    public override void Quit(){poll.Stop();}
    async Task Read(){
      if(reading||current==null)return;
      if(current.host==""){state.Text="Renseignez l’adresse et l’utilisateur de ce serveur avec « Modifier ».";return;}
      reading=true;refresh.Enabled=false;var r=current;
      try{await W.Scan(r);}finally{reading=false;if(!IsDisposed)refresh.Enabled=true;}
      if(IsDisposed||r!=current)return;
      Show(r);
      foreach(DataGridViewRow row in list.Rows)if(row.Tag==r){row.Cells[1].Value=W.State(r);row.Cells[1].Style.ForeColor=W.IsAlert(r)?UI.Alert:UI.Ink;}
    }
    void Show(Record r){
      current=r;bool on=r!=null;
      foreach(Control c in new Control[]{name,state,term,refresh,edit,files,net,res,disks,procs,checks})c.Visible=on&&!(c==procs&&narrow);
      empty.Visible=!on;if(!on)return;
      name.Text=r.name;var h=W.Series(r);net.Points=h;res.Points=h;
      var last=h.LastOrDefault();var m=last==null?null:last.data;
      state.ForeColor=W.IsAlert(r)?UI.Alert:UI.Soft;
      state.Text=m==null?(W.State(r)??"En attente du premier relevé"):last.time.ToLocalTime().ToString("HH:mm:ss")+"   ·   "+Reading.Status(m)+"   ·   En service "+(m.uptime/86400)+" j "+(m.uptime/3600%24)+" h   ·   Charge "+m.load.ToString("0.00")+(m.cores>0?" sur "+m.cores+" cœurs":"");
      disks.Rows.Clear();procs.Rows.Clear();checks.Rows.Clear();
      if(m!=null){
        foreach(var d in m.disks){var row=disks.Rows[disks.Rows.Add(d.path,d.percent+" % de "+MainWindow.SizeOf(d.total))];if(d.percent>=90)row.Cells[1].Style.ForeColor=UI.Alert;row.Cells[1].ToolTipText=MainWindow.SizeOf(d.used)+" utilisés";}
        foreach(var p in m.processes)procs.Rows.Add(p.name,p.cpu+" %",p.ram+" %");
        foreach(string f in m.failed){var row=checks.Rows[checks.Rows.Add(f,"En échec")];row.Cells[1].Style.ForeColor=UI.Alert;row.Cells[0].ToolTipText="Service en échec sur le serveur";}
      }
      var paths=Ssh.Paths(r.files);
      for(int i=0;i<paths.Length;i++){
        string s=m==null||i>=m.files.Length?"wait":m.files[i];
        bool probe=paths[i].StartsWith("/run/sview/",StringComparison.Ordinal);
        string label=probe?paths[i].Substring(11).Replace("-en-ligne"," · site").Replace("-certificat"," · certificat"):paths[i];
        var row=checks.Rows[checks.Rows.Add(label,s=="ok"?"Bon":s=="wait"?"En attente":s=="denied"?"Lecture refusée":s=="empty"?"Vide":s=="type"?"Pas un fichier":probe?"À vérifier":"Absent")];
        row.Cells[0].ToolTipText=paths[i];if(s!="ok"&&s!="wait")row.Cells[1].Style.ForeColor=UI.Alert;
      }
      if(checks.RowCount==0)checks.Rows.Add("Aucun contrôle","—");
      foreach(var t in new[]{disks,procs,checks})t.ClearSelection();
    }
  }

  public sealed class TerminalPage : Page {
    sealed class Session {public TerminalView view;public Button tab;public string label;public Record record;}
    readonly ComboBox target,commands;readonly Button open,again,close;readonly FlowLayoutPanel tabs;readonly Panel host;readonly Label hint;
    readonly List<Session> sessions=new List<Session>();Session current;List<Record> servers=new List<Record>();
    static readonly string[] Texts={"df -h","free -h","uptime","top","systemctl --failed","journalctl -p err -n 50 --no-pager","ls -lah","ss -tulpn"};
    static readonly string[] Names={"Commandes utiles","Espace disque : df -h","Mémoire : free -h","Activité : uptime","Processus : top","Services en échec","Dernières erreurs","Fichiers : ls -lah","Ports ouverts : ss -tulpn"};
    public TerminalPage(MainWindow w):base(w,"Terminal","Une vraie session SSH. Elle a les droits du compte utilisé."){
      target=UI.Combo(this,new[]{"PowerShell sur ce PC"},0,28,88,260);
      open=UI.Button(this,"Ouvrir",0,0,90,Open,true);
      commands=UI.Combo(this,Names,0,0,88,230);
      commands.SelectedIndexChanged+=delegate{if(commands.SelectedIndex<=0)return;string c=Texts[commands.SelectedIndex-1];commands.SelectedIndex=0;if(current!=null)current.view.Insert(c);};
      W.Describe(commands,"Écrit la commande sans la lancer. Relisez-la puis appuyez sur Entrée.");
      again=UI.Button(this,"Rouvrir",0,0,90,()=>{if(current==null)return;var s=current;Close(s);Start(s.record);});
      close=UI.Button(this,"Fermer",0,0,84,()=>{if(current!=null)Close(current);});
      tabs=new FlowLayoutPanel{WrapContents=false,AutoScroll=false,BackColor=UI.Bg};Controls.Add(tabs);
      host=new Panel{BackColor=UI.Term};Controls.Add(host);
      hint=UI.Label(host,"Choisissez un serveur puis cliquez sur « Ouvrir ».\n\nLe mot de passe ou la phrase secrète se tape dans le terminal. S-view ne les enregistre pas.\nCopier : sélection puis Ctrl+C. Coller : Ctrl+V ou clic droit.",24,20,720,130,11,false);
    }
    public int Open_Count{get{return sessions.Count(s=>s.view.Alive);}}
    public override void Arrange(int w,int h){
      int a=w<900?196:260,b=w<900?186:240;Put(target,28,90,a,30);Put(open,38+a,86,90,36);Put(commands,138+a,90,b,30);
      Put(close,w-28-84,86,84,36);Put(again,w-28-84-96,86,90,36);
      Put(tabs,28,130,w-56,38);Put(host,28,170,w-56,h-170-16);
      Put(hint,24,20,Math.Max(200,w-110),130);
      foreach(var s in sessions)s.view.Bounds=host.ClientRectangle;
    }
    public override void Arrive(){
      int keep=target.SelectedIndex;string id=keep>=0&&keep<servers.Count?servers[keep].id:null;
      servers=W.Records.Where(r=>r.type=="vps"&&r.host!="").OrderBy(r=>r.name).ToList();
      target.Items.Clear();foreach(var r in servers)target.Items.Add(r.name+"  ·  "+(r.shell==""?r.user:r.shell));
      target.Items.Add("PowerShell sur ce PC");
      int at=servers.FindIndex(r=>r.id==id);target.SelectedIndex=at>=0?at:0;Update2();
      if(current!=null)current.view.Focus();
    }
    void Open(){Start(target.SelectedIndex<servers.Count?servers[target.SelectedIndex]:null);}
    public void Start(Record r){
      string exe,args,label;
      if(r==null){exe=Path.Combine(Environment.SystemDirectory,@"WindowsPowerShell\v1.0\powershell.exe");args="-NoLogo";label="PowerShell";}
      else{exe=Ssh.Exe();args=Ssh.Shell(r);label=r.name;}
      Add(label,r,v=>v.Run(exe,args));
    }
    public void Demo(string label,string text){Add(label,null,v=>v.Show(text));}
    void Add(string label,Record r,Action<TerminalView> run){
      var v=new TerminalView{Bounds=host.ClientRectangle};v.Rescale(W.Factor);
      var s=new Session{view=v,label=label,record=r};
      host.Controls.Add(v);v.Bounds=host.ClientRectangle;
      try{run(v);}catch{host.Controls.Remove(v);v.Dispose();throw;}
      s.tab=UI.Button(tabs,label,0,0,140,()=>Select(s));s.tab.Font=UI.Font(9.8f,true,W.Factor);s.tab.AutoEllipsis=true;s.tab.Margin=new Padding(0,0,W.Px(6),0);
      s.tab.Size=new Size(W.Px(150),W.Px(32));v.StateChanged=Update2;
      sessions.Add(s);Select(s);
    }
    void Select(Session s){
      current=s;foreach(var x in sessions)x.view.Visible=x==s;
      Update2();if(s!=null){s.view.BringToFront();s.view.Focus();}
    }
    void Close(Session s){
      if(s.view.Alive&&s.record!=null&&MessageBox.Show(this,"Fermer la session « "+s.label+" » ? Un programme en cours dans cette session sera arrêté.","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)throw new OperationCanceledException();
      sessions.Remove(s);tabs.Controls.Remove(s.tab);host.Controls.Remove(s.view);s.tab.Dispose();s.view.Dispose();
      Select(sessions.LastOrDefault());
    }
    void Update2(){
      if(IsDisposed)return;
      hint.Visible=sessions.Count==0;close.Enabled=again.Enabled=commands.Enabled=current!=null;
      foreach(var s in sessions){s.tab.BackColor=s==current?UI.Select:UI.Btn;s.tab.ForeColor=UI.Ink;s.tab.Text=(s.view.Alive?"":"○  ")+s.label;}
    }
  }

  public sealed class SitesPage : Page {
    readonly DataGridView list;readonly LatencyChart chart;readonly Button check,open,edit,add;bool filling;
    public SitesPage(MainWindow w):base(w,"Sites","Page publique, temps de réponse et certificat, sans aucun identifiant."){
      check=UI.Button(this,"Vérifier maintenant",0,0,176,()=>Run(async delegate{check.Enabled=false;try{await W.CheckSites();}finally{check.Enabled=true;}Arrive();}),true);
      open=UI.Button(this,"Ouvrir",0,0,90,()=>{var r=Current();if(r!=null)MainWindow.OpenSite(r.web);});
      edit=UI.Button(this,"Modifier",0,0,96,()=>{var r=Current();if(r!=null){W.Edit(r);Arrive();}});
      add=UI.Button(this,"+  Site",0,0,90,()=>{W.Edit(null,"other");Arrive();});
      list=Table(this,new[]{"Site","Adresse","État","Réponse","Certificat"},new[]{26,34,18,11,11},new[]{130,150,110,86,96});
      chart=new LatencyChart();Controls.Add(chart);
      list.SelectionChanged+=delegate{if(!filling)Draw();};
      list.CellDoubleClick+=delegate(object o,DataGridViewCellEventArgs e){var r=Current();if(e.RowIndex>=0&&r!=null)try{MainWindow.OpenSite(r.web);}catch(Exception x){UI.Error(this,x);}};
    }
    Record Current(){return list.CurrentRow==null?null:(Record)list.CurrentRow.Tag;}
    void Draw(){var r=Current();chart.Set(r==null?"Temps de réponse":"Temps de réponse  ·  "+r.name,r==null?null:W.HistoryOf(r.id));}
    public override void Arrange(int w,int h){
      Put(check,28,86,176,36);Put(open,214,86,90,36);Put(edit,314,86,96,36);Put(add,w-28-90,86,90,36);
      int ch=Math.Max(150,(h-134-16)*42/100);Put(list,28,134,w-56,h-134-16-ch-14);Put(chart,28,h-16-ch,w-56,ch);
    }
    public override void Arrive(){
      var keep=Current();filling=true;list.Rows.Clear();
      foreach(var r in W.Records.Where(r=>r.type!="vps"&&r.web!="").OrderBy(r=>r.name)){
        var s=W.SiteOf(r.id);
        var row=list.Rows[list.Rows.Add(r.name,r.web,W.State(r)??"Non testé",s!=null&&s.ms>0?s.ms+" ms":"—",s!=null&&s.days.HasValue?s.days+" j":"—")];
        row.Tag=r;row.Cells[1].ToolTipText=r.web;if(W.IsAlert(r))row.Cells[2].Style.ForeColor=UI.Alert;else if(s!=null)row.Cells[2].Style.ForeColor=UI.Good;
        if(keep!=null&&keep.id==r.id)list.CurrentCell=row.Cells[0];
      }
      filling=false;Draw();
    }
  }
}
