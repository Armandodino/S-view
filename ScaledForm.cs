using System;
using System.Drawing;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace SView {
  // Les mesures sont exprimées en pixels logiques à 96 ppp. Chaque changement
  // d'écran repart du même modèle, sans multiplier les arrondis successifs.
  public class ScaledForm : Form {
    [DllImport("user32.dll")] static extern uint GetDpiForWindow(IntPtr hwnd);
    sealed class Item {
      public Control Control;
      public Rectangle Box;
      public float Points;
      public bool Bold;
    }
    readonly List<Item> design=new List<Item>();
    Size initial;
    bool loaded,changing;
    public float Factor=1;
    public int Px(float value){return (int)Math.Round(value*Factor);}
    public void Place(Control c,int x,int y,int w,int h){
      var r=Rectangle.FromLTRB(Px(x),Px(y),Px(x+w),Px(y+h));
      var t=c as TextBox;
      if(t!=null&&!t.Multiline){r.Height=Px(34);Frame(c,r);c.SetBounds(r.X+Px(11),r.Y+(r.Height-c.PreferredSize.Height)/2,r.Width-Px(22),c.PreferredSize.Height);return;}
      if(t!=null||c is DataGridView||c.Name=="cadre"){int m=Px(t!=null||c.Name=="cadre"?10:7);Frame(c,r);r.Inflate(-m,-m);}
      c.Bounds=r;
    }
    // Cadres arrondis dessinés autour des champs, des tableaux et des panneaux.
    readonly Dictionary<Control,Rectangle> frames=new Dictionary<Control,Rectangle>();
    readonly HashSet<Control> framed=new HashSet<Control>();
    void Frame(Control c,Rectangle r){
      Rectangle old;bool known=frames.TryGetValue(c,out old);
      frames[c]=r;var p=c.Parent;
      if(!known){
        c.VisibleChanged+=delegate{if(c.Parent!=null)c.Parent.Invalidate(frames[c]);};
        if(c is TextBox){c.GotFocus+=delegate{if(c.Parent!=null)c.Parent.Invalidate(frames[c]);};c.LostFocus+=delegate{if(c.Parent!=null)c.Parent.Invalidate(frames[c]);};}
      }else if(old!=r)p.Invalidate(old);
      if(old!=r)p.Invalidate(r);
      if(framed.Add(p))p.Paint+=delegate(object o,PaintEventArgs e){
        foreach(Control x in p.Controls){
          Rectangle at;if(!x.Visible||!frames.TryGetValue(x,out at)||!e.ClipRectangle.IntersectsWith(at))continue;
          bool field=x is TextBox;
          Draw.Card(e.Graphics,at,field&&!((TextBox)x).Multiline?at.Height*.36f:Px(18),x.BackColor.ToArgb()==UI.Term.ToArgb()?UI.Term:field?x.BackColor:UI.Panel,field&&x.Focused?UI.Accent:UI.Line);
        }
      };
    }
    public void Describe(Control c,string description){
      c.AccessibleDescription=description;
      Tips.SetToolTip(c,description);
    }
    public readonly ToolTip Tips=new ToolTip {InitialDelay=420,ReshowDelay=150,AutoPopDelay=16000,ShowAlways=true};
    public ScaledForm(){
      AutoScaleMode=AutoScaleMode.None;
      Disposed+=delegate {Tips.Dispose();};
    }
    void Collect(Control parent){
      foreach(Control c in parent.Controls){
        design.Add(new Item{Control=c,Box=c.Bounds,Points=c.Font.Size*.75f,Bold=c.Font.Name.IndexOf("Semibold",StringComparison.OrdinalIgnoreCase)>=0});
        if(c is Panel)Collect(c);
      }
    }
    protected override void OnLoad(EventArgs e){
      initial=ClientSize;
      Collect(this);
      float factor=1;
      try {factor=GetDpiForWindow(Handle)/96f;}
      catch(EntryPointNotFoundException){using(var g=CreateGraphics())factor=g.DpiX/96f;}
      loaded=true;
      Fit(factor,Screen.FromControl(this).WorkingArea,true);
      base.OnLoad(e);
    }
    public void Fit(float requested,Rectangle area,bool center){
      if(changing || !loaded)return;
      changing=true;
      SuspendLayout();
      try {
        bool main=this is MainWindow;
        int frameW=Width-ClientSize.Width,frameH=Height-ClientSize.Height;
        int fullW=area.Width-frameW-16,fullH=area.Height-frameH-16;
        float max=Math.Min(fullW/(main?940f:initial.Width),fullH/(main?560f:initial.Height));
        Factor=Math.Max(.8f,Math.Min(requested,max));
        MinimumSize=Size.Empty;
        if(WindowState==FormWindowState.Normal){
          if(center||!main)Size=SizeFromClientSize(new Size(Math.Min(Px(initial.Width),fullW),Math.Min(Px(initial.Height),fullH)));
          else ClientSize=new Size(Math.Min(ClientSize.Width,fullW),Math.Min(ClientSize.Height,fullH));
          if(center){
            var owner=Owner;
            Rectangle target=owner==null?area:owner.Bounds;
            Left=Math.Max(area.Left,Math.Min(area.Right-Width,target.Left+(target.Width-Width)/2));
            Top=Math.Max(area.Top,Math.Min(area.Bottom-Height,target.Top+(target.Height-Height)/2));
          }
        }
        float actual=Math.Min(ClientSize.Width/(main?940f:initial.Width),ClientSize.Height/(main?560f:initial.Height));
        Factor=Math.Max(.75f,Math.Min(Factor,actual));
        if(main)MinimumSize=SizeFromClientSize(new Size(Px(940),Px(560)));
        Font=UI.Font(10,false,Factor);
        foreach(Item i in design) {
          Control c=i.Control;
          var box=i.Box;
          if(c is ISelfScaled){((ISelfScaled)c).Rescale(Factor);Place(c,box.X,box.Y,box.Width,box.Height);continue;}
          c.Font=UI.Font(i.Points,i.Bold,Factor);
          Place(c,box.X,box.Y,box.Width,box.Height);
          if(c is ComboBox)((ComboBox)c).ItemHeight=Px(26);
          var grid=c as DataGridView;
          if(grid==null)continue;
          grid.Font=UI.Font(10.2f,false,Factor);
          grid.ColumnHeadersHeight=Px(40);
          grid.ColumnHeadersDefaultCellStyle.Font=UI.Font(9.6f,true,Factor);
          grid.ColumnHeadersDefaultCellStyle.Padding=new Padding(Px(9),0,0,0);
          grid.DefaultCellStyle.Font=UI.Font(10,false,Factor);
          grid.RowsDefaultCellStyle.Font=grid.DefaultCellStyle.Font;
          grid.DefaultCellStyle.Padding=new Padding(Px(9),0,Px(2),0);
          grid.RowTemplate.Height=Px(44);
          for(int j=0;j<grid.RowCount;j++)grid.Rows[j].Height=Px(44);
          int[] minima=grid.Tag as int[]??new[]{185,87,142};
          for(int j=0;j<grid.ColumnCount;j++){
            var col=grid.Columns[j];
            int title=TextRenderer.MeasureText(col.HeaderText,grid.ColumnHeadersDefaultCellStyle.Font,Size.Empty,TextFormatFlags.NoPadding).Width;
            col.MinimumWidth=Math.Max(j<minima.Length?Px(minima[j]):0,title+Px(16));
          }
          grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.None;
          grid.AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill;
        }
      }finally{ResumeLayout(true);changing=false;}
      Reflow();
    }
    protected virtual void Reflow(){}
    protected override void OnResize(EventArgs e){
      base.OnResize(e);
      if(loaded&&!changing&&WindowState!=FormWindowState.Minimized){Reflow();Invalidate(true);}
    }
    protected override void WndProc(ref Message m){
      if(m.Msg==0x02E0 && loaded && !changing){
        var r=(Rect)Marshal.PtrToStructure(m.LParam,typeof(Rect));
        var b=Rectangle.FromLTRB(r.l,r.t,r.r,r.b);
        changing=true;
        try{
          MinimumSize=Size.Empty;
          if(WindowState==FormWindowState.Normal)Bounds=b;
        }finally{changing=false;}
        Fit((m.WParam.ToInt32()&0xffff)/96f,Screen.FromRectangle(b).WorkingArea,false);
        m.Result=IntPtr.Zero;
        return;
      }
      base.WndProc(ref m);
    }
    [StructLayout(LayoutKind.Sequential)] struct Rect{public int l,t,r,b;}
  }
}
