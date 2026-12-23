using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
partial class Savepunkt {
 static void ExitIntegration(){
  string old=store;var options=prefs;
  try{
   prefs=new Options();
   string dir=Path.GetFullPath(@"work\exit"+Guid.NewGuid().ToString("N").Substring(0,6));
   store=Directory.CreateDirectory(dir+@"\store").FullName;
   string source=Directory.CreateDirectory(dir+@"\src").FullName;
   File.WriteAllText(source+@"\game.sav","data");
   string destFolder=Directory.CreateDirectory(dir+@"\dst").FullName;
   var p=new Profile{Name="Fixture",Target=destFolder,Paths=new[]{source},Filters=new Dictionary<string,string[]>(),Labels=new Dictionary<string,string>(),Rules=new Dictionary<string,bool>{{source,true}}};
   StoreProfile(p);var file=Saved().Single();p=ReadProfile(file);
   var exe=System.Reflection.Assembly.GetExecutingAssembly().Location;
   var worker=Path.Combine(dir,"Fixture.exe");File.Copy(exe,worker);
   WriteRule(file,new ExitRule{Program=worker,Selection=RuleId(p)});
   var rule=rulesByProfile.Values.Single();
   using(var proc=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(worker,"--fixture"){UseShellExecute=false,CreateNoWindow=true})){
    System.Windows.Interop.ComponentDispatcher.PushModal();
    try{
     WatchGames();Require(rule.Running,"Exact process match");
     Require(proc.WaitForExit(6000),"Fixture exit");
     WatchGames();Require(rule.Pending&&Backups(destFolder).Length==0,"Wait for modal dialog");
    }finally{System.Windows.Interop.ComponentDispatcher.PopModal();}
   }
   WatchGames();var deadline=DateTime.UtcNow.AddSeconds(12);
   while(occupied&&DateTime.UtcNow<deadline){
    var frame=new System.Windows.Threading.DispatcherFrame();
    w.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background,new Action(()=>frame.Continue=false));
    System.Windows.Threading.Dispatcher.PushFrame(frame);System.Threading.Thread.Sleep(10);
   }
   WatchGames();Require(!occupied&&Backups(destFolder).Length==1&&VerifyBackup(Backups(destFolder)[0],new Job()).Count==1,"Single verified exit copy");
  }finally{rulesByProfile.Clear();prefs=options;store=old;}
 }
 static void LibraryTests(){
  var old=store;var options=prefs;
  var root=Path.GetFullPath(@"work\lib"+Guid.NewGuid().ToString("N").Substring(0,5));
  try{
   prefs=new Options();store=Directory.CreateDirectory(root+@"\data").FullName;
   var src=Directory.CreateDirectory(root+@"\saves").FullName;
   var dst=Directory.CreateDirectory(root+@"\out").FullName;
   var one=src+@"\slot.sav";var two=src+@"\other.sav";
   File.WriteAllText(one,"old");File.WriteAllText(two,"old");
   var p=new Profile{Name="Example",Target=dst,Paths=new[]{src},Rules=new Dictionary<string,bool>{{src,true}},Filters=new Dictionary<string,string[]>(),Labels=new Dictionary<string,string>{{src,"Saves"}}};
   StoreProfile(p);string path=Saved().Single();p=ReadProfile(path);
   p.Favorite=true;p.Name="New title";StoreProfile(p,path);Require(ReadProfile(path).Favorite&&ReadProfile(path).Name==p.Name,"Edit profile");
   StoreProfile(p);Require(Saved().Length==2,"Duplicate profile");
   var scope=new Scope(p);var plan=scope.Scan();var j=new Job();
   Require(Health(plan,null,j)=="Not backed up"&&Duplicates(plan,j)[0].StartsWith("1 identical"),"Duplicates and missing backup");
   GameCopy(p,plan,j);var errors=new List<string>();var first=Snapshots(scope,errors).Single();
   Require(Health(plan,first,j)=="Protected","Health digest");
   File.WriteAllText(one,"new");
   Require(Health(scope.Scan(),first,j)=="Changes detected","Same-size edit");
   GameCopy(p,scope.Scan(),new Job());var versions=Snapshots(scope,errors);
   Require(versions.Count==2&&CompareIndexes(first.Files,versions.First(x=>x.Root!=first.Root).Files).Count==2,"Game timeline");
   var items=RestorePlan(first.Root,first.Files,"",null);
   RestoreWithSafety(first.Root,items,null,j);
   Require(File.ReadAllText(one)=="new","Default keep existing");
   RestoreWithSafety(first.Root,items,dst,j);
   var safety=Directory.GetDirectories(dst,"Before-restore-*").Single();
   Require(File.ReadAllText(one)=="old"&&File.ReadAllText(Path.Combine(safety,one.Remove(1,1)))=="new"&&VerifyBackup(safety,j).Count==1,"Independent safety copy");
   File.WriteAllText(one,"preserve");File.WriteAllText(items.Last().Source,"damaged");
   bool failed=false;try{RestoreWithSafety(first.Root,items,dst,j);}catch(IOException){failed=true;}
   Require(failed&&File.ReadAllText(one)=="preserve","Preflight blocks corrupt restore");
   var rule=new ExitRule{Selection=RuleId(p),Program=@"C:\Games\Example.exe"};
   WriteRule(path,rule);rulesByProfile.Clear();ReadRules();rule=rulesByProfile.Values.Single();
   Require(!rule.Observe(false)&&!rule.Observe(true)&&rule.Observe(false),"Persistent exit trigger");
   p.Target=src;Require(RuleId(p)!=rule.Selection,"Rule invalidation");ForgetRule(path);
   Require(rulesByProfile.Count==0,"Remove rule");
   var panel=new StackPanel();ManageProfiles(w,panel);panel.Measure(new Size(650,800));
   Require(panel.Children.Count>=2,"Profile controls");
  }finally{store=old;prefs=options;}
 }
}
