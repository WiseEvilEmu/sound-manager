using System;
using System.Drawing;
using System.Windows.Forms;

partial class Mixer {
 TrackBar master=new TrackBar{Maximum=100,TickStyle=TickStyle.None,AutoSize=false};
 CheckBox masterMute=new CheckBox{Text="Mute"};
 CheckBox remember=new CheckBox{Text="Include in preset"};
 Label masterValue,recall,masterTitle;
 Timer masterPoll=new Timer{Interval=500};
 bool updatingMaster;
 partial void AddMasterMeter(Panel panel);
 partial void ResetMasterMeter();
 void SetupMaster(){
  var panel=Place(new Panel{BackColor=Color.FromArgb(227,244,241)},244,150,632,81);
  masterTitle=Caption("Master output",12,3,151,37,12,true,panel);
  masterTitle.ForeColor=accent;
  AddMasterMeter(panel);
  Place(master,292,9,176,32,panel);
  masterValue=Caption("",470,2,60,38,11,true,panel);
  Place(masterMute,539,3,88,36,panel);
  Place(remember,12,41,169,33,panel);
  recall=Caption("",185,41,233,33,9,true,panel);
  Caption("Volume changes are live",430,41,200,33,9,false,panel);
  master.ValueChanged+=(s,e)=>{if(!updatingMaster)ChangeMaster(master.Value,null);};
  masterMute.CheckedChanged+=(s,e)=>{if(!updatingMaster)ChangeMaster(null,masterMute.Checked);};
  remember.CheckedChanged+=(s,e)=>{
   if(updatingMaster)return;
   draft.Master=remember.Checked?new Level{Value=master.Value,Muted=masterMute.Checked}:null;
   dirty=true;ShowRecall();
  };
  masterPoll.Tick+=(s,e)=>{if(!master.Capture&&WindowState!=FormWindowState.Minimized)ReadMaster();};
  Shown+=(s,e)=>masterPoll.Start();
  Disposed+=(s,e)=>masterPoll.Dispose();
 }
 void ShowRecall(){
  var level=draft==null?null:draft.Master;
  recall.Text=level==null?"Apply keeps current level":"Apply restores "+level.Value+"%"+(level.Muted?" · muted":" · unmuted");
 }
 void DisplayMaster(Level level){
  updatingMaster=true;
  try{
   master.Enabled=masterMute.Enabled=remember.Enabled=level!=null;
   masterValue.Text=level==null?"N/A":level.Value+"%";
   master.Value=level==null?0:(int)level.Value;
   masterMute.Checked=level!=null&&level.Muted;
   remember.Checked=draft!=null&&draft.Master!=null;
   ShowRecall();
  }finally{updatingMaster=false;}
 }
 void ReadMaster(){
  var d=target.SelectedItem as Output;
  try{DisplayMaster(d==null?null:Audio.Master(d.Id));}
  catch(Exception){DisplayMaster(null);}
 }
 void ChangeMaster(int? volume,bool? mute){
  try{
   var level=Audio.Master(Selected().Id,volume,mute);
   if(remember.Checked){draft.Master=level;dirty=true;}
   DisplayMaster(level);
  }catch(Exception ex){ReadMaster();status.Text="Master output unavailable. "+ex.Message;}
 }
}
