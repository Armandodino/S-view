using System;
using System.IO;
using System.Reflection;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Runtime.InteropServices;
using System.Web.Script.Serialization;
using System.Linq;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;
using System.Net;
using System.Diagnostics;

[assembly: AssemblyTitle("S-view")]
[assembly: AssemblyProduct("S-view")]
[assembly: AssemblyDescription("Serveurs, clouds, sites et abonnements dans une seule application")]
[assembly: AssemblyCompany("Armando ANZAN")]
[assembly: AssemblyCopyright("© 2026 Armando ANZAN")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]
[assembly: System.Runtime.Versioning.TargetFramework(".NETFramework,Version=v4.8")]
namespace SView {
  public sealed class Friendly : Exception { public Friendly(string message):base(message){} }
  public class Login { public string user, key, url; }
  public class Target { public string host,user; public int port; }
  public class Params { public Login login; public string[] path; public Target target; public string service,kind,data; }
  public class Request { public int id; public string name; public Params args; }
  public static class Json {
    public static JavaScriptSerializer Create() { return new JavaScriptSerializer { MaxJsonLength=16777216, RecursionLimit=48 }; }
  }

  public class Record {
    public string id=Guid.NewGuid().ToString(), name="",type="vps",plan="",date="",mode="unknown",host="",user="",source="manual",provider="",files="",web="",shell="",key="";
    public int port=22;
    [ScriptIgnore] public DateTime? Due {
      get { DateTime d;return DateTime.TryParseExact(date,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out d)?(DateTime?)d:null; }
    }
    public Target Access(){return new Target{host=host,user=user,port=port};}
    public void Validate(){
        name=(name??"").Trim();host=(host??"").Trim();user=(user??"").Trim();plan=(plan??"").Trim();date=date??"";
        provider=(provider??"").Trim();web=(web??"").Trim();
        // Avant 0.4, l’adresse se notait dans la description.
        if(web==""&&type!="vps"&&Regex.IsMatch(plan,@"\Ahttps://[^\s]+\z")){web=plan;plan="";}
        web=Sites.Address(web);
        if(provider.Length>80||provider.Any(Char.IsControl))throw new Friendly("Le fournisseur est limité à 80 caractères.");
        files=type=="vps"?String.Join("\n",Ssh.Paths(files)):"";
        if(name.Length==0||name.Length>120||plan.Length>160||name.Any(char.IsControl)||plan.Any(char.IsControl)||!new[]{"vps","domain","cloud","other"}.Contains(type)||!new[]{"manual","auto","unknown"}.Contains(mode))throw new Friendly("Vérifiez le nom, l’offre et le renouvellement.");
        if(date.Length!=0&&Due==null)throw new Friendly("Date non valide.");
        Guid g;
        if(!Guid.TryParse(id,out g))id=Guid.NewGuid().ToString();
        shell=(shell??"").Trim();key=type=="vps"?Ssh.KeyFile(key):"";if(type!="vps")shell="";
        if(type!="vps"){host="";port=22;if(type!="cloud")user="";}
        else if(host!=""||user!=""){Ssh.Validate(Access());if(shell!="")Ssh.Validate(new Target{host=host,port=port,user=shell});}
    }
  }
  public class Preferences {
    public bool sites=true,servers=true,notify=true,lockSession=true,lockAsked;public int lockIdle=15;public string theme="auto";
    public static Preferences Load(string path){
      try{return Json.Create().Deserialize<Preferences>(File.ReadAllText(Path.Combine(path,"reglages.json"),Encoding.UTF8))??new Preferences();}
      catch(Exception e){if(e is IOException||e is UnauthorizedAccessException||e is ArgumentException||e is InvalidOperationException)return new Preferences();throw;}
    }
    public void Save(string path){File.WriteAllText(Path.Combine(path,"reglages.json"),Json.Create().Serialize(this),new UTF8Encoding(false));}
  }
  public class Document { public int version;public bool demo;public List<Record> records; }
  public class Inventory {
    public List<Record> Rows=new List<Record>();
    string file;
    public Inventory(string path) {
        Directory.CreateDirectory(path);file=Path.Combine(path,"registre.json");
        if(File.Exists(file)) Rows=Read(file,false);
    }
    // Fichiers préparés à la main : dates françaises et adresse notée au milieu de la description.
    static void Tidy(Record r){
        DateTime day;if(DateTime.TryParseExact((r.date??"").Trim(),new[]{"d/M/yyyy","d-M-yyyy","d.M.yyyy"},CultureInfo.InvariantCulture,DateTimeStyles.None,out day))r.date=day.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture);
        var link=Regex.Match(r.plan??"",@"https://[^\s]+");if(String.IsNullOrEmpty(r.web)&&r.type!="vps"&&link.Success)r.web=link.Value;
    }
    public static List<Record> Read(string path,bool import){
        if(new FileInfo(path).Length>8388608)throw new Friendly("Le registre dépasse 8 Mio.");
        var d=Json.Create().Deserialize<Document>(File.ReadAllText(path,Encoding.UTF8));
        if(d==null||d.version!=1||d.demo||d.records==null||d.records.Count>5000)throw new Friendly("Registre personnel S-view attendu.");
        foreach(var r in d.records){if(import)Tidy(r);r.Validate();if(import)r.source="manual";}
        return d.records;
    }
    public string ToJson(){return Json.Create().Serialize(new{version=1,demo=false,records=Rows.Select(r=>new{r.id,r.name,r.type,r.plan,r.date,r.mode,r.user,r.host,r.port,r.source,r.provider,r.files,r.web,r.shell,r.key})});}
    public void Save(List<Record> next){
        if(next.Count>5000)throw new Friendly("Maximum de 5 000 fiches.");
        var old=Rows;
        try{
           Rows=next;
           string tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
           File.WriteAllText(tmp,ToJson(),new UTF8Encoding(false));
           if(File.Exists(file))File.Replace(tmp,file,null);else File.Move(tmp,file);
        }catch{Rows=old;throw;}
    }
    /// Fiches du fichier qui existent déjà et apportent une information différente.
    public int Differences(string path){return Read(path,true).Count(r=>{var o=Same(Rows,r);return o!=null&&Text(Update(o,r))!=Text(o);});}
    static Record Same(List<Record> list,Record r){
        return list.FirstOrDefault(q=>q.id==r.id&&q.type==r.type)??list.FirstOrDefault(q=>q.type==r.type&&String.Equals(q.name,r.name,StringComparison.OrdinalIgnoreCase));
    }
    static string Text(Record r){return Json.Create().Serialize(r);}
    // Les valeurs du fichier remplacent celles de la fiche. Un champ vide dans le fichier ne supprime rien.
    static Record Update(Record old,Record r){
        var v=Json.Create().Deserialize<Record>(Text(old));
        v.name=r.name;if(r.plan!="")v.plan=r.plan;if(r.provider!="")v.provider=r.provider;if(r.files!="")v.files=r.files;if(r.web!="")v.web=r.web;
        if(r.mode!="unknown")v.mode=r.mode;if(r.date!=""&&r.date!=v.date){v.date=r.date;v.source="manual";}
        if(r.host!=""){v.host=r.host;v.user=r.user;v.port=r.port;}
        if(r.shell!="")v.shell=r.shell;if(r.key!="")v.key=r.key;
        v.Validate();return v;
    }
    public int Import(string path,bool update=false){
        var list=Rows.ToList();int added=0;
        foreach(var r in Read(path,true)){
           var old=Same(list,r);
           if(old!=null){
             if(update){var v=Update(old,r);if(!list.Any(q=>q!=old&&q.type==v.type&&String.Equals(q.name,v.name,StringComparison.OrdinalIgnoreCase)))list[list.IndexOf(old)]=v;}
             continue;
           }
           if(list.Any(q=>q.id==r.id))r.id=Guid.NewGuid().ToString();
           list.Add(r);added++;
        }
        Save(list);return added;
    }
    public void Write(Record updated,Record previous){
        updated.Validate();
        if(Rows.Any(x=>x!=previous&&x.type==updated.type&&String.Equals(x.name,updated.name,StringComparison.OrdinalIgnoreCase)))
           throw new Friendly("Un service de même nom existe déjà.");
        var copy=Rows.ToList();
        if(previous==null)copy.Add(updated);
        else{updated.id=previous.id;copy[copy.IndexOf(previous)]=updated;}
        Save(copy);
    }
  }

