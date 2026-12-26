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
static void RunBackupTests(){
 testing=true;var p=Path.GetFullPath("work\\test"+Guid.NewGuid().ToString("N").Substring(0,5));
 var d=Directory.CreateDirectory(p+"\\Game\\Saved\\SaveGames").FullName;
 File.WriteAllText(d+"\\slot.sav","test");
 var hits=Find(new[]{p},new List<string>());
 if(hits.Single()!=d||!Copy(p+"\\out",hits,t=>{}).StartsWith("1 of 1"))throw new Exception();
 if(File.ReadAllText(Directory.GetFiles(p+"\\out","*.sav",SearchOption.AllDirectories).Single())!="test")throw new Exception();
 var dbOnly=Directory.CreateDirectory(p+@"\DatabaseOnly").FullName;
 titles[dbOnly]="Sample game";titles[d]="Existing match";
 var merged=ScanMatches(new[]{Path.Combine(p,"Game")},new List<string>(),true);
 Require(merged.Length==2&&merged.Contains(d)&&merged.Contains(dbOnly),"Database match and deduplication");
 Require(ScanMatches(new[]{Path.Combine(p,"Game")},new List<string>(),false).Single()==d,"Scoped scan");
 titles.Remove(dbOnly);titles.Remove(d);
 var chooser=FindGamesWindow(new[]{p},new[]{p});
 chooser.Measure(new Size(720,625));chooser.Arrange(new Rect(0,0,720,625));
 Require(((StackPanel)chooser.FindName("Body")).Children.OfType<System.Windows.Controls.Primitives.UniformGrid>().Sum(x=>x.Children.Count)==6,"Six scan choices");
 var vodkaRoots=WithVodka(new string[0],p);
 var vodka=vodkaRoots.Single();
 var slot=Directory.CreateDirectory(vodka+@"\123\title\SARC0001~demo\v1").FullName;
 File.WriteAllText(slot+@"\0","save"); File.WriteAllText(slot+@"\blobs","meta");
 Directory.CreateDirectory(vodka+@"-backup-v1-test\saves");
 Require(Label(vodka)==VodkaLabel&&SaveLocation(vodka)&&ScanMatches(vodkaRoots,new List<string>(),true).Single()==vodka,"VODKA quick scan");
 Require(ScanMatches(new[]{Path.GetDirectoryName(vodka)},new List<string>(),true).Single()==vodka&&AlternativeFiles(vodka,new List<string>()).Length==2,"VODKA deep scan excludes archives and keeps extensionless files");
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
 titles.Clear(); }
static void RunWindowTests(){w.Measure(new Size(960,760));w.Arrange(new Rect(0,0,960,760));var first=Items().First();first.ApplyTemplate();var exp=(Button)first.Template.FindName("Expand",first);exp.RaiseEvent(new RoutedEventArgs(Button.ClickEvent,exp));if(((StackPanel)first.Template.FindName("Files",first)).Visibility!=Visibility.Visible)throw new Exception("Details");TestFrame();TestNew();ThemeTest();TestSizes();DetectorTest();StorageTest();ScheduleTest();SourceTests();LibraryTests();ProtectionTests();FoundationTests();StatusTests();ProfileScheduleTests();DriveTests();GuideTests();ExitIntegration();TrayTests();Console.WriteLine("Tests OK");return;}
}
