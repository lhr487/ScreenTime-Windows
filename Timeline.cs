using System;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Controls;
using System.Windows.Threading;
using System.Collections.Generic;

class Clip {
    public int from,to,cat,sec,index;
    public string app;
    public string stamp {get{return clock(from);}}
    public static string clock(int s){return (s/3600).ToString("00")+":"+(s/60%60).ToString("00");}
}
class Tape {
    public List<Clip> clips=new List<Clip>();
    public int first,last;
    static bool adjacent(Usage a,Usage b){
        return !b.split && a.when.Date==b.when.Date && b.when==a.when.AddMinutes(1);
    }
    static int[] layoutStarts(List<Usage> rows){
        var starts=new int[rows.Count];
        int cursor=0;
        for(int i=0;i<rows.Count;){
            int end=i+1,seconds=rows[i].sec;
            while(end<rows.Count && !rows[end].split && rows[end].when==rows[i].when)
                seconds+=rows[end++].sec;
            int minute=rows[i].when.Hour*3600+rows[i].when.Minute*60;
            cursor=Math.Max(cursor,minute);
            // Only the first bucket of a continuous recording can start late.
            if((i==0 || !adjacent(rows[i-1],rows[i])) && end<rows.Count && adjacent(rows[end-1],rows[end]))
                cursor=Math.Max(cursor,minute+60-seconds);
            for(;i<end;i++){
                starts[i]=cursor;
                cursor+=rows[i].sec;
            }
        }
        return starts;
    }
    public Tape(List<Usage> rows,Tracker tracker){
        // Existing files contain an ordered list within each minute. Offsets are approximate.
        var starts=layoutStarts(rows);
        for(int i=0;i<rows.Count;i++){
            Usage u=rows[i];int t=starts[i];
            var prior=clips.LastOrDefault();
            if(prior==null || u.split || t!=prior.to || prior.app!=u.name ||
               (u.when!=rows[i-1].when && !adjacent(rows[i-1],u))){
                prior=new Clip{from=t,cat=tracker.cat(u.name),app=u.name,index=i};
                clips.Add(prior);
            }
            prior.sec+=u.sec;prior.to=t+u.sec;
        }
        if(clips.Count==0)return;
        first=clips[0].from;last=clips.Last().to-1;
    }
    public int locate(int time){
        int l=0,r=clips.Count;
        while(l<r){int mid=(l+r)/2;if(clips[mid].to<=time)l=mid+1;else r=mid;}
        return l;
    }
}
class TapeBar:FrameworkElement {
    public Tape tape;
    public Brush[] palette;
    protected override void OnRender(DrawingContext dc){
        if(tape==null)return;
        double scale=ActualWidth/(tape.last+1-tape.first);
        foreach(Clip c in tape.clips){
            double x=(c.from-tape.first)*scale;
            dc.DrawRectangle(palette[c.cat],null,new Rect(x,0,Math.Max(.6,(c.to-c.from)*scale),ActualHeight));
        }
    }
}
partial class ScreenApp {
    static string extra="";
    static Tape tape;
    static DateTime tapeDate;
    static DispatcherTimer replay;
    static bool moving;
    static Slider scrub;
    static TapeBar bar;
    static int selected;
    static void initExtra(){
        on("trace",()=>openExtra("trace"));on("ask",()=>openExtra("ask"));
        on("openTrace",()=>openExtra("trace"));
        bar=new TapeBar{palette=colors.Select(x=>(Brush)brush(x)).ToArray(),ClipToBounds=true};
        get<Border>("film").Child=bar;
        scrub=get<Slider>("scrub");
        scrub.ValueChanged+=(o,e)=>{if(!moving)showClip();};
        scrub.PreviewMouseLeftButtonDown+=(o,e)=>stopReplay();
        replay=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(1250)};
        replay.Tick+=(o,e)=>stepClip(1);
        on("backClip",()=>{stopReplay();stepClip(-1);});
        on("nextClip",()=>{stopReplay();stepClip(1);});
        on("playClip",()=>{
            if(replay.IsEnabled){stopReplay();return;}
            if(selected>=tape.clips.Count-1)jump(0);
            get<Button>("playClip").Content="暂停";replay.Start();
        });
        for(int i=0;i<6;i++){
            var k=get<StackPanel>("traceKeys");
            k.Children.Add(new Border{Width=10,Height=10,Background=brush(i==5?"#34496F":colors[i]),CornerRadius=new CornerRadius(3),Margin=new Thickness(0,0,6,0)});
            var l=txt(i==5?"未记录":Tracker.labels[i],12,"#DAE5FB");l.Margin=new Thickness(0,0,19,0);k.Children.Add(l);
        }
        win.IsVisibleChanged+=(o,e)=>{if(!win.IsVisible)stopReplay();};
        initChat();
    }
    static void openExtra(string tab){
        stopReplay();extra=tab;weekly=reviewing=false;
        get<ScrollViewer>("scroll").ScrollToTop();refresh();
    }
    static void stopReplay(){
        if(replay==null)return;
        replay.Stop();get<Button>("playClip").Content="播放";
    }
    static void jump(int i){
        if(i<0 || i>=tape.clips.Count)return;
        scrub.Value=tape.clips[i].from;showClip();
    }
    static void stepClip(int delta){
        int target=selected+delta;
        if(selected>=0 && selected<tape.clips.Count && scrub.Value<tape.clips[selected].from && delta>0)target=selected;
        if(target>=tape.clips.Count || target<0){stopReplay();return;}
        jump(target);
    }
    static void showClip(){
        if(tape==null)return;
        int at=(int)scrub.Value;
        var clips=tape.clips;
        selected=tape.locate(at);
        bool gap=selected>=clips.Count || clips[selected].from>at;
        var focus=gap?null:clips[selected];
        get<Button>("backClip").IsEnabled=selected>0;
        get<Button>("nextClip").IsEnabled=selected<clips.Count-1 || gap && clips.Count>0;
        get<Button>("playClip").IsEnabled=clips.Count>1;
        get<TextBlock>("clipTitle").Text=clips.Count==0?"这一天还没有记录":Clip.clock(at)+"   ·   "+(gap?"这段时间没有记录":Tracker.display(focus.app));
        get<TextBlock>("clipSub").Text=gap?"拖动滑块或切换日期，查看已记录的片段。":Tracker.labels[focus.cat]+"    /    本段 "+Report.fmt(focus.sec)+"    /    拖动滑块查看前后活动";
        get<TextBlock>("position").Text=(gap?"":(selected+1)+" / ")+clips.Count+" 段";
        var list=get<StackPanel>("segments");list.Children.Clear();
        int begin=Math.Max(0,Math.Min(selected-2,clips.Count-5));
        for(int i=begin;i<Math.Min(clips.Count,begin+5);i++){
            int pos=i;var c=clips[i];
            var line=new DockPanel{Height=33};
            var len=txt(Report.fmt(c.sec),13,"#495C7B");len.Width=105;len.TextAlignment=TextAlignment.Right;DockPanel.SetDock(len,Dock.Right);line.Children.Add(len);
            var label=txt(Tracker.labels[c.cat],12,c.cat==4?"#74849C":inks[c.cat]);label.Width=64;DockPanel.SetDock(label,Dock.Right);line.Children.Add(label);
            var time=txt(c.stamp,13,"#51627D");time.Width=64;line.Children.Add(time);
            line.Children.Add(new Border{Width=4,Height=16,Background=bar.palette[c.cat],CornerRadius=new CornerRadius(2),Margin=new Thickness(0,0,13,0)});
            line.Children.Add(txt(Tracker.display(c.app),14,c==focus?"#244DB8":"#28344B"));
            var box=new Border{Child=line,Background=brush(c==focus?"#EAF1FF":"#FFFFFF"),CornerRadius=new CornerRadius(7),Padding=new Thickness(11,0,11,0),Cursor=System.Windows.Input.Cursors.Hand};
            box.MouseLeftButtonDown+=(o,e)=>{stopReplay();jump(pos);};list.Children.Add(box);
        }
    }
    static void renderTrace(List<Usage> rows){
        bool reset=tapeDate!=date || tape==null || tape.clips.Count==0;
        if(reset)stopReplay();
        var d=new Daily(rows,tracker,prefs);
        tapeDate=date;tape=new Tape(rows,tracker);bar.tape=tape;bar.InvalidateVisual();
        moving=true;
        scrub.Minimum=tape.first;scrub.Maximum=tape.last;
        if(reset)scrub.Value=tape.first;
        scrub.IsEnabled=tape.clips.Count>0;
        moving=false;
        get<TextBlock>("axisLeft").Text=rows.Count==0?"":Clip.clock(tape.first);
        get<TextBlock>("axisMid").Text=tape.last-tape.first<120?"":Clip.clock((tape.last+tape.first)/2);
        get<TextBlock>("axisRight").Text=rows.Count==0?"":Clip.clock(tape.last);
        get<TextBlock>("recovery").Text=d.count+" 次切换   ·   "+d.completed.Count+" 次返回"+(d.meanReturn>0?"   ·   平均离开 "+Report.fmt(d.meanReturn):"");
        var list=get<StackPanel>("journeys");list.Children.Clear();
        if(d.events.Count==0)list.Children.Add(txt("没有符合条件的学习转娱乐片段，可以直接在上方回放。",13,"#64748B"));
        foreach(var item in d.events.AsEnumerable().Reverse()){
            var row=new DockPanel{Margin=new Thickness(0,7,0,4)};
            var locate=new Button{Content="定位",Padding=new Thickness(11,5,11,5),FontSize=12,VerticalAlignment=VerticalAlignment.Center};
            int target=tape.clips.FindIndex(x=>x.index>=item.play.index);
            locate.Click+=(o,e)=>{stopReplay();jump(target);get<ScrollViewer>("scroll").ScrollToTop();};
            DockPanel.SetDock(locate,Dock.Right);row.Children.Add(locate);
            var detail=new StackPanel{Margin=new Thickness(0,0,12,0)};
            var heading=txt((item.rest?"计划休息    ":"")+item.path,14,item.rest?"#73839D":"#24375D");
            heading.ToolTip=item.path;heading.FontWeight=FontWeights.SemiBold;detail.Children.Add(heading);
            string note=item.returned==null?"未确认返回，不计入平均值":item.returned.first.ToString("HH:mm")+" 返回    ·    离开 "+Report.fmt(item.away);
            var sub=txt(item.left.ToString("HH:mm")+" 左右离开    ·    娱乐 "+Report.fmt(item.fun)+"    ·    "+note,12,"#617491");
            sub.Margin=new Thickness(0,4,0,0);detail.Children.Add(sub);row.Children.Add(detail);list.Children.Add(row);
        }
        get<TextBlock>("foot").Text="时间点精确到分钟，同分钟按记录顺序排列    ·    播放会跳过空白    ·    连续使用学习软件 2 分钟才确认返回";
        showClip();
    }
}
