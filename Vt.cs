using System;
using System.Collections.Generic;
using System.Text;

namespace SView {
  public struct Cell {
    public char c;
    public int fg,bg;   // -1 : couleur par défaut ; 0 à 255 : palette ; au-delà : 0x1000000|RVB
    public byte style;  // 1 gras, 2 souligné, 4 inversé, 8 atténué, 16 barré, 32 italique
    public bool Same(Cell o){return fg==o.fg&&bg==o.bg&&style==o.style;}
  }
  // Écran de terminal : interprète les séquences xterm courantes, sans aucun accès au système.
  public sealed class Vt {
    public const int History=4000;
    public int Cols,Rows,X,Y;
    public bool CursorVisible=true,AppCursor,Bracketed,Alternate;
    /// Forme du curseur : 0 bloc, 1 souligné, 2 barre. Le clignotement suit le programme.
    public int Shape;public bool Blink=true;
    /// Souris demandée par le programme : 0 non, 1 clics, 2 clics et glissement, 3 tout mouvement.
    public int Mouse;public bool MouseSgr;
    public string Title="";
    public Action<string> Reply;
    public readonly List<Cell[]> Back=new List<Cell[]>();
    Cell[][] screen,main;
    int top,bottom,savedX,savedY,mainX,mainY;
    Cell pen,savedPen;
    bool wrapNext,autoWrap=true;
    readonly Decoder utf8=new UTF8Encoding(false,false).GetDecoder();
    int state; // 0 texte, 1 ESC, 2 CSI, 3 OSC, 4 OSC puis ESC, 5 jeu de caractères, 6 chaîne ignorée, 7 chaîne puis ESC
    bool graphics;
    char set;
    readonly StringBuilder args=new StringBuilder();
    public Vt(int cols,int rows){
      Cols=Math.Max(2,cols);Rows=Math.Max(2,rows);pen=Blank();savedPen=pen;screen=Make(Cols,Rows);bottom=Rows-1;
    }
    static Cell Blank(){return new Cell{c=' ',fg=-1,bg=-1};}
    Cell Empty(){return new Cell{c=' ',fg=-1,bg=pen.bg};}
    static Cell[] Line(int n,Cell fill){var l=new Cell[n];for(int i=0;i<n;i++)l[i]=fill;return l;}
    static Cell[][] Make(int cols,int rows){var s=new Cell[rows][];for(int i=0;i<rows;i++)s[i]=Line(cols,Blank());return s;}
    /// Ligne visible, y compris l'historique (index 0 : la plus ancienne).
    public Cell[] At(int line){return line<Back.Count?Back[line]:screen[line-Back.Count];}
    public int Total{get{return Back.Count+Rows;}}
    public string Text(int row){
      var b=new StringBuilder();foreach(var c in screen[row])b.Append(c.c);return b.ToString().TrimEnd();
    }
    static Cell[] Fit(Cell[] l,int cols){
      if(l.Length==cols)return l;
      var n=Line(cols,Blank());Array.Copy(l,n,Math.Min(cols,l.Length));return n;
    }
    Cell[][] Refit(Cell[][] s,int cols,int rows,ref int y,bool keep){
      var lines=new List<Cell[]>(s);
      // Retire d'abord les lignes vides sous le curseur, puis fait défiler le haut.
      while(lines.Count>rows&&lines.Count-1>y)lines.RemoveAt(lines.Count-1);
      while(lines.Count>rows){if(keep)Push(lines[0]);lines.RemoveAt(0);y--;}
      while(lines.Count<rows)lines.Add(Line(cols,Blank()));
      for(int i=0;i<lines.Count;i++)lines[i]=Fit(lines[i],cols);
      return lines.ToArray();
    }
    public void Resize(int cols,int rows){
      cols=Math.Max(2,Math.Min(500,cols));rows=Math.Max(2,Math.Min(300,rows));
      if(cols==Cols&&rows==Rows)return;
      screen=Refit(screen,cols,rows,ref Y,!Alternate);
      if(main!=null)main=Refit(main,cols,rows,ref mainY,false);
      Cols=cols;Rows=rows;top=0;bottom=rows-1;
      X=Clamp(X,0,Cols-1);Y=Clamp(Y,0,Rows-1);wrapNext=false;
    }
    static int Clamp(int v,int a,int b){return v<a?a:v>b?b:v;}
    void Push(Cell[] l){Back.Add(l);if(Back.Count>History)Back.RemoveRange(0,Back.Count-History);}
    public void Feed(byte[] data,int count){
      var chars=new char[utf8.GetCharCount(data,0,count)];
      int n=utf8.GetChars(data,0,count,chars,0);
      for(int i=0;i<n;i++)One(chars[i]);
    }
    public void Feed(string text){var b=Encoding.UTF8.GetBytes(text);Feed(b,b.Length);}
    void One(char c){
      switch(state){
        case 1:Escape(c);return;
        case 2:
          if(c==27){state=1;return;}
          if(c>='@'&&c<='~'){state=0;Csi(c,args.ToString());}
          else if(c<' ')Control(c);
          else if(args.Length<256)args.Append(c);
          return;
        case 3:
          if(c==7){state=0;Osc();}else if(c==27)state=4;else if(args.Length<512)args.Append(c);
          return;
        case 4:state=0;Osc();if(c!='\\')One(c);return;
        case 5:if(set=='(')graphics=c=='0';state=0;return;
        case 6:if(c==27)state=7;else if(c==7)state=0;return;
        case 7:state=c=='\\'?0:6;return;
      }
      if(c==27){state=1;return;}
      if(c<' '||c==127){Control(c);return;}
      if(Char.IsLowSurrogate(c))return;
      if(Char.IsHighSurrogate(c))c='\u25A1';
      if(graphics&&c>='`'&&c<='~')c="◆▒␉␌␍␊°±␤␋┘┐┌└┼⎺⎻─⎼⎽├┤┴┬│≤≥π≠£·"[c-'`'];
      if(wrapNext){wrapNext=false;X=0;Down();}
      var cell=pen;cell.c=c;screen[Y][X]=cell;
      if(X==Cols-1)wrapNext=autoWrap;else X++;
    }
    void Control(char c){
      if(c=='\r'){X=0;wrapNext=false;}
      else if(c=='\n'||c==11||c==12){wrapNext=false;Down();}
      else if(c=='\b'){wrapNext=false;if(X>0)X--;}
      else if(c=='\t'){wrapNext=false;X=Math.Min(Cols-1,(X/8+1)*8);}
    }
    void Down(){if(Y==bottom)Scroll(1);else if(Y<Rows-1)Y++;}
    void Scroll(int n){
      n=Math.Min(n,bottom-top+1);
      for(int k=0;k<n;k++){
        if(top==0&&!Alternate)Push(screen[0]);
        for(int i=top;i<bottom;i++)screen[i]=screen[i+1];
        screen[bottom]=Line(Cols,Empty());
      }
    }
    void Insert(int at,int n){
      n=Math.Min(n,bottom-at+1);
      for(int k=0;k<n;k++){for(int i=bottom;i>at;i--)screen[i]=screen[i-1];screen[at]=Line(Cols,Empty());}
    }
    void Remove(int at,int n){
      n=Math.Min(n,bottom-at+1);
      for(int k=0;k<n;k++){for(int i=at;i<bottom;i++)screen[i]=screen[i+1];screen[bottom]=Line(Cols,Empty());}
    }
    void Escape(char c){
      state=0;args.Length=0;
      switch(c){
        case '[':state=2;break;
        case ']':state=3;break;
        case '(':case ')':case '*':case '+':set=c;state=5;break;
        case 'P':case '_':case '^':case 'X':state=6;break;
        case '7':Save();break;
        case '8':Restore();break;
        case 'D':Down();break;
        case 'E':X=0;Down();break;
        case 'M':if(Y==top)Insert(top,1);else if(Y>0)Y--;break;
        case 'c':Reset();break;
      }
    }
    void Reset(){pen=Blank();screen=Make(Cols,Rows);main=null;Alternate=false;X=Y=top=0;bottom=Rows-1;CursorVisible=autoWrap=Blink=true;Shape=Mouse=0;MouseSgr=false;AppCursor=Bracketed=graphics=wrapNext=false;}
    void Save(){savedX=X;savedY=Y;savedPen=pen;}
    void Restore(){X=Clamp(savedX,0,Cols-1);Y=Clamp(savedY,0,Rows-1);pen=savedPen;wrapNext=false;}
    void Osc(){
      string s=args.ToString();
      if(s.StartsWith("0;",StringComparison.Ordinal)||s.StartsWith("2;",StringComparison.Ordinal))Title=s.Substring(2);
    }
    void Clear(int row,int from,int to){for(int i=Math.Max(0,from);i<=to&&i<Cols;i++)screen[row][i]=Empty();}
    void Csi(char c,string raw){
      bool priv=raw.StartsWith("?",StringComparison.Ordinal);
      if(raw.Length>0&&(raw[0]=='>'||raw[0]=='=')){if(c=='c'&&Reply!=null)Reply("\x1b[>0;10;1c");return;}
      if(raw.IndexOf(' ')>=0||raw.IndexOf('!')>=0||raw.IndexOf('$')>=0){if(raw=="!"&&c=='p')Reset();else if(c=='q'&&raw.EndsWith(" ",StringComparison.Ordinal)){int k;Int32.TryParse(raw.Trim(),out k);Shape=k<=2?0:k<=4?1:2;Blink=k==0||k%2==1;}return;}
      var parts=raw.TrimStart('?').Replace(':',';').Split(';');
      var p=new int[parts.Length];
      for(int i=0;i<p.Length;i++){int v;p[i]=Int32.TryParse(parts[i],out v)?Clamp(v,0,99999):-1;}
      int a=p[0],n=a<1?1:a;
      if(c!='m'&&c!='h'&&c!='l'&&c!='n')wrapNext=false;
      switch(c){
        case 'A':Y=Clamp(Y-n,Y>=top?top:0,Rows-1);break;
        case 'B':case 'e':Y=Clamp(Y+n,0,Y<=bottom?bottom:Rows-1);break;
        case 'C':case 'a':X=Clamp(X+n,0,Cols-1);break;
        case 'D':X=Clamp(X-n,0,Cols-1);break;
        case 'E':X=0;Y=Clamp(Y+n,0,Rows-1);break;
        case 'F':X=0;Y=Clamp(Y-n,0,Rows-1);break;
        case 'G':case '`':X=Clamp(n-1,0,Cols-1);break;
        case 'd':Y=Clamp(n-1,0,Rows-1);break;
        case 'H':case 'f':Y=Clamp(n-1,0,Rows-1);X=Clamp((p.Length>1&&p[1]>0?p[1]:1)-1,0,Cols-1);break;
        case 'J':
          if(a<=0){Clear(Y,X,Cols-1);for(int i=Y+1;i<Rows;i++)Clear(i,0,Cols-1);}
          else if(a==1){for(int i=0;i<Y;i++)Clear(i,0,Cols-1);Clear(Y,0,X);}
          else if(a==2)for(int i=0;i<Rows;i++)Clear(i,0,Cols-1);
          else if(a==3)Back.Clear();
          break;
        case 'K':if(a<=0)Clear(Y,X,Cols-1);else if(a==1)Clear(Y,0,X);else Clear(Y,0,Cols-1);break;
        case 'X':Clear(Y,X,X+n-1);break;
        case 'P':{var l=screen[Y];for(int i=X;i<Cols;i++)l[i]=i+n<Cols?l[i+n]:Empty();break;}
        case '@':{var l=screen[Y];for(int i=Cols-1;i>=X;i--)l[i]=i-n>=X?l[i-n]:Empty();break;}
        case 'L':if(Y>=top&&Y<=bottom)Insert(Y,n);break;
        case 'M':if(Y>=top&&Y<=bottom)Remove(Y,n);break;
        case 'S':Scroll(n);break;
        case 'T':Insert(top,n);break;
        case 'r':
          top=Clamp(n-1,0,Rows-1);bottom=p.Length>1&&p[1]>0?Clamp(p[1]-1,0,Rows-1):Rows-1;
          if(bottom<=top){top=0;bottom=Rows-1;}
          X=Y=0;break;
        case 's':if(!priv)Save();break;
        case 'u':if(!priv)Restore();break;
        case 'm':Sgr(p);break;
        case 'n':
          if(Reply!=null){if(a==6)Reply("\x1b["+(Y+1)+";"+(X+1)+"R");else if(a==5)Reply("\x1b[0n");}
          break;
        case 'c':if(Reply!=null)Reply("\x1b[?1;2c");break;
        case 'h':case 'l':if(priv)foreach(int m in p)Mode(m,c=='h');break;
      }
    }
    void Mode(int m,bool on){
      if(m==1)AppCursor=on;
      else if(m==7)autoWrap=on;
      else if(m==25)CursorVisible=on;
      else if(m==12)Blink=on;
      else if(m==1000)Mouse=on?1:0;
      else if(m==1002)Mouse=on?2:0;
      else if(m==1003)Mouse=on?3:0;
      else if(m==1006)MouseSgr=on;
      else if(m==2004)Bracketed=on;
      else if((m==47||m==1047||m==1049)&&on!=Alternate){
        if(on){main=screen;mainX=X;mainY=Y;screen=Make(Cols,Rows);Alternate=true;}
        else{screen=main??Make(Cols,Rows);main=null;X=Clamp(mainX,0,Cols-1);Y=Clamp(mainY,0,Rows-1);Alternate=false;pen=Blank();}
        top=0;bottom=Rows-1;wrapNext=false;
      }
    }
    void Sgr(int[] p){
      for(int i=0;i<p.Length;i++){
        int v=p[i];
        if(v<=0)pen=Blank();
        else if(v==1)pen.style|=1;
        else if(v==2)pen.style|=8;
        else if(v==4)pen.style|=2;
        else if(v==7)pen.style|=4;
        else if(v==3)pen.style|=32;
        else if(v==9)pen.style|=16;
        else if(v==23)pen.style&=unchecked((byte)~32);
        else if(v==29)pen.style&=unchecked((byte)~16);
        else if(v==22)pen.style&=unchecked((byte)~9);
        else if(v==24)pen.style&=unchecked((byte)~2);
        else if(v==27)pen.style&=unchecked((byte)~4);
        else if(v>=30&&v<=37)pen.fg=v-30;
        else if(v==39)pen.fg=-1;
        else if(v>=40&&v<=47)pen.bg=v-40;
        else if(v==49)pen.bg=-1;
        else if(v>=90&&v<=97)pen.fg=v-82;
        else if(v>=100&&v<=107)pen.bg=v-92;
        else if(v==38||v==48){
          int color=-1;
          if(i+2<p.Length&&p[i+1]==5){color=Clamp(p[i+2],0,255);i+=2;}
          else if(i+4<p.Length&&p[i+1]==2){color=0x1000000|Clamp(p[i+2],0,255)<<16|Clamp(p[i+3],0,255)<<8|Clamp(p[i+4],0,255);i+=4;}
          else return;
          if(v==38)pen.fg=color;else pen.bg=color;
        }
      }
    }
  }
}
