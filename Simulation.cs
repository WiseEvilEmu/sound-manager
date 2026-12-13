using System;
using System.Collections.Generic;
using System.Windows.Forms;
public class Level { public float Value=70; public bool Muted; }
class Output {public string Id,Name;}
class Volume:Level {public int Writes;}
class Audio {
 public static int masterWrites;
 public static Level device=new Level{Value=44};
 public static Level Master(string id,int? value=null,bool? muted=null){
  if(value.HasValue||muted.HasValue){
   if(id!="2")throw new Exception("Wrong master device");
   masterWrites++;
   if(value.HasValue)device.Value=value.Value;
   if(muted.HasValue)device.Muted=muted.Value;
  }
  return new Level{Value=device.Value,Muted=device.Muted};
 }
 public static string current="1";
 public static Volume first=new Volume(),second=new Volume(),other=new Volume();
 public static bool late;
 public static string Current(int role){return current;}
 public static List<Output> Outputs(){return new List<Output>{new Output{Id="1",Name="Speakers Audioengine"},new Output{Id="2",Name="Headphones BTD 600"}};}
 public static void Switch(string id){current=id;}
 public static void Visit(string id,Action<string,string,Volume> visit){
  if(id!="2")throw new Exception("Wrong target");
  visit("discord","a",first);visit("Spotify","b",other);
  if(late)visit("Discord","c",second);
 }
 public static Level Read(Volume v){return v;}
 public static void Adjust(Volume v,Level l,bool muteOnly){if(muteOnly)v.Muted=l.Muted;else v.Value=l.Value;v.Writes++;}
 public static void Write(Volume v,Level l){v.Value=l.Value;v.Muted=l.Muted;v.Writes++;}
}
partial class Mixer {
 public void CheckMix(){
  LoadPreset(presets[1]);
  if(curve.SelectedIndex!=1||Gain(1)!=0.01f||Gain(5)!=0.25f||Gain(50)!=25f)throw new Exception("Quadratic mapping failed");
  for(int k=0;k<3;k++){
   curve.SelectedIndex=k;
   for(int i=0;i<=100;i++)if(Position(Gain(i))!=i)throw new Exception("Inverse curve failed");
  }
  curve.SelectedIndex=1;
  if(dirty||draft.Channels[0].Value!=70||Audio.first.Writes!=0)throw new Exception("Curve changed levels");
  Console.WriteLine("All curve positions and unchanged draft OK");
  var c=draft.Channels.Find(x=>x.Name=="Discord");
  c.Include=true;c.Muted=true;c.Value=32;
  ApplyMix();
  if(Audio.current!="2"||Audio.first.Value!=32||!Audio.first.Muted)throw new Exception("Apply failed");
  Audio.late=true;c.Value=66;Sync();
  if(Audio.first.Writes!=1||Audio.other.Writes!=0||Audio.second.Value!=32)throw new Exception("Session handling failed");
  Audio.current="1";Sync();
  if(timer.Enabled||running!=null)throw new Exception("Stop failed");
  if(Audio.masterWrites!=0||master.Value!=44)throw new Exception("Unexpected master write");
  master.Value=35;masterMute.Checked=true;
  if(Audio.device.Value!=35||!Audio.device.Muted||draft.Master!=null)throw new Exception("Live master failed");
  remember.Checked=true;var snapshot=Snapshot();
  Audio.device.Value=22;Audio.device.Muted=false;ReadMaster();
  if(master.Value!=22||masterMute.Checked||draft.Master.Value!=35)throw new Exception("External update failed");
  ApplyMix();
  if(Audio.device.Value!=35||!Audio.device.Muted||Audio.first.Value!=66)throw new Exception("Master recall failed");
  Audio.device.Value=19;Sync();
  if(Audio.device.Value!=19)throw new Exception("Master was reapplied");
  var line=rows.Controls[0];
  var slide=(TrackBar)line.Controls[1];
  var toggle=(CheckBox)line.Controls[3];
  slide.Value=18;
  if(Audio.first.Value!=3.24f||Audio.second.Value!=3.24f||!Audio.first.Muted||Audio.other.Writes!=0)throw new Exception("Slider isolation failed");
  toggle.Checked=true;toggle.Checked=false;
  if(Audio.first.Muted||Audio.second.Muted||Audio.first.Value!=3.24f||Audio.other.Writes!=0)throw new Exception("Mute isolation failed");
  Audio.late=false;Sync();Audio.late=true;Audio.second.Value=90;Sync();
  if(Audio.second.Value!=3.24f||Audio.second.Muted)throw new Exception("Stale preset overwrote live change");
  Console.WriteLine("App slider, mute, multiple sessions and late playback OK");
  target.SelectedIndex=0;
  if(draft.Master!=null||remember.Checked||snapshot.Master.Value!=35)throw new Exception("Device isolation failed");
  Console.WriteLine("Master read, live volume, mute, recall and device isolation OK");
  Console.WriteLine("Simulated switching, levels, mute, exclusions and late sessions OK");
 }
 public static void Simulate(){file=Guid.NewGuid()+".xml";using(var m=new Mixer())m.CheckMix();}
}
class Simulation {
 [STAThread]static void Main(){Mixer.Simulate();}
}
