using System;
using System.Runtime.InteropServices;
using System.Threading;

[ComImport,Guid("F294ACFC-3146-4483-A7BF-ADDCA7C260E2"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface RenderPackets {
 void Buffer(int frames,out IntPtr ptr);
 void Release(int frames,int flags);
}
// A worker owns both WASAPI clients for one live copy.
// The input is opened only after a deliberate connection. No audio is stored.
sealed class InputMonitor:IDisposable {

 readonly string input,output;
 public readonly int Pid;
 public string Destination{get{return output;}}
 public volatile int Frames;
 readonly Thread thread;
 volatile bool stop;
 public volatile string Error;
 public volatile bool Ready;
 public volatile float Gain;
 public volatile float Left,Right;
 public InputMonitor(string source,string sink,int pid=0,float gain=0.03f){
  Pid=pid;input=source;output=sink;Gain=gain;
  thread=new Thread(Run){IsBackground=true,Name="Audio stream"};
  thread.SetApartmentState(ApartmentState.MTA);thread.Start();
 }
 static void Init(Client client,bool loopback=false){
  IntPtr fmt=Marshal.AllocHGlobal(18);
  try{
   Marshal.WriteInt16(fmt,0,1);Marshal.WriteInt16(fmt,2,2);Marshal.WriteInt32(fmt,4,44100);
   Marshal.WriteInt32(fmt,8,176400);Marshal.WriteInt16(fmt,12,4);Marshal.WriteInt16(fmt,14,16);Marshal.WriteInt16(fmt,16,0);
   client.Init(0,unchecked((int)0x80000000)|(loopback?0x20000:0),1200000,0,fmt,IntPtr.Zero);
  }finally{Marshal.FreeHGlobal(fmt);}
 }
 static T Service<T>(Client client){
  object o;Guid guid=typeof(T).GUID;client.Service(ref guid,out o);return (T)o;
 }
 static void Close(object o){if(o!=null)Marshal.ReleaseComObject(o);}
 internal static short ScaleSample(short sample,float gain){
  float value=sample*gain;
  return value>short.MaxValue?short.MaxValue:value<short.MinValue?short.MinValue:(short)value;
 }
 void Run(){
  Client capture=null,render=null;Packets packets=null;RenderPackets writer=null;
  try{
   capture=Pid==0?Audio.Open<Client>(input):new ProcessLoopback().Open(Pid);
   if(stop)return;
   Init(capture,Pid!=0);packets=Service<Packets>(capture);
   int capacity;
   render=Audio.Open<Client>(output);Init(render);
   render.Size(out capacity);writer=Service<RenderPackets>(render);render.Start();
   capture.Start();Ready=true;
   var samples=new short[8192];
   while(!stop){
    int n;packets.Next(out n);
    if(n>0){
     IntPtr ptr;int flags;
     packets.Buffer(out ptr,out n,out flags,IntPtr.Zero,IntPtr.Zero);
     try{
      if(samples.Length<2*n)samples=new short[n*2];
      if((flags&2)!=0)Array.Clear(samples,0,n*2);
      else Marshal.Copy(ptr,samples,0,n*2);
     }finally{packets.Release(n);}
     float l=0,r=0;
     for(int i=0;i<2*n;i+=2){
      l=Math.Max(l,Math.Abs(samples[i]/32768f));r=Math.Max(r,Math.Abs(samples[i+1]/32768f));
     }
     Left=l;Right=r;
     if(n>0&&!stop){
      int used;render.Padding(out used);
      if(capacity-used>=n){
       float gain=Gain;
       for(int i=0;i<n*2;i++)samples[i]=ScaleSample(samples[i],gain);
       writer.Buffer(n,out ptr);
       try{Marshal.Copy(samples,0,ptr,2*n);}finally{writer.Release(n,0);}
       if(Frames<int.MaxValue-n)Frames+=n;
      }
     }
    }else Thread.Sleep(4);
   }
  }catch(Exception e){Error=e.Message;}
  finally{
   Ready=false;
   try{if(render!=null)render.Stop();}catch(COMException){}
   try{if(capture!=null)capture.Stop();}catch(COMException){}
   Close(writer);Close(packets);Close(render);Close(capture);
  }
 }
 public void Dispose(){stop=true;thread.Join(250);}
}
