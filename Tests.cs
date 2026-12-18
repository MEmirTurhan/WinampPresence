using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Threading.Tasks;
using System.Web.Script.Serialization;
using WinampPresence;
class Tests {
 static int count=0;
 static void Check(bool result,string name){if(!result)throw new Exception(name);count++;Console.WriteLine("PASS "+name);}
 static byte[] Read(Stream s,int n){var bytes=new byte[n];int got=0;while(got<n){int k=s.Read(bytes,got,n-got);if(k==0)throw new EndOfStreamException();got+=k;}return bytes;}
 static string ReadFrame(Stream s,int expected){byte[] h=Read(s,8);if(BitConverter.ToInt32(h,0)!=expected)throw new Exception("opcode");return Encoding.UTF8.GetString(Read(s,BitConverter.ToInt32(h,4)));}
 static void WriteFrame(Stream s,int op,string msg){byte[] f=Rpc.Frame(op,msg);s.Write(f,0,f.Length);s.Flush();}
 public static void Main(){
  var t=Track.Parse("1. Sagopa Kajmer - Bir Pesimistin Gözyaşları - Winamp",1,60000,240000,0);
  Check(t.Artist=="Sagopa Kajmer","artist");Check(t.Title=="Bir Pesimistin Gözyaşları","title + Unicode");
  Check(Track.Parse("Winamp",1,0,1,0)==null,"placeholder ignored");
  Check(Track.Parse("2. Test - Winamp",3,1000,10000,1).Title=="Test","title without artist");
  var a=(Dictionary<string,object>)Rpc.Activity(t,1000,"");
  var serializer=new JavaScriptSerializer();
  string serialized=serializer.Serialize(a);
  Check((int)a["type"]==2,"listening activity");Check(serialized.Contains("\"start\":940")&&serialized.Contains("\"end\":1180"),"timestamps");
  t.State=3;a=(Dictionary<string,object>)Rpc.Activity(t,1000,"winamp");
  Check(!a.ContainsKey("timestamps")&&a.ContainsKey("assets")&&a["state"].ToString().Contains("Duraklatıldı"),"paused and optional image");
  Check(Rpc.Activity(null,0,"")==null,"clear");t.State=1;t.Length=-1;
  Check(!((Dictionary<string,object>)Rpc.Activity(t,1000,"")).ContainsKey("timestamps"),"unknown duration");
  var frame=Rpc.Frame(1,"Türkçe");Check(BitConverter.ToInt32(frame,0)==1 && BitConverter.ToInt32(frame,4)==Encoding.UTF8.GetByteCount("Türkçe"),"IPC binary framing");
  // Test the full RPC exchange against an isolated local mock when Discord is not running.
  if(System.Diagnostics.Process.GetProcessesByName("Discord").Length==0){
   using(var server=new NamedPipeServerStream("discord-ipc-0",PipeDirection.InOut,1,PipeTransmissionMode.Byte,PipeOptions.Asynchronous)){
    var worker=Task.Factory.StartNew(()=>{
     server.WaitForConnection();string handshake=ReadFrame(server,0);Check(handshake.Contains("1583534529107333275"),"handshake client id");
     WriteFrame(server,1,"{\"evt\":\"READY\"}");
     for(int i=0;i<2;i++){
      var request=serializer.Deserialize<Dictionary<string,object>>(ReadFrame(server,1));Check((string)request["cmd"]=="SET_ACTIVITY","SET_ACTIVITY command "+i);
      var args=(Dictionary<string,object>)request["args"];Check(i==0?args["activity"]!=null:args["activity"]==null,"activity / clear "+i);
      WriteFrame(server,3,"{\"ping\":true}");Check(ReadFrame(server,4).Contains("ping"),"ping response "+i);
      WriteFrame(server,1,serializer.Serialize(new {cmd="SET_ACTIVITY",nonce=request["nonce"],evt=(string)null}));
     }
    });
    using(var rpc=new Rpc()){rpc.Connect("1583534529107333275");rpc.Set(Rpc.Activity(t,1000,""));rpc.Set(null);}
    if(!worker.Wait(5000))throw new Exception("mock timeout");
   }
  } else Console.WriteLine("Mock skipped because Discord is running.");
  Console.WriteLine("TOTAL "+count);
 }
}
