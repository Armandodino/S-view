using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Forms;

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
  public class Trend : Control,ISelfScaled {
    List<Reading> history;
    public List<Reading> Points{set{history=value;Invalidate();}}
    public void Rescale(float f){Font=UI.Font(9.6f,false,f);}
    readonly bool traffic;
    public string Title="";
    public Trend(List<Reading> points,bool network){
      history=points;traffic=network;DoubleBuffered=true;ResizeRedraw=true;BackColor=UI.Panel;Font=UI.Font(9.6f);
    }
    protected override void OnPaint(PaintEventArgs e){
      base.OnPaint(e);
      var g=e.Graphics;
      g.Clear(Draw.Behind(this));
      Draw.Card(g,ClientRectangle,20*Math.Max(.6f,Math.Min(Width/400f,Height/200f)),UI.Panel,UI.Line);
      float u=Math.Max(.6f,Math.Min(Width/400f,Height/200f));
      int left=(int)(16*u),right=Width-left,top=(int)(75*u),bottom=Height-(int)(33*u);
      var colors=new[]{UI.Good,UI.Blue,UI.Soft};
      var valid=history.Where(p=>p.data!=null).ToArray();
      var m=history.Count==0?null:history.Last().data;
      double max=traffic?Math.Max(1,valid.Select(p=>(double)Math.Max(p.data.rx,p.data.tx)).DefaultIfEmpty(0).Max()):100;
      using(var heading=UI.Font(11,true,u))
        TextRenderer.DrawText(g,(traffic?"Trafic réseau":"Ressources")+(Title==""?"":"  ·  "+Title),heading,new Point(left,(int)(11*u)),UI.Ink);
      string scale=traffic?(valid.Length==0?"":"Max. "+Reading.Rate(max)):"0 – 100 %";
      TextRenderer.DrawText(g,scale,Font,new Rectangle(left,(int)(12*u),right-left,(int)(20*u)),UI.Soft,TextFormatFlags.Right|TextFormatFlags.VerticalCenter);
      using(var lines=new Pen(UI.Line)){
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
            prev=new PointF(x,y);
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
}
