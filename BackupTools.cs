using System;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using F=System.Windows.Forms;
partial class Savepunkt {
 const string ReleasePage="https://github.com/rswatne/Savepunkt/releases";
 public class Options {
  public bool Smart,Tray,Updates;
  public string Exclude="",Time="18:00",Frequency="Off",Last="",Selection="";
  public int Weekday=1,Keep=5;
 }
 static Options prefs=new Options();
 static string scheduleStatus="";
 static bool occupied;
 static readonly StringComparer CI=StringComparer.OrdinalIgnoreCase;
 static string ConfigFile {get{return Path.Combine(store,"options.json");}}
 static void SaveOptions(){WriteLocal("options.json",Json().Serialize(prefs));}
 static void ReadOptions(){
  try{if(File.Exists(ConfigFile)&&!Link(ConfigFile))prefs=Json().Deserialize<Options>(File.ReadAllText(ConfigFile))??new Options();}
  catch{Say("Could not read backup options. Scheduling is off.");prefs=new Options();}
 }
 static Regex[] Patterns(string text){
  return (text??"").Split(new[]{';','\n','\r'},StringSplitOptions.RemoveEmptyEntries).Select(x=>x.Trim().Replace('/','\\').Trim('\\')).Where(x=>x!="").Select(x=>new Regex(@"(?:^|\\)"+Regex.Escape(x).Replace(@"\*",@"[^\\]*").Replace(@"\?",@"[^\\]")+@"(?:\\|$)",RegexOptions.IgnoreCase|RegexOptions.CultureInvariant,TimeSpan.FromMilliseconds(200))).ToArray();
 }
 static string SafePayload(string folder,string key){
  var file=Path.GetFullPath(Path.Combine(folder,key));
  if(!Under(file,folder)||LinkedParent(Path.GetDirectoryName(file))||Link(file))throw new IOException("Unsafe path or link.");
  return file;
 }
 static string[] Backups(string target){
  if(string.IsNullOrEmpty(target)||!Directory.Exists(target)||LinkedParent(target))return new string[0];
  return Directory.GetDirectories(target,"Savepunkt-*").Where(x=>Regex.IsMatch(Path.GetFileName(x),@"^Savepunkt-\d{8}-\d{6}-[a-f0-9]{6}$")&&!Link(x)&&File.Exists(Path.Combine(x,"Savepunkt.tsv"))).OrderByDescending(x=>x,CI).ToArray();
 }
 [System.Runtime.InteropServices.DllImport("kernel32.dll",CharSet=System.Runtime.InteropServices.CharSet.Unicode,SetLastError=true)]
 static extern bool CreateHardLink(string path,string existing,IntPtr reserved);
 class Baseline {
  public string Root;
  public Dictionary<string,string> Map;
  public int Reused;
  public Baseline(string target){
   if(!prefs.Smart)return;
   try{
    if(new DriveInfo(Path.GetPathRoot(target)).DriveFormat!="NTFS")return;
    foreach(string dir in Backups(target)){
     try{var data=Index(dir);if(data.Count>0){Root=dir;Map=data;break;}}catch{}
    }
   }catch{}
  }
  public string Reuse(string source,string to,string key,Job job){
   string hash;
   if(Map==null||!Map.TryGetValue(key,out hash))return null;
   try{
    string old=SafePayload(Root,key);
    if(File.GetLastWriteTimeUtc(source)!=File.GetLastWriteTimeUtc(old))return null;
    using(var input=File.OpenRead(source))
    using(var prior=File.OpenRead(old)){
     if(input.Length!=prior.Length)return null;
     if((job==null?Hash(input):job.Digest(input,false))!=hash||(job==null?Hash(prior):job.Digest(prior,false))!=hash)return null;
     if(job!=null)job.Check();
     Directory.CreateDirectory(Path.GetDirectoryName(to));
     if(!CreateHardLink(to,old,IntPtr.Zero))return null;
     Reused++;
     if(job!=null)System.Threading.Interlocked.Add(ref job.Done,input.Length*3);
     return hash;
    }
   }catch(OperationCanceledException){throw;}catch(IOException){return null;}catch(UnauthorizedAccessException){return null;}
  }
 }
 static List<string> VerifyBackup(string root,Job job){
  var map=Index(root);if(map.Count==0)throw new IOException("Empty backup index.");
  var result=new List<string>();int n=0;
  foreach(var pair in map){
   job.Check();job.Current=(++n)+" / "+map.Count+"   "+pair.Key;
   try{using(var input=File.OpenRead(SafePayload(root,pair.Key)))if(job.Digest(input,false)!=pair.Value)result.Add("Changed   "+pair.Key);}
   catch(OperationCanceledException){throw;}
   catch(Exception e){result.Add("Missing or unreadable   "+pair.Key+"   "+e.Message);}
  }
  result.Insert(0,(map.Count-result.Count)+" of "+map.Count+" indexed files verified   ·   "+result.Count+" issues");
  return result;
 }
 static List<string> CompareBackups(string first,string second){
  var before=Index(first);var after=Index(second);
  var result=new List<string>();int added=0,removed=0,changed=0;
  foreach(var key in before.Keys.Union(after.Keys,CI).OrderBy(k=>k,CI)){
   if(!before.ContainsKey(key)){added++;result.Add("Added    "+key);}
   else if(!after.ContainsKey(key)){removed++;result.Add("Removed    "+key);}
   else if(before[key]!=after[key]){changed++;result.Add("Changed    "+key);}
  }
  result.Insert(0,added+" added   ·   "+changed+" changed   ·   "+removed+" removed");
  return result;
 }
 static readonly string[] Meta={"Savepunkt.tsv","Folders.tsv","Report.txt","Applications.txt","Rapport.txt"};
 static List<string> Pack(string folder,string output,Job job){
  if(Under(output,folder)||LinkedParent(Path.GetDirectoryName(output)))throw new IOException("Save the ZIP outside the backup, without links.");
  var map=Index(folder);if(map.Count==0)throw new IOException("Empty backup index.");
  string temp=output+"."+Guid.NewGuid().ToString("N").Substring(0,8)+".part";
  bool owned=false;
  try{
   using(var stream=new FileStream(temp,FileMode.CreateNew,FileAccess.ReadWrite,FileShare.None)){
    owned=true;
    using(var zip=new ZipArchive(stream,ZipArchiveMode.Create,true)){
     foreach(var key in map.Keys.Concat(Meta.Where(x=>File.Exists(Path.Combine(folder,x))))){
      job.Check();job.Current="Compressing   "+key;
      using(var source=File.OpenRead(SafePayload(folder,key)))
      using(var entry=zip.CreateEntry(key.Replace('\\','/'),CompressionLevel.Optimal).Open())job.Transfer(source,entry);
     }
    }
    stream.Position=0;
    using(var zip=new ZipArchive(stream,ZipArchiveMode.Read,true)){
     foreach(var item in map){
      job.Check();job.Current="Verifying ZIP   "+item.Key;
      using(var data=zip.GetEntry(item.Key.Replace('\\','/')).Open())if(job.Digest(data,false)!=item.Value)throw new IOException("Checksum mismatch: "+item.Key);
     }
    }
   }
   job.Check();File.Move(temp,output);owned=false;
   return new List<string>{"ZIP verified   ·   "+SizeText(new FileInfo(output).Length),output,"Extract the ZIP before restoring."};
  }finally{if(owned)File.Delete(temp);}
 }
 static void RunTool(Window owner,string name,Func<Job,List<string>> run){
  StackPanel b,a;var d=Sheet(name,out b,out a);d.Owner=owner;
  var job=new Job();var state=Note(b,"Preparing…",true);
  var bar=new ProgressBar{IsIndeterminate=true,Height=6,Foreground=Paint("503BC3")};b.Children.Add(bar);
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromMilliseconds(180)};
  timer.Tick+=(s,e)=>state.Text=job.Current;
  bool done=false;var stop=Act(a,"Cancel",()=>{if(done)d.Close();else job.Stop();});
  d.Closing+=(s,e)=>{if(!done){e.Cancel=true;job.Stop();}};
  d.Loaded+=async(s,e)=>{
   timer.Start();
   try{
    var lines=await Task.Run(()=>run(job));job.Check();state.Text=lines.First();
    if(lines.Count>1)b.Children.Add(new ListBox{ItemsSource=lines.Skip(1),Height=300,Background=Paint("F4F7FF"),Foreground=Paint("19243F")});
   }catch(OperationCanceledException){state.Text="Canceled.";}catch(Exception ex){state.Text=ex.Message;}
   finally{timer.Stop();bar.Visibility=Visibility.Collapsed;done=true;stop.Content="Close";}
  };d.ShowDialog();
 }
 static void ToolsFor(Window owner,string root){
  StackPanel b,a;var d=Sheet("Backup tools",out b,out a);d.Owner=owner;d.Height=480;
  Note(b,root,true);Note(b,"Read every indexed file and check its SHA-256 digest.");
  Act(b,"Verify backup",()=>RunTool(d,"Verification",j=>VerifyBackup(root,j)),true);
  Note(b,"Choose a second backup to see how its index differs from this one.");
  Act(b,"Compare with another backup",()=>{string other=Pick();if(other!=null)RunTool(d,"Index comparison",j=>CompareBackups(root,other));});
  Note(b,"Create a separate, unencrypted ZIP. The original stays in place.");
  Act(b,"Export verified ZIP",()=>{
   var save=new Microsoft.Win32.SaveFileDialog{Filter="ZIP archive|*.zip",FileName=Path.GetFileName(root)+".zip",OverwritePrompt=true};
   if(save.ShowDialog(d)==true){if(File.Exists(save.FileName))throw new IOException("Choose a new filename.");RunTool(d,"ZIP export",j=>Pack(root,save.FileName,j));}
  });
  Act(a,"Close",d.Close);d.ShowDialog();
 }

 static bool Managed(string path){
  if(LinkedParent(path)||!File.Exists(Path.Combine(path,"Report.txt")))return false;
  var map=Index(path);if(map.Count==0||Link(Path.Combine(path,"Report.txt")))return false;
  var allowed=new HashSet<string>(map.Keys.Concat(Meta),CI);
  var dirsAllowed=new HashSet<string>(CI);
  foreach(string file in map.Keys)for(string p=Path.GetDirectoryName(file);!string.IsNullOrEmpty(p);p=Path.GetDirectoryName(p))dirsAllowed.Add(p);
  var pending=new Stack<string>();pending.Push(path);
  while(pending.Count>0)foreach(var f in Directory.GetFileSystemEntries(pending.Pop())){
   if(Link(f))return false;
   var key=f.Substring(path.Length+1);
   if(Directory.Exists(f)){if(!dirsAllowed.Contains(key))return false;pending.Push(f);}
   else if(!allowed.Contains(key))return false;
  }
  return true;
 }
 static void Cleanup(Window owner){
  if(!Directory.Exists(dest))throw new IOException("Choose your backup destination first.");
  var roots=Backups(dest);StackPanel b,a;var d=Sheet("Storage management",out b,out a);d.Owner=owner;
  Note(b,dest,true);Note(b,roots.Length+" backup folders   ·   "+Space(dest));
  Note(b,"Protect the newest backups across all profiles in this destination. Review older folders individually. ZIP archives are never selected.");
  var keep=new TextBox{Text=prefs.Keep.ToString(),Padding=new Thickness(8),Width=90,HorizontalAlignment=HorizontalAlignment.Left};b.Children.Add(keep);
  var list=new StackPanel();var choices=new List<CheckBox>();
  Action refresh=()=>{
   choices.Clear();list.Children.Clear();int count;
   if(!int.TryParse(keep.Text,out count)||count<1){Note(list,"Keep at least one backup.");return;}
   foreach(var path in roots.Skip(count)){
    var item=Field(list,Path.GetFileName(path),false);item.Tag=path;choices.Add(item);
   }
   if(choices.Count==0)Note(list,"No older folders.");
  };
  keep.TextChanged+=(s,e)=>refresh();Act(b,"Save retention count",()=>{int k;if(!int.TryParse(keep.Text,out k)||k<1)throw new Exception("Enter a positive number.");prefs.Keep=k;SaveOptions();});b.Children.Add(list);refresh();
  Act(a,"Cancel",d.Close);
  Act(a,"Review removal",()=>{
   var selected=choices.Where(x=>x.IsChecked==true).Select(x=>(string)x.Tag).ToArray();
   if(selected.Length==0)throw new Exception("Select an older backup.");
   if(MessageBox.Show(d,"Remove these backup folders? Windows may delete them permanently if recycling is unavailable.\n\n"+string.Join("\n",selected),"Confirm removal",MessageBoxButton.YesNo,MessageBoxImage.Warning,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   foreach(string path in selected){
    if(!Managed(path)||!Backups(dest).Skip(int.Parse(keep.Text)).Contains(path,CI))throw new IOException("Folder changed or contains unrelated files. Stopped at "+path);
    Microsoft.VisualBasic.FileIO.FileSystem.DeleteDirectory(path,Microsoft.VisualBasic.FileIO.UIOption.AllDialogs,Microsoft.VisualBasic.FileIO.RecycleOption.SendToRecycleBin,Microsoft.VisualBasic.FileIO.UICancelOption.ThrowException);
   }d.Close();
  });
  d.ShowDialog();
 }
 static CheckBox Field(Panel b,string label,bool value){
  var c=new CheckBox{Content=label,IsChecked=value,Foreground=Paint("19243F"),Margin=new Thickness(4,8,0,8)};
  b.Children.Add(c);return c;
 }
 static ComboBox Choice(Panel b,string[] items,string current){
  var box=new ComboBox{ItemsSource=items,SelectedItem=current,Padding=new Thickness(8),Margin=new Thickness(2,5,2,6)};
  b.Children.Add(box);return box;
 }
 static string SelectionId(string exclusions,bool smart){
  var profile=CurrentProfile(activeName);
  var data=Json().Serialize(new{profile.Target,Paths=profile.Paths.OrderBy(x=>x,CI),Rules=profile.Rules.OrderBy(x=>x.Key,CI).Select(x=>new{x.Key,x.Value}),Filters=profile.Filters.OrderBy(x=>x.Key,CI).Select(x=>new{x.Key,Files=x.Value.OrderBy(y=>y,CI)}),Projects=profile.ProjectRoots.OrderBy(x=>x,CI),Special=profile.SpecialRoots.OrderBy(x=>x,CI),exclusions,smart});
  if(profile.DirectFiles.Length>0)data+=Json().Serialize(profile.DirectFiles.OrderBy(x=>x,CI));
  using(var stream=new MemoryStream(System.Text.Encoding.UTF8.GetBytes(data)))return Hash(stream);
 }
 static bool Due(Options o,DateTime now,bool login){
  if(o.Frequency=="At sign-in")return login;
  if(o.Frequency!="Daily"&&o.Frequency!="Weekly")return false;
  TimeSpan time;
  return TimeSpan.TryParseExact(o.Time,@"hh\:mm",null,out time)&&now.TimeOfDay>=time&&o.Last!=now.ToString("yyyyMMdd")&&(o.Frequency=="Daily"||(int)now.DayOfWeek==o.Weekday);
 }
 const string StartupName="SavepunktScheduledBackup";
 static void LoginOption(bool on){
  if(portable)return;
  using(var key=Microsoft.Win32.Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){
   string command="\""+System.Reflection.Assembly.GetExecutingAssembly().Location+"\" --scheduled";
   if(on)key.SetValue(StartupName,command);
   else key.DeleteValue(StartupName,false);
  }
 }
 static bool atLogin;
 static async void Scheduled(){
  if(occupied||changingStore||!Due(prefs,DateTime.Now,atLogin)||!Get<Grid>("Main").IsEnabled||System.Windows.Interop.ComponentDispatcher.IsThreadModal)return;
  bool login=atLogin;atLogin=false;
  var panel=Get<Grid>("Main");occupied=true;panel.IsEnabled=false;
  try{
   CheckStorage();
   if(portable&&login)throw new IOException("Sign-in backup is unavailable in portable mode.");
   if(SelectionId(prefs.Exclude,prefs.Smart)!=prefs.Selection)throw new IOException("Selection changed. Save your schedule again.");
   string[] roots=Selected();string target=dest;
   if(roots.Length==0||!Directory.Exists(target))throw new IOException("Check sources and destination.");
   Say("Preparing scheduled backup…");
   var plan=await Task.Run(()=>Prepare(roots));string problem=Problem(plan,target);
   if(problem!=""||plan.Errors.Count>0)throw new IOException(problem!=""?problem:"Some sources are unavailable.");
   var job=new Job();
   string result=await Task.Run(()=>Copy(target,roots,t=>{},true,plan,job));
   scheduleStatus=result.Split('\n')[0];Record(job.Root,"Scheduled · "+scheduleStatus,job.VerifiedBytes);
  }catch(Exception e){scheduleStatus="Schedule stopped · "+e.Message;}
  finally{
   prefs.Last=DateTime.Now.ToString("yyyyMMdd");
   try{SaveOptions();}catch{scheduleStatus+=" · Schedule state could not be saved.";}
   Say(scheduleStatus);panel.IsEnabled=true;occupied=false;
   if(tray!=null&&tray.Visible)tray.ShowBalloonTip(4000,"Savepunkt",scheduleStatus,F.ToolTipIcon.Info);
  }
 }
 static void Preferences(Window owner){
  StackPanel b,a;var d=Sheet("Backup options",out b,out a);d.Owner=owner;d.Height=Math.Min(730,SystemParameters.WorkArea.Height);
  Note(b,"Copy settings",true);
  var smart=Field(b,"Smart Backup   ·   NTFS only",prefs.Smart);
  Note(b,"Reuse identical files from the latest backup using hard links. Editing shared backup files changes every linked copy. Keep a separate independent backup. Other drives use full copies.");
  Note(b,"Exclude file and folder names   ·   separate with semicolons",true);
  var exclusions=new TextBox{Text=prefs.Exclude,Padding=new Thickness(8),TextWrapping=TextWrapping.Wrap};b.Children.Add(exclusions);
  Note(b,"Examples: *.tmp; cache; Logs\\*.log. Applies to every profile. Check Preview before backing up.");
  Note(b,"Schedule   ·   current selection and destination",true);
  var frequency=Choice(b,portable?new[]{"Off","Daily","Weekly"}:new[]{"Off","Daily","Weekly","At sign-in"},prefs.Frequency);
  var day=Choice(b,Enum.GetNames(typeof(DayOfWeek)),((DayOfWeek)prefs.Weekday).ToString());
  var hour=new TextBox{Text=prefs.Time,Padding=new Thickness(8)};b.Children.Add(hour);
  var hint=Note(b,"");
  Action refresh=()=>{
   string f=frequency.SelectedItem as string;
   day.Visibility=f=="Weekly"?Visibility.Visible:Visibility.Collapsed;
   hour.Visibility=f=="Daily"||f=="Weekly"?Visibility.Visible:Visibility.Collapsed;
   hint.Text=f=="At sign-in"?"Starts this EXE at Windows sign-in and backs up without preview. Keep the EXE in place.":f=="Off"?"No unattended backups.":"Local time (HH:mm). Leave Savepunkt running, including in the tray. Missed times run later the same day.";
  };
  frequency.SelectionChanged+=(s,e)=>refresh();refresh();
  if(portable)Note(b,"Portable schedules and update checks must be enabled again after restarting.");Note(b,"Desktop",true);
  var minimize=Field(b,"Minimize to the system tray",prefs.Tray);
  var updates=Field(b,"Check GitHub for new releases on startup",prefs.Updates);
  Note(b,"Uses the public GitHub API. Private releases require a signed-in browser. No automatic installation.");
  Act(a,"Cancel",d.Close);
  Act(a,"Save options",()=>{
   var f=frequency.SelectedItem as string??"Off";TimeSpan when;
   if((f=="Daily"||f=="Weekly")&&!TimeSpan.TryParseExact(hour.Text,@"hh\:mm",null,out when))throw new Exception("Use 24-hour time, for example 18:30.");
   Patterns(exclusions.Text);
   if(f!="Off"){
    if(Selected().Length==0||!Directory.Exists(dest))throw new Exception("Select sources and an available destination first.");
    if(MessageBox.Show(d,"Allow unattended backups of "+Selected().Length+" selected sources to\n"+dest+"\n\n"+hint.Text+"\nReview your selection in Preview first. Continue?","Confirm schedule",MessageBoxButton.YesNo,MessageBoxImage.Question,MessageBoxResult.No)!=MessageBoxResult.Yes)return;
   }
   var previous=prefs;
   prefs=new Options{Smart=smart.IsChecked==true,Tray=minimize.IsChecked==true,Updates=updates.IsChecked==true,Exclude=exclusions.Text,Time=hour.Text,Weekday=day.SelectedIndex,Frequency=f,Last=previous.Last,Keep=previous.Keep};
   try{
    prefs.Selection=SelectionId(prefs.Exclude,prefs.Smart);
    if(f!="Off")SaveProfile(activeName,"session.json");
    SaveOptions();
    if(previous.Frequency=="At sign-in"||f=="At sign-in")LoginOption(f=="At sign-in");
   }catch{prefs=previous;SaveOptions();throw;}
   scheduleStatus="";d.DialogResult=true;
  },true);d.ShowDialog();
 }

 static string UpdateStatus="Not checked";
 static string ReleaseText(string json){
  var fields=Json().Deserialize<Dictionary<string,object>>(json);Version next;
  if(!Version.TryParse(Convert.ToString(fields["tag_name"]).TrimStart('v','V'),out next))throw new FormatException();
  return next>new Version("1.2.0")?"New release available   ·   "+next:"Up to date   ·   1.2.0";
 }
 static async Task CheckRelease(){
  UpdateStatus="Checking GitHub…";
  try{
   using(var http=new System.Net.Http.HttpClient()){
    http.Timeout=TimeSpan.FromSeconds(12);http.DefaultRequestHeaders.UserAgent.ParseAdd("Savepunkt/1.2.0");
    UpdateStatus=ReleaseText(await http.GetStringAsync("https://api.github.com/repos/rswatne/Savepunkt/releases/latest"));
   }
  }catch{UpdateStatus="No public result. Check Releases in a signed-in browser.";}
 }
 static F.NotifyIcon tray;
 static void ShowMain(){w.Show();w.WindowState=WindowState.Normal;w.Activate();if(tray!=null)tray.Visible=false;}
 static void Desktop(string[] args){
  ReadOptions();atLogin=args.Contains("--scheduled");if(portable){prefs.Frequency="Off";prefs.Updates=false;}
  tray=new F.NotifyIcon{Icon=System.Drawing.Icon.ExtractAssociatedIcon(System.Reflection.Assembly.GetExecutingAssembly().Location),Text="Savepunkt 1.2.0"};
  var menu=new F.ContextMenuStrip();
  menu.Items.Add("Open Savepunkt",null,(s,e)=>ShowMain());
  menu.Items.Add("Preview backup",null,(s,e)=>{ShowMain();if(!occupied&&Get<Grid>("Main").IsEnabled)Preview();});
  menu.Items.Add("Exit",null,(s,e)=>{if(!occupied)w.Close();else ShowMain();});
  tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>ShowMain();
  w.StateChanged+=(s,e)=>{if(prefs.Tray&&w.WindowState==WindowState.Minimized){tray.Visible=true;w.Hide();}};
  var timer=new System.Windows.Threading.DispatcherTimer{Interval=TimeSpan.FromSeconds(30)};
  timer.Tick+=(s,e)=>Scheduled();
  bool started=false;w.ContentRendered+=async(s,e)=>{if(started)return;started=true;timer.Start();Scheduled();if(prefs.Updates){await CheckRelease();if(UpdateStatus.StartsWith("New release"))Say(UpdateStatus);}};
  w.Closed+=(s,e)=>{timer.Stop();tray.Visible=false;tray.Dispose();menu.Dispose();};
 }
 class Game {
  public string Store,Title,Id,Library;
  public override string ToString(){return Store+"   ·   "+Title;}
 }
 static string Acf(string text,string key){
  return Regex.Match(text,"\""+key+"\"\\s*\"([^\"]+)\"",RegexOptions.IgnoreCase).Groups[1].Value;
 }
 static void ScanLibrary(string folder,string type,List<Game> games){
  try{
   if(!Directory.Exists(folder)||LinkedParent(folder))return;
   if(type=="Xbox"){
    foreach(string dir in Directory.GetDirectories(folder))if(!Link(dir)&&Directory.Exists(Path.Combine(dir,"Content")))games.Add(new Game{Store=type,Title=Path.GetFileName(dir)});
    return;
   }
   if(type=="GOG"){
    foreach(string dir in Directory.GetDirectories(folder))if(!Link(dir)&&Directory.GetFiles(dir,"goggame-*.info").Any())games.Add(new Game{Store=type,Title=Path.GetFileName(dir)});
    return;
   }
   foreach(var file in Directory.GetFiles(folder,type=="Steam"?"appmanifest_*.acf":"*.item"))try{
    if(Link(file)||new FileInfo(file).Length>4000000)continue;
    string text=File.ReadAllText(file);var game=new Game{Store=type,Library=folder};
    if(type=="Steam"){game.Title=Acf(text,"name");game.Id=Acf(text,"appid");}
    else{var data=Json().Deserialize<Dictionary<string,object>>(text);game.Title=Convert.ToString(data["DisplayName"]);}
    if(!string.IsNullOrWhiteSpace(game.Title))games.Add(game);
   }catch{}
  }catch{}
 }
 static List<Game> Installed(string custom){
  var result=new List<Game>();
  var roots=new HashSet<string>(CI);
  string pf=Environment.GetFolderPath(Environment.SpecialFolder.ProgramFilesX86);
  roots.Add(Path.Combine(pf,"Steam"));
  string steam=Microsoft.Win32.Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam","SteamPath",null) as string;
  if(!string.IsNullOrEmpty(steam))roots.Add(steam.Replace('/','\\'));
  foreach(string root in roots.ToArray())try{
   var vdf=Path.Combine(root,@"steamapps\libraryfolders.vdf");
   if(File.Exists(vdf)&&!Link(vdf))foreach(Match m in Regex.Matches(File.ReadAllText(vdf),"\"path\"\\s*\"([^\"]+)\"")){
    var p=m.Groups[1].Value.Replace(@"\\",@"\");if(Regex.IsMatch(p,@"^[A-Za-z]:\\"))roots.Add(p);
   }
  }catch{}
  foreach(var drive in DriveInfo.GetDrives().Where(x=>x.DriveType==DriveType.Fixed)){
   ScanLibrary(Path.Combine(drive.Name,"XboxGames"),"Xbox",result);
   ScanLibrary(Path.Combine(drive.Name,"GOG Games"),"GOG",result);
  }
  ScanLibrary(Path.Combine(pf,@"GOG Galaxy\Games"),"GOG",result);
  ScanLibrary(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.CommonApplicationData),@"Epic\EpicGamesLauncher\Data\Manifests"),"Epic",result);
  if(custom!=null){roots.Add(custom);foreach(string type in new[]{"Epic","Steam","Xbox","GOG"})ScanLibrary(custom,type,result);}
  foreach(var root in roots)ScanLibrary(Path.Combine(root,"steamapps"),"Steam",result);
  return result.GroupBy(x=>x.ToString(),CI).Select(x=>x.First()).OrderBy(x=>x.Title).ToList();
 }
 static async void Games(string extra){
  var main=Get<Grid>("Main");main.IsEnabled=false;
  try{
   Say("Reading local game manifests…");var games=await Task.Run(()=>Installed(extra));
   StackPanel b,a;var d=Sheet("Installed games",out b,out a);
   Note(b,games.Count+" possible installations   ·   Steam, Epic, GOG and Xbox",true);
   Note(b,"Select titles to look for matching save folders. Matches are added unchecked. Custom libraries can be scanned separately.");
   var list=new ListBox{Height=260,SelectionMode=SelectionMode.Multiple,ItemsSource=games,Background=Paint("F4F7FF"),Foreground=Paint("19243F")};b.Children.Add(list);
   Act(b,"Scan another library",()=>{var folder=Pick();if(folder!=null){d.Close();w.Dispatcher.BeginInvoke(new Action(()=>Games(folder)));}});
   Act(a,"Close",d.Close);
   Act(a,"Find saves",()=>{
    var chosen=list.SelectedItems.Cast<Game>().ToList();if(chosen.Count==0)throw new Exception("Select one or more games.");
    var names=new HashSet<string>(chosen.Select(x=>x.Title),CI);
    var found=new HashSet<string>(titles.Where(x=>names.Contains(x.Value)&&x.Key.Contains("\\")&&Directory.Exists(x.Key)&&!LinkedParent(x.Key)).Select(x=>x.Key),CI);
    foreach(var g in chosen.Where(x=>x.Store=="Steam"&&Regex.IsMatch(x.Id,@"^\d+$"))){
     var users=Path.Combine(Path.GetDirectoryName(g.Library),"userdata");
     if(Directory.Exists(users)&&!LinkedParent(users))foreach(string u in Directory.GetDirectories(users)){
      var remote=Path.Combine(u,g.Id,"remote");if(Directory.Exists(remote)&&!LinkedParent(remote))found.Add(remote);
     }
    }
    foreach(var path in found)Add(path,false);
    d.Close();Say(found.Count+" possible save folders. Review before selecting. Try Save Detector for missing games.");
   },true);
   Say(games.Count+" possible game installations.");d.ShowDialog();
  }catch(Exception ex){Say(ex.Message);}finally{main.IsEnabled=true;}
 }
 static void Dashboard(){try{BuildDashboard().ShowDialog();}catch(Exception e){Say(e.Message);}}
 static Window BuildDashboard(){
  StackPanel b,a;var d=Sheet("Dashboard",out b,out a);d.Height=Math.Min(SystemParameters.WorkArea.Height,730);
  var cards=new System.Windows.Controls.Primitives.UniformGrid{Columns=3};b.Children.Add(cards);
  foreach(var item in new[]{new[]{"Selected sources",Selected().Length.ToString()},new[]{"Free space",Free(dest)<0?"Unavailable":SizeText(Free(dest))},new[]{"Schedule",prefs.Frequency}}){
   var panel=new StackPanel();Note(panel,item[0]);Note(panel,item[1],true);
   cards.Children.Add(new Border{Child=panel,Padding=new Thickness(10),Margin=new Thickness(3),CornerRadius=new CornerRadius(14),Background=Paint("E3E6FE")});
  }
  Note(b,activeName+"   ·   "+Saved().Length+" saved profiles   ·   "+(dest??"Choose a destination"),true);
  var last=HistoryLines().FirstOrDefault();string[] parts=last==null?new string[0]:last.Split('\t');
  Note(b,parts.Length<4?"No backup history yet.":"Last run   ·   "+parts[0]+"   ·   "+parts[2]+"\n"+parts[1]);
  if(scheduleStatus!="")Note(b,scheduleStatus);
  var row=new WrapPanel();b.Children.Add(row);
  if(parts.Length==4&&File.Exists(Path.Combine(parts[3],"Savepunkt.tsv")))Act(row,"Verify last backup",()=>RunTool(d,"Verification",j=>VerifyBackup(parts[3],j)),true);
  Act(row,"Preview selection",()=>{d.Close();Preview();});
  Note(b,"Backup tools",true);Note(b,"Open any backup folder to verify its files, compare two indexes or export a ZIP.");
  var tools=new WrapPanel();b.Children.Add(tools);
  Act(tools,"Open backup",()=>{var root=Pick();if(root!=null)ToolsFor(d,root);},true);
  Act(tools,"Storage management",()=>Cleanup(d));
  Act(tools,"Installed games",()=>{d.Close();Games(null);});
  Note(b,"Automation and filters",true);
  Note(b,(prefs.Smart?"Smart Backup":"Full copies")+"   ·   "+Patterns(prefs.Exclude).Length+" exclusion rules");
  Act(b,"Backup options",()=>{var old=prefs;Preferences(d);if(old!=prefs){d.Close();w.Dispatcher.BeginInvoke(new Action(Dashboard));}});
  Note(b,"Savepunkt 1.2.0",true);
  var status=Note(b,UpdateStatus);var actions=new WrapPanel();b.Children.Add(actions);
  var check=Act(actions,"Check for updates",()=>{});
  check.Click+=async(s,e)=>{check.IsEnabled=false;status.Text="Checking…";await CheckRelease();status.Text=UpdateStatus;check.IsEnabled=true;};
  Act(actions,"GitHub Releases",()=>System.Diagnostics.Process.Start(ReleasePage));
  Act(a,"Close",d.Close);return d;
 }
}
