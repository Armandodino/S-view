using System;
using System.IO;
using System.Security.Cryptography;
using System.Diagnostics;
using SView;

class UpdateTests {
  static void Expect(bool ok,string check){if(!ok)throw new Exception(check);}
  static void Reject(ReleaseData r){
    try{UpdateManager.Select(r);}catch(Friendly){return;}
    throw new Exception("Métadonnées invalides acceptées");
  }
  static int Main(string[] args){
    try{
      var current=new Version("0.2.0");
      var tag="v0.2.1";
      string root="https://github.com/"+UpdateManager.Source+"/releases/";
      string url=root+"download/"+tag+"/"+UpdateManager.Asset;
      byte[] content=new byte[]{1,2,3,4};
      string hash;
      using(var sha=SHA256.Create())hash="sha256:"+BitConverter.ToString(sha.ComputeHash(content)).Replace("-","").ToLowerInvariant();
      var a=new ReleaseFile{name=UpdateManager.Asset,state="uploaded",size=4,digest=hash,browser_download_url=url};
      var r=new ReleaseData{tag_name=tag,assets=new[]{a},html_url=root+"tag/"+tag};
      Expect(UpdateManager.Newer(r,current)==new Version("0.2.1")&&UpdateManager.Select(r)==a,"Nouvelle version");
      foreach(string invalid in new[]{"v0.2.0","v0.1.8","v0.3.0-rc1","v3.0","v0.03.0","v1.2.3.4","v1.2.3\n",null}){
        r.tag_name=invalid;Expect(UpdateManager.Newer(r,current)==null,"Étiquette invalide");
      }
      r.tag_name=tag;r.draft=true;Expect(UpdateManager.Newer(r,current)==null,"Brouillon");
      r.draft=false;r.prerelease=true;Expect(UpdateManager.Newer(r,current)==null,"Préversion");r.prerelease=false;
      r.assets=new[]{a,a};Reject(r);r.assets=new[]{a};
      a.digest=null;Reject(r);a.digest=hash;
      a.browser_download_url=url.Replace("Armandodino","intrus");Reject(r);a.browser_download_url=url;
      a.size=67108865;Reject(r);a.size=4;
      a.name="autre.exe";Reject(r);a.name=UpdateManager.Asset;
      Expect(!UpdateManager.Allowed(new Uri("https://github.com.exemple.org/a")),"Hôte");
      Expect(!UpdateManager.Allowed(new Uri("http://github.com/a")),"HTTPS");
      Expect(!UpdateManager.Allowed(new Uri("https://github.com:8000/a")),"Port");
      Expect(UpdateManager.Allowed(new Uri("https://release-assets.githubusercontent.com/blob")),"Redirection GitHub");
      Expect(UpdateManager.Match(new MemoryStream(content),a),"Intégrité");
      content[1]=0;
      Expect(!UpdateManager.Match(new MemoryStream(content),a),"Données altérées");
      Expect(UpdateManager.Arguments(@"C:\S view",true)=="/SILENT /NORESTART /SP- /RELANCE=1 /DIR=\"C:\\S view\"","Réouverture après installation");
      Expect(!UpdateManager.Arguments("x",false).Contains("RELANCE"),"Installation à la fermeture");
      if(args.Length==1){
        var info=FileVersionInfo.GetVersionInfo(Path.GetFullPath(args[0]));
        var version=typeof(UpdateManager).Assembly.GetName().Version;
        Expect((info.ProductName??"").Trim()=="S-view"&&info.FileMajorPart==version.Major&&info.FileMinorPart==version.Minor&&info.FileBuildPart==version.Build&&info.FilePrivatePart==0,"Version incohérente du Setup");
        var staged=Path.Combine(Environment.CurrentDirectory,"native","update-test.part");
        Directory.CreateDirectory(Path.GetDirectoryName(staged));
        File.Copy(args[0],staged,true);
        var bytes=File.ReadAllBytes(staged);
        using(var sha=SHA256.Create())a.digest="sha256:"+BitConverter.ToString(sha.ComputeHash(bytes)).Replace("-","");
        a.size=bytes.Length;
        Expect(UpdateManager.VerifiedFile(staged,a,new Version(version.ToString(3))),"Fichier en attente");
        Expect(!UpdateManager.VerifiedFile(staged,a,new Version("9.9.9")),"Mauvaise version");
        File.Delete(staged);
      }
      Console.WriteLine("OK - mises à jour, origine, version, taille, intégrité et refus des fichiers invalides.");return 0;
    }catch(Exception e){Console.Error.WriteLine(e);return 1;}
  }
}
