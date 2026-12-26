using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

namespace SView {
  // Pseudo-console de Windows (Windows 10 1809 ou plus récent). Le programme lancé croit être dans un vrai terminal.
  public sealed class Pty : IDisposable {
    [StructLayout(LayoutKind.Sequential)] struct Coord{public short x,y;}
    [StructLayout(LayoutKind.Sequential,CharSet=CharSet.Unicode)] struct Startup{
      public int cb;public IntPtr reserved,desktop,title;
      public int x,y,w,h,cx,cy,fill,flags;public short show,reserved2;public IntPtr reserved3,input,output,error;
    }
    [StructLayout(LayoutKind.Sequential)] struct StartupEx{public Startup info;public IntPtr attributes;}
    [StructLayout(LayoutKind.Sequential)] struct ProcessInfo{public IntPtr process,thread;public int pid,tid;}
    [DllImport("kernel32.dll",SetLastError=true)] static extern int CreatePseudoConsole(Coord size,SafeFileHandle input,SafeFileHandle output,uint flags,out IntPtr console);
    [DllImport("kernel32.dll")] static extern int ResizePseudoConsole(IntPtr console,Coord size);
    [DllImport("kernel32.dll")] static extern void ClosePseudoConsole(IntPtr console);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool CreatePipe(out SafeFileHandle read,out SafeFileHandle write,IntPtr security,int size);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool InitializeProcThreadAttributeList(IntPtr list,int count,int flags,ref IntPtr size);
    [DllImport("kernel32.dll",SetLastError=true)] static extern bool UpdateProcThreadAttribute(IntPtr list,uint flags,IntPtr attribute,IntPtr value,IntPtr size,IntPtr previous,IntPtr result);
    [DllImport("kernel32.dll")] static extern void DeleteProcThreadAttributeList(IntPtr list);
    [DllImport("kernel32.dll",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CreateProcessW(string app,StringBuilder command,IntPtr pa,IntPtr ta,bool inherit,uint flags,IntPtr env,string folder,ref StartupEx startup,out ProcessInfo info);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle,uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process,out uint code);
    [DllImport("kernel32.dll")] static extern bool TerminateProcess(IntPtr process,uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);
    IntPtr console,process;
    FileStream input,output;
    readonly object gate=new object();
    bool closed;
    /// Données reçues, sur un fil de lecture.
    public Action<byte[],int> Received;
    /// Fin du programme, sur un fil d'attente.
    public Action<uint> Exited;
    public void Start(string exe,string arguments,int cols,int rows){
      SafeFileHandle inRead,inWrite,outRead,outWrite;
      if(!CreatePipe(out inRead,out inWrite,IntPtr.Zero,0)||!CreatePipe(out outRead,out outWrite,IntPtr.Zero,0))throw new Friendly("Windows n’a pas pu préparer le terminal.");
      try{
        int hr;
        try{hr=CreatePseudoConsole(new Coord{x=(short)cols,y=(short)rows},inRead,outWrite,0,out console);}
        catch(EntryPointNotFoundException){throw new Friendly("Le terminal intégré demande Windows 10 version 1809 ou plus récent.");}
        if(hr!=0)throw new Friendly("Windows n’a pas pu ouvrir le terminal.");
      }catch{inWrite.Dispose();outRead.Dispose();throw;}
      finally{inRead.Dispose();outWrite.Dispose();}
      input=new FileStream(inWrite,FileAccess.Write,1);output=new FileStream(outRead,FileAccess.Read,1);
      IntPtr size=IntPtr.Zero,list=IntPtr.Zero;
      try{
        InitializeProcThreadAttributeList(IntPtr.Zero,1,0,ref size);
        list=Marshal.AllocHGlobal(size);
        var s=new StartupEx{attributes=list};s.info.cb=Marshal.SizeOf(typeof(StartupEx));
        s.info.flags=0x100; // descripteurs standards vides : ils viennent de la pseudo-console
        if(!InitializeProcThreadAttributeList(list,1,0,ref size)||!UpdateProcThreadAttribute(list,0,(IntPtr)0x00020016,console,(IntPtr)IntPtr.Size,IntPtr.Zero,IntPtr.Zero))
          throw new Friendly("Windows n’a pas pu préparer le terminal.");
        ProcessInfo info;
        string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
        if(!CreateProcessW(exe,new StringBuilder("\""+exe+"\" "+arguments),IntPtr.Zero,IntPtr.Zero,false,0x00080000,IntPtr.Zero,home,ref s,out info))
          throw new Friendly("Le programme du terminal n’a pas pu démarrer.");
        CloseHandle(info.thread);process=info.process;
        DeleteProcThreadAttributeList(list);
      }catch{Dispose();throw;}
      finally{if(list!=IntPtr.Zero)Marshal.FreeHGlobal(list);}
      new Thread(ReadLoop){IsBackground=true,Name="Terminal lecture"}.Start();
      new Thread(WaitLoop){IsBackground=true,Name="Terminal attente"}.Start();
    }
    void ReadLoop(){
      var buffer=new byte[16384];
      try{
        int n;
        while((n=output.Read(buffer,0,buffer.Length))>0){
          var copy=new byte[n];Buffer.BlockCopy(buffer,0,copy,0,n);
          var f=Received;if(f!=null)f(copy,n);
        }
      }catch(IOException){}catch(ObjectDisposedException){}catch(OperationCanceledException){}
      finally{try{output.Dispose();}catch(IOException){}}
    }
    void WaitLoop(){
      WaitForSingleObject(process,0xffffffff);
      uint code;GetExitCodeProcess(process,out code);
      Thread.Sleep(150); // laisse arriver les derniers caractères
      Shut();
      CloseHandle(process);
      var f=Exited;if(f!=null)f(code);
    }
    public void Write(byte[] data){
      lock(gate){
        if(closed||input==null)return;
        try{input.Write(data,0,data.Length);input.Flush();}catch(IOException){}
      }
    }
    public void Resize(int cols,int rows){
      lock(gate){if(!closed&&console!=IntPtr.Zero)ResizePseudoConsole(console,new Coord{x=(short)cols,y=(short)rows});}
    }
    void Shut(){
      IntPtr c;
      lock(gate){if(closed)return;closed=true;c=console;console=IntPtr.Zero;}
      if(c!=IntPtr.Zero)ClosePseudoConsole(c);
      if(input!=null)try{input.Dispose();}catch(IOException){}
    }
    public void Dispose(){
      Received=null;Exited=null;
      if(process!=IntPtr.Zero&&!closed)TerminateProcess(process,1); // le fil d'attente ferme ensuite la console
      else Shut();
    }
  }
}
