using System;
using System.Collections.Generic;
using System.Drawing;
using System.Linq;
using System.Windows.Forms;

partial class Mixer {
 static bool SameSource(GroupMember a,GroupMember b){return a.Input==b.Input&&Same(a.Id,b.Id);}
 // Share the layout, but keep balance and mute restoration local to each mix.
 static List<SourceGroup> LayoutFor(List<SourceGroup> layout,Preset preset){
  var previous=preset.Groups.SelectMany(g=>g.Members).ToList();
  var result=layout.Select(g=>g.Copy()).ToList();
  foreach(var member in result.SelectMany(g=>g.Members)){
   var old=previous.Find(m=>SameSource(m,member));
   member.Weight=old==null?1:old.Weight;
   member.RestoreSound=old!=null&&old.RestoreSound;
  }
  return result;
 }
 partial void ShareExistingGroups(){
  // Merge legacy layouts in saved order. A source can belong to only one group.
  var layout=new List<SourceGroup>();
  foreach(var group in presets.SelectMany(p=>p.Groups)){
   var dest=layout.Find(g=>Same(g.Name,group.Name));
   var additions=group.Members.Where(m=>!layout.Any(g=>g.Members.Any(x=>SameSource(m,x)))).ToList();
   if(dest==null){
    if(additions.Count<2)continue;
    dest=new SourceGroup{Name=group.Name,Expanded=group.Expanded};
    layout.Add(dest);
   }
   dest.Members.AddRange(additions);
  }
  foreach(var p in presets)p.Groups=LayoutFor(layout,p);
 }
 void SaveLayout(List<SourceGroup> layout){
  // Write from saved presets so layout changes never commit unsaved audio edits.
  var next=presets.Select(p=>p.Copy()).ToList();
  foreach(var p in next)p.Groups=LayoutFor(layout,p);
  WritePresets(next);
  for(int i=0;i<presets.Count;i++)presets[i].Groups=next[i].Groups;
  draft.Groups=layout;
  ArrangeGroups();
 }
 void ToggleExpanded(SourceGroup group){
  var layout=draft.Groups.ToList();
  int index=layout.IndexOf(group);
  if(index<0)return;
  var updated=group.Copy();updated.Expanded=!group.Expanded;
  layout[index]=updated;
  SaveLayout(layout);
 }
 readonly Dictionary<SourceGroup,Port> groupNodes=new Dictionary<SourceGroup,Port>();
 static bool Matches(GroupMember m,Port n){return m.Input==n.Input&&Same(m.Id,n.Id);}
 static bool Adjustable(Port n){return !n.Detached&&!n.Unavailable&&(!n.Input||n.Monitoring);}
 void ArrangeGroups(){
  foreach(var old in groupNodes.Keys.Except(draft.Groups).ToList())groupNodes.Remove(old);
  var grouped=new List<Port>();
  foreach(var group in draft.Groups){
   Port node;
   if(!groupNodes.TryGetValue(group,out node)){
    node=new Port{Group=group,Name=group.Name,Id=group.Name};
    groupNodes.Add(group,node);
   }
   node.Members=new List<Port>();
   foreach(var member in group.Members){
    Port child;
    if(!member.Input)child=AppNode(member.Id);
    else if(!microphones.TryGetValue(member.Id,out child))
     child=new Port{Id=member.Id,Name=member.Name,Input=true,Unavailable=true};
    node.Members.Add(child);
   }
   Summarize(node);
   grouped.Add(node);
  }
  graph.Groups=grouped;
  ArrangeDefaults();
  graph.Arrange(applications.Values,microphones.Values,endpoints.Values);
 }
 static void Summarize(Port node){
  node.Signal.Level=node.Signal.Hold=0;
  node.Routes.Clear();
  int max=0,available=0,muted=0;
  foreach(var child in node.Members){
   node.Routes.UnionWith(child.Connected);
   node.Signal.Level=Math.Max(node.Signal.Level,child.Signal.Level);
   node.Signal.Hold=Math.Max(node.Signal.Hold,child.Signal.Hold);
   if(!Adjustable(child))continue;
   available++;if(child.Muted)muted++;
   max=Math.Max(max,child.Volume);
  }
  node.Volume=max;node.Muted=available>0&&muted==available;
 }
 // Anchor ratios to the last individual mix, not successive rounded knob values.
 static void ScaleGroup(Port node,int value,bool mute,Action<Port,int,bool> write){
  var members=node.Members.Where(Adjustable).ToList();
  if(members.Count==0)return;
  int max=members.Max(p=>p.Volume);
  bool restore=members.All(p=>p.Muted);
  bool haveMask=members.Any(p=>node.Group.Members.First(m=>Matches(m,p)).RestoreSound);
  bool reset=max>0&&members.Any(p=>{
   var item=node.Group.Members.First(m=>Matches(m,p));
   return (int)Math.Round(max*item.Weight)!=p.Volume;
  });
  foreach(var p in members){
   var item=node.Group.Members.First(m=>Matches(m,p));
   if(mute){
    if(!restore)item.RestoreSound=!p.Muted;
    if(restore?(!haveMask||item.RestoreSound):!p.Muted)write(p,p.Volume,true);
    if(restore)item.RestoreSound=false;
   }else{
    if(reset)item.Weight=p.Volume/(float)max;
    int next=(int)Math.Round(value*item.Weight);
    if(next!=p.Volume)write(p,next,false);
   }
  }
  Summarize(node);
 }
 void ChangeGroup(Port node,int value,bool mute){
  if(!node.Members.Any(Adjustable)){graph.Notify("Connect an input to control its monitor level.");return;}
  ScaleGroup(node,value,mute,Turn);
  graph.Notify(node.Name+"   /   "+node.Members.Count(Adjustable)+" linked levels. Inactive microphone monitors stay off.");
 }
 void RouteGroup(Port node,Port dest){
  var members=node.Members.Where(x=>!x.Unavailable).ToList();
  var mics=members.Where(x=>x.Input).ToList();
  if(dest!=null&&mics.Count>0){
   string msg="Open and monitor these inputs on "+dest.Name+"?\n\n"+string.Join("\n",mics.Select(x=>x.Name))+
    "\n\nUse headphones to avoid feedback. Saved connections reopen automatically. Choose No to route only apps or Cancel to leave the group unchanged.";
   var answer=MessageBox.Show(this,msg,"Group monitoring",MessageBoxButtons.YesNoCancel,MessageBoxIcon.Question,MessageBoxDefaultButton.Button2);
   if(answer==DialogResult.Cancel)return;
   if(answer==DialogResult.No)members.RemoveAll(x=>x.Input);
  }
  var system=members.Find(x=>!x.Input&&Same(x.Name,"System sounds"));
  if(system!=null){
   if(!ConnectSystem(system,dest))return;
   members.Remove(system);
  }
  var failed=new List<string>();
  foreach(var p in members){
   if(!SetRoute(p,dest,true)){failed.Add(p.Name);continue;}
   if(!p.Input){p.ClearCopies();RecordRoute(p,dest);}
  }
  Summarize(node);
  int count=members.Count+(system==null?0:1);
  int skipped=node.Members.Count-count;
  graph.Notify(node.Name+"   /   "+(count-failed.Count)+(dest==null?" reset":" assigned to "+dest.Name)+
   (skipped>0?"   ·   "+skipped+" skipped":"")+(failed.Count>0?"   ·   Failed: "+string.Join(", ",failed):""));
 }
 void EditGroup(SourceGroup existing){
  var selected=existing==null?new SourceGroup():existing.Copy();
  var other=draft.Groups.Where(g=>g!=existing).SelectMany(g=>g.Members).ToList();
  var options=applications.Values.Concat(microphones.Values).Where(p=>!other.Any(m=>Matches(m,p)))
   .OrderBy(p=>p.Input).ThenBy(p=>p.Name).Select(p=>selected.Members.FirstOrDefault(m=>Matches(m,p))??
     new GroupMember{Id=p.Id,Name=p.Name,Input=p.Input}).ToList();
  options.AddRange(selected.Members.Except(options).ToList());
  using(var f=new Form{Text=existing==null?"Create group":"Edit group",StartPosition=FormStartPosition.CenterParent,
    ClientSize=new Size(510,535),FormBorderStyle=FormBorderStyle.FixedDialog,MinimizeBox=false,MaximizeBox=false,
    Font=Font,BackColor=Color.FromArgb(21,27,36),ForeColor=Color.White}){
   Caption("Group name",22,16,456,26,10,true,f);
   var name=Place(new TextBox{Text=selected.Name,MaxLength=40,AccessibleName="Group name"},22,49,466,30,f);
   Caption("Choose apps and inputs",22,91,466,26,11,true,f);
   Caption("Sources already in another group are hidden.",22,120,466,24,9,false,f);
   var list=Place(new CheckedListBox{CheckOnClick=true,IntegralHeight=false,BorderStyle=BorderStyle.None,
     Font=new Font("Segoe UI",11),BackColor=Color.FromArgb(34,44,57),ForeColor=Color.White,AccessibleName="Group members"},22,155,466,265,f);
   foreach(var item in options)list.Items.Add((item.Input?"Input    ·    ":"App      ·    ")+item.Name+
    (!item.Input&&hiddenApps.Contains(item.Id)?" (hidden)":"") ,selected.Members.Contains(item));
   var feedback=Caption("Group changes are saved automatically across all presets.",22,426,466,32,9,false,f);
   var ok=Place(new Button{Text=existing==null?"Create group":"Update group",FlatStyle=FlatStyle.Flat,BackColor=Color.FromArgb(82,232,187),ForeColor=ink},348,477,140,37,f);
   var cancel=Place(new Button{Text="Cancel",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.Cancel},244,477,92,37,f);
   if(existing!=null)Place(new Button{Text="Ungroup",FlatStyle=FlatStyle.Flat,DialogResult=DialogResult.No},22,477,108,37,f);
   f.AcceptButton=ok;f.CancelButton=cancel;
   ok.Click+=(s,e)=>{
    selected.Name=name.Text.Trim();feedback.ForeColor=Color.Orange;
    if(selected.Name.Length==0||draft.Groups.Any(g=>g!=existing&&Same(g.Name,selected.Name))){
     feedback.Text="Give this group a unique name.";return;
    }
    if(list.CheckedIndices.Count<2){feedback.Text="Choose at least two sources.";return;}
    selected.Members=list.CheckedIndices.Cast<int>().Select(i=>options[i]).ToList();
    f.DialogResult=DialogResult.OK;
   };
   var result=f.ShowDialog(this);
   var layout=draft.Groups.ToList();
   if(result==DialogResult.No)layout.Remove(existing);
   else if(result==DialogResult.OK){
    if(existing!=null)layout[layout.IndexOf(existing)]=selected;
    else layout.Insert(0,selected);
   }else return;
   SaveLayout(layout);
   graph.ShowGroup(result==DialogResult.OK?selected:null);
   graph.Notify("Group layout saved for all presets.");
  }
 }
}

