using System.Linq;
using System;
using System.Drawing;
using System.Windows.Forms;
using System.Collections.Generic;
using System.Runtime.InteropServices;

[ComImport,Guid("C02216F6-8C67-4B5B-9D00-D008E73E0064"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface PeakMeter {void Peak(out float value);}
[ComImport,Guid("1CB9AD4C-DBFA-4c32-B178-C2F568A703B2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Client {
 void Init(int mode,int flags,long duration,long period,IntPtr format,IntPtr session);
 void Size(out int frames);void Latency();void Padding(out int frames);void Supported();void Format(out IntPtr format);
 void Period();void Start();void Stop();void Reset();void Event();
 void Service(ref Guid guid,[MarshalAs(UnmanagedType.IUnknown)]out object service);
}
[ComImport,Guid("C8ADBD64-E71E-48a0-A4DE-185C395CD317"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Packets {
 void Buffer(out IntPtr data,out int frames,out int flags,IntPtr pos,IntPtr time);
 void Release(int frames);
 void Next(out int frames);
}
partial class Audio {
 public static T Open<T>(string id){
  Device d;devices.Find(id,out d);
  try{
   object o;Guid g=typeof(T).GUID;d.Activate(ref g,23,IntPtr.Zero,out o);
   return (T)o;
  }finally{Marshal.ReleaseComObject(d);}
 }
}
sealed class WaveReader:IDisposable {
 Client client;
 Packets packets;
 int bytes,channels;
 bool floating,started;
 byte[] data=new byte[0];
 public WaveReader(string id){
  try{
   client=Audio.Open<Client>(id);
   IntPtr fmt;client.Format(out fmt);
   try{
    int tag=(ushort)Marshal.ReadInt16(fmt);
    channels=Marshal.ReadInt16(fmt,2);
    bytes=Marshal.ReadInt16(fmt,14)/8;
    if(tag==65534 && Marshal.ReadInt16(fmt,16)>=22)tag=Marshal.ReadInt32(fmt,24);
    floating=tag==3;
    if(channels<1||Marshal.ReadInt16(fmt,12)!=channels*bytes||
       !(floating&&bytes==4||tag==1&&bytes>=2&&bytes<=4))throw new NotSupportedException("Unsupported device format");
    client.Init(0,0,2000000,0,fmt,IntPtr.Zero);
   }finally{Marshal.FreeCoTaskMem(fmt);}
   var g=typeof(Packets).GUID;object o;client.Service(ref g,out o);packets=(Packets)o;
   client.Start();started=true;
  }catch{Dispose();throw;}
 }
 public float Read(TraceView view=null){
  float low=0,high=0;
  int frames,flags;IntPtr ptr;
  for(int i=0;i<32;i++){
   packets.Next(out frames);if(frames==0)break;
   packets.Buffer(out ptr,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
   try{
    if((flags&2)!=0)continue;
    int count=checked(frames*channels*bytes);
    if(data.Length<count)data=new byte[count];
    Marshal.Copy(ptr,data,0,count);
    for(int j=0;j<count;j+=bytes){
     float sample=floating?BitConverter.ToSingle(data,j):
      bytes==2?BitConverter.ToInt16(data,j)/32768f:
      bytes==4?BitConverter.ToInt32(data,j)/2147483648f:
      ((data[j]<<8)|(data[j+1]<<16)|(data[j+2]<<24))/2147483648f;
     if(sample<low)low=sample;
     if(sample>high)high=sample;
    }
   }finally{packets.Release(frames);}
  }
  if(view!=null)view.Push(low,high);
  return Math.Max(-low,high);
 }
 public void Dispose(){
  if(started)try{client.Stop();}catch(COMException){}
  started=false;
  if(packets!=null)Marshal.ReleaseComObject(packets);
  if(client!=null)Marshal.ReleaseComObject(client);
  packets=null;client=null;Array.Clear(data,0,data.Length);
 }
}
sealed class TraceView:System.Windows.Forms.Control {
 readonly float[] lo=new float[120],hi=new float[120];
 int cursor;
 string message;
 public TraceView(){DoubleBuffered=true;BackColor=Color.FromArgb(18,37,51);}
 public void Clear(string msg){
  Array.Clear(lo,0,lo.Length);Array.Clear(hi,0,hi.Length);message=msg;Invalidate();
 }
 public void Push(float min,float max){
  message=null;lo[cursor]=min;hi[cursor]=max;cursor=(cursor+1)%lo.Length;Invalidate();
 }
 static float Amplitude(float value){return Math.Sign(value)*(float)Math.Sqrt(Math.Min(1,Math.Abs(value)));}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;int mid=Height/2;
  if(message!=null){TextRenderer.DrawText(g,message,Font,ClientRectangle,Color.LightGray,TextFormatFlags.VerticalCenter|TextFormatFlags.HorizontalCenter);return;}
  using(var pen=new Pen(Color.FromArgb(58,87,99)))g.DrawLine(pen,0,mid,Width,mid);
  for(int i=0;i<lo.Length;i++){
   int j=(i+cursor)%lo.Length;
   if(hi[j]==0&&lo[j]==0)continue;
   int top=mid-(int)Math.Ceiling(Amplitude(hi[j])*mid);
   int bottom=mid-(int)Math.Floor(Amplitude(lo[j])*mid);
   var brush=Math.Max(hi[j],-lo[j])>=0.98f?Brushes.Orange:Brushes.Turquoise;
   g.FillRectangle(brush,i*Width/lo.Length,top,Math.Max(1,Width/lo.Length),Math.Max(1,bottom-top));
  }
 }
}
sealed class InputStrip:Panel {
 PeakMeter meter;
 WaveReader reader;
 TraceView wave=new TraceView();
 CheckBox enable=new CheckBox();
 string id;
 public InputStrip(Output device){
  id=device.Id;Size=new Size(298,86);
  var label=new Label{Text=device.Name,AutoEllipsis=true,Bounds=new Rectangle(0,0,298,23)};
  wave.Bounds=new Rectangle(0,25,298,33);
  enable.Text="Show detailed waveform";enable.Bounds=new Rectangle(0,58,298,25);
  Controls.AddRange(new System.Windows.Forms.Control[]{label,wave,enable});
  try{meter=Audio.Open<PeakMeter>(id);}catch(Exception){wave.Clear("Meter unavailable");}
  enable.CheckedChanged+=(s,e)=>{
   if(reader!=null){reader.Dispose();reader=null;}
   wave.Clear(null);
   if(enable.Checked){
    try{reader=new WaveReader(id);}
    catch(Exception ex){enable.Checked=false;MessageBox.Show("Cannot open "+device.Name+". "+ex.Message,"Input activity");}
   }
  };
 }
 public void CheckMeter(){float peak;if(meter==null)throw new Exception("Meter unavailable");meter.Peak(out peak);}
 public void Tick(){
  try{
   if(reader!=null)reader.Read(wave);
   else if(meter!=null){float p;meter.Peak(out p);wave.Push(-p,p);}
   else wave.Clear("Meter unavailable");
  }catch(Exception){
   enable.Checked=false;enable.Enabled=false;
   if(meter!=null)Marshal.ReleaseComObject(meter);
   meter=null;wave.Clear("Disconnected");
  }
 }
 protected override void Dispose(bool disposing){
  if(disposing){
   if(reader!=null)reader.Dispose();
   if(meter!=null)Marshal.ReleaseComObject(meter);
   reader=null;meter=null;
  }
  base.Dispose(disposing);
 }
}
partial class Mixer {
 TraceView masterTrace=new TraceView();
 partial void AddMasterMeter(Panel panel){Place(masterTrace,165,6,119,30,panel);}
 partial void ResetMasterMeter(){masterTrace.Clear(null);}
 Panel inputs=new Panel();
 Timer pulse=new Timer{Interval=40};
 Dictionary<TraceView,string> traces=new Dictionary<TraceView,string>();
 Dictionary<PeakMeter,string> meters=new Dictionary<PeakMeter,string>();
 Panel playback=new Panel();
 Label description;
 Dictionary<string,TraceView> routes=new Dictionary<string,TraceView>();
 Dictionary<PeakMeter,string> sources=new Dictionary<PeakMeter,string>();

 int failures;
 CheckBox releasePins=new CheckBox();
 HashSet<string> elsewhere=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 string routeError;
 partial void PrepareRoutes(Preset preset){
  routeError=null;elsewhere.Clear();countdown=0;
  if(!releasePins.Checked)return;
  releasePins.Checked=false;
  var names=preset.Channels.Where(c=>c.Include).Select(c=>c.Name).ToArray();
  if(names.Length==0){routeError="No apps checked. Check app rows to move them from Elgato.";return;}
  try{AppRoutes.ReleasePins(names);}
  catch(Exception ex){routeError="App routing failed. "+ex.Message;}
 }
 partial void ReportRoutes(){
  if(routeError!=null)status.Text=routeError;
  else if(elsewhere.Count>0)status.Text="Other outputs still in use by "+string.Join(", ",elsewhere)+". Check Windows mixer and Wave Link.";
 }
 int countdown;
 partial void AddTrace(Panel row,string name){
  var view=Place(new TraceView(),192,10,104,30,row);
  traces.Add(view,name);
  view.Disposed+=(s,e)=>traces.Remove(view);
 }
 DateTime lastScan;
 partial void VisitPlaying(string name,Action<Volume> change){
  if(!meters.Values.Any(x=>Same(name,x))&&(DateTime.UtcNow-lastScan).TotalMilliseconds>250)ScanSessions();
  foreach(var pair in meters){
   if(!Same(name,pair.Value))continue;
   try{
    int state;((Control)pair.Key).State(out state);
    if(state==1)change((Volume)pair.Key);
   }catch(COMException){countdown=0;}
  }
 }
 void ClearMeters(){
  foreach(var m in meters.Keys)Marshal.ReleaseComObject(m);
  meters.Clear();
  foreach(var m in sources.Keys)Marshal.ReleaseComObject(m);
  sources.Clear();
 }
 void ScanSessions(){
  lastScan=DateTime.UtcNow;
  ClearMeters();failures=0;
  elsewhere.Clear();
  var levels=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  var labels=new Dictionary<string,string>();
  var active=new HashSet<string>();
  var devices=Audio.Outputs();
  BeginGraphScan(devices.Where(d=>!Routing.Virtual(d)).ToList());
  foreach(var d in devices){
   string key=d.Id;
   if(!Routing.Virtual(d)){
    labels[key]=d.Name;
    try{sources.Add(Audio.Open<PeakMeter>(key),key);}
    catch(Exception){failures++;}
   }
   var apps=new HashSet<string>();
   try{
    Audio.Visit(key,(name,id,v)=>{
     if(Same(name,"System sounds")){
      if(key!=consoleId)return;
      int state;((Control)v).State(out state);
      if(state==1)apps.Add(name);
     }else apps.Add(name);
     GraphSession(name,key,v);
     Action<Level> show;
     if(rowLevels.TryGetValue(name,out show)&&levels.Add(name))show(Audio.Read(v));
     if(running!=null&&key!=running.DeviceId&&!name.StartsWith("Elgato.",StringComparison.OrdinalIgnoreCase)&&
        (Routing.Virtual(d)||running.Channels.Exists(c=>Same(name,c.Name))))elsewhere.Add(name);
     if(!(v is PeakMeter))return;
     var ptr=Marshal.GetIUnknownForObject(v);
     try{
      var meter=(PeakMeter)Marshal.GetUniqueObjectForIUnknown(ptr);
      meters.Add(meter,name);
     }finally{Marshal.Release(ptr);}
    },true,key==consoleId);
   }catch(Exception){failures++;}
   if(apps.Count>0&&labels.ContainsKey(key)){
    active.Add(key);
    labels[key]+="  ·  "+string.Join(", ",apps);
   }
  }
  foreach(var key in routes.Keys.Except(labels.Keys).ToList()){
   routes[key].Parent.Dispose();routes.Remove(key);
  }
  playback.SuspendLayout();
  int y=0;
  foreach(var key in labels.Keys.OrderByDescending(k=>active.Contains(k)).ThenBy(k=>labels[k])){
   TraceView view;
   if(!routes.TryGetValue(key,out view)){
    var row=Place(new Panel(),0,y,298,61,playback);
    Caption("",0,0,297,25,9,true,row);
    view=Place(new TraceView(),0,26,296,28,row);
    routes.Add(key,view);
   }
   view.Parent.Top=y+playback.AutoScrollPosition.Y;
   view.Parent.Controls[0].Text=labels[key];
   view.Parent.Controls[0].ForeColor=active.Contains(key)?accent:ink;
   if(!sources.ContainsValue(key))view.Clear("Unavailable");
   y+=61;
  }
  playback.ResumeLayout();
  FinishGraphScan();
 }
 void UpdateActivity(){
  ReadLiveMeters();
  foreach(var item in inputs.Controls)if(item is InputStrip)((InputStrip)item).Tick();
  if(WindowState==FormWindowState.Minimized&&!applications.Values.Any(n=>n.Queued||n.Extras.Count>0)&&!microphones.Values.Any(n=>n.Monitor!=null))return;
  if(--countdown<=0){
   countdown=applications.Values.Any(n=>n.Queued)?10:40;
   try{ScanSessions();}catch(Exception){failures++;}
  }
  var sounding=new HashSet<string>();
  foreach(var pair in sources){
   TraceView view;if(!routes.TryGetValue(pair.Value,out view))continue;
   try{
    float p;pair.Key.Peak(out p);
    if(float.IsNaN(p))continue;
    view.Push(-p,p);
    Port sink;if(endpoints.TryGetValue(pair.Value,out sink))sink.Signal.Feed(p);
    var selected=target.SelectedItem as Output;
    if(selected!=null&&pair.Value==selected.Id)masterTrace.Push(-p,p);
    if(p>0.00001f)sounding.Add(pair.Value);
   }catch(COMException){view.Clear("Unavailable");}
  }
  var peaks=new Dictionary<string,float>(StringComparer.OrdinalIgnoreCase);
  foreach(var pair in meters){
   try{
    float p,old;pair.Key.Peak(out p);peaks.TryGetValue(pair.Value,out old);
    if(!float.IsNaN(p))peaks[pair.Value]=Math.Max(old,p);
   }catch(COMException){}
  }
  GraphTick(peaks);
  foreach(var pair in traces){
   float p;
   if(peaks.TryGetValue(pair.Value,out p))pair.Key.Push(-p,p);
   else pair.Key.Clear("Idle");
  }
  if(playback.Visible)description.Text="Signal on "+sounding.Count+" of "+routes.Count+" outputs. "+(failures>0?"Some meters unavailable.":"Green labels show open streams, which can be silent.");
 }
 partial void RefreshInputs(){
  countdown=0;
  while(inputs.Controls.Count>0)inputs.Controls[0].Dispose();
  try{
   int y=0;
   GraphInputs();
   foreach(var device in Audio.Outputs(1).OrderBy(d=>d.Name.Contains("Elgato Virtual Audio"))){
    Place(new InputStrip(device),0,y,298,86,inputs);y+=94;
   }
   if(y==0)Caption("No connected inputs",0,0,298,32,10,false,inputs);
  }catch(Exception){Caption("Inputs unavailable. Try Refresh.",0,0,298,32,10,false,inputs);}
 }
 partial void SetupActivity(){
  ClientSize=new Size(1240,690);
  releasePins.Text="On Apply, reset checked running apps from Elgato to Windows default (persistent)";
  Place(releasePins,244,550,355,62);
  Place(new Panel{BackColor=paper},893,20,2,620);
  Btn("Playback",913,20,145,()=>{inputs.Visible=false;playback.Visible=true;countdown=0;});
  Btn("Inputs",1067,20,143,()=>{
   playback.Visible=false;inputs.Visible=true;
   description.Text="Checking a box opens that input for a detailed waveform. No audio is saved.";
  });
  Place(playback,913,146,322,468);playback.AutoScroll=true;
  inputs.Visible=false;
  description=Caption("Checking playback devices...",913,60,310,77);
  Place(inputs,913,146,322,468);inputs.AutoScroll=true;
  Caption("Orange indicates peaks near full scale.",913,612,318,38,9);

  pulse.Tick+=(s,e)=>UpdateActivity();
  Shown+=(s,e)=>pulse.Start();
  Disposed+=(s,e)=>{pulse.Dispose();ClearMeters();};
 }
}
