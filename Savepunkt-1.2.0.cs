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
[assembly: System.Reflection.AssemblyTitle("Savepunkt")]
[assembly: System.Reflection.AssemblyProduct("Savepunkt")]
[assembly: System.Reflection.AssemblyDescription("Backup and restore for Windows")]
[assembly: System.Reflection.AssemblyVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyFileVersion("1.2.0.0")]
[assembly: System.Reflection.AssemblyInformationalVersion("1.2.0")]
partial class Savepunkt {
static Dictionary<string,string> titles=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
static string Resource(string key){
 using(var r=new StreamReader(typeof(Savepunkt).Assembly.GetManifestResourceStream(key)))return r.ReadToEnd();
}
static void LoadDb(string home,string docs,string roaming,string local){
 var paths=new Dictionary<string,string>{{"<home>",home},{"<winDocuments>",docs},{"<winAppData>",roaming},{"<winLocalAppData>",local},{"<winLocalAppDataLow>",home+@"\AppData\LocalLow"}};
 foreach(var line in Resource("db").Split('\n')){
 var a=line.TrimEnd('\r').Split('\t');if(a.Length!=2)continue;
 string k=a[0];int slash=k.IndexOf('/');
 if(slash>0)k=Path.Combine(paths[k.Substring(0,slash)],k.Substring(slash+1).Replace('/','\\'));
 if(!titles.ContainsKey(k))titles[k]=a[1];
 else if(titles[k]!=a[1])titles[k]="Multiple games";
 }
}
static string Label(string p){
 string title;
 if(known.TryGetValue(p,out title)||titles.TryGetValue(p,out title))return title;
 var name=Path.GetFileName(p);
 var id=name.Equals("remote",StringComparison.OrdinalIgnoreCase)?Path.GetFileName(Path.GetDirectoryName(p)):name;
 if(Number(id))return titles.TryGetValue(id,out title)?title+" · "+id:"Game ID "+id;
 return name;
}
static async void Database(){
  var panel=Get<Grid>("Main");panel.IsEnabled=false;
 try{
 Say("Checking local folders against the game database…");
 var hits=await Task.Run(()=>titles.Keys.Where(p=>p.Contains("\\")&&Directory.Exists(p)&&!LinkedParent(p)).OrderBy(Label).ToArray());
 foreach(var p in hits)Add(p,false);
 Say(hits.Length+" possible matches. Review the contents before copying entire folders.");
 }catch(Exception e){Say(e.Message);}finally{panel.IsEnabled=true;}
}
static bool LinkedParent(string p){
 for(var d=new DirectoryInfo(p);d!=null;d=d.Parent)if(d.Exists&&Link(d.FullName))return true;
 return false;
}


static FileSystemWatcher Observe(string path,Action<string> changed){
 var fs=new FileSystemWatcher(path){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size};
 fs.Created+=(s,e)=>changed(e.FullPath);fs.Changed+=(s,e)=>changed(e.FullPath);fs.Renamed+=(s,e)=>changed(e.FullPath);
 fs.EnableRaisingEvents=true;return fs;
}
class SaveEvent{
 public string FileName,Activity,Game,Writer="Unknown";
 public DateTime When=DateTime.Now;
 public bool Likely;
}
static bool Noise(string path){
 return System.Text.RegularExpressions.Regex.IsMatch(path,@"(?i)(\\(logs?|cache|code cache|gpucache|webcache|shadercache|temp|tmp|crashdumps|node_modules|\.git|savepunkt)\\|\\(desktop\.ini|thumbs\.db)$|\.(tmp|log|etl|dmp|crdownload|part|lock|lck|bak\.tmp|log\.\d+)$)");
}
static void Recognize(SaveEvent item){
 item.Likely=extensions.Contains(Path.GetExtension(item.FileName));
 var dir=Path.GetDirectoryName(item.FileName);
 string title=null;
 while(!string.IsNullOrEmpty(dir)){
 var name=Path.GetFileName(dir);
 if(markers.Contains(name))item.Likely=true;
 if(titles.TryGetValue(dir,out title)){item.Game=title;item.Likely=true;return;}
 if(Number(name)&&titles.TryGetValue(name,out title)){
 var parent=Path.GetDirectoryName(dir);
 if(parent!=null&&(known.ContainsKey(parent)||dir.IndexOf(@"\userdata\",StringComparison.OrdinalIgnoreCase)>=0||dir.IndexOf(@"\Steam\",StringComparison.OrdinalIgnoreCase)>=0)){
 item.Game=title;item.Likely=true;return;
 }}
 if(known.TryGetValue(dir,out title)){item.Game=title+" folder";item.Likely=true;return;}
 dir=Path.GetDirectoryName(dir);
 }
 item.Game=item.Likely?"Possible save":"Other change";
}
static string WriterFromEvent(string xml,string path){
 var doc=new System.Xml.XmlDocument();doc.XmlResolver=null;doc.LoadXml(xml);
 var values=new Dictionary<string,string>();
 foreach(System.Xml.XmlElement el in doc.GetElementsByTagName("Data"))values[el.GetAttribute("Name")]=el.InnerText;
 string file,mask,process;
 if(!values.TryGetValue("ObjectName",out file)||!file.Equals(path,StringComparison.OrdinalIgnoreCase)||!values.TryGetValue("AccessMask",out mask)||!values.TryGetValue("ProcessName",out process)||string.IsNullOrWhiteSpace(process))return null;
 if((Convert.ToUInt32(mask,16)&6)==0)return null;
 return Path.GetFileName(process);
}
static Dictionary<SaveEvent,string> AuditWrites(SaveEvent[] events){
 var hits=new Dictionary<SaveEvent,string>();
 if(events.Length==0)return hits;
 try{
 var map=events.GroupBy(x=>x.FileName,StringComparer.OrdinalIgnoreCase).ToDictionary(g=>g.Key,g=>g.First(),StringComparer.OrdinalIgnoreCase);
 var query=new System.Diagnostics.Eventing.Reader.EventLogQuery("Security",System.Diagnostics.Eventing.Reader.PathType.LogName,"*[System[(EventID=4663) and TimeCreated[timediff(@SystemTime) <= 10000]]]"){ReverseDirection=true};
 using(var reader=new System.Diagnostics.Eventing.Reader.EventLogReader(query)){
 for(int i=0;i<256;i++){
 using(var record=reader.ReadEvent()){
 if(record==null)break;
 if(!record.TimeCreated.HasValue)continue;
 var props=record.Properties;if(props.Count<7)continue;
 SaveEvent item;
 if(!map.TryGetValue(Convert.ToString(props[6].Value),out item)||Math.Abs((record.TimeCreated.Value-item.When).TotalSeconds)>3)continue;
 var writer=WriterFromEvent(record.ToXml(),item.FileName);if(writer==null)continue;
 if(hits.ContainsKey(item)&&hits[item]!=writer)hits[item]="Multiple writers";else hits[item]=writer;
 }
 }
 }
 }catch{}
 return hits;
}
class ProcessChoice{
 public int Id;public DateTime Started;public string Name;
 public override string ToString(){return Name+"   ·   PID "+Id;}
 public System.Diagnostics.Process Connect(){
 var p=System.Diagnostics.Process.GetProcessById(Id);
 try{if(p.StartTime!=Started||p.HasExited)throw new Exception("The process has ended. Refresh the list.");return p;}
 catch{p.Dispose();throw;}
 }
}
class Detector{
 public Window view;
 StackPanel body,actions,folders;
 Button start,stop,review,plus,useSelected,refresh;
 TextBlock status,processInfo;
 CheckBox smart,audit,auto;
 ComboBox games;
 ListBox results;
 List<string> roots=new List<string>();
 List<FileSystemWatcher> monitors=new List<FileSystemWatcher>();
 System.Collections.Concurrent.ConcurrentDictionary<string,SaveEvent> queue=new System.Collections.Concurrent.ConcurrentDictionary<string,SaveEvent>(StringComparer.OrdinalIgnoreCase);
 List<SaveEvent> recent=new List<SaveEvent>();
 System.Windows.Threading.DispatcherTimer pulse=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(450)};
 System.Diagnostics.Process game;
 volatile bool noisy,lost;
 bool active,checking,disposed,armed,finished;
 DateTime? exited;
 string[] sources;
 int skipped;
 public Detector(){
 view=Sheet("Save Detector",out body,out actions);view.Width=Math.Min(920,SystemParameters.WorkArea.Width);view.Height=Math.Min(840,SystemParameters.WorkArea.Height);
 var toolbar=new WrapPanel();body.Children.Add(toolbar);
 plus=Act(toolbar,"＋ Watch folder",()=>{var p=Pick();if(p!=null)Include(p);});
 useSelected=Act(toolbar,"Use selected folders",()=>{foreach(var path in Selected().Where(x=>!directFiles.Contains(x)))Include(path);});
 folders=new StackPanel();body.Children.Add(folders);
 Note(body,"Watch multiple folders and their subfolders. Start monitoring, save in your game, then stop to review the changes.");
 smart=Option("Hide logs, caches and temporary files",true);
 audit=Option("Match file writers using existing Windows audit records",false);
 Note(body,"Writer stays Unknown without matching write events. The selected process below is an exit trigger, not proof that it wrote a file.");
 var line=new DockPanel{Margin=new Thickness(0,8,0,8)};body.Children.Add(line);
 refresh=Act(line,"Refresh games",LoadGames);DockPanel.SetDock(refresh,Dock.Right);
 games=new ComboBox{MinHeight=32,VerticalContentAlignment=VerticalAlignment.Center,Margin=new Thickness(2,4,8,4),MaxDropDownHeight=240};
 line.Children.Add(games);
 auto=Option("Back up the current selection once when the selected game exits",false);
 processInfo=Note(body,Selected().Length+(Selected().Length==1?" selected source   ·   ":" selected sources   ·   ")+(dest??"No backup destination selected"));
 status=Note(body,"Ready",true);
 results=new ListBox{Height=210,Background=Paint("F4F7FF"),Foreground=Paint("19243F"),BorderThickness=new Thickness(0),SelectionMode=SelectionMode.Multiple};
 ScrollViewer.SetHorizontalScrollBarVisibility(results,ScrollBarVisibility.Disabled);body.Children.Add(results);
 Note(body,"Select changed files to add their parent folders to the main list. Added folders are not automatically checked. The latest 500 paths are shown.");
 Act(actions,"Close",view.Close);
 review=Act(actions,"Add selected folders",Review);review.IsEnabled=false;
 stop=Act(actions,"Stop",()=>Stop(false));stop.IsEnabled=false;
 start=Act(actions,"Start monitoring",Start,true);
 view.Closed+=(s,e)=>{disposed=true;Shutdown();};
 pulse.Tick+=(s,e)=>Tick();
 LoadGames();
 }
 CheckBox Option(string text,bool value){
 var box=new CheckBox{Content=text,Foreground=Paint("19243F"),IsChecked=value,Margin=new Thickness(3,5,3,5)};body.Children.Add(box);return box;
 }
 public void Include(string path){
 if(path.Length<=3||!Directory.Exists(path)||LinkedParent(path))throw new Exception("Choose a local subfolder without links.");
 if(roots.Any(p=>Under(path,p)))return;
 roots.RemoveAll(p=>Under(p,path));roots.Add(path);RenderRoots();
 }
 void RenderRoots(){
 folders.Children.Clear();
 foreach(var p in roots){
 var line=new DockPanel();folders.Children.Add(line);
 var remove=Act(line,"Remove",()=>{roots.Remove(p);RenderRoots();});DockPanel.SetDock(remove,Dock.Right);Note(line,p);
 }}
 void LoadGames(){
 var list=new List<ProcessChoice>();int own;using(var current=System.Diagnostics.Process.GetCurrentProcess())own=current.Id;
 foreach(var p in System.Diagnostics.Process.GetProcesses())using(p)try{
 if(p.MainWindowHandle==IntPtr.Zero||p.Id==own)continue;
 list.Add(new ProcessChoice{Id=p.Id,Started=p.StartTime,Name=p.ProcessName});
 }catch{}
 games.Items.Clear();games.Items.Add("No game selected · monitor only");
 foreach(var entry in list.OrderBy(x=>x.Name))games.Items.Add(entry);
 games.SelectedIndex=0;
 }
 public void Capture(string path,string activity){
 if(Under(path,store)||noisy&&Noise(path)){System.Threading.Interlocked.Increment(ref skipped);return;}
 if(queue.Count>=4000){lost=true;return;}
 queue[path]=new SaveEvent{FileName=path,Activity=activity};
 }
 public void Watch(string path){
 var fs=new FileSystemWatcher(path){IncludeSubdirectories=true,NotifyFilter=NotifyFilters.LastWrite|NotifyFilters.FileName|NotifyFilters.Size,InternalBufferSize=32768};
 fs.Created+=(s,e)=>Capture(e.FullPath,"Created");fs.Changed+=(s,e)=>Capture(e.FullPath,"Updated");fs.Renamed+=(s,e)=>Capture(e.FullPath,"Renamed");
 fs.Error+=(s,e)=>lost=true;
 monitors.Add(fs);fs.EnableRaisingEvents=true;
 }
 public void Start(){
 if(roots.Count==0)throw new Exception("Add a folder to watch first.");
 var choice=games.SelectedItem as ProcessChoice;
 armed=auto.IsChecked==true;sources=Selected();
 if(armed){
 if(choice==null||sources.Length==0||string.IsNullOrEmpty(dest)||!Directory.Exists(dest))throw new Exception("First select backup folders and a destination on the main screen. Then choose a running game.");
 if(sources.Any(p=>Under(dest,p))||LinkedParent(dest))throw new Exception("Choose a separate destination without links.");
 if(MessageBox.Show(view,"When "+choice.Name+" exits, back up the selected folders to "+dest+"?\n\n"+string.Join("\n",sources.Take(12))+(sources.Length>12?"\n…":"")+"\n\nThis is one unencrypted backup. It includes your current selection, not every monitored file. Closing Save Detector or clicking Stop cancels the trigger.","Confirm backup on exit",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
 }
 try{
 if(choice!=null)game=choice.Connect();
 noisy=smart.IsChecked==true;
 foreach(var root in roots)Watch(root);
 active=true;start.IsEnabled=plus.IsEnabled=useSelected.IsEnabled=refresh.IsEnabled=games.IsEnabled=folders.IsEnabled=smart.IsEnabled=auto.IsEnabled=audit.IsEnabled=false;
 stop.IsEnabled=true;status.Text="Monitoring…";pulse.Start();
 }catch{Shutdown();throw;}
 }
 void Render(SaveEvent item,ListBoxItem row){
 var label=new StackPanel{Margin=new Thickness(6,3,0,4)};
 Note(label,item.When.ToString("HH:mm:ss")+"   ·   "+item.Activity+"   ·   "+item.Game+"   ·   Writer: "+item.Writer);
 var text=Note(label,item.FileName);text.FontSize=12;text.Margin=new Thickness(2,0,2,2);
 row.Content=label;row.ToolTip=item.FileName;
 }
 public void Drain(){
 foreach(var key in queue.Keys.Take(500)){
 SaveEvent item;if(!queue.TryRemove(key,out item))continue;
 if(Directory.Exists(key))continue;
 Recognize(item);
 var old=recent.FindIndex(x=>x.FileName.Equals(key,StringComparison.OrdinalIgnoreCase));
 bool selected=old>=0&&((ListBoxItem)results.Items[old]).IsSelected;
 if(old>=0){recent.RemoveAt(old);results.Items.RemoveAt(old);}
 var row=new ListBoxItem{Tag=item,HorizontalContentAlignment=HorizontalAlignment.Stretch};Render(item,row);
 recent.Insert(0,item);results.Items.Insert(0,row);row.IsSelected=selected;
 if(recent.Count>500){recent.RemoveAt(500);results.Items.RemoveAt(500);lost=true;}
 }
 }
 async void CheckWriters(){
 if(checking||audit.IsChecked!=true)return;
 var candidates=recent.Where(x=>x.Writer=="Unknown"&&(DateTime.Now-x.When).TotalSeconds<6).Take(50).ToArray();
 if(candidates.Length==0)return;
 checking=true;
 try{
 var matches=await Task.Run(()=>AuditWrites(candidates));if(disposed)return;
 foreach(var match in matches){int idx=recent.IndexOf(match.Key);if(idx>=0){match.Key.Writer=match.Value;Render(match.Key,(ListBoxItem)results.Items[idx]);}}
 }finally{checking=false;}
 }
 public void Tick(){
 if(!active)return;
 Drain();CheckWriters();
 status.Text="Live   ·   "+recent.Count+" paths   ·   "+recent.Count(x=>x.Likely)+" possible saves   ·   "+skipped+" filtered events"+(lost?"   ·   Some events omitted":"");
 if(game==null)return;
 try{
 if(game.HasExited){
 if(!exited.HasValue)exited=DateTime.Now;
 status.Text="Game closed. Waiting for final writes…";
 if((DateTime.Now-exited.Value).TotalSeconds>=3)Stop(armed);
 }
 }catch{Stop(false);status.Text="Process status unavailable. Automatic backup canceled.";}
 }
 public void Shutdown(){
 active=false;pulse.Stop();
 foreach(var fs in monitors)fs.Dispose();monitors.Clear();
 if(game!=null){game.Dispose();game=null;}
 }
 public async void Stop(bool backup){
 if(!active||finished)return;
 finished=true;Shutdown();stop.IsEnabled=false;
 Drain();CheckWriters();review.IsEnabled=recent.Count>0;
 status.Text="Stopped   ·   "+recent.Count+" paths"+(lost||!queue.IsEmpty?"   ·   Some changes may be missing":"");
 if(!backup)return;
 view.IsEnabled=false;status.Text="Preparing backup…";
 try{
 var plan=await Task.Run(()=>Prepare(sources));if(disposed)return;
 var problem=Problem(plan,dest);if(problem!="")throw new Exception(problem);
 #if CHECK
 if(testCallback!=null){testCallback(plan);return;}
 #endif
 Remember();view.Close();await w.Dispatcher.InvokeAsync(new Action(()=>BeginJob(plan)));
 }catch(Exception e){status.Text="Backup could not start. "+e.Message;Say(status.Text);}
 finally{if(!disposed)view.IsEnabled=true;}
 }
 public void Review(){
 var dirsFound=results.SelectedItems.Cast<ListBoxItem>().Select(i=>Path.GetDirectoryName(((SaveEvent)i.Tag).FileName)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 if(dirsFound.Length==0)throw new Exception("Select at least one changed file.");
 foreach(var p in dirsFound)if(Directory.Exists(p)&&!LinkedParent(p))Add(p,false);
 Get<TextBox>("Filter").Clear();Count();Say("Review detected folders and check those you want to back up.");view.Close();
 }
 #if CHECK
 Action<Plan> testCallback;
 public void TestArm(ProcessChoice choice,string root,Action<Plan> callback){testCallback=callback;game=choice.Connect();armed=true;sources=new[]{root};active=true;}
 #endif
 public int CountFound(){return recent.Count;}
#if DEMO
 public void DemoView(){
 roots.Add(@"C:\Users\Demo\Saved Games");RenderRoots();
 Capture(@"C:\Users\Demo\Saved Games\Demo Game\SaveGames\slot_01.sav","Updated");
 Capture(@"C:\Users\Demo\Saved Games\Demo Game\SaveGames\profile.sav","Created");
 Drain();status.Text="Live   ·   2 paths   ·   2 possible saves   ·   6 filtered events";
 start.IsEnabled=false;stop.IsEnabled=true;
 var canvas=new Border{Width=920,Height=825,Background=view.Background};var content=(UIElement)view.Content;view.Content=null;canvas.Child=content;view.Content=canvas;
 canvas.Measure(new Size(920,825));canvas.Arrange(new Rect(0,0,920,825));canvas.UpdateLayout();
 var bitmap=new System.Windows.Media.Imaging.RenderTargetBitmap(920,825,96,96,System.Windows.Media.PixelFormats.Pbgra32);
 bitmap.Render(canvas);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bitmap));using(var stream=File.Create("outputs/Save-Detector.png"))png.Save(stream);
 }
#endif
}
static void Monitor(){
 try{var detector=new Detector();detector.view.ShowDialog();}catch(Exception ex){Say(ex.Message);}
}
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
static string Verified(string f,string to,string expected,Job job=null){
 Directory.CreateDirectory(Path.GetDirectoryName(to));
 string tmp=to+"."+Guid.NewGuid().ToString("N").Substring(0,8)+".tmp";
 bool mine=false;
 try{
 string hash;
 using(var input=File.OpenRead(f))
 using(var output=new FileStream(tmp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
 mine=true;if(job==null)input.CopyTo(output);else job.Transfer(input,output);output.Flush(true);input.Position=output.Position=0;
 hash=job==null?Hash(input):job.Digest(input,true);
 if((expected!=null&&expected!=hash)||hash!=(job==null?Hash(output):job.Digest(output,true)))throw new Exception("Checksum mismatch");
 }
 if(job!=null)job.Check();File.SetLastWriteTimeUtc(tmp,File.GetLastWriteTimeUtc(f));File.Move(tmp,to);mine=false;return hash;
 }finally{if(mine)File.Delete(tmp);}
}
static Dictionary<string,string> Index(string root){
 if(LinkedParent(root)||Link(Path.Combine(root,"Savepunkt.tsv")))throw new Exception("Invalid backup folder.");
 var files=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
 foreach(var line in File.ReadLines(Path.Combine(root,"Savepunkt.tsv"))){
 var a=line.Split('\t');
 if(a.Length!=2||a[1].Length<3||a[1][1]!='\\'||!char.IsLetter(a[1][0])||a[1].Contains(":")||a[1].Contains("/")||a[1].Split('\\').Any(x=>x==""||x.EndsWith(".")||x.EndsWith(" "))||Convert.FromBase64String(a[0]).Length!=32)throw new Exception("Invalid backup index.");
 files.Add(a[1],a[0]);
 }
 return files;
}
static string Restore(string root,string target,Dictionary<string,string> files,string prefix){
 if(Under(target,root)||Under(root,target)||LinkedParent(target))throw new Exception("Choose a separate destination without links.");
 int ok=0,skip=0,bad=0;string first="";
 foreach(var pair in files){
 if(!pair.Key.StartsWith(prefix,StringComparison.OrdinalIgnoreCase))continue;
 try{
 var src=Path.Combine(root,pair.Key);var to=Path.Combine(target,pair.Key.Substring(prefix.Length));
 if(!Under(Path.GetFullPath(to),target)||!Under(Path.GetFullPath(src),root)||LinkedParent(Path.GetDirectoryName(src))||Link(src)||LinkedParent(Path.GetDirectoryName(to)))throw new Exception("Invalid path or link.");
 if(File.Exists(to)){skip++;continue;}
 Verified(src,to,pair.Value);ok++;
 }catch(Exception e){if(bad++==0)first="\n"+pair.Key+" · "+e.Message;}
 }
 return ok+" restored · "+skip+" existing files kept · "+bad+" errors"+first;
}
static async void Recover(){
 if(MessageBox.Show("Select a Savepunkt backup folder containing Savepunkt.tsv. Next, choose where to restore the files.","Restore",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
 var root=Pick();if(root==null)return;
  var panel=Get<Grid>("Main");panel.IsEnabled=false;
 try{
 var files=await Task.Run(()=>Index(root));
 if(files.Count==0)throw new Exception("No verified files in this backup.");
 string prefix="";
 var choice=MessageBox.Show(files.Count+" files. Restore just one subfolder?\n\nYes – select a folder inside the backup.\nNo – restore the entire backup including drive folders.","Choose contents",MessageBoxButton.YesNoCancel);
 if(choice==MessageBoxResult.Cancel)return;
 if(choice==MessageBoxResult.Yes){
 var sub=Pick();if(sub==null)return;
 if(!Under(sub,root)||sub.Length<=root.Length)throw new Exception("Select a subfolder inside the backup.");
 prefix=sub.Substring(root.Length+1)+"\\";
 }
 var keys=files.Keys.Where(k=>k.StartsWith(prefix,StringComparison.OrdinalIgnoreCase)).ToArray();
 if(keys.Length==0)throw new Exception("No files in the selected folder.");
 MessageBox.Show("Select a destination for "+keys.Length+" files. You can use the original game folder or an empty folder.");
 var target=Pick();if(target==null)return;
 if(MessageBox.Show(keys.Length+" files to "+target+"\n\n"+string.Join("\n",keys.Take(5).Select(k=>k.Substring(prefix.Length)))+"\n\nExisting files will be kept. Continue?","Restore from a trusted backup",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
 Say("Verifying and restoring…");
 var result=await Task.Run(()=>Restore(root,target,files,prefix));Say(result.Split('\n')[0]);MessageBox.Show(result);
 }catch(Exception e){Say("Could not restore. "+e.Message);}finally{panel.IsEnabled=true;}
}

static Dictionary<string,string> Folders(){
 var home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
 return new Dictionary<string,string>{
 {"X86",Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)},{"Home",home},{"Local",Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData)},
 {"Low",home+@"\AppData\LocalLow"},{"Roaming",Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)},
 {"Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)},
 {"Public",Environment.GetFolderPath(Environment.SpecialFolder.CommonDocuments)},
 {"Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)},
 {"Data",Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData)},
 {"Steam",Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)+@"\Steam\userdata"}};
}
static string Original(string key){return key.Insert(1,":");}
static Dictionary<string,string> OldFolders(string root,IEnumerable<string> keys){
 var old=new Dictionary<string,string>();
 var path=Path.Combine(root,"Folders.tsv");if(!File.Exists(path))path=Path.Combine(root,"Mapper.tsv");
 if(File.Exists(path)){
 if(Link(path))throw new Exception("Invalid folder map.");
 foreach(var line in File.ReadLines(path)){var a=line.Split('\t');if(a.Length==2&&a[1].Length>3)old[a[0]]=a[1];}
 }else{
 var users=keys.Select(k=>k.Split('\\')).Where(a=>a.Length>=4&&a[1].Equals("Users",StringComparison.OrdinalIgnoreCase)&&!a[2].Equals("Public",StringComparison.OrdinalIgnoreCase)).Select(a=>a[0]+@":\Users\"+a[2]).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 if(users.Length==1){
 var h=users[0];old["Home"]=h;old["Documents"]=h+@"\Documents";old["Desktop"]=h+@"\Desktop";
 old["Roaming"]=h+@"\AppData\Roaming";old["Low"]=h+@"\AppData\LocalLow";old["Local"]=h+@"\AppData\Local";
 }
 old["Public"]=@"C:\Users\Public\Documents";old["Data"]=@"C:\ProgramData";old["Steam"]=@"C:\Program Files (x86)\Steam\userdata";
 }
 return old;
}
static string Destination(string key,Dictionary<string,string> old,Dictionary<string,string> now){
 var f=Original(key);
 foreach(var kv in old.OrderByDescending(x=>x.Value.Length)){
 string basePath;
 if(!now.TryGetValue(kv.Key,out basePath)||string.IsNullOrEmpty(basePath)||!Under(f,kv.Value)||f.Length<=kv.Value.Length+1)continue;
 var sub=f.Substring(kv.Value.Length+1);
 if(kv.Key=="X86")return null;
 if(kv.Key=="Data"&&!sub.StartsWith(@"Steam\",StringComparison.OrdinalIgnoreCase))return null;
 var dst=Path.GetFullPath(Path.Combine(basePath,sub));
 if(!Under(dst,basePath)||dst.IndexOf(@"\Microsoft\Windows\Start Menu\",StringComparison.OrdinalIgnoreCase)>=0||dst.IndexOf(@"\Startup\",StringComparison.OrdinalIgnoreCase)>=0)return null;
 return dst;
 }
 return null;
}
class Entry{public string Key,To;}
static string Rebuild(string root,Dictionary<string,string> files,List<Entry> plan){
 int ok=0,skip=0,bad=0;string first="";
 var used=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 foreach(var item in plan){
 try{
 var src=Path.Combine(root,item.Key);var to=item.To;
 if(to==null||Under(to,root)||!Under(Path.GetFullPath(src),root)||LinkedParent(Path.GetDirectoryName(src))||Link(src)||LinkedParent(Path.GetDirectoryName(to)))throw new Exception("Invalid path or link.");
 if(File.Exists(to)||!used.Add(to)){skip++;continue;}
 Verified(src,to,files[item.Key]);ok++;
 }catch(Exception e){bad++;if(first=="")first="\n"+item.Key+" · "+e.Message;}
 }
 return ok+" restored · "+skip+" existing or overlapping files kept · "+bad+" errors"+first;
}
static async void Reinstall(){
 
 MessageBox.Show("Choose a trusted Savepunkt backup containing Savepunkt.tsv. You can review the destinations before any files are written.","Windows migration");
 var root=Pick();if(root==null)return;
 var panel=Get<Grid>("Main");panel.IsEnabled=false;
 try{
 Say("Reading backup…");
 var files=await Task.Run(()=>Index(root));var old=OldFolders(root,files.Keys);var now=Folders();
 var plan=await Task.Run(()=>files.Keys.Select(k=>new Entry{Key=k,To=Destination(k,old,now)}).ToList());
 var dialog=(Window)XamlReader.Parse(RestoreUI);dialog.Owner=w;DialogTheme(dialog);
 var list=(StackPanel)dialog.FindName("Choices");var choices=new List<CheckBox>();
 int omitted=plan.Count(x=>x.To==null);
 foreach(var group in plan.Where(x=>x.To!=null).GroupBy(x=>Path.GetDirectoryName(x.To),StringComparer.OrdinalIgnoreCase).OrderBy(g=>g.Key)){
 var c=new CheckBox{Tag=group.ToList(),IsChecked=true,Foreground=Paint("19243F"),Margin=new Thickness(6,8,6,8),Content=new TextBlock{Text=group.Key+"   ·   "+group.Count()+" files\nFrom "+Path.GetDirectoryName(Original(group.First().Key)),TextWrapping=TextWrapping.Wrap}};
 list.Children.Add(c);choices.Add(c);
 }
 ((TextBlock)dialog.FindName("Summary")).Text=choices.Count+" destination folders. "+omitted+" files have no automatic destination. Use Restore files to extract them manually.";
 ((Button)dialog.FindName("Toggle")).Click+=(s,e)=>{bool on=!choices.All(c=>c.IsChecked==true);foreach(var c in choices)c.IsChecked=on;};
 ((Button)dialog.FindName("Go")).Click+=(s,e)=>{if(choices.Any(c=>c.IsChecked==true))dialog.DialogResult=true;};
 if(dialog.ShowDialog()!=true){Say("No files written.");return;}
 var selected=choices.Where(c=>c.IsChecked==true).SelectMany(c=>(List<Entry>)c.Tag).ToList();
 Say("Restoring and verifying "+selected.Count+" files…");
 var result=await Task.Run(()=>Rebuild(root,files,selected));Say(result.Split('\n')[0]);MessageBox.Show(result+"\n"+(files.Count-selected.Count)+" files outside the selection.","Windows migration");
 }catch(Exception e){Say(e.Message);}finally{panel.IsEnabled=true;}
}
const string RestoreUI=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Title='Savepunkt  ·  Windows migration' Width='820' Height='570' MinWidth='650' MinHeight='400' WindowStartupLocation='CenterOwner' Background='{DynamicResource toneEAF0FF}' Foreground='{DynamicResource tone1B294E}' FontFamily='Segoe UI' FontSize='14'>
<DockPanel Margin='24'><StackPanel DockPanel.Dock='Top'><TextBlock FontSize='23' FontWeight='SemiBold'>Restore folder structure</TextBlock><TextBlock Margin='0,9' TextWrapping='Wrap'>Review the destinations below. Missing folders will be created in your current profile or the corresponding shared folders. Existing files will be kept. Close your games first.</TextBlock><TextBlock Name='Summary' TextWrapping='Wrap' Foreground='{DynamicResource tone523CA0}' Margin='0,0,0,12'/></StackPanel>
<DockPanel DockPanel.Dock='Bottom' Margin='0,16,0,0'><Button Name='Go' DockPanel.Dock='Right' Padding='18,10' Background='{DynamicResource toneCBBEFF}'>Restore selected</Button><Button DockPanel.Dock='Right' IsCancel='True' Margin='8,0' Padding='16,8'>Cancel</Button><Button Name='Toggle' HorizontalAlignment='Left' Padding='14,7'>Select all / none</Button></DockPanel>
<ScrollViewer Background='{DynamicResource toneF5F8FF}' VerticalScrollBarVisibility='Auto'><StackPanel Name='Choices' Margin='10'/></ScrollViewer></DockPanel></Window>";

static void Stamp(CheckBox c,string text){
 c.ApplyTemplate();var badge=c.Template.FindName("Badge",c) as TextBlock;
 if(badge!=null)badge.Text=text;
}
static void Cover(CheckBox c){
 try{
 string path=(string)c.Tag;var id=Path.GetFileName(path);
 if(id=="remote")id=Path.GetFileName(Path.GetDirectoryName(path));
 if(!Number(id))id=titles.FirstOrDefault(x=>Number(x.Key)&&x.Value==c.Content.ToString()).Key;
 if(string.IsNullOrEmpty(id))return;
 var dir=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)+@"\Steam\appcache\librarycache";
 var file=new[]{Path.Combine(dir,id+"_library_600x900.jpg"),Path.Combine(dir,id,"library_600x900.jpg"),Path.Combine(dir,id+"_header.jpg")}.FirstOrDefault(File.Exists);
 if(file==null)return;
 var pic=new System.Windows.Media.Imaging.BitmapImage();pic.BeginInit();pic.DecodePixelWidth=100;pic.CacheOption=System.Windows.Media.Imaging.BitmapCacheOption.OnLoad;pic.UriSource=new Uri(file);pic.EndInit();
 ((Image)c.Template.FindName("Cover",c)).Source=pic;
 }catch(Exception){}
}
class Picks{
 public Dictionary<string,bool> rules=new Dictionary<string,bool>(StringComparer.OrdinalIgnoreCase);
 public bool Has(string path){
 while(!string.IsNullOrEmpty(path)){bool b;if(rules.TryGetValue(path,out b))return b;path=Path.GetDirectoryName(path);}
 return false;
 }
 public void Set(string p,bool on){
 foreach(var key in rules.Keys.Where(k=>Under(k,p)).ToArray())rules.Remove(key);
 if(Has(p)!=on)rules[p]=on;
 }
 public bool? State(string p){
 bool val=Has(p);
 return rules.Any(k=>Under(k.Key,p)&&k.Value!=val)?(bool?)null:val;
 }
 public Picks Clone(){var copy=new Picks();foreach(var kv in rules)copy.rules[kv.Key]=kv.Value;return copy;}
 public void Replace(string p,Picks other){
 Set(p,other.Has(p));
 foreach(var kv in other.rules.Where(x=>Under(x.Key,p)))rules[kv.Key]=kv.Value;
 }
}
static Picks picks=new Picks();
class Branch{
 public string PathName;
 public long Bytes;
 public int N;
 public bool File;
 public DateTime Date;
 public SortedDictionary<string,Branch> Kids=new SortedDictionary<string,Branch>(StringComparer.CurrentCultureIgnoreCase);
 public static Branch Make(string root,IEnumerable<string> files,List<string> errors){
 var tree=new Branch{PathName=root};
 foreach(var f in files)try{
 var info=new FileInfo(f);long size=info.Length;var date=info.LastWriteTime;
 var node=tree;node.N++;node.Bytes+=size;
 foreach(var segment in f.Substring(root.Length+1).Split('\\')){
 Branch child;
 if(!node.Kids.TryGetValue(segment,out child))node.Kids.Add(segment,child=new Branch{PathName=Path.Combine(node.PathName,segment)});
 node=child;node.N++;node.Bytes+=size;
 }
 node.File=true;node.Date=date;
 }catch(Exception ex){errors.Add(ex.Message);}
 return tree;
 }
}
class BrowserTree{
 public Picks Choice;
 public Action Notify;
 public StackPanel Panel=new StackPanel();
 public List<CheckBox> Controls=new List<CheckBox>();
 public BrowserTree(Branch root,Picks choice,Action notify){Choice=choice;Notify=notify;Fill(root,Panel);}
 public void Sync(){foreach(var c in Controls)c.IsChecked=Choice.State((string)c.Tag);}
 void Fill(Branch branch,StackPanel parent){
 foreach(var child in branch.Kids.Values.OrderBy(x=>x.File)){
 var p=child.PathName;
 var line=new DockPanel{Margin=new Thickness(0,2,8,2),Background=System.Windows.Media.Brushes.Transparent};
 var meta=new TextBlock{Text=(child.File?child.Date.ToString("dd.MM.yyyy  HH:mm"):child.N+" files")+"     ·     "+SizeText(child.Bytes),Foreground=Paint("516080"),VerticalAlignment=VerticalAlignment.Center,FontSize=12};
 meta.SetResourceReference(TextBlock.ForegroundProperty,"tone516080");DockPanel.SetDock(meta,Dock.Right);line.Children.Add(meta);
 string name=Path.GetFileName(p);string title;
 if(!child.File&&Number(name)&&titles.TryGetValue(name,out title))name=title+"  ·  "+name;
 var box=new CheckBox{Style=(Style)w.Resources["SmallCheck"],Tag=p,ToolTip=p,IsChecked=Choice.State(p),VerticalAlignment=VerticalAlignment.Center,Margin=new Thickness(4,4,8,4),Content=new TextBlock{Text=name,Foreground=child.File?Paint("394766"):Paint("19243F"),FontWeight=child.File?FontWeights.Normal:FontWeights.SemiBold,TextTrimming=TextTrimming.CharacterEllipsis}};
 ((TextBlock)box.Content).SetResourceReference(TextBlock.ForegroundProperty,child.File?"tone394766":"tone19243F");Controls.Add(box);
 box.Click+=(s,e)=>{e.Handled=true;Choice.Set(p,box.IsChecked==true);Sync();Notify();};
 if(child.File){box.Margin=new Thickness(32,4,8,4);line.Children.Add(box);parent.Children.Add(line);continue;}
 var inner=new StackPanel{Margin=new Thickness(22,0,0,0),Visibility=Visibility.Collapsed};
 var arrow=new Button{Content="›",ToolTip="Show or hide subfolders",Style=new Style(typeof(Button)),Background=System.Windows.Media.Brushes.Transparent,BorderThickness=new Thickness(0),Foreground=Paint("5843C5"),FontSize=20,Width=28,Height=28,Cursor=System.Windows.Input.Cursors.Hand};
 arrow.SetResourceReference(Button.ForegroundProperty,"tone5843C5");arrow.Click+=(s,e)=>{e.Handled=true;if(inner.Children.Count==0)Fill(child,inner);bool open=inner.Visibility!=Visibility.Visible;inner.Visibility=open?Visibility.Visible:Visibility.Collapsed;arrow.Content=open?"⌄":"›";};
 line.Children.Add(arrow);line.Children.Add(box);parent.Children.Add(line);parent.Children.Add(inner);
 }
 }
}
static Dictionary<CheckBox,BrowserTree> openTrees=new Dictionary<CheckBox,BrowserTree>();
static void SyncRows(){
 foreach(var row in Items()){
 row.IsChecked=picks.State((string)row.Tag);
 }
 foreach(var tree in openTrees.Values)tree.Sync();
 Count();
}
static IEnumerable<string> RawFiles(string p,List<string> log){
 string[] match;
 if(directFiles.Contains(p))return new[]{p};
 if(filters.TryGetValue(p,out match))return match;
 return Walk(p,log,false);
}
static async void Details(CheckBox c){
 var body=(StackPanel)c.Template.FindName("Files",c);
 var button=(Button)c.Template.FindName("Expand",c);
 if(body.Visibility==Visibility.Visible){body.Visibility=Visibility.Collapsed;button.Content="Show  ⌄";openTrees.Remove(c);body.Children.Clear();return;}
 body.Visibility=Visibility.Visible;button.Content="Hide  ⌃";body.Children.Clear();
 var header=new TextBlock{Text="Reading folders…",Foreground=Paint("516080"),Margin=new Thickness(0,6,0,8)};header.SetResourceReference(TextBlock.ForegroundProperty,"tone516080");body.Children.Add(header);
 var folder=(string)c.Tag;
 try{
 var errors=new List<string>();string[] filtered;filters.TryGetValue(folder,out filtered);
 var root=await Task.Run(()=>Branch.Make(folder,filtered??Walk(folder,errors,false).ToArray(),errors));
 if(!body.Children.Contains(header))return;
 c.Uid=errors.Count>0&&root.N==0?"N/A":SizeText(root.Bytes)+(errors.Count>0?" *":"");
 header.Text=root.Kids.Values.Count(x=>!x.File)+" subfolders   ·   "+root.N+" files   ·   "+SizeText(root.Bytes)+(errors.Count>0?"   ·   "+errors.Count+" skipped":"");
 var tree=new BrowserTree(root,picks,SyncRows);openTrees[c]=tree;
 body.Children.Add(new ScrollViewer{MaxHeight=320,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=tree.Panel});
 }catch(Exception e){header.Text=e.Message;}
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
 var dialog=(Window)XamlReader.Parse(RestoreUI);DialogTheme(dialog);dialog.Measure(new Size(820,570));dialog.Arrange(new Rect(0,0,820,570));
}
static Dictionary<string,string[]> filters=new Dictionary<string,string[]>(StringComparer.OrdinalIgnoreCase);
static IEnumerable<string> Sources(string p,List<string> log){
 return RawFiles(p,log).Where(picks.Has);
}
static IEnumerable<string> Expand(string p,string[] parts,int pos,bool files,List<string> warnings){
 if(pos==parts.Length){yield return p;yield break;}
 string pattern=parts[pos];bool last=pos==parts.Length-1;
 string[] hits;
 try{
 if(!Directory.Exists(p)||Link(p))yield break;
 if(pattern=="**")hits=Directory.GetDirectories(p);
 else if(last&&files)hits=Directory.GetFiles(p,pattern);
 else hits=Directory.GetDirectories(p,pattern);
 }catch(Exception e){warnings.Add(e.Message);yield break;}
 if(pattern=="**"){
 if(last){foreach(var x in Walk(p,warnings,false))yield return x;yield break;}
 foreach(var x in Expand(p,parts,pos+1,files,warnings))yield return x;
 }
 foreach(var item in hits){
 try{if(Link(item))continue;}catch(Exception e){warnings.Add(e.Message);continue;}
 foreach(var x in Expand(item,parts,pattern=="**"?pos:pos+1,files,warnings))yield return x;
 }
}
static bool Eligible(string path){
 return !System.Text.RegularExpressions.Regex.IsMatch(path,@"(?i)(\\(cache|temp|logs?|certs|licensedata|cookies|secrets?|tokens?|credentials|\.system)\\|password|passwd|auth_token|access.token|private.key|api.key|license\.json|session\.json|\.(exe|dll|pfx|key|pem|crt|log|tmp|bat|cmd|lnk|ps1)$)");
}
class Config{public string Category,Title,Path; public string[] Files;}
static List<Config> Discover(Dictionary<string,string> roots,List<string> warnings,bool unknown){
 var result=new List<Config>();
 var serializer=new System.Web.Script.Serialization.JavaScriptSerializer();
 var rules=serializer.Deserialize<string[][]>(Resource("applications"));
 var top=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 foreach(var rule in rules){
 var parts=rule[2].Split('/');string root;
 if(!roots.TryGetValue(parts[0],out root)||string.IsNullOrEmpty(root))continue;
 top.Add(Path.Combine(root,parts[1]));
 foreach(var folder in Expand(root,parts,1,false,warnings)){
 if(LinkedParent(folder))continue;
 var files=rule[3].Split(';').SelectMany(m=>Expand(folder,m.Split('/'),0,true,warnings)).Where(Eligible).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 if(files.Length>0)result.Add(new Config{Category=rule[0],Title=rule[1],Path=folder,Files=files});
 }
 }
 if(unknown)foreach(var key in new[]{"Roaming","Local","Low"}){
 if(!roots.ContainsKey(key))continue;
 foreach(var dir in Expand(roots[key],new[]{"*"},0,false,warnings)){
 if(top.Contains(dir)||LinkedParent(dir)||System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(dir),"(?i)^(microsoft|packages|temp|.*cache.*|discord|nordvpn|qBittorrent|steam|opera.*|mozilla|.*wallet.*|.*password.*|.*vpn.*)$"))continue;
 var files=Expand(dir,new[]{"*"},0,true,warnings).Where(f=>Eligible(f)&&System.Text.RegularExpressions.Regex.IsMatch(Path.GetFileName(f),@"(?i)^(preferences|settings|options|config|user|keybindings|layout)\.(ini|json|cfg|xml|toml|yaml|conf)$")).ToArray();
 if(files.Length>0)result.Add(new Config{Category="Unknown · review contents",Title=Path.GetFileName(dir),Path=dir,Files=files});
 }}
 return result;
}
static string[] Inventory(){
 var lines=new SortedSet<string>(StringComparer.CurrentCultureIgnoreCase);
 int errors=0;
 foreach(var hive in new[]{Microsoft.Win32.Registry.CurrentUser,Microsoft.Win32.Registry.LocalMachine})
 foreach(var path in new[]{@"SOFTWARE\Microsoft\Windows\CurrentVersion\Uninstall",@"SOFTWARE\WOW6432Node\Microsoft\Windows\CurrentVersion\Uninstall"}){
 try{using(var parent=hive.OpenSubKey(path)){
 if(parent==null)continue;
 foreach(var sub in parent.GetSubKeyNames())try{using(var k=parent.OpenSubKey(sub)){
 if(k==null||k.GetValue("ParentKeyName")!=null||Convert.ToString(k.GetValue("SystemComponent"))=="1")continue;
 string name=Convert.ToString(k.GetValue("DisplayName"));if(name.Length>0)lines.Add("[ ] "+name+"   "+Convert.ToString(k.GetValue("DisplayVersion")));
 }}catch{errors++;}
 }}catch{errors++;}
 }
 try{using(var store=Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Classes\Local Settings\Software\Microsoft\Windows\CurrentVersion\AppModel\Repository\Packages")){
 if(store==null)errors++;
 else foreach(var pkg in store.GetSubKeyNames()){
 var a=pkg.Split('_');if(a.Length>=2)lines.Add("[ ] Store · "+a[0]+"   "+a[1]);
 }
 }}catch{errors++;}
 return new[]{"Savepunkt · installed apps and packages · "+DateTime.Now.ToShortDateString(),"Reinstallation checklist. May include system components. Portable apps may be missing.","Inaccessible registry entries or sources: "+errors,""}.Concat(new[]{"APPLICATIONS"}).Concat(lines.Where(x=>!x.StartsWith("[ ] Store · "))).Concat(new[]{"","WINDOWS AND STORE PACKAGES"}).Concat(lines.Where(x=>x.StartsWith("[ ] Store · "))).ToArray();
}
static void ShowApps(){
 
 var dialog=(Window)XamlReader.Parse(AppUI);dialog.Owner=w;DialogTheme(dialog);
 var rows=(StackPanel)dialog.FindName("AppRows");var summary=(TextBlock)dialog.FindName("Summary");
 var accept=(Button)dialog.FindName("Accept");
 var filter=(TextBox)dialog.FindName("SearchApps");
 var boxes=new List<CheckBox>();
 var local=picks.Clone();
 var trees=new List<BrowserTree>();

 Action update=()=>{
 int visible=0;
 foreach(var b in boxes){var a=(Config)b.Tag;bool show=(a.Title+" "+a.Category+" "+a.Path).IndexOf(filter.Text.Trim(),StringComparison.OrdinalIgnoreCase)>=0;b.Visibility=show?Visibility.Visible:Visibility.Collapsed;if(show)visible++;}
 foreach(var b in boxes)b.IsChecked=local.State(((Config)b.Tag).Path);
 foreach(var t in trees)t.Sync();
 summary.Text=visible+" matches  ·  "+boxes.Count(b=>b.IsChecked!=false)+" selected  ·  "+boxes.Sum(b=>((Config)b.Tag).Files.Count(local.Has))+" files";
 accept.IsEnabled=boxes.Count>0;
 };
 filter.TextChanged+=(s,e)=>update();
 ((Button)dialog.FindName("Inventory")).Click+=(s,e)=>{
 var viewer=new Window{Owner=dialog,Title="Installed apps",Width=680,Height=540,WindowStartupLocation=WindowStartupLocation.CenterOwner};
 Theme(viewer);viewer.Content=new TextBox{Foreground=Paint("19243F"),Background=Paint("DCE7FC"),BorderThickness=new Thickness(0),Text=string.Join("\r\n",Inventory()),IsReadOnly=true,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,HorizontalScrollBarVisibility=ScrollBarVisibility.Auto,Padding=new Thickness(15)};
 viewer.ShowDialog();
 };
 accept.Click+=(s,e)=>dialog.DialogResult=true;
 dialog.Loaded+=async(s,e)=>{
 try{
 var warnings=new List<string>();var roots=Folders();
 var result=await Task.Run(()=>Discover(roots,warnings,true));
 foreach(var a in result){
 var row=new StackPanel{Margin=new Thickness(8,0,0,0)};
 row.Children.Add(new TextBlock{Text=a.Category+"   /   "+a.Title+"    ·    "+a.Files.Length+" files",Foreground=Paint("19243F"),FontWeight=FontWeights.SemiBold});
 row.Children.Add(new TextBlock{Text=a.Path,Foreground=Paint("516080"),FontSize=12,TextWrapping=TextWrapping.Wrap});
 var box=new CheckBox{Tag=a,Content=row,Margin=new Thickness(10,8,0,6),IsChecked=Items().Any(c=>string.Equals((string)c.Tag,a.Path,StringComparison.OrdinalIgnoreCase)&&c.IsChecked==true&&filters.ContainsKey(a.Path))};
 box.Click+=(sender,args)=>{local.Set(a.Path,box.IsChecked==true);update();};boxes.Add(box);rows.Children.Add(box);
 var details=new Expander{Header="Select folders and files",Foreground=Paint("5843C5"),Margin=new Thickness(34,0,0,4)};
 details.Expanded+=async(sender,args)=>{
 if(details.Content!=null)return;
 details.Content="Reading…";
 try{
 var errors=new List<string>();
 var root=await Task.Run(()=>Branch.Make(a.Path,a.Files,errors));
 var tree=new BrowserTree(root,local,update);trees.Add(tree);
 details.Content=new ScrollViewer{MaxHeight=250,VerticalScrollBarVisibility=ScrollBarVisibility.Auto,Content=tree.Panel};
 if(errors.Count>0)details.Header="Select folders and files · "+errors.Count+" skipped";
 }catch(Exception ex){details.Content=ex.Message;}
 };
 rows.Children.Add(details);
 details.SetBinding(UIElement.VisibilityProperty,new System.Windows.Data.Binding("Visibility"){Source=box});
 }
 update();((TextBlock)dialog.FindName("Info")).Text=warnings.Count+" read errors. Review files for private data. Rescan after changes.";
 }catch(Exception ex){summary.Text=ex.Message;}
 };
 if(dialog.ShowDialog()!=true)return;
 int added=0;Get<TextBox>("Filter").Clear();
 foreach(var b in boxes){
 var a=(Config)b.Tag;
 var c=Items().FirstOrDefault(x=>string.Equals((string)x.Tag,a.Path,StringComparison.OrdinalIgnoreCase));
 if(b.IsChecked==false){if(c!=null&&filters.ContainsKey(a.Path))picks.Set(a.Path,false);continue;}
 picks.Replace(a.Path,local);
 projectRoots.Remove(a.Path);filters[a.Path]=a.Files;
 if(c==null){Add(a.Path,false);c=Items().FirstOrDefault(x=>string.Equals((string)x.Tag,a.Path,StringComparison.OrdinalIgnoreCase));}
 if(c==null)continue;
 if(openTrees.ContainsKey(c))Details(c);
 c.Content=a.Title+"   ·   app profile";c.IsChecked=picks.State(a.Path);QueueSize(c);added++;
 }
 SyncRows();Say(added+" profile folders selected. Close apps before copying. Expand a row to edit the selection.");
}
const string AppUI=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Title='Savepunkt  ·  Applications' Width='875' Height='690' MinWidth='710' MinHeight='510' WindowStartupLocation='CenterOwner' Background='{DynamicResource toneEAF0FF}' Foreground='{DynamicResource tone1B294E}' FontFamily='Segoe UI' FontSize='14'>
<DockPanel Margin='24'><StackPanel DockPanel.Dock='Top'><DockPanel><Button DockPanel.Dock='Right' Name='Inventory' Padding='16,8' Background='{DynamicResource toneD8D3FF}'>Installed apps</Button><TextBlock FontSize='24' FontWeight='SemiBold'>Application settings</TextBlock></DockPanel>
<TextBlock Name='Info' Foreground='{DynamicResource tone3B4766}' Margin='0,12,0,8' TextWrapping='Wrap'>Looking for local profiles and settings…</TextBlock>
<TextBlock Foreground='{DynamicResource tone5843C5}'>Filter by name, category or folder</TextBlock><TextBox Name='SearchApps' Background='{DynamicResource toneB3FFFFFF}' Foreground='{DynamicResource tone1B294E}' CaretBrush='{DynamicResource tone253461}' BorderBrush='{DynamicResource tone95A1C1}' Padding='10,7' Margin='0,6,0,12'/></StackPanel>
<DockPanel DockPanel.Dock='Bottom' Margin='0,16,0,0'><Button Name='Accept' IsEnabled='False' DockPanel.Dock='Right' Padding='18,10' Background='{DynamicResource toneCBBEFF}'>Apply selection</Button><Button IsCancel='True' DockPanel.Dock='Right' Margin='8,0' Padding='14,7'>Cancel</Button><TextBlock Name='Summary' VerticalAlignment='Center' Foreground='{DynamicResource tone006258}'/></DockPanel>
<ScrollViewer Background='{DynamicResource toneF4F7FF}' VerticalScrollBarVisibility='Auto'><StackPanel Name='AppRows' Margin='8'/></ScrollViewer></DockPanel></Window>";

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

 var w1=(Window)XamlReader.Parse(AppUI);DialogTheme(w1);w1.Measure(new Size(875,690));w1.Arrange(new Rect(0,0,875,690));
}
[System.Runtime.InteropServices.DllImport("dwmapi.dll")]
static extern int DwmSetWindowAttribute(IntPtr hwnd,int attribute,ref int value,int size);
[System.Runtime.InteropServices.DllImport("dwmapi.dll")]
static extern int DwmGetWindowAttribute(IntPtr hwnd,int attribute,out int value,int size);
static int captionResult=-1; static bool night;
static readonly string themeFile="appearance.txt";
static bool ReadTheme(){
 try{return File.ReadAllText(Path.Combine(store,themeFile)).Trim()=="dark";}catch{return false;}
}
static readonly Dictionary<string,string> tones=new Dictionary<string,string>{
{"387DC3","3079C0"},{"2063AD","2068B5"},{"174B8D","185395"},
{"DCE7FC","181B2E"},
{"C9DBF2","202747"},
{"D5D9EE","1F304A"},
{"CADFEE","143143"},
{"70B4DBE1","68104C55"},
{"77BFC5EC","79305483"},
{"94B5DAF1","88213E62"},
{"64C9C7E8","5A244B72"},
{"00B4DBE1","00104C55"},
{"00BFC5EC","00305483"},
{"00B5DAF1","00213E62"},
{"00C9C7E8","00244B72"},
{"00DCE7FC","00181B2E"},
{"277177B0","88040712"},
{"65FFFFFF","A00F1321"},
{"68FFFFFF","553A4068"},
{"BDFFFFFF","DE252940"},
{"A6FFFFFF","C21A1D2E"},
{"A8FFFFFF","BC414763"},
{"9EFFFFFF","B5356094"},
{"AAFFFFFF","C0252940"},
{"B3FFFFFF","DB15182A"},
{"CFFFFFFF","EF161A28"},
{"DDFFFFFF","B4314769"},
{"94EAF2FC","A021485E"},
{"BEFFFFFF","A9446085"},
{"F0FFFFFF","506974A4"},
{"EFFFFFFF","40576288"},
{"CDFFFFFF","4963739B"},
{"B5FFFFFF","455C6388"},
{"70FFFFFF","54313754"},
{"87FFFFFF","803E4668"},
{"C2FFFFFF","903E638B"},
{"60DCE3FA","9C343753"},
{"739F9EFF","694F478A"},
{"70D3DFFF","803F496C"},
{"235D688D","305F6991"},
{"405D70A2","80546388"},
{"457583AE","7559617C"},
{"B5E0E4FF","A742406B"},
{"94B9CFFF","A7375379"},
{"C9C6B8FF","C0504274"},
{"E3E6FE","343B58"},
{"F4F7FF","20243A"},
{"F5F8FF","20243A"},
{"EAF0FF","1D2032"},
{"D8D3FF","494272"},
{"CBBEFF","514781"},
{"19243F","F3F3FF"},
{"1B294E","E8EEFF"},
{"162545","F7F6FF"},
{"202E51","F4F2FF"},
{"243253","F1F3FF"},
{"253461","FFFFFF"},
{"394766","D2DAF4"},
{"372986","F1EBFF"},
{"3B4766","CFD5EA"},
{"3E4A69","D3D8EF"},
{"403798","E7DCFF"},
{"414C70","C8CCEA"},
{"415073","C6CBE5"},
{"423793","EDE3FF"},
{"425279","C5CCE9"},
{"4536A1","DBCEFF"},
{"475674","C6CDE7"},
{"4B5678","BBC1E0"},
{"4C5979","B9C1E2"},
{"503BC3","E5D9FF"},
{"5141AC","D0BBFF"},
{"514296","D9CCFF"},
{"516080","B8C2DE"},
{"523CA0","E6D8FF"},
{"536587","B3BEDB"},
{"574BA5","BEA6FA"},
{"5843C5","C9B4FF"},
{"586786","AFBAD9"},
{"5943BA","E3D7FF"},
{"5F50D4","8D75E9"},
{"6248DA","B9A2FF"},
{"76819D","8995B1"},
{"7886A3","8E98B6"},
{"8091BA","7680A1"},
{"95A1C1","7885AD"},
{"006258","7AE0C9"},
{"00645F","88E9D5"},
{"00695F","81DCC5"},
{"E3DCFF","48386A"},
{"C4EFE9","20464C"},
{"D1E6FF","293F66"},
{"FFE2C6","593F34"},
{"6146C4","D9C0FF"},
{"2359B2","A4CDFF"},
{"994608","FFCC95"}
};
static System.Windows.Media.SolidColorBrush Paint(string hex){
 string value;
 // Nordic Blue accents. Keep dark surfaces separate from foreground and action colors.
 if(new[]{"372986","403798","423793","4536A1","514296","5141AC","523CA0","574BA5"}.Contains(hex))hex=night?"B9DBFF":"184C83";
 else if(new[]{"503BC3","5843C5","5943BA","6248DA","6146C4"}.Contains(hex))hex=night?"85C2FF":"2063AD";
 else if(hex=="5F50D4")hex=night?"286FBA":"2063AD";
 else if(hex=="C9C6B8FF"||hex=="CBBEFF")hex=night?"324F76":"C1DAF6";
 else if(hex=="B5E0E4FF"||hex=="E3DCFF"||hex=="D8D3FF")hex=night?"304568":"E0EFFF";
 else if(night&&tones.TryGetValue(hex,out value))hex=value;
 var brush=(System.Windows.Media.SolidColorBrush)new System.Windows.Media.BrushConverter().ConvertFromString("#"+hex);
 brush.Freeze();return brush;
}
static void Palette(Window window){
 foreach(var k in tones.Keys){
 var brush=Paint(k);window.Resources["tone"+k]=brush;window.Resources["color"+k]=brush.Color;
 }
}
static void SwitchTheme(bool darkMode,bool save){
 night=darkMode;Palette(w);Caption(w);
 if(save)try{WriteLocal(themeFile,night?"dark":"light");}catch(Exception ex){Say("Could not save appearance. "+ex.Message);}
}
static void InitTheme(){
 var toggle=Get<System.Windows.Controls.Primitives.ToggleButton>("Night");
 toggle.IsChecked=night;
 toggle.Click+=(s,e)=>SwitchTheme(toggle.IsChecked==true,true);
}
static void ThemeTest(){
 var toggle=Get<System.Windows.Controls.Primitives.ToggleButton>("Night");
 var previous=Selected();
 foreach(bool mode in new[]{true,false}){
 toggle.IsChecked=mode;toggle.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,toggle));
 w.UpdateLayout();
 if(night!=mode||ReadTheme()!=mode||!previous.SequenceEqual(Selected())||w.Background.ToString()!=Paint("DCE7FC").ToString())throw new Exception("Appearance");
 var gradient=(System.Windows.Media.LinearGradientBrush)Get<Button>("Start").Background; if(gradient.GradientStops[1].Color.ToString()!=(mode?"#FF2068B5":"#FF2063AD"))throw new Exception("Nordic Blue");
 var settings=SettingsWindow();settings.Measure(new Size(650,600));settings.Arrange(new Rect(0,0,650,600));
 if(settings.Background.ToString()!=Paint("DCE7FC").ToString())throw new Exception("Dialog theme");
 }
 Console.WriteLine("Theme switch OK");
}

static void Caption(Window window){
 try{
 var handle=new System.Windows.Interop.WindowInteropHelper(window).Handle;
 if(handle==IntPtr.Zero)return;
 int dark=night?1:0,frame=night?0x2E1B18:0xFCE7DC,ink=night?0xFFF3F3:0x3F2419,corner=2,edge=night?0x554337:0xE6CDBE;
 DwmSetWindowAttribute(handle,20,ref dark,4);
 DwmSetWindowAttribute(handle,33,ref corner,4);
 DwmSetWindowAttribute(handle,34,ref edge,4);
 int result=DwmSetWindowAttribute(handle,35,ref frame,4);captionResult=result;
 DwmSetWindowAttribute(handle,36,ref ink,4);
 }catch(DllNotFoundException){}catch(EntryPointNotFoundException){}
 }
static void Theme(Window window){
 Palette(window);window.SourceInitialized+=(s,e)=>Caption(window);
 using(var icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location))window.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(icon.Handle,Int32Rect.Empty,System.Windows.Media.Imaging.BitmapSizeOptions.FromEmptyOptions());
 var area=SystemParameters.WorkArea;
 if(area.Width>0&&area.Height>0){
 window.MinWidth=Math.Min(area.Width,window.MinWidth);
 window.MinHeight=Math.Min(area.Height,window.MinHeight);
 window.Width=Math.Min(window.Width,area.Width);
 window.Height=Math.Min(window.Height,area.Height);
 }
}
static void DialogTheme(Window dialog){
 Theme(dialog);
 dialog.Background=Paint("DCE7FC");
 dialog.Resources[typeof(Button)]=w.Resources[typeof(Button)];dialog.Resources[typeof(CheckBox)]=w.Resources["SmallCheck"];dialog.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)]=w.Resources[typeof(System.Windows.Controls.Primitives.ScrollBar)];
 foreach(var name in new[]{"Go","Accept","Inventory"}){
 var button=dialog.FindName(name) as Button;
 if(button!=null)button.Foreground=Paint("19243F");
 }
}
const string DonationUrl="https://www.paypal.com/donate/?business=3VU6UEE3E5K6Q&no_recurring=0&item_name=development&currency_code=NOK";
static void BindDonation(Window dialog){
 var button=(Button)dialog.FindName("Donate");
 var hint=(TextBlock)dialog.FindName("DonationHint");
 Uri uri;
 if(!Uri.TryCreate(DonationUrl,UriKind.Absolute,out uri)||uri.Scheme!="https"||!uri.IsDefaultPort||uri.UserInfo!=""||
    !(new[]{"www.paypal.com","paypal.com","paypal.me","www.paypal.me"}).Contains(uri.Host)||uri.AbsolutePath=="/"){
  button.IsEnabled=false;
  hint.Text="Donation link unavailable.";
  return;
 }
 button.ToolTip=uri.AbsoluteUri;
 button.Click+=(sender,e)=>{
  try{
   using(var browser=System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri){UseShellExecute=true})){}
  }catch(Exception){
   MessageBox.Show(dialog,"Could not open your browser. Check your default browser settings and try again.","Savepunkt");
  }
 };
}
static Window SettingsWindow(){
 var d=(Window)XamlReader.Parse(SettingsUI);DialogTheme(d);BindStorage(d);BindDonation(d);
 ((Button)d.FindName("BackupPreferences")).Click+=(s,e)=>Preferences(d);
 var label=(TextBlock)d.FindName("CurrentFolder");
 Action refresh=()=>label.Text=dest??"No destination selected";
 refresh();
 ((Button)d.FindName("ChangeFolder")).Click+=(s,e)=>{
 var path=Pick();if(path==null)return;
 dest=path;Get<TextBlock>("PathLabel").Text=path;refresh();
 };
 ((TextBox)d.FindName("Terms")).Text=Resource("license");
 return d;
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
const string SettingsUI=@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Title='Savepunkt  ·  Settings' Width='650' Height='600' MinWidth='460' MinHeight='380' WindowStartupLocation='CenterOwner' Foreground='{DynamicResource tone19243F}' FontFamily='Segoe UI' FontSize='14'>
<DockPanel Margin='24'>
<TextBlock DockPanel.Dock='Top' FontSize='25' FontWeight='SemiBold' Margin='0,0,0,18'>Settings</TextBlock>
<Button DockPanel.Dock='Bottom' IsCancel='True' HorizontalAlignment='Right' Margin='0,14,0,0' Background='{DynamicResource tone5F50D4}' Foreground='White' Padding='24,9'>Close</Button>
<ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel>
<Border CornerRadius='16' Padding='16' Margin='0,0,0,12' Background='{DynamicResource toneAAFFFFFF}' BorderBrush='{DynamicResource toneEFFFFFFF}' BorderThickness='1'>
<StackPanel><Button Name='BackupPreferences' Padding='14,9' HorizontalAlignment='Left' Margin='0,0,0,14'>Backup options and schedule</Button><DockPanel><Button Name='ChangeStorage' DockPanel.Dock='Right' VerticalAlignment='Center' Margin='12,0,0,0'>Turn on</Button><StackPanel>
<TextBlock FontWeight='SemiBold'>Portable mode</TextBlock><TextBlock Name='StorePath' TextWrapping='Wrap' Margin='0,5,0,4' Foreground='{DynamicResource tone425279}'/>
<TextBlock TextWrapping='Wrap' FontSize='12'>Keep settings, profiles and history in Data next to Savepunkt. Your backup destination stays separate.</TextBlock></StackPanel></DockPanel></StackPanel></Border>

<Border CornerRadius='16' Padding='16' Background='{DynamicResource toneAAFFFFFF}' BorderBrush='{DynamicResource toneEFFFFFFF}' BorderThickness='1'>
<DockPanel><Button Name='ChangeFolder' DockPanel.Dock='Right' VerticalAlignment='Center' Margin='12,0,0,0'>Choose folder</Button><StackPanel>
<TextBlock FontWeight='SemiBold'>Destination for current selection</TextBlock><TextBlock Name='CurrentFolder' TextWrapping='Wrap' Margin='0,5,0,0' Foreground='{DynamicResource tone425279}'/></StackPanel></DockPanel></Border>
<Border CornerRadius='16' Padding='16' Background='{DynamicResource toneAAFFFFFF}' BorderBrush='{DynamicResource toneEFFFFFFF}' BorderThickness='1' Margin='0,12,0,0'>
<DockPanel><Button Name='Donate' DockPanel.Dock='Right' VerticalAlignment='Center' Margin='12,0,0,0' Padding='14,9'>Donate with PayPal</Button>
<StackPanel><TextBlock FontWeight='SemiBold'>Support Savepunkt</TextBlock>
<TextBlock Name='DonationHint' TextWrapping='Wrap' Margin='0,5,0,0' Foreground='{DynamicResource tone425279}'>Opens PayPal in your default browser.</TextBlock></StackPanel></DockPanel></Border>
<Border CornerRadius='16' Padding='16' Background='{DynamicResource toneAAFFFFFF}' BorderBrush='{DynamicResource toneEFFFFFFF}' BorderThickness='1' Margin='0,12,0,0'>
<Expander Header='About Savepunkt' Name='AboutSection' Foreground='{DynamicResource tone19243F}' FontWeight='SemiBold'><StackPanel Margin='6,12,0,0'>
<TextBlock>Savepunkt 1.2.0</TextBlock>
<Expander Name='Licenses' Header='Third-party licenses' Foreground='{DynamicResource tone403798}' Margin='0,12,0,0'><StackPanel Margin='0,10,0,0'>
<TextBlock Foreground='{DynamicResource tone19243F}'>Ludusavi Manifest · MIT</TextBlock>
<TextBlock FontWeight='Normal' Foreground='{DynamicResource tone425279}' TextWrapping='Wrap' Margin='0,4,0,8'>Local game database excerpt based on PCGamingWiki data.&#10;https://github.com/mtkennerly/ludusavi-manifest</TextBlock>
<TextBox Name='Terms' FontWeight='Normal' FontSize='13' Background='{DynamicResource toneCFFFFFFF}' Foreground='{DynamicResource tone19243F}' Padding='10' Height='192' BorderThickness='0' IsReadOnly='True' TextWrapping='Wrap' VerticalScrollBarVisibility='Auto'/>
</StackPanel></Expander></StackPanel></Expander></Border></StackPanel></ScrollViewer></DockPanel></Window>";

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
 foreach(var name in new[]{"Special","Personal","Overview","History","Profiles","Apps","Start","Fast","Scan","Extra","AddFiles","Sort","Watch","Reinstall","Preview","Target","Db","Custom","Recover","Settings"}){
 var b=Get<Button>(name);if(b.ActualWidth<45||b.ActualHeight<20)throw new Exception("Layout "+name);
 }
 }
}
static Window w;
static T Get<T>(string n) where T:FrameworkElement{return (T)w.FindName(n);}
static string dest;
static List<string> dirs=new List<string>();
static bool Under(string a,string b){return (a.TrimEnd('\\')+"\\").StartsWith(b.TrimEnd('\\')+"\\",StringComparison.OrdinalIgnoreCase);}
static bool Link(string p){return (File.GetAttributes(p)&FileAttributes.ReparsePoint)!=0;}
static IEnumerable<string> Walk(string p,List<string> errors,bool scan){
 string[] entries;
 try{if(Link(p)){errors.Add(p+" (link)");yield break;}entries=Directory.GetFileSystemEntries(p);}
 catch(Exception e){errors.Add(p+" "+e.Message);yield break;}
 foreach(var f in entries){
 bool dir;
 try{if(Link(f)){errors.Add(f+" (link)");continue;}dir=Directory.Exists(f);}
 catch(Exception e){errors.Add(f+" "+e.Message);continue;}
 if(!dir){yield return f;continue;}
 if(scan && new[]{"cache","temp","code cache","gpucache","node_modules","crashdumps","webcache"}.Contains(Path.GetFileName(f).ToLowerInvariant()))continue;
 foreach(var x in Walk(f,errors,scan))yield return x;
 }
}
static Dictionary<string,string> known=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
static string[] Locations(string roaming,string pub,string data,string steam){
 known.Clear();
 known[roaming+@"\Goldberg SteamEmu Saves"]="Goldberg";
 known[roaming+@"\GSE Saves"]="GSE";
 known[roaming+@"\Goldberg UplayEmu Saves"]="Goldberg Uplay";
 known[roaming+@"\FLT"]="FLT";
 known[pub+@"\Steam\CODEX"]="CODEX";
 known[pub+@"\Steam\RUNE"]="RUNE";
 known[pub+@"\EMPRESS"]="EMPRESS";
 known[pub+@"\OnlineFix"]="OnlineFix";
 known[pub+@"\uPlay\CODEX\Saves"]="CODEX · Ubisoft";
 known[data+@"\Steam\RLD!"]="RELOADED";
 known[steam]="Steam";
 return known.Keys.ToArray();
}
static bool Number(string n){return n.Length>0 && n.All(char.IsDigit);}
static HashSet<string> markers=new HashSet<string>(new[]{"saves","savegames","saved games","savedata","savegame","save","save data","3DMGAME","win64_save","GSE Saves","Goldberg SteamEmu Saves"},StringComparer.OrdinalIgnoreCase);
static HashSet<string> extensions=new HashSet<string>(new[]{".sav",".save",".rpgsave",".ess",".sl2",".lsv",".fos",".sgm"},StringComparer.OrdinalIgnoreCase);
static void Search(string p,string root,HashSet<string> hits,List<string> errors){
 try{
 if(Link(p)){errors.Add(p);return;}
 string label;
 if(known.TryGetValue(p,out label)){
 if(label!="Steam"){
 hits.Add(p);
 foreach(var game in Directory.GetDirectories(p))if(Number(Path.GetFileName(game))&&!Link(game))hits.Add(game);
 return;}
 foreach(var user in Directory.GetDirectories(p)){
 if(!Number(Path.GetFileName(user))||Link(user))continue;
 foreach(var game in Directory.GetDirectories(user)){
 var remote=Path.Combine(game,"remote");
 if(Number(Path.GetFileName(game))&&Directory.Exists(remote)&&!Link(game)&&!Link(remote))hits.Add(remote);
 }
 }
 return;
 }
 var name=Path.GetFileName(p);
 if(markers.Contains(name)||(name.Equals("remote",StringComparison.OrdinalIgnoreCase)&&Number(Path.GetFileName(Path.GetDirectoryName(p))))){hits.Add(p);return;}
 if(new[]{"cache","temp","code cache","gpucache","node_modules","crashdumps","webcache"}.Contains(name.ToLowerInvariant()))return;
 if(p!=root && Directory.EnumerateFiles(p).Any(f=>extensions.Contains(Path.GetExtension(f)))){hits.Add(p);return;}
 foreach(var sub in Directory.EnumerateDirectories(p))Search(sub,root,hits,errors);
 }catch(Exception e){errors.Add(p+" "+e.Message);}
}
static string[] Find(string[] roots,List<string> errors){
 var hits=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 foreach(var r in roots.Where(Directory.Exists))Search(r,r,hits,errors);
 return hits.OrderByDescending(x=>known.ContainsKey(x)).ThenBy(x=>x).ToArray();
}
static string Hash(Stream s){using(var h=SHA256.Create())return Convert.ToBase64String(h.ComputeHash(s));}
static string Copy(string target,string[] src,Action<string> status,bool fromUI=false,Plan plan=null,Job job=null){
 if(LinkedParent(target)||src.Any(p=>LinkedParent(p)))throw new Exception("Choose folders without links.");
 if(src.Any(p=>Under(target,p)))throw new Exception("Choose a destination outside the source folders.");
 var log=new List<string>();
 if(src.Any(x=>filters.Keys.Any(y=>Under(y,x)&&!string.Equals(x,y,StringComparison.OrdinalIgnoreCase))))throw new Exception("A folder includes a filtered app profile. Deselect its parent folder.");
 if(plan!=null)log.AddRange(plan.Errors);
 var files=plan!=null?plan.Files:src.Where(p=>!src.Any(q=>!string.Equals(p,q,StringComparison.OrdinalIgnoreCase)&&Under(p,q))).SelectMany(p=>fromUI?Sources(p,log):RawFiles(p,log)).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 if(files.Length==0)throw new Exception("No readable files found. Check the folders and permissions.");
 var root=Path.Combine(target,"Savepunkt-"+DateTime.Now.ToString("yyyyMMdd-HHmmss")+"-"+Guid.NewGuid().ToString("N").Substring(0,6));
 Directory.CreateDirectory(root);
 if(job!=null)job.Root=root;
 var baseline=new Baseline(target);var index=new List<string>();int ok=0,i=0;
 foreach(var f in files){
 if(job!=null){job.Index=i+1;job.Current=f;if(job.Cancel)break;}
 if(i++%25==0)status("Copying and verifying  ·  "+i+" / "+files.Length);
 try{
 if(LinkedParent(Path.GetDirectoryName(f))||Link(f))throw new Exception("Skipped link");
 var to=Path.Combine(root,f.Substring(0,1),f.Substring(3));
 if(job!=null){job.Check();if(new FileInfo(f).Length!=plan.Lengths[f])throw new IOException("File size changed after preview");}
 var hash=baseline.Reuse(f,to,to.Substring(root.Length+1),job)??Verified(f,to,null,job);
 if(job!=null)job.VerifiedBytes+=plan.Lengths[f];
 index.Add(hash+"\t"+to.Substring(root.Length+1));ok++;
 }catch(OperationCanceledException){break;}catch(Exception e){log.Add(f+"  "+e.Message);}
 }
 File.WriteAllLines(Path.Combine(root,"Savepunkt.tsv"),index);
 File.WriteAllLines(Path.Combine(root,"Folders.tsv"),Folders().Select(x=>x.Key+"\t"+x.Value));
 File.WriteAllLines(Path.Combine(root,"Applications.txt"),Inventory(),System.Text.Encoding.UTF8);
 string report=(job!=null&&job.Cancel?"Canceled · ":"")+ok+" of "+files.Length+" files verified. Errors or skipped items: "+log.Count;
 File.WriteAllLines(Path.Combine(root,"Report.txt"),new[]{report,"Reused via hard links: "+baseline.Reused,"Selected folders:"}.Concat(src).Concat(new[]{"Errors or skipped items:"}).Concat(log));
 return report+"\n"+root;
}
static void Add(string p,bool selected){
 #if !DEMO
 if(!loading&&!Available(p))return;
#endif
 if(dirs.Any(x=>string.Equals(x,p,StringComparison.OrdinalIgnoreCase)))return;
 if(p.Length<=3||p[1]!=':'){MessageBox.Show("Select a subfolder on a local drive.");return;}
 dirs.Add(p);if(selected)picks.Set(p,true);
 var label=directFiles.Contains(p)?Path.GetFileName(p):Label(p);
 var colors=new[]{"#E3DCFF","#C4EFE9","#D1E6FF","#FFE2C6"};
 var inks=new[]{"#6146C4","#00695F","#2359B2","#994608"};
 int idx=(dirs.Count-1)%4;var bc=new System.Windows.Media.BrushConverter();
 var c=new CheckBox{Tag=p,Content=label,Uid="…",ToolTip=p,IsChecked=picks.State(p),Background=(System.Windows.Media.Brush)bc.ConvertFromString(colors[idx]),Foreground=(System.Windows.Media.Brush)bc.ConvertFromString(inks[idx])};
 c.SetResourceReference(CheckBox.BackgroundProperty,"tone"+colors[idx].Substring(1));c.SetResourceReference(CheckBox.ForegroundProperty,"tone"+inks[idx].Substring(1));c.Loaded+=(s,e)=>{if(directFiles.Contains(p)){((Button)c.Template.FindName("Expand",c)).Visibility=Visibility.Collapsed;((System.Windows.Shapes.Path)c.Template.FindName("SourceGlyph",c)).Data=System.Windows.Media.Geometry.Parse("M4,1 H14 L20,7 V22 H4 Z M14,1 V7 H20 M8,12 H16 M8,16 H16");}else Cover(c);};
 c.Click+=(s,e)=>{if(e.OriginalSource==c){picks.Set(p,c.IsChecked==true);SyncRows();}else if(e.OriginalSource==c.Template.FindName("Expand",c)){e.Handled=true;Details(c);}};Get<StackPanel>("Rows").Children.Add(c);QueueSize(c);if(!loading)Count();
}
static bool Active(CheckBox c){
 var p=(string)c.Tag;
 if(picks.Has(p))return true;
 return c.IsChecked==null&&picks.rules.Any(r=>r.Value&&Under(r.Key,p)&&!dirs.Any(d=>!string.Equals(d,p,StringComparison.OrdinalIgnoreCase)&&Under(d,p)&&Under(r.Key,d)));
}
static string[] Selected(){return Items().Where(Active).Select(c=>(string)c.Tag).ToArray();}
static IEnumerable<CheckBox> Items(){return Get<StackPanel>("Rows").Children.Cast<CheckBox>();}
static void Count(){
 string q=Get<TextBox>("Filter").Text.Trim();int visible=0,hidden=0;
 foreach(var c in Items()){
 bool show=(c.Content+" "+c.Tag).IndexOf(q,StringComparison.OrdinalIgnoreCase)>=0;
 c.Visibility=show?Visibility.Visible:Visibility.Collapsed;
 if(show)visible++;else if(Active(c))hidden++;
 }
 Get<TextBlock>("Hint").Visibility=q.Length==0?Visibility.Visible:Visibility.Hidden;
 Get<TextBlock>("Empty").Visibility=visible==0?Visibility.Visible:Visibility.Hidden;
 Get<TextBlock>("Empty").Text=dirs.Count==0?"Add files or a folder, or drop them here.":"No matches in the list";
 Get<TextBlock>("Count").Text=visible+" OF "+dirs.Count+" SOURCES     /     "+Selected().Length+" SELECTED"+(hidden>0?"   ("+hidden+" hidden)":"");
}
static readonly Queue<CheckBox> pendingSizes=new Queue<CheckBox>();
static bool calculating;
static void QueueSize(CheckBox row){
 row.Uid="…";
 if(!pendingSizes.Contains(row))pendingSizes.Enqueue(row);
 if(calculating)return;
 calculating=true;
 w.Dispatcher.BeginInvoke(new Action(ReadSizes),System.Windows.Threading.DispatcherPriority.Background);
}
static string MeasureSingle(string path){try{return Link(path)||LinkedParent(Path.GetDirectoryName(path))?"N/A":SizeText(new FileInfo(path).Length);}catch{return "N/A";}}
static string MeasureFolder(string path,string[] files){
 try{
 if(!Directory.Exists(path)||LinkedParent(path))return "N/A";
 var errors=new List<string>();long total=0;bool any=false;
 IEnumerable<string> list=files==null?Walk(path,errors,false):files;
 foreach(var f in list)try{
 if(files!=null&&(LinkedParent(Path.GetDirectoryName(f))||Link(f))){errors.Add(f);continue;}
 total+=new FileInfo(f).Length;any=true;
 }catch(Exception e){errors.Add(e.Message);}
 if(errors.Count>0&&!any)return "N/A";
 return SizeText(total)+(errors.Count>0?" *":"");
 }catch{return "N/A";}
}
static async void ReadSizes(){
 try{
 while(pendingSizes.Count>0){
 var c=pendingSizes.Dequeue();string path=(string)c.Tag;string[] files;filters.TryGetValue(path,out files);
 bool single=directFiles.Contains(path);var value=await Task.Run(()=>single?MeasureSingle(path):MeasureFolder(path,files));
 if(!pendingSizes.Contains(c)&&Get<StackPanel>("Rows").Children.Contains(c)&&c.Uid=="…")c.Uid=value;
 }
 }finally{calculating=false;}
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
static string SizeText(long n){
 string[] units={"B","KB","MB","GB","TB"};double v=n;int i=0;
 while(v>=1024&&i<4){i++;v/=1024;}
 return v.ToString("0.#",System.Globalization.CultureInfo.GetCultureInfo("en-US"))+" "+units[i];
}
static string store=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Savepunkt");
static bool testing,loading;
static HashSet<string> specialRoots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);static HashSet<string> projectRoots=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
static string activeName="Last selection";
static System.Web.Script.Serialization.JavaScriptSerializer Json(){return new System.Web.Script.Serialization.JavaScriptSerializer{MaxJsonLength=64000000};}
public class Profile{
 public string Name,Target;
 public string[] Paths,ProjectRoots,SpecialRoots,DirectFiles;
 public Dictionary<string,bool> Rules;
 public Dictionary<string,string[]> Filters;
 public Dictionary<string,string> Labels;
}
static string localStore=store;
static string portableStore=Path.Combine(AppDomain.CurrentDomain.BaseDirectory,"Data");
static bool portable,changingStore;
const string marker="Savepunkt.portable";
static bool IsPortable(string data){return File.Exists(Path.Combine(data,marker));}
static void StartStorage(){
 portable=IsPortable(portableStore);
 store=portable?portableStore:localStore;
 if(portable&&(LinkedParent(store)||Link(Path.Combine(store,marker))))throw new IOException("Portable Data must be a regular folder, not a link.");
}
static void SafeWrite(string folder,string name,string data){
 Directory.CreateDirectory(folder);
 string file=Path.Combine(folder,name),tmp=file+"."+Guid.NewGuid().ToString("N")+".tmp";
 try{
 File.WriteAllText(tmp,data,System.Text.Encoding.UTF8);
 if(!File.Exists(file)){File.Move(tmp,file);return;}
 if(Link(file))throw new IOException("Settings file is a link.");
 try{File.Replace(tmp,file,null);}
 catch(IOException){
 if(!File.Exists(tmp)||!File.Exists(file))throw;
 var saved=file+"."+Guid.NewGuid().ToString("N")+".previous";
 File.Move(file,saved);
 try{File.Move(tmp,file);}catch{File.Move(saved,file);throw;}
 File.Delete(saved);
 }
 }finally{if(File.Exists(tmp))File.Delete(tmp);}
}
static bool HasSavedData(string folder){
 return Directory.Exists(folder)&&(File.Exists(Path.Combine(folder,"session.json"))||File.Exists(Path.Combine(folder,themeFile))||File.Exists(Path.Combine(folder,"historikk.txt"))||Directory.GetFiles(folder,"profil-*.json").Length>0);
}
static void EnablePortable(bool transfer){
 if(string.Equals(Path.GetFullPath(localStore),Path.GetFullPath(portableStore),StringComparison.OrdinalIgnoreCase)||LinkedParent(portableStore))throw new IOException("Choose another location for the executable.");
 Directory.CreateDirectory(portableStore);
 if(transfer){
 if(HasSavedData(portableStore))throw new IOException("Existing portable data found. Reopen Settings to use it.");
 var stage=Path.Combine(portableStore,".setup-"+Guid.NewGuid().ToString("N"));
 Directory.CreateDirectory(stage);
 var moved=new List<string>();
 try{
 foreach(var src in Saved().Concat(new[]{Path.Combine(store,"historikk.txt")}).Where(File.Exists)){
 if(Link(src))throw new IOException("Cannot import a linked file.");
 File.Copy(src,Path.Combine(stage,Path.GetFileName(src)));
 }
 SafeWrite(stage,"session.json",Json().Serialize(CurrentProfile(activeName)));
 SafeWrite(stage,themeFile,night?"dark":"light");
 foreach(var file in Directory.GetFiles(stage)){
 var target=Path.Combine(portableStore,Path.GetFileName(file));File.Move(file,target);moved.Add(target);
 }
 SafeWrite(portableStore,marker,"Savepunkt portable mode");
 }catch{foreach(var target in moved)if(File.Exists(target))File.Move(target,Path.Combine(stage,Path.GetFileName(target)));throw;}
 finally{if(Directory.Exists(stage)&&Directory.GetFileSystemEntries(stage).Length==0)Directory.Delete(stage);}
 }else SafeWrite(portableStore,marker,"Savepunkt portable mode");
}
static void DisablePortable(){
 var flag=Path.Combine(portableStore,marker);
 if(!File.Exists(flag)||LinkedParent(portableStore)||Link(flag))throw new IOException("Portable folder unavailable. Reconnect the drive.");
 File.Delete(flag);
}
static void BindStorage(Window d){
 var text=(TextBlock)d.FindName("StorePath");var change=(Button)d.FindName("ChangeStorage");
 text.Text=(portable?"Portable mode is on":"Portable mode is off")+"\n"+store;
 change.Content=portable?"Turn off":"Turn on";
 change.Click+=(sender,args)=>{
 try{
 bool existing=!portable&&HasSavedData(portableStore);
 string detail=portable?"Keep your portable files in Data and use this PC's local settings next time.":existing?"Use the existing portable settings in Data. They will not be overwritten.":"Copy your current selection, theme, saved profiles and history to Data beside the app. This includes private folder names and paths. The original files stay on this PC.";
 if(MessageBox.Show(d,detail+"\n\n"+(portable?localStore:portableStore)+"\n\nSavepunkt will close. Open it again to use the new mode.","Portable mode",MessageBoxButton.OKCancel)!=MessageBoxResult.OK)return;
 SaveProfile(activeName,"session.json");
 if(!portable&&prefs.Frequency=="At sign-in")throw new Exception("Turn off the sign-in schedule before switching to portable mode.");
 if(portable)DisablePortable();else EnablePortable(!existing);
 changingStore=true;d.DialogResult=true;
 }catch(Exception ex){MessageBox.Show(d,"Could not change storage. Make sure the app folder is writable.\n"+ex.Message,"Portable mode");}
 };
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

static void WriteLocal(string name,string data){
 CheckStorage();
 SafeWrite(store,name,data);
}
static void CheckStorage(){
 if(portable&&(!IsPortable(store)||LinkedParent(store)))throw new IOException("Portable Data is unavailable. Reconnect the drive.");
}
static void SaveProfile(string name,string file){WriteLocal(file,Json().Serialize(CurrentProfile(name)));}
static Profile CurrentProfile(string name){
 var p=new Profile{Name=name,Target=dest,ProjectRoots=projectRoots.ToArray(),SpecialRoots=specialRoots.ToArray(),Paths=dirs.ToArray(),DirectFiles=directFiles.ToArray(),Rules=picks.rules,Filters=filters,Labels=Items().ToDictionary(c=>(string)c.Tag,c=>c.Content.ToString())};
 return p;
}
static void Remember(){try{SaveProfile(activeName,"session.json");}catch(Exception ex){Say("Could not save selection. "+ex.Message);}}
static void ApplyProfile(string file){
 var p=Json().Deserialize<Profile>(File.ReadAllText(file));
 if(p==null||p.Paths==null||p.Rules==null||p.Filters==null||p.Labels==null||p.Paths.Any(x=>x.Length<4||x[1]!=':'||Path.GetFullPath(x)!=x)||p.Filters.Any(kv=>kv.Value.Any(f=>!Under(Path.GetFullPath(f),kv.Key)||f!=Path.GetFullPath(f))))throw new Exception("Invalid profile.");
 loading=true;
 try{
 Get<TextBox>("Filter").Clear();Get<StackPanel>("Rows").Children.Clear();dirs.Clear();directFiles=new HashSet<string>((p.DirectFiles??new string[0]).Where(x=>p.Paths.Contains(x,CI)),CI);pendingSizes.Clear();openTrees.Clear();
 picks=new Picks();foreach(var rule in p.Rules)picks.rules[rule.Key]=rule.Value;
 filters=new Dictionary<string,string[]>(p.Filters,StringComparer.OrdinalIgnoreCase);
 specialRoots=new HashSet<string>(p.SpecialRoots??new string[0],StringComparer.OrdinalIgnoreCase);projectRoots=new HashSet<string>(p.ProjectRoots??new string[0],StringComparer.OrdinalIgnoreCase);activeName=p.Name=="Siste utvalg"?"Last selection":p.Name;dest=p.Target;ShowTarget();
 int missing=0;
 foreach(var path in p.Paths){
 Add(path,false);var row=Items().Last();string label;if(p.Labels.TryGetValue(path,out label)){
 if(label.Contains("programprofil")||label.Contains("profilfiler"))label=Path.GetFileName(path)+" · app profile";
 if(label.StartsWith("CAD og 3D"))label="CAD and 3D";
 if(label.StartsWith("Spill-ID "))label=Label(path);
 row.Content=label;}
 if(!Available(path)){missing++;row.Content=label+"  ·  unavailable";}
 }
 Say(activeName+"   ·   "+missing+" unavailable folders. Refresh the app selection for new profile files.");
 }finally{loading=false;Count();}
}
static void ShowTarget(){Get<TextBlock>("PathLabel").Text=dest==null?"No destination selected":dest+(Directory.Exists(dest)?"":"  ·  unavailable");}
static Window Sheet(string title,out StackPanel body,out StackPanel actions){
 var d=(Window)XamlReader.Parse(@"<Window xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Width='720' Height='580' MinWidth='520' MinHeight='350' WindowStartupLocation='CenterOwner' FontFamily='Segoe UI' FontSize='14' Foreground='{DynamicResource tone19243F}'>
 <DockPanel Margin='24'><TextBlock DockPanel.Dock='Top' FontSize='25' FontWeight='SemiBold' Name='Heading' Margin='0,0,0,16'/>
 <StackPanel DockPanel.Dock='Bottom' Name='Actions' Orientation='Horizontal' HorizontalAlignment='Right' Margin='0,16,0,0'/>
 <Border Padding='16' Background='{DynamicResource toneBDFFFFFF}' BorderBrush='{DynamicResource toneEFFFFFFF}' BorderThickness='1' CornerRadius='18'><ScrollViewer VerticalScrollBarVisibility='Auto'><StackPanel Name='Body'/></ScrollViewer></Border></DockPanel></Window>");
 DialogTheme(d);d.Title="Savepunkt  ·  "+title;((TextBlock)d.FindName("Heading")).Text=title;
 body=(StackPanel)d.FindName("Body");actions=(StackPanel)d.FindName("Actions");if(w.IsVisible)d.Owner=w;return d;
}
static TextBlock Note(Panel panel,string text,bool strong=false){
 var t=new TextBlock{Text=text,TextWrapping=TextWrapping.Wrap,FontSize=strong?17:14,FontWeight=strong?FontWeights.SemiBold:FontWeights.Normal,Margin=new Thickness(2,5,6,6)};
 panel.Children.Add(t);return t;
}
static Button Act(Panel panel,string title,Action action,bool primary=false){
 var button=new Button{Content=title,Margin=new Thickness(3,4,3,4),Padding=new Thickness(14,9,14,9)};
 if(primary){button.Background=Paint("5F50D4");button.Foreground=System.Windows.Media.Brushes.White;}
 button.Click+=(s,e)=>{try{action();}catch(Exception ex){MessageBox.Show(ex.Message,"Savepunkt");}};
 panel.Children.Add(button);return button;
}
static string[] Saved(){
 return Directory.Exists(store)?Directory.GetFiles(store,"profil-*.json").OrderByDescending(File.GetLastWriteTimeUtc).ToArray():new string[0];
}
static void Profiles(){
 StackPanel b,a;var d=Sheet("My profiles",out b,out a);
 Note(b,"Save current selection",true);Note(b,"Includes folders, individual selections, app filters and destination. Saving a new profile keeps previous profiles.");
 var name=new TextBox{Padding=new Thickness(10),Margin=new Thickness(2,6,2,10),MaxLength=64};b.Children.Add(name);
 Act(b,"Save as new profile",()=>{string n=name.Text.Trim();if(n=="")throw new Exception("Enter a profile name.");
 SaveProfile(n,"profil-"+Guid.NewGuid().ToString("N")+".json");activeName=n;Remember();Say("Profile saved · "+n);d.Close();},true);
 Note(b,"Load saved selection",true);
 var files=Saved();if(files.Length==0)Note(b,"No named profiles yet. Your last selection is saved when you close the app.");
 foreach(var file in files)try{
 var p=Json().Deserialize<Profile>(File.ReadAllText(file));
 Act(b,p.Name+"    ·    "+p.Paths.Length+" sources in list    ·    "+File.GetLastWriteTime(file).ToString("dd.MM.yyyy HH:mm"),()=>{
 if(MessageBox.Show("Replace the current selection with "+p.Name+"?","Load profile",MessageBoxButton.OKCancel)==MessageBoxResult.OK){ApplyProfile(file);d.Close();}
 });
 }catch{Note(b,"Could not read "+Path.GetFileName(file));}
 Act(a,"Close",d.Close);d.ShowDialog();
}
static string[] HistoryLines(){
 string path=Path.Combine(store,"historikk.txt");
 return File.Exists(path)?File.ReadAllLines(path).Reverse().Take(200).ToArray():new string[0];
}
static void Record(string root,string result,long bytes){
 CheckStorage();
 Directory.CreateDirectory(store);
 File.AppendAllText(Path.Combine(store,"historikk.txt"),DateTime.Now.ToString("dd.MM.yyyy HH:mm")+"\t"+result.Replace("\n"," ")+"\t"+SizeText(bytes)+"\t"+root+Environment.NewLine,System.Text.Encoding.UTF8);
}
static void Overview(bool history){
 StackPanel b,a;var d=Sheet(history?"History":"Overview",out b,out a);
 if(!history){
 Note(b,activeName,true);Note(b,Selected().Length+" active sources out of "+dirs.Count+" listed   ·   "+Saved().Length+" saved profiles");
 Note(b,"Destination",true);Note(b,dest??"Not selected");
 if(dest!=null)Note(b,Space(dest));
 Act(b,"Preview selection",()=>{d.Close();Preview();},true);
 }
 Note(b,history?"Latest 200 backups on this PC":"Recent backups",true);
 var entries=HistoryLines();if(entries.Length==0)Note(b,"No backups recorded yet.");
 foreach(var line in entries.Take(history?200:3)){
 var x=line.Split('\t');if(x.Length!=4)continue;
 Note(b,x[0]+"    ·    "+x[2],true);Note(b,x[1]+"\n"+x[3]);
 var report=Path.Combine(x[3],"Report.txt");if(!File.Exists(report))report=Path.Combine(x[3],"Rapport.txt");
 if(File.Exists(report))Act(b,"View report",()=>{StackPanel content,footer;var reportWindow=Sheet("Backup report",out content,out footer);reportWindow.Owner=d;Note(content,File.ReadAllText(report));Act(footer,"Close",reportWindow.Close);reportWindow.ShowDialog();});
 else Note(b,"Report unavailable.");if(File.Exists(Path.Combine(x[3],"Savepunkt.tsv")))Act(b,"Verify, compare or export",()=>ToolsFor(d,x[3]));
 }
 Act(a,"Close",d.Close);d.ShowDialog();
}
static HashSet<string> projectTypes=new HashSet<string>(new[]{".stl",".3mf",".step",".stp",".fcstd",".scad",".iges",".igs",".obj",".gcode",".blend",".dxf",".dwg",".f3d",".ipt",".sldprt",".sldasm"},StringComparer.OrdinalIgnoreCase);
static string[] Projects(string dir,List<string> log){return Walk(dir,log,false).Where(x=>projectTypes.Contains(Path.GetExtension(x))).ToArray();}
static void Personal(){
 StackPanel b,a;var d=Sheet("Personal folders",out b,out a);
 Note(b,"Choose entire folders",true);Note(b,"Includes all files in selected folders. You can refine your selection in the folder tree.");
 var places=new Dictionary<string,string>{{"Documents",Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments)},{"Desktop",Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory)},{"Pictures",Environment.GetFolderPath(Environment.SpecialFolder.MyPictures)},{"Videos",Environment.GetFolderPath(Environment.SpecialFolder.MyVideos)},{"Music",Environment.GetFolderPath(Environment.SpecialFolder.MyMusic)},{"Downloads",Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Downloads")}};
 var boxes=new List<CheckBox>();
 foreach(var kv in places.Where(x=>Directory.Exists(x.Value))){
 var box=new CheckBox{Content=kv.Key+"   ·   "+kv.Value,Tag=kv.Value,Margin=new Thickness(5,8,5,8)};boxes.Add(box);b.Children.Add(box);
 }
 Note(b,"CAD and 3D files only",true);
 Note(b,"Choose one project folder to find .3mf, .stl, .step, .FCStd, .scad, .blend and other project files. New files are detected before each backup.");
 var scan=new Button{Content="Scan project folder",Margin=new Thickness(0,5,0,5)};b.Children.Add(scan);
 var info=Note(b,"");string source=null;string[] files=null;bool busy=false;
 d.Closing+=(s,e)=>e.Cancel=busy;
 scan.Click+=async(s,e)=>{
 var dir=Pick();if(dir==null||dir.Length<=3)return;
 busy=true;d.IsEnabled=false;info.Text="Scanning…";source=null;files=null;
 try{var log=new List<string>();files=await Task.Run(()=>Projects(dir,log));source=dir;info.Text=files.Length+" project files in "+dir+"   ·   "+log.Count+" skipped";}
 catch(Exception ex){info.Text=ex.Message;}finally{busy=false;d.IsEnabled=true;}
 };
 Act(a,"Cancel",d.Close);Act(a,"Add selected",()=>{
 var full=boxes.Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToArray();
 if(full.Length==0&&(files==null||files.Length==0))throw new Exception("Choose a folder or scan for project files first.");
 bool project=files!=null&&files.Length>0;
 if(full.Any(p=>filters.Keys.Any(k=>Under(k,p))||(project&&Under(source,p))))throw new Exception("Choose either the entire folder or the filtered selection. They overlap.");
 if(project&&filters.ContainsKey(source)&&!projectRoots.Contains(source))throw new Exception("This folder has an active app filter.");
 if(project&&Selected().Any(p=>Under(source,p)&&!filters.ContainsKey(p)))throw new Exception("Deselect the project folder or its parent first.");
 foreach(var path in full){Add(path,false);picks.Set(path,true);}
 if(project){
 projectRoots.Add(source);filters[source]=files;Add(source,false);picks.Set(source,true);
 var row=Items().First(x=>string.Equals((string)x.Tag,source,StringComparison.OrdinalIgnoreCase));QueueSize(row);row.Content="CAD and 3D   ·   "+files.Length+" files";
 if(openTrees.ContainsKey(row))Details(row);
 }
 Get<TextBox>("Filter").Clear();SyncRows();d.Close();Say("Selection updated. Click Show to review files.");
 },true);d.ShowDialog();
}
class Plan{
 public string[] Roots,Files;
 public long Total;
 public Dictionary<string,long> Sizes=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
 public Dictionary<string,long> Lengths=new Dictionary<string,long>(StringComparer.OrdinalIgnoreCase);
 public List<string> Errors=new List<string>();
 public string Apps;
}
static Plan Prepare(string[] src){
 var plan=new Plan{Roots=src};var omit=Patterns(prefs.Exclude);
 if(src.Any(x=>filters.Keys.Any(y=>Under(y,x)&&!string.Equals(x,y,StringComparison.OrdinalIgnoreCase))))throw new Exception("A folder contains a filtered selection. Deselect its parent or load another profile.");
 foreach(var p in src){
 long size=0;
 if(!Available(p)||LinkedParent(p)){plan.Errors.Add("Unavailable or linked folder · "+p);continue;}
 if(projectRoots.Contains(p))filters[p]=Projects(p,plan.Errors);if(specialRoots.Contains(p))filters[p]=AlternativeFiles(p,plan.Errors);
 foreach(var file in Sources(p,plan.Errors))try{if(omit.Any(rule=>rule.IsMatch(file)))continue;
 if(LinkedParent(Path.GetDirectoryName(file))||Link(file))throw new Exception("Link");
 long n=new FileInfo(file).Length;size+=n;
 if(!plan.Lengths.ContainsKey(file)){plan.Lengths[file]=n;plan.Total+=n;}
 }catch(Exception e){plan.Errors.Add(file+" · "+e.Message);}
 plan.Sizes[p]=size;
 }
 plan.Files=plan.Lengths.Keys.ToArray();plan.Apps=Running(src);return plan;
}
static string Running(string[] paths){
 var found=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
 try{
 var keys=new string[]{"bambu","freecad","gibbs","fancontrol","lghub","afterburner","rtss","steam","chrome","msedge","blender","openscad","code","studio64","devenv","losslessscaling","pxplay","codex","qbittorrent","consolepc","doom","thegreatcircle"};
 var all=string.Join("|",paths).ToLowerInvariant().Replace(" ","");
 foreach(var proc in System.Diagnostics.Process.GetProcesses())using(proc)try{
 string name=proc.ProcessName,token=name.ToLowerInvariant().Replace(" ","");
 if(keys.Any(k=>token.StartsWith(k)&&(all.Contains(k)||(k=="msedge"&&all.Contains("edge"))||(k=="rtss"&&all.Contains("rivatuner"))||(k=="studio64"&&all.Contains("androidstudio"))||(k=="devenv"&&all.Contains("visualstudio"))))||(token.Length>=5&&all.Contains(token)))found.Add(name);
 }catch{}
 return found.Count==0?"No known matches. Close games and apps before starting.":"Possible matches · "+string.Join(", ",found)+". Close these before copying.";
 }catch{return "Could not check running apps.";}
}
static long Free(string path){
 try{if(string.IsNullOrEmpty(path)||!Directory.Exists(path))return -1;
 long free,total,raw;if(GetDiskFreeSpaceEx(path,out free,out total,out raw))return free;}catch{}return -1;
}
[System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
static extern bool GetDiskFreeSpaceEx(string path,out long free,out long total,out long raw);
static string Space(string p){long n=Free(p);return n<0?"Destination or available space unavailable.":SizeText(n)+" free";}
static string Problem(Plan plan,string path){
 if(plan.Files.Length==0)return "No accessible files selected.";
 if(string.IsNullOrEmpty(path)||!Directory.Exists(path))return "Select an available destination.";
 if(path.Length<3||path[1]!=':')return "Choose a local or mapped drive.";
 if(plan.Roots.Any(p=>Under(path,p)))return "Destination is inside a source folder.";
 if(LinkedParent(path))return "Choose a destination without links.";
 long free=Free(path);if(free<0)return "Cannot check available space.";
 if(free<plan.Total+1048576L+plan.Files.LongLength*4096L)return "Insufficient space including room for the index and report.";
 return "";
}
static bool PreviewDialog(Plan plan){
 StackPanel b,a;var d=Sheet("Backup preview",out b,out a);
 d.Height=705;
 var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=3,Margin=new Thickness(0,0,0,10)};b.Children.Add(cards);
 foreach(var pair in new[]{new[]{"Total size",SizeText(plan.Total)},new[]{"Unique files",plan.Files.Length.ToString("N0")},new[]{"Sources",plan.Roots.Length.ToString()}}){
 var card=new StackPanel();Note(card,pair[0]);Note(card,pair[1],true);
 cards.Children.Add(new Border{CornerRadius=new CornerRadius(14),Margin=new Thickness(3),Padding=new Thickness(9),Background=Paint("E3E6FE"),Child=card});
 }
 Note(b,"Destination",true);var target=Note(b,"");
 var meter=new ProgressBar{Maximum=100,Height=8,Margin=new Thickness(2,4,2,4),Foreground=Paint("5843C5")};b.Children.Add(meter);
 var warning=Note(b,"");
 warning.Foreground=(night?System.Windows.Media.Brushes.LightSalmon:System.Windows.Media.Brushes.DarkRed);
 var choose=Act(b,"Choose destination",()=>{});
 Note(b,"Running apps · estimated",true);Note(b,plan.Apps);
 if(prefs.Smart)Note(b,"Smart Backup · unchanged files may share storage with an older backup.");if(!string.IsNullOrWhiteSpace(prefs.Exclude))Note(b,"Exclusions · "+prefs.Exclude);Note(b,"The backup is unencrypted and includes Applications.txt. Files are verified with SHA-256.");
 if(plan.Errors.Count>0){
 var alert=Note(b,plan.Errors.Count+" skipped",true);alert.Foreground=(night?System.Windows.Media.Brushes.LightSalmon:System.Windows.Media.Brushes.DarkRed);
 Note(b,string.Join("\n",plan.Errors.Take(5)));
 }
 var folders=new Expander{Header="Sources and sizes",Margin=new Thickness(0,6,0,8)};
 var detail=new StackPanel();foreach(var kv in plan.Sizes)Note(detail,SizeText(kv.Value)+"   ·   "+kv.Key);folders.Content=detail;b.Children.Add(folders);
 var files=new Expander{Header="All selected files",Margin=new Thickness(0,4,0,8)};
 files.Content=new ListBox{Background=Paint("F4F7FF"),Foreground=Paint("19243F"),ItemsSource=plan.Files,Height=160};b.Children.Add(files);
 Act(a,"Back",d.Close);
 var go=Act(a,"Start backup",()=>{if(Problem(plan,dest)!="")throw new Exception(Problem(plan,dest));d.DialogResult=true;},true);
 Action refresh=()=>{
 string problem=Problem(plan,dest);go.IsEnabled=problem=="";
 long available=Free(dest);meter.Visibility=available>0?Visibility.Visible:Visibility.Collapsed;
 meter.Value=Math.Min(100,100.0*plan.Total/Math.Max(1,available));
 meter.ToolTip="Share of available space needed for the files";
 target.Text=dest==null?"No destination selected":dest+"\n"+Space(dest);
 warning.Text=problem!=""?problem:plan.Roots.Any(p=>Under(dest,Path.GetPathRoot(p)))?"Same drive as source. Use a separate disk before reinstalling Windows.":"";
 };
 choose.Click+=(s,e)=>{var p=Pick();if(p!=null){dest=p;ShowTarget();refresh();}};refresh();
 if(testing){d.Measure(new Size(720,705));d.Arrange(new Rect(0,0,720,705));if(!go.IsEnabled)throw new Exception("preview blocked");return false;}
 return d.ShowDialog()==true;
}
class Job{
 public System.Threading.ManualResetEventSlim Gate=new System.Threading.ManualResetEventSlim(true);
 public volatile bool Cancel;
 public long Done,VerifiedBytes;
 public int Index;
 public volatile string Current="Preparing…";
 public string Root;
 public void Check(){Gate.Wait();if(Cancel)throw new OperationCanceledException();}
 public void Stop(){Cancel=true;Gate.Set();}
 public string Digest(Stream stream,bool count){
 var buffer=new byte[262144];
 using(var sha=SHA256.Create()){
 int n;while((n=stream.Read(buffer,0,buffer.Length))>0){Check();sha.TransformBlock(buffer,0,n,buffer,0);if(count)System.Threading.Interlocked.Add(ref Done,n);}
 sha.TransformFinalBlock(buffer,0,0);return Convert.ToBase64String(sha.Hash);
 }}
 public void Transfer(Stream input,Stream output){
 var buffer=new byte[262144];int n;
 while((n=input.Read(buffer,0,buffer.Length))>0){Check();output.Write(buffer,0,n);System.Threading.Interlocked.Add(ref Done,n);}
 Check();
 }
}
static void BeginJob(Plan plan){
 StackPanel b,a;var d=Sheet("Backup progress",out b,out a);d.Height=430;
 var job=new Job();var sw=System.Diagnostics.Stopwatch.StartNew();
 var title=Note(b,"Preparing…",true);
 var progress=new ProgressBar{Maximum=100,Height=12,Margin=new Thickness(2,14,2,12),Foreground=Paint("5843C5")};b.Children.Add(progress);
 var stats=Note(b,"");var file=Note(b,"");bool done=false;
 var tick=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(200)};
 tick.Tick+=(s,e)=>{
 double n=System.Threading.Interlocked.Read(ref job.Done)/3.0;
 progress.Value=Math.Min(99.9,100*n/Math.Max(1,plan.Total));
 title.Text=(job.Cancel?"Canceling":!job.Gate.IsSet?"Paused":"Copying and verifying")+"   ·   "+job.Index+" of "+plan.Files.Length;
 stats.Text=progress.Value.ToString("0.0")+" %   ·   "+SizeText((long)n)+" of "+SizeText(plan.Total)+"   ·   "+SizeText((long)(n/Math.Max(.1,sw.Elapsed.TotalSeconds)))+"/s";
 file.Text=job.Current;
 };
 Button pause=null;pause=Act(a,"Pause",()=>{if(job.Gate.IsSet){job.Gate.Reset();sw.Stop();pause.Content="Resume";}else{sw.Start();job.Gate.Set();pause.Content="Pause";}});
 var cancel=Act(a,"Cancel",()=>{job.Stop();pause.IsEnabled=false;});
 var close=Act(a,"Close",d.Close,true);close.Visibility=Visibility.Collapsed;
 d.Closing+=(s,e)=>{if(!done){e.Cancel=true;job.Stop();pause.IsEnabled=false;}};
 string target=dest;
 d.Loaded+=async(s,e)=>{
 tick.Start();string summary="";string report="";
 try{
 var result=await Task.Run(()=>Copy(target,plan.Roots,t=>{},true,plan,job));
 summary=result.Split('\n')[0];report=job.Root;
 if(!job.Cancel&&summary.Contains("skipped items: 0")){progress.Value=100;foreach(var c in Items().Where(Active))Stamp(c,"✓ Copied "+DateTime.Now.ToString("HH:mm"));}
 }catch(Exception ex){summary="Error · "+ex.Message;report=job.Root??target;}
 finally{
 tick.Stop();done=true;title.Text=summary;stats.Text=SizeText(job.VerifiedBytes)+" verified";file.Text=report;
 try{Record(report,summary,job.VerifiedBytes);}catch{file.Text+="\nCould not save history.";}
 Say(summary);pause.Visibility=cancel.Visibility=Visibility.Collapsed;close.Visibility=Visibility.Visible;
 }
 };
 d.ShowDialog();
}
static async void Preview(){
 
 var src=Selected();
 if(src.Length==0){Say("Select at least one folder or file to preview.");return;}
 var panel=Get<Grid>("Main");panel.IsEnabled=false;Get<ProgressBar>("Busy").IsIndeterminate=true;
 Plan plan=null;
 try{
 Say("Calculating selection and size…");
 plan=await Task.Run(()=>Prepare(src));
 foreach(var c in Items().Where(Active)){
 if(specialRoots.Contains((string)c.Tag)&&openTrees.ContainsKey(c))Details(c);if(projectRoots.Contains((string)c.Tag)){
 if(openTrees.ContainsKey(c))Details(c);
 c.Content="CAD and 3D   ·   "+filters[(string)c.Tag].Length+" files";
 }
 long size;if(c.IsChecked==true&&plan.Sizes.TryGetValue((string)c.Tag,out size)&&plan.Errors.Count==0)c.Uid=SizeText(size);else QueueSize(c);Stamp(c,"");}
 Say(plan.Files.Length+" unique files   ·   "+SizeText(plan.Total)+"   ·   "+plan.Errors.Count+" skipped");
 }catch(Exception e){Say(e.Message);}finally{panel.IsEnabled=true;Get<ProgressBar>("Busy").IsIndeterminate=false;}
 try{if(!testing&&plan!=null&&PreviewDialog(plan)){Remember();BeginJob(plan);}}catch(Exception ex){Say(ex.Message);}
}
static bool SaveLocation(string path){
 return known.ContainsKey(path)&&known[path]!="Steam";
}
static string[] AlternativeFiles(string dir,List<string> log){
 return Walk(dir,log,false).Where(f=>Eligible(f)&&!System.Text.RegularExpressions.Regex.IsMatch(f,@"(?i)\.(com|scr|iso|msi|zip|rar|7z|binpatch|asi|jar|vbs|js|sys|drv|patch)$")).ToArray();
}
static void SpecialSaves(){
 var errors=new List<string>();
 StackPanel body,footer;var d=Sheet("Cracked Games",out body,out footer);
 Note(body,"Possible save locations",true);
 Note(body,"Folder names are only clues. This list cannot determine how a game was installed. Review the files before backing up. Standard Steam folders are listed separately in Quick scan.");
 var choices=new List<CheckBox>();
 foreach(var root in known.Keys.Where(SaveLocation).OrderBy(x=>known[x])){
 try{
 if(!Directory.Exists(root)||LinkedParent(root))continue;
 var folders=Directory.GetDirectories(root).Where(x=>!Link(x)&&!new[]{"settings","cache","logs","steam_settings"}.Contains(Path.GetFileName(x).ToLowerInvariant())).OrderBy(Label).ToArray();
 Note(body,known[root],true);
 if(folders.Length==0)folders=new[]{root};
 foreach(var folder in folders){
 var item=new CheckBox{Tag=folder,Content=new TextBlock{Text=Label(folder)+"\n"+folder,TextWrapping=TextWrapping.Wrap},Margin=new Thickness(6,7,0,7)};
 choices.Add(item);body.Children.Add(item);
 }
 }catch(Exception ex){errors.Add(ex.Message);}
 }
 if(choices.Count==0)Note(body,"No matching folders were found.");
 var info=Note(body,errors.Count+" locations skipped. Use Show in the main list to inspect files.");
 var add=new Button{Content="Add selected",Padding=new Thickness(16,9,16,9),Background=Paint("5F50D4"),Foreground=System.Windows.Media.Brushes.White};
 Act(footer,"Cancel",d.Close);footer.Children.Add(add);
 bool busy=false;d.Closing+=(s,e)=>e.Cancel=busy;
 add.Click+=async(s,e)=>{
 var selected=choices.Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToArray();
 if(selected.Length==0){info.Text="Select at least one folder.";return;}
 if(selected.Any(path=>Selected().Any(parent=>Under(path,parent)&&!path.Equals(parent,StringComparison.OrdinalIgnoreCase)))){
 info.Text="Deselect the parent folder in the main list before adding a filtered game.";return;}
 busy=true;d.IsEnabled=false;
 try{
 var found=await Task.Run(()=>selected.ToDictionary(path=>path,path=>AlternativeFiles(path,errors)));
 int count=0;
 foreach(var pair in found){
 if(pair.Value.Length==0)continue;
 string path=pair.Key;
 Add(path,false);
 var row=Items().FirstOrDefault(x=>path.Equals((string)x.Tag,StringComparison.OrdinalIgnoreCase));if(row==null)continue;
 filters[path]=pair.Value;specialRoots.Add(path);projectRoots.Remove(path);picks.Set(path,true);
 QueueSize(row);row.Content="Cracked Games · "+Label(path);if(openTrees.ContainsKey(row))Details(row);count++;
 }
 Get<TextBox>("Filter").Clear();SyncRows();busy=false;
 if(count==0){info.Text="No eligible files found.";return;}
 Say(count+" save folders added · "+(selected.Length-count)+" empty or unavailable · "+errors.Count+" skipped paths. Use Show to review files.");d.Close();
 }catch(Exception ex){info.Text=ex.Message;}finally{busy=false;d.IsEnabled=true;}
 };
 d.ShowDialog();
}

static void Setup(){
 Get<Button>("RefreshSizes").Click+=(s,e)=>{foreach(var c in Items())QueueSize(c);};
 Get<Button>("Special").Click+=(s,e)=>SpecialSaves();
 Get<Button>("Profiles").Click+=(s,e)=>Profiles();
 Get<Button>("Personal").Click+=(s,e)=>Personal();
 Get<Button>("Overview").Click+=(s,e)=>Dashboard();
 Get<Button>("History").Click+=(s,e)=>Overview(true);
 Get<TextBox>("Filter").TextChanged+=(s,e)=>Count();
 Get<Button>("Preview").Click+=(s,e)=>Preview();
 Get<Button>("All").Click+=(s,e)=>{foreach(var c in Items().Where(x=>x.Visibility==Visibility.Visible))picks.Set((string)c.Tag,true);SyncRows();};
 Get<Button>("None").Click+=(s,e)=>{picks.rules.Clear();SyncRows();};
 bool ascending=true;
 Get<Button>("Sort").Click+=(s,e)=>{
 var list=Items().OrderBy(x=>x.Content.ToString()).ToArray();if(!ascending)Array.Reverse(list);
 var rows=Get<StackPanel>("Rows").Children;rows.Clear();foreach(var item in list)rows.Add(item);
 ascending=!ascending;Get<Button>("Sort").Content=ascending?"Sort A–Z":"Sort Z–A";
 };
 Count();
}
#if DEMO
static void Demo(){
 var rows=Get<StackPanel>("Rows");rows.Children.Clear();dirs.Clear();
 string root=@"C:\Users\Demo\Saved Games";
 Add(root,false);Add(@"C:\Users\Demo\Documents\My Games",false);Add(@"C:\Users\Demo\AppData\Roaming\BambuStudio\user",false);
 var first=Items().First();Items().Last().Content="Bambu Studio   ·   app profile";
 picks.Set(root+@"\id Software\DOOM",true);SyncRows();
 Get<TextBlock>("PathLabel").Text=@"E:\Game Backups";
 first.Uid="31 MB";Items().ElementAt(1).Uid="105 MB";Items().Last().Uid="4.8 MB";Say("Sample data   ·   Only DOOM is selected.");
 var g=Get<Grid>("Main");g.Width=1160;g.Height=800;
 g.Measure(new Size(1160,800));g.Arrange(new Rect(0,0,1160,800));g.UpdateLayout();
 var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(1160,800,96,96,System.Windows.Media.PixelFormats.Pbgra32);
 var body=(StackPanel)first.Template.FindName("Files",first);body.Visibility=Visibility.Visible;
 ((Button)first.Template.FindName("Expand",first)).Content="Hide  ⌃";
 body.Children.Add(new TextBlock{Text="2 subfolders   ·   130 files   ·   31 MB",Foreground=Paint("516080")});
 var branch=new Branch{PathName=root};
 branch.Kids["id Software"]=new Branch{PathName=root+@"\id Software",N=120,Bytes=23068672};
 branch.Kids["id Software"].Kids["DOOM"]=new Branch{PathName=root+@"\id Software\DOOM",N=106,Bytes=20971520};
 branch.Kids["id Software"].Kids["Other"]=new Branch{PathName=root+@"\id Software\Quake",N=14,Bytes=2097152};
 branch.Kids["MachineGames"]=new Branch{PathName=root+@"\MachineGames",N=9,Bytes=9437184};
 branch.Kids["MachineGames"].Kids["TheGreatCircle"]=new Branch{PathName=root+@"\MachineGames\TheGreatCircle",N=9,Bytes=9437184};
 branch.Kids["desktop.ini"]=new Branch{PathName=root+@"\desktop.ini",File=true,N=1,Bytes=282,Date=new DateTime(2026,11,6,15,29,0)};
 var tree=new BrowserTree(branch,picks,SyncRows);body.Children.Add(tree.Panel);
 foreach(var row in tree.Panel.Children.OfType<DockPanel>())foreach(var button in row.Children.OfType<Button>())button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,button));
 g.UpdateLayout();bmp.Render(g);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));using(var f=File.Create(night?"outputs/Savepunkt-1.0-dark.png":"outputs/Savepunkt-1.0-light.png"))png.Save(f);
}
#endif
static string Pick(){using(var d=new F.FolderBrowserDialog()){return d.ShowDialog()==F.DialogResult.OK?d.SelectedPath:null;}}
static void Say(string t){Get<TextBlock>("Status").Text=t;}
static async void Run(string[] src){
  var panel=Get<Grid>("Main");panel.IsEnabled=false;
 Get<ProgressBar>("Busy").IsIndeterminate=true;
 try{
 {
 Say("Looking for game saves…");
 var errors=new List<string>();
 var results=await Task.Run(()=>Find(src,errors));
 foreach(var p in results)Add(p,false);
 Say(results.Length+" matches in the last scan. "+errors.Count+" links or inaccessible paths skipped.");
 }
 }catch(Exception e){Say("Stopped. "+e.Message);}
 finally{panel.IsEnabled=true;Get<ProgressBar>("Busy").IsIndeterminate=false;}
}
[STAThread]static void Main(string[] args){
 var english=System.Globalization.CultureInfo.GetCultureInfo("en-US");
 System.Globalization.CultureInfo.DefaultThreadCurrentCulture=english;
 System.Globalization.CultureInfo.DefaultThreadCurrentUICulture=english;
 try{StartStorage();}catch(Exception ex){MessageBox.Show(ex.Message,"Savepunkt");return;}
 night=args.Length==0||args[0]=="--scheduled"?ReadTheme():args[0]=="dark";w=(Window)XamlReader.Parse(FileText);if(portable)w.Title+="  ·  Portable";Theme(w);InitTheme();Setup();
#if DEMO
 Demo();new Detector().DemoView();return;
#endif
#if CHECK
 if(args.Length==1&&args[0]=="scan"){var warnings=new List<string>();var configs=Discover(Folders(),warnings,true);Console.WriteLine("Profiles "+configs.Count+" errors "+warnings.Count+" inventory "+(Inventory().Length-4));foreach(var cfg in configs.Where(x=>!x.Category.StartsWith("Unknown")))Console.WriteLine(cfg.Title+" "+cfg.Files.Length);return;}
#endif
if(args.Length==1&&args[0]=="test"){
 testing=true;var p=Path.GetFullPath("work\\test"+Guid.NewGuid().ToString("N").Substring(0,5));
 var d=Directory.CreateDirectory(p+"\\Game\\Saved\\SaveGames").FullName;
 File.WriteAllText(d+"\\slot.sav","test");
 var hits=Find(new[]{p},new List<string>());
 if(hits.Single()!=d||!Copy(p+"\\out",hits,t=>{}).StartsWith("1 of 1"))throw new Exception();
 if(File.ReadAllText(Directory.GetFiles(p+"\\out","*.sav",SearchOption.AllDirectories).Single())!="test")throw new Exception();
 var loc=Locations(p+@"\a",p+@"\b",p+@"\c",p+@"\steam");
 foreach(var l in loc)File.WriteAllText(Directory.CreateDirectory(l+@"\123\456\remote").FullName+@"\slot","data");
 var extra=Directory.CreateDirectory(p+@"\other\3DMGAME").FullName;
 File.WriteAllText(extra+@"\slot","3dm");
 if(known.Keys.Count(SaveLocation)!=10||SaveLocation(loc.Last()))throw new Exception("Special category");
 var fixture=Directory.CreateDirectory(p+@"\fixture").FullName;
 File.WriteAllText(fixture+@"\slot.sav","example");File.WriteAllText(fixture+@"\example.dll","example");
 if(AlternativeFiles(fixture,new List<string>()).Single()!=fixture+@"\slot.sav")throw new Exception("Category filter");
 specialRoots.Add(fixture);picks.Set(fixture,true);File.WriteAllText(fixture+@"\new.sav","new");if(Prepare(new[]{fixture}).Files.Length!=2)throw new Exception("rescan");specialRoots.Clear();filters.Remove(fixture);picks.Set(fixture,false);var matches=Find(loc,new List<string>());
 foreach(var m in matches)Add(m,true);
 if(Selected().Length!=21||!Get<StackPanel>("Rows").Children.Cast<CheckBox>().Any(c=>c.Content.ToString().StartsWith("Goldberg")))throw new Exception("Rows");
 bool blocked=false;
 try{Copy(d+@"\inside",new[]{d},t=>{});}catch(Exception e){blocked=e.Message.StartsWith("Choose a destination");}
 if(!blocked)throw new Exception("Target");
 if(matches.Length!=21||!matches.Contains(loc.Last()+@"\123\456\remote")||Find(new[]{p+@"\other"},new List<string>()).Single()!=extra)throw new Exception("scan");
 if(!Copy(p+@"\copies",matches.Concat(new[]{loc[0]+@"\123",extra}).ToArray(),t=>{}).StartsWith("12 of 12"))throw new Exception("copy");
 if(Directory.GetFiles(p+@"\copies","slot",SearchOption.AllDirectories).Length!=12)throw new Exception("count");
 
 LoadDb(p,p,p,p);
 if(Label(p+@"\1245620\remote")!="Elden Ring · 1245620"||Label(p+@"\EldenRing")!="Elden Ring")throw new Exception("db");
 var backup=Directory.GetDirectories(p+@"\out").Single();
 var map=Index(backup);var key=map.Keys.Single();
 var target=p+@"\restored";
 if(!Restore(backup,target,map,"").StartsWith("1 restored"))throw new Exception("restore");
 File.WriteAllText(Path.Combine(target,key),"new");
 if(!Restore(backup,target,map,"").Contains("1 existing")||File.ReadAllText(Path.Combine(target,key))!="new")throw new Exception("collision");
 File.WriteAllText(Path.Combine(backup,key),"bad");
 if(!Restore(backup,target+"2",map,Path.GetDirectoryName(key)+"\\").Contains("1 errors")||File.Exists(target+@"2\slot.sav"))throw new Exception("hash");
 FeatureTests(p);TestReinstall(p);TestPrograms(p);TreeTest(p);
 var signal=new System.Threading.ManualResetEvent(false);
 using(var fs=Observe(d,f=>signal.Set())){
 File.WriteAllText(d+@"\new.sav","new");if(!signal.WaitOne(4000))throw new Exception("monitor");
 }
 System.Threading.SynchronizationContext.SetSynchronizationContext(new System.Windows.Threading.DispatcherSynchronizationContext());Preview(); var frame=new System.Windows.Threading.DispatcherFrame();
 var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(20)};
 timer.Tick+=(a,b)=>{if(Get<Grid>("Main").IsEnabled)frame.Continue=false;};timer.Start();
 System.Windows.Threading.Dispatcher.PushFrame(frame);timer.Stop();
 if(!Get<TextBlock>("Status").Text.Contains("11 unique files"))throw new Exception(Get<TextBlock>("Status").Text);
 titles.Clear(); } string home=Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),docs=Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
 string[] roots={home+"\\AppData\\Local",home+"\\AppData\\LocalLow",home+"\\AppData\\Roaming",docs+"\\My Games",home+"\\Saved Games",Environment.GetEnvironmentVariable("PUBLIC")+"\\Documents"};
 LoadDb(home,docs,Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),roots[0]);
 Get<Button>("Apps").Click+=(s,e)=>ShowApps();
 Get<Button>("Db").Click+=(s,e)=>Database();
 Get<Button>("Watch").Click+=(s,e)=>Monitor();
 Get<Button>("Reinstall").Click+=(s,e)=>Reinstall();
 Get<Button>("Recover").Click+=(s,e)=>Recover();
 Get<Button>("Settings").Click+=(s,e)=>{var d=SettingsWindow();d.Owner=w;d.ShowDialog();if(changingStore)w.Close();};
 var fast=Locations(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),roots[5],Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86)+@"\Steam\userdata");
 roots[2]=Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
 roots=fast.Concat(roots).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
 Get<Button>("Fast").Click+=(s,e)=>Run(fast);
 Get<Button>("Custom").Click+=(s,e)=>{var path=Pick();if(path!=null&&path.Length>3)Run(new[]{path});};
 Add(home+@"\Saved Games",false);Add(docs+@"\My Games",false);
 Get<Button>("Scan").Click+=(s,e)=>Run(roots);
 SetupSources();
 Get<Button>("Target").Click+=(s,e)=>{var p=Pick();if(p!=null){dest=p;Get<TextBlock>("PathLabel").Text=p;}};
 Get<Button>("Start").Click+=(s,e)=>Preview();
 if(!testing&&File.Exists(Path.Combine(store,"session.json")))try{ApplyProfile(Path.Combine(store,"session.json"));}catch(Exception ex){Say("Could not load your last selection. "+ex.Message);}
 w.Closing+=(s,e)=>{e.Cancel=!Get<Grid>("Main").IsEnabled;if(!e.Cancel&&!testing&&!changingStore)Remember();};
 if(args.Length==1&&args[0]=="test"){w.Measure(new Size(960,760));w.Arrange(new Rect(0,0,960,760));var first=Items().First();first.ApplyTemplate();var exp=(Button)first.Template.FindName("Expand",first);exp.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,exp));if(((StackPanel)first.Template.FindName("Files",first)).Visibility!=Visibility.Visible)throw new Exception("Details");TestFrame();TestNew();ThemeTest();TestSizes();DetectorTest();StorageTest();ScheduleTest();SourceTests();Console.WriteLine("Tests OK");return;} Desktop(args);w.Closed+=(s,e)=>w.Dispatcher.BeginInvokeShutdown(System.Windows.Threading.DispatcherPriority.Background);w.Show();System.Windows.Threading.Dispatcher.Run();
}
const string FileText=@"
<Window xmlns:x='http://schemas.microsoft.com/winfx/2006/xaml' xmlns='http://schemas.microsoft.com/winfx/2006/xaml/presentation' Title='Savepunkt 1.2.0' Width='1160' Height='805' MinWidth='955' MinHeight='600' WindowStartupLocation='CenterScreen' Background='{DynamicResource toneDCE7FC}' Foreground='{DynamicResource tone19243F}' FontFamily='Segoe UI' FontSize='14' TextOptions.TextFormattingMode='Display'>
<Window.Resources><Style x:Key='SmallCheck' TargetType='CheckBox'>
<Setter Property='Cursor' Value='Hand'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
<DockPanel Background='Transparent'><Border Name='Sq' Height='16' Width='16' CornerRadius='4' BorderBrush='{DynamicResource tone76819D}' BorderThickness='1' Margin='0,0,9,0' VerticalAlignment='Center'><Path Name='Ok' Data='M2,7 L6,11 L12,3' Stroke='#FFFFFF' StrokeThickness='2' Visibility='Hidden'/></Border><ContentPresenter VerticalAlignment='Center'/></DockPanel>
<ControlTemplate.Triggers>
<Trigger Property='IsChecked' Value='True'><Setter TargetName='Sq' Property='Background' Value='{DynamicResource tone5F50D4}'/><Setter TargetName='Ok' Property='Visibility' Value='Visible'/></Trigger>
<Trigger Property='IsChecked' Value='{x:Null}'><Setter TargetName='Sq' Property='Background' Value='{DynamicResource tone5F50D4}'/><Setter TargetName='Ok' Property='Data' Value='M2,7 L12,7'/><Setter TargetName='Ok' Property='Visibility' Value='Visible'/></Trigger>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Sq' Property='BorderBrush' Value='{DynamicResource tone5943BA}'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='ScrollBar'><Style.Triggers><Trigger Property='Orientation' Value='Vertical'>
<Setter Property='Width' Value='12'/><Setter Property='Background' Value='Transparent'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='ScrollBar'>
<Track Name='PART_Track' IsDirectionReversed='True' Orientation='Vertical' Margin='0,4'>
<Track.DecreaseRepeatButton><RepeatButton Command='ScrollBar.PageUpCommand' Opacity='0'/></Track.DecreaseRepeatButton>
<Track.Thumb><Thumb><Thumb.Template><ControlTemplate TargetType='Thumb'><Border Name='ThumbFill' Background='{DynamicResource tone8091BA}' CornerRadius='4' Margin='3,0'/><ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='ThumbFill' Property='Background' Value='{DynamicResource tone574BA5}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Thumb.Template></Thumb></Track.Thumb>
<Track.IncreaseRepeatButton><RepeatButton Command='ScrollBar.PageDownCommand' Opacity='0'/></Track.IncreaseRepeatButton>
</Track></ControlTemplate></Setter.Value></Setter></Trigger></Style.Triggers></Style>

