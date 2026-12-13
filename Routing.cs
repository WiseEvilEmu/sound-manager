using System;
using System.Runtime.InteropServices;
using System.Collections.Generic;
using System.Windows.Forms;
using System.Linq;

// Windows.Media.Internal.AudioPolicyConfig, Windows 11 (IInspectable).
// Interface layout reference: EarTrumpet IAudioPolicyConfigFactoryVariantFor21H2.
sealed class AppPolicy:IDisposable {
 [DllImport("combase.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int WindowsCreateString(string text,int length,out IntPtr value);
 [DllImport("combase.dll")]static extern int WindowsDeleteString(IntPtr value);
 [DllImport("combase.dll")]static extern IntPtr WindowsGetStringRawBuffer(IntPtr value,out int length);
 [DllImport("combase.dll")]static extern int RoGetActivationFactory(IntPtr name,ref Guid guid,out IntPtr value);
 delegate int GetRoute(IntPtr self,int pid,int flow,int role,out IntPtr value);
 delegate int SetRoute(IntPtr self,int pid,int flow,int role,IntPtr value);
 IntPtr factory;
 GetRoute get;
 SetRoute set;
 public AppPolicy(){
  const string cls="Windows.Media.Internal.AudioPolicyConfig";
  Guid iid=new Guid("ab3d4648-e242-459f-b02f-541c70306324");
  IntPtr name;
  Marshal.ThrowExceptionForHR(WindowsCreateString(cls,cls.Length,out name));
  try{Marshal.ThrowExceptionForHR(RoGetActivationFactory(name,ref iid,out factory));}
  finally{WindowsDeleteString(name);}
  IntPtr table=Marshal.ReadIntPtr(factory);
  set=(SetRoute)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table,25*IntPtr.Size),typeof(SetRoute));
  get=(GetRoute)Marshal.GetDelegateForFunctionPointer(Marshal.ReadIntPtr(table,26*IntPtr.Size),typeof(GetRoute));
 }
 public string Read(int pid,int role){
  IntPtr value;
  int hr=get(factory,pid,0,role,out value);
  if(hr==unchecked((int)0x80070490))return "";
  Marshal.ThrowExceptionForHR(hr);
  if(value==IntPtr.Zero)return "";
  try{
   int n;IntPtr text=WindowsGetStringRawBuffer(value,out n);
   return Marshal.PtrToStringUni(text,n)??"";
  }finally{WindowsDeleteString(value);}
 }
 void Assign(int pid,int role,string path){
  IntPtr value=IntPtr.Zero;
  try{
   if(path.Length>0)Marshal.ThrowExceptionForHR(WindowsCreateString(path,path.Length,out value));
   Marshal.ThrowExceptionForHR(set(factory,pid,0,role,value));
  }finally{if(value!=IntPtr.Zero)WindowsDeleteString(value);}
 }
 public void Route(IEnumerable<int> processes,string device){
  string path=device==null?"":@"\\?\SWD#MMDEVAPI#"+device+"#{e6327cad-dcec-4949-ae8a-991e976a79d2}";
  var undo=new Stack<Action>();
  try{
   foreach(int process in processes.Distinct()){
    for(int i=0;i<3;i++){
     int pid=process,role=i;
     string original=Read(pid,role);
     if(string.Equals(original,path,StringComparison.OrdinalIgnoreCase))continue;
     Assign(pid,role,path);
     undo.Push(()=>Assign(pid,role,original));
    }
    for(int role=0;role<3;role++)
     if(!string.Equals(Read(process,role),path,StringComparison.OrdinalIgnoreCase))
      throw new Exception("Windows did not retain the output assignment.");
   }
  }catch{
   foreach(var revert in undo)try{revert();}catch(COMException){}
   throw;
  }
 }
 public void FollowDefault(int pid,int role){
  Marshal.ThrowExceptionForHR(set(factory,pid,0,role,IntPtr.Zero));
 }
 public void Dispose(){if(factory!=IntPtr.Zero)Marshal.Release(factory);factory=IntPtr.Zero;}
}

static class Routing {
 public static bool Virtual(Output d){return d.Name.Contains("Elgato Virtual Audio");}
 public static int Move(AppPolicy policy,int pid,string endpoint){
  int changed=0;
  for(int role=0;role<3;role++){
   string pin=policy.Read(pid,role);
   if(pin.IndexOf(endpoint,StringComparison.OrdinalIgnoreCase)<0)continue;
   policy.FollowDefault(pid,role);
   if(policy.Read(pid,role).Length>0)throw new Exception("Windows kept the previous app output.");
   changed++;
  }
  return changed;
 }
}
static class AppRoutes {
 public static int ReleasePins(IEnumerable<string> names){
  int changed=0;
  var ids=Audio.Outputs().Where(Routing.Virtual).Select(d=>d.Id).ToList();
  using(var policy=new AppPolicy()){
   foreach(var name in names.Distinct(StringComparer.OrdinalIgnoreCase)){
    if(name=="System sounds"||name.StartsWith("Elgato.",StringComparison.OrdinalIgnoreCase))continue;
    foreach(var p in System.Diagnostics.Process.GetProcessesByName(name)){
     using(p){
      try{
       string pin=policy.Read(p.Id,0);
       for(int role=1;role<3;role++)pin+=" "+policy.Read(p.Id,role);
       foreach(string id in ids)if(pin.IndexOf(id,StringComparison.OrdinalIgnoreCase)>=0)
        changed+=Routing.Move(policy,p.Id,id);
      }catch(ArgumentException){ /* Process has no audio identity. */ }
     }
    }
   }
  }
  return changed;
 }
}
