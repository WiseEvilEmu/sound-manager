using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Forms;

sealed partial class Port {
 public bool Detached;
 // Routes comes from actual Windows playback sessions. Keep it independent
 // from the render clients owned by Sound Manager.
 public readonly HashSet<string> Extras=new HashSet<string>();
 public readonly Dictionary<string,InputMonitor> Feeds=new Dictionary<string,InputMonitor>();
 public IEnumerable<string> Connected{
  get{return Detached?Enumerable.Empty<string>():Routes.Union(Feeds.Values.Where(f=>f.Ready&&f.Frames>0).Select(f=>f.Destination));}
 }
 // Wires show the chosen mix. Connected remains the observed audio state.
 public IEnumerable<string> Assigned{
  get{
   if(Detached)return Enumerable.Empty<string>();
   if(Members!=null)return Members.SelectMany(m=>m.Assigned).Distinct();
   return (Requested==null?Routes.AsEnumerable():new[]{Requested}).Union(Extras);
  }
 }
 public bool NeedsRestart{
  get{return Members!=null?Members.Any(m=>m.NeedsRestart):
   Requested!=null&&Routes.Any(id=>id!=Requested)&&DateTime.UtcNow>=CheckAfter;}
 }
 public DateTime CheckAfter;
 public void StopCopy(string id){
  Extras.Remove(id);
  foreach(var pair in Feeds.Where(x=>x.Value.Destination==id).ToList()){
   pair.Value.Dispose();Feeds.Remove(pair.Key);
  }
 }
 public void ClearCopies(){
  foreach(var feed in Feeds.Values)feed.Dispose();
  Feeds.Clear();Extras.Clear();
 }
}
partial class Mixer {
 Port Replacement(Port n,string id){
  // Keep an existing assignment first, then promote a remaining mirror.
  return new[]{n.Requested}.Concat(n.Routes).Concat(n.Extras)
   .Where(x=>x!=null&&x!=id&&endpoints.ContainsKey(x))
   .Select(x=>endpoints[x]).FirstOrDefault(x=>!x.Unavailable&&!x.Virtual&&!x.Stream);
 }
 bool WillMute(Port node,Port dest){
  return (node.Members??new List<Port>{node}).Any(n=>!n.Input&&!n.Muted&&
   n.Routes.Contains(dest.Id)&&Replacement(n,dest.Id)==null);
 }
 void RemoveWire(Port node,Port dest){
  string id=dest.Id;
  var members=node.Members??new List<Port>{node};
  if(members.Any(n=>!n.Input&&n.Routes.Contains(id)&&Replacement(n,id)==null&&
    n.Extras.Any(extra=>extra!=id&&endpoints.ContainsKey(extra)&&endpoints[extra].Stream))){
   graph.Notify("Stream copies an app's playback. Keep one playback output or disconnect Stream first.");return;
  }
  int muted=0,failed=0;
  bool moving=false;
  foreach(var n in members){
   if(!n.Assigned.Contains(id))continue;
   if(n.Input){n.StopCopy(id);continue;}
   if(!n.Routes.Contains(id)&&n.Requested!=id){
    n.StopCopy(id);StoreCopies(n);continue;
   }
   var next=Replacement(n,id);
   if(next==null&&n.Routes.Contains(id)){
    // Windows requires a playback device. Keep the assignment for unmute.
    if(!SetAppLevel(n,n.Volume,true,true)){failed++;continue;}
    n.Detached=true;n.Queued=false;n.Requested=null;
    n.StopCopy(id);StoreCopies(n);muted++;
    continue;
   }
   if(!SetRoute(n,next)){failed++;continue;}
   n.StopCopy(id);
   if(next!=null)n.StopCopy(next.Id);
   RecordRoute(n,next);StoreCopies(n);
   moving|=n.Routes.Contains(id);
  }
  if(node.Group!=null)Summarize(node);
  graph.Notify(failed>0?"Could not remove every connection. Check the Windows mixer.":
   node.Name+"   /   "+dest.Name+(moving?"   ·   Playback reassigned.":" removed.")+
   (muted>0?"   ·   Last output muted. Unmute to restore.":""));
 }
 void StartInput(Port n,Port sink){
  if(n.Extras.Contains(sink.Id))return;
  if(n.Feeds.Count==0){n.Volume=Position(3);n.Muted=false;}
  n.Extras.Add(sink.Id);
  n.Feeds.Add(sink.Id,new InputMonitor(n.Id,sink.Id,0,MonitorGain(n)));
 }
 void StoreCopies(Port n){
  var c=draft.Channels.Find(x=>Same(x.Name,n.Name));
  if(c==null){
   Add(n.Name,Gain(n.Volume),n.Muted,false);
   c=draft.Channels.Find(x=>Same(x.Name,n.Name));
  }
  // Preserve a live primary that differs from the preset default on recall.
  if(n.Extras.Count>0&&c.RouteId==null&&n.Routes.Count==1){
   string primary=n.Routes.First();
   if(primary!=draft.DeviceId&&endpoints.ContainsKey(primary))c.RouteId=primary;
  }
  c.ExtraOutputs=n.Extras.ToList();
  dirty=true;
 }
 void StreamSetup(){
  RefreshDevices();ScanSessions();
  var stream=endpoints.Values.FirstOrDefault(d=>d.Stream&&!d.Unavailable);
  var receiver=Audio.Outputs(1).FirstOrDefault(d=>Routing.Cable(d));
  if(stream==null||receiver==null){
   if(MessageBox.Show(this,"A complete VB-CABLE pair was not detected. Install VB-CABLE, restart Windows if needed, then click Refresh.\n\nOpen the official VB-Audio download page?","Stream output",MessageBoxButtons.YesNo,MessageBoxIcon.Information)==DialogResult.Yes)
    System.Diagnostics.Process.Start("https://vb-audio.com/Cable/");
   return;
  }
  graph.RevealOutput(stream);
  MessageBox.Show(this,"Drag apps or inputs onto Stream to copy their audio while keeping your normal playback.\n\nSelect this recording input in OBS or Discord\n"+receiver.Name+"\n\nKeep Sound Manager running. Avoid sending the receiving app back to the stream.","Stream output",MessageBoxButtons.OK,MessageBoxIcon.Information);
 }
 void ToggleCopy(Port node,Port dest,bool toggle=true){
  if(dest==null||!dest.Output||dest.Virtual||dest.Unavailable){graph.Notify("Choose a connected physical output.");return;}
  var members=(node.Members??new List<Port>{node})
   .Where(n=>!n.Unavailable&&!Same(n.Name,"System sounds")).ToList();
  if(members.Count==0){graph.Notify("No eligible sources. System sounds cannot be copied.");return;}
  bool remove=members.Any(n=>n.Extras.Contains(dest.Id))&&members.All(n=>n.Extras.Contains(dest.Id)||n.Routes.Contains(dest.Id)||n.Requested==dest.Id);
  if(remove&&!toggle){graph.Notify("Already connected to Stream. Hover over the wire and click − to disconnect.");return;}
  if(dest.Stream&&!remove){
   var receiver=Audio.Outputs(1).FirstOrDefault(Routing.Cable);
   if(receiver==null){graph.Notify("CABLE Output is unavailable. Check Stream setup.");return;}
   var listeners=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
   Audio.Visit(receiver.Id,(name,id,v)=>listeners.Add(name),true);
   var loops=members.Where(n=>!n.Input&&!n.Extras.Contains(dest.Id)&&listeners.Contains(n.Name)).Select(n=>n.Name).ToList();
   if(loops.Count>0&&MessageBox.Show(this,string.Join(", ",loops)+" is already listening to CABLE Output. Sending it back into Stream can cause echo or feedback. Continue?",
      "Check stream routing",MessageBoxButtons.YesNo,MessageBoxIcon.Warning,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
  }
  var opening=members.Where(n=>n.Input&&!n.Extras.Contains(dest.Id)).ToList();
  if(!remove&&opening.Count!=0){
   string msg=(dest.Stream?"Send these inputs to apps listening to CABLE Output?":"Monitor these inputs on "+dest.Name+" as well?")+"\n\n"+string.Join("\n",opening.Select(n=>n.Name))+
    "\n\nExisting monitor levels are shared across devices.";
   if(MessageBox.Show(this,msg,"Add monitor output",MessageBoxButtons.OKCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.OK)return;
  }
  int changed=0;
  foreach(var n in members){
   if(remove){
    if(!n.Extras.Contains(dest.Id))continue;
    n.StopCopy(dest.Id);
   }else{
    if(n.Detached&&!dest.Stream){
     if(SetRoute(n,dest)){RecordRoute(n,dest);changed++;}
     continue;
    }
    if(n.Detached||n.Extras.Contains(dest.Id)||n.Routes.Contains(dest.Id)||n.Requested==dest.Id)continue;
    if(n.Input)StartInput(n,dest);
    else{
     n.Extras.Add(dest.Id);
     ReconcileCopies(n);
    }
   }
   if(!n.Input)StoreCopies(n);
   changed++;
  }
  if(node.Group!=null)Summarize(node);
  graph.Notify(changed==0&&dest.Stream?"Connect an app to a playback output first, then copy it to Stream.":
   changed==0?"Already the primary output. Drag normally to replace it.":
   (remove?"Removed ":"Added ")+dest.Name+" for "+node.Name+(remove?".":"  ·  Shift-drag again to remove."));
  graph.Invalidate();
 }
 void ReconcileCopies(Port n){
  // A session may have moved or restarted. Never echo onto its own device.
  if(n.Feeds.Count==0&&n.Extras.Count==0)return;
  var wanted=new Dictionary<string,int>();
  foreach(string dest in n.Extras){
   if(!endpoints.ContainsKey(dest)||n.Routes.Contains(dest)||n.Requested==dest)continue;
   foreach(int pid in n.Processes){
    if(pid==selfId||pid<=0)continue;
    wanted[dest+"|"+pid]=pid;
   }
  }
  foreach(var key in n.Feeds.Keys.Except(wanted.Keys).ToList()){
   n.Feeds[key].Dispose();n.Feeds.Remove(key);
  }
  foreach(var pair in wanted){
   if(n.Feeds.ContainsKey(pair.Key))continue;
   string id=pair.Key.Split('|')[0];
   n.Feeds.Add(pair.Key,new InputMonitor(null,id,pair.Value,n.Muted?0:1));
  }
 }
 void UpdateCopies(){
  foreach(var n in applications.Values.Concat(microphones.Values)){
   if(n.Feeds.Count==0)continue;
   float peak=0;
   foreach(var feed in n.Feeds.Values.ToList()){
    if(feed.Error!=null||!endpoints.ContainsKey(feed.Destination)){
     string error=feed.Error??"Output disconnected";
     n.StopCopy(feed.Destination);
     graph.Notify(n.Name+"   /   Output stopped. "+error);continue;
    }
    if(n.Input)peak=Math.Max(peak,Math.Max(feed.Left,feed.Right));
    else feed.Gain=n.Muted?0:1;
   }
   if(n.Input)n.InputPeak(peak);
  }
 }
}
