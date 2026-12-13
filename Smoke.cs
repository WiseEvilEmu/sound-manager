using System;
using System.IO;
using System.Linq;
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
  CheckGroups();
  if(InputMonitor.ScaleSample(24000,2)!=32767||InputMonitor.ScaleSample(-24000,2)!=-32768||
     InputMonitor.ScaleSample(-2000,0.5f)!=-1000)throw new Exception("Sample scaling failed");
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
   m.UpdateActivity();
   var system=m.AppNode("System sounds");
   var console=m.endpoints[Audio.Current(0)];
   if(!system.Assigned.SequenceEqual(new[]{console.Id})||system.Processes.Count!=0)throw new Exception("System route missing or treated as an app");
   m.Connect(system,console);
   var other=m.target.Items.Cast<Output>().First(d=>d.Id!=m.draft.DeviceId);
   m.ToggleCopy(system,m.endpoints[other.Id]);
   if(system.Extras.Any()||system.Feeds.Any()||system.Requested!=null||system.Queued)throw new Exception("Unexpected loopback or process assignment");
   string originalDevice=m.draft.DeviceId;
   m.draft.Master=new Level{Value=31};
   m.draft.Outputs.Add(new DeviceLevel{Id=other.Id,Value=14,Muted=true});
   m.SelectSystemOutput(other);
   var changed=m.Snapshot();
   if(changed.DeviceId!=other.Id||changed.Master.Value!=14||!changed.Master.Muted||
      changed.Outputs.Single(x=>x.Id==originalDevice).Value!=31||changed.Channels.Any(c=>c.Name==system.Name&&c.RouteId!=null))
    throw new Exception("System endpoint selection changed remembered output levels");
   Console.WriteLine("System sounds wired to "+console.Name+" at "+system.Volume+"%, muted "+system.Muted+". Preset output isolation OK");
   foreach(var p in m.presets){
    m.LoadPreset(p);
    if(!m.master.Enabled||m.remember.Checked)throw new Exception("Master read failed");
    Console.WriteLine(p.Name+" = "+m.Selected()+" / master "+m.masterValue.Text+" muted "+m.masterMute.Checked);
    m.UpdateActivity();
    Console.WriteLine("Input strips: "+m.inputs.Controls.Count+" / Session meters: "+m.meters.Count);
    foreach(var meter in m.meters.Keys){float value;meter.Peak(out value);}
    foreach(var strip in m.inputs.Controls)if(strip is InputStrip)((InputStrip)strip).CheckMeter();
    if(m.endpoints.Values.Any(d=>d.Virtual))throw new Exception("Virtual destination visible");
    if(m.sources.Count==0)throw new Exception("No playback meters");
    if(p==m.presets[0]){
     for(int i=0;i<85;i++){m.UpdateActivity();System.Threading.Thread.Sleep(40);}
     foreach(var pair in m.traces)if(Moving(pair.Key))Console.WriteLine("Signal drawn: "+pair.Value);
     foreach(var pair in m.routes)if(Moving(pair.Value))Console.WriteLine("Signal drawn: "+pair.Value.Parent.Controls[0].Text);
    }
    if(p==m.presets[0]&&Environment.GetEnvironmentVariable("SOUND_PREVIEW")=="1"){
     var sample=new SourceGroup{Name="Entertainment"};
     foreach(string appName in new[]{"Spotify","opera","chrome"})sample.Members.Add(new GroupMember{Id=appName,Name=appName});
     m.draft.Groups.Add(sample);m.ArrangeGroups();
     m.PerformLayout();
     // Create native child handles when painting the hidden test window.
     m.Controls.Remove(m.graph);
     m.graph.CreateControl();
     if(!m.picker.Visible||!m.quickSave.Visible)throw new Exception("Preset header missing");
     if(!m.windowsMixer.Visible||m.windowsMixer.Left<=m.applySelection.Right||m.windowsMixer.Right>=m.graph.Width-272)
      throw new Exception("Windows mixer button overlaps header controls");
     using(var preview=new System.Drawing.Bitmap(m.graph.Width,m.graph.Height)){
      m.graph.DrawToBitmap(preview,m.graph.ClientRectangle);
      preview.Save("routing-preview.png",System.Drawing.Imaging.ImageFormat.Png);
      m.Controls.Add(m.graph);m.graph.BringToFront();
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
   var fake=m.AppNode("IdleTestApp");
   m.Connect(fake,m.endpoints[m.presets[0].DeviceId]);
   m.ToggleCopy(fake,m.endpoints[m.presets[1].DeviceId]);
   m.RememberOutput(m.endpoints[m.presets[0].DeviceId],new Level{Value=19,Muted=true});
   var savedGroup=new SourceGroup{Name="Studio",Expanded=true};
   savedGroup.Members.Add(new GroupMember{Id="IdleTestApp",Name="IdleTestApp"});
   savedGroup.Members.Add(new GroupMember{Id="missing-input",Name="Offline input",Input=true});
   m.draft.Groups.Add(savedGroup);
   var input=new Port{Id="test-mic",Input=true,Volume=50};
   var original=m.MonitorGain(input);
   m.ChangeGain(input,-99);
   if(input.GainDb!=-24)throw new Exception("Gain lower bound failed");
   m.ChangeGain(input,6);
   input.InputPeak(0.1f);
   if(Math.Abs(input.Signal.Level-Signal.Scale(0.199526f))>0.001||
      Math.Abs(m.MonitorGain(input)/original-1.99526)>0.001)throw new Exception("Gain mismatch");
   input.Muted=true;
   if(m.MonitorGain(input)!=0||input.Monitor!=null||input.LiveMeter!=null)throw new Exception("Unexpected audio");
   m.SaveGraph();
   if(m.dirty||m.choices.Items.Count!=6||m.picker.Text!=m.library.SelectedItem.ToString())throw new Exception("Header save failed");
  }
  using(var m=new Mixer()){
   if(m.presets[2].Master==null||m.presets[0].Master!=null||m.presets.Count!=3||m.presets[2].Name!="Test"||!m.presets[2].Channels.Exists(x=>x.Include))throw new Exception("Roundtrip failed");
   if(m.presets[2].Channels[0].Value!=0.01f||m.Position(m.presets[2].Channels[1].Value)!=50)throw new Exception("Saved gain changed");
   m.LoadPreset(m.presets[2]);
   var input=new Port{Id="test-mic",Input=true};
   m.RestoreGain(input,m.draft);
   if(input.GainDb!=6||m.microphones.Values.Any(n=>n.GainDb!=0))throw new Exception("Gain recall failed");
   m.ChangeGain(input,0);
   if(m.draft.InputGains.Count!=0||m.presets[2].InputGains.Single().Db!=6)throw new Exception("Gain draft leaked");
   Console.WriteLine("Input gain controls, scaling, clipping, mute, isolation and preset recall OK");
   if(m.picker.Text!="Test"||m.draft.Outputs[0].Value!=19||!m.draft.Outputs[0].Muted||m.draft.Channels.Find(x=>x.Name=="IdleTestApp").RouteId!=m.presets[0].DeviceId)throw new Exception("Graph preset roundtrip failed");
   if(!m.draft.Groups.Single().Expanded||m.draft.Groups.Single().Members.Count!=2)throw new Exception("Group persistence failed");
   m.draft.Groups[0].Members.Clear();
   if(m.presets[2].Groups[0].Members.Count!=2)throw new Exception("Group copy not isolated");
   if(m.draft.Channels.Find(x=>x.Name=="IdleTestApp").ExtraOutputs.Single()!=m.presets[1].DeviceId)throw new Exception("Extra output roundtrip failed");
   m.draft.Outputs[0].Value=41;
   if(m.presets[2].Outputs[0].Value!=19)throw new Exception("Draft leaked into saved settings");
   Console.WriteLine("Header save, picker, app routes, output levels and isolated drafts OK");
   Console.WriteLine("Fractional and whole-number preset roundtrip OK");
   m.running=m.presets[2].Copy();
   if(m.NameAvailable("SPEAKERS",m.presets[2])||m.NameAvailable("",m.presets[2]))throw new Exception("Name validation failed");
   m.RenameSelected("  Studio & Games  ");
   if(m.presets.Count!=3||m.running.Name!="Studio & Games"||m.picker.Text!=m.running.Name||
      m.title.Text!=m.running.Name||m.library.SelectedItem!=m.presets[2]||!m.dirty||
      m.draft.Outputs[0].Value!=41||m.presets[2].Outputs[0].Value!=19)throw new Exception("Rename changed draft or saved edits");
  }
  using(var m=new Mixer()){
   if(m.presets[2].Name!="Studio & Games"||m.presets[2].InputGains.Single().Db!=6)throw new Exception("Rename did not persist");
   m.LoadPreset(m.presets[2]);
   m.running=m.presets[2].Copy();
   var mic=new Port{Id="synthetic",Input=true};mic.SetGain(7);m.microphones.Add(mic.Id,mic);
   m.DeleteSelected();
   if(m.running!=null||m.presets.Count!=2||m.picker.Text!=m.presets[1].Name||mic.GainDb!=7)throw new Exception("Delete changed playback or selection");
   m.running=m.presets[0].Copy();
   m.DeleteSelected();
   if(m.running==null||m.choices.Items[m.choices.Items.Count-1].Enabled)throw new Exception("Last preset protection failed");
  }
  using(var m=new Mixer()){
   if(m.presets.Count!=1||m.presets[0].Name!="Speakers")throw new Exception("Delete did not persist");
   Console.WriteLine("Rename, duplicate prevention, draft isolation, deletion and final preset protection OK");
  }
  File.Delete(file);
  File.Delete(file+".bak");
 }
}
class Test {
 [STAThread]static void Main(){Mixer.Smoke();}
}
