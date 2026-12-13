using System;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
sealed partial class Patchbay {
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
    m.target.SelectedItem=m.target.Items.Cast<Output>().First(d=>d.Id!=id);
    m.Add(name,70,false,false);m.DrawRows();m.UpdateActivity();
    var row=m.rows.Controls[m.rows.Controls.Count-1];
    var slider=row.Controls.OfType<TrackBar>().Single();
    var mute=row.Controls.OfType<CheckBox>().Single(x=>x.Text=="Mute");
    var meter=m.meters.Single(p=>p.Value==name).Key;
    var v=(Volume)meter;
    var before=Audio.Read(v);
    try{
     foreach(int position in new[]{0,1,2,3,5,10,50,100,1}){
      slider.Value=position;
      var read=Audio.Read(v);
      if(Math.Abs(read.Value-position*position/100f)>0.00005f||read.Muted!=before.Muted)throw new Exception("Volume mismatch "+m.status.Text);
      Console.WriteLine(position+"% slider -> "+read.Value+"% gain");
     }
     mute.Checked=!before.Muted;
     if(Audio.Read(v).Muted==before.Muted||Math.Abs(Audio.Read(v).Value-0.01f)>0.00005f)throw new Exception("Mute mismatch "+m.status.Text);
     Console.WriteLine("Silent session verified via Windows: volume "+Audio.Read(v).Value+" muted "+Audio.Read(v).Muted+" across output selection");
     var app=m.applications[name];
     if(!app.Routes.Contains(id))throw new Exception("Graph missing active route");
     m.Turn(app,25,false);
     if(Math.Abs(Audio.Read(v).Value-6.25)>0.01)throw new Exception("Knob failed");
     if(Audio.Read(v).Muted){app.Muted=true;m.Turn(app,25,true);}
     m.RemoveWire(app,m.endpoints[id]);
     if(!Audio.Read(v).Muted||app.Connected.Any())throw new Exception("Last output disconnect failed");
     m.Turn(app,25,true);
     if(Audio.Read(v).Muted||!app.Connected.Contains(id))throw new Exception("Wire restore failed");
    }finally{Audio.Write(v,before);}
    int pid=Process.GetCurrentProcess().Id;
    var dest=m.endpoints.Values.First(x=>!x.Virtual&&x.Id!=id);
    var node=m.applications[name];
    using(var policy=new AppPolicy()){
     if(Enumerable.Range(0,3).Any(r=>policy.Read(pid,r)!=""))throw new Exception("Test process already pinned");
     try{
      node.Extras.Add(dest.Id);
      m.RemoveWire(node,m.endpoints[id]);
      if(node.Extras.Any()||!policy.Read(pid,1).Contains(dest.Id))throw new Exception("Promotion failed");
      m.RemoveWire(node,dest);
      if(!policy.Read(pid,1).Contains(id))throw new Exception("Pending removal failed");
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
