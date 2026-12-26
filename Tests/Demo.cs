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
#if DEMO
static void LibraryDemo(){
 var d=BuildLibrary();

 var host=(StackPanel)((StackPanel)d.FindName("Body")).Children.OfType<StackPanel>().Last();
 foreach(var name in new[]{"Sky Harbor","Northern Trails"}){
  var p=CurrentProfile(name);p.Target=@"E:\Game Backups";p.Favorite=name=="Sky Harbor";
  GameCard(d,host,name,p,new Job(),()=>{});
 }
 RenderDialog(d,"Library",840,820);
 RenderDialog(FindGamesWindow(new string[0],new string[0]),"Find-games",720,685);
}
static void DashboardDemo(){
 var list=new List<ProfileStatus>();
 Action<string,Shield,Fix,string,int,int> add=(name,state,fix,message,drives,days)=>{var p=CurrentProfile(name);list.Add(new ProfileStatus{File=name,Profile=p,State=state,Fix=fix,Message=message,Drives=drives,Last=state==Shield.None?(DateTime?)null:DateTime.Today.AddDays(-days).AddHours(18)});};
 add("Sky Harbor",Shield.Protected,Fix.Nothing,null,2,0);add("Northern Trails",Shield.Protected,Fix.Nothing,null,2,0);add("CAD projects",Shield.Protected,Fix.Nothing,null,1,1);
 add("Winter Keep",Shield.Attention,Fix.BackUp,"Changed since the last backup",0,6);add("Photos",Shield.Attention,Fix.Check,"Connect \"Backup USB\" to update its copy",0,3);add("Notes",Shield.None,Fix.BackUp,"No backup on E: yet",0,0);
 var d=BuildDashboard();ShowStatus(d,(Panel)((StackPanel)d.FindName("Body")).Children[0],list,()=>{});RenderDialog(d,"Dashboard",720,1000);
}
static void ScheduleDemo(){
 var live=store;var options=prefs;store=Directory.CreateDirectory(Path.GetFullPath("outputs/demo-data")).FullName;
 foreach(var old in Saved())File.Delete(old);
 foreach(var name in new[]{"Sky Harbor","Northern Trails","CAD projects"})StoreProfile(CurrentProfile(name));
 prefs=new Options{Frequency="Daily",ByProfile=true,AllProfiles=false};prefs.Profiles.Add(Path.GetFileName(Saved()[0]));RenderDialog(ScheduleWindow(x=>false),"Schedule",720,760);
 var drive=new Volume{Root=@"E:\",Id="volume:DEMO",Label="Backup USB"};
 var waiting=Saved().Take(2).Select(x=>new DriveJob{File=x,Profile=ReadProfile(x),Configured=@"E:\Game Backups",Path=@"E:\Game Backups"}).ToList();
 RenderDialog(DriveWindow(drive,waiting),"Drive-connected",560,470);
 foreach(var file in Saved().Take(1))ChangeResult(file,@"E:\Game Backups",drive,x=>x.Success=DateTime.Today.AddHours(18).ToUniversalTime().ToString("o"));
 RenderDialog(DrivesWindow(),"Backup-drives",720,420);
 var target=dest;dest=@"C:\Users\Public\Documents";foreach(var old in Saved())File.Delete(old);foreach(var old in Directory.GetFiles(store,"results-*"))File.Delete(old);RenderDialog(GuideWindow(),"Quick-guide",640,820);dest=target;
 store=live;prefs=options;
}
static void RenderDialog(Window d,string label,int width,int height){
 var outer=(FrameworkElement)d.Content;
 d.Content=null;
 var frame=new Border{Width=width,Height=height,Child=outer,Background=Paint("DCE7FC")};
 frame.Resources.MergedDictionaries.Add(d.Resources);
 System.Windows.Documents.TextElement.SetForeground(frame,Paint("19243F"));
 System.Windows.Documents.TextElement.SetFontSize(frame,14);
 frame.Measure(new Size(width,height));frame.Arrange(new Rect(0,0,width,height));frame.UpdateLayout();
 var bmp=new System.Windows.Media.Imaging.RenderTargetBitmap(width,height,96,96,System.Windows.Media.PixelFormats.Pbgra32);
 bmp.Render(frame);var png=new System.Windows.Media.Imaging.PngBitmapEncoder();png.Frames.Add(System.Windows.Media.Imaging.BitmapFrame.Create(bmp));
 using(var file=File.Create("outputs/"+label+"-"+(night?"dark":"light")+".png"))png.Save(file);
}
static void Demo(){
 // Never render the owner's own history or profiles.
 store=Directory.CreateDirectory(Path.GetFullPath("outputs/demo-data")).FullName;
 LibraryDemo();DashboardDemo();
 var settings=SettingsWindow();
 ((TextBlock)settings.FindName("StorePath")).Text=@"Portable mode is off" + "\n" + @"C:\Users\Demo\AppData\Local\Savepunkt";
 ((TextBlock)settings.FindName("CurrentFolder")).Text=@"E:\Game Backups";
 RenderDialog(settings,"Settings",680,700);
 if(Environment.GetCommandLineArgs().Contains("--update-preview"))ShowUpdate(new Version("1.3.5"));
 var rows=Get<StackPanel>("Rows");rows.Children.Clear();dirs.Clear();
 string root=@"C:\Users\Demo\Saved Games";
 Add(root,false);Add(@"C:\Users\Demo\Documents\My Games",false);Add(@"C:\Users\Demo\AppData\Roaming\BambuStudio\user",false);
 var first=Items().First();Items().Last().Content="Bambu Studio   ·   app profile";
 picks.Set(root+@"\id Software\DOOM",true);SyncRows();
 Get<TextBlock>("PathLabel").Text=@"E:\Game Backups";
 Get<TextBlock>("SelectedSize").Text="20 MB";first.Uid="31 MB";Items().ElementAt(1).Uid="105 MB";Items().Last().Uid="4.8 MB";Say("Sample data   ·   Only DOOM is selected.");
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
 ScheduleDemo();
}
#endif
}
