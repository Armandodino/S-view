using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Threading.Tasks;

namespace SView {
  public sealed class Reading {
    public DateTime time=DateTime.UtcNow;
    public Metrics data;
    public static void Interval(Metrics old,Metrics next){
      if(old==null||next==null||old.stamp<=0)return;
      double dt=next.stamp-old.stamp;
      if(dt<1||dt>150||next.received<old.received||next.sent<old.sent||next.lost<old.lost)return;
      next.rx=(long)Math.Round((next.received-old.received)/dt);
      next.tx=(long)Math.Round((next.sent-old.sent)/dt);
      next.errors=next.lost-old.lost;
    }
    public static string Status(Metrics m){
      if(m==null)return "Relevé indisponible";
      var issues=new List<string>();
      if(m.cpu>=90)issues.Add("CPU élevé");
      if(m.ram>=90)issues.Add("mémoire élevée");
      if(m.disk>=90)issues.Add("disque presque plein");
      if(m.errors>0)issues.Add("erreurs ou pertes réseau");
      if(m.files.Any(s=>s!="ok"))issues.Add("fichiers à vérifier");
      return issues.Count==0?"Aucun seuil dépassé":string.Join("  ·  ",issues);
    }
    public static string Rate(double n){
      if(n>=1000000000)return (n/1000000000).ToString("0.##")+" Go/s";
      if(n>=1000000)return (n/1000000).ToString("0.##")+" Mo/s";
      if(n>=1000)return (n/1000).ToString("0.#")+" ko/s";
      return n.ToString("0")+" o/s";
    }
  }
  public class Trend : Control {
    readonly List<Reading> history;
    readonly bool traffic;
    public Trend(List<Reading> points,bool network){
      history=points;traffic=network;DoubleBuffered=true;BackColor=UI.Panel;Font=UI.Font(9.6f);
    }
    protected override void OnPaint(PaintEventArgs e){
      base.OnPaint(e);
      var g=e.Graphics;
      g.SmoothingMode=SmoothingMode.AntiAlias;
      float u=Width/400f;
      int left=(int)(16*u),right=Width-left,top=(int)(75*u),bottom=Height-(int)(33*u);
      var colors=new[]{Color.FromArgb(137,203,227),Color.FromArgb(161,211,172),UI.Alert};
      var valid=history.Where(p=>p.data!=null).ToArray();
      var m=history.Count==0?null:history.Last().data;
      double max=traffic?Math.Max(1,valid.Select(p=>(double)Math.Max(p.data.rx,p.data.tx)).DefaultIfEmpty(0).Max()):100;
      using(var heading=UI.Font(11,true,u))
        TextRenderer.DrawText(g,traffic?"Trafic réseau":"Ressources",heading,new Point(left,(int)(11*u)),UI.Ink);
      string scale=traffic?(valid.Length==0?"":"Max. "+Reading.Rate(max)):"0 – 100 %";
      TextRenderer.DrawText(g,scale,Font,new Rectangle(left,(int)(12*u),right-left,(int)(20*u)),UI.Soft,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
      using(var lines=new Pen(Color.FromArgb(68,68,68))){
        for(int i=0;i<=4;i++){float y=top+(bottom-top)*i/4f;g.DrawLine(lines,left,y,right,y);}
      }
      string[] labels=traffic?new[]{"Reçu","Émis"}:new[]{"CPU","RAM","Disque"};
      double range=history.Count<2?1:Math.Max(1,(history.Last().time-history[0].time).TotalSeconds);
      for(int i=0;i<labels.Length;i++){
        Func<Metrics,double> value=x=>traffic?(i==0?x.rx:x.tx):(i==0?x.cpu:i==1?x.ram:x.disk);
        string number=m==null?"—":traffic?Reading.Rate(value(m)):value(m)+" %";
        TextRenderer.DrawText(g,labels[i]+"  "+number,Font,new Point(left+(right-left)*i/labels.Length,(int)(42*u)),colors[i]);
        PointF? prev=null;
        using(var pen=new Pen(colors[i],Math.Max(1.5f,u*1.8f)))
        using(var dot=new SolidBrush(colors[i])){
          foreach(var p in history){
            if(p.data==null){prev=null;continue;}
            float x=left+(right-left)*(float)((p.time-history[0].time).TotalSeconds/range);
            float y=bottom-(bottom-top)*(float)(value(p.data)/max);
            if(prev.HasValue)g.DrawLine(pen,prev.Value,new PointF(x,y));
            g.FillEllipse(dot,x-2*u,y-2*u,4*u,4*u);prev=new PointF(x,y);
          }
        }
      }
      if(valid.Length<2){
        TextRenderer.DrawText(g,valid.Length==0?"En attente du premier relevé":"Courbe dès le deuxième relevé",Font,
          new Rectangle(left,top,right-left,bottom-top),UI.Soft,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter);
      }else{
        var r=new Rectangle(left,bottom+(int)(6*u),right-left,(int)(23*u));
        TextRenderer.DrawText(g,history[0].time.ToLocalTime().ToString("HH:mm:ss"),Font,r,UI.Soft,TextFormatFlags.Left);
        TextRenderer.DrawText(g,history.Last().time.ToLocalTime().ToString("HH:mm:ss"),Font,r,UI.Soft,TextFormatFlags.Right);
      }
    }
  }
  public class Dashboard : ScaledForm {
    readonly Timer poll=new Timer{Interval=10000};
    bool busy,closed;
    public Dashboard(Record server,List<Reading> history,Func<Task> read,Action configure){
      UI.Window(this,"Supervision SSH — S-view",864,606);
      FormBorderStyle=FormBorderStyle.FixedDialog;MaximizeBox=false;MinimizeBox=false;
      UI.Label(this,server.name,24,12,500,38,16,true);
      UI.Label(this,(server.provider==""?"":server.provider+"   ·   ")+server.host+"   ·   Linux / SSH",25,51,516,26,10,false);
      var state=UI.Label(this,"",24,83,816,44,10.5f,true);
      var net=new Trend(history,true){Bounds=new Rectangle(24,135,400,217)};
      var resources=new Trend(history,false){Bounds=new Rectangle(440,135,400,217)};
      Controls.Add(net);Controls.Add(resources);
      Describe(net,"Moyenne entre deux relevés, toutes interfaces hors boucle locale. Les interfaces virtuelles peuvent compter certains octets plusieurs fois.");
      Describe(resources,"Processeur, mémoire vive et espace du disque racine. Alerte à partir de 90 %.");
      var info=UI.Label(this,"",24,359,816,32,10,false);
      var title=UI.Label(this,"Fichiers attendus",24,400,540,34,11,true);
      var files=new ListBox{Bounds=new Rectangle(24,446,816,92),BackColor=UI.Panel,ForeColor=UI.Ink,BorderStyle=BorderStyle.FixedSingle,HorizontalScrollbar=true,IntegralHeight=false,Font=UI.Font(10)};
      Controls.Add(files);
      var choose=UI.Button(this,"Choisir les fichiers",660,400,180,delegate{if(!busy){bool on=poll.Enabled;poll.Stop();try{configure();}finally{poll.Enabled=on;}RefreshData();}});
      UI.Label(this,"Relevé toutes les 10 s dans cette fenêtre   ·   Historique de session",24,550,624,36,9.5f,false);
      CancelButton=UI.Button(this,"Fermer",710,550,130,Close);
      Button refresh=null,pause=null;
      Action paint=delegate{
        var last=history.LastOrDefault();
        var m=last==null?null:last.data;
        var names=Ssh.Paths(server.files);
        state.Text=last==null?"En attente de connexion":last.time.ToLocalTime().ToString("HH:mm:ss")+"   ·   "+Reading.Status(m);
        state.ForeColor=m==null||Reading.Status(m)!="Aucun seuil dépassé"?UI.Alert:UI.Ink;
        info.Text=m==null?"Les mesures manquantes ne sont pas comptées comme des zéros.":"Charge 1 min   "+m.load.ToString("0.00")+"      ·      En service   "+(m.uptime/86400)+" j "+(m.uptime/3600%24)+" h      ·      Erreurs et pertes   "+m.errors;
        files.Items.Clear();
        title.Text="Fichiers attendus"+(names.Length==0?"":m==null?"   ·   En attente":"   ·   "+m.files.Count(x=>x=="ok")+" / "+names.Length+" conformes");
        if(names.Length==0)files.Items.Add("Aucun chemin configuré. Cliquez sur « Choisir les fichiers » pour démarrer.");
        for(int i=0;i<names.Length;i++){
          string s=m==null||i>=m.files.Length?"wait":m.files[i];
          if(names[i].StartsWith("/run/sview/",StringComparison.Ordinal)){
            // Témoins écrits par la vérification des plateformes installée sur le serveur.
            files.Items.Add((s=="ok"?"Tout va bien":s=="wait"?"Non vérifié":"À vérifier")+"    ·    "+names[i].Substring(11).Replace("-en-ligne","  ·  site en ligne").Replace("-certificat","  ·  certificat"));
            continue;
          }
          files.Items.Add((s=="ok"?"Présent et non vide":s=="type"?"Pas un fichier":s=="denied"?"Lecture refusée":s=="empty"?"Fichier vide":s=="absent"?"Absent ou inaccessible":"Non vérifié")+"    ·    "+names[i]);
        }
        net.Invalidate();resources.Invalidate();
      };
      refresh=UI.Button(this,"Actualiser",550,24,135,RefreshData);
      pause=UI.Button(this,"Pause",696,24,144,delegate{poll.Enabled=!poll.Enabled;pause.Text=poll.Enabled?"Pause":"Reprendre";});
      sampler=async delegate{
        if(busy||closed||read==null)return;
        busy=true;choose.Enabled=refresh.Enabled=false;state.Text="Lecture des compteurs Linux…";
        try{await read();}
        finally{busy=false;if(!closed&&!IsDisposed){choose.Enabled=refresh.Enabled=true;paint();}}
      };
      paint();
      Shown+=delegate{if(read!=null){poll.Start();RefreshData();}};
      poll.Tick+=delegate{RefreshData();};
      FormClosed+=delegate{closed=true;poll.Dispose();};
    }
    readonly Func<Task> sampler;
    async void RefreshData(){await sampler();}
  }
}