public sealed class SearchBox : TextBox {
    protected override void WndProc(ref Message m){
      base.WndProc(ref m);
      if((m.Msg==15||m.Msg==792)&&TextLength==0&&!Focused){
        using(var g=m.Msg==792&&m.WParam!=IntPtr.Zero?Graphics.FromHdc(m.WParam):CreateGraphics()){
          TextRenderer.DrawText(g,"Rechercher un service",Font,new Rectangle(3,0,ClientSize.Width-4,ClientSize.Height),UI.Soft,
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
        }
      }
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  }
  public static class UI {
    // Toutes les valeurs d'un même thème sont distinctes : elles servent aussi à recolorer les contrôles ouverts.
    public static Color Bg,Panel,Line,Soft,Ink,Alert,Btn,BtnLine,BtnHover,PrimaryHover,Head,Hover,Select,Side,Accent,Good,Term,Blue,OnAccent,Track,OnAlert;
    public static bool IsLight;
    static Color C(int v){return Color.FromArgb(255,v>>16&255,v>>8&255,v&255);}
    static UI(){Palette(false);}
    static void Palette(bool light){
      IsLight=light;
      int[] v=light?new[]{0xe8f0ec,0xfcfefd,0xd6e1db,0x4a5751,0x131d18,0x24518f,0xd4e1da,0xb1c4ba,0xc2d3ca,0x0c7d58,0xfbfdfc,0xf0f5f2,0xcbe7da,0xe7efeb,0x0a6b4b,0x0a6f3c,0xfdfffe,0x2a66b8,0xffffff,0xd2ddd7,0xfffffe}
                 :new[]{0x0e1512,0x19221e,0x28332e,0xabb8b1,0xf4f8f6,0xa6c8f7,0x28332d,0x43534b,0x37453e,0x86e8c0,0x1a231f,0x212b26,0x244a3b,0x0f1613,0x5fd3a2,0x62dd92,0x0b110e,0x84b4f0,0x07130d,0x2f3c35,0x08142a};
      Bg=C(v[0]);Panel=C(v[1]);Line=C(v[2]);Soft=C(v[3]);Ink=C(v[4]);Alert=C(v[5]);Btn=C(v[6]);BtnLine=C(v[7]);BtnHover=C(v[8]);PrimaryHover=C(v[9]);
      Head=C(v[10]);Hover=C(v[11]);Select=C(v[12]);Side=C(v[13]);Accent=C(v[14]);Good=C(v[15]);Term=C(v[16]);Blue=C(v[17]);OnAccent=C(v[18]);Track=C(v[19]);OnAlert=C(v[20]);
    }
    static Color[] All(){return new[]{Bg,Panel,Line,Soft,Ink,Alert,Btn,BtnLine,BtnHover,PrimaryHover,Head,Hover,Select,Side,Accent,Good,Term,Blue,OnAccent,Track,OnAlert};}
    public static bool WindowsLight(){
      try{return Convert.ToInt32(Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Themes\Personalize","AppsUseLightTheme",0)??0)!=0;}
      catch(Exception e){if(e is System.Security.SecurityException||e is IOException||e is FormatException||e is InvalidCastException)return false;throw;}
    }
    public static bool Wanted(string theme){return theme=="light"||theme!="dark"&&WindowsLight();}
    /// Change de thème et recolore les fenêtres ouvertes. Renvoie faux si rien ne change.
    public static bool Apply(bool light){
      if(light==IsLight)return false;
      var before=All();Palette(light);var after=All();
      var map=new Dictionary<int,Color>();for(int i=0;i<before.Length;i++)map[before[i].ToArgb()]=after[i];
      foreach(Form f in Application.OpenForms.Cast<Form>().ToArray()){Recolor(f,map);TitleBar(f);Bars(f);f.Invalidate(true);}
      return true;
    }
    static Color Map(Color c,Dictionary<int,Color> map){Color n;return map.TryGetValue(c.ToArgb(),out n)?n:c;}
    static void Recolor(DataGridViewCellStyle s,Dictionary<int,Color> map){
      if(!s.BackColor.IsEmpty)s.BackColor=Map(s.BackColor,map);if(!s.ForeColor.IsEmpty)s.ForeColor=Map(s.ForeColor,map);
      if(!s.SelectionBackColor.IsEmpty)s.SelectionBackColor=Map(s.SelectionBackColor,map);if(!s.SelectionForeColor.IsEmpty)s.SelectionForeColor=Map(s.SelectionForeColor,map);
    }
    static void Recolor(Control c,Dictionary<int,Color> map){
      Color back=Map(c.BackColor,map),ink=Map(c.ForeColor,map);
      foreach(Control x in c.Controls)Recolor(x,map);
      if(!(c is ScrollBar)){c.BackColor=back;c.ForeColor=ink;}
      var b=c as Button;
      if(b!=null){b.FlatAppearance.BorderColor=Map(b.FlatAppearance.BorderColor,map);b.FlatAppearance.MouseOverBackColor=Map(b.FlatAppearance.MouseOverBackColor,map);}
      var g=c as DataGridView;
      if(g!=null){
        g.BackgroundColor=Map(g.BackgroundColor,map);g.GridColor=Map(g.GridColor,map);Recolor(g.ColumnHeadersDefaultCellStyle,map);Recolor(g.DefaultCellStyle,map);
        foreach(DataGridViewRow r in g.Rows){if(r.HasDefaultCellStyle)Recolor(r.DefaultCellStyle,map);foreach(DataGridViewCell x in r.Cells)if(x.HasStyle)Recolor(x.Style,map);}
      }
    }
    static void TitleBar(Form w){if(!w.IsHandleCreated)return;int mode=IsLight?0:1;DwmSetWindowAttribute(w.Handle,20,ref mode,4);int color=Bg.R|Bg.G<<8|Bg.B<<16;DwmSetWindowAttribute(w.Handle,35,ref color,4);}
    public static Font Font(float points,bool bold=false,float zoom=1){return new Font(bold?"Segoe UI Semibold":"Segoe UI",(points*4f/3f)*zoom,FontStyle.Regular,GraphicsUnit.Pixel);}
    [DllImport("uxtheme.dll",CharSet=CharSet.Unicode)]static extern int SetWindowTheme(IntPtr hwnd,string app,string ids);
    /// Barres de défilement de Windows, claires ou sombres selon le thème.
    static void Bars(Control c){foreach(Control x in c.Controls){if(x is ScrollBar&&x.IsHandleCreated)SetWindowTheme(x.Handle,IsLight?"Explorer":"DarkMode_Explorer",null);Bars(x);}}
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
    public static void Window(Form w,string title,int width,int height){
      w.Text=title;w.StartPosition=FormStartPosition.CenterParent;
      w.Font=Font(10);w.BackColor=Bg;w.ForeColor=Ink;w.ClientSize=new Size(width,height);
      w.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
      w.HandleCreated+=delegate{TitleBar(w);};
    }
    public static Label Label(Control p,string text,int x,int y,int width,int height,float size,bool bold){
      var label=new Label {Text=text,Location=new Point(x,y),Size=new Size(width,height),Font=Font(size,bold),ForeColor=bold?Ink:Soft,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
      p.Controls.Add(label);return label;
    }
    public static Button Button(Control p,string text,int x,int y,int width,Action action,bool primary=false){
      var b=new RoundButton(primary){Text=text,Location=new Point(x,y),Size=new Size(width,36),Font=Font(9.8f,true)};
      b.Click+=delegate{try{action();}catch(Exception ex){Error(p,ex);}};
      p.Controls.Add(b);return b;
    }
    public static TextBox Input(Control p,string text,int x,int y,int width,bool search=false){
      TextBox field=search?(TextBox)new SearchBox():new TextBox();
      field.Text=text;field.BorderStyle=BorderStyle.None;field.Location=new Point(x,y);field.Width=width;
      field.BackColor=Btn;field.ForeColor=Ink;field.Font=Font(11);field.MaxLength=2048;
      if(search)field.AccessibleName="Rechercher un service";
      p.Controls.Add(field);return field;
    }
    public static ComboBox Combo(Control p,string[] values,int index,int x,int y,int width){
      var c=new Picker{Location=new Point(x,y),Width=width,ItemHeight=26,BackColor=Btn,ForeColor=Ink,Font=Font(10.5f)};
      c.Items.AddRange(values);c.SelectedIndex=Math.Max(0,index);p.Controls.Add(c);return c;
    }
    public static void Error(Control p,Exception e){
      MessageBox.Show(p,e is Friendly?e.Message:"Impossible de terminer l’opération. Vérifiez le fichier, les autorisations et la connexion.","S-view",MessageBoxButtons.OK,MessageBoxIcon.Warning);
    }
    public static ScaledForm Popup(string title,int h){
      var w=new ScaledForm();Window(w,title+" — S-view",510,h);w.FormBorderStyle=FormBorderStyle.FixedDialog;
      w.MinimizeBox=false;w.MaximizeBox=false;w.ShowInTaskbar=false;Label(w,title,24,15,462,37,15,true);
      w.CancelButton=Button(w,"Annuler",244,h-59,103,w.Close);return w;
    }
    public static DataGridView Table(Control p,int x,int y,int width,int height,string[] fields,int[] widths){
      var v=new DataGridView{Location=new Point(x,y),Size=new Size(width,height),ScrollBars=ScrollBars.Vertical,ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,
        AllowUserToResizeColumns=false,BackgroundColor=Panel,BorderStyle=BorderStyle.None,GridColor=Line,RowHeadersVisible=false,MultiSelect=false,
        CellBorderStyle=DataGridViewCellBorderStyle.None,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,
        SelectionMode=DataGridViewSelectionMode.FullRowSelect,EnableHeadersVisualStyles=false,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        ColumnHeadersHeight=41,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,Cursor=Cursors.Hand};
      v.RowTemplate.Height=46;
      v.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Head,SelectionBackColor=Head,Alignment=DataGridViewContentAlignment.MiddleLeft,
        ForeColor=Soft,Font=Font(9.4f,true),Padding=new Padding(9,0,0,0),WrapMode=DataGridViewTriState.False};
      v.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Panel,SelectionBackColor=UI.Select,Padding=new Padding(9,0,3,0),ForeColor=Ink,SelectionForeColor=Ink,Font=Font(10)};
      for(int i=0;i<fields.Length;i++)v.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=fields[i],FillWeight=widths[i],SortMode=DataGridViewColumnSortMode.NotSortable});
      foreach(Control k in v.Controls)k.HandleCreated+=delegate{Bars(v);};
      int hover=-1;
      v.CellPainting+=delegate(object o,DataGridViewCellPaintingEventArgs e){
        if(e.ColumnIndex<0)return;
        if(e.RowIndex<0){
          using(var b=new SolidBrush(Panel))e.Graphics.FillRectangle(b,e.CellBounds);
          var head=e.CellBounds;int left=v.ColumnHeadersDefaultCellStyle.Padding.Left;head.X+=left;head.Width-=left+2;
          TextRenderer.DrawText(e.Graphics,Convert.ToString(e.FormattedValue),v.ColumnHeadersDefaultCellStyle.Font,head,Soft,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
          e.Handled=true;return;
        }
        bool selected=(e.State&DataGridViewElementStates.Selected)!=0,over=e.RowIndex==hover;
        using(var b=new SolidBrush(Panel))e.Graphics.FillRectangle(b,e.CellBounds);
        if(selected||over){
          // La ligne entière est une pastille : chaque cellule en dessine sa part.
          var row=v.GetRowDisplayRectangle(e.RowIndex,false);var clip=e.Graphics.Clip;e.Graphics.SetClip(e.CellBounds,System.Drawing.Drawing2D.CombineMode.Intersect);
          e.Graphics.SmoothingMode=System.Drawing.Drawing2D.SmoothingMode.AntiAlias;
          using(var pill=Draw.Round(new RectangleF(row.X,row.Y+1,row.Width-1,row.Height-3),row.Height*.27f))using(var b=new SolidBrush(selected?Select:Hover))e.Graphics.FillPath(b,pill);
          e.Graphics.Clip=clip;
        }
        var rect=e.CellBounds;
        int pad=v.DefaultCellStyle.Padding.Left;rect.X+=pad;rect.Width-=pad+2;
        TextRenderer.DrawText(e.Graphics,Convert.ToString(e.FormattedValue),v.Font,rect,e.CellStyle.ForeColor==Alert||e.CellStyle.ForeColor==Good||e.CellStyle.ForeColor==Soft?e.CellStyle.ForeColor:Ink,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        e.Handled=true;
      };
      v.CellMouseEnter+=delegate(object o,DataGridViewCellEventArgs a){if(a.RowIndex==hover)return;int old=hover;hover=a.RowIndex;if(old>=0&&old<v.RowCount)v.InvalidateRow(old);if(hover>=0)v.InvalidateRow(hover);};
      v.MouseLeave+=delegate{int old=hover;hover=-1;if(old>=0&&old<v.RowCount)v.InvalidateRow(old);};
      p.Controls.Add(v);return v;
    }
  }
  public sealed class Metrics {public int ram,disk,cpu;public long rx,tx,errors,received,sent,lost;public double stamp;public string[] files=new string[0],failed=new string[0];public int cores;public List<Disk> disks=new List<Disk>();public List<Process1> processes=new List<Process1>();public long uptime;public double load;}
  public sealed class Disk {public int percent;public long used,total;public string path;}
  public sealed class Process1 {public string cpu,ram,name;}
  public sealed class Hosting {public string domain,package,date_expiration,renew;}
  public sealed class Vps {public string name="",plan="",ip="",date="";}
  public sealed class Folder {public long? used,free;public List<Sessions.Entry> entries;}
}
