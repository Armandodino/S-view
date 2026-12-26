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
[assembly: AssemblyDescription("Serveurs, domaines et sauvegardes — Édition Windows")]
[assembly: AssemblyVersion("0.4.0.0")]
[assembly: AssemblyFileVersion("0.4.0.0")]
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
    public string id=Guid.NewGuid().ToString(), name="",type="vps",plan="",date="",mode="unknown",host="",user="",source="manual",provider="",files="",web="";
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
        if(type!="vps"){host="";port=22;if(type!="cloud")user="";}
        else if(host!=""||user!="")Ssh.Validate(Access());
    }
  }
  public class Preferences {
    public bool sites=true,servers=false;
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
    public static List<Record> Read(string path,bool import){
        if(new FileInfo(path).Length>8388608)throw new Friendly("Le registre dépasse 8 Mio.");
        var d=Json.Create().Deserialize<Document>(File.ReadAllText(path,Encoding.UTF8));
        if(d==null||d.version!=1||d.demo||d.records==null||d.records.Count>5000)throw new Friendly("Registre personnel S-view attendu.");
        foreach(var r in d.records){r.Validate();if(import)r.source="manual";}
        return d.records;
    }
    public string ToJson(){return Json.Create().Serialize(new{version=1,demo=false,records=Rows.Select(r=>new{r.id,r.name,r.type,r.plan,r.date,r.mode,r.user,r.host,r.port,r.source,r.provider,r.files,r.web})});}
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
    public int Import(string path){
        var list=Rows.ToList();
        foreach(var r in Read(path,true)){
           if(list.Any(q=>q.type==r.type&&String.Equals(q.name,r.name,StringComparison.OrdinalIgnoreCase)))continue;
           if(list.Any(q=>q.id==r.id))r.id=Guid.NewGuid().ToString();
           list.Add(r);
        }
        int count=list.Count-Rows.Count;Save(list);return count;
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
          TextRenderer.DrawText(g,"Rechercher un service",Font,new Rectangle(3,0,ClientSize.Width-4,ClientSize.Height),Color.FromArgb(196,196,196),
            TextFormatFlags.Left|TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding);
        }
      }
    }
    protected override void OnGotFocus(EventArgs e){base.OnGotFocus(e);Invalidate();}
    protected override void OnLostFocus(EventArgs e){base.OnLostFocus(e);Invalidate();}
  }
  public static class UI {
    public static Color Bg=Color.FromArgb(31,31,31), Panel=Color.FromArgb(44,44,44),Line=Color.FromArgb(63,63,63),Soft=Color.FromArgb(188,188,188),Ink=Color.FromArgb(243,243,243),Alert=Color.FromArgb(240,187,116);
    public static Font Font(float points,bool bold=false,float zoom=1){return new Font(bold?"Segoe UI Semibold":"Segoe UI",(points*4f/3f)*zoom,FontStyle.Regular,GraphicsUnit.Pixel);}
    [DllImport("dwmapi.dll")]static extern int DwmSetWindowAttribute(IntPtr hwnd,int key,ref int value,int size);
    public static void Window(Form w,string title,int width,int height){
      w.Text=title;w.StartPosition=FormStartPosition.CenterParent;
      w.Font=Font(10);w.BackColor=Bg;w.ForeColor=Ink;w.ClientSize=new Size(width,height);
      w.Icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
      w.HandleCreated+=delegate{int mode=1;DwmSetWindowAttribute(w.Handle,20,ref mode,4);};
    }
    public static Label Label(Control p,string text,int x,int y,int width,int height,float size,bool bold){
      var label=new Label {Text=text,Location=new Point(x,y),Size=new Size(width,height),Font=Font(size,bold),ForeColor=bold?Ink:Soft,TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true,UseMnemonic=false};
      p.Controls.Add(label);return label;
    }
    public static Button Button(Control p,string text,int x,int y,int width,Action action,bool primary=false){
      var b=new Button{Text=text,FlatStyle=FlatStyle.Flat,Location=new Point(x,y),Size=new Size(width,36),Font=Font(9.8f,true),
        BackColor=primary?Ink:Color.FromArgb(53,53,53),ForeColor=primary?Bg:Ink,Cursor=Cursors.Hand,UseMnemonic=false};
      b.FlatAppearance.BorderColor=primary?Ink:Color.FromArgb(72,72,72);
      b.FlatAppearance.MouseOverBackColor=primary?Color.White:Color.FromArgb(70,70,70);
      b.Click+=delegate{try{action();}catch(Exception ex){Error(p,ex);}};
      p.Controls.Add(b);return b;
    }
    public static TextBox Input(Control p,string text,int x,int y,int width,bool search=false){
      TextBox field=search?(TextBox)new SearchBox():new TextBox();
      field.Text=text;field.BorderStyle=BorderStyle.FixedSingle;field.Location=new Point(x,y);field.Width=width;
      field.BackColor=Panel;field.ForeColor=Ink;field.Font=Font(11);field.MaxLength=2048;
      if(search)field.AccessibleName="Rechercher un service";
      p.Controls.Add(field);return field;
    }
    public static ComboBox Combo(Control p,string[] values,int index,int x,int y,int width){
      var c=new ComboBox {DropDownStyle=ComboBoxStyle.DropDownList,Location=new Point(x,y),Width=width,BackColor=Panel,ForeColor=Ink,FlatStyle=FlatStyle.Flat,Font=Font(10.5f)};
      c.DrawMode=DrawMode.OwnerDrawFixed;
      c.DrawItem+=delegate(object sender,DrawItemEventArgs e){
        if(e.Index<0)return;
        using(var bg=new SolidBrush((e.State&DrawItemState.Selected)!=0?Color.FromArgb(63,63,63):Panel))e.Graphics.FillRectangle(bg,e.Bounds);
        var r=e.Bounds;r.X+=4;r.Width-=6;
        TextRenderer.DrawText(e.Graphics,(string)c.Items[e.Index],c.Font,r,Ink,TextFormatFlags.NoPadding|TextFormatFlags.SingleLine|TextFormatFlags.VerticalCenter|TextFormatFlags.NoPrefix);
      };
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
      var v=new DataGridView{Location=new Point(x,y),Size=new Size(width,height),ReadOnly=true,AllowUserToAddRows=false,AllowUserToDeleteRows=false,AllowUserToResizeRows=false,
        AllowUserToResizeColumns=false,BackgroundColor=Panel,BorderStyle=BorderStyle.None,GridColor=Line,RowHeadersVisible=false,MultiSelect=false,
        CellBorderStyle=DataGridViewCellBorderStyle.SingleHorizontal,ColumnHeadersBorderStyle=DataGridViewHeaderBorderStyle.None,
        SelectionMode=DataGridViewSelectionMode.FullRowSelect,EnableHeadersVisualStyles=false,ColumnHeadersHeightSizeMode=DataGridViewColumnHeadersHeightSizeMode.DisableResizing,
        ColumnHeadersHeight=41,AutoSizeColumnsMode=DataGridViewAutoSizeColumnsMode.Fill,Cursor=Cursors.Hand};
      v.RowTemplate.Height=46;
      v.ColumnHeadersDefaultCellStyle=new DataGridViewCellStyle{BackColor=Color.FromArgb(50,50,50),SelectionBackColor=Color.FromArgb(50,50,50),Alignment=DataGridViewContentAlignment.MiddleLeft,
        ForeColor=Soft,Font=Font(9.4f,true),Padding=new Padding(11,0,0,0),WrapMode=DataGridViewTriState.False};
      v.DefaultCellStyle=new DataGridViewCellStyle{BackColor=Panel,SelectionBackColor=Color.FromArgb(62,62,62),Padding=new Padding(9,0,3,0),ForeColor=Ink,SelectionForeColor=Color.White,Font=Font(10)};
      for(int i=0;i<fields.Length;i++)v.Columns.Add(new DataGridViewTextBoxColumn{HeaderText=fields[i],FillWeight=widths[i],SortMode=DataGridViewColumnSortMode.NotSortable});
      v.CellPainting+=delegate(object o,DataGridViewCellPaintingEventArgs e){
        if(e.RowIndex<0||e.ColumnIndex<0)return;
        e.Paint(e.ClipBounds,DataGridViewPaintParts.All&~DataGridViewPaintParts.ContentForeground);
        bool selected=(e.State&DataGridViewElementStates.Selected)!=0;
        var rect=e.CellBounds;
        int pad=v.DefaultCellStyle.Padding.Left;rect.X+=pad;rect.Width-=pad+2;
        TextRenderer.DrawText(e.Graphics,Convert.ToString(e.FormattedValue),v.Font,rect,selected?UI.Ink:e.CellStyle.ForeColor,TextFormatFlags.VerticalCenter|TextFormatFlags.SingleLine|TextFormatFlags.NoPrefix|TextFormatFlags.EndEllipsis);
        e.Handled=true;
      };
      v.CellMouseEnter+=delegate(object o,DataGridViewCellEventArgs a){if(a.RowIndex>=0)v.Rows[a.RowIndex].DefaultCellStyle.BackColor=Color.FromArgb(55,55,55);};
      v.CellMouseLeave+=delegate(object o,DataGridViewCellEventArgs a){if(a.RowIndex>=0&&a.RowIndex<v.RowCount)v.Rows[a.RowIndex].DefaultCellStyle.BackColor=Panel;};
      p.Controls.Add(v);return v;
    }
  }
  public sealed class Metrics {public int ram,disk,cpu;public long rx,tx,errors,received,sent,lost;public double stamp;public string[] files=new string[0];public long uptime;public double load;}
  public sealed class Hosting {public string domain,package,date_expiration;}
  public sealed class Folder {public long? used,free;public List<Sessions.Entry> entries;}
}
