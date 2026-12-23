using System;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Collections.Generic;

partial class Savepunkt {
 static void SourceTests(){
  var path=Path.GetFullPath(@"work\files"+Guid.NewGuid().ToString("N").Substring(0,6));
  store=Directory.CreateDirectory(path+@"\data").FullName;
  var dir=Directory.CreateDirectory(path+@"\input").FullName;
  var folder=Directory.CreateDirectory(path+@"\other").FullName;
  var one=dir+@"\one.txt";var two=dir+@"\two.txt";
  File.WriteAllText(one,"one");File.WriteAllText(two,"two");File.WriteAllText(dir+@"\skip.txt","skip");
  File.WriteAllText(folder+@"\whole.txt","whole");
  picks=new Picks();AddSources(new[]{one,two,one,folder});
  var plan=Prepare(Selected());
  Require(plan.Files.Length==3&&!plan.Files.Any(x=>x.EndsWith("skip.txt")),"Mixed sources without siblings");
  SaveProfile("Mixed","session.json");ApplyProfile(Path.Combine(store,"session.json"));
  Require(directFiles.Count==2&&Prepare(Selected()).Files.Length==3,"File profile");
  var copy=Copy(path+@"\backup",Selected(),t=>{},true,Prepare(Selected()),new Job()).Split('\n')[1];
  Require(Index(copy).Count==3&&Restore(copy,path+@"\back",Index(copy),"").StartsWith("3 restored"),"Mixed restore");
  AddSources(new[]{dir});Require(Prepare(Selected()).Files.Length==4,"Overlapping paths"); CheckSelectionTotal();
  picks.Set(dir,false);SyncRows();AddSources(new[]{two});
  Require(Prepare(Selected()).Files.Length==2&&!Prepare(Selected()).Files.Contains(one),"Reselect one file"); CheckSelectionTotal(); CheckWheel();
  File.Move(two,two+".moved");Directory.CreateDirectory(two);File.WriteAllText(two+@"\never.txt","private");
  plan=Prepare(Selected());Require(plan.Errors.Count>0&&plan.Files.Length==1,"Missing file stays a file");
 }
}
