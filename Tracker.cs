using System;
using System.IO;
using System.Text;
using System.Linq;
using System.Diagnostics;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Threading;
using Microsoft.Win32;

class Usage {
    public DateTime when;
    public string name;
    public int sec; public bool split;
    public Usage(DateTime d,string n,int s){when=d;name=n;sec=s;}
}
class Tracker {
    public const string Idle=":idle", Desktop=":desktop", Unknown=":unknown";
    public static readonly string[] labels={"学习","娱乐","游戏","其他","空闲"};
    public static string folder=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"ScreenTimeLocal");
    public static string file(DateTime day){return Path.Combine(folder,day.ToString("yyyy-MM-dd")+".csv");}
    static Dictionary<string,string> names=new Dictionary<string,string>(StringComparer.OrdinalIgnoreCase){
        {"msedge","Microsoft Edge"},{"chrome","Google Chrome"},{"firefox","Firefox"},{"weixin","微信"},{"wechat","微信"},{"douyin","抖音"},{"douyin_tray","抖音托盘"},{"Taskmgr","任务管理器"},
        {"steam","Steam"},{"steamwebhelper","Steam"},{"cs2","CS2"},{"notepad","记事本"},{"explorer","文件资源管理器"},
        {"applicationframehost","Windows 应用"},{"systemsettings","Windows 设置"},{"QQMusic","QQ 音乐"},{"cloudmusic","网易云音乐"},
        {"ChatGPT","ChatGPT / Codex"},{"Code","Visual Studio Code"},{"WINWORD","Word"},{"POWERPNT","PowerPoint"},{"EXCEL","Excel"},
        {"ScreenTime","屏幕时间"},{"SearchHost","Windows 搜索"},{"StartMenuExperienceHost","开始菜单"},{Desktop,"桌面 / 任务栏"},{Unknown,"未识别窗口"},{Idle,"空闲"}
    };
    public static string display(string n){string val;return names.TryGetValue(n,out val)?val:n;}
    Dictionary<string,int> category=new Dictionary<string,int>(StringComparer.OrdinalIgnoreCase);
    string settings {get{return Path.Combine(folder,"categories.tsv");}}
    public Tracker(){
        Directory.CreateDirectory(folder);
        if(File.Exists(settings))foreach(string line in File.ReadAllLines(settings)){
            string[] a=line.Split('\t');int i;
            if(a.Length==2 && int.TryParse(a[1],out i) && i>=0 && i<4)category[a[0]]=i;
        }
    }
    public int cat(string n){
        if(n==Idle)return 4;
        int v;if(category.TryGetValue(n,out v))return v;
        switch(n.ToLowerInvariant()){
            case "致学教育":case "kaimingzhixue":case "anki":case "youdao":case "geogebra":return 0;
            case "douyin":case "qqmusic":case "cloudmusic":case "bilibili":case "kugou":case "iqiyi":case "potplayermini64":return 1;
            case "cs2":case "steam":case "steamwebhelper":case "valorant-win64-shipping":case "league of legends":case "genshinimpact":case "yuanshen":case "minecraft":case "完美世界竞技平台":return 2;
            default:return 3;
        }
    }
    public void setCat(string n,int v){
        var next=new Dictionary<string,int>(category,StringComparer.OrdinalIgnoreCase);next[n]=v;
        File.WriteAllLines(settings+".new",next.Select(k=>k.Key+"\t"+k.Value));
        if(File.Exists(settings))File.Replace(settings+".new",settings,null);else File.Move(settings+".new",settings);
        category=next;
    }
    [StructLayout(LayoutKind.Sequential)]struct Input {public uint size,tick;}
    [DllImport("user32.dll")]static extern bool GetLastInputInfo(ref Input data);
    [DllImport("user32.dll")]static extern IntPtr GetForegroundWindow();
    [DllImport("user32.dll")]static extern uint GetWindowThreadProcessId(IntPtr h,out int id);
    [DllImport("user32.dll",CharSet=CharSet.Unicode)]static extern int GetClassName(IntPtr h,StringBuilder s,int count);
    [DllImport("user32.dll")]static extern IntPtr OpenInputDesktop(uint flags,bool inherit,uint access);
    [DllImport("user32.dll")]static extern bool CloseDesktop(IntPtr desk);
    volatile bool locked;
    public volatile bool paused;
    public string current="";
    public string error="";
    public static bool inactive(bool isLocked,uint ms){return isLocked || ms>=180000;}
    public string detect(){
        Input info=new Input{size=8};
        if(locked || (GetLastInputInfo(ref info) && inactive(false,unchecked((uint)Environment.TickCount-info.tick))))return Idle;
        IntPtr desktop=OpenInputDesktop(0,false,1);
        if(desktop==IntPtr.Zero)return Idle;
        CloseDesktop(desktop);
        IntPtr h=GetForegroundWindow();int id;
        if(h==IntPtr.Zero || GetWindowThreadProcessId(h,out id)==0 || id==0)return Unknown;
        StringBuilder s=new StringBuilder(128);GetClassName(h,s,128);
        switch(s.ToString()){case "Progman":case "WorkerW":case "Shell_TrayWnd":case "Shell_SecondaryTrayWnd":return Desktop;}
        try{using(Process p=Process.GetProcessById(id)){
            string n=p.ProcessName;
            if(n=="LockApp" || n=="LogonUI")return Idle;
            return n;
        }}catch{return Unknown;}
    }
    List<Usage> pending=new List<Usage>(); public bool separate=true;
    public void record(DateTime d,string n,int seconds){
        if(seconds<1 || seconds>5){separate=true;return;}
        for(int i=seconds-1;i>=0;i--){
            DateTime t=d.AddSeconds(-i);
            t=new DateTime(t.Year,t.Month,t.Day,t.Hour,t.Minute,0);
            Usage last=pending.LastOrDefault();
            if(!separate && last!=null && last.when==t && last.name==n)last.sec++;else pending.Add(new Usage(t,n,1){split=separate});separate=false;
        }
    }
    public void flush(){
        try{
            while(pending.Count>0){
                DateTime d=pending[0].when.Date;
                var rows=pending.TakeWhile(x=>x.when.Date==d).Select(x=>x.when.ToString("HHmm")+","+x.sec+","+(x.split?":start:":"")+x.name).ToArray();
                File.AppendAllLines(file(d),rows,new UTF8Encoding(false));pending.RemoveRange(0,rows.Length);
            }
            error="";
        }catch(Exception e){error=e.Message;}
    }
    public List<Usage> read(DateTime start,int days){
        var result=new List<Usage>();
        for(int j=0;j<days;j++){
            DateTime day=start.AddDays(j);string path=file(day);
            if(!File.Exists(path))continue;
            foreach(string line in File.ReadLines(path)){
                string[] a=line.Split(new[]{','},3);int t,v;
                if(a.Length==3 && a[2].Length>0 && int.TryParse(a[0],out t) && t>=0 && t<2400 && t%100<60 && int.TryParse(a[1],out v) && v>0 && v<=60 && a[2]!=":start:")
                    result.Add(new Usage(day.AddHours(t/100).AddMinutes(t%100),a[2].StartsWith(":start:")?a[2].Substring(7):a[2],v){split=a[2].StartsWith(":start:")});
            }
        }
        result.AddRange(pending.Where(x=>x.when>=start && x.when<start.AddDays(days)));
        return result;
    }
    Stopwatch clock=Stopwatch.StartNew();long previous,lastWrite;
    DateTime lastSample;
    public void start(){
        SystemEvents.SessionSwitch+=(o,e)=>{
            if(e.Reason==SessionSwitchReason.SessionLock || e.Reason==SessionSwitchReason.RemoteDisconnect)locked=true;
            if(e.Reason==SessionSwitchReason.SessionUnlock || e.Reason==SessionSwitchReason.RemoteConnect || e.Reason==SessionSwitchReason.ConsoleConnect)locked=false;
        };
        current=detect();previous=clock.ElapsedMilliseconds;
    }
    public void tick(){
        long now=clock.ElapsedMilliseconds;
        int count=(int)((now-previous)/1000);
        if(count<1)return;
        previous+=1000L*count;
        if(!paused){
            current=detect();
            DateTime wall=DateTime.Now;
            if(Math.Abs((wall-lastSample).TotalSeconds-count)>3)separate=true;
            lastSample=wall;
            record(wall,current,count);
        }
        if(now-lastWrite>=15000){flush();lastWrite=now;}
    }
}
