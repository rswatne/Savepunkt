using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Security.Cryptography;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Markup;
using F=System.Windows.Forms;
partial class Savepunkt {
static void DetectorTest(){
 var first=Directory.CreateDirectory(Path.Combine(store+"-watch","game1")).FullName;
 var second=Directory.CreateDirectory(Path.Combine(store+"-watch","game2")).FullName;
 var detector=new Detector();detector.Include(first);detector.Include(second);detector.Start();
 try{
 File.WriteAllText(Path.Combine(first,"sample.sav"),"game 1");File.WriteAllText(Path.Combine(second,"sample.sav"),"game 2");
 File.WriteAllText(Path.Combine(second,"example.log"),"ignored");
 for(int i=0;i<50&&detector.CountFound()<2;i++){System.Threading.Thread.Sleep(40);detector.Drain();}
 System.Threading.Thread.Sleep(120);detector.Drain();if(detector.CountFound()!=2)throw new Exception("Multi-folder monitoring");
 detector.view.Measure(new Size(920,790));detector.view.Arrange(new Rect(0,0,920,790));
 }finally{detector.Stop(false);detector.view.Close();}
 var item=new SaveEvent{FileName=@"C:\Games\SaveGames\slot.sav"};Recognize(item);
 if(!item.Likely||!Noise(@"C:\Data\Cache\data")||Noise(item.FileName))throw new Exception("Noise");
 var xml=@"<Event><EventData><Data Name='ObjectName'>C:\Games\slot.sav</Data><Data Name='AccessMask'>0x2</Data><Data Name='ProcessName'>C:\Games\sample.exe</Data></EventData></Event>";
 if(WriterFromEvent(xml,@"C:\Games\slot.sav")!="sample.exe"||WriterFromEvent(xml.Replace("0x2","0x1"),@"C:\Games\slot.sav")!=null)throw new Exception("audit");
 #if CHECK
 var path=Path.Combine(first,"sample.sav");picks.Set(first,true);dest=store;
 foreach(bool cancel in new[]{true,false}){
 var d=new Detector();
 var si=new System.Diagnostics.ProcessStartInfo(Path.GetFullPath(@"work\exit74.exe")){UseShellExecute=false,CreateNoWindow=true,WindowStyle=System.Diagnostics.ProcessWindowStyle.Hidden};
 using(var proc=System.Diagnostics.Process.Start(si)){
 var selection=new ProcessChoice{Id=proc.Id,Started=proc.StartTime,Name="Test game"};
 int triggered=0;d.TestArm(selection,first,plan=>{triggered++;if(plan.Files.Single()!=path)throw new Exception("scope");Copy(dest,plan.Roots,t=>{},true,plan,new Job());});
 if(cancel)d.Stop(false);
 proc.WaitForExit();d.Tick();System.Threading.Thread.Sleep(3100);d.Tick();d.Tick();
 var frame=new System.Windows.Threading.DispatcherFrame();
 var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(50)};int count=0;
 timer.Tick+=(s,e)=>{if(++count>50||cancel||triggered>0)frame.Continue=false;};timer.Start();System.Windows.Threading.Dispatcher.PushFrame(frame);timer.Stop();
 if(triggered!=(cancel?0:1))throw new Exception("exit trigger");d.Shutdown();
 }}
 #endif
 Console.WriteLine("Save Detector tests OK");
}
static void TreeTest(string p){
 string path=Directory.CreateDirectory(p+@"\Saved Games").FullName;
 var game=Directory.CreateDirectory(path+@"\id Software\DOOM\base").FullName;
 var other=Directory.CreateDirectory(path+@"\MachineGames\Circle").FullName;
 File.WriteAllText(game+@"\slot.sav","doom");File.WriteAllText(other+@"\slot.sav","other");File.WriteAllText(path+@"\desktop.ini","ignore");
 var log=new List<string>();var root=Branch.Make(path,Walk(path,log,false),log);
 var tree=new BrowserTree(root,picks,()=>{});
 if(tree.Controls.Count!=3)throw new Exception("tree");
 var click=tree.Controls.First();click.IsChecked=true;click.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,click));
 if(!picks.Has(game+@"\slot.sav")||picks.Has(other))throw new Exception("nested click");
 picks.Set(path,true);picks.Set(other,false);picks.Set(path+@"\desktop.ini",false);
 if(picks.State(path)!=null||Sources(path,log).Single()!=game+@"\slot.sav")throw new Exception("partial");
 var copy=Copy(p+@"\tree-out",new[]{path,other,game},s=>{},true).Split('\n')[1];
 if(Index(copy).Count!=1||!Index(copy).Keys.Single().Contains("DOOM"))throw new Exception("tree backup");
 picks.Set(path,false);
 var local=picks.Clone();local.Set(game,true);if(picks.Has(game))throw new Exception("Cancel isolation");picks.Replace(path,local);
 filters[path]=Walk(path,log,false).ToArray();
 if(Sources(path,log).Single()!=game+@"\slot.sav")throw new Exception("app tree");
 var pc=Copy(p+@"\profile-tree",new[]{path},s=>{},true).Split('\n')[1];
 if(Index(pc).Count!=1)throw new Exception("profile selection");
 filters.Remove(path);picks.Set(path,false);
}
static void TestReinstall(string p){
 var old=new Dictionary<string,string>{{"Home",p+@"\Old"},{"Documents",p+@"\Old\Documents"}};
 var now=new Dictionary<string,string>{{"Home",p+@"\New"},{"Documents",p+@"\Redirected\Docs"}};
 string src=p+@"\Old\AppData\LocalLow\Game\Saves";Directory.CreateDirectory(src);
 Directory.CreateDirectory(old["Documents"]);File.WriteAllText(src+@"\slot","abc");File.WriteAllText(old["Documents"]+@"\second.sav","xyz");
 string root=Copy(p+@"\external",new[]{old["Home"]},t=>{}).Split('\n')[1];
 var index=Index(root);
 File.WriteAllLines(Path.Combine(root,"Folders.tsv"),old.Select(x=>x.Key+"\t"+x.Value));
 var map=OldFolders(root,index.Keys);
 var plan=index.Keys.Select(k=>new Entry{Key=k,To=Destination(k,map,now)}).ToList();
 if(!Rebuild(root,index,plan).StartsWith("2 restored")||File.ReadAllText(now["Home"]+@"\AppData\LocalLow\Game\Saves\slot")!="abc"||File.ReadAllText(now["Documents"]+@"\second.sav")!="xyz")throw new Exception("reinstall");
 if(!Rebuild(root,index,plan).Contains("2 existing"))throw new Exception("collision");
 var key=@"C\Users\Previous\AppData\Local\Game\slot";
 if(Destination(key,OldFolders(p,new[]{key}),now)!=now["Home"]+@"\AppData\Local\Game\slot")throw new Exception("legacy");
 var dialog=(Window)ReadWindow("Restore");DialogTheme(dialog);dialog.Measure(new Size(820,570));dialog.Arrange(new Rect(0,0,820,570));
}
static void TestPrograms(string p){
 var root=Directory.CreateDirectory(p+@"\fake\BambuStudio\user").FullName;
 File.WriteAllText(root+@"\profile.json","profile");File.WriteAllText(root+@"\secret.key","skip");
 var cfg=Discover(new Dictionary<string,string>{{"Roaming",p+@"\fake"}},new List<string>(),true).Single();
 filters[root]=cfg.Files;
 var copied=Copy(p+@"\profiles",new[]{root},t=>{}).Split('\n')[1];
 if(!Index(copied).Keys.Single().EndsWith("profile.json")||!File.Exists(copied+@"\Applications.txt"))throw new Exception("app filter");
 bool blocked=false;try{Copy(p+@"\profiles",new[]{p+@"\fake",root},t=>{});}catch{blocked=true;}
 if(!blocked)throw new Exception("overlap");
 filters.Clear();
 var settings=Directory.CreateDirectory(p+@"\fake\MyUnknown").FullName;
 File.WriteAllText(settings+@"\settings.ini","ok");
 File.WriteAllText(settings+@"\password.json","skip");
 if(Discover(new Dictionary<string,string>{{"Local",p+@"\fake"}},new List<string>(),true).Single().Files.Length!=1)throw new Exception("unknown");

 var w1=(Window)ReadWindow("Applications");DialogTheme(w1);w1.Measure(new Size(875,690));w1.Arrange(new Rect(0,0,875,690));
}
static void ThemeTest(){
 var toggle=Get<System.Windows.Controls.Primitives.ToggleButton>("Night");
 var previous=Selected();
 foreach(bool mode in new[]{true,false}){
 toggle.IsChecked=mode;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,toggle));
 w.UpdateLayout();
 if(night!=mode||ReadTheme()!=mode||!previous.SequenceEqual(Selected())||w.Background.ToString()!=Paint("DCE7FC").ToString())throw new Exception("Appearance");
 var gradient=(System.Windows.Media.LinearGradientBrush)Get<Button>("Start").Background; if(gradient.GradientStops[1].Color.ToString()!=(mode?"#FF2068B5":"#FF2063AD"))throw new Exception("Nordic Blue");
 var settings=SettingsWindow();
 var content=(FrameworkElement)settings.Content;
 content.Measure(new Size(650,600));content.Arrange(new Rect(0,0,650,600));content.UpdateLayout();
 var backup=(Button)settings.FindName("BackupPreferences");
 if(backup.ActualHeight<=0 || backup.TranslatePoint(new Point(0,backup.ActualHeight),content).Y>540 || string.IsNullOrWhiteSpace(((TextBlock)settings.FindName("BackupSummary")).Text))throw new Exception("Backup options visibility");
 if(settings.Background.ToString()!=Paint("DCE7FC").ToString())throw new Exception("Dialog theme");
 }
 Console.WriteLine("Theme switch OK");
}

