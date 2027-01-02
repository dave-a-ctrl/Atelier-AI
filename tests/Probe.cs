using System;
class Probe {
 public static int Main(string[] args){
 if(args.Length>0&&args[0]=="--test-args"){
 Console.OutputEncoding=new System.Text.UTF8Encoding(false);
 for(int i=1;i<args.Length;i++)Console.WriteLine(args[i]);
 return 0;
 }
 if(args.Length==1&&args[0]=="--test-fin"){
 Console.InputEncoding=new System.Text.UTF8Encoding(false);
 Console.WriteLine("PROBE_READY");
 var line=Console.ReadLine();
 var parts=line.Split('"');
 if(parts.Length!=3||!line.Contains("rapport de reprise")||!line.Contains("ATELIER-V1")||!line.Contains("FIN-ATELIER"))return 2;
 var folder=System.IO.Path.Combine(Environment.CurrentDirectory,"Rapports");
 if(System.IO.Path.GetDirectoryName(parts[1])!=folder||!parts[1].EndsWith(".md"))return 3;
 System.IO.Directory.CreateDirectory(folder);
 using(var f=new System.IO.StreamWriter(System.IO.File.Open(parts[1],System.IO.FileMode.CreateNew)))f.WriteLine("ATELIER-V1\nPERMANENT: Test permanent\nETAT: Test immédiat\nSUITE: Valider\nAVANCEMENT: en attente\nRENDUS: Rapports\nLIEN: Archive | Rapports\nFIN-ATELIER\n# Détail privé de test");
 return 0;
 }
 if(args.Length>0&&args[0]=="--test-codex"){
 if(args.Length!=3||args[1]!="--no-daemon")return 4;
 args=new[]{args[2]};
 }
 if(args.Length!=1||args[0]!=Environment.GetEnvironmentVariable("ATELIER_REPRISE"))return 1;
 Console.WriteLine("PROMPT_OK");
 return 0;
 }
}
