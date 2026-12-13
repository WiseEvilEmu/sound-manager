using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading;
using System.Diagnostics;
using System.Windows.Forms;
sealed partial class Patchbay {
 public void TestMinus(Port app,Port primary,Port sink,bool click){
  inputs=new System.Collections.Generic.List<Port>();
  apps=new System.Collections.Generic.List<Port>{app};
  outputs=new System.Collections.Generic.List<Port>{primary,sink};
  LayoutNodes();
  int x=(app.Jack.X+sink.Jack.X)/2,y=(app.Jack.Y+sink.Jack.Y)/2;
  OnMouseMove(new MouseEventArgs(MouseButtons.None,0,x,y+30,0));
  if(wireFrom!=null)throw new Exception("Off-wire hover");
  OnMouseMove(new MouseEventArgs(MouseButtons.None,0,x,y,0));
  if(wireFrom!=app||wireTo!=sink)throw new Exception("Wrong wire selected");
  LayoutNodes();
  if(!OverMinus(mouse))throw new Exception("Lost hover on refresh");
  if(click)OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,x,y,0));
 }
 public void TestDrop(Port app,Port sink){
  inputs=new System.Collections.Generic.List<Port>();
  apps=new System.Collections.Generic.List<Port>{app};
  outputs=new System.Collections.Generic.List<Port>{sink};
  LayoutNodes();
  var a=app.Jack;var b=sink.Jack;
  var leftButton=System.Windows.Forms.MouseButtons.Left;
  if(!sink.Stream&&!adding)OnMouseDown(new System.Windows.Forms.MouseEventArgs(leftButton,1,AddButton.Left+5,AddButton.Top+5,0));
  OnMouseDown(new System.Windows.Forms.MouseEventArgs(leftButton,1,a.X,a.Y,0));
  OnMouseUp(new System.Windows.Forms.MouseEventArgs(leftButton,1,b.X,b.Y,0));
 }
}
partial class Mixer {
 public static void TestMirror(int pid,Output dest){
  file=System.IO.Path.GetFullPath("smoke-"+Guid.NewGuid()+".xml");
  using(var m=new Mixer()){
   m.UpdateActivity();
   m.SelectPresetOutput(m.outputs.First(x=>x.Id==Audio.Current(1)));
   var app=m.applications.Values.Single(n=>n.Processes.Contains(pid));
   string original=Audio.Current(1);
   var sink=m.endpoints[dest.Id];
   var mic=new Port{Input=true,Name="Mock input"};
   var other=new Port{Input=true,Name="Other input"};
   mic.Extras.UnionWith(new[]{original,sink.Id});other.Extras.Add(original);
   var group=new Port{Name="Mock group",Group=new SourceGroup(),Members=new System.Collections.Generic.List<Port>{mic,other}};
   m.graph.TestMinus(group,m.endpoints[original],sink,true);
   if(!mic.Extras.SetEquals(new[]{original})||!other.Extras.SetEquals(new[]{original}))throw new Exception("Group removal failed");
   if(!app.Routes.Contains(original))throw new Exception("Missing primary");
   m.graph.TestDrop(app,sink);
   if(sink.Stream){
    m.Connect(app,sink);
    if(app.Feeds.Count!=1||app.Requested!=null||m.outputs.Any(Routing.Cable)||
       m.microphones.Values.Any(x=>x.Name.Contains("VB-Audio Virtual Cable")))throw new Exception("Stream isolation failed");
   }
   var copy=app.Feeds.Values.Single();
   for(int i=0;i<60&&copy.Frames<4096&&copy.Error==null;i++)Thread.Sleep(30);
   Console.WriteLine("Output "+dest.Name+" Ready "+copy.Ready+" Frames "+copy.Frames+" Error "+copy.Error);
   if(copy.Frames<4096||!app.Connected.Contains(original)||!app.Connected.Contains(sink.Id))throw new Exception("Dual routing failed");
   m.ScanSessions();
   if(app.Feeds.Count!=1||!app.Routes.Contains(original)||app.Processes.Contains(m.selfId))throw new Exception("Scan duplicated a feed");
   var saved=m.Snapshot();
   if(!saved.Channels.First(c=>c.Name==app.Name).ExtraOutputs.Contains(sink.Id))throw new Exception("Missing saved mirror");
   m.graph.TestMinus(app,m.endpoints[original],sink,true);
   if(app.Feeds.Count!=0||app.Extras.Count!=0||!app.Routes.Contains(original))throw new Exception("Selective removal failed");
   if(!saved.Channels.First(c=>c.Name==app.Name).ExtraOutputs.Contains(sink.Id))throw new Exception("Snapshot modified");
   m.RecallGraph(saved);
   m.ScanSessions();
   var restored=app.Feeds.Values.Single();
   for(int i=0;i<50&&restored.Frames<1000&&restored.Error==null;i++)Thread.Sleep(20);
   if(!app.Connected.Contains(original)||!app.Connected.Contains(sink.Id))throw new Exception("Recall failed");
   Console.WriteLine("Primary retained, extra removed, saved draft isolated and dual route restored");
   if(Environment.GetEnvironmentVariable("SOUND_PREVIEW")=="1"){
    m.Controls.Remove(m.graph);m.graph.CreateControl();
    m.graph.TestMinus(app,m.endpoints[original],sink,false);
    using(var preview=new System.Drawing.Bitmap(m.graph.Width,m.graph.Height)){
     m.graph.DrawToBitmap(preview,m.graph.ClientRectangle);
     preview.Save("multi-output-preview.png",System.Drawing.Imaging.ImageFormat.Png);
    }
    m.Controls.Add(m.graph);
   }
   saved.Channels.RemoveAll(c=>!Same(c.Name,app.Name));
   saved.InputRoutes.Clear();
   m.WritePresets(new System.Collections.Generic.List<Preset>{saved});
  }
  using(var reopened=new Mixer()){
   reopened.RestoreStartupWires();
   var app=reopened.applications.Values.Single(n=>n.Processes.Contains(pid));
   var feed=app.Feeds.Values.Single();
   for(int i=0;i<60&&feed.Frames<1000&&feed.Error==null;i++)Thread.Sleep(20);
   if(feed.Frames<1000||!app.Connected.Contains(Audio.Current(1))||!app.Connected.Contains(dest.Id))
    throw new Exception("Restart failed to restore live copy: "+feed.Error);
   Console.WriteLine("Restart restored primary and "+dest.Name+" with "+feed.Frames+" silent frames");
  }
  System.IO.File.Delete(file);
 }
}
class MirrorTest {
 static void SilentSource(){
  Client client=Audio.Open<Client>(Audio.Current(1));
  IntPtr format;client.Format(out format);
  try{client.Init(0,0,1200000,0,format,IntPtr.Zero);}finally{Marshal.FreeCoTaskMem(format);}
  object o;Guid iid=typeof(RenderPackets).GUID;client.Service(ref iid,out o);
  var render=(RenderPackets)o;
  client.Start();
  try{
   for(int i=0;i<550;i++){
    int used;client.Padding(out used);
    if(used<1000){
     IntPtr p;render.Buffer(480,out p);render.Release(480,2);
    }
    Thread.Sleep(8);
   }
  }finally{client.Stop();Marshal.ReleaseComObject(o);Marshal.ReleaseComObject(client);}
 }
 [STAThread]static void Main(string[] args){
  System.Windows.Forms.Application.OleRequired();
  if(args.Length!=0){SilentSource();return;}
  var devices=Audio.Outputs();
  var dest=devices.FirstOrDefault(x=>Routing.Stream(x)&&x.Id!=Audio.Current(1))??
   devices.First(x=>!Routing.Virtual(x)&&x.Id!=Audio.Current(1));
  var start=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,"source"){UseShellExecute=false,CreateNoWindow=true};
  using(var child=Process.Start(start)){
   Thread.Sleep(400);
   Mixer.TestMirror(child.Id,dest);
   child.WaitForExit();
  }
 }
}