static void TestSettings(){
 var d=SettingsWindow();
 var about=(Expander)d.FindName("AboutSection");var terms=(Expander)d.FindName("Licenses");
 if(((Button)d.FindName("Donate")).IsEnabled!=(DonationUrl.Length>0))throw new Exception("Donation button");
 if(about.IsExpanded||terms.IsExpanded)throw new Exception("Collapsed");
 about.IsExpanded=true;terms.IsExpanded=true;
 d.Measure(new Size(650,600));d.Arrange(new Rect(0,0,650,600));
 var license=((TextBox)d.FindName("Terms")).Text;
 if(!license.Contains("Matthew T. Kennerly")||!license.Contains("MIT License")||!license.Contains("SOFTWARE OR THE USE")&&!license.Contains("DEALINGS IN THE"))throw new Exception("License");
 if(DonationUrl.Length>0 && (string)((Button)d.FindName("Donate")).ToolTip!=DonationUrl)throw new Exception("Donation URL");Console.WriteLine("Settings OK");
}
static void TestNew(){
 store=Path.GetFullPath("work\\session-"+Guid.NewGuid().ToString("N").Substring(0,8));Directory.CreateDirectory(store);
 var path=Directory.CreateDirectory(store+@"\Projects").FullName;
 var file=path+@"\part.3mf";File.WriteAllBytes(file,new byte[1024000]);File.WriteAllText(path+@"\skip.txt","skip");
 var files=Projects(path,new List<string>());if(files.Single()!=file)throw new Exception("project");
 projectRoots.Add(path);filters[path]=files;Add(path,true);picks.Set(path+@"\skip.txt",false);dest=store;
 SaveProfile("Test","profil-test.json");picks.rules.Clear();filters.Clear();ApplyProfile(Saved().Single());
 if(!picks.Has(file)||picks.Has(path+@"\skip.txt")||filters[path].Single()!=file)throw new Exception("profiles");
 File.WriteAllText(path+@"\new.step","abc");var plan=Prepare(new[]{path});if(plan.Total!=1024003||plan.Files.Length!=2||Problem(plan,store)!=""||Problem(plan,path)=="")throw new Exception("space "+Space(store));
 var job=new Job();job.Gate.Reset();
 var task=Task.Run(()=>Copy(store,plan.Roots,t=>{},true,plan,job));
 System.Threading.Thread.Sleep(120);if(task.IsCompleted)throw new Exception("pause");job.Gate.Set();
 if(!task.Result.StartsWith("2 of 2")||job.Done!=plan.Total*3)throw new Exception("transfer");
 var stopped=new Job();stopped.Stop();
 var aborted=new Job();aborted.Gate.Reset();
 var running=Task.Run(()=>Copy(store,plan.Roots,t=>{},true,plan,aborted));
 System.Threading.SpinWait.SpinUntil(()=>aborted.Current==file||aborted.Index>0,1500);
 aborted.Stop();if(!running.Result.StartsWith("Canceled")||Directory.GetFiles(aborted.Root,"*.tmp",SearchOption.AllDirectories).Length!=0)throw new Exception("interrupted job");
 PreviewDialog(plan);
 Remember();Remember();
 if(!Copy(store,plan.Roots,t=>{},true,plan,stopped).StartsWith("Canceled"))throw new Exception("cancel");
 Record(job.Root,"OK",job.VerifiedBytes);if(HistoryLines().Length!=1)throw new Exception("history");
 StackPanel a,b;var dialog=Sheet("Test",out a,out b);Note(a,"Test");Act(b,"OK",()=>{});dialog.Measure(new Size(720,580));
 Console.WriteLine("Backup tests OK");
}
static void TestFrame(){TestSettings();
 var handle=new System.Windows.Interop.WindowInteropHelper(w).EnsureHandle();
 int value;int hr=DwmGetWindowAttribute(handle,35,out value,4);
 Console.WriteLine("Set caption HRESULT "+captionResult);
 if(hr==0&&value!=0xFCE7DC)throw new Exception("Caption color");
 var grid=Get<Grid>("Main");
 foreach(var width in new[]{960,1160}){
 grid.Measure(new Size(width,620));grid.Arrange(new Rect(0,0,width,620));grid.UpdateLayout();
 foreach(var name in new[]{"FindGames","Special","Personal","Library","Overview","History","Profiles","Apps","Start","Extra","AddFiles","Sort","Reinstall","Preview","Target","Recover","Settings"}){
 var b=Get<Button>(name);if(b.ActualWidth<45||b.ActualHeight<20)throw new Exception("Layout "+name);
 }
 }
}
static void TestSizes(){
 var p=Directory.CreateDirectory(Path.Combine(store,"size-test")).FullName;
 var sub=Directory.CreateDirectory(Path.Combine(p,"sub")).FullName;
 var file=Path.Combine(sub,"sample.sav");File.WriteAllBytes(file,new byte[2048]);Add(p,false);
 var c=Items().Last();c.ApplyTemplate();
 Action wait=()=>{
 var frame=new System.Windows.Threading.DispatcherFrame();
 var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};int ticks=0;
 timer.Tick+=(o,e)=>{if(!calculating||++ticks>250)frame.Continue=false;};timer.Start();
 System.Windows.Threading.Dispatcher.PushFrame(frame);timer.Stop();w.UpdateLayout();
 };
 wait();
 var text=(TextBlock)c.Template.FindName("SizeValue",c);
 if(c.Uid!="2 KB"||text.Text!="2 KB")throw new Exception("Initial size "+c.Uid+" "+text.Text);
 picks.Set(p,true);SyncRows();picks.Set(p,false);SyncRows();
 if(text.Text!="2 KB")throw new Exception("Selection reset size");
 File.WriteAllBytes(Path.Combine(p,"other.sav"),new byte[1024]);QueueSize(c);wait();
 if(text.Text!="3 KB"||MeasureFolder(p,new[]{file})!="2 KB"||MeasureFolder(p+"missing",null)!="N/A")throw new Exception("Refresh size "+text.Text);
 Console.WriteLine("Size tests OK");
}
static void StorageTest(){
 string prev=store,local=localStore,external=portableStore;
 try{
 localStore=prev;portableStore=Path.Combine(prev,"USB","Data");StartStorage();
 if(portable)throw new Exception("local");
 Remember();var original=File.ReadAllText(Path.Combine(prev,"session.json"));
 EnablePortable(true);StartStorage();
 if(!portable||!Saved().Any()||!HistoryLines().Any()||!File.Exists(Path.Combine(store,themeFile)))throw new Exception("portable import");
 var moved=Path.Combine(prev,"USB2");
 Directory.Move(Path.GetDirectoryName(portableStore),moved);portableStore=Path.Combine(moved,"Data");StartStorage();
 if(!portable||!store.StartsWith(moved))throw new Exception("portable relocation");
 SaveProfile("USB session","session.json");WriteLocal(themeFile,"dark");Record(moved,"OK",1);
 if(!ReadTheme()||File.ReadAllText(Path.Combine(prev,"session.json"))!=original)throw new Exception("isolation");
 var settings=SettingsWindow();if(!((TextBlock)settings.FindName("StorePath")).Text.Contains("USB2"))throw new Exception("storage label");
 DisablePortable();StartStorage();if(portable||store!=prev)throw new Exception("disable");
 EnablePortable(false);StartStorage();
 if(!portable||!File.ReadAllText(Path.Combine(store,"session.json")).Contains("USB session"))throw new Exception("reuse");
 Console.WriteLine("Portable storage OK");
 }finally{localStore=local;portableStore=external;store=prev;portable=false;}
}

}
