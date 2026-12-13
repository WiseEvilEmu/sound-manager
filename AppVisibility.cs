using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Windows.Forms;

partial class Mixer {
 // Graph visibility is independent of saved levels, routing and active sessions.
 readonly HashSet<string> pinnedApps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 readonly HashSet<string> hiddenApps=new HashSet<string>(StringComparer.OrdinalIgnoreCase);
 static string AppFile{get{return Path.GetFullPath(file)+".apps";}}
 static string ProcessName(string value){
  string name=value.Trim();
  if(name.EndsWith(".exe",StringComparison.OrdinalIgnoreCase))name=name.Substring(0,name.Length-4).Trim();
  if(name.Length==0||name=="."||name==".."||name.IndexOfAny(Path.GetInvalidFileNameChars())>=0)
   throw new ArgumentException("Enter a process name such as ChatGPT.exe, without a folder path.");
  return name;
 }
 void LoadApps(){
  if(!File.Exists(AppFile))return;
  foreach(string line in File.ReadAllLines(AppFile)){
   if(line.Length<2)continue;
   string name=line.Substring(1);
   if(line[0]=='+')pinnedApps.Add(name);
   if(line[0]=='-')hiddenApps.Add(name);
  }
  foreach(string name in pinnedApps)AppNode(name);
 }
 void SaveApps(IEnumerable<string> pinned,IEnumerable<string> hidden){
  var keep=new HashSet<string>(pinned,StringComparer.OrdinalIgnoreCase);
  var hide=new HashSet<string>(hidden,StringComparer.OrdinalIgnoreCase);
  string path=AppFile;
  Directory.CreateDirectory(Path.GetDirectoryName(path));
  File.WriteAllLines(path+".tmp",keep.Select(x=>"+"+x).Concat(hide.Select(x=>"-"+x)));
  if(File.Exists(path))File.Replace(path+".tmp",path,null);
  else File.Move(path+".tmp",path);
  pinnedApps.Clear();pinnedApps.UnionWith(keep);
  hiddenApps.Clear();hiddenApps.UnionWith(hide);
  foreach(string name in keep)AppNode(name);
  foreach(var n in applications.Values)n.Hidden=hide.Contains(n.Name);
  ArrangeGroups();
 }
 void RemoveApp(Port app){
  if(app.Input||app.Output||app.Group!=null||Inherits(app))return;
  bool system=Same(app.Name,"System sounds");
  var group=draft.Groups.Find(g=>g.Members.Any(m=>Matches(m,app)));
  if(group!=null){
   string consequence=group.Members.Count==2?" This will ungroup the remaining source.":"";
   if(MessageBox.Show(this,"Remove "+app.Name+" from "+group.Name+" across all presets?"+consequence+
     "\n\nOnly this preset’s app settings will be reset to Defaults.","Return to Defaults",
     MessageBoxButtons.YesNo,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2)!=DialogResult.Yes)return;
   var layout=draft.Groups.Select(g=>g.Copy()).ToList();
   var updated=layout[draft.Groups.IndexOf(group)];
   updated.Members.RemoveAll(m=>Matches(m,app));
   if(updated.Members.Count<2)layout.Remove(updated);
   SaveLayout(layout);
  }
  if(pinnedApps.Contains(app.Name))SaveApps(pinnedApps.Where(name=>!Same(name,app.Name)),hiddenApps);
  // Keep an explicit Windows reset for apps that have no session until a later launch.
  draft.Channels.RemoveAll(c=>Same(c.Name,app.Name));
  GetOrAddChannel(draft,app.Name,Gain(app.Volume),app.Muted).RouteId=system?null:"";
  if(running!=null&&Same(running.Name,draft.Name))running.Channels.RemoveAll(c=>Same(c.Name,app.Name));
  manualLevels.Remove(app.Name);managedRoutes.Remove(app.Name);
  if(app.Detached)ReleaseDisconnect(app);
  routedDefaults.ExceptWith(app.Processes);
  app.ClearCopies();app.Requested=null;app.Queued=false;app.Detached=false;
  defaultsEnabled=true;dirty=true;
  defaultLevels.Clear();PublishLevels();
  if(!system&&string.IsNullOrEmpty(draft.Defaults.RouteId)){
   if(!SetRoute(app,null))return;
   app.Queued=app.Requested==null;
  }
  app.Inherited=HasDefaults;
  ScanSessions();
  UpdatePicker();
  graph.Notify(app.Name+" now follows Defaults. Save to keep this change.");
 }
 IEnumerable<string> RunningApps(){
  var names=new SortedSet<string>(StringComparer.OrdinalIgnoreCase);
  foreach(var p in Process.GetProcesses()){
   using(p){
    try{
     if(p.Id!=selfId&&p.MainWindowHandle!=IntPtr.Zero)names.Add(p.ProcessName);
    }catch(InvalidOperationException){}catch(System.ComponentModel.Win32Exception){}
   }
  }
  return names;
 }
 void ManageApps(){
  var keep=new HashSet<string>(pinnedApps,StringComparer.OrdinalIgnoreCase);
  var names=applications.Keys.Concat(hiddenApps).Concat(draft.Channels.Select(c=>c.Name))
   .Distinct(StringComparer.OrdinalIgnoreCase).OrderBy(x=>x).ToList();
  string focus=null;
  using(var dialog=new Form{Text="Manage apps",StartPosition=FormStartPosition.CenterParent,
    ClientSize=new Size(480,510),FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,
    Font=Font,BackColor=Color.FromArgb(21,27,36),ForeColor=Color.White}){
   Caption("Add a running app or type its process name",22,15,436,28,11,true,dialog);
   var entry=Place(new ComboBox{AccessibleName="Process name",MaxLength=255,AutoCompleteMode=AutoCompleteMode.Suggest,
    AutoCompleteSource=AutoCompleteSource.ListItems},22,52,330,30,dialog);
   entry.Items.AddRange(RunningApps().ToArray());
   var add=Place(new Button{Text="Add",FlatStyle=FlatStyle.Flat},364,49,94,32,dialog);
   var message=Caption("Try ChatGPT.exe or Spotify.exe",22,86,436,26,9,false,dialog);
   Caption("Show on the graph",22,119,296,30,11,true,dialog);
   var show=Place(new Button{Text="Show all",FlatStyle=FlatStyle.Flat},364,117,94,30,dialog);
   var list=Place(new CheckedListBox{CheckOnClick=true,IntegralHeight=false,BorderStyle=BorderStyle.None,
    Font=new Font("Segoe UI",11),BackColor=Color.FromArgb(34,44,57),ForeColor=Color.White,
    AccessibleName="Visible apps",HorizontalScrollbar=true},22,157,436,227,dialog);
   foreach(string name in names)list.Items.Add(name,!hiddenApps.Contains(name));
   Caption("Add keeps an app separate from Defaults across presets. Unchecking only hides it. Hidden apps still respond to their group.",22,390,436,48,9,false,dialog);
   var cancel=Place(new Button{Text="Cancel",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel},236,452,98,36,dialog);
   var done=Place(new Button{Text="Done",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(82,232,187),ForeColor=ink},345,452,113,36,dialog);
   dialog.CancelButton=cancel;
   entry.KeyDown+=(s,e)=>{if(e.KeyCode==Keys.Enter){e.SuppressKeyPress=true;add.PerformClick();}};
   add.Click+=(s,e)=>{
    string name;
    try{name=ProcessName(entry.Text);}
    catch(ArgumentException ex){message.Text=ex.Message;message.ForeColor=Color.Orange;return;}
    int index=names.FindIndex(x=>Same(x,name));
    if(index<0){names.Add(name);index=list.Items.Add(name,true);}
    else list.SetItemChecked(index,true);
    focus=names[index];keep.Add(focus);list.SelectedIndex=index;
    message.Text=focus+" will have its own controls. Click Done to save.";
    message.ForeColor=Color.FromArgb(82,232,187);entry.Text="";
   };
   show.Click+=(s,e)=>{for(int i=0;i<names.Count;i++)list.SetItemChecked(i,true);};
   done.Click+=(s,e)=>Run(()=>{
    keep.UnionWith(names.Where((x,i)=>hiddenApps.Contains(x)&&list.GetItemChecked(i)));
    SaveApps(keep,names.Where((x,i)=>!list.GetItemChecked(i)));
    dialog.DialogResult=DialogResult.OK;
   });
   if(dialog.ShowDialog(this)!=DialogResult.OK)return;
  }
  if(focus!=null&&!hiddenApps.Contains(focus))graph.RevealApp(AppNode(focus));
  graph.Notify("App list saved across presets. Playback unchanged.");
 }
}
