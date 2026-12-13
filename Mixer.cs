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
 public List<string> ExtraOutputs=new List<string>();
}
public class DeviceLevel:Level {public string Id;}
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
 public List<InputGain> InputGains=new List<InputGain>();
 public List<SourceGroup> Groups=new List<SourceGroup>();
 public string Name,DeviceId,DeviceName;
 public Level Master;
 public List<DeviceLevel> Outputs=new List<DeviceLevel>();
 public List<Channel> Channels=new List<Channel>();
 public override string ToString(){return Name;}
 public Preset Copy(){
  var p=(Preset)MemberwiseClone();
  if(Master!=null)p.Master=new Level{Value=Master.Value,Muted=Master.Muted};
  p.Groups=Groups.Select(g=>g.Copy()).ToList();
  p.InputGains=InputGains.Select(x=>new InputGain{Id=x.Id,Db=x.Db}).ToList();
  p.Outputs=Outputs.Select(x=>new DeviceLevel{Id=x.Id,Value=x.Value,Muted=x.Muted}).ToList();
  p.Channels=Channels.Select(c=>new Channel{Name=c.Name,RouteId=c.RouteId,ExtraOutputs=new List<string>(c.ExtraOutputs),Include=c.Include,Value=c.Value,Muted=c.Muted}).ToList();
  return p;
 }
}
partial class Mixer:Form {
 static string file=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"Sound Manager","Presets.xml");
 static XmlSerializer xml=new XmlSerializer(typeof(List<Preset>));
 List<Preset> presets=new List<Preset>();
 ListBox library=new ListBox();
 ComboBox target=new ComboBox();
 TextBox title=new TextBox(),app=new TextBox();
 Panel rows=new Panel();
 Label status=new Label(),live=new Label();
 Timer timer=new Timer{Interval=1500};
 Preset draft,running;
 HashSet<string> seen=new HashSet<string>();
 Color ink=Color.FromArgb(25,38,56),accent=Color.FromArgb(0,105,98),paper=Color.FromArgb(242,246,248);
 bool loading,dirty;
 T Place<T>(T c,int x,int y,int w,int h,System.Windows.Forms.Control parent=null) where T:System.Windows.Forms.Control{
  c.SetBounds(x,y,w,h);(parent??this).Controls.Add(c);return c;
 }
 Label Caption(string s,int x,int y,int w,int h,float size=10,bool bold=false,System.Windows.Forms.Control parent=null){
  return Place(new Label{Text=s,Font=new Font("Segoe UI",size,bold?FontStyle.Bold:FontStyle.Regular),TextAlign=ContentAlignment.MiddleLeft,AutoEllipsis=true},x,y,w,h,parent);
 }
 Button Btn(string text,int x,int y,int w,Action action,bool primary=false){
  var b=Place(new Button{Text=text,FlatStyle=FlatStyle.Flat,BackColor=primary?accent:Color.White,ForeColor=primary?Color.White:ink,Cursor=Cursors.Hand},x,y,w,36);
  b.FlatAppearance.BorderColor=primary?accent:Color.LightGray;
  b.Click+=(s,e)=>Run(action);return b;
 }
 void Run(Action a){try{a();}catch(Exception ex){status.Text=ex.GetBaseException().Message;MessageBox.Show(this,status.Text,"Sound Manager");}}
 static bool Same(string a,string b){return string.Equals(a,b,StringComparison.OrdinalIgnoreCase);}
 partial void RefreshInputs();
 partial void AddTrace(Panel row,string name);
 partial void SetupActivity();
 partial void SetupGraph();
 partial void UpdatePicker();
 partial void RecallGraph(Preset preset);
 void RefreshDevices(){
  RefreshInputs();
  loading=true;
  try{
   target.Items.Clear();
   foreach(var d in Audio.Outputs().Where(x=>!x.Name.Contains("Elgato Virtual Audio")))target.Items.Add(d);
   SelectDevice();
  }finally{loading=false;}
 }
 void SelectDevice(){
  target.SelectedItem=target.Items.Cast<Output>().FirstOrDefault(d=>draft!=null&&d.Id==draft.DeviceId);
  ReadMaster();ResetMasterMeter();
 }
 void LoadPreset(Preset p){
  loading=true;
  try{
   draft=p.Copy();library.SelectedItem=p;title.Text=p.Name;SelectDevice();DrawRows();dirty=false;UpdatePicker();
   status.Text=target.SelectedIndex<0?"Unavailable: "+p.DeviceName+". Choose a connected output.":"Volume and mute are live. Apply switches outputs and recalls checked app levels.";
  }finally{loading=false;}
 }
 void Add(string name,float level,bool muted,bool include){
  name=name.Trim();
  if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4);
  if(name.Length==0||draft.Channels.Any(c=>Same(c.Name,name)))return;
  draft.Channels.Add(new Channel{Name=name,Value=level,Muted=muted,Include=include});
 }
 Output Selected(){
  var d=target.SelectedItem as Output;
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
  dirty=true;DrawRows();status.Text="Captured "+levels.Count+" apps on the selected output. Save to keep these settings.";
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
   VisitPlaying(c.Name,change);
   var output=target.SelectedItem as Output;
   if(changed==0&&output!=null)
    Audio.Visit(output.Id,(name,id,v)=>{if(Same(name,c.Name))change(v);});
   if(running!=null&&output!=null&&running.DeviceId==output.Id&&Same(running.Name,draft.Name)){
    var saved=running.Channels.Find(x=>Same(x.Name,c.Name));
    if(saved==null){saved=new Channel{Name=c.Name};running.Channels.Add(saved);}
    saved.Include=true;saved.Muted=c.Muted;saved.Value=c.Value;
   }
   status.Text=failed>0?c.Name+" could not update every session. Check Windows mixer.":
    changed==0?c.Name+" has no audio session. Start playback and apply the preset.":
    c.Name+" updated live. Save to keep these settings.";
   return changed>0&&failed==0;
  }catch(Exception ex){status.Text=c.Name+" could not update. "+ex.Message;return false;}
 }
 readonly Dictionary<string,Action<Level>> rowLevels=new Dictionary<string,Action<Level>>(StringComparer.OrdinalIgnoreCase);
 // Store the actual session gain in percent, including fractions. Only the
 // slider position is tapered, so older preset files retain their levels.
 ComboBox curve=new ComboBox{DropDownStyle=ComboBoxStyle.DropDownList};
 float Gain(int position){
  return (float)(100*Math.Pow(position/100.0,curve.SelectedIndex+1));
 }
 int Position(float gain){
  return (int)Math.Round(100*Math.Pow(Math.Max(0,Math.Min(100,gain))/100.0,1.0/(curve.SelectedIndex+1)));
 }
 void SetupCurve(){
  Caption("Curve",396,235,53,36,9,true);
  Place(curve,451,240,215,29);
  curve.Items.AddRange(new object[]{"Linear","Quadratic (fine)","Cubic (extra fine)"});
  string path=file+".curve";
  int index=1;
  try{
   int saved;
   if(File.Exists(path)&&int.TryParse(File.ReadAllText(path),out saved)&&saved>=0&&saved<curve.Items.Count)index=saved;
  }catch(IOException){}catch(UnauthorizedAccessException){}
  curve.SelectedIndex=index;
  curve.SelectedIndexChanged+=(s,e)=>{
   if(draft==null)return;
   DrawRows();
   status.Text="Slider positions updated. Audio levels and saved presets are unchanged.";
  };
  curve.SelectionChangeCommitted+=(s,e)=>Run(()=>{
   Directory.CreateDirectory(Path.GetDirectoryName(path));
   File.WriteAllText(path,curve.SelectedIndex.ToString());
  });
 }
 void DrawRows(){
  rowLevels.Clear();
  rows.SuspendLayout();
  while(rows.Controls.Count>0)rows.Controls[0].Dispose();
  int y=0;
  foreach(var c in draft.Channels){
   var line=Place(new Panel{BackColor=y%100==0?paper:Color.White},0,y,615,50,rows);
   var use=Place(new CheckBox{Text=c.Name,Checked=c.Include,AutoEllipsis=true},12,6,180,38,line);
   var slider=Place(new TrackBar{Maximum=100,Value=Position(c.Value),SmallChange=1,LargeChange=5,TickStyle=TickStyle.None,AutoSize=false},302,10,144,32,line);
   AddTrace(line,c.Name);
   var percent=Caption(slider.Value+"%",451,4,55,40,10,true,line);
   var mute=Place(new CheckBox{Text="Mute",Checked=c.Muted},520,5,85,40,line);
   use.CheckedChanged+=(s,e)=>{dirty=true;c.Include=use.Checked;};
   bool reading=false;
   rowLevels[c.Name]=level=>{
    if(c.Include||slider.Capture)return;
    reading=true;
    try{
     c.Value=level.Value;c.Muted=level.Muted;
     slider.Value=Position(c.Value);mute.Checked=c.Muted;percent.Text=slider.Value+"%";
    }finally{reading=false;}
   };
   slider.ValueChanged+=(s,e)=>{
    if(reading)return;
    dirty=true;use.Checked=true;c.Value=Gain(slider.Value);percent.Text=slider.Value+"%";AdjustApp(c,false);
   };
   mute.CheckedChanged+=(s,e)=>{
    if(reading)return;
    dirty=true;use.Checked=true;c.Muted=mute.Checked;AdjustApp(c,true);
   };
   y+=50;
  }
  rows.ResumeLayout();
 }
 Preset Snapshot(){
  var d=Selected();var p=draft.Copy();p.Name=title.Text.Trim();p.DeviceId=d.Id;p.DeviceName=d.Name;
  if(p.Name=="")throw new Exception("Enter a preset name.");
  return p;
 }
 void Commit(List<Preset> next,Preset select){
  Directory.CreateDirectory(Path.GetDirectoryName(file));
  using(var f=File.Create(file+".tmp"))xml.Serialize(f,next);
  if(File.Exists(file))File.Replace(file+".tmp",file,file+".bak");else File.Move(file+".tmp",file);
  presets=next;loading=true;library.Items.Clear();library.Items.AddRange(next.ToArray());LoadPreset(select);
 }
 void Save(){
  var p=Snapshot();var next=presets.ToList();
  int index=next.FindIndex(x=>Same(x.Name,p.Name));
  if(index<0)next.Add(p);
  else{
   if(index!=library.SelectedIndex&&MessageBox.Show("Replace "+p.Name+"?","Save preset",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
   next[index]=p;
  }
  Commit(next,p);status.Text="Saved "+p.Name+". Apply to use this mix.";
 }
 void Remove(){
  if(presets.Count<2)throw new Exception("Keep at least one preset.");
  var p=(Preset)library.SelectedItem;
  if(MessageBox.Show("Delete "+p.Name+" and discard draft changes?","Delete preset",MessageBoxButtons.YesNo)!=DialogResult.Yes)return;
  var next=presets.Where(x=>x!=p).ToList();Commit(next,next[0]);
 }
 void Stop(){
  timer.Stop();running=null;seen.Clear();live.Text="Preset inactive";status.Text="Playback stays as it is. New sessions will keep their own levels.";
 }
 void Sync(){
  if(Audio.Current(1)!=running.DeviceId){Stop();status.Text="Default output changed. Monitoring stopped.";return;}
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
  seen=now;live.Text="Active   /   "+running.Name;
  status.Text=now.Count+" matching sessions. Default output is "+running.DeviceName+". Watching for new sessions.";ReportRoutes();
 }
 partial void PrepareRoutes(Preset preset);
 partial void ReportRoutes();
 void ApplyMix(){
  var p=Snapshot();Stop();
  try{
   if(p.Master!=null){
    if(!Audio.Outputs().Exists(d=>d.Id==p.DeviceId))throw new Exception("Output unavailable.");
    Audio.Master(p.DeviceId,(int)p.Master.Value,p.Master.Muted);
    ReadMaster();
   }
   Audio.Switch(p.DeviceId);running=p;PrepareRoutes(p);RecallGraph(p);Sync();if(running!=null)timer.Start();
  }
  catch{Stop();throw;}
 }
 bool Discard(){return !dirty||MessageBox.Show("Discard unsaved edits?","Sound Manager",MessageBoxButtons.YesNo)==DialogResult.Yes;}
 public Mixer(){
  Text="Sound Manager";Font=new Font("Segoe UI",10);BackColor=Color.White;ForeColor=ink;
  ClientSize=new Size(900,660);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
  Caption("Sound Manager",24,12,420,50,21,true);
  live=Caption("Preset inactive",500,19,250,36,11,true);live.ForeColor=accent;
  Btn("Stop preset",751,19,125,Stop);
  Caption("PRESETS",24,83,170,24,9,true);
  Place(library,24,115,190,300);library.BorderStyle=BorderStyle.None;library.BackColor=paper;library.IntegralHeight=false;
  library.Font=new Font("Segoe UI",13);
  Btn("Delete preset",24,425,190,Remove);
  Caption("To create a preset, edit the name and choose Save. A new name saves a copy.",24,470,190,95);
  Btn("Windows mixer",24,570,190,()=>System.Diagnostics.Process.Start("ms-settings:apps-volume"));
  Caption("PRESET NAME",244,83,175,24,9,true);Place(title,244,113,175,30);
  Caption("PLAYBACK OUTPUT",432,83,300,24,9,true);Place(target,432,113,348,30);target.DropDownStyle=ComboBoxStyle.DropDownList;
  Btn("Refresh",790,108,86,RefreshDevices);
  SetupMaster();
  SetupCurve();
  Caption("App levels",244,235,170,36,14,true);
  Btn("Capture from output",684,235,192,CaptureLevels);

  Place(rows,244,276,635,218);rows.AutoScroll=true;
  Place(app,244,510,180,30);Btn("Add app",433,505,95,()=>{Add(app.Text,70,false,true);app.Clear();DrawRows();dirty=true;});
  Caption("Use the process name, e.g. Spotify.exe",540,505,340,36);
  Btn("Save",608,570,110,Save);Btn("Apply preset",730,570,146,ApplyMix,true);
  status=Caption("",24,613,852,40);
  title.TextChanged+=(s,e)=>{if(!loading)dirty=true;};
  target.SelectedIndexChanged+=(s,e)=>{if(!loading&&target.SelectedItem!=null){draft.DeviceId=Selected().Id;draft.Master=null;ReadMaster();ResetMasterMeter();dirty=true;}};
  int previous=0;
  library.SelectedIndexChanged+=(s,e)=>{
   if(!loading&&library.SelectedIndex>=0){
    if(Discard())LoadPreset((Preset)library.SelectedItem);
    else{loading=true;library.SelectedIndex=previous;loading=false;}
   }
   previous=library.SelectedIndex;
  };
  FormClosing+=(s,e)=>e.Cancel=!Discard();
  timer.Tick+=(s,e)=>{try{Sync();}catch(Exception ex){Stop();status.Text="Monitoring stopped. "+ex.Message;}};
  SetupActivity();
  SetupGraph();
  RefreshDevices();
  if(File.Exists(file)){using(var f=File.OpenRead(file))presets=(List<Preset>)xml.Deserialize(f);}
  else{
   foreach(string label in new[]{"Speakers","Headphones"}){
    string match=label=="Speakers"?"Audioengine":"BTD 600";
    var d=target.Items.Cast<Output>().FirstOrDefault(x=>x.Name.Contains(match)&&x.Name.StartsWith(label));
    draft=new Preset{Name=label,DeviceId=d==null?"":d.Id,DeviceName=d==null?match:d.Name};
    foreach(string n in new[]{"Discord","Spotify","RuneLite","Wow","Teams","ms-teams","opera","chrome","System sounds"})Add(n,70,false,false);
    presets.Add(draft);
   }
  }
  loading=true;library.Items.AddRange(presets.ToArray());var initial=presets[0];
  try{string current=Audio.Current(1);initial=presets.Find(p=>p.DeviceId==current)??initial;}catch(Exception){}
  LoadPreset(initial);
 }
 [STAThread]static void Main(){
  Application.EnableVisualStyles();
  try{Application.Run(new Mixer());}catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Sound Manager");}
 }
}
