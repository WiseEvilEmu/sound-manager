using System.Linq;
using System;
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
 public float Read(){
  float peak=0;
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
     if(Math.Abs(sample)>peak)peak=Math.Abs(sample);
    }
   }finally{packets.Release(frames);}
  }
  return peak;
 }
 public void Dispose(){
  if(started)try{client.Stop();}catch(COMException){}
  started=false;
  if(packets!=null)Marshal.ReleaseComObject(packets);
  if(client!=null)Marshal.ReleaseComObject(client);
  packets=null;client=null;Array.Clear(data,0,data.Length);
 }
}
partial class Mixer {
 readonly Timer pulse=new Timer{Interval=40};
 readonly Dictionary<PeakMeter,string> meters=new Dictionary<PeakMeter,string>();
 readonly Dictionary<PeakMeter,string> sources=new Dictionary<PeakMeter,string>();
 int countdown;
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
  ClearMeters();
  var devices=Audio.Outputs();
  if(watcher!=null){
   PublishLevels();
   watcher.Listen(devices.Select(d=>d.Id));
  }
  var levels=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
  BeginGraphScan(devices.Where(d=>!Routing.Virtual(d)).ToList());
  foreach(var d in devices){
   string key=d.Id;
   if(!Routing.Virtual(d)){
    try{sources.Add(Audio.Open<PeakMeter>(key),key);}catch(COMException){}
   }
   try{
    Audio.Visit(key,(name,id,v)=>{
     if(Same(name,"System sounds")&&key!=consoleId)return;
     // Prime paused sessions before their next burst without showing them as playing.
     if(watcher!=null&&!Same(name,"System sounds")){
      var control=(Control)v;
      int state;control.State(out state);
      if(state==0){
       int pid;control.Pid(out pid);
       if(pid!=selfId&&pid>0){
        string instance=key+"|"+id;
        if(!defaultLevels.Contains(instance)||sessionLevels.Disconnected.Contains(name))sessionLevels.Apply(name,v);
        currentLevels.Add(instance);
       }
       return;
      }
     }
     GraphSession(name,key,id,v);
     if(levels.Add(name)){
      var channel=draft.Channels.Find(c=>!c.Include&&Same(c.Name,name));
      if(channel!=null){
       var level=Audio.Read(v);
       channel.Value=level.Value;channel.Muted=level.Muted;
      }
     }
     if(!(v is PeakMeter))return;
     var ptr=Marshal.GetIUnknownForObject(v);
     try{
      var meter=(PeakMeter)Marshal.GetUniqueObjectForIUnknown(ptr);
      meters.Add(meter,name);
     }finally{Marshal.Release(ptr);}
    },watcher==null,key==consoleId);
   }catch(COMException){countdown=5;}
  }
  FinishGraphScan();
 }
 void UpdateActivity(){
  ReadLiveMeters();
  if(WindowState==FormWindowState.Minimized&&!HasDefaults&&!applications.Values.Any(n=>n.Detached||n.Queued||n.Extras.Count>0)&&!microphones.Values.Any(n=>n.Monitoring))return;
  if(--countdown<=0){
   countdown=HasDefaults||applications.Values.Any(n=>n.Queued)?10:40;
   try{ScanSessions();}catch(Exception ex){graph.Notify("Audio scan failed. "+ex.Message);}
  }
  foreach(var pair in sources){
   try{
    float p;pair.Key.Peak(out p);
    Port sink;
    if(!float.IsNaN(p)&&endpoints.TryGetValue(pair.Value,out sink))sink.Signal.Feed(p);
   }catch(COMException){countdown=5;}
  }
  var peaks=new Dictionary<string,float>(StringComparer.OrdinalIgnoreCase);
  foreach(var pair in meters){
   try{
    float p,old;pair.Key.Peak(out p);peaks.TryGetValue(pair.Value,out old);
    if(!float.IsNaN(p))peaks[pair.Value]=Math.Max(old,p);
   }catch(COMException){}
  }
  GraphTick(peaks);
 }
 partial void RefreshInputs(){
  countdown=0;
  GraphInputs();
 }
 partial void SetupActivity(){
  pulse.Tick+=(s,e)=>UpdateActivity();
  Shown+=(s,e)=>pulse.Start();
  Disposed+=(s,e)=>{pulse.Dispose();if(watcher!=null){watcher.Dispose();watcher=null;}ClearMeters();};
 }
}
