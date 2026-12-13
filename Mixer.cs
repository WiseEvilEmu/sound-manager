using System;
using System.Linq;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;
using System.IO;
using System.Xml.Serialization;

public class Channel:Level {
 public string Name;
 public bool Include;
 // null leaves Windows alone, empty restores the default, otherwise an endpoint ID.
 public string RouteId;
 public bool Detached;
 public List<string> ExtraOutputs=new List<string>();
}
public class DeviceLevel:Level {public string Id;}
public class InputRoute {
 public string Id;
 public float Level=3;
 public bool Muted;
 public List<string> Destinations=new List<string>();
 public InputRoute Copy(){
  return new InputRoute{Id=Id,Level=Level,Muted=Muted,Destinations=new List<string>(Destinations)};
 }
}
public class InputGain {
 public string Id;
 public int Db;
}
public class GroupMember {
 public string Id,Name;
 public bool Input;
 public float Weight=1;
 public bool RestoreSound;
 public GroupMember Copy(){return (GroupMember)MemberwiseClone();}
}
public class SourceGroup {
 public string Name;
 public bool Expanded;
 public List<GroupMember> Members=new List<GroupMember>();
 public SourceGroup Copy(){
  return new SourceGroup{Name=Name,Expanded=Expanded,Members=Members.Select(m=>m.Copy()).ToList()};
 }
}
public class Preset {
 public List<InputRoute> InputRoutes=new List<InputRoute>();
 public List<InputGain> InputGains=new List<InputGain>();
 public List<SourceGroup> Groups=new List<SourceGroup>();
 public string Name,DeviceId,DeviceName;
 public Level Master;
 public List<DeviceLevel> Outputs=new List<DeviceLevel>();
 public List<Channel> Channels=new List<Channel>();
 public override string ToString(){return Name;}
 public Preset Copy(){
  var p=(Preset)MemberwiseClone();
  p.InputRoutes=InputRoutes.Select(x=>x.Copy()).ToList();
  if(Master!=null)p.Master=new Level{Value=Master.Value,Muted=Master.Muted};
  p.Groups=Groups.Select(g=>g.Copy()).ToList();
  p.InputGains=InputGains.Select(x=>new InputGain{Id=x.Id,Db=x.Db}).ToList();
  p.Outputs=Outputs.Select(x=>new DeviceLevel{Id=x.Id,Value=x.Value,Muted=x.Muted}).ToList();
  p.Channels=Channels.Select(c=>new Channel{Name=c.Name,RouteId=c.RouteId,Detached=c.Detached,ExtraOutputs=new List<string>(c.ExtraOutputs),Include=c.Include,Value=c.Value,Muted=c.Muted}).ToList();
  return p;
 }
}
partial class Mixer:Form {
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sound Manager","Presets.xml");
 static XmlSerializer xml=new XmlSerializer(typeof(List<Preset>));
 List<Preset> presets=new List<Preset>();
 Preset selectedPreset;
 List<Output> outputs=new List<Output>();
 string status;
 Timer timer=new Timer{Interval=1500};
 Preset draft,running;
 HashSet<string> seen=new HashSet<string>();
 Color ink=Color.FromArgb(25,38,56);
 bool dirty;
 T Place<T>(T c,int x,int y,int w,int h,System.Windows.Forms.Control parent=null) where T:System.Windows.Forms.Control{
  c.SetBounds(x,y,w,h);(parent??this).Controls.Add(c);return c;
 }
 Label Caption(string s,int x,int y,int w,int h,float size=10,bool bold=false,System.Windows.Forms.Control parent=null){
  return Place(new Label{Text=s,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h,parent);
 }
 void Run(Action a){try{a();}catch(Exception ex){status=ex.GetBaseException().Message;MessageBox.Show(this,status,"Sound Manager");}}
 static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 partial void RefreshInputs();
 partial void SetupActivity();
 partial void SetupGraph();
 partial void ShareExistingGroups();
 partial void UpdatePicker();
 partial void RestoreInputGains();
 partial void PresetNotice(string message);
 partial void RecallGraph(Preset preset);
 void RefreshDevices(){
  RefreshInputs();
  outputs=Audio.Outputs().Where(x=>!x.Name.Contains("Elgato Virtual Audio")&&!x.Name.Contains("VB-Audio Virtual Cable")).ToList();
 }
 Output CurrentOutput{get{return outputs.Find(d=>d.Id==draft.DeviceId);}}
 void LoadPreset(Preset p,bool restoreGains=true){
  selectedPreset=p;draft=p.Copy();dirty=false;
  UpdatePicker();
  if(restoreGains)RestoreInputGains();
 }
 void Add(string name,float level,bool muted,bool include){
  name=name.Trim();
  if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
  if(name.Length==0||draft.Channels.Any(c=>Same(c.Name,name)))return;
  draft.Channels.Add(new Channel{Name=name,Value=level,Muted=muted,Include=include});
 }
 Output Selected(){
  var d=CurrentOutput;
  if(d==null)throw new Exception("Select a connected output.");
  return d;
 }
 void CaptureLevels(){
  var levels=new Dictionary<string,Level>(StringComparer.OrdinalIgnoreCase);
  Audio.Visit(Selected().Id,(name,id,v)=>{if(!levels.ContainsKey(name))levels.Add(name,Audio.Read(v));});
  foreach(var pair in levels){
   Add(pair.Key,pair.Value.Value,pair.Value.Muted,true);
   var c=draft.Channels.First(x=>Same(x.Name,pair.Key));
   c.Value=pair.Value.Value;c.Muted=pair.Value.Muted;c.Include=true;
  }
  dirty=true;status="Captured "+levels.Count+" apps on the selected output. Save to keep these settings.";
 }
 partial void VisitPlaying(string name,Action<Volume> change);
 bool AdjustApp(Channel c,bool muteOnly){
  int changed=0,failed=0;
  Action<Volume> change=v=>{
   try{
    Audio.Adjust(v,c,muteOnly);
    var actual=Audio.Read(v);
    if(muteOnly?actual.Muted!=c.Muted:Math.Abs(actual.Value-c.Value)>0.00005f)failed++;
    else changed++;
   }catch(Exception){failed++;}
  };
  try{
   bool system=Same(c.Name,"System sounds");
   if(system)Audio.Visit(Audio.Current(0),(name,id,v)=>{if(Same(name,c.Name))change(v);});
   else VisitPlaying(c.Name,change);
   var output=CurrentOutput;
   if(!system&&changed==0&&output!=null)
    Audio.Visit(output.Id,(name,id,v)=>{if(Same(name,c.Name))change(v);});
   if(running!=null&&output!=null&&running.DeviceId==output.Id&&Same(running.Name,draft.Name)){
    var saved=running.Channels.Find(x=>Same(x.Name,c.Name));
    if(saved==null){saved=new Channel{Name=c.Name};running.Channels.Add(saved);}
    saved.Include=true;saved.Muted=c.Muted;saved.Value=c.Value;
   }
   status=failed>0?c.Name+" could not update every session. Check Windows mixer.":
    changed==0?c.Name+" has no audio session. Start playback and apply the preset.":
    c.Name+" updated live. Save to keep these settings.";
   return changed>0&&failed==0;
  }catch(Exception ex){status=c.Name+" could not update. "+ex.Message;return false;}
 }
 int curve=1; // Quadratic by default. Presets store actual gain.
 float Gain(int position){
  return (float)(100*Math.Pow(position/100.0,curve+1));
 }
 int Position(float gain){
  return (int)Math.Round(100*Math.Pow(Math.Max(0,Math.Min(100,gain))/100.0,1.0/(curve+1)));
 }
 void SetupCurve(){
  try{
   int saved;
   if(int.TryParse(File.ReadAllText(file+".curve"),out saved)&&saved>=0&&saved<=2)curve=saved;
  }catch(IOException){}catch(UnauthorizedAccessException){}
 }
 Preset Snapshot(string name=null){
  var d=Selected();var p=draft.Copy();p.Name=name??draft.Name;p.DeviceId=d.Id;p.DeviceName=d.Name;
  if(p.Name=="")throw new Exception("Enter a preset name.");
  return p;
 }
 void WritePresets(List<Preset> next){
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  using(var f=File.Create(file+".tmp"))xml.Serialize(f,next);
  if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");else File.Move(file+".tmp",file);
 }
 void Commit(List<Preset> next,Preset select,bool restoreGains=true){
  WritePresets(next);
  presets=next;LoadPreset(select,restoreGains);
 }
 partial void CaptureWires(Preset preset);
 void Save(string name=null){
  var p=Snapshot(name);var next=presets.ToList();
  CaptureWires(p);
  if(name==null)next[next.IndexOf(selectedPreset)]=p;
  else{
   if(!NameAvailable(name,null))throw new Exception("Enter a unique preset name.");
   next.Add(p);
  }
  Commit(next,p);
 }
 bool NameAvailable(string name,Preset except){
  return name.Length>0&&name.Length<=80&&!presets.Any(p=>p!=except&&Same(p.Name,name));
 }
 string PromptPresetName(Preset rename){
  using(var dialog=new Form{Text=rename==null?"Save preset as":"Rename preset",ClientSize=new Size(360,120),Font=Font,
   StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false}){
   var name=Place(new TextBox{Text=rename==null?draft.Name+" copy":rename.Name,MaxLength=80,AccessibleName="New preset name"},16,18,328,28,dialog);
   var cancel=Place(new Button{Text="Cancel",DialogResult=DialogResult.Cancel},148,66,92,34,dialog);
   var create=Place(new Button{Text=rename==null?"Save":"Rename"},250,66,94,34,dialog);
   dialog.AcceptButton=create;dialog.CancelButton=cancel;
   dialog.Shown+=(s,e)=>{name.Focus();name.SelectAll();};
   create.Click+=(s,e)=>{
    if(!NameAvailable(name.Text.Trim(),rename)){
     MessageBox.Show(dialog,"Enter a unique preset name of 1 to 80 characters.");name.Focus();return;
    }
    dialog.DialogResult=DialogResult.OK;
   };
   return dialog.ShowDialog(this)==DialogResult.OK?name.Text.Trim():null;
  }
 }
 void RenamePreset(){
  var p=selectedPreset;
  string name=PromptPresetName(p);
  if(name!=null&&name!=p.Name)RenameSelected(name);
 }
 void RenameSelected(string name){
  var p=selectedPreset;
  name=name.Trim();
  if(!NameAvailable(name,p))throw new Exception("Enter a unique preset name.");
  // Persist only the saved mix. Live edits stay in the current draft.
  var renamed=p.Copy();renamed.Name=name;
  int index=presets.IndexOf(p);
  var next=presets.ToList();next[index]=renamed;
  WritePresets(next);
  presets=next;selectedPreset=renamed;draft.Name=name;
  if(running!=null&&Same(running.Name,p.Name))running.Name=name;
  UpdatePicker();
  status="Renamed "+p.Name+" to "+name+"."+(dirty?" Mix edits are still unsaved.":"");
  PresetNotice(status);
 }
 void Remove(){
  if(presets.Count<2)throw new Exception("Keep at least one preset.");
  var p=selectedPreset;
  string prompt="Delete “"+p.Name+"”?"+(dirty?" Unsaved edits will also be discarded.":"")+
   "\n\nCurrent playback will stay in place. No other preset will be applied.";
  if(MessageBox.Show(this,prompt,"Delete preset",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)==DialogResult.Yes)DeleteSelected();
 }
 void DeleteSelected(){
  if(presets.Count<2)throw new Exception("Keep at least one preset.");
  var p=selectedPreset;
  var next=presets.Where(x=>x!=p).ToList();
  var select=next.FirstOrDefault(x=>running!=null&&Same(x.Name,running.Name))??next[Math.Min(presets.IndexOf(p),next.Count-1)];
  Commit(next,select,false);
  if(running!=null&&Same(running.Name,p.Name))Stop();
  status="Deleted "+p.Name+". Selected "+select.Name+" without changing playback.";
  PresetNotice(status);
 }
 void Stop(){
  timer.Stop();running=null;seen.Clear();status="Playback stays as it is. New sessions will keep their own levels.";
 }
 void Sync(){
  if(Audio.Current(1)!=running.DeviceId){Stop();status="Default output changed. Monitoring stopped.";return;}
  var now=new HashSet<string>();
  foreach(var group in running.Channels.Where(x=>x.Include).GroupBy(x=>string.IsNullOrEmpty(x.RouteId)?running.DeviceId:x.RouteId)){
   if(group.Key!=running.DeviceId&&!Audio.Outputs().Exists(d=>d.Id==group.Key))continue;
   Audio.Visit(group.Key,(name,id,v)=>{
    var c=group.FirstOrDefault(x=>Same(x.Name,name));
    if(c==null)return;
    string key=group.Key+"|"+id;
    if(!seen.Contains(key))Audio.Write(v,c);
    now.Add(key);
   });
  }
  seen=now;
 }
 void ApplyMix(){
  var p=Snapshot();Stop();
  try{
   if(p.Master!=null){
    if(!Audio.Outputs().Exists(d=>d.Id==p.DeviceId))throw new Exception("Output unavailable.");
    Audio.Master(p.DeviceId,(int)p.Master.Value,p.Master.Muted);
   }
   Audio.Switch(p.DeviceId);running=p;RecallGraph(p);Sync();if(running!=null)timer.Start();
  }
  catch{Stop();throw;}
 }
 bool Discard(){return !dirty||MessageBox.Show("Discard unsaved edits?","Sound Manager",MessageBoxButtons.YesNo)==DialogResult.Yes;}
 static void OpenWindowsMixer(){
  System.Diagnostics.Process.Start("ms-settings:apps-volume");
 }
 public Mixer(){
  Text="Sound Manager";Font=new Font("Segoe UI",10);BackColor=Color.White;ForeColor=ink;
  StartPosition=FormStartPosition.CenterScreen;
  SetupCurve();
  FormClosing+=(s,e)=>e.Cancel=!Discard();
  timer.Tick+=(s,e)=>{try{Sync();}catch(Exception ex){Stop();status="Monitoring stopped. "+ex.Message;}};
  Disposed+=(s,e)=>timer.Dispose();
  SetupActivity();
  SetupGraph();
  RefreshDevices();
  if(File.Exists(file)){using(var f=File.OpenRead(file))presets=(List<Preset>)xml.Deserialize(f);}
  else{
   foreach(string label in new[]{"Speakers","Headphones"}){
    string match=label=="Speakers"?"Audioengine":"BTD 600";
    var d=outputs.FirstOrDefault(x=>x.Name.Contains(match)&&x.Name.StartsWith(label));
    draft=new Preset{Name=label,DeviceId=d==null?"":d.Id,DeviceName=d==null?match:d.Name};
    foreach(string n in new[]{"Discord","Spotify","RuneLite","Wow","Teams","ms-teams","opera","chrome","System sounds"})Add(n,70,false,false);
    presets.Add(draft);
   }
  }
  ShareExistingGroups();
  var initial=presets[0];
  try{string current=Audio.Current(1);initial=presets.Find(p=>p.DeviceId==current)??initial;}catch(Exception){}
  LoadPreset(initial);
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  try{Application.Run(new Mixer());}catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Sound Manager");}
 }
}
