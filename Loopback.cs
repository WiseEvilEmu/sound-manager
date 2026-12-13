using System;
using System.Runtime.InteropServices;
using System.Threading;

// Windows per-process loopback. No endpoint-wide fallback: it could feed
// unrelated applications or the monitor's own output back into the mix.
[ComImport,Guid("72A22D78-CDE4-431D-B8CC-843A71199B6D"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ActivationOperation {
 void Result(out int hr,[MarshalAs(UnmanagedType.IUnknown)]out object result);
}
[ComVisible(true),Guid("41D949AB-9862-444A-80F6-C261334DA5EB"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface ActivationCompletion { [PreserveSig]int Done(ActivationOperation operation); }
[ComVisible(true),Guid("94EA2B94-E9CC-49E0-C0FF-EE64CA8F5B90"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface AgileCallback {}
[ComVisible(true),ClassInterface(ClassInterfaceType.None)]
public sealed class ProcessLoopback:ActivationCompletion,AgileCallback {
 [StructLayout(LayoutKind.Sequential)]struct Blob {public int size;public IntPtr data;}
 [StructLayout(LayoutKind.Explicit)]struct Prop {
  [FieldOffset(0)]public ushort type;
  [FieldOffset(8)]public Blob blob;
 }
 [DllImport("Mmdevapi.dll",CharSet=CharSet.Unicode,ExactSpelling=true)]
 static extern int ActivateAudioInterfaceAsync(string path,ref Guid iid,ref Prop args,ActivationCompletion callback,out ActivationOperation operation);
 readonly ManualResetEvent ready=new ManualResetEvent(false);
 object result;
 int hr;
 public int Done(ActivationOperation operation){
  try{operation.Result(out hr,out result);}catch(Exception e){hr=Marshal.GetHRForException(e);}
  ready.Set();return 0;
 }
 internal Client Open(int pid){
  IntPtr p=Marshal.AllocHGlobal(12);
  ActivationOperation op=null;
  try{
   // AUDIOCLIENT_ACTIVATION_PARAMS, include the source process tree.
   Marshal.WriteInt32(p,1);Marshal.WriteInt32(p,4,pid);Marshal.WriteInt32(p,8,0);
   var args=new Prop{type=65,blob=new Blob{size=12,data=p}};
   Guid iid=typeof(Client).GUID;
   Marshal.ThrowExceptionForHR(ActivateAudioInterfaceAsync(@"VAD\Process_Loopback",ref iid,ref args,this,out op));
   if(!ready.WaitOne(5000))throw new TimeoutException("Windows did not open the process audio stream.");
   ready.Dispose();Marshal.ThrowExceptionForHR(hr);return (Client)result;
  }finally{Marshal.FreeHGlobal(p);if(op!=null)Marshal.ReleaseComObject(op);}
 }
}
