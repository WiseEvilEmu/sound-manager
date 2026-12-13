using System;
using System.Linq;
using System.Runtime.InteropServices;
partial class Audio {
 public static void PrintDefaults(){
  for(int flow=0;flow<2;flow++){
   var list=Outputs(flow);
   for(int i=0;i<3;i++){
    Device d;devices.Default(flow,i,out d);
    try{var id=Id(d);Console.WriteLine(flow+" role "+i+" "+list.Single(x=>x.Id==id).Name);}finally{Marshal.ReleaseComObject(d);}
   }
  }
 }
}
class CableTest{
 [STAThread]static void Main(string[] args){
  Audio.PrintDefaults();
  foreach(var d in Audio.Outputs().Concat(Audio.Outputs(1)).Where(x=>x.Name.Contains("CABLE")))Console.WriteLine(d.Name);
  if(!args.SequenceEqual(new[]{"--check-receiver"}))return;
  var sink=Audio.Outputs().Single(Routing.Stream);
  var receiver=Audio.Outputs(1).Single(Routing.Cable);
  foreach(var device in new[]{sink,receiver}){
   var level=Audio.Master(device.Id);
   Console.WriteLine(device.Name+" volume "+level.Value+" muted "+level.Muted);
   Audio.Visit(device.Id,(name,id,v)=>Console.WriteLine("Active "+name),true);
  }
  var client=Audio.Open<Client>(receiver.Id);
  Packets packets=null;
  try{
   IntPtr fmt;client.Format(out fmt);
   try{client.Init(0,0,2000000,0,fmt,IntPtr.Zero);}finally{Marshal.FreeCoTaskMem(fmt);}
   var iid=typeof(Packets).GUID;object service;client.Service(ref iid,out service);packets=(Packets)service;
   client.Start();
   int total=0;
   for(int i=0;i<20;i++){
    System.Threading.Thread.Sleep(20);
    int frames,flags;IntPtr data;
    packets.Next(out frames);
    if(frames<=0)continue;
    packets.Buffer(out data,out frames,out flags,IntPtr.Zero,IntPtr.Zero);
    packets.Release(frames);total+=frames;
   }
   client.Stop();
   Console.WriteLine("Recording endpoint delivered "+total+" frames");
   if(total==0)throw new Exception("No cable frames");
  }finally{
   if(packets!=null)Marshal.ReleaseComObject(packets);
   Marshal.ReleaseComObject(client);
  }
 }
}