sealed partial class Patchbay {
 public List<Port> Groups=new List<Port>();
 public Action<SourceGroup> EditGroup,ToggleGroup;
 readonly Rectangle groupButton=new Rectangle(302,85,100,30);
 List<Port> visibleSources=new List<Port>();
 public void ShowGroup(SourceGroup group){
  scrollA=0;LayoutNodes();
  int i=visibleSources.FindIndex(n=>n.Group==group);
  if(i>=SourceRows){scrollA=i;LayoutNodes();}
 }
 public void RevealApp(Port app){
  int i=visibleSources.FindIndex(n=>n==app);
  if(i<0)i=visibleSources.FindIndex(n=>n.Members!=null&&n.Members.Contains(app));
  if(i>=0&&(i<scrollA||i>=scrollA+SourceRows)){scrollA=i;LayoutNodes();}
 }
 List<Port> Consolidate(){
  // Keep inputs above idle apps so a long preset doesn't bury the microphones.
  var all=apps.Concat(inputs).OrderBy(n=>n.Input?1:n.Routes.Count>0?0:2);
  var result=new List<Port>();
  var hidden=new HashSet<Port>();
  foreach(var n in all)n.Child=false;
  if(Defaults!=null){
   foreach(var member in Defaults.Members){
    hidden.Add(member);
    if(Defaults.Group.Expanded&&!member.Hidden){member.Child=true;result.Add(member);}
   }
  }
  foreach(var group in Groups){
   if(group.Members.All(m=>m.Hidden))continue;
   result.Add(group);
   foreach(var member in group.Members){
    hidden.Add(member);
    if(group.Group.Expanded&&!member.Hidden){member.Child=true;result.Add(member);}
   }
  }
  result.AddRange(all.Where(n=>!hidden.Contains(n)));
  return result;
 }
 static Rectangle EditButton(Port n){return new Rectangle(n.Box.Left+164,Mute(n).Top,43,24);}
 void GroupTitle(Graphics g,Port n){
  var r=n.Box;
  int y=Mute(n).Top-3;
  T(g,(n.Group.Expanded?"▼  ":"▶  ")+n.Name,bold,mint,r.X+15,y,117,30);
  T(g,n.Members.Count.ToString(),mono,sub,r.X+133,y,28,30,true);
  Chip(g,EditButton(n),n==Defaults?"Apps":"Edit",false);
 }
}
