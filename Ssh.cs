using System;
using System.IO;
using System.Diagnostics;
using System.Globalization;
using System.Reflection;
using System.Text;
using System.Text.RegularExpressions;
using System.Net;
using System.Linq;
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
    public static string[] Paths(string value){
      var items=(value??"").Replace("\r\n","\n").Split('\n').Select(s=>s.Trim()).Where(s=>s.Length!=0).Distinct().ToArray();
      if(items.Length>16)throw new Friendly("Indiquez 16 chemins au maximum.");
      foreach(string s in items)
        if(s.Length>240||!s.StartsWith("/")||s.Contains("'")||s.Any(Char.IsControl)||s.Split('/').Contains(".."))
          throw new Friendly("Chaque chemin doit être absolu, sans apostrophe, caractère de contrôle ni segment parent.");
      return items;
    }
    public static string FileChecks(string value){
      var script=new StringBuilder();
      foreach(var s in Paths(value)){
        // Un nom littéral par test, sans expansion du shell.
        script.Append("f='").Append(s).Append("'\n")
          .Append("if [ ! -e \"$f\" ]; then r=absent; elif [ ! -f \"$f\" ]; then r=type; elif [ ! -r \"$f\" ]; then r=denied; elif [ ! -s \"$f\" ]; then r=empty; else r=ok; fi\nprintf 'SVFILE %s\\n' \"$r\"\n");
      }
      return script.ToString();
    }
    public static Metrics ReadMetrics(string output,int count){
      var obj=Parse(output);
      var m=Json.Create().Deserialize<Metrics>(Json.Create().Serialize(obj));
      var n=Regex.Match(output,@"(?m)^SVNET ([0-9]+) ([0-9]+) ([0-9]+) ([0-9]+)\r?$");
      if(!n.Success||!int.TryParse(n.Groups[1].Value,out m.cpu)||m.cpu>100||
        !long.TryParse(n.Groups[2].Value,out m.rx)||!long.TryParse(n.Groups[3].Value,out m.tx)||!long.TryParse(n.Groups[4].Value,out m.errors))
          throw new Friendly("Compteurs Linux indisponibles ou réinitialisés. Relancez le relevé.");
      var total=Regex.Match(output,@"(?m)^SVCOUNT ([0-9]+[.][0-9]+) [0-9]+ [0-9]+ ([0-9]+) ([0-9]+) ([0-9]+)\r?$");
      if(total.Success&&(!Double.TryParse(total.Groups[1].Value,NumberStyles.AllowDecimalPoint,CultureInfo.InvariantCulture,out m.stamp)
          ||!long.TryParse(total.Groups[2].Value,out m.received)||!long.TryParse(total.Groups[3].Value,out m.sent)||!long.TryParse(total.Groups[4].Value,out m.lost)))
        throw new Friendly("Compteurs de trafic incorrects.");
      foreach(Match x in Regex.Matches(output,@"(?m)^SVDISK ([0-9]{1,3}) ([0-9]{1,16}) ([0-9]{1,16}) (/[^\r\n]{0,200})\r?$"))
        m.disks.Add(new Disk{percent=Math.Min(100,Int32.Parse(x.Groups[1].Value)),used=Int64.Parse(x.Groups[2].Value)*1024,total=Int64.Parse(x.Groups[3].Value)*1024,path=x.Groups[4].Value});
      foreach(Match x in Regex.Matches(output,@"(?m)^SVPROC ([0-9.]{1,7}) ([0-9.]{1,7}) ([^\r\n]{1,60})\r?$"))
        m.processes.Add(new Process1{cpu=x.Groups[1].Value,ram=x.Groups[2].Value,name=x.Groups[3].Value});
      m.failed=Regex.Matches(output,@"(?m)^SVFAIL ([^\s]{1,80})\r?$").Cast<Match>().Select(x=>x.Groups[1].Value).ToArray();
      var cores=Regex.Match(output,@"(?m)^SVCORE ([0-9]{1,4})\r?$");if(cores.Success)m.cores=Int32.Parse(cores.Groups[1].Value);
      m.files=Regex.Matches(output,@"(?m)^SVFILE (ok|absent|type|denied|empty)\r?$").Cast<Match>().Select(x=>x.Groups[1].Value).ToArray();
      if(m.files.Length!=count)throw new Friendly("Contrôle des fichiers incomplet.");
      return m;
    }
    public static string Exe(){
      string ssh=Path.Combine(Environment.SystemDirectory,"OpenSSH","ssh.exe");
      if(!File.Exists(ssh))throw new Friendly("Le client OpenSSH de Windows n’est pas installé. Ajoutez-le dans Paramètres Windows, Fonctionnalités facultatives.");
      return ssh;
    }
    public static string KeyFile(string path){
      path=(path??"").Trim().Trim('"');
      if(path=="")return "";
      if(path.Length>240||path.IndexOfAny(new[]{'"','%','\r','\n'})>=0||path.StartsWith("-",StringComparison.Ordinal))throw new Friendly("Chemin de clé SSH invalide.");
      return path;
    }
    /// Clés privées présentes dans le dossier habituel d’OpenSSH. Seuls les noms sont lus.
    public static string[] Keys(){
      try{
        string d=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),".ssh");
        return Directory.Exists(d)?Directory.GetFiles(d,"*.pub").Select(f=>f.Substring(0,f.Length-4)).Where(File.Exists).OrderBy(f=>f).ToArray():new string[0];
      }catch(IOException){return new string[0];}catch(UnauthorizedAccessException){return new string[0];}
    }
    /// Ligne de commande du terminal : chaque valeur est validée, aucune commande distante n’est ajoutée.
    public static string Shell(Record r){
      var t=new Target{host=r.host,port=r.port,user=r.shell==""?r.user:r.shell};Validate(t);
      string key=KeyFile(r.key);
      return "-t "+(key==""?"":"-i \""+key+"\" -o IdentitiesOnly=yes ")+"-o ServerAliveInterval=30 -p "+t.port.ToString(CultureInfo.InvariantCulture)+" -l "+t.user+" -- "+t.host;
    }
    public static Metrics Measure(Target t,string files="") {
      Validate(t);
      string ssh=Exe();
      string command;
      using(var r=new StreamReader(typeof(Ssh).Assembly.GetManifestResourceStream("Linux.txt")))command=r.ReadToEnd();
      command=command.Replace("\r","")+"\n"+FileChecks(files);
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
            byte[] bytes=Encoding.UTF8.GetBytes(command+"\n");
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
            throw new Friendly("Clé d’hôte inconnue ou modifiée. Vérifiez l’empreinte auprès de l’administrateur avant de l’ajouter à OpenSSH.");
          if(msg.Contains("permission denied"))throw new Friendly("Accès refusé. Vérifiez le compte et la clé de votre agent OpenSSH.");
          throw new Friendly("Contrôle SSH impossible. Vérifiez la connexion et les autorisations Linux.");
        }
        return ReadMetrics(stdout.Result,Paths(files).Length);
      }
    }
  }
}
