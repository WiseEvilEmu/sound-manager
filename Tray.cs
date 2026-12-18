using System;
using System.Drawing;
using System.Linq;
using System.Threading;
using System.Windows.Forms;
using Microsoft.Win32;

partial class Mixer {
 const string InstanceName=@"Local\SoundManager.7B044475";
 const string RunKey=@"Software\Microsoft\Windows\CurrentVersion\Run";
 static string StartupCommand {get{return "\""+Application.ExecutablePath+"\" --tray";}}
 bool inTray,exiting;
 FormWindowState restoreState=FormWindowState.Normal;

 void OpenMixer(){
  if(!Enabled)return;
  if(inTray||WindowState==FormWindowState.Minimized){
   inTray=false;
   Show();
   WindowState=restoreState;
  }
  Activate();
 }

 void ExitMixer(){
  if(!Enabled)return;
  if(dirty)OpenMixer();
  exiting=true;
  Close();
  exiting=false;
 }

 protected override void OnFormClosing(FormClosingEventArgs e){
  if(tray!=null&&!exiting&&e.CloseReason==CloseReason.UserClosing){
   e.Cancel=true;
   inTray=true;
   Hide();
   return;
  }
  base.OnFormClosing(e);
 }

 NotifyIcon tray;
 void SetupTray(bool background,EventWaitHandle showRequest){
  var menu=new ContextMenuStrip();
  var icon=Icon.ExtractAssociatedIcon(Application.ExecutablePath);
  Icon=icon;
  tray=new NotifyIcon{Icon=icon,Text=Text,ContextMenuStrip=menu};
  Disposed+=(s,e)=>{tray.Visible=false;tray.Dispose();menu.Dispose();icon.Dispose();};
  tray.MouseClick+=(s,e)=>{if(e.Button==MouseButtons.Left)OpenMixer();};
  menu.Items.Add("Open Sound Manager",null,(s,e)=>OpenMixer());
  var choices=new ToolStripMenuItem("Presets");
  menu.Items.Add(choices);
  menu.Items.Add("Windows mixer",null,(s,e)=>Run(OpenWindowsMixer));
  var stop=menu.Items.Add("Stop live inputs",null,(s,e)=>Run(graph.StopLiveInputs));
  menu.Items.Add(new ToolStripSeparator());
  var startup=new ToolStripMenuItem("Start with Windows");
  menu.Items.Add(startup);
  startup.Click+=(s,e)=>Run(()=>{
   using(var key=Registry.CurrentUser.CreateSubKey(RunKey)){
    if(startup.Checked)key.DeleteValue("SoundManager",false);
    else key.SetValue("SoundManager",StartupCommand);
   }
  });
  menu.Items.Add("Exit Sound Manager",null,(s,e)=>ExitMixer());
  menu.Opening+=(s,e)=>{
   if(!Enabled){e.Cancel=true;return;}
   stop.Enabled=microphones.Values.Any(n=>n.Monitoring||n.LiveMeter!=null);
   startup.Checked=Same(Registry.GetValue(@"HKEY_CURRENT_USER\"+RunKey,"SoundManager","") as string,StartupCommand);
   while(choices.DropDownItems.Count>0)choices.DropDownItems[0].Dispose();
   foreach(var preset in presets){
    var item=new ToolStripMenuItem(preset.Name.Replace("&","&&")){Checked=preset==selectedPreset};
    item.Click+=(sender,args)=>BeginInvoke((Action)(()=>Run(()=>{
     if(dirty||!Visible&&preset.DeviceId=="")OpenMixer();
     ChoosePreset(preset);
    })));
    choices.DropDownItems.Add(item);
   }
  };
  if(background){
   ShowInTaskbar=false;
   Opacity=0;
  }
  Shown+=(s,e)=>{
   if(background){inTray=true;Hide();ShowInTaskbar=true;Opacity=1;}
   pulse.Tick+=(sender,args)=>{
    if(Visible){
     if(WindowState==FormWindowState.Minimized){inTray=true;Hide();}
     else restoreState=WindowState;
    }
    if(showRequest.WaitOne(0))OpenMixer();
   };
   tray.Visible=true;
  };
 }

 [STAThread]static void Main(string[] args){
  Application.EnableVisualStyles();
  bool background=Array.Exists(args,a=>Same(a,"--tray"));
  try{
   bool first;
   using(var show=new EventWaitHandle(false,EventResetMode.AutoReset,InstanceName+".Show"))
   using(var instance=new Mutex(false,InstanceName,out first)){
    if(!first){if(!background)show.Set();return;}
    var mixer=new Mixer();
    try{
     mixer.SetupTray(background,show);
     Application.Run(mixer);
    }finally{if(!mixer.IsDisposed)mixer.Dispose();}
   }
  }catch(Exception ex){MessageBox.Show(ex.GetBaseException().Message,"Sound Manager");}
 }
}
