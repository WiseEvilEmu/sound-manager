using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Linq;
using System.Windows.Forms;

sealed partial class Patchbay:System.Windows.Forms.Control {
 public Action<Port,Port> Link,Extra,Unlink;
 public Func<Port,Port,bool> WillMute;
 Port wireFrom,wireTo;
 Point minus,wireStart,wireEnd;
 bool adding,dragExtra;
 public Action StreamSetup;
 Rectangle StreamButton{get{return new Rectangle(Width-316,85,92,30);}}
 Rectangle AddButton{get{return new Rectangle(Width-216,85,112,30);}}
 public void RevealOutput(Port output){
  int index=outputs.IndexOf(output);
  if(index>=0&&(index<scrollB||index>=scrollB+Rows)){scrollB=index;LayoutNodes();}
 }
 public Action<Port,int,bool> Change;
 public Action<Port,int> ChangeGain;
 bool adjustingGain;
 public Action<Port> ToggleMeter,MeterOptions;
 public Action<Port> RemoveApp;
 bool CanRemove(Port n){
  return n!=null&&!n.Input&&!n.Output&&n.Group==null&&
   Defaults!=null&&!Defaults.Members.Contains(n);
 }
 static Rectangle RemoveButton(Port n){return new Rectangle(n.Box.Left+184,Mute(n).Top,24,24);}
 public Action RefreshAudio,ManageApps,StopMonitoring;
 readonly Rectangle appButton=new Rectangle(167,85,124,30);
 readonly Color bg=C(14,18,25),card=C(28,35,46),line=C(48,59,74),text=C(239,245,250),sub=C(161,177,197),mint=C(82,232,187),amber=C(255,191,96);
 readonly Color[] palette={C(86,224,187),C(150,156,255),C(255,176,105),C(92,193,255),C(239,135,196),C(193,221,108)};
 readonly Font small=new Font("Segoe UI",9),bold=new Font("Segoe UI",10,FontStyle.Bold),title=new Font("Segoe UI",16,FontStyle.Bold),mono=new Font("Consolas",9),tiny=new Font("Consolas",8);
 List<Port> apps=new List<Port>(),inputs=new List<Port>(),outputs=new List<Port>();
 List<Port> left=new List<Port>(),right=new List<Port>();
 public Port Defaults;
 Port cable,turn,hover;
 Point mouse,origin;
 int initial,scrollA,scrollB;
 string notice="";
 DateTime until;
 static Color C(int r,int g,int b){return Color.FromArgb(r,g,b);}
 public Patchbay(){
  DoubleBuffered=true;BackColor=bg;TabStop=true;
  SetStyle(ControlStyles.ResizeRedraw|ControlStyles.Selectable,true);
  AccessibleName="Audio routing";
 }
 protected override void Dispose(bool disposing){
  if(disposing){small.Dispose();bold.Dispose();title.Dispose();mono.Dispose();tiny.Dispose();}
  base.Dispose(disposing);
 }
 public void Notify(string message){notice=message;until=DateTime.UtcNow.AddSeconds(8);Invalidate();}
 public void Arrange(IEnumerable<Port> a,IEnumerable<Port> m,IEnumerable<Port> d){
  if(turn!=null||cable!=null)return;
  apps=a.Where(n=>!n.Hidden).OrderByDescending(n=>n.Routes.Count>0).ThenByDescending(n=>n.Queued).ThenBy(n=>n.Name).ToList();
  inputs=m.OrderBy(n=>n.Virtual).ThenBy(n=>n.Name).ToList();
  outputs=d.Where(n=>!n.Virtual).OrderByDescending(n=>n.Default).ThenByDescending(n=>n.Stream).ThenByDescending(n=>apps.Concat(inputs).Any(x=>x.Assigned.Contains(n.Id))).ThenBy(n=>n.Name).ToList();
  LayoutNodes();
 }
 const int top=126,step=95,w=370;
 int Rows{get{return Math.Max(1,(Height-163)/step);}}
 int sourceStep=step;
 int PinnedRows{get{return Defaults==null?0:1;}}
 int SourceRows{get{return Math.Max(1,(Height-165)/sourceStep-PinnedRows);}}
 void LayoutNodes(){
  var all=visibleSources=Consolidate();
  sourceStep=Math.Max(52,Math.Min(step,(Height-165)/Math.Max(1,all.Count+PinnedRows)));
  scrollA=Math.Max(0,Math.Min(scrollA,all.Count-SourceRows));scrollB=Math.Max(0,Math.Min(scrollB,outputs.Count-Rows));
  left=all.Skip(scrollA).Take(SourceRows).ToList();right=outputs.Skip(scrollB).Take(Rows).ToList();
  if(Defaults!=null)left.Insert(0,Defaults);
  for(int i=0;i<left.Count;i++){
   var n=left[i];n.Box=new Rectangle(32,top+sourceStep*i,w,sourceStep-(sourceStep==step?9:6));
   n.Color=n==Defaults?mint:palette[(scrollA+i)%palette.Length];
  }
  for(int i=0;i<right.Count;i++){
   var n=right[i];n.Box=new Rectangle(Width-32-w,top+step*i,w,86);n.Color=n.Stream?palette[1]:mint;
  }
  if(!ValidWire())ClearWire();
  Invalidate();
 }
 static GraphicsPath Round(Rectangle r,int radius){
  int d=radius*2;var p=new GraphicsPath();
  p.AddArc(r.Left,r.Top,d,d,180,90);p.AddArc(r.Right-d,r.Top,d,d,270,90);
  p.AddArc(r.Right-d,r.Bottom-d,d,d,0,90);p.AddArc(r.Left,r.Bottom-d,d,d,90,90);p.CloseFigure();return p;
 }
 void Box(Graphics g,Rectangle r,Color fill,Color edge,int radius=9){
  using(var path=Round(r,radius))using(var b=new SolidBrush(fill))using(var p=new Pen(edge)){g.FillPath(b,path);g.DrawPath(p,path);}
 }
 void T(Graphics g,string str,Font f,Color c,int x,int y,int width,int height,bool center=false){
  TextRenderer.DrawText(g,str,f,new Rectangle(x,y,width,height),c,TextFormatFlags.EndEllipsis|TextFormatFlags.SingleLine|TextFormatFlags.NoPadding|TextFormatFlags.NoPrefix|TextFormatFlags.VerticalCenter|(center?TextFormatFlags.HorizontalCenter:TextFormatFlags.Left));
 }
 void Chip(Graphics g,Rectangle r,string s,bool on){
  Box(g,r,on?C(25,63,60):card,on?C(43,128,110):line,7);
  T(g,s,small,on?mint:text,r.X,r.Y,r.Width,r.Height,true);
 }
 static bool Compact(Port n){return n.Box.Height<80;}
 static Rectangle Dial(Port n){
  return Compact(n)?new Rectangle(n.Box.Left+303,n.Jack.Y-17,34,34):new Rectangle(n.Box.Left+297,n.Box.Top+11,48,48);
 }
 static Rectangle Mute(Port n){return new Rectangle(n.Box.Left+214,n.Box.Top+(Compact(n)?(n.Input?2:4):9),59,24);}
 static Rectangle GainBox(Port n){
  return new Rectangle(n.Box.X+16,n.Box.Y+(Compact(n)?(n.Box.Height+8)/2:41),91,Compact(n)?17:24);
 }
 static bool OnGain(Port n,Point p){return n!=null&&n.Input&&!n.Unavailable&&GainBox(n).Contains(p);}
 void Knob(Graphics g,Port n){
  Rectangle r=Dial(n);float sweep=270*n.Volume/100f;
  string label=n.AutoLevel?"Auto":n.Volume+"%";
  using(var p=new Pen(line,5))g.DrawArc(p,r,135,270);
  Color col=n.Muted?sub:n.Color;
  using(var p=new Pen(col,4)){p.StartCap=p.EndCap=LineCap.Round;if(sweep>0)g.DrawArc(p,r,135,sweep);}
  if(Compact(n)){
   T(g,label,tiny,col,r.X-2,r.Y,38,34,true);return;
  }
  r.Inflate(-5,-5);
  using(var b=new LinearGradientBrush(r,C(67,79,96),C(33,40,52),90))g.FillEllipse(b,r);
  double rad=(135+sweep)*Math.PI/180;
  using(var p=new Pen(text,2))g.DrawLine(p,r.X+19+(float)Math.Cos(rad)*10,r.Y+19+(float)Math.Sin(rad)*10,r.X+19+(float)Math.Cos(rad)*17,r.Y+19+(float)Math.Sin(rad)*17);
  T(g,label,mono,col,r.X-12,n.Box.Top+57,62,21,true);
 }
 void Meter(Graphics g,Port n){
  int x=n.Box.X+18,y=n.Box.Y+(Compact(n)?(n.Box.Height+22)/2:42);
  var sig=n.Signal;
  int bars=52;
  if(n.Input){
   var r=GainBox(n);
   bool hot=OnGain(n,mouse)||turn==n&&adjustingGain;
   Box(g,r,hot?C(22,64,60):bg,hot?mint:line,5);
   T(g,"Gain "+n.GainDb.ToString("+0;-0;0")+" dB",mono,hot||n.GainDb!=0?mint:sub,r.X,r.Y,r.Width,r.Height,true);
   bars=32;x+=100;
  }
  for(int i=0;i<bars;i++){
   Color c=i>=bars*0.94f?C(255,99,104):i>=bars*0.78f?amber:mint;
   bool lit=i<sig.Level*bars||sig.Hold>0&&i==(int)(sig.Hold*(bars-1));
   using(var b=new SolidBrush(lit?c:Color.FromArgb(38,c)))g.FillRectangle(b,x+i*5,y,4,Compact(n)?7:11);
  }
  if(Compact(n))return;
  foreach(int db in n.Input?new[]{-60,-48,-36,-24,-12,0}:new[]{-60,-48,-36,-24,-12,-6,0}){
   int dx=x+(db+60)*(bars*5-2)/60;
   T(g,db.ToString(),tiny,db>=-6?amber:sub,dx-13,y+13,26,17,true);
  }
 }
 void Node(Graphics g,Port n){
  var r=n.Box;int x=r.Left,y=r.Top;
  bool hit=n==hover||n==turn||n==cable;
  Box(g,r,n.Group!=null?C(22,48,50):hit?C(35,46,59):card,n.Group!=null?C(48,120,109):hit?n.Color:line,12);
  string name=n.Name.Replace("Headphones (2- Elgato Wave:3)","Wave:3 headphones")
   .Replace("Speakers (Audioengine 2+)","Audioengine 2+")
   .Replace("Headphones (BTD 600)","BTD 600 headphones")
   .Replace("Mic In (2- Elgato Wave:3)","Wave:3 microphone");
  if(n.Input&&name.StartsWith("Microphone (")&&name.EndsWith(")"))name=name.Substring(12,name.Length-13);
  if(n.Input&&name.StartsWith("Headset Microphone (")&&name.EndsWith(")"))name=name.Substring(20,name.Length-21)+" headset";
  if(n.NeedsRestart)name="!  "+name;
  if(n.Virtual)name="Virtual  /  "+name;
  if(n.Output&&n.Default)name="★  "+name;
  if(n.Stream)name="◉  "+name;
  if(n.Input&&n.Monitoring)name="●  "+name;
  if(n.Group!=null)GroupTitle(g,n);
  else{
   int offset=n.Input?30:0,ty=y+(Compact(n)?(n.Input?0:2):6);
   if(n.Input){
    Box(g,new Rectangle(x+16,ty+5,25,18),C(22,48,50),C(48,120,109),4);
    T(g,"IN",mono,mint,x+16,ty+5,25,18,true);
   }
   bool removable=CanRemove(n);
   T(g,(n.Child?"└  ":"")+name,bold,n.NeedsRestart?amber:n.Default?mint:text,x+17+offset,ty,(removable?164:193)-offset,29);
   if(removable){
    var remove=RemoveButton(n);
    bool hot=remove.Contains(mouse);
    Box(g,remove,hot?C(84,42,53):bg,hot?C(151,68,76):line,6);
    T(g,"×",bold,hot?Color.White:sub,remove.X,remove.Y,24,24,true);
   }
  }
  bool idle=n.Group==null&&!n.Output&&!n.Input&&n.Routes.Count==0;
  bool meterButton=n.Input&&!n.Monitoring&&!n.Unavailable;
  string tag=n.Detached&&!n.Input&&n.Name!="System sounds"?"Off":n.Detached?"Unmute":n.Muted?"Muted":"Mute";
  var m=Mute(n);
  if(meterButton)Chip(g,m,n.LiveMeter==null?"Meter":"● Live",n.LiveMeter!=null);
  else{
   Box(g,m,n.Muted?C(84,42,53):bg,n.Muted?C(151,68,76):line,6);
   T(g,tag,small,n.Muted?C(255,147,151):sub,m.X,m.Y,m.Width,m.Height,true);
  }
  string state=n.Detached?(n.Name=="System sounds"?"Disconnected · Unmute to restore":"Disconnected · Drag to reconnect"):n.Unavailable?"Disconnected":
   idle?(n.Assigned.Any()?"Idle · Route selected":"Idle"):null;
  if(state==null)Meter(g,n);
  else T(g,state,mono,sub,x+17,y+(Compact(n)?(r.Height+10)/2:37),275,Compact(n)?17:32);
  Knob(g,n);
  var j=n.Jack;
  using(var b=new SolidBrush(bg))g.FillEllipse(b,j.X-9,j.Y-9,18,18);
  using(var p=new Pen(n.Color,2))g.DrawEllipse(p,j.X-8,j.Y-8,16,16);
  if(hit||n.Assigned.Any()||n.Output&&left.Any(a=>a.Assigned.Contains(n.Id)))
   using(var b=new SolidBrush(n.Color))g.FillEllipse(b,j.X-4,j.Y-4,8,8);
 }
 static GraphicsPath CablePath(Point a,Point b){
  int dx=(int)((b.X-a.X)*0.52);
  var path=new GraphicsPath();
  path.AddBezier(a,new Point(a.X+dx,a.Y),new Point(b.X-dx,b.Y),b);
  return path;
 }
 bool ValidWire(){
  return wireFrom!=null&&left.Contains(wireFrom)&&right.Contains(wireTo)&&
   (wireFrom.Group==null||!wireFrom.Group.Expanded)&&wireFrom.Jack==wireStart&&wireTo.Jack==wireEnd&&
   wireFrom.Assigned.Contains(wireTo.Id);
 }
 void ClearWire(){
  if(wireFrom==null)return;
  wireFrom=wireTo=null;Cursor=Cursors.Default;
 }
 bool OverMinus(Point p){
  int x=p.X-minus.X,y=p.Y-minus.Y;
  return wireFrom!=null&&x*x+y*y<=144;
 }
 void FindWire(Point p){
  if(hover!=null||cable!=null||turn!=null){ClearWire();return;}
  if(OverMinus(p)&&ValidWire())return;
  ClearWire();
  if(p.X<w+50||p.X>Width-w-50)return;
  // Project onto the nearest visible curve.
  float best=81;
  foreach(var n in left){
   if(n.Group!=null&&n.Group.Expanded)continue;
   foreach(var id in n.Assigned){
    var d=right.Find(x=>x.Id==id);
    if(d==null)continue;
    using(var path=CablePath(n.Jack,d.Jack)){
     path.Flatten();
     var points=path.PathPoints;
     for(int i=1;i<points.Length;i++){
      var a=points[i-1];float dx=points[i].X-a.X,dy=points[i].Y-a.Y;
      float length2=dx*dx+dy*dy;
      if(length2==0)continue;
      float t=Math.Max(0,Math.Min(1,((p.X-a.X)*dx+(p.Y-a.Y)*dy)/length2));
      float x=a.X+t*dx,y=a.Y+t*dy;
      float dist=(x-p.X)*(x-p.X)+(y-p.Y)*(y-p.Y);
      if(dist>best)continue;
      best=dist;minus=Point.Round(new PointF(x,y));
      wireFrom=n;wireTo=d;wireStart=n.Jack;wireEnd=d.Jack;
     }
    }
   }
  }
 }
 void Wire(Graphics g,Point a,Point b,Color c,bool hot){
  using(var path=CablePath(a,b)){
   using(var p=new Pen(bg,8))g.DrawPath(p,path);
   using(var p=new Pen(c,hot?4:2.5f)){
    g.DrawPath(p,path);
   }
  }
 }
 Rectangle StopInputs{get{return new Rectangle(Width/2-121,85,242,30);}}
 Rectangle RefreshButton{get{return new Rectangle(Width-122,17,90,36);}}
 protected override void OnPaint(PaintEventArgs e){
  var g=e.Graphics;g.SmoothingMode=SmoothingMode.AntiAlias;
  using(var b=new SolidBrush(C(38,45,57)))for(int x=16;x<Width;x+=22)for(int y=140;y<Height-52;y+=22)g.FillRectangle(b,x,y,2,2);
  using(var b=new SolidBrush(mint))for(int i=0;i<5;i++){int h=new[]{10,22,32,17,9}[i];g.FillRectangle(b,32+i*6,35-h/2,4,h);}
  T(g,"Sound Manager",title,text,76,9,215,50);
  int monitored=inputs.Count(n=>n.Monitoring||n.LiveMeter!=null);
  if(monitored>0)Chip(g,StopInputs,"Stop live inputs ("+monitored+")",true);
  else T(g,"PEAK   /   dBFS",mono,sub,Width/2-80,85,160,30,true);
  T(g,"PRESET",mono,sub,Width/2-270,17,62,36);
  Chip(g,RefreshButton,"Refresh",false);
  using(var p=new Pen(line)){g.DrawLine(p,0,70,Width,70);g.DrawLine(p,0,Height-44,Width,Height-44);}
  T(g,"SOURCES",bold,text,32,85,83,30);
  T(g,(apps.Count+inputs.Count).ToString(),mono,sub,118,85,46,30);
  Chip(g,appButton,"Manage apps",false);
  Chip(g,groupButton,"+  Group",false);
  Chip(g,StreamButton,outputs.Any(n=>n.Stream)?"Stream…":"+ Stream",outputs.Any(n=>n.Stream));
  Chip(g,AddButton,adding?"✓  Add output":"+  Add output",adding);
  T(g,"OUTPUTS",bold,text,Width-402,85,83,30);
  foreach(var n in left){
   if(n.Group!=null&&n.Group.Expanded)continue;
   foreach(string id in n.Assigned){
    var dest=right.Find(d=>d.Id==id);
    if(dest!=null){
     bool focus=n==hover||dest==hover;
     Wire(g,n.Jack,dest.Jack,hover!=null&&!focus?Color.FromArgb(88,n.Color):n.Color,focus);
    }
    else{
     var d=outputs.Find(x=>x.Id==id);
     if(d!=null)T(g,"→ "+d.Name,small,n.Color,n.Jack.X+18,n.Jack.Y-12,Width-855,24);
    }
   }
  }
  if(cable!=null)Wire(g,cable.Jack,mouse,cable.Color,true);
  // Place the + badge on the curve, away from the endpoints where cables overlap.
  foreach(var n in left){
   if(n.Group!=null&&n.Group.Expanded)continue;
   var extra=n.Members==null||n==Defaults?n.Extras.AsEnumerable():n.Members.SelectMany(p=>p.Extras).Distinct();
   foreach(string id in extra){
    var dest=right.Find(d=>d.Id==id);
    if(dest==null||(n==wireFrom&&dest==wireTo))continue;
    Point a=n.Jack,b=dest.Jack;
    int x=a.X+(int)((b.X-a.X)*0.606),y=a.Y+(int)((b.Y-a.Y)*0.705);
    var color=n.Color;
    Box(g,new Rectangle(x-10,y-10,20,20),bg,color,9);
    T(g,"+",bold,color,x-10,y-11,20,20,true);
   }
  }
  if(ValidWire()){
   Wire(g,wireStart,wireEnd,wireFrom.Color,true);
   using(var b=new SolidBrush(bg))g.FillEllipse(b,minus.X-15,minus.Y-15,30,30);
   using(var b=new SolidBrush(C(213,63,81)))g.FillEllipse(b,minus.X-12,minus.Y-12,24,24);
   using(var pen=new Pen(Color.White,3))g.DrawLine(pen,minus.X-6,minus.Y,minus.X+6,minus.Y);
  }else ClearWire();
  foreach(var n in left.Concat(right))Node(g,n);
  if(left.Count==0)T(g,"No sources available",small,sub,32,top,w,45,true);
  int count=visibleSources.Count;
  int total=outputs.Count;
  if(count>SourceRows)T(g,(scrollA+1)+"–"+(scrollA+left.Count-PinnedRows)+" / "+count+" ↕",mono,sub,405,85,92,30,true);
  if(total>Rows)T(g,(scrollB+1)+"–"+(scrollB+right.Count)+"/"+total+" ↕",mono,sub,Width-100,85,72,30,true);
  string hint="Drag to move   ·   Shift-drag to add   ·   Hover a wire and click − to remove   ·   Right-click to reset   ·   ★ Default";
  if(hover!=null){
   hint=(hover.Virtual?"Virtual  /  ":"")+hover.Name+"    /    "+(hover.Output?"Master volume":hover.Input?(!hover.Monitoring?"Drag to an output to monitor":"Right-click to disconnect"):string.Join(", ",outputs.Where(d=>hover.Assigned.Contains(d.Id)).Select(d=>d.Name)));
   if(hover.Output)hint+="   ·   "+string.Join(", ",apps.Concat(inputs).Where(n=>n.Assigned.Contains(hover.Id)).Select(n=>n.Name));
   if(hover.NeedsRestart)hint=hover.Name+" is still playing on "+string.Join(", ",outputs.Where(d=>hover.Routes.Contains(d.Id)).Select(d=>d.Name))+". Restart playback to switch.";
  }
  if(hover!=null&&hover.Group!=null)hint=hover.Name+"   /   "+string.Join(", ",hover.Members.Select(p=>p.Name))+"   ·   Click the name to expand or collapse";
  if(hover!=null&&hover==Defaults)hint="Defaults   ·   Click to expand   ·   Drag to route unassigned apps   ·   Apps opens Manage apps";
  if(hover!=null&&hover.Extras.Count>0)hint+="   ·   Shift-drag an extra output again to remove it";
  if(hover!=null&&hover.Input&&!hover.Monitoring&&Mute(hover).Contains(mouse))
   hint=(hover.LiveMeter==null?"Open this input for live levels only":"Stop the live meter for this session")+"   ·   Right-click for startup options";
  if(hover!=null&&Dial(hover).Contains(mouse))hint="Drag up or down to adjust volume. Hold Shift for fine control.";
  if(cable!=null)hint=dragExtra?"Add or remove an extra output":"Move to one output   ·   Hold Shift to add instead";
  if(hover!=null&&hover.Stream)hint="Stream a copy   ·   Select CABLE Output (VB-Audio Virtual Cable) in OBS or Discord";
  if(wireFrom!=null){
   hint="Remove   "+wireFrom.Name+"   →   "+wireTo.Name;
   if(WillMute!=null&&WillMute(wireFrom,wireTo))
    hint+=wireFrom.Group==null?"   ·   Last output, this will mute the app":"   ·   Apps losing their last output will mute";
  }
  bool gainHint=turn!=null&&adjustingGain||OnGain(hover,mouse);
  if(gainHint)hint="Input gain   ·   Drag or scroll to adjust   ·   Right-click for 0 dB   ·   Affects the meter and all monitor outputs";
  bool removing=CanRemove(hover)&&RemoveButton(hover).Contains(mouse);
  if(removing)hint="Remove "+hover.Name+" as a separate app   ·   Return to Defaults   ·   Unpin across presets";
  T(g,!removing&&!gainHint&&wireFrom==null&&cable==null&&(hover==null||!hover.NeedsRestart)&&DateTime.UtcNow<until?notice:hint,small,text,32,Height-43,Width-335,42);
  bool mismatch=left.Any(n=>n.NeedsRestart);
  T(g,mismatch?"!   Restart playback to switch":"★   Windows default",small,mismatch?amber:sub,Width-273,Height-43,241,42,true);
 }
 Port Hit(Point p){return left.Concat(right).FirstOrDefault(n=>Rectangle.Inflate(n.Box,11,0).Contains(p));}
 protected override void OnResize(EventArgs e){base.OnResize(e);if(apps!=null)LayoutNodes();}
 public void StopLiveInputs(){
   StopMonitoring();
   foreach(var input in inputs.Where(i=>i.Monitoring))input.Disconnect();
   foreach(var input in inputs.Where(i=>i.LiveMeter!=null))ToggleMeter(input);
   Notify("Live inputs stopped. Apply or restart to restore saved microphone connections.");
 }
 protected override void OnMouseDown(MouseEventArgs e){
  Focus();mouse=origin=e.Location;
  var n=Hit(mouse);
  if(e.Button==MouseButtons.Right){
   if(OnGain(n,mouse)){ChangeGain(n,0);return;}
   if(n!=null&&n.Input&&!n.Unavailable&&!n.Monitoring&&Mute(n).Contains(mouse))MeterOptions(n);
   else if(n!=null&&!n.Output)Link(n,null);
   return;
  }
  if(e.Button!=MouseButtons.Left)return;
  if(OverMinus(mouse)&&ValidWire()){
   var source=wireFrom;var sink=wireTo;
   ClearWire();Invalidate();Unlink(source,sink);return;
  }
  ClearWire();
  if(StopInputs.Contains(mouse)&&inputs.Any(i=>i.Monitoring||i.LiveMeter!=null)){
   StopLiveInputs();return;
  }
  if(AddButton.Contains(mouse)){adding=!adding;Notify(adding?"Add output mode. Drag to add a device or remove an extra cable.":"Move mode. Drag to replace all connections.");return;}
  if(StreamButton.Contains(mouse)){StreamSetup();return;}
  if(appButton.Contains(mouse)){ManageApps();return;}
  if(groupButton.Contains(mouse)){EditGroup(null);return;}
  if(RefreshButton.Contains(mouse)){RefreshAudio();return;}
  if(n==null)return;
  if(CanRemove(n)&&RemoveButton(n).Contains(mouse)){RemoveApp(n);return;}
  if(n.Group!=null){
   if(EditButton(n).Contains(mouse)){EditGroup(n.Group);return;}
   if(mouse.X<n.Box.Left+162&&mouse.Y<n.Box.Top+38){ToggleGroup(n.Group);return;}
  }
  if(n.Unavailable){Notify("This output is unavailable. Try Refresh.");return;}
  if(OnGain(n,mouse)){turn=n;adjustingGain=true;initial=n.GainDb;Capture=true;return;}
  if(n.Input&&!n.Monitoring&&Mute(n).Contains(mouse)){ToggleMeter(n);Invalidate();return;}
  if(Mute(n).Contains(mouse)||Rectangle.Inflate(Dial(n),4,8).Contains(mouse)){
   if(n.Input&&!n.Monitoring){Notify("Connect an input before changing its monitor level.");return;}
   if(Mute(n).Contains(mouse))Change(n,n.Volume,true);
   else{turn=n;adjustingGain=false;initial=n.Volume;Capture=true;}
  }else if(!n.Output){dragExtra=adding||(ModifierKeys&Keys.Shift)!=0;cable=n;Capture=true;}
  Invalidate();
 }
 protected override void OnMouseMove(MouseEventArgs e){
  mouse=e.Location;hover=Hit(mouse);
  if(turn!=null&&adjustingGain){
   int delta=origin.Y-mouse.Y+mouse.X-origin.X;
   ChangeGain(turn,initial+delta/((ModifierKeys&Keys.Shift)!=0?10:4));
  }else if(turn!=null){
   int value=Math.Max(0,Math.Min(100,initial+(origin.Y-mouse.Y+mouse.X-origin.X)/((ModifierKeys&Keys.Shift)!=0?5:1)));
   if(value!=turn.Volume)Change(turn,value,false);
  }
  FindWire(mouse);
  Cursor=wireFrom!=null||CanRemove(hover)&&RemoveButton(hover).Contains(mouse)?Cursors.Hand:hover==null?Cursors.Default:Dial(hover).Contains(mouse)||OnGain(hover,mouse)?Cursors.SizeNS:Cursors.Hand;
  Invalidate();
 }
 protected override void OnMouseUp(MouseEventArgs e){
  var from=cable;turn=cable=null;Capture=false;
  var to=Hit(e.Location);
  if(from!=null&&to!=null&&to.Output){
   if(dragExtra||(ModifierKeys&Keys.Shift)!=0)Extra(from,to);else Link(from,to);
  }
  Invalidate();
 }
 protected override void OnMouseCaptureChanged(EventArgs e){if(!Capture)turn=cable=null;}
 protected override void OnMouseLeave(EventArgs e){hover=null;ClearWire();Invalidate();}
 protected override void OnMouseWheel(MouseEventArgs e){
  var n=Hit(e.Location);int delta=Math.Sign(e.Delta);
  if(cable==null&&turn==null&&OnGain(n,e.Location)){ChangeGain(n,n.GainDb+delta);return;}
  if(cable==null&&n!=null&&Dial(n).Contains(e.Location)&&(!n.Input||n.Monitoring)){
   Change(n,Math.Max(0,Math.Min(100,n.Volume+delta)),false);return;
  }
  if(e.X<Width/2)scrollA-=delta;else scrollB-=delta;
  LayoutNodes();
 }
}
