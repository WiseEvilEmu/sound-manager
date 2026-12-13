using System;
using System.Runtime.InteropServices;

[ComImport,Guid("5CDF2C82-841E-4546-9722-0CF74078229A"),InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
interface EndpointVolume {
 void Register();void Unregister();void Channels();void SetDb();
 void SetScalar(float value,ref Guid context);
 void GetDb();void Scalar(out float value);
 void SetChannelDb();void SetChannelScalar();void GetChannelDb();void GetChannelScalar();
 void SetMute(int muted,ref Guid context);
 void GetMute(out int muted);
}
partial class Audio {
 public static Level Master(string id,int? value=null,bool? muted=null){
  if(value<0||value>100)throw new ArgumentOutOfRangeException("value");
  var endpoint=Open<EndpointVolume>(id);
  try{
   Guid context=Guid.Empty;
   if(muted==true)endpoint.SetMute(1,ref context);
   if(value.HasValue)endpoint.SetScalar(value.Value/100f,ref context);
   if(muted==false)endpoint.SetMute(0,ref context);
   float scalar;int state;
   endpoint.Scalar(out scalar);endpoint.GetMute(out state);
   return new Level{Value=(int)Math.Round(100*scalar),Muted=state!=0};
  }finally{Marshal.ReleaseComObject(endpoint);}
 }
}
