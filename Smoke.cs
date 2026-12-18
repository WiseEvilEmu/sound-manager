using System;
using System.IO;
using System.Linq;
using System.Windows.Forms;
partial class Mixer {
 static void CheckRemoveApp(){
  file=Path.GetFullPath("smoke-"+Guid.NewGuid()+".xml");
  const string name="RemoveTest-IdleApp";
  using(var m=new Mixer()){
   m.draft.Channels.Clear();
   m.SelectPresetOutput(m.outputs.Single(d=>d.Id==Audio.Current(1)));
   m.SaveApps(new[]{name},new string[0]);
   var app=m.AppNode(name);
   var c=GetOrAddChannel(m.draft,name,80,true);
   c.Include=true;c.RouteId="previous";c.ExtraOutputs.Add("other");
   app.Extras.Add("other");m.running=m.draft.Copy();
   m.ArrangeGroups();
   m.graph.ClickRemove(app);
   if(!m.Inherits(app)||!m.defaults.Members.Contains(app)||m.pinnedApps.Contains(name)||
      m.running.Channels.Any(x=>x.Name==name)||app.Extras.Count!=0)throw new Exception("Remove app failed");
   m.Save();
  }
  using(var m=new Mixer()){
   if(!m.Inherits(m.AppNode(name)))throw new Exception("Removed app did not follow Defaults on restart");
  }
  File.Delete(file);File.Delete(AppFile);
  Console.WriteLine("Remove button, unpin, routing reset and Defaults persistence OK");
 }
 static void CheckDefaults(){
  file=Path.GetFullPath("smoke-"+Guid.NewGuid()+".xml");
  using(var m=new Mixer()){
   m.draft.Channels.Clear();
   m.defaultsEnabled=true;
   m.draft.Defaults=new Channel{RouteId="headphones",Include=true,Value=9,Muted=true};
   m.draft.DefaultMuteSet=true;
   m.draft.Defaults.ExtraOutputs.Add("speaker");
   var child=m.AppNode("New player");
   m.pinnedApps.Add("Pinned");
   var pinned=m.AppNode("Pinned");
   var edited=m.AppNode("Edited");
   GetOrAddChannel(m.draft,edited.Name,12,false).RouteId="other";
   var group=new SourceGroup{Name="Existing"};
   group.Members.Add(new GroupMember{Id="First",Name="First"});
   group.Members.Add(new GroupMember{Id="Second",Name="Second"});
   m.draft.Groups.Add(group);
   var system=m.AppNode("System sounds");
   system.Routes.Add("console");
   system.Signal.Level=0.7f;
   m.FinishGraphScan();
   if(!m.defaults.Members.SequenceEqual(new[]{child,system})||!m.Inherits(system)||
      m.Inherits(new Port{Input=true})||m.microphones.Values.Any(n=>n.Monitoring||n.Inherited)||
      pinned.Inherited||edited.Inherited)throw new Exception("Defaults eligibility");
   if(child.Volume!=30||!child.Muted||!child.Assigned.Contains("speaker")||!child.Assigned.Contains("headphones"))
    throw new Exception("Defaults idle mix");
   m.DefaultMeter();
   if(!system.Inherited||system.Extras.Any()||system.IdleTarget!=null||!system.Assigned.SequenceEqual(new[]{"console"})||
    !m.defaults.Assigned.Contains("console")||m.defaults.Signal.Level!=0.7f)throw new Exception("System sounds inheritance");
   Console.WriteLine("System sounds in Defaults, console isolation and shared meter OK");
   m.graph.CheckPinned(m.defaults,child);
   child.Routes.Add("headphones");
   m.endpoints.Add("headphones",new Port{Id="headphones",Output=true});
   var copy=m.draft.Copy();m.CaptureWires(copy);
   if(copy.Channels.Any(c=>c.Name==child.Name))throw new Exception("Save pinned an inherited app");
   m.WritePresets(new System.Collections.Generic.List<Preset>{copy});
   m.draft.Defaults.ExtraOutputs.Clear();
   if(copy.Defaults.ExtraOutputs.Count!=1)throw new Exception("Defaults draft leak");
  }
  using(var m=new Mixer()){
   var c=m.draft.Defaults;
   if(!m.draft.DefaultMuteSet||!c.Include||!c.Muted||c.Value!=9||c.RouteId!="headphones"||c.ExtraOutputs.Single()!="speaker")
    throw new Exception("Defaults XML recall");
  }
  File.Delete(file);
  Console.WriteLine("Pinned Defaults, expansion, scroll, input exclusion, saved exceptions and preset roundtrip OK");
 }
 static void CheckWireRestart(){
  file=Path.GetFullPath("smoke-"+Guid.NewGuid()+".xml");
  string primary=Audio.Current(1),alt,copy;
  const string pin="WireTest-Pin",automatic="WireTest-Automatic",hidden="WireTest-Hidden";
  using(var m=new Mixer()){
   m.ScanSessions();
   m.SelectPresetOutput(m.outputs.Single(x=>x.Id==primary));
   alt=m.outputs.First(x=>x.Id!=primary).Id;
   copy=m.endpoints.Values.OrderByDescending(x=>x.Stream).First(x=>x.Id!=primary&&x.Id!=alt).Id;
   var pinned=m.AppNode(pin);
   var following=m.AppNode(automatic);
   var invisible=m.AppNode(hidden);invisible.Hidden=true;invisible.Routes.Add(primary);
   var g=new SourceGroup{Name="Wire test",Expanded=false};
   foreach(var n in new[]{pinned,following})g.Members.Add(new GroupMember{Id=n.Id,Name=n.Name});
   m.draft.Groups.Add(g);
   m.ArrangeGroups();
   m.Connect(m.groupNodes[g],m.endpoints[alt]);
   m.ToggleCopy(m.groupNodes[g],m.endpoints[copy]);
   if(m.draft.Channels.Count(c=>c.RouteId==alt&&c.ExtraOutputs.Contains(copy))!=2)throw new Exception("Group members lost their wires");
   // Simulate another app being discovered on the default with no drag.
   m.draft.Channels.RemoveAll(c=>c.Name==automatic);
   following.Disconnect();following.Routes.Add(primary);
   m.FinishGraphScan();
   m.ScanSessions();
   if(!following.Assigned.SequenceEqual(new[]{primary}))throw new Exception("Default wire lost before Save");
   m.Save("Wires");
   var saved=m.selectedPreset.Copy();
   if(saved.Channels.Any(c=>c.Name==hidden)||saved.Channels.Single(c=>c.Name==automatic).RouteId!="")
    throw new Exception("Automatic routing captured incorrectly");
   // Never reassign a real application from a test.
   saved.Channels.RemoveAll(c=>c.Name!=automatic&&c.Name!=pin);
   m.WritePresets(new System.Collections.Generic.List<Preset>{saved});
  }
  using(var m=new Mixer()){
   m.RestoreStartupWires();
   m.ScanSessions();
   var p=m.AppNode(pin);var a=m.AppNode(automatic);
   if(!p.Assigned.OrderBy(x=>x).SequenceEqual(new[]{alt,copy}.OrderBy(x=>x))||
      !a.Assigned.SequenceEqual(new[]{primary})||!m.graph.Groups.Single().Assigned.Contains(copy))
    throw new Exception("Startup lost grouped, default or mirrored routes");
   p.Routes.Add(alt);m.FinishGraphScan();
   m.ScanSessions();
   if(!p.Assigned.Contains(alt)||!p.Assigned.Contains(copy))throw new Exception("Idle app lost its saved target");
   m.RemoveWire(p,m.endpoints[copy]);
   if(p.Extras.Count!=0||!p.Assigned.Contains(alt))throw new Exception("Idle secondary removal failed");
   m.RemoveWire(a,m.endpoints[primary]);
   if(a.Assigned.Any())throw new Exception("Default wire could not be removed");
   m.ScanSessions();
   if(a.Assigned.Any())throw new Exception("Removed default wire returned on refresh");
   m.Save();
   var filtered=m.selectedPreset.Copy();
   filtered.Channels.RemoveAll(c=>c.Name!=automatic&&c.Name!=pin);
   m.WritePresets(new System.Collections.Generic.List<Preset>{filtered});
   Console.WriteLine("Save, restart, default following, grouped pins, idle wires and extra output removal OK");
  }
  using(var m=new Mixer()){
   m.RestoreStartupWires();
   var n=m.AppNode(automatic);
   n.Routes.Add(primary);n.Muted=false;
   m.FinishGraphScan();
   var saved=m.Snapshot();m.CaptureWires(saved);
   var c=saved.Channels.Single(x=>x.Name==automatic);
   if(!n.Detached||n.Assigned.Any()||!c.Detached||c.RouteId!=null||m.Inherits(n))
    throw new Exception("Idle disconnect was lost after playback and save");
   Console.WriteLine("Idle disconnect survives restart, new Windows route and save OK");
  }
  File.Delete(file);File.Delete(file+".bak");
 }
 static void CheckTray(){
  file=Path.GetFullPath("smoke-"+Guid.NewGuid()+".xml");
  using(var signal=new System.Threading.AutoResetEvent(false))
  using(var m=new Mixer()){
   m.SetupTray(true,signal);
   m.Show();Application.DoEvents();
   if(m.Visible||!m.tray.Visible||!m.pulse.Enabled||m.watcher==null)throw new Exception("Tray startup");
   signal.Set();
   var timeout=System.Diagnostics.Stopwatch.StartNew();
   while(!m.Visible&&timeout.ElapsedMilliseconds<2000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
   if(!m.Visible||m.WindowState==FormWindowState.Minimized)throw new Exception("Tray activation");
   m.WindowState=FormWindowState.Minimized;
   timeout.Restart();
   while(m.Visible&&timeout.ElapsedMilliseconds<2000){Application.DoEvents();System.Threading.Thread.Sleep(10);}
   if(m.Visible)throw new Exception("Minimize to tray");
   m.OpenMixer();Application.DoEvents();
   if(!m.Visible||m.WindowState==FormWindowState.Minimized)throw new Exception("Restore from minimize");
   m.dirty=true;
   m.Close();Application.DoEvents();
   if(m.Visible||m.IsDisposed||!m.pulse.Enabled||!m.dirty)throw new Exception("Close to tray");
   m.dirty=false;
   m.ExitMixer();
   if(!m.IsDisposed||m.tray.Visible)throw new Exception("Tray exit");
  }
  Console.WriteLine("Tray startup, activation, minimize, close and exit OK");
 }
 [STAThread]public static void Smoke(){
  Application.EnableVisualStyles();
  CheckTray();
  CheckGroups();
  CheckDefaults();
  CheckRemoveApp();
  CheckWireRestart();
  if(InputMonitor.ScaleSample(24000,2)!=32767||InputMonitor.ScaleSample(-24000,2)!=-32768||
     InputMonitor.ScaleSample(-2000,0.5f)!=-1000)throw new Exception("Sample scaling failed");
  file=Path.GetFullPath("smoke-"+Guid.NewGuid()+".xml");
  using(var m=new Mixer()){
   m.UpdateActivity();
   var system=m.AppNode("System sounds");
   var console=m.endpoints[Audio.Current(0)];
   if(!system.Assigned.SequenceEqual(new[]{console.Id})||system.Processes.Count!=0)throw new Exception("System route missing or treated as an app");
   m.Connect(system,console);
   var other=m.outputs.First(d=>d.Id!=m.draft.DeviceId);
   m.ToggleCopy(system,m.endpoints[other.Id]);
   if(system.Extras.Any()||system.Feeds.Any()||system.Requested!=null||system.Queued)throw new Exception("Unexpected loopback or process assignment");
   string originalDevice=m.draft.DeviceId;
   m.draft.Master=new Level{Value=31};
   m.draft.Outputs.Add(new DeviceLevel{Id=other.Id,Value=14,Muted=true});
   m.UpdatePicker();
   var menu=m.choices.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Preset output");
   menu.DropDownItems[m.outputs.IndexOf(other)].PerformClick();
   var options=m.choices.Items.OfType<ToolStripMenuItem>().Single(i=>i.Text=="Preset levels");
   options.DropDownItems[0].PerformClick();
   if(m.draft.Master!=null)throw new Exception("Output level opt-out failed");
   m.draft.Master=new Level{Value=14,Muted=true};
   var changed=m.Snapshot();
   if(changed.DeviceId!=other.Id||changed.Master.Value!=14||!changed.Master.Muted||
      changed.Outputs.Single(x=>x.Id==originalDevice).Value!=31||changed.Channels.Any(c=>c.Name==system.Name&&c.RouteId!=null))
    throw new Exception("System endpoint selection changed remembered output levels");
   Console.WriteLine("System sounds wired to "+console.Name+" at "+system.Volume+"%, muted "+system.Muted+". Preset output isolation OK");
   foreach(var p in m.presets){
    m.LoadPreset(p);
    if(m.Controls.Count!=1||m.Controls[0]!=m.graph)throw new Exception("Unexpected legacy controls");
    var level=Audio.Master(m.Selected().Id);
    Console.WriteLine(p.Name+" = "+m.Selected()+" / master "+level.Value+" muted "+level.Muted);
    m.UpdateActivity();
    foreach(var meter in m.meters.Keys.Concat(m.inputMeters.Keys)){float value;meter.Peak(out value);}
    if(m.endpoints.Values.Any(d=>d.Virtual))throw new Exception("Virtual destination visible");
    if(m.sources.Count==0)throw new Exception("No playback meters");
    if(p==m.presets[0]){
     for(int i=0;i<85;i++){m.UpdateActivity();System.Threading.Thread.Sleep(40);}
     Console.WriteLine("Live graph meters: "+m.meters.Count+" sessions, "+m.inputMeters.Count+" inputs");
     var sample=new SourceGroup{Name="Entertainment"};
     foreach(string appName in new[]{"Spotify","opera","chrome"})sample.Members.Add(new GroupMember{Id=appName,Name=appName});
     m.draft.Groups.Add(sample);m.ArrangeGroups();
     m.PerformLayout();
     // Create native child handles when painting the hidden test window.
     m.Controls.Remove(m.graph);
     m.graph.CreateControl();
     if(!m.picker.Visible||!m.quickSave.Visible)throw new Exception("Preset header missing");
     if(!m.windowsMixer.Visible||m.windowsMixer.Left<=m.applySelection.Right||m.windowsMixer.Right>=m.graph.Width-122)
      throw new Exception("Windows mixer button overlaps header controls");
     using(var preview=new System.Drawing.Bitmap(m.graph.Width,m.graph.Height)){
      m.graph.DrawToBitmap(preview,m.graph.ClientRectangle);
      m.Controls.Add(m.graph);m.graph.BringToFront();
     }
    }
    m.CaptureLevels();
    m.UpdateActivity();
    Console.WriteLine(m.status);
   }
   m.draft.Channels[0].Value=0.01f;
   m.draft.Channels[1].Value=25;
   m.draft.Master=Audio.Master(m.Selected().Id);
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
   if(m.MonitorGain(input)!=0||input.Monitoring||input.LiveMeter!=null)throw new Exception("Unexpected audio");
   input.Extras.UnionWith(new[]{"test-headphones","test-stream"});
   m.RememberInput(input,true);
   m.Save("Test");
   if(m.dirty||m.choices.Items.OfType<ToolStripMenuItem>().Count(x=>x.Checked)!=1||m.picker.Text!=m.selectedPreset.Name)throw new Exception("Header save failed");
  }
  using(var m=new Mixer()){
   if(m.presets[2].Master==null||m.presets[0].Master!=null||m.presets.Count!=3||m.presets[2].Name!="Test"||!m.presets[2].Channels.Exists(x=>x.Include))throw new Exception("Roundtrip failed");
   if(m.presets.Any(p=>p.Groups.Count!=1||p.Groups[0].Name!="Studio"))throw new Exception("Legacy group migration failed");
   m.LoadPreset(m.presets[0]);
   m.ToggleExpanded(m.draft.Groups.Single());
   if(m.dirty||m.presets.Any(p=>p.Groups[0].Expanded))throw new Exception("Shared collapse failed");
   m.LoadPreset(m.presets[1]);
   m.ToggleExpanded(m.draft.Groups.Single());
   if(m.dirty||m.presets.Any(p=>!p.Groups[0].Expanded))throw new Exception("Shared expand failed");
   if(m.presets[2].Channels[0].Value!=0.01f||m.Position(m.presets[2].Channels[1].Value)!=50)throw new Exception("Saved gain changed");
   m.LoadPreset(m.presets[2]);
   var input=new Port{Id="test-mic",Input=true};
   m.microphones.Add(input.Id,input);
   var headphones=new Port{Id="test-headphones",Output=true};
   var stream=new Port{Id="test-stream",Output=true,Stream=true};
   m.endpoints.Add(headphones.Id,headphones);
   int opens=0;
   Action<Port,Port> attach=(mic,sink)=>{
    if(mic!=input||!mic.Muted||mic.Volume!=50||mic.GainDb!=6||m.MonitorGain(mic)!=0)throw new Exception("Input opened with wrong level");
    mic.Extras.Add(sink.Id);opens++;
   };
   if(m.RestoreInputs(m.draft,attach)!=1||!input.Extras.SetEquals(new[]{headphones.Id}))throw new Exception("Missing output redirected");
   m.endpoints.Add(stream.Id,stream);
   if(m.RestoreInputs(m.draft,attach)!=0||m.RestoreInputs(m.draft,attach)!=0||opens!=2||input.Extras.Count!=2)throw new Exception("Input retry or duplicate");
   m.RemoveWire(input,stream);
   if(m.draft.InputRoutes.Single().Destinations.Single()!=headphones.Id||m.presets[2].InputRoutes.Single().Destinations.Count!=2)
    throw new Exception("Input deletion leaked");
   m.Connect(input,null);
   if(m.draft.InputRoutes.Count!=0||input.Extras.Count!=0)throw new Exception("Disconnect retained wires");
   m.LoadPreset(m.presets[2]);
   m.RestoreInputs(m.draft,attach);
   m.RestoreInputs(m.presets[0],attach);
   if(input.Extras.Count!=0||opens!=4)throw new Exception("Input links leaked across presets");
   m.microphones.Remove(input.Id);
   if(m.RestoreInputs(m.draft,attach)!=2||opens!=4)throw new Exception("Missing mic redirected");
   Console.WriteLine("Input restart, mute, gain, Stream, missing devices, removal and preset isolation OK");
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
   var layout=m.presets[2].Groups.Select(g=>g.Copy()).ToList();
   layout[0].Name="Shared studio";
   layout[0].Members.Add(new GroupMember{Id="Extra",Name="Extra"});
   layout[0].Members[0].Weight=0.25f;layout[0].Members[0].RestoreSound=true;
   m.SaveLayout(layout);
   if(!m.dirty||m.draft.Outputs[0].Value!=41||m.presets[2].Outputs[0].Value!=19||
      m.presets.Any(p=>p.Groups[0].Members[0].RestoreSound||p.Groups[0].Members[0].Weight!=1))
    throw new Exception("Shared group edit saved draft audio");
   Console.WriteLine("Header save, picker, app routes, output levels and isolated drafts OK");
   Console.WriteLine("Fractional and whole-number preset roundtrip OK");
   m.running=m.presets[2].Copy();
   if(m.NameAvailable("SPEAKERS",m.presets[2])||m.NameAvailable("",m.presets[2]))throw new Exception("Name validation failed");
   m.RenameSelected("  Studio & Games  ");
   if(m.presets.Count!=3||m.running.Name!="Studio & Games"||m.picker.Text!=m.running.Name||
      m.draft.Name!=m.running.Name||m.selectedPreset!=m.presets[2]||!m.dirty||
      m.draft.Outputs[0].Value!=41||m.presets[2].Outputs[0].Value!=19)throw new Exception("Rename changed draft or saved edits");
  }
  using(var m=new Mixer()){
   if(m.presets[2].Name!="Studio & Games"||m.presets[2].InputGains.Single().Db!=6)throw new Exception("Rename did not persist");
   if(m.presets.Any(p=>p.Groups.Single().Name!="Shared studio"||p.Groups[0].Members.Count!=3))throw new Exception("Group edit did not persist");
   m.SaveLayout(new System.Collections.Generic.List<SourceGroup>());
   if(m.presets.Any(p=>p.Groups.Count!=0))throw new Exception("Ungroup did not propagate");
   Console.WriteLine("Shared group migration, expand, edit, draft isolation and ungroup OK");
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
   var names=new[]{ProcessName(" ChatGPT.exe "),ProcessName("chatgpt.EXE")};
   m.SaveApps(names,new[]{"Discord"});
   m.ScanSessions();
   if(m.pinnedApps.Count!=1||!m.applications.ContainsKey("ChatGPT")||!m.applications["Discord"].Hidden||m.dirty)
    throw new Exception("App list or preset isolation failed");
   m.SaveApps(names,new[]{"Discord","ChatGPT"});
  }
  using(var m=new Mixer()){
   m.UpdateActivity();
   if(!m.AppNode("ChatGPT").Hidden||!m.AppNode("discord").Hidden)throw new Exception("Visibility persistence failed");
   m.SaveApps(m.pinnedApps,new string[0]);
   if(m.AppNode("ChatGPT").Hidden||m.AppNode("Discord").Hidden||m.pinnedApps.Count!=1)throw new Exception("Restore failed");
   Console.WriteLine("App visibility, duplicate names, rescan, restart and restore OK");
  }
  File.Delete(AppFile);
  File.Delete(file);
  File.Delete(file+".bak");
 }
}
sealed partial class Patchbay {
 public void ClickRemove(Port app){
  var button=RemoveButton(app);
  if(!CanRemove(app)||button.IntersectsWith(Mute(app))||!app.Box.Contains(button))throw new Exception("Remove layout");
  OnMouseDown(new MouseEventArgs(MouseButtons.Left,1,button.X+10,button.Y+10,0));
  if(CanRemove(app))throw new Exception("Removed app still separate");
 }
 public void CheckPinned(Port card,Port child){
  if(left[0]!=card||left.Contains(child))throw new Exception("Defaults collapse");
  var click=new MouseEventArgs(MouseButtons.Left,1,card.Box.X+35,card.Box.Y+16,0);
  OnMouseDown(click);
  if(left[0]!=card||left[1]!=child||!child.Child)throw new Exception("Defaults expansion");
  var more=Enumerable.Range(0,40).Select(i=>new Port{Name="Extra "+i}).ToList();
  Arrange(more,new Port[0],new Port[0]);
  scrollA=100;LayoutNodes();
  if(left[0]!=card||left.Last()!=visibleSources.Last())throw new Exception("Defaults scroll");
 }
}
class Test {
 [STAThread]static void Main(){Mixer.Smoke();}
}
