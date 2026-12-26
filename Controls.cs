using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

namespace SView {
  // Contrôles dessinés avec la palette en cours : le contraste ne dépend ni de Windows ni du thème précédent.
  public static class Draw {
    public static GraphicsPath Round(RectangleF r,float radius){
      var p=new GraphicsPath();float d=Math.Max(1,Math.Min(radius*2,Math.Min(r.Width,r.Height)));
      p.AddArc(r.X,r.Y,d,d,180,90);p.AddArc(r.Right-d,r.Y,d,d,270,90);p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.X,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
    }
    public static void Card(Graphics g,RectangleF r,float radius,Color fill,Color line){
      g.SmoothingMode=SmoothingMode.AntiAlias;
      using(var p=Round(new RectangleF(r.X+.5f,r.Y+.5f,r.Width-1.5f,r.Height-1.5f),radius))using(var b=new SolidBrush(fill))using(var l=new Pen(line)){g.FillPath(b,p);g.DrawPath(l,p);}
    }
    public static void Ring(Graphics g,RectangleF r,double part,Color color,float width){
      g.SmoothingMode=SmoothingMode.AntiAlias;r.Inflate(-width/2,-width/2);
      using(var t=new Pen(UI.Track,width))g.DrawEllipse(t,r);
      if(part>0)using(var p=new Pen(color,width){StartCap=LineCap.Round,EndCap=LineCap.Round})g.DrawArc(p,r.X,r.Y,r.Width,r.Height,-90,(float)Math.Max(2,Math.Min(360,part*360)));
    }
    public static Color Mix(Color a,Color b,double t){return Color.FromArgb((int)(a.R+(b.R-a.R)*t),(int)(a.G+(b.G-a.G)*t),(int)(a.B+(b.B-a.B)*t));}
    static double Light(Color c){Func<int,double> f=v=>{double x=v/255.0;return x<=.03928?x/12.92:Math.Pow((x+.055)/1.055,2.4);};return .2126*f(c.R)+.7152*f(c.G)+.0722*f(c.B);}
    public static double Contrast(Color a,Color b){double x=Light(a),y=Light(b);return (Math.Max(x,y)+.05)/(Math.Min(x,y)+.05);}
    public static Color Behind(Control c){return c.Parent==null?UI.Bg:c.Parent.BackColor;}
    // Pictogrammes dessinés sur une grille de 18 × 18.
    public static void Icon(Graphics g,Color color,int n,float x,float y,float u){
      g.SmoothingMode=SmoothingMode.AntiAlias;
      using(var p=new Pen(color,1.6f*u){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round}){
        Func<float,float,PointF> a=(i,j)=>new PointF(x+i*u,y+j*u);
        Action<float,float,float,float> box=(i,j,w,h)=>{using(var q=Round(new RectangleF(x+i*u,y+j*u,w*u,h*u),1.8f*u))g.DrawPath(p,q);};
        if(n==0){g.DrawLines(p,new[]{a(1,9),a(9,2),a(17,9)});g.DrawLines(p,new[]{a(3.5f,8),a(3.5f,16),a(14.5f,16),a(14.5f,8)});}
        else if(n==1){box(2,2,14,5.5f);box(2,10.5f,14,5.5f);g.DrawLine(p,a(5,4.8f),a(6,4.8f));g.DrawLine(p,a(5,13.3f),a(6,13.3f));}
        else if(n==2){box(1.5f,2.5f,15,13);g.DrawLines(p,new[]{a(4.5f,6.5f),a(7.5f,9),a(4.5f,11.5f)});g.DrawLine(p,a(9.5f,12),a(13,12));}
        else if(n==3){using(var c=new GraphicsPath()){c.AddArc(x+1*u,y+7*u,8*u,8*u,90,170);c.AddArc(x+4.5f*u,y+2.5f*u,8.5f*u,8.5f*u,190,150);c.AddArc(x+10*u,y+7*u,7*u,8*u,280,170);c.CloseFigure();g.DrawPath(p,c);}}
        else if(n==4){g.DrawEllipse(p,x+1.5f*u,y+1.5f*u,15*u,15*u);g.DrawEllipse(p,x+5.8f*u,y+1.5f*u,6.4f*u,15*u);g.DrawLine(p,a(1.5f,9),a(16.5f,9));}
        else if(n==5){box(2,3.5f,14,12.5f);g.DrawLine(p,a(2,7.5f),a(16,7.5f));g.DrawLine(p,a(6,1.5f),a(6,4.5f));g.DrawLine(p,a(12,1.5f),a(12,4.5f));}
        else if(n==7){box(3.5f,8,11,8.2f);g.DrawArc(p,x+5.6f*u,y+1.6f*u,6.8f*u,8*u,180,180);g.DrawLine(p,a(5.6f,5.6f),a(5.6f,8));g.DrawLine(p,a(12.4f,5.6f),a(12.4f,8));g.DrawLine(p,a(9,11.2f),a(9,13));}
        else{float[] at={11.5f,6,12.5f};for(int i=0;i<3;i++){float j=4+i*5;g.DrawLine(p,a(1.5f,j),a(16.5f,j));using(var b=new SolidBrush(color))g.FillEllipse(b,x+(at[i]-2.2f)*u,y+(j-2.2f)*u,4.4f*u,4.4f*u);}}
      }
    }
  }
  public sealed class RoundButton : Button {
    bool over,down,active;
    public readonly bool Primary;
    /// Élément choisi parmi plusieurs, par exemple une session de terminal.
    public bool Active{get{return active;}set{active=value;Invalidate();}}
    public RoundButton(bool primary){Primary=primary;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);FlatStyle=FlatStyle.Flat;FlatAppearance.BorderSize=0;UseMnemonic=false;Cursor=Cursors.Hand;}
    public static void Colors(bool strong,bool enabled,bool over,bool down,out Color back,out Color ink){
      back=strong?(over||down?UI.PrimaryHover:UI.Accent):down?UI.BtnLine:over?UI.BtnHover:UI.Btn;ink=strong?UI.OnAccent:UI.Ink;
      if(!enabled){back=UI.Btn;ink=Draw.Mix(UI.Soft,UI.Btn,.06);}
    }
    protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
    protected override void OnMouseLeave(EventArgs e){over=down=false;base.OnMouseLeave(e);Invalidate();}
    protected override void OnMouseDown(MouseEventArgs e){down=true;base.OnMouseDown(e);Invalidate();}
    protected override void OnMouseUp(MouseEventArgs e){down=false;base.OnMouseUp(e);Invalidate();}
    protected override void OnEnabledChanged(EventArgs e){over=down=false;base.OnEnabledChanged(e);Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(Draw.Behind(this));g.SmoothingMode=SmoothingMode.AntiAlias;
      Color back,ink;Colors(Primary||active,Enabled,over,down,out back,out ink);
      float r=Height*.36f;int press=down?1:0;
      using(var p=Draw.Round(new RectangleF(press,press,Width-1-2*press,Height-1-2*press),r))using(var b=new SolidBrush(back))g.FillPath(b,p);
      if(Focused&&ShowFocusCues)using(var p=Draw.Round(new RectangleF(2,2,Width-5,Height-5),r-2))using(var l=new Pen(ink,1.4f))g.DrawPath(l,p);
      TextRenderer.DrawText(g,Text,Font,ClientRectangle,ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
    }
  }
  public sealed class Toggle : CheckBox {
    public Toggle(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Hand;UseMnemonic=false;}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(Draw.Behind(this));g.SmoothingMode=SmoothingMode.AntiAlias;
      float h=Font.Size*1.5f,w=h*1.75f,y=(Height-h)/2f,k=h-6;bool on=Checked&&Enabled;
      using(var p=Draw.Round(new RectangleF(1,y,w,h),h/2))using(var b=new SolidBrush(on?UI.Accent:UI.BtnHover))g.FillPath(b,p);
      using(var b=new SolidBrush(on?UI.OnAccent:UI.Soft))g.FillEllipse(b,Checked?1+w-k-3:4,y+3,k,k);
      if(Focused&&ShowFocusCues)using(var p=Draw.Round(new RectangleF(0,y-1.5f,w+2,h+3),h/2))using(var l=new Pen(UI.Ink))g.DrawPath(l,p);
      int x=(int)(w+10);
      TextRenderer.DrawText(g,Text,Font,new Rectangle(x,0,Width-x,Height),Enabled?UI.Ink:UI.Soft,TextFormatFlags.VerticalCenter|TextFormatFlags.Left|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
    }
  }
  // Barre de défilement fine du terminal.
  public sealed class Slider : Control {
    int value,page=1,total=1,grab;bool over,drag;public Action<int> Moved;
    public Slider(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Cursor=Cursors.Default;TabStop=false;}
    public void Set(int v,int p,int t){if(v==value&&p==page&&t==total)return;value=v;page=p;total=Math.Max(1,t);Invalidate();}
    int Size1{get{return Math.Max(28,(int)((long)Height*page/total));}}
    int Top1{get{int max=total-page;return max<=0?0:(int)((long)(Height-Size1)*value/max);}}
    void Go(int y){int free=Height-Size1,max=total-page;if(free<=0||max<=0)return;int v=Math.Max(0,Math.Min(max,(int)((long)(y-grab)*max/free)));if(Moved!=null)Moved(v);}
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnMouseDown(MouseEventArgs e){base.OnMouseDown(e);if(e.Button!=MouseButtons.Left)return;drag=true;grab=e.Y>=Top1&&e.Y<Top1+Size1?e.Y-Top1:Size1/2;Go(e.Y);}
    protected override void OnMouseMove(MouseEventArgs e){base.OnMouseMove(e);if(drag)Go(e.Y);}
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);drag=false;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(Draw.Behind(this));if(total<=page)return;g.SmoothingMode=SmoothingMode.AntiAlias;
      float w=over||drag?8:5;using(var b=new SolidBrush(over||drag?UI.Soft:UI.BtnLine))using(var p=Draw.Round(new RectangleF(Width-w-2,Top1,w,Size1-1),w/2))g.FillPath(b,p);
    }
  }
  public sealed class Picker : ComboBox {
    bool over;
    public Picker(){DropDownStyle=ComboBoxStyle.DropDownList;FlatStyle=FlatStyle.Flat;DrawMode=DrawMode.OwnerDrawFixed;Cursor=Cursors.Hand;}
    protected override void OnMouseEnter(EventArgs e){over=true;base.OnMouseEnter(e);Invalidate();}
    protected override void OnMouseLeave(EventArgs e){over=false;base.OnMouseLeave(e);Invalidate();}
    protected override void OnDrawItem(DrawItemEventArgs e){
      if(e.Index<0)return;
      using(var b=new SolidBrush((e.State&DrawItemState.Selected)!=0?UI.Select:UI.Btn))e.Graphics.FillRectangle(b,e.Bounds);
      var r=e.Bounds;r.X+=8;r.Width-=10;
      TextRenderer.DrawText(e.Graphics,Convert.ToString(Items[e.Index]),Font,r,UI.Ink,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
    }
    protected override void WndProc(ref Message m){
      base.WndProc(ref m);
      if(m.Msg!=0xF||IsDisposed||Width<8||Height<8)return;
      using(var front=Graphics.FromHwnd(Handle))using(var buffer=BufferedGraphicsManager.Current.Allocate(front,ClientRectangle)){
        var g=buffer.Graphics;g.Clear(Draw.Behind(this));g.SmoothingMode=SmoothingMode.AntiAlias;
        using(var p=Draw.Round(new RectangleF(0,0,Width-1,Height-1),Height*.36f))using(var b=new SolidBrush(over&&Enabled?UI.BtnHover:UI.Btn)){g.FillPath(b,p);if(Focused)using(var l=new Pen(UI.Accent,1.4f))g.DrawPath(l,p);}
        Color ink=Enabled?UI.Ink:Draw.Mix(UI.Soft,UI.Btn,.06);float u=Height/32f;
        TextRenderer.DrawText(g,SelectedIndex<0?"":Convert.ToString(Items[SelectedIndex]),Font,new Rectangle((int)(12*u),0,Width-(int)(42*u),Height),ink,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        float x=Width-20*u,y=Height/2f-2*u;
        using(var l=new Pen(ink,1.7f*u){StartCap=LineCap.Round,EndCap=LineCap.Round,LineJoin=LineJoin.Round})g.DrawLines(l,new[]{new PointF(x-4.5f*u,y),new PointF(x,y+4.5f*u),new PointF(x+4.5f*u,y)});
        buffer.Render(front);
      }
    }
  }
  // Bouton de la barre du bas : le pictogramme grossit doucement sous le pointeur.
  public sealed class NavButton : Control {
    readonly int icon;bool over,selected;float grow;readonly Timer anim=new Timer{Interval=15};
    public bool Selected{get{return selected;}set{selected=value;Invalidate();}}
    public NavButton(string text,int icon,Action go){
      Text=text;this.icon=icon;Cursor=Cursors.Hand;TabStop=true;AccessibleRole=AccessibleRole.PushButton;AccessibleName=text;BackColor=UI.Panel;
      SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
      Click+=delegate{go();};
      anim.Tick+=delegate{float to=over?1:0;grow+=(to-grow)*.35f;if(Math.Abs(to-grow)<.03f){grow=to;anim.Stop();}Invalidate();};
      Disposed+=delegate{anim.Dispose();};
    }
    protected override void OnMouseEnter(EventArgs e){over=true;anim.Start();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;anim.Start();base.OnMouseLeave(e);}
    protected override void OnKeyDown(KeyEventArgs e){if(e.KeyCode==Keys.Enter||e.KeyCode==Keys.Space){e.Handled=true;OnClick(EventArgs.Empty);}base.OnKeyDown(e);}
    protected override void OnGotFocus(EventArgs e){Invalidate();base.OnGotFocus(e);}
    protected override void OnLostFocus(EventArgs e){Invalidate();base.OnLostFocus(e);}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(UI.Panel);g.SmoothingMode=SmoothingMode.AntiAlias;float u=Height/54f;
      if(selected||over)using(var b=new SolidBrush(selected?UI.Accent:UI.Btn))using(var p=Draw.Round(new RectangleF(1,1,Width-3,Height-3),15*u))g.FillPath(b,p);
      if(Focused&&ShowFocusCues)using(var l=new Pen(selected?UI.OnAccent:UI.Ink))using(var p=Draw.Round(new RectangleF(3,3,Width-7,Height-7),13*u))g.DrawPath(l,p);
      Color ink=selected?UI.OnAccent:over?UI.Ink:UI.Soft;
      float k=u*(1.05f+.17f*grow);Draw.Icon(g,ink,icon,Width/2f-9*k,17.5f*u-9*k,k);
      TextRenderer.DrawText(g,Text,Font,new Rectangle(0,(int)(31*u),Width,(int)(19*u)),ink,TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
    }
  }
  // Îlot de la barre du bas : une jauge et une valeur, comme sur une barre des tâches.
  public sealed class Island : Control,ISelfScaled {
    float f=1;double part=-1;string value="—";bool alert,over;
    readonly int icon;
    public Island(string name,Action go,int icon=-1){this.icon=icon;Text=name;AccessibleName=name;Cursor=Cursors.Hand;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Click+=delegate{go();};}
    public void Rescale(float factor){f=factor;Invalidate();}
    public void Set(string v,double p,bool bad){if(v==value&&p==part&&bad==alert)return;value=v;part=p;alert=bad;AccessibleDescription=v;Invalidate();}
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(Draw.Behind(this));Draw.Card(g,ClientRectangle,Height/2f,over?UI.Btn:UI.Panel,UI.Line);
      if(icon>=0){Draw.Icon(g,over?UI.Ink:UI.Soft,icon,Width/2f-9*f,Height/2f-9.5f*f,f);return;}
      float x=15*f;
      if(part>=0){float d=24*f;Draw.Ring(g,new RectangleF(x-3*f,(Height-d)/2f,d,d),part,alert?UI.Alert:UI.Accent,3.4f*f);x+=28*f;}
      var t=TextFormatFlags.VerticalCenter|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
      using(var b=UI.Font(10.4f,true,f))using(var s=UI.Font(9.2f,false,f)){
        int w=TextRenderer.MeasureText(g,value,b,Size.Empty,t).Width;
        TextRenderer.DrawText(g,value,b,new Rectangle((int)x,0,Width,Height),alert?UI.Alert:UI.Ink,t);
        TextRenderer.DrawText(g,Text,s,new Rectangle((int)(x+w+6*f),0,Math.Max(1,Width-(int)(x+w+12*f)),Height),UI.Soft,t|TextFormatFlags.EndEllipsis);
      }
    }
  }
  // Carte d'accueil : pastille, titre, valeur et précision.
  public sealed class Tile : Control,ISelfScaled {
    readonly int icon;string value="—",note="";bool alert,over;float f=1;
    public Tile(string title,int icon,Action go){Text=title;this.icon=icon;AccessibleName=title;Cursor=Cursors.Hand;SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);Click+=delegate{go();};}
    public void Rescale(float factor){f=factor;Invalidate();}
    public void Set(string v,string n,bool bad){value=v;note=n;alert=bad;AccessibleDescription=v+". "+n;Invalidate();}
    protected override void OnMouseEnter(EventArgs e){over=true;Invalidate();base.OnMouseEnter(e);}
    protected override void OnMouseLeave(EventArgs e){over=false;Invalidate();base.OnMouseLeave(e);}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(Draw.Behind(this));Draw.Card(g,ClientRectangle,20*f,over?UI.Btn:UI.Panel,UI.Line);
      float d=42*f,y=16*f;
      using(var b=new SolidBrush(alert?UI.Alert:UI.Accent))g.FillEllipse(b,16*f,y,d,d);
      Draw.Icon(g,alert?UI.OnAlert:UI.OnAccent,icon,16*f+d/2-9.5f*f,y+d/2-9.5f*f,1.05f*f);
      int x=(int)(70*f),w=Width-x-(int)(12*f);var t=TextFormatFlags.EndEllipsis|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
      using(var a=UI.Font(9.6f,false,f))using(var b=UI.Font(16.5f,true,f)){
        TextRenderer.DrawText(g,Text,a,new Rectangle(x,(int)(13*f),w,(int)(19*f)),UI.Soft,t);
        TextRenderer.DrawText(g,value,b,new Rectangle(x,(int)(31*f),w,(int)(32*f)),UI.Ink,t);
        TextRenderer.DrawText(g,note,a,new Rectangle((int)(18*f),(int)(71*f),Width-(int)(30*f),(int)(20*f)),alert?UI.Alert:UI.Soft,t);
      }
    }
  }
  // Trois anneaux : processeur, mémoire et disque du serveur affiché.
  public sealed class Rings : Control,ISelfScaled {
    float f=1;Metrics m;
    public Rings(){SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.ResizeRedraw,true);}
    public void Rescale(float factor){f=factor;Invalidate();}
    public void Set(string title,Metrics data){Text=title;m=data;Invalidate();}
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(Draw.Behind(this));Draw.Card(g,ClientRectangle,20*f,UI.Panel,UI.Line);
      var c=TextFormatFlags.HorizontalCenter|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix|TextFormatFlags.NoPadding|TextFormatFlags.SingleLine;
      using(var h=UI.Font(11,true,f))TextRenderer.DrawText(g,Text,h,new Rectangle((int)(18*f),(int)(12*f),Width-(int)(36*f),(int)(24*f)),UI.Ink,TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis|TextFormatFlags.NoPadding);
      float w=Width/3f,d=Math.Min(w-24*f,Height-78*f);
      if(d<20)return;
      for(int i=0;i<3;i++){
        int v=m==null?0:i==0?m.cpu:i==1?m.ram:m.disk;float x=w*i+(w-d)/2,y=42*f;
        Draw.Ring(g,new RectangleF(x,y,d,d),v/100.0,v>=90?UI.Alert:UI.Accent,Math.Max(3.5f*f,d*.09f));
        using(var b=UI.Font(Math.Max(8,Math.Min(18,d/f*.16f)),true,f))TextRenderer.DrawText(g,m==null?"—":v+" %",b,new Rectangle((int)x,(int)y,(int)d,(int)d),UI.Ink,c);
        using(var s=UI.Font(9.8f,false,f))TextRenderer.DrawText(g,i==0?"Processeur":i==1?"Mémoire":"Disque",s,new Rectangle((int)(w*i),(int)(y+d+5*f),(int)w,(int)(22*f)),UI.Soft,c);
      }
    }
  }
}
