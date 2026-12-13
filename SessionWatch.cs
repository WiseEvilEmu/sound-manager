using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;

// The callback runs off the UI thread. Publish a fresh snapshot on edits so
// even sessions shorter than a graph scan can pick up the current mix.
sealed class SessionLevels {
 public readonly Dictionary<string,Level> Apps=new Dictionary<string,Level>(StringComparer.OrdinalIgnoreCase);
 public readonly HashSet<string> Separate=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public readonly HashSet<string> Disconnected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public readonly HashSet<string> Reconnected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 public Channel Defaults;
 public bool DefaultMute;
 public void Apply(string name,Volume volume){
  Level level;
  if(Disconnected.Contains(name))Audio.Adjust(volume,new Level{Muted=true},true);
  else if(Apps.TryGetValue(name,out level))Audio.Write(volume,level);
  else{
   bool shared=Defaults!=null&&!Separate.Contains(name);
   if(shared){
    if(Defaults.Include&&DefaultMute)Audio.Write(volume,Defaults);
    else Audio.Adjust(volume,Defaults,DefaultMute);
   }
   if(Reconnected.Contains(name)&&!(shared&&DefaultMute))Audio.Adjust(volume,new Level{Muted=false},true);
  }
 }
}

[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
sealed class SessionWatch:SessionCreated,IDisposable {
 readonly int self=Process.GetCurrentProcess().Id;
 readonly AutoResetEvent changed=new AutoResetEvent(false);
 readonly Thread worker;
 volatile bool stopping;
 volatile string[] devices=new string[0];
 internal volatile Action<string,Volume> Apply;
 internal volatile int Registered;
 public SessionWatch(){
  worker=new Thread(Watch){IsBackground=true,Name="New audio sessions"};
  worker.SetApartmentState(ApartmentState.MTA);worker.Start();
 }
 public void Listen(IEnumerable<string> outputs){
  devices=outputs.ToArray();changed.Set();
 }
 public int OnSessionCreated(object session){
  if(stopping)return 0;
  try{
   var control=(Control)session;
   if(control.SystemSounds()==0)return 0;
   int pid;control.Pid(out pid);
   if(pid<=0||pid==self)return 0;
   var apply=Apply;
   if(apply!=null)using(var process=Process.GetProcessById(pid))apply(process.ProcessName,(Volume)session);
  }catch(Exception ex){Debug.WriteLine(ex.Message);} // Session may already have closed.
  return 0;
 }
 void Close(Manager manager){
  try{manager.Unregister(this);}catch(COMException){}
  Marshal.ReleaseComObject(manager);
 }
 void Watch(){
  var active=new Dictionary<string,Manager>();
  try{
   while(changed.WaitOne()&&!stopping){
    var wanted=devices;
    foreach(string id in active.Keys.Except(wanted).ToArray()){
     Close(active[id]);active.Remove(id);
    }
    foreach(string id in wanted){
     if(active.ContainsKey(id))continue;
     Manager manager=null;Sessions sessions=null;
     try{
      manager=Audio.Open<Manager>(id);
      manager.Register(this);
      // Windows starts sending callbacks after the initial enumeration.
      manager.Sessions(out sessions);int count;sessions.Count(out count);
      active.Add(id,manager);manager=null;
     }catch(COMException ex){Debug.WriteLine(ex.Message);}
     finally{
      if(sessions!=null)Marshal.ReleaseComObject(sessions);
      if(manager!=null)Close(manager);
     }
    }
    Registered=active.Count;
   }
  }finally{
   foreach(var manager in active.Values)Close(manager);
   changed.Dispose();
  }
 }
 public void Dispose(){stopping=true;changed.Set();worker.Join(1000);}
}

partial class Mixer {
 SessionWatch watcher;
 bool recallLevels;
 SessionLevels sessionLevels;
 readonly HashSet<string> manualLevels=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> reconnected=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 void PublishLevels(){
  if(watcher==null)return;
  var levels=new SessionLevels();
  levels.Reconnected.UnionWith(reconnected);
  foreach(var c in draft.Channels){
   if(c.Detached){levels.Disconnected.Add(c.Name);continue;}
   if(c.Include&&(recallLevels||manualLevels.Contains(c.Name)))
    levels.Apps[c.Name]=new Level{Value=c.Value,Muted=c.Muted};
   if(c.Include||c.Detached||!string.IsNullOrEmpty(c.RouteId)||c.ExtraOutputs.Count!=0)levels.Separate.Add(c.Name);
  }
  if(defaultsEnabled&&(draft.Defaults.Include||draft.DefaultMuteSet)){
   levels.Defaults=draft.Defaults.Copy();levels.DefaultMute=draft.DefaultMuteSet;
   levels.Separate.UnionWith(pinnedApps);
   levels.Separate.UnionWith(draft.Groups.SelectMany(g=>g.Members).Where(m=>!m.Input).Select(m=>m.Id));
  }
  sessionLevels=levels;
  watcher.Apply=levels.Apply;
 }
 partial void PauseLevels(){
  recallLevels=false;manualLevels.Clear();PublishLevels();
 }
}
