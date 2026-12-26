using System;
using System.Collections.Generic;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows.Forms;

namespace SView {
  /// Contrôle dont la police suit l'échelle sans passer par le modèle des formulaires.
  public interface ISelfScaled {void Rescale(float factor);}

  public sealed class TerminalView : Control,ISelfScaled {
    public readonly Vt Screen=new Vt(100,30);
    readonly object gate=new object();
    readonly System.Windows.Forms.Timer paint=new System.Windows.Forms.Timer{Interval=30};
    readonly VScrollBar bar=new VScrollBar{Dock=DockStyle.Right,Minimum=0};
    Font normal,bold;
    Size cell=new Size(8,16);
    int first;            // première ligne affichée
    bool stick=true,dirty,selecting;
    Point from,to;        // sélection : colonne, ligne absolue
    bool selected;
    Pty link;
    string family;
    public string Label="";
    public bool Alive{get;private set;}
    public Action StateChanged;
    static readonly int[] Dark={0x2b2b2b,0xf0776c,0x8fd19e,0xf0bb74,0x7fb4ff,0xd59cf0,0x7fd4d4,0xd6d6d6,0x8a8a8a,0xff938a,0xa8e6b4,0xffd08f,0x9fc8ff,0xe4b5fa,0x9ce6e6,0xffffff};
    static readonly int[] Light={0x1f1f1f,0xb3261e,0x0a6b4b,0x8a5a00,0x1a56b8,0x7a3ea1,0x0b6e75,0x6b6b6b,0x555555,0xc9372c,0x12805c,0x9a6700,0x2463cc,0x8c4bb8,0x0f7f87,0x2b2b2b};
    public TerminalView(){
      SetStyle(ControlStyles.AllPaintingInWmPaint|ControlStyles.OptimizedDoubleBuffer|ControlStyles.UserPaint|ControlStyles.Selectable|ControlStyles.ResizeRedraw,true);
      TabStop=true;Cursor=Cursors.IBeam;BackColor=UI.Term;AccessibleName="Terminal";
      family=FontFamily.Families.Any(f=>f.Name=="Cascadia Mono")?"Cascadia Mono":FontFamily.Families.Any(f=>f.Name=="Consolas")?"Consolas":"DejaVu Sans Mono";
      Screen.Reply=s=>Send(s);
      Controls.Add(bar);
      bar.Scroll+=delegate(object o,ScrollEventArgs e){lock(gate){first=e.NewValue;stick=first>=Screen.Total-Screen.Rows;}Invalidate();};
      paint.Tick+=delegate{if(!dirty)return;dirty=false;SyncBar();Invalidate();};
      paint.Start();Rescale(1);
    }
    protected override void Dispose(bool all){
      if(all){paint.Dispose();if(link!=null)link.Dispose();if(normal!=null){normal.Dispose();bold.Dispose();}}
      base.Dispose(all);
    }
    public void Rescale(float factor){
      var n=new Font(family,14f*factor,FontStyle.Regular,GraphicsUnit.Pixel);var b=new Font(family,14f*factor,FontStyle.Bold,GraphicsUnit.Pixel);
      if(normal!=null){normal.Dispose();bold.Dispose();}
      normal=n;bold=b;
      var s=TextRenderer.MeasureText(new string('M',40),normal,Size.Empty,Flags);
      cell=new Size(Math.Max(4,(int)Math.Round(s.Width/40f)),Math.Max(8,normal.Height+1));
      Fit();Invalidate();
    }
    const TextFormatFlags Flags=TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.SingleLine;
    const int Pad=8;
    void Fit(){
      if(ClientSize.Width<60||ClientSize.Height<40)return;
      int c=Math.Max(20,(ClientSize.Width-bar.Width-Pad*2)/cell.Width),r=Math.Max(4,(ClientSize.Height-Pad*2)/cell.Height);
      lock(gate){if(c==Screen.Cols&&r==Screen.Rows)return;Screen.Resize(c,r);}
      if(link!=null)link.Resize(c,r);
      SyncBar();
    }
    protected override void OnResize(EventArgs e){base.OnResize(e);if(normal!=null)Fit();}
    void SyncBar(){
      lock(gate){
        int max=Screen.Total-Screen.Rows;
        if(stick)first=max;else first=Math.Min(first,max);
        bar.Enabled=max>0;bar.LargeChange=Math.Max(1,Screen.Rows);bar.Maximum=Math.Max(0,Screen.Total-1);
        bar.Value=Math.Max(0,Math.Min(first,Math.Max(0,bar.Maximum-bar.LargeChange+1)));
      }
    }
    public void Run(string exe,string arguments){
      Alive=true;
      link=new Pty();
      link.Received=(data,n)=>{lock(gate)Screen.Feed(data,n);dirty=true;};
      link.Exited=code=>{
        Alive=false;
        lock(gate)Screen.Feed("\r\n\x1b[0m\x1b[90m[Session terminée"+(code==0?"":", code "+code)+". Cliquez sur « Rouvrir » pour vous reconnecter.]\x1b[0m\r\n");
        dirty=true;
        if(IsHandleCreated&&!IsDisposed)try{BeginInvoke((Action)delegate{if(StateChanged!=null)StateChanged();});}catch(InvalidOperationException){}
      };
      try{link.Start(exe,arguments,Screen.Cols,Screen.Rows);}
      catch{Alive=false;link=null;throw;}
    }
    /// Démonstrations et tests, sans programme lancé.
    public void Show(string text){lock(gate)Screen.Feed(text);dirty=true;}
    public void Send(string text){if(link!=null&&Alive)link.Write(Encoding.UTF8.GetBytes(text));}
    void Typed(string text){stick=true;selected=false;Send(text);dirty=true;}
    /// Insère une commande sans la valider : la personne la relit puis appuie sur Entrée.
    public void Insert(string text){Typed(text.Replace("\r","").Replace("\n",""));Focus();}
    public static string Clean(string s,bool bracketed){
      s=s.Replace("\r\n","\r").Replace("\n","\r");
      var b=new StringBuilder();foreach(char c in s)if(c=='\r'||c=='\t'||!Char.IsControl(c))b.Append(c);
      return bracketed?"\x1b[200~"+b+"\x1b[201~":b.ToString();
    }
    void Paste(){
      string s;
      try{s=Clipboard.GetText();}catch(System.Runtime.InteropServices.ExternalException){return;}
      if(s=="")return;
      if(!Screen.Bracketed&&s.Trim().IndexOf('\n')>=0&&MessageBox.Show(FindForm(),"Le texte copié contient plusieurs lignes. Chaque ligne sera exécutée. Coller ?","S-view",MessageBoxButtons.YesNo,MessageBoxIcon.Question)!=DialogResult.Yes)return;
      Typed(Clean(s,Screen.Bracketed));
    }
    bool Copy(){
      string s=Selection();
      if(s=="")return false;
      try{Clipboard.SetText(s);}catch(System.Runtime.InteropServices.ExternalException){return false;}
      selected=false;Invalidate();return true;
    }
    string Selection(){
      if(!selected)return "";
      Point a=from,b=to;if(b.Y<a.Y||b.Y==a.Y&&b.X<a.X){a=to;b=from;}
      var t=new StringBuilder();
      lock(gate)for(int y=a.Y;y<=b.Y&&y<Screen.Total;y++){
        var l=Screen.At(y);var line=new StringBuilder();
        for(int x=y==a.Y?a.X:0;x<=(y==b.Y?b.X:l.Length-1)&&x<l.Length;x++)line.Append(l[x].c);
        t.Append(line.ToString().TrimEnd());if(y<b.Y)t.Append("\r\n");
      }
      return t.ToString();
    }
    public static string KeyText(Keys key,bool app){
      string arrow=app?"\x1bO":"\x1b[";
      switch(key){
        case Keys.Up:return arrow+"A";case Keys.Down:return arrow+"B";case Keys.Right:return arrow+"C";case Keys.Left:return arrow+"D";
        case Keys.Home:return arrow+"H";case Keys.End:return arrow+"F";
        case Keys.Control|Keys.Left:return "\x1b[1;5D";case Keys.Control|Keys.Right:return "\x1b[1;5C";
        case Keys.Delete:return "\x1b[3~";case Keys.Insert:return "\x1b[2~";case Keys.PageUp:return "\x1b[5~";case Keys.PageDown:return "\x1b[6~";
        case Keys.Back:return "\x7f";case Keys.Tab:return "\t";case Keys.Shift|Keys.Tab:return "\x1b[Z";case Keys.Enter:return "\r";case Keys.Escape:return "\x1b";
        case Keys.F1:return "\x1bOP";case Keys.F2:return "\x1bOQ";case Keys.F3:return "\x1bOR";case Keys.F4:return "\x1bOS";
        case Keys.F5:return "\x1b[15~";case Keys.F6:return "\x1b[17~";case Keys.F7:return "\x1b[18~";case Keys.F8:return "\x1b[19~";
        case Keys.F9:return "\x1b[20~";case Keys.F10:return "\x1b[21~";case Keys.F11:return "\x1b[23~";case Keys.F12:return "\x1b[24~";
        case Keys.Control|Keys.Space:return "\0";
      }
      return null;
    }
    protected override bool ProcessCmdKey(ref Message m,Keys key){
      if(key==(Keys.Control|Keys.C)&&selected||key==(Keys.Control|Keys.Shift|Keys.C)||key==(Keys.Control|Keys.Insert)){Copy();return true;}
      if(key==(Keys.Control|Keys.V)||key==(Keys.Control|Keys.Shift|Keys.V)||key==(Keys.Shift|Keys.Insert)){Paste();return true;}
      if(key==(Keys.Shift|Keys.PageUp)){Wheel(Screen.Rows-1);return true;}
      if(key==(Keys.Shift|Keys.PageDown)){Wheel(1-Screen.Rows);return true;}
      string s=KeyText(key,Screen.AppCursor);
      if(s!=null){Typed(s);return true;}
      return base.ProcessCmdKey(ref m,key);
    }
    protected override bool IsInputKey(Keys k){return true;}
    protected override void OnKeyPress(KeyPressEventArgs e){
      base.OnKeyPress(e);
      if(e.KeyChar=='\r'||e.KeyChar=='\t'||e.KeyChar=='\b'||e.KeyChar==27)return;
      Typed((ModifierKeys&(Keys.Alt|Keys.Control))==Keys.Alt?"\x1b"+e.KeyChar:e.KeyChar.ToString());e.Handled=true;
    }
    void Wheel(int lines){lock(gate){int max=Screen.Total-Screen.Rows;first=Math.Max(0,Math.Min(max,first-lines));stick=first>=max;}SyncBar();Invalidate();}
    protected override void OnMouseWheel(MouseEventArgs e){
      if(Screen.Alternate){string k=KeyText(e.Delta>0?Keys.Up:Keys.Down,Screen.AppCursor);Send(k+k+k);return;}
      Wheel(Math.Sign(e.Delta)*3);
    }
    Point Hit(Point p){return new Point(Math.Max(0,Math.Min(Screen.Cols-1,(p.X-Pad)/cell.Width)),Math.Max(0,Math.Min(Screen.Total-1,first+(p.Y-Pad)/cell.Height)));}
    protected override void OnMouseDown(MouseEventArgs e){
      base.OnMouseDown(e);Focus();
      if(e.Button==MouseButtons.Left){from=to=Hit(e.Location);selecting=true;selected=false;Invalidate();}
      else if(e.Button==MouseButtons.Right){if(!Copy())Paste();}
    }
    protected override void OnMouseMove(MouseEventArgs e){
      base.OnMouseMove(e);
      if(!selecting)return;
      var p=Hit(e.Location);if(p!=to){to=p;selected=true;Invalidate();}
    }
    protected override void OnMouseUp(MouseEventArgs e){base.OnMouseUp(e);selecting=false;}
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
    static Color Rgb(int v){return Color.FromArgb(255,v>>16&255,v>>8&255,v&255);}
    static Color Pick(int v,Color normal){
      if(v<0)return normal;
      if(v>=0x1000000)return Rgb(v);
      if(v<16)return Rgb((UI.IsLight?Light:Dark)[v]);
      if(v>=232){int g=8+(v-232)*10;return Color.FromArgb(g,g,g);}
      v-=16;Func<int,int> level=x=>x==0?0:55+x*40;
      return Color.FromArgb(level(v/36),level(v/6%6),level(v%6));
    }
    bool InSelection(int x,int y){
      if(!selected)return false;
      Point a=from,b=to;if(b.Y<a.Y||b.Y==a.Y&&b.X<a.X){a=to;b=from;}
      return y>=a.Y&&y<=b.Y&&(y>a.Y||x>=a.X)&&(y<b.Y||x<=b.X);
    }
    protected override void OnPaint(PaintEventArgs e){
      var g=e.Graphics;g.Clear(UI.Term);
      lock(gate){
        for(int r=0;r<Screen.Rows;r++){
          int y=first+r;
          if(y<0||y>=Screen.Total)continue;
          var line=Screen.At(y);
          for(int x=0;x<Math.Min(line.Length,Screen.Cols);){
            var c=line[x];bool sel=InSelection(x,y);int end=x+1;
            while(end<line.Length&&end<Screen.Cols&&line[end].Same(c)&&InSelection(end,y)==sel)end++;
            Color ink=Pick(c.fg>=0&&c.fg<8&&(c.style&1)!=0?c.fg+8:c.fg,UI.Ink),back=Pick(c.bg,UI.Term);
            if((c.style&4)!=0){var t=ink;ink=back;back=t;}
            if((c.style&8)!=0)ink=UI.Soft;
            if(sel){back=UI.Select;ink=UI.Ink;}
            var box=new Rectangle(Pad+x*cell.Width,Pad+r*cell.Height,(end-x)*cell.Width,cell.Height);
            if(back.ToArgb()!=UI.Term.ToArgb())using(var b=new SolidBrush(back))g.FillRectangle(b,box);
            // Par cellule dès que le caractère sort de l'ASCII : les largeurs restent alignées.
            var font=(c.style&1)!=0?bold:normal;int start=x;
            var run=new StringBuilder();
            for(int i=x;i<=end;i++){
              bool stop=i==end||line[i].c>126;
              if(stop){
                if(run.Length>0&&run.ToString().Trim().Length>0)Draw(g,run.ToString(),font,start,r,ink);
                run.Length=0;
                if(i<end){Draw(g,line[i].c.ToString(),font,i,r,ink);start=i+1;}
              }else run.Append(line[i].c);
            }
            if((c.style&2)!=0)using(var p=new Pen(ink))g.DrawLine(p,box.Left,box.Bottom-2,box.Right,box.Bottom-2);
            x=end;
          }
        }
        int cy=Screen.Back.Count+Screen.Y-first;
        if(Screen.CursorVisible&&Alive&&cy>=0&&cy<Screen.Rows){
          var box=new Rectangle(Pad+Screen.X*cell.Width,Pad+cy*cell.Height,cell.Width,cell.Height);
          if(Focused){
            using(var b=new SolidBrush(UI.Accent))g.FillRectangle(b,box);
            char c=Screen.At(first+cy)[Screen.X].c;if(c!=' ')Draw(g,c.ToString(),normal,Screen.X,cy,UI.Term);
          }else using(var p=new Pen(UI.Accent))g.DrawRectangle(p,box.X,box.Y,box.Width-1,box.Height-1);
        }
      }
    }
    void Draw(Graphics g,string s,Font f,int x,int r,Color ink){TextRenderer.DrawText(g,s,f,new Point(Pad+x*cell.Width,Pad+r*cell.Height),ink,Flags);}
  }
}
