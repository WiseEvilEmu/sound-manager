using System;
using System.Linq;
using System.Collections.Generic;

sealed partial class Patchbay {
 public void CheckLayout(){
  var a=new Port{Name="One",Id="One",Volume=80};
  var b=new Port{Name="Two",Id="Two",Volume=40,Input=true};
  var group=new Port{Name="Test",Group=new SourceGroup(),Members=new List<Port>{a,b}};
  Groups.Add(group);
  Arrange(new[]{a},new[]{b},new Port[0]);
  if(left.Count!=1||left[0]!=group)throw new Exception("Consolidation failed");
  group.Group.Expanded=true;Reflow();
  if(left.Count!=3||left[1]!=a||left[2]!=b)throw new Exception("Expansion failed");
  showInputs=true;Reflow();
  if(left.Count!=3||left[0]!=group)throw new Exception("Mixed input group missing");
  Groups.Clear();Reflow();
  if(left.Count!=1||left[0]!=b)throw new Exception("Ungroup failed");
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
