using System;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
sealed partial class Patchbay {
 public string Message{get{return notice;}}
 internal void ExerciseDrag(Port app,Port destination){
  inputs=new System.Collections.Generic.List<Port>();
  apps=new System.Collections.Generic.List<Port>{app};
  outputs=new System.Collections.Generic.List<Port>{destination};
  LayoutNodes();
  var a=app.Jack;var b=destination.Jack;
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,a.X,a.Y,0));
  OnMouseMove(new MouseEventArgs(MouseButtons.Left,0,b.X,b.Y,0));
  OnMouseUp(new MouseEventArgs(MouseButtons.Left,1,b.X,b.Y,0));
 }
 internal void ExerciseReset(Port n){
  OnMouseDown(new MouseEventArgs(MouseButtons.Right,1,n.Jack.X,n.Jack.Y,0));
 }
}
partial class Mixer {
 public static void TestSlider(){
  file=Guid.NewGuid()+".xml";
  string id=Audio.Current(1);
  var client=Audio.Open<Client>(id);
  IntPtr format;client.Format(out format);
  try{client.Init(0,0,2000000,0,format,IntPtr.Zero);}
  finally{Marshal.FreeCoTaskMem(format);}
  client.Start();
  try{
   using(var m=new Mixer()){
    m.selfId=-1; // The silent test session belongs to this process.
    string name=Process.GetCurrentProcess().ProcessName;
    if(name!="SliderTest")throw new Exception("Use SliderTest.exe");
    m.SelectPresetOutput(m.outputs.First(d=>d.Id!=id));
    GetOrAddChannel(m.draft,name,70,false);m.UpdateActivity();
    var app=m.applications[name];
    var meter=m.meters.Single(p=>p.Value==name).Key;
    var v=(Volume)meter;
    var before=Audio.Read(v);
    try{
     // Isolate the real Windows session under test from every other process.
     using(var isolated=new Mixer()){
      var test=isolated.AppNode(name);
      isolated.defaultsEnabled=true;
      isolated.meters.Add(meter,name);
      try{
       isolated.TurnDefaults(30,false);
       if(Math.Abs(Audio.Read(v).Value-9)>0.001)throw new Exception("Live default volume");
       isolated.TurnDefaults(30,true);
       if(!Audio.Read(v).Muted)throw new Exception("Live default mute");
       // Model notification audio using only this silent test process's session.
       Audio.Write(v,before);
       isolated.GraphSession("System sounds",id,"notification",v);
       var system=isolated.AppNode("System sounds");
       if(system.Volume!=30||!system.Muted||system.Processes.Count!=0)throw new Exception("Notification level inheritance");
       isolated.FinishDefaults();isolated.ArrangeGroups();
       isolated.SeparateApp(system);
       if(isolated.Inherits(system)||isolated.draft.Channels.Single(c=>c.Name==system.Name).RouteId!=null)
        throw new Exception("Notification override created a process route");
       Console.WriteLine("System sounds inherited volume and mute on a silent substitute session");
       Audio.Write(v,before);
       isolated.DefaultLevel(test,"new-session",v);
       if(!Audio.Read(v).Muted||Math.Abs(Audio.Read(v).Value-9)>0.001)throw new Exception("Late default session");
       isolated.FinishDefaults();
       isolated.ArrangeGroups();
       isolated.SeparateApp(test);
       isolated.TurnDefaults(60,false);
       if(isolated.Inherits(test)||Math.Abs(Audio.Read(v).Value-9)>0.001)throw new Exception("Individual override");
      }finally{isolated.meters.Remove(meter);}
     }
     Audio.Write(v,before);
     Console.WriteLine("Defaults live volume, mute, late session and individual overrides OK");
     foreach(int position in new[]{0,1,2,3,5,10,50,100,1}){
      m.Turn(app,position,false);
      var read=Audio.Read(v);
      if(Math.Abs(read.Value-position*position/100f)>0.00005f||read.Muted!=before.Muted)throw new Exception("Volume mismatch "+m.status);
      Console.WriteLine(position+"% knob -> "+read.Value+"% gain");
     }
     m.Turn(app,app.Volume,true);
     if(Audio.Read(v).Muted==before.Muted||Math.Abs(Audio.Read(v).Value-0.01f)>0.00005f)throw new Exception("Mute mismatch "+m.status);
     Console.WriteLine("Silent session verified via Windows: volume "+Audio.Read(v).Value+" muted "+Audio.Read(v).Muted+" across output selection");
     if(!app.Routes.Contains(id))throw new Exception("Graph missing active route");
     m.Turn(app,25,false);
     if(Math.Abs(Audio.Read(v).Value-6.25)>0.01)throw new Exception("Knob failed");
     if(Audio.Read(v).Muted){app.Muted=true;m.Turn(app,25,true);}
     m.RemoveWire(app,m.endpoints[id]);
     if(!Audio.Read(v).Muted||app.Connected.Any())throw new Exception("Last output disconnect failed");
     m.Turn(app,25,true);
     if(!Audio.Read(v).Muted||app.Assigned.Any())throw new Exception("Mute button reconnected an unwired app");
     Audio.Adjust(v,new Level{Muted=false},true);
     m.GraphSession(name,id,"reopened",v);
     if(!Audio.Read(v).Muted||app.Assigned.Any())throw new Exception("Playing session bypassed disconnect");
     m.Connect(app,m.endpoints[id]);
     if(Audio.Read(v).Muted||!app.Assigned.Contains(id))throw new Exception("Explicit reconnect failed");
     Console.WriteLine("Last-wire mute, external unmute protection and explicit reconnect OK");
    }finally{Audio.Write(v,before);}
    int pid=Process.GetCurrentProcess().Id;
    var dest=m.endpoints.Values.First(x=>!x.Stream&&!x.Virtual&&x.Id!=id);
    var node=m.applications[name];
    using(var policy=new AppPolicy()){
     // A running copy of Sound Manager can pin this disposable test executable.
     if(Enumerable.Range(0,3).Any(r=>policy.Read(pid,r)!=""))policy.Route(new[]{pid},null);
     try{
      using(var isolated=new Mixer()){
       isolated.defaultsEnabled=true;
       isolated.endpoints.Add(dest.Id,dest);
       isolated.draft.Defaults.RouteId=dest.Id;
       isolated.FinishDefaults();
       var late=isolated.AppNode(name);late.Processes.Add(pid);
       isolated.FinishDefaults();
       if(!policy.Read(pid,1).Contains(dest.Id))throw new Exception("Late default route failed");
       policy.Route(new[]{pid},null);
       Console.WriteLine("Silent app inherited Defaults playback assignment");
      }
      node.Extras.Add(dest.Id);
      m.RemoveWire(node,m.endpoints[id]);
      if(node.Extras.Any()||!policy.Read(pid,1).Contains(dest.Id))throw new Exception("Promotion failed");
      m.RemoveWire(node,dest);
      if(node.Assigned.Any()||!node.Detached||!Audio.Read(v).Muted)
       throw new Exception("Removing pending wire revived the previous output");
      m.graph.ExerciseDrag(node,dest);
      if(!node.Assigned.SequenceEqual(new[]{dest.Id})||m.countdown!=0)throw new Exception("Route did not update on drop");
      node.CheckAfter=DateTime.UtcNow.AddSeconds(-1);
      if(!node.NeedsRestart||!node.Connected.Contains(id))throw new Exception("Old session not flagged");
      for(int role=0;role<3;role++)if(!policy.Read(pid,role).Contains(dest.Id))throw new Exception("Assignment failed "+m.graph.Message);
      Console.WriteLine("Silent app dragged to "+dest.Name);
      m.graph.ExerciseReset(node);
      if(Enumerable.Range(0,3).Any(r=>policy.Read(pid,r)!=""))throw new Exception("Right-click reset failed");
      client.Stop();
      try{
       m.ScanSessions();
       if(node.Processes.Count!=0)throw new Exception("Paused session still active");
       m.graph.ExerciseDrag(node,dest);
       if(node.Queued||!policy.Read(pid,1).Contains(dest.Id))throw new Exception("Paused route delayed");
       Console.WriteLine("Paused app assigned immediately");
      }finally{client.Start();}
     }finally{policy.Route(new[]{pid},null);}
     if(Enumerable.Range(0,3).Any(r=>policy.Read(pid,r)!=""))throw new Exception("Reset failed");
     Console.WriteLine("Windows default restored for test app");
    }
   }
  }finally{client.Stop();Marshal.ReleaseComObject(client);}
 }
}
class SliderTest {
 [STAThread]static void Main(){Application.EnableVisualStyles();Mixer.TestSlider();}
}
