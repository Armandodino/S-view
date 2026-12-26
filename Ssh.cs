using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Threading.Tasks;

namespace SView {
  public static class Ssh {
    static bool Name(string s,int max) {
      return !String.IsNullOrEmpty(s)&&s.Length<=max&&Regex.IsMatch(s,@"\A[0-9a-zA-Z_][0-9a-zA-Z_.-]*\z");
    }
    public static void Validate(Target t) {
      IPAddress address;
      if(t==null||t.port<1||t.port>65535||!Name(t.user,64)||
          !(Name(t.host,253)||(!String.IsNullOrEmpty(t.host)&&Regex.IsMatch(t.host,@"\A[0-9a-fA-F:]{2,45}\z")&&IPAddress.TryParse(t.host,out address))))
        throw new Friendly("Adresse, utilisateur ou port SSH invalide.");
    }
    static string Drain(StreamReader reader){
      char[] buffer=new char[2048];
      var text=new StringBuilder();
      int n;
      while((n=reader.Read(buffer,0,buffer.Length))>0) {
          int count=Math.Min(n,16384-text.Length);
          if(count>0)text.Append(buffer,0,count);
      }
      return text.ToString();
    }
    public static object Parse(string output) {
      var m=Regex.Match(output,@"(?m)^LWSMETRICS ([0-9]+) ([0-9]{1,3}) ([0-9]{1,3}) ([0-9]+(?:[.][0-9]+)?)\r?$");
      long uptime;
      int ram,disk;
      double load;
      if(!m.Success||!Int64.TryParse(m.Groups[1].Value,out uptime)
         ||!Int32.TryParse(m.Groups[2].Value,out ram)||ram>100
         ||!Int32.TryParse(m.Groups[3].Value,out disk)||disk>100
         ||!Double.TryParse(m.Groups[4].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out load)
         ||Double.IsInfinity(load)||Double.IsNaN(load))
        throw new Friendly("Les indicateurs demandent un serveur Linux avec /proc, df et awk.");
      return new {uptime=uptime,ram=ram,disk=disk,load=load};
    }
    public static object Measure(Target t) {
      Validate(t);
      string ssh=Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe");
      if(!File.Exists(ssh))throw new Friendly("Le client OpenSSH de Windows n’est pas installé.");
      string command;
      using(var r=new StreamReader(typeof(Ssh).Assembly.GetManifestResourceStream("Linux.txt")))command=r.ReadToEnd();
      string options="-F none -T -a -x -o BatchMode=yes -o StrictHostKeyChecking=yes -o UpdateHostKeys=no -o ClearAllForwardings=yes "+
                     "-o PreferredAuthentications=publickey -o ConnectTimeout=8 -o ConnectionAttempts=1";
      using(var p=new Process()) {
        p.StartInfo=new ProcessStartInfo(ssh,options+" -p "+t.port.ToString(CultureInfo.InvariantCulture)+" -l "+t.user+" -- "+t.host+" sh -s"){
          UseShellExecute=false,CreateNoWindow=true,RedirectStandardInput=true,RedirectStandardOutput=true,RedirectStandardError=true
        };
        p.Start();
        var stdout=Task.Run(()=>Drain(p.StandardOutput));
        var stderr=Task.Run(()=>Drain(p.StandardError));
        try {
            byte[] bytes=Encoding.ASCII.GetBytes(command+"\n");
            p.StandardInput.BaseStream.Write(bytes,0,bytes.Length);
            p.StandardInput.Close();
        }catch(IOException){}
        if(!p.WaitForExit(15000)){
            try{p.Kill();}catch(InvalidOperationException){}
            throw new Friendly("Le serveur SSH n’a pas répondu dans les 15 secondes.");
        }
        if(!Task.WaitAll(new Task[]{stdout,stderr},2500))throw new Friendly("Sortie SSH indisponible.");
        if(p.ExitCode!=0){
          string msg=stderr.Result.ToLowerInvariant();
          if(msg.Contains("host key")||msg.Contains("identification has changed"))
            throw new Friendly("Clé d’hôte inconnue ou modifiée. Vérifiez l’empreinte auprès de LWS avant de l’ajouter à OpenSSH.");
          if(msg.Contains("permission denied"))throw new Friendly("Accès refusé. Vérifiez le compte et la clé de votre agent OpenSSH.");
          throw new Friendly("Contrôle SSH impossible. Vérifiez la connexion et les autorisations Linux.");
        }
        return Parse(stdout.Result);
      }
    }
  }
}
