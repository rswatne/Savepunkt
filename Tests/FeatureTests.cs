using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
partial class Savepunkt {
 static void Require(bool ok,string label){if(!ok)throw new Exception(label);Console.WriteLine(label+" OK");}
 static void FeatureTests(string path){
  var saved=prefs;
  var prior=picks;
  try{
   prefs=new Options{Smart=true,Exclude="*.tmp;cache"};
   var src=Directory.CreateDirectory(path+@"\s").FullName;
   var dst=Directory.CreateDirectory(path+@"\d").FullName;
   Directory.CreateDirectory(src+@"\Cache");
   foreach(string file in new[]{"one","two","three","a.tmp",@"Cache\skip"})File.WriteAllText(Path.Combine(src,file),file);
   var roots=new[]{src};picks=new Picks();picks.Set(src,true);
   var plan=Prepare(roots);
   Require(plan.Files.Length==3,"Exclusions");
   var first=Copy(dst,roots,t=>{},true,plan,new Job()).Split('\n')[1];
   File.WriteAllText(src+@"\two","TWO");File.Move(src+@"\three",src+@"\four");
   var second=Copy(dst,roots,t=>{},true,Prepare(roots),new Job()).Split('\n')[1];
   Require(File.ReadAllText(second+@"\Report.txt").Contains("hard links: 1"),"NTFS reuse");
   Require(VerifyBackup(second,new Job()).Count==1,"Verify");
   Require(CompareBackups(first,second)[0]=="1 added   ·   1 changed   ·   1 removed","Compare");
   Require(Managed(second)&&Backups(dst).Length==2,"Retention");
   File.WriteAllText(second+@"\unrelated","keep");Require(!Managed(second),"Cleanup guard");
   Pack(second,path+@"\ok.zip",new Job());
   var key=Index(second).Keys.Single(k=>k.EndsWith(@"\two"));
   File.WriteAllText(Path.Combine(second,key),"bad");
   Require(VerifyBackup(second,new Job()).Count==2&&VerifyBackup(first,new Job()).Count==1,"Damage detection");
   bool rejected=false;
   try{Pack(second,path+@"\bad.zip",new Job());}catch(IOException){rejected=true;}
   Require(rejected&&!File.Exists(path+@"\bad.zip"),"Reject damaged ZIP");
   var now=new DateTime(2026,1,5,18,0,0);
   var o=new Options{Frequency="Weekly"};
   Require(Due(o,now,false)&&!Due(o,now.AddMinutes(-1),false)&&!Due(o,now.AddDays(1),false),"Weekly");
   o.Frequency="Daily";o.Last="20260105";Require(!Due(o,now,false)&&Due(o,now.AddDays(1),false),"Daily");
   o.Frequency="At sign-in";Require(Due(o,now,true)&&!Due(o,now,false),"Sign-in trigger");
   Require(NewerRelease("{\"tag_name\":\"v9.0.0\"}")!=null && NewerRelease("{\"tag_name\":\"v1.0.0\"}")==null && NewerRelease("{\"tag_name\":\"v"+AppVersion+"\"}")==null,"Version comparison");
   Require(NewerRelease("{\"tag_name\":\"v9.0.0\",\"prerelease\":true}")==null && NewerRelease("{\"draft\":true}")==null,"Skip test releases");
   Require(new Options().Updates && !Json().Deserialize<Options>("{\"Updates\":false}").Updates,"Update preferences");
   TestUpdater(path);
   ShowUpdate(null);
   var notice=Get<System.Windows.Controls.Border>("UpdateNotice");
   Require(notice.Visibility==Visibility.Collapsed,"No unnecessary notice");
   ShowUpdate(new Version("9.0.0"));
   Require(notice.Visibility==Visibility.Visible && Get<System.Windows.Controls.TextBlock>("UpdateMessage").Text.Contains("9.0.0"),"Update notice");
   notice.Visibility=Visibility.Collapsed;
   File.WriteAllText(src+@"\appmanifest_42.acf","\"name\" \"Example\" \"appid\" \"42\"");
   File.WriteAllText(src+@"\demo.item","{\"DisplayName\":\"Example\"}");
   Directory.CreateDirectory(src+@"\Test\Content");File.WriteAllText(src+@"\Test\goggame-42.info","{}");
   var games=new List<Game>();foreach(string name in new[]{"Steam","GOG","Epic","Xbox"})ScanLibrary(src,name,games);
   Require(games.Count==4&&games.First().Id=="42","Four library formats");
  }finally{prefs=saved;picks=prior;}
 }
 static void ScheduleTest(){
  var old=prefs;string oldStore=store,oldDest=dest;var original=picks;string originalName=activeName;
  var root=Path.GetFullPath(@"work\schedule"+Guid.NewGuid().ToString("N").Substring(0,6));
  try{
   store=Directory.CreateDirectory(root+@"\data").FullName;
   dest=Directory.CreateDirectory(root+@"\out").FullName;
   string src=Directory.CreateDirectory(root+@"\input").FullName;
   File.WriteAllText(src+@"\one.sav","synthetic");
   picks=new Picks();Add(src,true);SyncRows();
   prefs=new Options{Frequency="Daily",Time="00:00"};
   prefs.Selection=SelectionId("",false);SaveOptions();SaveProfile("Scheduled","session.json");
   ReadOptions();ApplyProfile(Path.Combine(store,"session.json"));
   Require(SelectionId("",false)==prefs.Selection&&SelectionId("*.sav",false)!=prefs.Selection,"Schedule reload");
   Scheduled();
   var limit=DateTime.UtcNow.AddSeconds(15);
   while(occupied&&DateTime.UtcNow<limit){
    var frame=new System.Windows.Threading.DispatcherFrame();
    w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>frame.Continue=false));
    System.Windows.Threading.Dispatcher.PushFrame(frame);
    System.Threading.Thread.Sleep(10);
   }
   Require(!occupied&&Backups(dest).Length==1&&VerifyBackup(Backups(dest)[0],new Job()).Count==1,"Scheduled copy "+scheduleStatus);
  }finally{prefs=old;store=oldStore;dest=oldDest;picks=original;activeName=originalName;}
 }}
