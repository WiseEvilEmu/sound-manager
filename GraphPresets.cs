using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Mixer {
 Button picker;
 readonly ContextMenuStrip choices=new ContextMenuStrip{ShowImageMargin=false,ShowCheckMargin=true,Font=new Font("Segoe UI",10)};
 Button quickSave,saveCopy,applySelection;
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
  picker=HeaderButton("",198,()=>choices.Show(picker,0,picker.Height));
  picker.AccessibleName="Select and apply preset";
  picker.AutoEllipsis=true;picker.UseMnemonic=false;
  picker.TextAlign=ContentAlignment.MiddleLeft;picker.Padding=new Padding(7,0,22,0);
  picker.Paint+=(s,e)=>TextRenderer.DrawText(e.Graphics,"▼",picker.Font,new Point(picker.Width-22,9),Color.White);
  choices.MinimumSize=new Size(198,0);
  graph.Disposed+=(s,e)=>choices.Dispose();
  quickSave=HeaderButton("Save",79,SaveGraph,true);
  saveCopy=HeaderButton("Save as…",91,SaveCopy);
  applySelection=HeaderButton("Apply",72,ApplyGraph);
  graph.Resize+=(s,e)=>PositionPicker();
  PositionPicker();
 }
 void PositionPicker(){
  int x=graph.Width/2-170;
  picker.SetBounds(x,18,198,34);
  quickSave.Location=new Point(x+209,18);
  saveCopy.Location=new Point(x+296,18);
  applySelection.Location=new Point(x+395,18);
 }
 partial void UpdatePicker(){
  if(graph==null)return;
  foreach(var n in microphones.Values)RestoreGain(n,draft);
  while(choices.Items.Count>0)choices.Items[0].Dispose();
  foreach(var p in presets){
   var option=new ToolStripMenuItem(p.Name.Replace("&","&&"));
   option.Checked=ReferenceEquals(p,library.SelectedItem);
   option.Click+=(s,e)=>BeginInvoke((Action)(()=>Run(()=>ChoosePreset(p))));
   choices.Items.Add(option);
  }
  picker.Text=draft.Name;
  quickSave.Text=dirty?"Save *":"Save";
  countdown=0;
 }
 void SaveGraph(){
  Save();
  if(!dirty)graph.Notify("Saved "+draft.Name+".");
 }
 void SaveCopy(){
  using(var dialog=new Form{Text="Save preset as",ClientSize=new Size(360,120),Font=Font,
   StartPosition=FormStartPosition.CenterParent,FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false}){
   var name=Place(new TextBox{Text=title.Text+" copy",MaxLength=80,AccessibleName="New preset name"},16,18,328,28,dialog);
   var cancel=Place(new Button{Text="Cancel",DialogResult=DialogResult.Cancel},148,66,92,34,dialog);
   var create=Place(new Button{Text="Save"},250,66,94,34,dialog);
   dialog.AcceptButton=create;dialog.CancelButton=cancel;
   create.Click+=(s,e)=>{
    if(name.Text.Trim()==""||presets.Any(p=>Same(p.Name,name.Text.Trim()))){
     MessageBox.Show(dialog,"Enter a unique preset name.");return;
    }
    dialog.DialogResult=DialogResult.OK;
   };
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
   title.Text=name.Text.Trim();SaveGraph();
  }
 }
 void ChoosePreset(Preset chosen){

  if(!ReferenceEquals(chosen,library.SelectedItem)){
   if(dirty){
    var result=MessageBox.Show(this,"Save changes to "+title.Text+" before switching?","Unsaved preset",
      MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button1);
    if(result==DialogResult.Cancel)return;
    if(result==DialogResult.Yes){Save();if(dirty)return;}
   }
   LoadPreset(presets.First(p=>Same(p.Name,chosen.Name)));
  }
  ApplyGraph();
 }
 void ApplyGraph(){
  if(target.SelectedIndex<0){
   graph.Notify("Output unavailable for "+draft.Name+". Choose another device in Preset mixer.");return;
  }
  ApplyMix();
  graph.Notify(routeError??("Applied "+title.Text+"."));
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
  foreach(var n in microphones.Values)RestoreGain(n,preset);
  var devices=Audio.Outputs().Where(d=>!Routing.Virtual(d)).ToList();
  var missing=new List<string>();
  foreach(var level in preset.Outputs){
   if(level.Id==preset.DeviceId)continue;
   if(devices.Any(x=>x.Id==level.Id))Audio.Master(level.Id,(int)level.Value,level.Muted);
   else missing.Add("output level");
  }
  foreach(var n in applications.Values){n.ClearCopies();n.Queued=false;n.Requested=null;n.Detached=false;}
  foreach(var c in preset.Channels.Where(x=>x.ExtraOutputs.Count>0)){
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
