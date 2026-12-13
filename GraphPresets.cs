using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Mixer {
 Button picker;
 string routeError;
 readonly ContextMenuStrip choices=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true,Font=new Font("Segoe UI",10)};
 Button quickSave,saveCopy,applySelection,windowsMixer;
 readonly HashSet<string> managedRoutes=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 Button HeaderButton(string caption,int width,Action click,bool primary=false){
  var b=new Button{Text=caption,Width=width,Height=34,Cursor=Cursors.Hand,
   FlatStyle=FlatStyle.Flat,Font=new Font("Segoe UI",9,FontStyle.Bold),
   ForeColor=primary?ink:Color.White,BackColor=primary?Color.FromArgb(82,232,187):Color.FromArgb(34,44,57)};
  b.FlatAppearance.BorderSize=0;
  b.Click+=(s,e)=>Run(click);
  graph.Controls.Add(b);
  return b;
 }
 void SetupPicker(){
  picker=HeaderButton("",198,()=>{UpdatePicker();choices.Show(picker,0,picker.Height);});
  picker.AccessibleName="Select and apply preset";
  picker.AutoEllipsis=true;picker.UseMnemonic=false;
  picker.TextAlign=ContentAlignment.MiddleLeft;picker.Padding=new Padding(7,0,22,0);
  picker.Paint+=(s,e)=>TextRenderer.DrawText(e.Graphics,"▼",picker.Font,new Point(picker.Width-22,9),Color.White);
  choices.MinimumSize=new Size(198,0);
  graph.Disposed+=(s,e)=>choices.Dispose();
  quickSave=HeaderButton("Save",79,SaveGraph,true);
  saveCopy=HeaderButton("Save as…",91,SaveCopy);
  applySelection=HeaderButton("Apply",72,ApplyGraph);
  windowsMixer=HeaderButton("Windows mixer",128,OpenWindowsMixer);
  graph.Resize+=(s,e)=>PositionPicker();
  PositionPicker();
 }
 void PositionPicker(){
  int x=graph.Width/2-204;
  picker.SetBounds(x,18,198,34);
  quickSave.Location=new Point(x+209,18);
  saveCopy.Location=new Point(x+296,18);
  applySelection.Location=new Point(x+395,18);
  windowsMixer.Location=new Point(graph.Width-262,18);
 }
 partial void RestoreInputGains(){
  foreach(var n in microphones.Values)RestoreGain(n,draft);
 }
 partial void PresetNotice(string message){graph.Notify(message);}
 partial void UpdatePicker(){
  if(graph==null)return;
  while(choices.Items.Count>0)choices.Items[0].Dispose();
  foreach(var p in presets){
   var option=new ToolStripMenuItem(p.Name.Replace("&","&&"));
   option.Checked=ReferenceEquals(p,selectedPreset);
   option.Click+=(s,e)=>BeginInvoke((Action)(()=>Run(()=>ChoosePreset(p))));
   choices.Items.Add(option);
  }
  choices.Items.Add(new ToolStripSeparator());
  var outputMenu=new ToolStripMenuItem("Preset output");
  foreach(var device in outputs){
   var item=new ToolStripMenuItem(device.Name.Replace("&","&&")){Checked=device.Id==draft.DeviceId};
   item.Click+=(s,e)=>Run(()=>{SelectPresetOutput(device);graph.Notify("Selected "+device.Name+". Apply to switch playback.");});
   outputMenu.DropDownItems.Add(item);
  }
  choices.Items.Add(outputMenu);
  choices.Items.Add(LevelOptions());
  var curves=new ToolStripMenuItem("Knob response");
  foreach(var label in new[]{"Linear","Quadratic","Cubic"}){
   int index=curves.DropDownItems.Count;
   var item=new ToolStripMenuItem(label){Checked=curve==index};
   item.Click+=(s,e)=>Run(()=>{
    System.IO.Directory.CreateDirectory(System.IO.Path.GetDirectoryName(file));
    System.IO.File.WriteAllText(file+".curve",index.ToString());
    foreach(var n in microphones.Values)n.Volume=(int)Math.Round(100*Math.Pow(Gain(n.Volume)/100.0,1.0/(index+1)));
    curve=index;countdown=0;
   });
   curves.DropDownItems.Add(item);
  }
  choices.Items.Add(curves);
  choices.Items.Add("Stop active preset",null,(s,e)=>{Stop();graph.Notify(status);}).Enabled=running!=null||recallLevels||manualLevels.Count>0;
  choices.Items.Add(new ToolStripSeparator());
  choices.Items.Add("Rename preset…",null,(s,e)=>BeginInvoke((Action)(()=>Run(RenamePreset))));
  var delete=choices.Items.Add("Delete preset…",null,(s,e)=>BeginInvoke((Action)(()=>Run(Remove))));
  delete.Enabled=presets.Count>1;
  picker.Text=draft.Name;
  quickSave.Text=dirty?"Save *":"Save";
  countdown=0;
 }
 ToolStripMenuItem LevelOptions(){
  var levels=new ToolStripMenuItem("Preset levels");
  var master=new ToolStripMenuItem("Include output volume"){Checked=draft.Master!=null,Enabled=CurrentOutput!=null};
  master.Click+=(s,e)=>Run(()=>{
   draft.Master=draft.Master==null?Audio.Master(Selected().Id):null;
   dirty=true;
  });
  levels.DropDownItems.Add(master);
  levels.DropDownItems.Add("Capture app levels",null,(s,e)=>Run(()=>{CaptureLevels();graph.Notify(status);countdown=0;}));
  levels.DropDownItems.Add(new ToolStripSeparator());
  foreach(var channel in draft.Channels.OrderBy(c=>c.Name)){
   var item=new ToolStripMenuItem(channel.Name.Replace("&","&&")){Checked=channel.Include};
   item.Click+=(s,e)=>{channel.Include=!channel.Include;dirty=true;PublishLevels();};
   levels.DropDownItems.Add(item);
  }
  return levels;
 }
 void SaveGraph(){
  Save();
  if(!dirty)graph.Notify("Saved "+draft.Name+".");
 }
 void SaveCopy(){
  string name=PromptPresetName(null);
  if(name==null)return;
  Save(name);graph.Notify("Saved "+draft.Name+".");
 }
 void ChoosePreset(Preset chosen){
  if(!ReferenceEquals(chosen,selectedPreset)){
   if(dirty){
    var result=MessageBox.Show(this,"Save changes to "+draft.Name+" before switching?","Unsaved preset",
      MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1);
    if(result==DialogResult.Cancel)return;
    if(result==DialogResult.Yes){Save();if(dirty)return;}
   }
   // Close the previous preset's sends before loading a different input gain.
   inputRecallEnabled=false;
   foreach(var n in microphones.Values)n.Disconnect();
   LoadPreset(presets.First(p=>Same(p.Name,chosen.Name)));
  }
  ApplyGraph();
 }
 void ApplyGraph(){
  if(CurrentOutput==null){
   graph.Notify("Output unavailable for "+draft.Name+". Choose Preset output in the dropdown.");return;
  }
  ApplyMix();
  graph.Notify(routeError??("Applied "+draft.Name+"."));
 }
 void RecordRoute(Port node,Port sink){
  var c=GetOrAddChannel(draft,node.Name,Gain(node.Volume),node.Muted);
  bool reconnect=c.Detached;
  c.RouteId=sink==null?"":sink.Id;
  c.Detached=false;
  node.ObservedDefault=false;
  node.IdleTarget=sink==null?draft.DeviceId:sink.Id;
  c.ExtraOutputs.Clear();
  managedRoutes.Add(c.Name);dirty=true;
  if(running!=null&&Same(running.Name,draft.Name)){
   var active=running.Channels.Find(x=>Same(x.Name,c.Name));
   if(active!=null)active.RouteId=c.RouteId;
  }
  if(reconnect){
   c.Muted=node.Muted=false;
   manualLevels.Add(c.Name);
   PublishLevels();
   SetSessionMute(c.Name,false);
   if(running!=null&&Same(running.Name,draft.Name)){
    running.Channels.RemoveAll(x=>Same(x.Name,c.Name));
    running.Channels.Add(c.Copy());
   }
  }
 }
 partial void CaptureWires(Preset preset){
  // Explicit drags, queued connections and monitor sends are already in the draft.
  // Also remember visible Windows sessions without converting the default to a pin.
  foreach(var n in applications.Values){
   if(n.Hidden||n.Detached||Same(n.Name,"System sounds"))continue;
   if(HasDefaults&&Inherits(n))continue;
   string route="";
   if(n.Routes.Count==1){
    Port dest;
    if(!endpoints.TryGetValue(n.Routes.Single(),out dest)||dest.Stream||dest.Virtual)continue;
    if(!dest.Default)route=dest.Id;
   }else if(n.Routes.Count!=0||!n.ObservedDefault)continue;
   var c=GetOrAddChannel(preset,n.Name,Gain(n.Volume),n.Muted);
   if(c.RouteId==null)c.RouteId=route;
  }
 }
 void RememberOutput(Port node,Level level){
  if(node.Id==draft.DeviceId){
   draft.Master=level;
  }else{
   draft.Outputs.RemoveAll(x=>x.Id==node.Id);
   draft.Outputs.Add(new DeviceLevel{Id=node.Id,Value=level.Value,Muted=level.Muted});
  }
  dirty=true;
 }
 void RestoreStartupWires(){
  inputRecallEnabled=draft.DeviceId==Audio.Current(1);
  defaultsEnabled=inputRecallEnabled;
  if(!inputRecallEnabled){
   graph.Notify("No preset matches the current output. Choose a preset to restore connections.");return;
  }
  // Restore connections without switching Windows defaults or writing master levels.
  var missing=new List<string>();
  RestoreAppWires(draft,missing);
  if(RestoreInputs(draft,AttachInput)>0)missing.Add("microphone connections");
  ArrangeGroups();
  graph.Notify(missing.Count==0?"Restored connections for "+draft.Name+".":
   "Unavailable connections: "+string.Join(", ",missing)+". Reconnect devices and click Refresh.");
 }
 partial void RecallGraph(Preset preset){
  routeError=null;
  foreach(var n in microphones.Values)RestoreGain(n,preset);
  var devices=Audio.Outputs().Where(d=>!Routing.Virtual(d)).ToList();
  var missing=new List<string>();
  inputRecallEnabled=true;
  if(preset.InputRoutes.Count>0)GraphInputs();
  foreach(var level in preset.Outputs){
   if(level.Id==preset.DeviceId)continue;
   if(devices.Any(x=>x.Id==level.Id))Audio.Master(level.Id,(int)level.Value,level.Muted);
   else missing.Add("output level");
  }
  RestoreAppWires(preset,missing);
  if(RestoreInputs(preset,AttachInput)>0)missing.Add("microphone connections (reconnect and click Refresh)");
  ArrangeGroups();
  if(missing.Count>0)routeError="Some settings could not be restored. Check "+string.Join(", ",missing)+".";
 }
 void RestoreAppWires(Preset preset,List<string> missing){
  var previous=new HashSet<string>(managedRoutes,StringComparer.OrdinalIgnoreCase);
  managedRoutes.Clear();
  foreach(var n in applications.Values.Where(x=>x.Detached))ReleaseDisconnect(n);
  defaultsEnabled=true;routedDefaults.Clear();defaultLevels.Clear();
  recallLevels=true;manualLevels.Clear();PublishLevels();
  foreach(var n in applications.Values){n.Disconnect();n.Detached=false;n.Inherited=false;}
  // Cancel stale queued assignments before scanning for newly active apps.
  ScanSessions();
  foreach(var c in preset.Channels){
   var node=AppNode(c.Name);
   if(node.Inherited)continue;
   node.Detached=c.Detached;
   if(node.Detached)continue;
   if(Same(c.Name,"System sounds"))continue;
   if(c.RouteId!=null)node.IdleTarget=c.RouteId==""?preset.DeviceId:c.RouteId;
   foreach(string id in c.ExtraOutputs){
    node.Extras.Add(id);
    if(!endpoints.ContainsKey(id))missing.Add(c.Name+" (extra output)");
   }
  }
  // Only reset assignments previously managed by this editor.
  var assignments=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var name in previous)assignments[name]="";
  foreach(var c in preset.Channels.Where(x=>x.RouteId!=null))assignments[c.Name]=c.RouteId;
  foreach(var entry in assignments){
   if(Same(entry.Key,"System sounds"))continue;
   var node=AppNode(entry.Key);
   if(node.Detached)continue;
   if(node.Inherited&&preset.Defaults.RouteId!=null)continue;
   Port destination=null;
   if(entry.Value!=""){
    managedRoutes.Add(entry.Key);
    if(!endpoints.TryGetValue(entry.Value,out destination)||destination.Unavailable){
     node.Requested=entry.Value;node.Queued=true;missing.Add(node.Name);continue;
    }
   }
   if(destination==null&&!previous.Contains(node.Name)&&node.Routes.SetEquals(new[]{preset.DeviceId}))continue;
   if(!SetRoute(node,destination))missing.Add(node.Name);
   else if(destination==null&&node.Requested==null)node.Queued=true;
  }
  foreach(var node in applications.Values)ReconcileCopies(node);
  countdown=0;
 }
}
