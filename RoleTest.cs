using System;
using System.Linq;
partial class Audio {
 public static void TestRoles(bool change){
  var list=Outputs();
  Func<string[]> roles=()=>Enumerable.Range(0,3).Select(Current).ToArray();
  Action<string> print=tag=>Console.WriteLine(tag+" "+string.Join(" / ",roles().Select(id=>list.First(d=>d.Id==id).Name)));
  var old=roles();
  print("Before");
  foreach(var d in list)Visit(d.Id,(name,id,v)=>{
   if(name=="System sounds"){
    int pid,state;((Control)v).Pid(out pid);((Control)v).State(out state);
    Console.WriteLine(d.Name+" system pid "+pid+" state "+state+" mute "+Read(v).Muted+" level "+Read(v).Value);
   }
  });
  if(!change)return;
  var dest=list.Single(x=>x.Name.Contains("Wave:3"));
  try{
   SwitchConsole(dest.Id);
   System.Threading.Thread.Sleep(320);
   print("After console switch");
  }finally{
   for(int i=0;i<3;i++)if(Current(i)!=old[i])policy.SetDefaultEndpoint(old[i],i);
   System.Threading.Thread.Sleep(250);
   print("Restored");
   if(!roles().SequenceEqual(old))throw new Exception("Check restoration");
  }
 }
}
class RoleTest {
 [STAThread]static void Main(string[] args){Audio.TestRoles(args.SequenceEqual(new[]{"--switch-and-restore"}));}
}
