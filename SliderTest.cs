using System;
using System.Linq;
using System.Windows.Forms;
using System.Runtime.InteropServices;
using System.Diagnostics;
partial class Mixer {
 public static void TestSlider(){
  file=Guid.NewGuid()+".xml";
  string id=Audio.Current(1);
  var client=Audio.Open<Client>(id);
  IntPtr format;client.Format(out format);
  try{client.Init(0,0,2000000,0,format,IntPtr.Zero);}
  finally{Marshal.FreeCoTaskMem(format);}
  client.Start();
  try{
   using(var m=new Mixer()){
    string name=Process.GetCurrentProcess().ProcessName;
    if(name!="SliderTest")throw new Exception("Use SliderTest.exe");
    m.target.SelectedItem=m.target.Items.Cast<Output>().First(d=>d.Id!=id);
    m.Add(name,70,false,false);m.DrawRows();m.UpdateActivity();
    var row=m.rows.Controls[m.rows.Controls.Count-1];
    var slider=row.Controls.OfType<TrackBar>().Single();
    var mute=row.Controls.OfType<CheckBox>().Single(x=>x.Text=="Mute");
    var meter=m.meters.Single(p=>p.Value==name).Key;
    var v=(Volume)meter;
    var before=Audio.Read(v);
    try{
     foreach(int position in new[]{0,1,2,3,5,10,50,100,1}){
      slider.Value=position;
      var read=Audio.Read(v);
      if(Math.Abs(read.Value-position*position/100f)>0.00005f||read.Muted!=before.Muted)throw new Exception("Volume mismatch "+m.status.Text);
      Console.WriteLine(position+"% slider -> "+read.Value+"% gain");
     }
     mute.Checked=!before.Muted;
     if(Audio.Read(v).Muted==before.Muted||Math.Abs(Audio.Read(v).Value-0.01f)>0.00005f)throw new Exception("Mute mismatch "+m.status.Text);
     Console.WriteLine("Silent session verified via Windows: volume "+Audio.Read(v).Value+" muted "+Audio.Read(v).Muted+" across output selection");
    }finally{Audio.Write(v,before);}
   }
  }finally{client.Stop();Marshal.ReleaseComObject(client);}
 }
}
class SliderTest {
 [STAThread]static void Main(){Application.EnableVisualStyles();Mixer.TestSlider();}
}
