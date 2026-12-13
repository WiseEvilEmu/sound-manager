using System;
using System.IO;
using System.Windows.Forms;
partial class Mixer {
 static bool Moving(TraceView view){
  using(var b=new System.Drawing.Bitmap(view.Width,view.Height)){
   view.DrawToBitmap(b,view.ClientRectangle);
   for(int x=0;x<b.Width;x++){var pixel=b.GetPixel(x,b.Height/2-1).ToArgb();if(pixel==System.Drawing.Color.Turquoise.ToArgb()||pixel==System.Drawing.Color.Orange.ToArgb())return true;}
  }
  return false;
 }
 [STAThread]public static void Smoke(){
  Application.EnableVisualStyles();
  using(var view=new TraceView{Size=new System.Drawing.Size(240,40)})
  using(var bitmap=new System.Drawing.Bitmap(240,40)){
   for(int i=0;i<120;i++)view.Push(-0.25f,0.81f);
   view.DrawToBitmap(bitmap,view.ClientRectangle);
   if(bitmap.GetPixel(20,5).ToArgb()!=System.Drawing.Color.Turquoise.ToArgb()||
      bitmap.GetPixel(20,36).ToArgb()!=view.BackColor.ToArgb())throw new Exception("Waveform rendering failed");
   Console.WriteLine("Waveform rendering OK");
  }
  file=Path.GetFullPath("smoke-"+Guid.NewGuid()+".xml");
  using(var m=new Mixer()){
   foreach(var p in m.presets){
    m.LoadPreset(p);
    if(!m.master.Enabled||m.remember.Checked)throw new Exception("Master read failed");
    Console.WriteLine(p.Name+" = "+m.Selected()+" / master "+m.masterValue.Text+" muted "+m.masterMute.Checked);
    m.UpdateActivity();
    Console.WriteLine("Input strips: "+m.inputs.Controls.Count+" / Session meters: "+m.meters.Count);
    foreach(var meter in m.meters.Keys){float value;meter.Peak(out value);}
    foreach(var strip in m.inputs.Controls)if(strip is InputStrip)((InputStrip)strip).CheckMeter();
    if(m.sources.Count==0)throw new Exception("No playback meters");
    if(p==m.presets[0]){
     for(int i=0;i<85;i++){m.UpdateActivity();System.Threading.Thread.Sleep(40);}
     foreach(var pair in m.traces)if(Moving(pair.Key))Console.WriteLine("Signal drawn: "+pair.Value);
     foreach(var pair in m.routes)if(Moving(pair.Value))Console.WriteLine("Signal drawn: "+pair.Value.Parent.Controls[0].Text);
    }
    if(p==m.presets[0]&&Environment.GetEnvironmentVariable("SOUND_PREVIEW")=="1"){
     m.PerformLayout();
     using(var preview=new System.Drawing.Bitmap(m.graph.Width,m.graph.Height)){
      m.graph.DrawToBitmap(preview,m.graph.ClientRectangle);
      preview.Save("routing-preview.png",System.Drawing.Imaging.ImageFormat.Png);
     }
    }
    m.CaptureLevels();
    m.UpdateActivity();
    Console.WriteLine(m.status.Text);
   }
   m.draft.Channels[0].Value=0.01f;
   m.draft.Channels[1].Value=25;
   m.remember.Checked=true;
   m.title.Text="Test";
   m.Save();
  }
  using(var m=new Mixer()){
   if(m.presets[2].Master==null||m.presets[0].Master!=null||m.presets.Count!=3||m.presets[2].Name!="Test"||!m.presets[2].Channels.Exists(x=>x.Include))throw new Exception("Roundtrip failed");
   if(m.presets[2].Channels[0].Value!=0.01f||m.Position(m.presets[2].Channels[1].Value)!=50)throw new Exception("Saved gain changed");
   Console.WriteLine("Fractional and whole-number preset roundtrip OK");
  }
  File.Delete(file);
 }
}
class Test {
 [STAThread]static void Main(){Mixer.Smoke();}
}
