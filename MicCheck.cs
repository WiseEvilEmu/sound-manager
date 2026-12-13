using System;
using System.Linq;
using System.IO;
using System.Threading;
partial class Mixer {
 public static void VerifyMic(){
  var path=MeterFile;
  string id=File.ReadAllText(path).Trim();
  var device=Audio.Outputs(1).Single(x=>x.Id==id);
  file=Path.Combine(Path.GetDirectoryName(path),"MicCheck-NoPresets.xml");
  using(var m=new Mixer()){
   var mic=m.microphones[id];
   m.StartSavedMeter();
   if(mic.LiveMeter==null||m.microphones.Values.Count(n=>n.LiveMeter!=null)!=1)throw new Exception(m.graph.Message);
   float peak=0;
   for(int i=0;i<70;i++){
    Thread.Sleep(40);m.UpdateActivity();
    peak=Math.Max(peak,mic.Signal.Level);
   }
   Console.WriteLine(device.Name+" graph peak "+peak+" outputs "+mic.Feeds.Count);
   if(mic.Feeds.Count!=0||mic.Assigned.Any())throw new Exception("Unexpected monitoring");
   m.ToggleMeter(mic);
   m.GraphInputs();
   if(mic.LiveMeter!=null)throw new Exception("Meter restarted after stop");
   Console.WriteLine("Stopped and refreshed without reopening.");
  }
 }
}
class MicCheck {
 [STAThread]static void Main(string[] args){
  if(args.Length!=1||args[0]!="--test-live-meter"){
   Console.WriteLine("Use --test-live-meter to open the saved microphone for three seconds without playback.");return;
  }
  Mixer.VerifyMic();
 }
}
