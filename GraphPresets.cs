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
  choices.Items.Add("Stop active preset",null,(s,e)=>{Stop();graph.Notify(status);}).Enabled=running!=null;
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
  var add=new ToolStripMenuItem("Add app by name");
  var name=new ToolStripTextBox{AccessibleName="Process name",ToolTipText="Enter a process name and press Enter"};
  name.KeyDown+=(s,e)=>{
   if(e.KeyCode!=Keys.Enter)return;
   e.SuppressKeyPress=true;
   int before=draft.Channels.Count;
   Add(name.Text,70,false,true);
   if(draft.Channels.Count==before){graph.Notify("Enter a new process name.");return;}
   dirty=true;countdown=0;choices.Close();
  };
  add.DropDownItems.Add(name);
  levels.DropDownItems.Add(add);
  levels.DropDownItems.Add(new ToolStripSeparator());
  foreach(var channel in draft.Channels.OrderBy(c=>c.Name)){
   var item=new ToolStripMenuItem(channel.Name.Replace("&","&&")){Checked=channel.Include};
   item.Click+=(s,e)=>{channel.Include=!channel.Include;dirty=true;};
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
  var c=draft.Channels.Find(x=>Same(x.Name,node.Name));
  if(c==null){
   Add(node.Name,Gain(node.Volume),node.Muted,false);
   c=draft.Channels.Find(x=>Same(x.Name,node.Name));
  }
  c.RouteId=sink==null?"":sink.Id;
  c.ExtraOutputs.Clear();
  managedRoutes.Add(c.Name);dirty=true;
  if(running!=null&&Same(running.Name,draft.Name)){
   var active=running.Channels.Find(x=>Same(x.Name,c.Name));
   if(active!=null)active.RouteId=c.RouteId;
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
 partial void RecallGraph(Preset preset){
  routeError=null;
  foreach(var n in microphones.Values)RestoreGain(n,preset);
  var devices=Audio.Outputs().Where(d=>!Routing.Virtual(d)).ToList();
  var missing=new List<string>();
  foreach(var level in preset.Outputs){
   if(level.Id==preset.DeviceId)continue;
   if(devices.Any(x=>x.Id==level.Id))Audio.Master(level.Id,(int)level.Value,level.Muted);
   else missing.Add("output level");
  }
  foreach(var n in applications.Values){n.ClearCopies();n.Queued=false;n.Requested=null;n.Detached=false;}
  foreach(var c in preset.Channels.Where(x=>x.ExtraOutputs.Count>0&&!Same(x.Name,"System sounds"))){
   var node=AppNode(c.Name);
   foreach(string id in c.ExtraOutputs){
    if(devices.Any(d=>d.Id==id))node.Extras.Add(id);
    else missing.Add(c.Name+" (extra output)");
   }
  }
  // Only reset assignments previously managed by this editor.
  var assignments=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase);
  foreach(var name in managedRoutes)assignments[name]="";
  foreach(var c in preset.Channels.Where(x=>x.RouteId!=null))assignments[c.Name]=c.RouteId;
  managedRoutes.Clear();
  foreach(var entry in assignments){
   if(Same(entry.Key,"System sounds"))continue;
   var node=AppNode(entry.Key);
   Port destination=null;
   if(entry.Value!=""){
    managedRoutes.Add(entry.Key);
    var device=devices.Find(d=>d.Id==entry.Value);
    if(device==null){missing.Add(node.Name);continue;}
    destination=new Port{Id=device.Id,Name=device.Name,Output=true};
   }
   if(!SetRoute(node,destination))missing.Add(node.Name);
   else if(destination==null&&node.Requested==null)node.Queued=true;
  }
  if(missing.Count>0)routeError="Some settings could not be restored. Check "+string.Join(", ",missing)+".";
  countdown=0;
 }
}
