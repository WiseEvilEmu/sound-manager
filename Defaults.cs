using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

sealed partial class Port {public bool IsDefaults,AutoLevel;}
partial class Mixer {
 readonly Port defaults=new Port{IsDefaults=true,Name="Defaults",Group=new SourceGroup{Name="Defaults"},Members=new List<Port>()};
 bool defaultsEnabled;
 readonly HashSet<int> routedDefaults=new HashSet<int>();
 HashSet<string> defaultLevels=new HashSet<string>();
 readonly HashSet<string> currentLevels=new HashSet<string>();

 bool Inherits(Port n){
  if(n.Input||n.Output||n.Group!=null||pinnedApps.Contains(n.Name))return false;
  if(draft.Groups.Any(g=>g.Members.Any(m=>Matches(m,n))))return false;
  var c=draft.Channels.Find(x=>Same(x.Name,n.Name));
  return c==null||(!c.Include&&!c.Detached&&string.IsNullOrEmpty(c.RouteId)&&c.ExtraOutputs.Count==0);
 }
 bool HasDefaults{
  get{return defaultsEnabled&&(draft.Defaults.Include||draft.DefaultMuteSet||draft.Defaults.RouteId!=null||draft.Defaults.ExtraOutputs.Count!=0);}
 }
 string DefaultTarget{
  get{return string.IsNullOrEmpty(draft.Defaults.RouteId)?
   endpoints.Values.Where(d=>d.Default).Select(d=>d.Id).FirstOrDefault()??draft.DeviceId:draft.Defaults.RouteId;}
 }
 void ArrangeDefaults(){
  var c=draft.Defaults;
  defaults.Members=applications.Values.Where(Inherits).OrderByDescending(n=>n.Processes.Count>0).ThenBy(n=>n.Name).ToList();
  defaults.Volume=Position(c.Value);defaults.Muted=c.Muted;
  defaults.Routes.Clear();defaults.Extras.Clear();
  if(!string.IsNullOrEmpty(DefaultTarget))defaults.Routes.Add(DefaultTarget);
  defaults.Extras.UnionWith(c.ExtraOutputs);
  defaults.AutoLevel=!c.Include;
  graph.Defaults=defaults;
 }
 void DefaultMeter(){
  defaults.Signal.Level=defaults.Signal.Hold=0;
  foreach(var n in defaults.Members){
   defaults.Signal.Level=Math.Max(defaults.Signal.Level,n.Signal.Level);
   defaults.Signal.Hold=Math.Max(defaults.Signal.Hold,n.Signal.Hold);
  }
 }
 // Apply once to each new audio session, even when the session starts minimized.
 void DefaultLevel(Port n,string key,Volume session){
  if(!defaultsEnabled||(!draft.Defaults.Include&&!draft.DefaultMuteSet)||!Inherits(n))return;
  if(!defaultLevels.Contains(key))WriteDefaultLevel(session);
  currentLevels.Add(key);
 }
 void WriteDefaultLevel(Volume session){
  if(draft.Defaults.Include&&draft.DefaultMuteSet)Audio.Write(session,draft.Defaults);
  else Audio.Adjust(session,draft.Defaults,draft.DefaultMuteSet);
 }
 // A receiver may start listening long after the default send was created.
 HashSet<string> StreamListeners(){
  var listeners=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  try{
   var receiver=Audio.Outputs(1).FirstOrDefault(Routing.Cable);
   if(receiver==null)return null;
   Audio.Visit(receiver.Id,(name,id,v)=>listeners.Add(name),true);
   return listeners;
  }catch(System.Runtime.InteropServices.COMException){return null;}
 }
 void FinishDefaults(){
  defaultLevels=new HashSet<string>(currentLevels);
  currentLevels.Clear();
  var active=new HashSet<int>();
  var c=draft.Defaults;
  string target=DefaultTarget;
  var stream=endpoints.Values.FirstOrDefault(d=>d.Stream&&c.ExtraOutputs.Contains(d.Id));
  var listeners=HasDefaults&&stream!=null?StreamListeners():null;
  foreach(var n in applications.Values){
   if(!HasDefaults||!Inherits(n)){
    if(n.Inherited){
     n.Inherited=false;n.ClearCopies();n.Queued=false;n.Requested=null;
     if(managedRoutes.Remove(n.Name)&&n.Processes.Count>0)SetRoute(n,null);
    }
    continue;
   }
   if(!n.Inherited){n.Queued=false;n.Requested=null;}
   n.Inherited=true;
   // The console session has no app PID. It shares levels, never process routes or copies.
   if(Same(n.Name,"System sounds"))continue;
   if(n.Processes.Count==0){
    if(c.Include)n.Volume=Position(c.Value);
    if(draft.DefaultMuteSet)n.Muted=c.Muted;
   }
   n.IdleTarget=target;
   n.Extras.Clear();
   foreach(string id in c.ExtraOutputs)if(id!=target)n.Extras.Add(id);
   if(stream!=null&&(listeners==null||listeners.Contains(n.Name)))n.Extras.Remove(stream.Id);
   if(c.RouteId==null||n.Processes.Count==0)continue;
   if(n.Processes.Any(pid=>!routedDefaults.Contains(pid))){
    Port dest;
    if(!endpoints.TryGetValue(target,out dest)||dest.Unavailable||dest.Stream){
     n.Requested=target;continue;
    }
    if(!SetRoute(n,c.RouteId==""?null:dest))continue;
    if(c.RouteId=="")managedRoutes.Remove(n.Name);
    else managedRoutes.Add(n.Name);
   }
   active.UnionWith(n.Processes);
  }
  routedDefaults.Clear();routedDefaults.UnionWith(active);
 }
 void ChangeDefaults(bool route){
  dirty=true;defaultsEnabled=true;
  if(!route)defaultLevels.Clear();
  PublishLevels();
  if(route){
   routedDefaults.Clear();
   ScanSessions();
  }else{
   // Use the live session handles during knob drags, without rescanning all devices.
   foreach(var pair in meters){
    Port n;
    if(!applications.TryGetValue(pair.Value,out n)||!Inherits(n))continue;
    try{
     WriteDefaultLevel((Volume)pair.Key);
     if(draft.Defaults.Include)n.Volume=defaults.Volume;
     if(draft.DefaultMuteSet)n.Muted=defaults.Muted;
    }catch(System.Runtime.InteropServices.COMException){defaultLevels.Clear();}
   }
   countdown=0;
  }
  graph.Notify("Defaults updated for "+defaults.Members.Count+" apps. Save to keep this mix.");
 }
 void TurnDefaults(int value,bool mute){
  var c=draft.Defaults;
  if(mute){c.Muted=!c.Muted;draft.DefaultMuteSet=true;}
  else{c.Include=true;defaults.AutoLevel=false;c.Value=Gain(value);}
  defaults.Volume=Position(c.Value);defaults.Muted=c.Muted;
  ChangeDefaults(false);
 }
 void RouteDefaults(Port dest,bool extra){
  var c=draft.Defaults;
  if(dest!=null&&(dest.Virtual||dest.Unavailable))return;
  if(dest!=null&&(dest.Stream||extra)){
   if(dest.Id==DefaultTarget)return;
   if(c.ExtraOutputs.Contains(dest.Id)){
    if(!extra)return;
    c.ExtraOutputs.Remove(dest.Id);
   }else{
    if(dest.Stream&&MessageBox.Show(this,"Send all apps in Defaults, including future apps, to Stream? This may include private audio. Add the receiving app separately first to prevent feedback.","Stream default apps",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
    c.ExtraOutputs.Add(dest.Id);
   }
  }else{
   var system=defaults.Members.Find(n=>Same(n.Name,"System sounds"));
   if(system!=null&&dest!=null&&dest.Id!=consoleId&&!ConnectSystem(system,dest,true))return;
   c.RouteId=dest==null?"":dest.Id;c.ExtraOutputs.Clear();
  }
  ChangeDefaults(true);
 }
 void RemoveDefaultWire(Port dest){
  var c=draft.Defaults;
  if(!c.ExtraOutputs.Remove(dest.Id)){
   if(dest.Id!=DefaultTarget){
    graph.Notify("Expand Defaults to move or mute System sounds.");return;
   }
   var next=Replacement(defaults,dest.Id);
   if(next!=null){c.RouteId=next.Id;c.ExtraOutputs.Remove(next.Id);}
   else if(c.ExtraOutputs.Count>0){graph.Notify("Remove the extra outputs first.");return;}
   else{if(!c.Muted)TurnDefaults(defaults.Volume,true);return;}
  }
  ChangeDefaults(true);
 }
 // Editing a child makes its current mix independent of future Defaults edits.
 void SeparateApp(Port n){
  if(!defaults.Members.Contains(n)||!Inherits(n))return;
  defaults.Members.Remove(n);
  n.Child=false;
  if(!n.Inherited)return;
  var c=GetOrAddChannel(draft,n.Name,Gain(n.Volume),n.Muted);
  c.Include=true;c.Muted=n.Muted;c.Value=Gain(n.Volume);
  c.RouteId=Same(n.Name,"System sounds")?null:draft.Defaults.RouteId??"";
  c.ExtraOutputs=n.Extras.ToList();
  n.Inherited=false;
  routedDefaults.ExceptWith(n.Processes);
  dirty=true;
 }
}
