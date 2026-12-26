using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

namespace SView {
  // Rapport PDF A4 paysage : noir sur blanc, une seule police.
  public sealed class Pdf {
    const float W=842,H=595,Margin=42;
    // Chasses d'Helvetica pour les caractères 32 à 126, en millièmes.
    static readonly int[] Wide={278,278,355,556,556,889,667,191,333,333,389,584,278,333,278,278,556,556,556,556,556,556,556,556,556,556,278,278,584,584,584,556,1015,667,667,722,722,667,611,778,722,278,500,667,556,833,722,778,667,778,722,667,611,722,667,944,667,667,611,278,278,278,469,556,333,556,556,500,556,556,278,556,556,222,222,500,222,833,556,556,556,556,333,500,278,556,500,722,500,500,500,334,260,334,584};
    readonly List<StringBuilder> pages=new List<StringBuilder>();StringBuilder page;float y;
    static string Num(float v){return v.ToString("0.##",CultureInfo.InvariantCulture);}
    public static float Width(string s,float size,bool bold){
      float n=0;
      foreach(char c in s){string d=c.ToString().Normalize(NormalizationForm.FormD);int i=d[0]-32;n+=i>=0&&i<Wide.Length?Wide[i]:c=='…'?1000:556;}
      return n*size/1000*(bold?1.07f:1);
    }
    static string Cut(string s,float width,float size,bool bold){
      if(Width(s,size,bold)<=width)return s;
      while(s.Length>1&&Width(s+"…",size,bold)>width)s=s.Substring(0,s.Length-1);
      return s.TrimEnd()+"…";
    }
    static string Escape(string s){
      var b=new StringBuilder();
      foreach(byte c in Encoding.GetEncoding(1252).GetBytes(s)){if(c=='('||c==')'||c=='\\')b.Append('\\');if(c<32||c>126)b.Append("\\"+Convert.ToString(c,8).PadLeft(3,'0'));else b.Append((char)c);}
      return b.ToString();
    }
    void New(){page=new StringBuilder();pages.Add(page);y=H-Margin;}
    void Text(float x,float at,string s,float size,bool bold){page.Append("BT /F"+(bold?2:1)+" "+Num(size)+" Tf "+Num(x)+" "+Num(at)+" Td ("+Escape(s)+") Tj ET\n");}
    void Rule(float at,float w){page.Append(Num(w)+" w "+Num(Margin)+" "+Num(at)+" m "+Num(W-Margin)+" "+Num(at)+" l S\n");}
    public Pdf(){New();}
    public void Title(string s,string under){Text(Margin,y-16,s,18,true);y-=36;Text(Margin,y-4,under,11,false);y-=26;}
    public void Line(string s){if(y<Margin+20)New();Text(Margin,y-10,s,11,false);y-=18;}
    public void Table(string[] head,float[] parts,IEnumerable<string[]> rows){
      float full=W-2*Margin,sum=parts.Sum();
      Action<string[],bool> row=(cells,bold)=>{
        float x=Margin;
        for(int i=0;i<head.Length;i++){float w=full*parts[i]/sum;Text(x,y-14,Cut(cells[i]??"",w-8,10.5f,bold),10.5f,bold);x+=w;}
        y-=22;Rule(y,bold?1:.4f);
      };
      row(head,true);
      foreach(var r in rows){if(y<Margin+24){New();row(head,true);}row(r,false);}
      y-=14;
    }
    public byte[] Save(string title,string author){
      var o=new MemoryStream();var at=new List<long>();
      Action<string> put=s=>{var b=Encoding.ASCII.GetBytes(s);o.Write(b,0,b.Length);};
      Action<string> obj=s=>{at.Add(o.Position);put(at.Count+" 0 obj\n"+s+"\nendobj\n");};
      Func<string,string> hex=s=>"<FEFF"+String.Concat(Encoding.BigEndianUnicode.GetBytes(s).Select(b=>b.ToString("X2")))+">";
      put("%PDF-1.4\n");
      obj("<< /Type /Catalog /Pages 2 0 R /Lang (fr-FR) >>");
      obj("<< /Type /Pages /Count "+pages.Count+" /Kids ["+String.Join(" ",pages.Select((p,i)=>(6+2*i)+" 0 R"))+"] >>");
      obj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica /Encoding /WinAnsiEncoding >>");
      obj("<< /Type /Font /Subtype /Type1 /BaseFont /Helvetica-Bold /Encoding /WinAnsiEncoding >>");
      obj("<< /Title "+hex(title)+" /Author "+hex(author)+" /Producer (S-view) >>");
      for(int i=0;i<pages.Count;i++){
        obj("<< /Type /Page /Parent 2 0 R /MediaBox [0 0 842 595] /Resources << /Font << /F1 3 0 R /F2 4 0 R >> >> /Contents "+(7+2*i)+" 0 R >>");
        obj("<< /Length "+pages[i].Length+" >>\nstream\n"+pages[i]+"endstream");
      }
      long start=o.Position;put("xref\n0 "+(at.Count+1)+"\n0000000000 65535 f \n"+String.Concat(at.Select(p=>p.ToString("0000000000")+" 00000 n \n")));
      put("trailer\n<< /Size "+(at.Count+1)+" /Root 1 0 R /Info 5 0 R >>\nstartxref\n"+start+"\n%%EOF\n");
      return o.ToArray();
    }
    public static byte[] Report(List<Record> rows,DateTime day,Func<Record,string> kind,Func<Record,string> renew){
      var fr=CultureInfo.GetCultureInfo("fr-FR");var p=new Pdf();
      p.Title("État des abonnements","Situation au "+day.ToString("d MMMM yyyy",fr));
      var list=rows.OrderBy(r=>r.Due??DateTime.MaxValue).ThenBy(r=>r.name).ToList();
      int late=list.Count(r=>r.Due<day),soon=list.Count(r=>r.Due>=day&&r.Due<=day.AddDays(30)),none=list.Count(r=>!r.Due.HasValue);
      p.Line(list.Count+" service"+(list.Count>1?"s":"")+". Échéance dépassée : "+late+". À renouveler sous 30 jours : "+soon+". Date à préciser : "+none+".");
      p.y-=8;
      p.Table(new[]{"Service","Type","Fournisseur","Offre","Expiration","Délai","Renouvellement"},new float[]{25,12,12,20,13,10,13},list.Select(r=>{
        int n=r.Due.HasValue?(int)(r.Due.Value-day).TotalDays:0;
        return new[]{r.name,kind(r),r.provider==""?"-":r.provider,r.plan==""?"-":r.plan,r.Due.HasValue?r.Due.Value.ToString("dd/MM/yyyy"):"À préciser",!r.Due.HasValue?"-":n<0?"Dépassée":n==0?"Aujourd’hui":n+" jour"+(n>1?"s":""),renew(r)};
      }));
      p.Line("Établi par Armando ANZAN");
      return p.Save("État des abonnements","Armando ANZAN");
    }
  }
}
