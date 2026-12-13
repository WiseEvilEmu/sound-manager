using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Diagnostics;

[ComImport,Guid("A95664D2-9614-4F35-A746-DE8DB63617E6"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Devices {
 void All(int flow,int mask,out Collection list);
 void Default(int flow,int role,out Device d);
 void Find([MarshalAs(UnmanagedType.LPWStr)]string id,out Device d);
}
[ComImport,Guid("0BD7A1BE-7A1A-44DB-8397-CC5392387B5E"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Collection { void Count(out int n); void Item(int i,out Device d); }
[ComImport,Guid("D666063F-1587-4E43-81F1-B948E807363F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Device {
 void Activate(ref Guid guid,int context,IntPtr p,[MarshalAs(UnmanagedType.IUnknown)]out object o);
 void Open(int mode,out Properties store); void Id([MarshalAs(UnmanagedType.LPWStr)]out string id);
 void State(out int state);
}
[ComImport,Guid("77AA99A0-1BD6-484F-8BC7-2C654C9A9B6F"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Manager {
 void A();void B();void Sessions(out Sessions s);
 void Register(SessionCreated listener);
 void Unregister(SessionCreated listener);
}
[ComVisible(true),Guid("641DD20B-4D41-49CC-ABA3-174B9477BB08"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface SessionCreated {
 [PreserveSig]int OnSessionCreated([MarshalAs(UnmanagedType.IUnknown)]object session);
}
[ComImport,Guid("E2F5BB11-0570-40CA-ACDD-3AA01277DEE8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Sessions {void Count(out int n);void Item(int i,[MarshalAs(UnmanagedType.IUnknown)]out object o);}
[ComImport,Guid("BFB7FF88-7239-4FC9-8FA2-07C950BE9C6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Control {
 void State(out int state); void B();void C();void D();void E();void F();void G();void H();void I();void J();
 void Instance([MarshalAs(UnmanagedType.LPWStr)]out string id);
 void Pid(out int pid);
 [PreserveSig]int SystemSounds();
}
[ComImport,Guid("87CE5498-68D6-44E5-9215-6DA47EF883D8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Volume {
 void Set(float v,ref Guid context);void Get(out float v);
 void Mute(int mute,ref Guid context);void Muted(out int mute);
}
[ComImport,Guid("F8679F50-850A-41CF-9C72-430F290290C8"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Policy {
 void A();void B();void C();void D();void E();void F();void G();void H();void I();void J();
 void SetDefaultEndpoint([MarshalAs(UnmanagedType.LPWStr)]string id,int role);
}
public class Level {
 public float Value=70;
 public bool Muted;
}
class Output {
 public string Id,Name;
 public override string ToString(){return Name;}
}
[StructLayout(LayoutKind.Sequential)]struct Key {public Guid Guid;public int Pid;}
[StructLayout(LayoutKind.Explicit,Size=24)]struct Variant {[FieldOffset(0)]public ushort Type;[FieldOffset(8)]public IntPtr Pointer;}
[ComImport,Guid("886D8EEB-8CF2-4446-8D02-CDBA1DBDCF99"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface Properties {void A();void B();void Get(ref Key key,out Variant v);}
partial class Audio {
 [DllImport("ole32.dll")]static extern int PropVariantClear(ref Variant v);
 static object Create(string id){return Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid(id)));}
 static Devices devices=(Devices)Create("BCDE0395-E52F-467C-8E3D-C4579291692E");
 static Policy policy=(Policy)Create("870af99c-171d-4f9e-af0d-e63df40c2bc9");
 static string Id(Device d){string id;d.Id(out id);return id;}
 public static string Current(int role){
  Device d;devices.Default(0,role,out d);try{return Id(d);}finally{Marshal.ReleaseComObject(d);}
 }
 public static List<Output> Outputs(int flow=0){
  var result=new List<Output>();Collection list;devices.All(flow,1,out list);
  try{
   int n;list.Count(out n);
   for(int i=0;i<n;i++){
    Device d;list.Item(i,out d);
    try{
     string id=Id(d);
     Properties props;d.Open(0,out props);
     Variant v=new Variant();
     try{
      Key key=new Key{Guid=new Guid("a45c254e-df1c-4efd-8020-67d146a850e0"),Pid=14};
      props.Get(ref key,out v);
      string name=v.Type==31?Marshal.PtrToStringUni(v.Pointer):id;
      result.Add(new Output{Id=id,Name=name??id});
     }finally{PropVariantClear(ref v);Marshal.ReleaseComObject(props);}    }finally{Marshal.ReleaseComObject(d);}
   }
  }finally{Marshal.ReleaseComObject(list);}
  return result;
 }
 public static void Switch(string id){
  if(!Outputs().Exists(x=>x.Id==id))throw new Exception("Output unavailable. Reconnect it and refresh.");
  string[] old={Current(0),Current(1),Current(2)};
  try{
   for(int i=0;i<3;i++)if(Current(i)!=id)policy.SetDefaultEndpoint(id,i);
   for(int i=0;i<3;i++)if(Current(i)!=id)throw new Exception("Windows did not switch all playback roles.");
  }catch{
   for(int i=0;i<3;i++)try{policy.SetDefaultEndpoint(old[i],i);}catch{}
   throw;
  }
 }
 // Notifications use the console role. Windows can pair it with multimedia.
 public static void SwitchConsole(string id){
  string[] old={Current(0),Current(1),Current(2)};
  if(old[0]==id)return;
  try{
   policy.SetDefaultEndpoint(id,0);
   if(Current(0)!=id||Current(2)!=old[2])throw new Exception("Could not switch notification audio while preserving calls.");
  }catch{
   for(int i=0;i<3;i++)try{if(Current(i)!=old[i])policy.SetDefaultEndpoint(old[i],i);}catch(COMException){}
   throw;
  }
 }
 public static void Visit(string id,Action<string,string,Volume> action,bool activeOnly=false,bool includeSystem=false){
  Device d;devices.Find(id,out d);object manager=null;Sessions sessions=null;
  try{
   Guid g=typeof(Manager).GUID;d.Activate(ref g,23,IntPtr.Zero,out manager);
   ((Manager)manager).Sessions(out sessions);int n;sessions.Count(out n);
   for(int i=0;i<n;i++){
    object o;sessions.Item(i,out o);
    try{
     var control=(Control)o;int state,pid;string instance;
    control.State(out state);if(state==2)continue;
    bool system=control.SystemSounds()==0;
    if(activeOnly&&state!=1&&!(includeSystem&&system))continue;
    control.Instance(out instance);
     string name="System sounds";
    if(!system){
     control.Pid(out pid);
      if(pid<=0)continue;
      try{using(var process=Process.GetProcessById(pid))name=process.ProcessName;}
      catch(ArgumentException){continue;}catch(InvalidOperationException){continue;}catch(System.ComponentModel.Win32Exception){continue;}
     }
     action(name,instance,(Volume)o);
    }finally{Marshal.ReleaseComObject(o);}
   }
  }finally{
   if(sessions!=null)Marshal.ReleaseComObject(sessions);
   if(manager!=null)Marshal.ReleaseComObject(manager);
   Marshal.ReleaseComObject(d);
  }
 }
 public static Level Read(Volume v){
  float f;int m;v.Get(out f);v.Muted(out m);return new Level{Value=f*100f,Muted=m!=0};
 }
 public static void Adjust(Volume v,Level level,bool muteOnly){
  Guid context=Guid.Empty;
  if(muteOnly)v.Mute(level.Muted?1:0,ref context);
  else v.Set(level.Value/100f,ref context);
 }
 public static void Write(Volume v,Level level){
  Guid g=Guid.Empty;
  if(level.Muted)v.Mute(1,ref g);
  v.Set(level.Value/100f,ref g);
  if(!level.Muted)v.Mute(0,ref g);
 }
}