<Style TargetType='Button'>
<Setter Property='Background' Value='{DynamicResource toneA8FFFFFF}'/><Setter Property='Foreground' Value='{DynamicResource tone243253}'/><Setter Property='Cursor' Value='Hand'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='Padding' Value='14,10'/><Setter Property='Margin' Value='0,0,8,0'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
<Border Name='B' BorderBrush='{DynamicResource toneB5FFFFFF}' BorderThickness='1' CornerRadius='17' Padding='{TemplateBinding Padding}' Background='{TemplateBinding Background}'><ContentPresenter HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
<ControlTemplate.Triggers><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='B' Property='Opacity' Value='0.84'/></Trigger><Trigger Property='IsPressed' Value='True'><Setter TargetName='B' Property='Opacity' Value='0.55'/></Trigger><Trigger Property='IsEnabled' Value='False'><Setter TargetName='B' Property='Opacity' Value='0.53'/></Trigger></ControlTemplate.Triggers>
</ControlTemplate></Setter.Value></Setter></Style>
<Style TargetType='CheckBox'>
<Setter Property='Cursor' Value='Hand'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='CheckBox'>
<Border Name='Row' Background='Transparent' BorderBrush='{DynamicResource tone235D688D}' BorderThickness='0,0,0,1' Padding='18,11'>
<StackPanel><Grid><Grid.ColumnDefinitions><ColumnDefinition Width='35'/><ColumnDefinition Width='48'/><ColumnDefinition/><ColumnDefinition Width='Auto'/><ColumnDefinition Width='78'/><ColumnDefinition Width='85'/></Grid.ColumnDefinitions>
<Border Name='Mark' Width='18' Height='18' CornerRadius='5' BorderBrush='{DynamicResource tone7886A3}' BorderThickness='1' HorizontalAlignment='Left'><Path Name='Tick' Data='M3,8 L7,12 L14,4' Stroke='#FFFFFF' StrokeThickness='2' Visibility='Hidden'/></Border>
<Border Grid.Column='1' Width='35' Height='35' CornerRadius='9' Background='{TemplateBinding Background}' HorizontalAlignment='Left'><Path Name='SourceGlyph' Data='M1,4 H8 L11,7 H21 V20 H1 Z M1,10 H21' Stroke='{TemplateBinding Foreground}' StrokeThickness='1.5' StrokeLineJoin='Round' HorizontalAlignment='Center' VerticalAlignment='Center'/></Border>
<Image Name='Cover' Grid.Column='1' Width='35' Height='39' HorizontalAlignment='Left' Stretch='UniformToFill'/><StackPanel Grid.Column='2' Margin='0,0,15,0'><TextBlock Text='{TemplateBinding Content}' Foreground='{DynamicResource tone162545}' FontSize='15' FontWeight='SemiBold' TextTrimming='CharacterEllipsis'/><TextBlock Text='{TemplateBinding Tag}' Foreground='{DynamicResource tone516080}' FontSize='12' Margin='0,3,0,0' TextTrimming='CharacterEllipsis'/></StackPanel>
<TextBlock Grid.Column='3' Name='Badge' Foreground='{DynamicResource tone00695F}' FontSize='12' VerticalAlignment='Center'/><TextBlock Grid.Column='4' Name='SizeValue' ToolTip='Source size after profile filters. * = partial. N/A = unavailable. Preview shows selected files only.' Text='{TemplateBinding Uid}' Foreground='{DynamicResource tone394766}' HorizontalAlignment='Right' VerticalAlignment='Center'/>
<Button Grid.Column='5' Name='Expand' HorizontalAlignment='Right' Margin='0' Padding='10,6' FontSize='12'>Show  ⌄</Button></Grid><StackPanel Name='Files' Visibility='Collapsed' Margin='43,6,0,0' Cursor='Arrow'/></StackPanel></Border>
<ControlTemplate.Triggers><Trigger Property='IsChecked' Value='{x:Null}'><Setter TargetName='Mark' Property='Background' Value='{DynamicResource tone5F50D4}'/><Setter TargetName='Tick' Property='Data' Value='M3,8 L13,8'/><Setter TargetName='Tick' Property='Visibility' Value='Visible'/></Trigger><Trigger Property='IsChecked' Value='True'><Setter TargetName='Mark' Property='Background' Value='{DynamicResource tone5F50D4}'/><Setter TargetName='Mark' Property='BorderBrush' Value='{DynamicResource tone5F50D4}'/><Setter TargetName='Tick' Property='Visibility' Value='Visible'/><Setter TargetName='Row' Property='Background' Value='{DynamicResource tone739F9EFF}'/></Trigger><Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Row' Property='Background' Value='{DynamicResource tone70D3DFFF}'/></Trigger></ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Nav' TargetType='Button'>
<Setter Property='Cursor' Value='Hand'/><Setter Property='Foreground' Value='{DynamicResource tone202E51}'/><Setter Property='Margin' Value='0,2'/><Setter Property='Background' Value='Transparent'/>
<Setter Property='Template'><Setter.Value><ControlTemplate TargetType='Button'>
<Border Background='{TemplateBinding Background}' Name='Plate' CornerRadius='20' Padding='14,7'>
<DockPanel><TextBlock Text='{TemplateBinding Tag}' FontFamily='Segoe MDL2 Assets' Foreground='{DynamicResource tone5141AC}' FontSize='17' Width='32' VerticalAlignment='Center'/><ContentPresenter VerticalAlignment='Center'/></DockPanel>
</Border><ControlTemplate.Triggers>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='Plate' Property='Background' Value='{DynamicResource tone87FFFFFF}'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='Plate' Property='Background' Value='{DynamicResource toneC2FFFFFF}'/></Trigger>
<Trigger Property='IsPressed' Value='True'><Setter TargetName='Plate' Property='Background' Value='{DynamicResource tone94B9CFFF}'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></Setter.Value></Setter></Style>
<Style x:Key='Section' TargetType='TextBlock'><Setter Property='Foreground' Value='{DynamicResource tone4B5678}'/><Setter Property='FontWeight' Value='SemiBold'/><Setter Property='FontSize' Value='12'/><Setter Property='Margin' Value='14,21,0,7'/></Style>
</Window.Resources>
<Grid Name='Main' ClipToBounds='True'><Grid.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0.9,1'><GradientStop Color='{DynamicResource colorDCE7FC}'/><GradientStop Color='{DynamicResource colorC9DBF2}' Offset='.33'/><GradientStop Color='{DynamicResource colorD5D9EE}' Offset='.68'/><GradientStop Color='{DynamicResource colorCADFEE}' Offset='1'/></LinearGradientBrush></Grid.Background><Grid.ColumnDefinitions><ColumnDefinition Width='225'/><ColumnDefinition/></Grid.ColumnDefinitions>
<Rectangle Grid.ColumnSpan='2' IsHitTestVisible='False'><Rectangle.Fill><RadialGradientBrush Center='.08,.68' GradientOrigin='.08,.68' RadiusX='.44' RadiusY='.44'><GradientStop Color='{DynamicResource color70B4DBE1}'/><GradientStop Color='{DynamicResource color00B4DBE1}' Offset='1'/></RadialGradientBrush></Rectangle.Fill></Rectangle>
<Rectangle Grid.ColumnSpan='2' IsHitTestVisible='False'><Rectangle.Fill><RadialGradientBrush Center='.15,.3' GradientOrigin='.15,.3' RadiusX='.32' RadiusY='.32'><GradientStop Color='{DynamicResource color77BFC5EC}'/><GradientStop Color='{DynamicResource color00BFC5EC}' Offset='1'/></RadialGradientBrush></Rectangle.Fill></Rectangle>
<Rectangle Grid.ColumnSpan='2' IsHitTestVisible='False'><Rectangle.Fill><RadialGradientBrush Center='.85,.28' GradientOrigin='.85,.28' RadiusX='.47' RadiusY='.47'><GradientStop Color='{DynamicResource color94B5DAF1}'/><GradientStop Color='{DynamicResource color00B5DAF1}' Offset='1'/></RadialGradientBrush></Rectangle.Fill></Rectangle>
<Rectangle Grid.ColumnSpan='2' IsHitTestVisible='False'><Rectangle.Fill><RadialGradientBrush Center='.48,.9' GradientOrigin='.48,.9' RadiusX='.48' RadiusY='.48'><GradientStop Color='{DynamicResource color64C9C7E8}'/><GradientStop Color='{DynamicResource color00C9C7E8}' Offset='1'/></RadialGradientBrush></Rectangle.Fill></Rectangle>
<Border Grid.ColumnSpan='2' IsHitTestVisible='False' VerticalAlignment='Top' Height='96'><Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='0,1'><GradientStop Color='{DynamicResource colorDCE7FC}'/><GradientStop Color='{DynamicResource color00DCE7FC}' Offset='1'/></LinearGradientBrush></Border.Background></Border>
<Border Grid.Column='1' Background='{DynamicResource tone277177B0}' CornerRadius='25' Margin='0,10,8,4' IsHitTestVisible='False'><Border.Effect><BlurEffect Radius='14'/></Border.Effect></Border>
<DockPanel Margin='13,0,13,14'>
<StackPanel DockPanel.Dock='Top' Orientation='Horizontal' Margin='12,14,0,12'>
<Path Data='M1,9 L16,1 31,9 16,17 Z M1,16 L16,24 31,16 M1,23 L16,31 31,23' Stroke='{DynamicResource tone5843C5}' StrokeThickness='2.7' StrokeLineJoin='Round' VerticalAlignment='Center'/>
<TextBlock Margin='11,0,0,0' FontSize='22' FontWeight='SemiBold' VerticalAlignment='Center'>Savepunkt</TextBlock>
</StackPanel>
<StackPanel DockPanel.Dock='Bottom'><Border Height='1' Background='{DynamicResource toneBDFFFFFF}' Margin='10,6'/><ToggleButton Name='Night' Margin='0,3' Cursor='Hand' ToolTip='Switch between light and dark mode' AutomationProperties.Name='Dark mode'>
<ToggleButton.Template><ControlTemplate TargetType='ToggleButton'>
<Border CornerRadius='16' Name='TrackPlate' Padding='14,10' Background='Transparent'>
<DockPanel><Border Name='Rail' DockPanel.Dock='Right' Width='38' Height='21' CornerRadius='11' Background='{DynamicResource tone76819D}'><Ellipse Name='ThumbDot' Margin='3' Width='15' Height='15' Fill='White' HorizontalAlignment='Left'/></Border>
<TextBlock FontFamily='Segoe MDL2 Assets' Name='Moon' Width='32' FontSize='17' Text='&#xE708;' Foreground='{DynamicResource tone5141AC}' VerticalAlignment='Center'/>
<TextBlock Foreground='{DynamicResource tone202E51}' VerticalAlignment='Center'>Dark mode</TextBlock></DockPanel></Border>
<ControlTemplate.Triggers>
<Trigger Property='IsChecked' Value='True'><Setter TargetName='ThumbDot' Property='HorizontalAlignment' Value='Right'/><Setter TargetName='Rail' Property='Background' Value='{DynamicResource tone5F50D4}'/></Trigger>
<Trigger Property='IsMouseOver' Value='True'><Setter TargetName='TrackPlate' Property='Background' Value='{DynamicResource tone87FFFFFF}'/></Trigger>
<Trigger Property='IsKeyboardFocused' Value='True'><Setter TargetName='TrackPlate' Property='Background' Value='{DynamicResource toneC2FFFFFF}'/></Trigger>
</ControlTemplate.Triggers></ControlTemplate></ToggleButton.Template></ToggleButton>
<Button Style='{StaticResource Nav}' Name='Settings' Tag='&#xE713;'>Settings</Button></StackPanel>
<ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'>
<StackPanel>
<Border CornerRadius='20' BorderThickness='1' BorderBrush='{DynamicResource toneEFFFFFFF}' Background='{DynamicResource tone9EFFFFFF}' Padding='14,13'><DockPanel><TextBlock Width='32' Foreground='{DynamicResource tone503BC3}' FontFamily='Segoe MDL2 Assets' FontSize='17' VerticalAlignment='Center' Text='&#xE74E;'/><TextBlock Foreground='{DynamicResource tone372986}' FontWeight='SemiBold'>Backup</TextBlock></DockPanel></Border>
<Button Style='{StaticResource Nav}' Name='Overview' Tag='&#xE80F;'>Dashboard</Button>
<Button Style='{StaticResource Nav}' Name='Profiles' Tag='&#xE734;'>My profiles</Button>
<Button Style='{StaticResource Nav}' Name='History' Tag='&#xE81C;'>History</Button>
<TextBlock Style='{StaticResource Section}'>FIND AND ADD</TextBlock>
<Button Style='{StaticResource Nav}' Name='Personal' Tag='&#xE8B7;'>Personal folders</Button>
<Button Style='{StaticResource Nav}' Name='Apps' Tag='&#xECAA;'>Applications</Button>
<Button Style='{StaticResource Nav}' Name='Db' Tag='&#xE7FC;'>Game database</Button>
<Button Style='{StaticResource Nav}' Name='Special' Tag='&#xE8B7;'>Cracked Games</Button>
<Button Style='{StaticResource Nav}' Name='Custom' Tag='&#xE8B7;'>Scan game folder</Button>
<Button Style='{StaticResource Nav}' Name='Watch' Tag='&#xE9D9;'>Save Detector</Button>
<TextBlock Style='{StaticResource Section}'>RESTORE</TextBlock>
<Button Style='{StaticResource Nav}' Name='Recover' Tag='&#xE777;'>Restore files</Button>
<Button Style='{StaticResource Nav}' Name='Reinstall' Tag='&#xE770;' FontSize='14' ToolTip='Restore the folder structure after reinstalling Windows'>Windows migration</Button>
</StackPanel></ScrollViewer></DockPanel>
<Border Grid.Column='1' Margin='0,6,8,8' CornerRadius='24' Background='{DynamicResource tone65FFFFFF}' BorderBrush='{DynamicResource toneCDFFFFFF}' BorderThickness='1'>
<Grid Margin='26,22,26,16'><Grid.RowDefinitions><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition Height='Auto'/><RowDefinition/><RowDefinition Height='Auto'/></Grid.RowDefinitions>
<DockPanel><Button Name='Start' DockPanel.Dock='Right' Foreground='#FFFFFF' Padding='20,13' Margin='0' VerticalAlignment='Center' ><Button.Background><LinearGradientBrush StartPoint='.2,0' EndPoint='.8,1'><GradientStop Color='{DynamicResource color387DC3}'/><GradientStop Color='{DynamicResource color2063AD}' Offset='.44'/><GradientStop Color='{DynamicResource color174B8D}' Offset='1'/></LinearGradientBrush></Button.Background>Back up</Button>
<Button Name='Preview' DockPanel.Dock='Right' Padding='17,13' Margin='0,0,10,0' VerticalAlignment='Center'>Preview</Button>
<TextBlock FontSize='27' FontWeight='SemiBold' VerticalAlignment='Center'>Backup</TextBlock></DockPanel>
<Border Grid.Row='1' CornerRadius='16' Margin='0,20,0,22' Padding='17,15' BorderThickness='1' BorderBrush='{DynamicResource toneF0FFFFFF}'>
<Border.Background><LinearGradientBrush StartPoint='0,0' EndPoint='1,0.2'><GradientStop Color='{DynamicResource colorDDFFFFFF}'/><GradientStop Color='{DynamicResource color68FFFFFF}' Offset='0.52'/><GradientStop Color='{DynamicResource color94EAF2FC}' Offset='1'/></LinearGradientBrush></Border.Background>
<DockPanel><Button Name='Target' DockPanel.Dock='Right' Margin='12,0,0,0' Padding='16,9' VerticalAlignment='Center' Foreground='{DynamicResource tone423793}' Background='{DynamicResource toneBEFFFFFF}'>Choose destination</Button>
<Border Width='42' Height='42' CornerRadius='12' Background='{DynamicResource toneC9C6B8FF}' Margin='0,0,14,0'><TextBlock Foreground='{DynamicResource tone4536A1}' FontFamily='Segoe MDL2 Assets' FontSize='20' HorizontalAlignment='Center' VerticalAlignment='Center' Text='&#xEDA2;'/></Border>
<StackPanel VerticalAlignment='Center'><TextBlock Foreground='{DynamicResource tone414C70}' FontSize='12'>Backup destination</TextBlock><TextBlock Name='PathLabel' TextTrimming='CharacterEllipsis' FontWeight='SemiBold' Margin='0,3,0,0' FontSize='15'>No destination selected</TextBlock></StackPanel></DockPanel></Border>
<DockPanel Grid.Row='2' Margin='0,0,0,14'><Button DockPanel.Dock='Right' Name='AddFiles' Margin='7,0,0,0' Padding='12,9' Foreground='{DynamicResource tone403798}' Background='{DynamicResource toneB5E0E4FF}' ToolTip='Select one or more files with Ctrl or Shift'>＋ Add files</Button><Button DockPanel.Dock='Right' Padding='12,9' Name='Extra' Margin='0' Foreground='{DynamicResource tone403798}' Background='{DynamicResource toneB5E0E4FF}'>＋ Add folder</Button><Button DockPanel.Dock='Right' Name='Scan' ToolTip='Scan AppData and document folders'>Deep scan</Button><Button DockPanel.Dock='Right' Name='Fast' ToolTip='Scan known save locations'>Quick scan</Button><TextBlock VerticalAlignment='Center' FontWeight='SemiBold' FontSize='19'>Backup sources</TextBlock></DockPanel>
<Border Grid.Row='3' CornerRadius='19' Background='{DynamicResource toneA6FFFFFF}' BorderBrush='{DynamicResource toneBDFFFFFF}' BorderThickness='1'>
<DockPanel><DockPanel DockPanel.Dock='Top' Margin='14,13'><Button DockPanel.Dock='Right' Name='None' Margin='0' Padding='11,8' Foreground='{DynamicResource tone514296}' Background='{DynamicResource tone70FFFFFF}'>Clear selection</Button><Button DockPanel.Dock='Right' Name='All' Padding='11,8'>Select all visible</Button><Button DockPanel.Dock='Right' Name='Sort' Padding='11,8'>Sort A–Z</Button>
<Border CornerRadius='18' Background='{DynamicResource toneB3FFFFFF}' BorderBrush='{DynamicResource tone457583AE}' BorderThickness='1' Padding='12,7' Margin='0,0,16,0'><DockPanel><TextBlock Foreground='{DynamicResource tone536587}' FontFamily='Segoe MDL2 Assets' VerticalAlignment='Center' Text='&#xE721;'/><Grid Margin='10,0,0,0'><TextBlock Name='Hint' Foreground='{DynamicResource tone586786}' TextTrimming='CharacterEllipsis'>Filter by name or path</TextBlock><TextBox Name='Filter' Background='Transparent' Foreground='{DynamicResource tone1B294E}' CaretBrush='{DynamicResource tone253461}' BorderThickness='0'/></Grid></DockPanel></Border></DockPanel>
<Border DockPanel.Dock='Top' Padding='18,9' Background='{DynamicResource tone60DCE3FA}'><DockPanel><Button DockPanel.Dock='Right' Name='RefreshSizes' ToolTip='Recalculate folder sizes' Background='Transparent' Margin='0,0,78,0' Padding='5,1' Foreground='{DynamicResource tone4C5979}' FontSize='12'>SIZE  ↻</Button><TextBlock Name='Count' Foreground='{DynamicResource tone3E4A69}' FontSize='12' FontWeight='SemiBold'/></DockPanel></Border>
<Grid Margin='0,0,0,6'><StackPanel Name='EmptyWrap' VerticalAlignment='Center' HorizontalAlignment='Center'><TextBlock Name='Empty' Foreground='{DynamicResource tone475674}' HorizontalAlignment='Center' TextWrapping='Wrap' Margin='12' TextAlignment='Center'>Choose Quick scan, Applications or Add folder to get started.</TextBlock></StackPanel><ScrollViewer VerticalScrollBarVisibility='Auto' HorizontalScrollBarVisibility='Disabled'><StackPanel Name='Rows'/></ScrollViewer></Grid></DockPanel></Border>
<StackPanel Grid.Row='4'><ProgressBar Name='Busy' Height='3' Margin='4,12,4,0' Foreground='{DynamicResource tone6248DA}' Background='{DynamicResource tone405D70A2}' BorderThickness='0'/><DockPanel Margin='4,10,4,0'><TextBlock DockPanel.Dock='Right' Foreground='{DynamicResource tone00645F}' Margin='16,0,0,0' FontSize='12'>SHA-256</TextBlock><TextBlock Name='Status' TextWrapping='Wrap' Foreground='{DynamicResource tone415073}' FontSize='13'>Click Show to select games and subfolders. A dash means partially selected.</TextBlock></DockPanel></StackPanel>
</Grid></Border></Grid></Window>
";
}
