using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Runtime.InteropServices;
using System.Windows.Forms;

sealed class Signal {
 public float Level,Hold;
 int ticks;
 public static float Scale(float p){return p<=0?0:Math.Max(0,Math.Min(1,1+(float)Math.Log10(p)/3));}
 public void Feed(float p){
  Level=Math.Max(Scale(p),Level-0.035f);
  if(Level>=Hold){Hold=Level;ticks=22;}
  else if(--ticks<0)Hold=Math.Max(Level,Hold-0.02f);
 }
}
sealed partial class Port {
 public string Id,Name;
 public SourceGroup Group;
 public List<Port> Members;
 public bool Child;
 public bool Hidden;
 public bool Stream;
 public bool Input,Output,Muted,Virtual,Default,Unavailable;
 public int Volume;
 public int GainDb{get;private set;}
 float inputScale=1;
 public float InputScale{get{return inputScale;}}
 public void SetGain(int db){
  GainDb=Math.Max(-24,Math.Min(24,db));
  inputScale=(float)Math.Pow(10,GainDb/20.0);
 }
 public void InputPeak(float peak){Signal.Feed(peak*InputScale);}
 public Rectangle Box;
 public Signal Signal=new Signal();
 public HashSet<string> Routes=new HashSet<string>();
 public HashSet<int> Processes=new HashSet<int>();
 public string Requested,IdleTarget;
 public bool Queued,ObservedDefault;
 public bool Inherited;
 public bool Monitoring{get{return Feeds.Count>0;}}
 public WaveReader LiveMeter;
 public void StopMeter(){
  if(LiveMeter!=null)LiveMeter.Dispose();
  LiveMeter=null;
 }
 public Color Color;
 public Point Jack{get{return new Point(Output?Box.Left:Box.Right,Box.Top+Box.Height/2);}}
 public void Disconnect(){
  ClearCopies();
  Routes.Clear();Requested=null;IdleTarget=null;Queued=false;ObservedDefault=false;
 }
}
partial class Mixer {
 int selfId=System.Diagnostics.Process.GetCurrentProcess().Id;
 Patchbay graph;
 bool inputRecallEnabled;
 readonly Dictionary<string,Port> applications=new Dictionary<string,Port>(StringComparer.OrdinalIgnoreCase);
 readonly Dictionary<string,Port> endpoints=new Dictionary<string,Port>();
 readonly Dictionary<string,Port> microphones=new Dictionary<string,Port>();
 readonly Dictionary<PeakMeter,string> inputMeters=new Dictionary<PeakMeter,string>();
 string autoMeterId;
 string savedMeterId;
 static string MeterFile{get{return System.IO.Path.Combine(System.IO.Path.GetDirectoryName(System.IO.Path.GetFullPath(file)),"LiveMeter.txt");}}
 void StartSavedMeter(){
  try{
   if(!System.IO.File.Exists(MeterFile))return;
   savedMeterId=autoMeterId=System.IO.File.ReadAllText(MeterFile).Trim();
   if(autoMeterId.Length==0)return;
   Port n;
   if(microphones.TryGetValue(autoMeterId,out n))OpenMeter(n);
   else graph.Notify("Saved microphone unavailable. Reconnect it and click Refresh.");
  }catch(Exception ex){graph.Notify("Cannot load microphone setting. "+ex.Message);}
 }
 void MeterOptions(Port n){
  bool saved=savedMeterId==n.Id;
  var menu=new ContextMenuStrip();
  menu.Items.Add(saved?"Disable live meter at startup":"Use this live meter at startup",null,(s,e)=>Run(()=>{
   System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(MeterFile));
   System.IO.File.WriteAllText(MeterFile,saved?"":n.Id);
   savedMeterId=autoMeterId=saved?null:n.Id;
   graph.Notify(saved?"Automatic live meter disabled.":n.Name+" will open for metering on startup.");
  }));
  menu.Closed+=(s,e)=>BeginInvoke((Action)menu.Dispose);
  menu.Show(System.Windows.Forms.Cursor.Position);
 }
 void OpenMeter(Port n){
  if(n.LiveMeter!=null)return;
  try{
   n.LiveMeter=new WaveReader(n.Id);
   graph.Notify(n.Name+"   ·   Live meter on. No playback added.");
  }catch(Exception ex){graph.Notify("Cannot open "+n.Name+". "+ex.Message);}
 }
 void ToggleMeter(Port n){
  if(n.LiveMeter!=null){
   n.StopMeter();
   if(autoMeterId==n.Id)autoMeterId=null;
   graph.Notify(n.Name+"   ·   Live meter stopped for this session.");
  }else OpenMeter(n);
 }
 void ReadLiveMeters(){
  foreach(var n in microphones.Values){
   if(n.LiveMeter==null)continue;
   try{
    float peak=n.LiveMeter.Read();
    if(!n.Monitoring)n.InputPeak(peak);
   }catch(Exception ex){
    n.StopMeter();graph.Notify(n.Name+" meter stopped. "+ex.Message);
   }
  }
 }
 Port AppNode(string name){
  Port n;
  if(!applications.TryGetValue(name,out n)){
   n=new Port{Id=name,Name=name,Volume=Position(70),Hidden=hiddenApps.Contains(name)};
   applications.Add(name,n);
  }
  return n;
 }
 string consoleId;
 void BeginGraphScan(List<Output> devices){
  string current=null;
  try{current=Audio.Current(1);}catch(COMException){}
  try{consoleId=Audio.Current(0);}catch(COMException){consoleId=null;}
  foreach(var n in applications.Values){n.Processes.Clear();n.Routes.Clear();n.IdleTarget=null;}
  foreach(var key in endpoints.Keys.Except(devices.Select(d=>d.Id)).ToList())endpoints.Remove(key);
  foreach(var d in devices){
   Port n;
   if(!endpoints.TryGetValue(d.Id,out n))endpoints.Add(d.Id,n=new Port{Id=d.Id,Output=true});
   n.Name=d.Name.Replace(" (Elgato Virtual Audio)","").Replace(" (Realtek(R) Audio)","").Replace("  )",")");
   n.Virtual=Routing.Virtual(d);n.Default=d.Id==current;
   n.Stream=Routing.Stream(d);
   if(n.Stream)n.Name="Stream  ·  VB-CABLE";
   try{var level=Audio.Master(d.Id);n.Volume=(int)level.Value;n.Muted=level.Muted;n.Unavailable=false;}
   catch(Exception){n.Unavailable=true;}
  }
  foreach(var c in draft.Channels){
   var n=AppNode(c.Name);n.Volume=Position(c.Value);n.Muted=c.Muted;
   n.Detached=c.Detached;
   if(n.Detached){n.Muted=true;continue;}
   if(c.RouteId!=null&&!Same(c.Name,"System sounds"))n.IdleTarget=c.RouteId==""?draft.DeviceId:c.RouteId;
  }
  if(consoleId!=null&&endpoints.ContainsKey(consoleId))AppNode("System sounds").Routes.Add(consoleId);
 }
 void GraphSession(string name,string output,string instance,Volume session){
  if(Same(name,"System sounds")){
   var sound=AppNode(name);
   DefaultLevel(sound,output+"|"+instance,session);
   var actual=Audio.Read(session);
   sound.Volume=Position(actual.Value);sound.Muted=actual.Muted;
   return;
  }
  int pid;((Control)session).Pid(out pid);
  if(pid<=0||pid==selfId)return;
  var node=AppNode(name);
  reconnected.Remove(name);
  if(node.Detached){
   if(!Audio.Read(session).Muted)Audio.Adjust(session,new Level{Muted=true},true);
   node.Muted=true;
   return;
  }
  DefaultLevel(node,output+"|"+instance,session);
  if(node.Processes.Count==0){
   var level=Audio.Read(session);node.Volume=Position(level.Value);node.Muted=level.Muted;
  }
  node.Processes.Add(pid);node.Routes.Add(output);
 }
 float MonitorGain(Port n){return n.Muted?0:n.InputScale*Gain(n.Volume)/100;}
 void UpdateMonitorGain(Port n){
  float gain=MonitorGain(n);
  foreach(var feed in n.Feeds.Values)feed.Gain=gain;
 }
 void RestoreGain(Port n,Preset preset){
  var setting=preset==null?null:preset.InputGains.Find(x=>x.Id==n.Id);
  n.SetGain(setting==null?0:setting.Db);
  UpdateMonitorGain(n);
 }
 void ChangeGain(Port n,int db){
  if(!n.Input||n.Unavailable)return;
  int old=n.GainDb;
  n.SetGain(db);
  if(old==n.GainDb)return;
  UpdateMonitorGain(n);
  draft.InputGains.RemoveAll(x=>x.Id==n.Id);
  if(n.GainDb!=0)draft.InputGains.Add(new InputGain{Id=n.Id,Db=n.GainDb});
  dirty=true;graph.Invalidate();
 }
 void GraphInputs(){
  foreach(var meter in inputMeters.Keys)Marshal.ReleaseComObject(meter);
  inputMeters.Clear();
  // The cable's recording end is for the receiver. Never loop it back into the mix.
  var devices=Audio.Outputs(1).Where(d=>!Routing.Cable(d)).ToList();
  foreach(string id in microphones.Keys.Except(devices.Select(d=>d.Id)).ToList()){
   microphones[id].StopMeter();microphones[id].Disconnect();microphones.Remove(id);
  }
  foreach(var d in devices){
   Port n;
   if(!microphones.TryGetValue(d.Id,out n)){
    n=new Port{Id=d.Id,Name=d.Name,Input=true,Volume=Position(3),Virtual=Routing.Virtual(d)};
    microphones.Add(d.Id,n);
    RestoreGain(n,draft);
   }
   try{inputMeters.Add(Audio.Open<PeakMeter>(d.Id),d.Id);}catch(COMException){}
   if(d.Id==autoMeterId)OpenMeter(n);
  }
 }
 void FinishGraphScan(){
  if(graph==null)return;
  FinishDefaults();
  if(watcher!=null&&sessionLevels!=null&&sessionLevels.Reconnected.Count!=reconnected.Count)PublishLevels();
  // Keep discovered sources available for routing when playback stops.
  foreach(var n in applications.Values){
   if(n.Detached){
    n.ObservedDefault=n.Queued=false;n.Requested=n.IdleTarget=null;
    n.ClearCopies();continue;
   }
   // A short sound can finish between discovery and Save.
   if(n.Routes.Count>0){
    Port live;
    n.ObservedDefault=!n.Hidden&&!n.Detached&&!Same(n.Name,"System sounds")&&
     n.Routes.Count==1&&endpoints.TryGetValue(n.Routes.Single(),out live)&&live.Default&&!live.Stream;
   }
   if(n.ObservedDefault&&n.IdleTarget==null)n.IdleTarget=draft.DeviceId;
   if(n.Queued&&n.Processes.Count>0){
    Port dest;
    // A saved USB or Bluetooth device may arrive after the playback session.
    if(n.Requested==null)SetRoute(n,null);
    else if(endpoints.TryGetValue(n.Requested,out dest)&&!dest.Unavailable)SetRoute(n,dest);
   }
   if(n.Requested!=null&&n.Routes.Count==1&&n.Routes.Contains(n.Requested))n.Requested=null;
   if(n.Requested!=null&&!n.Queued&&DateTime.UtcNow<n.CheckAfter)countdown=Math.Min(countdown,3);
   ReconcileCopies(n);
  }
  ArrangeGroups();
 }
 void GraphTick(Dictionary<string,float> peaks){
  if(graph==null)return;
  foreach(var n in applications.Values){float p;peaks.TryGetValue(n.Name,out p);n.Signal.Feed(p);}
  foreach(var item in inputMeters){
   float p=0;try{item.Key.Peak(out p);}catch(COMException){}
   var n=microphones[item.Value];if(!n.Monitoring&&n.LiveMeter==null)n.InputPeak(p);
  }
  UpdateCopies();
  Text=microphones.Values.Any(x=>x.Monitoring)?"Sound Manager  •  Input monitoring active":
   microphones.Values.Any(x=>x.LiveMeter!=null)?"Sound Manager  •  Microphone meter active":"Sound Manager";
  foreach(var group in groupNodes.Values)Summarize(group);
  DefaultMeter();
  if(graph.Visible){
   string caption=dirty?"Save *":"Save";
   if(quickSave.Text!=caption)quickSave.Text=caption;
   graph.Invalidate();
  }
 }
 bool ConnectSystem(Port n,Port dest,bool withDefaults=false){
  string current=Audio.Current(0);
  if(dest==null||dest.Id==current){
   n.Detached=false;n.Routes.Clear();n.Routes.Add(current);countdown=0;
   graph.Notify("System sounds follow the Windows default."+(n.Muted?" Click Muted to unmute.":""));
   return true;
  }
  var device=outputs.FirstOrDefault(d=>d.Id==dest.Id);
  if(device==null||dest.Virtual||dest.Unavailable)throw new Exception("Refresh and choose an available physical output.");
  string prompt="Move System sounds to "+dest.Name+"?\n\nThis changes the Windows default. Games and other apps using it may move too. The communications device stays unchanged.\n\nThe destination uses its own notification volume. Save to keep the new default in this preset.";
  if(withDefaults)prompt+="\n\nChoose No to move only the apps in Defaults. Cancel leaves all connections unchanged.";
  var answer=MessageBox.Show(this,prompt,"Change Windows default",withDefaults?MessageBoxButtons.YesNoCancel:MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2);
  if(answer!=DialogResult.Yes)return withDefaults&&answer==DialogResult.No;
  Audio.SwitchConsole(device.Id);
  consoleId=device.Id;
  n.Detached=false;n.Routes.Clear();n.Routes.Add(consoleId);countdown=0;
  string media=Audio.Current(1);
  foreach(var d in endpoints.Values)d.Default=d.Id==media;
  if(running!=null&&running.DeviceId!=media)Stop();
  if(media==device.Id){
   SelectPresetOutput(device);
   graph.Notify("System sounds and Windows default moved to "+dest.Name+". Save to keep this preset.");
  }else graph.Notify("System sounds moved to "+dest.Name+". Windows kept media separate. This change is live only.");
  return true;
 }
 void SelectPresetOutput(Output device){
  if(draft.DeviceId==device.Id)return;
  // Keep remembered master levels attached to their original hardware.
  if(draft.Master!=null){
   draft.Outputs.RemoveAll(x=>x.Id==draft.DeviceId);
   draft.Outputs.Add(new DeviceLevel{Id=draft.DeviceId,Value=draft.Master.Value,Muted=draft.Master.Muted});
  }
  var saved=draft.Outputs.Find(x=>x.Id==device.Id);
  draft.Outputs.RemoveAll(x=>x.Id==device.Id);
  draft.Master=saved==null?null:new Level{Value=saved.Value,Muted=saved.Muted};
  draft.DeviceId=device.Id;draft.DeviceName=device.Name;dirty=true;
 }
 void Connect(Port n,Port dest){
  if(n==defaults){Run(()=>RouteDefaults(dest,false));return;}
  if(dest!=null&&dest.Stream){Run(()=>ToggleCopy(n,dest,false));return;}
  if(n.Group!=null){Run(()=>RouteGroup(n,dest));return;}
  if(!n.Input&&Same(n.Name,"System sounds")){Run(()=>ConnectSystem(n,dest));return;}
  if(SetRoute(n,dest)&&!n.Input){SeparateApp(n);n.ClearCopies();RecordRoute(n,dest);}
 }
 bool SetRoute(Port n,Port dest,bool confirmed=false){
  try{
   if(dest!=null&&dest.Stream)throw new Exception("The stream is a copy destination. Keep a separate playback output.");
   if(n.Input){
    if(dest==null){n.Disconnect();RememberInput(n,true);graph.Notify("Monitoring stopped for "+n.Name+". Save to keep it disconnected.");return true;}
    if(dest.Virtual)throw new Exception("Choose a physical output to avoid virtual feedback loops.");
    if(!confirmed&&MessageBox.Show(this,"Listen to "+n.Name+" on "+dest.Name+"?\n\nUse headphones to avoid feedback. Saving this connection will reopen the microphone automatically on startup and preset recall.","Connect input",MessageBoxButtons.OKCancel,MessageBoxIcon.Information,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return false;
    n.Disconnect();StartInput(n,dest,true);graph.Notify("Opening "+n.Name+"  /  Save to reconnect automatically.");return true;
   }
   if(Same(n.Name,"System sounds"))return false; // Never treat a shared Windows session as an app PID.
   // Paused apps can have a Windows session even without an active meter.
   var ids=new HashSet<int>(n.Processes);
   if(ids.Count==0){
    foreach(var device in endpoints.Keys){
     try{
      Audio.Visit(device,(name,instance,v)=>{
       if(!Same(name,n.Name))return;
       int pid;((Control)v).Pid(out pid);
       if(pid>0&&pid!=selfId)ids.Add(pid);
      });
     }catch(COMException){}
    }
   }
   if(ids.Count==0){
    n.Detached=false;
    n.Requested=dest==null?null:dest.Id;n.Queued=dest!=null;
    countdown=0;
    graph.Notify(n.Queued?"Will route "+n.Name+" when it starts playing.":"Connection cancelled.");return true;
   }
   using(var policy=new AppPolicy())policy.Route(ids,dest==null?null:dest.Id);
   n.Detached=false;
   n.Requested=dest==null?Audio.Current(1):dest.Id;n.Queued=false;countdown=0;
   n.CheckAfter=DateTime.UtcNow.AddMilliseconds(800);
   graph.Notify(n.Name+" assigned to "+(dest==null?"Windows default":dest.Name)+".");
   return true;
  }catch(Exception ex){n.Requested=null;n.Queued=false;graph.Notify("Connection failed. "+ex.Message);return false;}
 }
 void Turn(Port n,int value,bool mute){
  if(n.Detached&&!Same(n.Name,"System sounds")){
   graph.Notify("Drag "+n.Name+" to an output to reconnect it.");return;
  }
  if(n==defaults){Run(()=>TurnDefaults(value,mute));return;}
  if(n.Group!=null){ChangeGroup(n,value,mute);return;}
  try{
   if(n.Output){
    var level=Audio.Master(n.Id,mute?(int?)null:value,mute?(bool?)!n.Muted:null);
    n.Volume=(int)level.Value;n.Muted=level.Muted;RememberOutput(n,level);return;
   }
   SeparateApp(n);
   if(mute)n.Muted=!n.Muted;else n.Volume=value;
   if(n.Input){
    UpdateMonitorGain(n);
    RememberInput(n);
    return;
   }
   SetAppLevel(n,value,n.Muted,mute);
   graph.Notify(status);
  }catch(Exception e){graph.Notify(e.Message);}
 }
 bool SetAppLevel(Port n,int value,bool muted,bool mute){
   var c=GetOrAddChannel(draft,n.Name,Gain(n.Volume),n.Muted);
   if(!mute)c.Value=Gain(value);
   c.Muted=muted;c.Include=true;dirty=true;
   manualLevels.Add(c.Name);defaultLevels.Clear();PublishLevels();
   if(!muted)c.Detached=false;
   bool applied=AdjustApp(c,mute);
   n.Muted=muted;
   if(!muted)n.Detached=false;
   return applied;
 }
 partial void SetupGraph(){
  ClientSize=new Size(1240,660);MinimumSize=Size;
  ClientSize=new Size(1240,Math.Max(660,Math.Min(740,Screen.FromControl(this).WorkingArea.Height-48)));
  graph=new Patchbay{Dock=DockStyle.Fill};
  SetupPicker();
  graph.ManageApps=()=>Run(ManageApps);
  graph.RemoveApp=n=>Run(()=>RemoveApp(n));
  graph.StreamSetup=()=>Run(StreamSetup);
  Run(LoadApps);
  graph.Link=Connect;graph.Change=Turn;
  graph.ChangeGain=ChangeGain;
  graph.ToggleMeter=ToggleMeter;
  graph.MeterOptions=MeterOptions;
  Shown+=(s,e)=>Run(()=>{
   watcher=new SessionWatch();
   StartSavedMeter();
   RestoreStartupWires();
  });
  graph.Unlink=(n,d)=>Run(()=>RemoveWire(n,d));
  graph.WillMute=WillMute;
  graph.Extra=(n,d)=>Run(()=>ToggleCopy(n,d));
  graph.EditGroup=g=>Run(()=>{if(g==defaults.Group)ManageApps();else EditGroup(g);});
  graph.ToggleGroup=g=>Run(()=>{
   if(g==defaults.Group){g.Expanded=!g.Expanded;ArrangeGroups();graph.ShowGroup(null);}
   else ToggleExpanded(g);
  });
  graph.StopMonitoring=()=>{inputRecallEnabled=false;};
  graph.RefreshAudio=()=>Run(()=>{
   RefreshDevices();graph.Notify("Devices refreshed");
   if(inputRecallEnabled&&draft.InputRoutes.Count>0)RefreshInputLinks();
  });
  Controls.Add(graph);
  Disposed+=(s,e)=>{
   foreach(var n in microphones.Values)n.StopMeter();
   foreach(var n in microphones.Values.Concat(applications.Values))n.Disconnect();
   foreach(var m in inputMeters.Keys)Marshal.ReleaseComObject(m);
   inputMeters.Clear();
  };
 }
}
