using System;
using System.IO;
using System.IO.Pipes;
using System.Text;
using System.Text.RegularExpressions;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;
using System.Drawing;
using System.Web.Script.Serialization;
using Microsoft.Win32;

namespace WinampPresence {
  sealed class Track {
    public string Title, Artist; public int State, Position, Length, Index;
    public static Track Parse(string caption, int state, int position, int length, int index) {
      string raw = Regex.Replace(caption ?? "", @"\s*[-–]\s*Winamp(?:\s+.*)?$", "", RegexOptions.IgnoreCase).Trim();
      raw = Regex.Replace(raw, @"^\d+\.\s+", "");
      if (String.IsNullOrWhiteSpace(raw) || Regex.IsMatch(raw, @"^Winamp(?:\s+.*)?$", RegexOptions.IgnoreCase)) return null;
      var t = new Track { Title=raw, Artist="", State=state, Position=position, Length=length, Index=index };
      int split = raw.IndexOf(" - ", StringComparison.Ordinal);
      if (split > 0 && split+3 < raw.Length) { t.Artist=raw.Substring(0,split).Trim(); t.Title=raw.Substring(split+3).Trim(); }
      return t;
    }
    public string Key { get { return Index+"|"+Title+"|"+Artist+"|"+State+"|"+Length; } }
  }
  static class Winamp {
    [DllImport("user32.dll", CharSet=CharSet.Unicode)] static extern IntPtr FindWindow(string c,string n);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)] static extern int GetWindowText(IntPtr h,StringBuilder s,int n);
    [DllImport("user32.dll", SetLastError=true)] static extern IntPtr SendMessageTimeout(IntPtr h,uint m,UIntPtr w,IntPtr l,uint flags,uint ms,out UIntPtr result);
    static int Ipc(IntPtr h,int code,int arg) {
      UIntPtr r; if(SendMessageTimeout(h,0x400,(UIntPtr)(uint)arg,(IntPtr)code,2,250,out r)==IntPtr.Zero) return -1;
      return unchecked((int)r.ToUInt64());
    }
    public static Track Current(out string status) {
      IntPtr h=FindWindow("Winamp v1.x", null);
      if(h==IntPtr.Zero){status="Winamp bekleniyor";return null;}
      int state=Ipc(h,104,0);
      if(state!=1 && state!=3){status=state==0?"Müzik çalmıyor":"Winamp yanıt vermiyor";return null;}
      var s=new StringBuilder(2048); GetWindowText(h,s,s.Capacity);
      int position=Ipc(h,105,0), length=Ipc(h,105,2), index=Ipc(h,125,0);
      if(length<=0){int seconds=Ipc(h,105,1);length=seconds>0 && seconds<int.MaxValue/1000?seconds*1000:-1;}
      if(Ipc(h,125,0)!=index || Ipc(h,104,0)!=state){status="Şarkı değişiyor";return null;}
      var t=Track.Parse(s.ToString(),state,position,length,index);
      status=t==null?"Şarkı adı okunamadı":state==3?"Duraklatıldı":"Çalıyor";return t;
    }
  }
  sealed class Rpc : IDisposable {
    NamedPipeClientStream pipe;
    readonly JavaScriptSerializer json=new JavaScriptSerializer();
    public bool Connected {get{return pipe!=null && pipe.IsConnected;}}
    public static byte[] Frame(int op,string payload) {
      byte[] b=Encoding.UTF8.GetBytes(payload), f=new byte[b.Length+8];
      Buffer.BlockCopy(BitConverter.GetBytes(op),0,f,0,4);Buffer.BlockCopy(BitConverter.GetBytes(b.Length),0,f,4,4);Buffer.BlockCopy(b,0,f,8,b.Length);return f;
    }
    void Send(int op,string payload) {byte[] f=Frame(op,payload);pipe.Write(f,0,f.Length);pipe.Flush();}
    byte[] ReadExact(int n) {
      var b=new byte[n];int p=0;
      while(p<n){var task=pipe.ReadAsync(b,p,n-p);if(!task.Wait(2000))throw new IOException("Discord yanıt süresi aşıldı.");int k=task.Result;if(k==0)throw new EndOfStreamException();p+=k;}
      return b;
    }
    Dictionary<string,object> Receive() {
      for(int i=0;i<12;i++){
        byte[] h=ReadExact(8);int op=BitConverter.ToInt32(h,0), n=BitConverter.ToInt32(h,4);
        if(n<0 || n>1048576)throw new IOException("Geçersiz IPC paketi.");
        string body=Encoding.UTF8.GetString(ReadExact(n));
        if(op==3){Send(4,body);continue;} if(op==2)throw new IOException("Discord bağlantıyı kapattı.");
        if(op==1)return json.Deserialize<Dictionary<string,object>>(body);
      } throw new IOException("Discord yanıtı alınamadı.");
    }
    static string Value(Dictionary<string,object> d,string key){object v;return d.TryGetValue(key,out v)&&v!=null?v.ToString():"";}
    public void Connect(string id) {
      Dispose();
      for(int i=0;i<10;i++){
        var p=new NamedPipeClientStream(".","discord-ipc-"+i,PipeDirection.InOut,PipeOptions.Asynchronous);
        try{p.Connect(100);pipe=p;break;}catch(TimeoutException){p.Dispose();}catch(IOException){p.Dispose();}
      }
      if(pipe==null)throw new IOException("Discord masaüstü uygulaması bekleniyor.");
      try{
        Send(0,json.Serialize(new {v=1,client_id=id}));
        var reply=Receive();if(Value(reply,"evt")!="READY")throw new IOException("Discord uygulama kimliğini kabul etmedi.");
      }catch{Dispose();throw;}
    }
    static string Limit(string s){
      if(String.IsNullOrWhiteSpace(s))return "Winamp";
      if(s.Length<=128)return s;int n=128;if(Char.IsHighSurrogate(s[n-1]))n--;return s.Substring(0,n);
    }
    public static object Activity(Track t,long now,string asset) {
      if(t==null)return null;
      var a=new Dictionary<string,object>();
      a["type"]=2; a["details"]=Limit(t.Title); a["state"]=Limit(t.State==3?(String.IsNullOrEmpty(t.Artist)?"Duraklatıldı":t.Artist+" · Duraklatıldı"):(String.IsNullOrEmpty(t.Artist)?"Winamp Classic":t.Artist));
      if(t.State==1 && t.Position>=0 && t.Length>0 && t.Position<t.Length){
        long start=now-t.Position/1000;a["timestamps"]=new {start=start,end=start+(long)Math.Ceiling(t.Length/1000.0)};
      }
      if(!String.IsNullOrWhiteSpace(asset))a["assets"]=new {large_image=asset,large_text="Winamp Classic"};
      return a;
    }
    public void Set(object activity) {
      string nonce=Guid.NewGuid().ToString();
      Send(1,json.Serialize(new {cmd="SET_ACTIVITY",args=new {pid=Process.GetCurrentProcess().Id,activity=activity},nonce=nonce}));
      for(int i=0;i<12;i++){
        var d=Receive();
        if(Value(d,"nonce")!=nonce)continue;
        if(Value(d,"evt")=="ERROR"){object data;d.TryGetValue("data",out data);throw new IOException("Discord aktiviteyi reddetti: "+json.Serialize(data));}
        return;
      } throw new IOException("Discord aktivite onayı alınamadı.");
    }
    public void Dispose(){if(pipe!=null){pipe.Dispose();pipe=null;}}
  }
  sealed class MainForm : Form {
    const string DefaultId="1583534529107333275";
    static readonly string Settings=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"WinampPresence","settings.txt");
    readonly TextBox id=new TextBox(),asset=new TextBox();
    readonly Label status=new Label(),song=new Label(),artist=new Label(),time=new Label();
    readonly Button toggle=new Button();
    readonly CheckBox startup=new CheckBox();
    readonly NotifyIcon tray=new NotifyIcon();
    readonly System.Windows.Forms.Timer timer=new System.Windows.Forms.Timer();
    Rpc rpc=new Rpc(); bool enabled,busy,closing,quit; string lastKey; long lastAnchor,lastSent; string activeId,activeAsset;
    static long Now(){return (long)(DateTime.UtcNow-new DateTime(1970,1,1)).TotalSeconds;}
    public MainForm(){
      Text="Winamp Presence";ClientSize=new Size(490,350);FormBorderStyle=FormBorderStyle.FixedSingle;MaximizeBox=false;StartPosition=FormStartPosition.CenterScreen;
      BackColor=Color.FromArgb(22,26,32);ForeColor=Color.Gainsboro;Font=new Font("Segoe UI",10);
      var brand=LabelAt("WINAMP PRESENCE",24,20,430,26,15);brand.ForeColor=Color.FromArgb(255,183,85);
      LabelAt("Discord'a müzik durumunu aktar",24,52,440,26,10);
      status=LabelAt("Hazır",24,95,440,23,10); status.ForeColor=Color.FromArgb(126,210,170);
      song=LabelAt("Şarkı bekleniyor",24,122,440,33,15);song.AutoEllipsis=true;
      artist=LabelAt("",24,160,440,22,10);artist.AutoEllipsis=true;time=LabelAt("",24,184,440,22,10);
      LabelAt("Discord Application ID",24,221,230,23,9);
      SetupBox(id,24,245,275,DefaultId);
      LabelAt("Görsel anahtarı (isteğe bağlı)",315,221,155,23,8);
      SetupBox(asset,315,245,151,"");
      startup.Text="Windows ile başlat";startup.Location=new Point(24,292);startup.Size=new Size(190,30);Controls.Add(startup);
      toggle.Text="Bağlan";toggle.Location=new Point(302,286);toggle.Size=new Size(164,42);toggle.FlatStyle=FlatStyle.Flat;toggle.BackColor=Color.FromArgb(240,170,70);toggle.ForeColor=Color.FromArgb(23,25,28);
      toggle.Click+=(s,e)=>{if(enabled)Stop();else Start();};Controls.Add(toggle);
      tray.Icon=SystemIcons.Application;Icon=SystemIcons.Application;tray.Text="Winamp Presence";tray.Visible=true;
      var menu=new ContextMenuStrip();menu.Items.Add("Aç",null,(s,e)=>Restore());menu.Items.Add("Çıkış",null,(s,e)=>{quit=true;Close();});tray.ContextMenuStrip=menu;tray.DoubleClick+=(s,e)=>Restore();
      Resize+=(s,e)=>{if(WindowState==FormWindowState.Minimized)Hide();};
      FormClosing+=(s,e)=>{if(!quit && e.CloseReason==CloseReason.UserClosing){e.Cancel=true;Hide();return;}closing=true;timer.Stop();if(!busy){try{if(rpc.Connected)rpc.Set(null);}catch{}rpc.Dispose();}tray.Visible=false;};
      LoadSettings();startup.Checked=HasStartup();startup.CheckedChanged+=(s,e)=>{try{SetStartup(startup.Checked);}catch(Exception ex){MessageBox.Show(ex.Message,"Başlangıç ayarı");}};
      timer.Interval=2000;timer.Tick+=(s,e)=>Tick();
      Shown+=(s,e)=>{if(Environment.GetCommandLineArgs().Length>1 && Environment.GetCommandLineArgs()[1]=="--minimized"){Start();Hide();}};
    }
    Label LabelAt(string t,int x,int y,int w,int h,int size){var l=new Label{Text=t,Location=new Point(x,y),Size=new Size(w,h),Font=new Font("Segoe UI",size),ForeColor=ForeColor};Controls.Add(l);return l;}
    void SetupBox(TextBox b,int x,int y,int w,string value){b.Location=new Point(x,y);b.Size=new Size(w,26);b.Text=value;b.BackColor=Color.FromArgb(37,43,51);b.ForeColor=Color.White;b.BorderStyle=BorderStyle.FixedSingle;Controls.Add(b);}
    void Restore(){Show();WindowState=FormWindowState.Normal;Activate();}
    void LoadSettings(){try{if(File.Exists(Settings)){var a=File.ReadAllLines(Settings);if(a.Length>0 && Regex.IsMatch(a[0],@"^\d{17,20}$"))id.Text=a[0];if(a.Length>1)asset.Text=a[1];}}catch{}}
    void SaveSettings(){Directory.CreateDirectory(Path.GetDirectoryName(Settings));File.WriteAllLines(Settings,new[]{id.Text.Trim(),asset.Text.Trim()});}
    static bool HasStartup(){using(var k=Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))return k!=null && k.GetValue("WinampPresence")!=null;}
    static void SetStartup(bool on){using(var k=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run")){if(on)k.SetValue("WinampPresence","\""+Application.ExecutablePath+"\" --minimized");else k.DeleteValue("WinampPresence",false);}}
    void Start(){
      if(!Regex.IsMatch(id.Text.Trim(),@"^\d{17,20}$")){status.Text="Geçerli Application ID gir.";return;}
      try{SaveSettings();}catch(Exception ex){status.Text="Ayar kaydedilemedi: "+ex.Message;return;}
      activeId=id.Text.Trim();activeAsset=asset.Text.Trim();enabled=true;id.Enabled=asset.Enabled=false;toggle.Text="Bağlantıyı kes";timer.Start();Tick();
    }
    void Stop(){enabled=false;timer.Stop();toggle.Enabled=false;status.Text="Bağlantı kesiliyor";if(!busy)FinishStop();}
    void FinishStop(){
      busy=true;Task.Factory.StartNew(()=>{try{if(rpc.Connected)rpc.Set(null);}catch{}rpc.Dispose();lastKey=null;lastSent=0;}).ContinueWith(t=>{if(closing)return;BeginInvoke((Action)(()=>{busy=false;id.Enabled=asset.Enabled=toggle.Enabled=true;toggle.Text="Bağlan";status.Text="Bağlantı kesildi";}));});
    }
    void Tick(){
      if(!enabled||busy||closing)return;busy=true;
      Task.Factory.StartNew(()=>{
        string wa="",report;Track track=null;
        try{
          track=Winamp.Current(out wa);
          if(!rpc.Connected){rpc.Connect(activeId);lastKey=null;lastSent=0;}
          long now=Now();string key=track==null?"none":track.Key;long anchor=track==null?0:now-track.Position/1000;
          if(key!=lastKey || (track!=null && track.State==1 && track.Position>=0 && Math.Abs(lastAnchor-anchor)>3) || now-lastSent>=30){
            rpc.Set(Rpc.Activity(track,now,activeAsset));lastKey=key;lastAnchor=anchor;lastSent=now;
          }
          report="Discord bağlı · "+wa;
        }catch(Exception e){rpc.Dispose();lastKey=null;report=e.GetBaseException().Message;}
        if(closing){rpc.Dispose();return;}
        try{BeginInvoke((Action)(()=>{busy=false;if(closing)return;if(!enabled){FinishStop();return;}status.Text=report;song.Text=track==null?wa:track.Title;artist.Text=track==null?"":track.Artist;time.Text=track==null?"":Fmt(track.Position)+" / "+Fmt(track.Length); }));}catch(InvalidOperationException){}
      });
    }
    static string Fmt(int ms){return ms<0?"--:--":TimeSpan.FromMilliseconds(ms).ToString(@"mm\:ss");}
  }
  static class Program {
    [STAThread] public static void Main(){bool first;using(var mutex=new Mutex(true,"Local\\WinampPresence-2026",out first)){if(!first){MessageBox.Show("Winamp Presence zaten çalışıyor.");return;}Application.EnableVisualStyles();Application.SetCompatibleTextRenderingDefault(false);Application.Run(new MainForm());}}
  }
}
