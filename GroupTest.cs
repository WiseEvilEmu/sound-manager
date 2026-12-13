using System;
using System.Linq;
using System.Collections.Generic;

sealed partial class Patchbay {
 public void CheckLayout(){
  var a=new Port{Name="One",Id="One",Volume=80};
  a.Routes.Add("speakers");
  var b=new Port{Name="Two",Id="Two",Volume=40,Input=true};
  var group=new Port{Name="Test",Group=new SourceGroup(),Members=new List<Port>{a,b}};
  Groups.Add(group);
  Arrange(new[]{a},new[]{b},new Port[0]);
  if(left.Count!=1||left[0]!=group)throw new Exception("Consolidation failed");
  group.Group.Expanded=true;LayoutNodes();
  if(left.Count!=3||left[1]!=a||left[2]!=b)throw new Exception("Expansion failed");
  a.Hidden=true;Arrange(new[]{a},new[]{b},new Port[0]);
  if(!left.SequenceEqual(new[]{group,b})||group.Members.Count!=2||!a.Routes.Contains("speakers"))throw new Exception("Hidden group member leaked or lost routing");
  a.Hidden=false;Arrange(new[]{a},new[]{b},new Port[0]);
  Groups.Clear();LayoutNodes();
  if(!left.SequenceEqual(new[]{a,b})||a.Child||b.Child)throw new Exception("Combined sources missing");
  var many=Enumerable.Range(1,10).Select(i=>new Port{Name="App "+i}).ToList();
  many[0].Routes.Add("speakers");
  Arrange(many,new[]{b},new Port[0]);
  if(left.Count!=11||left[1]!=b||left.Last().Box.Bottom>=Height-44||!Compact(b))throw new Exception("Compact layout failed");
  Height=660;
  if(left.Count>=11)throw new Exception("Overflow not detected");
  scrollA=100;LayoutNodes();
  if(left.Last()!=visibleSources.Last()||left.Last().Box.Bottom>=Height-44)throw new Exception("Last source unreachable");
  foreach(var n in left)if(!n.Box.Contains(Dial(n))||!n.Box.Contains(Mute(n)))throw new Exception("Controls clipped");
  scrollA=0;LayoutNodes();
  ChangeGain=(n,v)=>n.SetGain(v);
  var box=GainBox(b);
  if(!b.Box.Contains(box)||box.IntersectsWith(Mute(b)))throw new Exception("Gain layout");
  int x=box.Left+12,y=box.Top+8;
  OnMouseWheel(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.None,0,x,y,120));
  if(b.GainDb!=1||scrollA!=0)throw new Exception("Gain wheel failed");
  OnMouseDown(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,x,y,0));
  OnMouseMove(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,0,x,y-260,0));
  OnMouseUp(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Left,1,x,y-260,0));
  if(b.GainDb!=24||b.Volume!=40)throw new Exception("Gain drag failed");
  OnMouseDown(new System.Windows.Forms.MouseEventArgs(System.Windows.Forms.MouseButtons.Right,1,x,y,0));
  if(b.GainDb!=0||b.InputScale!=1)throw new Exception("Gain reset failed");
 }
}
partial class Mixer {
 public static void CheckGroups(){
  var a=new Port{Name="One",Id="One",Volume=80};
  var b=new Port{Name="Two",Id="Two",Volume=40,Muted=true};
  var mic=new Port{Name="Mic",Id="Mic",Volume=19,Input=true};
  var group=new Port{Name="Test",Group=new SourceGroup(),Members=new List<Port>{a,b,mic}};
  foreach(var n in group.Members)group.Group.Members.Add(new GroupMember{Id=n.Id,Name=n.Name,Input=n.Input});
  Action<Port,int,bool> write=(p,v,m)=>{if(p.Input)throw new Exception("Unexpected microphone write");if(m)p.Muted=!p.Muted;else p.Volume=v;};
  a.Routes.Add("one");b.Routes.Add("two");a.Signal.Feed(0.5f);b.Signal.Feed(0.02f);
  Summarize(group);
  if(group.Signal.Level!=a.Signal.Level||group.Routes.Count!=2||group.Volume!=80)throw new Exception("Group summary failed");
  for(int i=80;i>=0;i--)ScaleGroup(group,i,false,write);
  for(int i=1;i<=80;i++)ScaleGroup(group,i,false,write);
  if(a.Volume!=80||b.Volume!=40)throw new Exception("Group balance changed");
  ScaleGroup(group,80,true,write);
  if(!a.Muted||!b.Muted)throw new Exception("Group mute failed");
  ScaleGroup(group,80,true,write);
  if(a.Muted||!b.Muted)throw new Exception("Individual mute lost");
  using(var graph=new Patchbay{Size=new System.Drawing.Size(1240,740)})graph.CheckLayout();
  Console.WriteLine("Group balance, mute memory, meter, routes, layout and inactive input isolation OK");
 }
}
