using System;
using System.Diagnostics;
using System.Threading;
using System.Runtime.InteropServices;

public class SessionTest {
 public static int Silent(float expected){
  var client=Audio.Open<Client>(Audio.Current(1));
  object service=null;
  try{
   IntPtr fmt;client.Format(out fmt);
   var watch=Stopwatch.StartNew();
   try{client.Init(0,0,1200000,0,fmt,IntPtr.Zero);}finally{Marshal.FreeCoTaskMem(fmt);}
   var iid=typeof(Volume).GUID;client.Service(ref iid,out service);
   var volume=(Volume)service;
   var first=Audio.Read(volume);
   client.Start();
   try{
    if(expected<0){
     while(watch.ElapsedMilliseconds<300&&!Audio.Read(volume).Muted)Thread.Sleep(1);
     if(!Audio.Read(volume).Muted)return 1;
     Console.WriteLine("Fresh disconnected session muted after {0} ms",watch.ElapsedMilliseconds);
     return 0;
    }
    while(watch.ElapsedMilliseconds<300&&Math.Abs(Audio.Read(volume).Value-expected)>0.001)Thread.Sleep(1);
    var current=Audio.Read(volume);
    Console.WriteLine("Initial gain {0}%, after {1} ms {2}%, expected {3}%",first.Value,watch.ElapsedMilliseconds,current.Value,expected);
    return Math.Abs(current.Value-expected)<0.001?0:1;
   }finally{client.Stop();}
  }finally{
   if(service!=null)Marshal.ReleaseComObject(service);
   Marshal.ReleaseComObject(client);
  }
 }
 [STAThread]static int Main(string[] args){
  if(args.Length!=0)return Silent(float.Parse(args[0]));
  using(var listener=new SessionWatch()){
   listener.Listen(new[]{Audio.Current(1)});
   for(int i=0;i<200&&listener.Registered==0;i++)Thread.Sleep(10);
   if(listener.Registered!=1)throw new Exception("No session registration");
   string name=Process.GetCurrentProcess().ProcessName;
   foreach(float gain in new[]{0.25f,4f,-1f,0.25f}){
    var levels=new SessionLevels();
    levels.Defaults=new Channel{Value=4,Include=true};
    if(gain<0)levels.Disconnected.Add(name);
    else if(gain!=4)levels.Apps.Add(name,new Level{Value=gain});
    listener.Apply=(app,v)=>{if(app==name)levels.Apply(app,v);};
    var start=new ProcessStartInfo(Process.GetCurrentProcess().MainModule.FileName,gain.ToString()){UseShellExecute=false,CreateNoWindow=true,RedirectStandardOutput=true};
    using(var child=Process.Start(start)){
     Console.Write(child.StandardOutput.ReadToEnd());child.WaitForExit();if(child.ExitCode!=0)return 1;
    }
   }
  }
  return 0;
 }
}
