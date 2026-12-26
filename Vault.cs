using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Text;

namespace SView {
  // Gestionnaire d'identification de Windows. Le secret est chiffré par Windows pour ce compte
  // et reste lié à l'adresse pour laquelle il a été saisi.
  public static class Vault {
    public static Dictionary<string,Login> Memory; // remplace le coffre pendant les tests
    [StructLayout(LayoutKind.Sequential)] struct Credential {
      public uint Flags,Type;
      public IntPtr TargetName,Comment;
      public long LastWritten;
      public uint BlobSize;
      public IntPtr Blob;
      public uint Persist,AttributeCount;
      public IntPtr Attributes,TargetAlias,UserName;
    }
    [DllImport("advapi32.dll",EntryPoint="CredWriteW",SetLastError=true)] static extern bool CredWrite(ref Credential c,uint flags);
    [DllImport("advapi32.dll",EntryPoint="CredReadW",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredRead(string target,uint type,uint flags,out IntPtr c);
    [DllImport("advapi32.dll",EntryPoint="CredDeleteW",CharSet=CharSet.Unicode,SetLastError=true)] static extern bool CredDelete(string target,uint type,uint flags);
    [DllImport("advapi32.dll")] static extern void CredFree(IntPtr c);
    const uint Generic=1,LocalMachine=2;
    /// Clé ouverte par le mot de passe de S-view. Null : aucun mot de passe, ou application verrouillée.
    public static byte[] Key;
    static readonly byte[] Mark={0x53,0x56,0x31,0x00};
    static string Name(string key){return "S-view/"+key;}
    public static string Origin(string url){
      Uri u;
      return Uri.TryCreate(url,UriKind.Absolute,out u)?u.GetLeftPart(UriPartial.Authority).ToLowerInvariant():"";
    }
    public static void Write(string key,Login a){
      string origin=Origin(a.url);
      if(Memory!=null){Memory[key]=new Login{user=a.user,key=a.key,url=origin};return;}
      byte[] secret=Key==null?Encoding.Unicode.GetBytes(a.key):Join(Mark,Guard.Seal(Key,Encoding.UTF8.GetBytes(a.key)));
      if(secret.Length>2560)throw new Friendly("Ce mot de passe est trop long pour le coffre de Windows.");
      var c=new Credential{Type=Generic,Persist=LocalMachine,BlobSize=(uint)secret.Length};
      try{
        c.TargetName=Marshal.StringToHGlobalUni(Name(key));c.UserName=Marshal.StringToHGlobalUni(a.user);c.Comment=Marshal.StringToHGlobalUni(origin);
        c.Blob=Marshal.AllocHGlobal(Math.Max(1,secret.Length));Marshal.Copy(secret,0,c.Blob,secret.Length);
        if(!CredWrite(ref c,0))throw new Friendly("Windows a refusé d’enregistrer le mot de passe. La connexion reste valable pour cette session.");
      }finally{
        if(c.Blob!=IntPtr.Zero){Marshal.Copy(new byte[secret.Length],0,c.Blob,secret.Length);Marshal.FreeHGlobal(c.Blob);}
        Marshal.FreeHGlobal(c.TargetName);Marshal.FreeHGlobal(c.UserName);Marshal.FreeHGlobal(c.Comment);
        Array.Clear(secret,0,secret.Length);
      }
    }
    static byte[] Bytes(IntPtr p,int n){var b=new byte[n];Marshal.Copy(p,b,0,n);return b;}
    static byte[] Join(byte[] a,byte[] b){var r=new byte[a.Length+b.Length];a.CopyTo(r,0);b.CopyTo(r,a.Length);return r;}
    static string Secret(byte[] blob){
      bool sealed1=blob.Length>4&&blob[0]==Mark[0]&&blob[1]==Mark[1]&&blob[2]==Mark[2]&&blob[3]==Mark[3];
      if(!sealed1)return Encoding.Unicode.GetString(blob);
      var body=new byte[blob.Length-4];Array.Copy(blob,4,body,0,body.Length);
      var plain=Guard.Open(Key,body);return plain==null?"":Encoding.UTF8.GetString(plain);
    }
    /// Renvoie null si rien n'est enregistré pour cette adresse précise.
    public static Login Read(string key,string url){
      var a=ReadRaw(key);
      if(a==null||a.url!=Origin(url))return null;
      a.url=url;return a;
    }
    /// Accès enregistré, avec l'adresse d'origine telle qu'elle est liée au secret.
    public static Login ReadRaw(string key){
      Login a=null;
      if(Memory!=null){Login m;if(Memory.TryGetValue(key,out m))a=new Login{user=m.user,key=m.key,url=m.url};}
      else{
        IntPtr p;
        if(!CredRead(Name(key),Generic,0,out p))return null;
        try{
          var c=(Credential)Marshal.PtrToStructure(p,typeof(Credential));
          a=new Login{user=Marshal.PtrToStringUni(c.UserName)??"",key=c.BlobSize==0?"":Secret(Bytes(c.Blob,(int)c.BlobSize)),url=Marshal.PtrToStringUni(c.Comment)??""};
        }finally{CredFree(p);}
      }
      return a==null||a.key==""?null:a;
    }
    public static void Delete(string key){
      if(Memory!=null){Memory.Remove(key);return;}
      CredDelete(Name(key),Generic,0);
    }
  }
}
