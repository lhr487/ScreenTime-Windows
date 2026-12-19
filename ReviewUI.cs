using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Forms=System.Windows.Forms;

partial class ScreenApp {
    static Preferences prefs;
    static bool reviewing=true;
    static DateTime cachedDate,exported;
    static History cachedHistory;
    static string reportError="";
    static void view(bool review,bool week){
        stopReplay();extra="";reviewing=review;weekly=week;
        get<ScrollViewer>("scroll").ScrollToTop();refresh();
    }
    static Report makeReport(DateTime at,List<Usage> rows){
        if(cachedHistory==null || cachedDate!=at){
            var past=tracker.read(at.AddDays(-14),14).GroupBy(x=>x.when.Date).Select(g=>new Daily(g.ToList(),tracker,prefs));
            cachedHistory=new History(past);cachedDate=at;
        }
        return new Report(new Daily(rows,tracker,prefs),cachedHistory,prefs);
    }
    static void updateReport(bool force){
        DateTime now=DateTime.Now;
        if(!force && now.Date==exported.Date && now>=exported && (now-exported).TotalSeconds<30 && (!prefs.due(now) || now.Second>5))return;
        exported=now;
        try{
            var r=makeReport(now.Date,tracker.read(now.Date,1));
            Preferences.write(Report.summaryPath(now),r.numbers(now));
            reportError="";
            if(tray!=null && tray.Visible && prefs.due(now) && r.day.active>0){
                prefs.last=now.Date;prefs.save();
                tray.ShowBalloonTip(12000,"屏幕时间 · 今晚复盘","学习 "+Report.fmt(r.day.sum[0])+"，娱乐与游戏 "+Report.fmt(r.day.leisure)+"。点击查看明日建议。",Forms.ToolTipIcon.Info);
            }else if(tray!=null && tray.Visible && !tracker.paused && r.history.warn(now,prefs,r.day)){
                prefs.warned=now.Date;prefs.save();
                tray.ShowBalloonTip(12000,"学习提醒 · "+Report.hours(r.history.peak),
                    "此前同一时段，"+r.history.total+" 段学习中有 "+r.history.hit+" 次转入娱乐。试试完成手头的小任务后再切换。",Forms.ToolTipIcon.Info);
            }
        }catch(Exception ex){reportError="复盘汇总更新失败 · "+ex.Message;}
    }
    static void changed(){
        cachedHistory=null;updateReport(true);refresh();
    }
    static void changePrefs(Action apply){
        try{apply();prefs.save();changed();}
        catch(Exception e){prefs=new Preferences();MessageBox.Show(win,e.Message,"未能保存设置");}
    }
    static void budget(){
        var menu=new ContextMenu();
        foreach(int m in new[]{0,15,30,45,60,90,120,180}){
            int pick=m;
            var opt=item(m==0?"不设娱乐上限":m+" 分钟 / 天",()=>changePrefs(()=>prefs.limit=pick));
            opt.IsChecked=m==prefs.limit;menu.Items.Add(opt);
        }
        choosing=true;menu.Closed+=(o,e)=>choosing=false;
        menu.PlacementTarget=get<Button>("budget");menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
    }
    static void guide(){
        MessageBox.Show(win,"学习时长按软件分类计算。连续学习至少 2 分钟后切到娱乐或游戏，并持续至少 30 秒，才算一次可能的中断。中间允许经过最多 5 分钟的「其他」。返回时间按下一段持续至少 2 分钟的学习起点计算，期间多次娱乐合并，未确认返回不计入平均值。空闲、暂停和跨天会分开统计。时间点精确到分钟。\n\n标为计划休息后，这一段不再算中断，但仍计入娱乐总量。娱乐上限用于对照，不会强制关闭软件。变更上限后历史页面也会按新上限显示。\n\n习惯分析只用所选日期之前的 14 天。至少有 3 天使用记录，且同一个钟点有至少 3 段可判断的学习、至少 2 天发生切换，才会提示。按个人平均切换率校正小样本。\n\nWindows 提醒只在程序运行时显示。默认离线运行。可选模型仅在主动连接后向本机 Ollama 发送问题和数字汇总。若自行配置第三方晚报，请在对应服务中管理任务。","复盘说明");
    }
    static void metric(string label,string value,string note,int index,int color){
        var box=new StackPanel();
        box.Children.Add(txt(label,13,"#657490"));
        var v=txt(value,21,inks[color]);v.FontWeight=FontWeights.Bold;v.Margin=new Thickness(0,4,0,5);box.Children.Add(v);
        var n=txt(note,12,"#52647F");n.ToolTip=note;box.Children.Add(n);
        var card=new Border{Background=Brushes.White,BorderBrush=brush("#E5EAF2"),BorderThickness=new Thickness(1),Padding=new Thickness(18,13,15,13),CornerRadius=new CornerRadius(15),Child=box,Margin=new Thickness(index==0?0:5,0,index==2?0:5,0)};
        get<UniformGrid>("metrics").Children.Add(card);
    }
    static void reviewScreen(Report report){
        Daily d=report.day;
        get<TextBlock>("recordPeriod").Text=d.first==DateTime.MinValue?"暂无记录":"记录范围  "+d.first.ToString("HH:mm")+" – "+d.last.ToString("HH:mm")+"    ·    前台 "+Report.fmt(d.active);
        get<TextBlock>("headline").Text=report.title();
        get<TextBlock>("evidence").Text=report.evidence();
        get<UniformGrid>("metrics").Children.Clear();
        metric("学习软件",Report.fmt(d.sum[0]),"最长连续 "+Report.fmt(d.longest==null?0:d.longest.sec),0,0);
        metric("娱乐与游戏",Report.fmt(d.leisure),report.goal(),1,1);
        metric("学习后转入娱乐",Report.fmt(d.interrupted),d.count+" 次切换  ·  已排除 "+(d.events.Count-d.count)+" 次休息",2,2);
        get<Button>("budget").Content="娱乐上限  "+(prefs.limit==0?"未设置":prefs.limit+" 分钟")+" ▾";
        get<TextBlock>("advice").Text=report.tip();
        get<TextBlock>("habits").Text=(d.leisure>=60?"娱乐最多的时段为 "+Report.hours(d.peak)+"，共 "+Report.fmt(d.hourPlay.Max())+"。":"")+report.habit();
        var list=get<StackPanel>("breaks");list.Children.Clear();
        if(d.events.Count==0){
            var n=txt("暂时没有符合条件的切换。短暂路过娱乐软件不会算进去。",13,"#63718A");n.Margin=new Thickness(0,6,0,3);list.Children.Add(n);
        }
        foreach(var e in d.events.AsEnumerable().Reverse()){
            var dock=new DockPanel{Margin=new Thickness(0,8,0,6)};
            string key=e.play.key;
            var action=new Button{Content=e.rest?"撤销休息标记":"标为计划休息",FontSize=12,Padding=new Thickness(10,5,10,5),Foreground=brush(e.rest?"#64728F":"#365FE9")};
            action.Click+=(o,a)=>changePrefs(()=>{if(!prefs.planned.Remove(key))prefs.planned.Add(key);});
            DockPanel.SetDock(action,Dock.Right);dock.Children.Add(action);
            var amount=txt(e.returned==null?"未确认返回":"离开 "+Report.fmt(e.away),14,e.rest?"#70839E":"#6942BB");amount.Margin=new Thickness(15,0,16,0);
            DockPanel.SetDock(amount,Dock.Right);dock.Children.Add(amount);
            var when=txt(e.left.ToString("HH:mm"),14,"#465C83");when.Width=69;dock.Children.Add(when);
            var text=txt((e.rest?"休息  ·  ":"")+e.path,14,"#253650");
            text.ToolTip=e.path+"  ·  此前学习 "+Report.fmt(e.study.sec)+"，期间娱乐 "+Report.fmt(e.fun);dock.Children.Add(text);list.Children.Add(dock);
        }
        get<TextBlock>("foot").Text=tracker.error!=""?"保存失败 · "+tracker.error:reportError!=""?reportError:
            "按软件分类估算    ·    可以在「按天」修改分类    ·    "+(prefs.reminder<0?"Windows 提醒已关闭":"Windows 提醒 23:30")+"    ·    标为休息仍计入娱乐总量";
    }
    static void snapshot(string path){
        win.UpdateLayout();
        var root=(FrameworkElement)VisualTreeHelper.GetChild(win,0);
        var bitmap=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var s=File.Create(path))png.Save(s);
    }
    static void testReview(string folder){
        DateTime d=date.AddHours(16);
        var rows=new List<Usage>();
        Action<string,int> add=(n,len)=>{
            while(len>0){
                int v=Math.Min(len,60-d.Second);
                rows.Add(new Usage(d.AddSeconds(-d.Second),n,v));len-=v;d=d.AddSeconds(v);
            }
        };
        add("星笺自习室",1500);add("纸舟浏览器",7);add("浮岛剧场",309);add("云鲸远征",71);
        add("星笺自习室",720);add("云鲸远征",2);add("星笺自习室",150);add(Tracker.Idle,240);add("云鲸远征",300);
        add("星笺自习室",210);add("云鲸远征",160);
        Daily a=new Daily(rows,tracker,prefs);
        check(a.longest.sec==1500 && a.events.Count==2 && a.interrupted==540 && a.sum[0]==2580 && a.leisure==842);
        prefs.planned.Add(a.events[0].play.key);prefs.limit=10;prefs.save();
        var b=new Daily(rows,tracker,new Preferences());
        check(b.count==1 && b.interrupted==160);
        check(prefs.due(DateTime.Today.AddHours(23.5)) && !prefs.due(DateTime.Today.AddHours(23).AddMinutes(29)));
        prefs.last=DateTime.Today;check(!prefs.due(DateTime.Today.AddHours(23.5)) && prefs.due(DateTime.Today.AddDays(1).AddHours(23.5)));
        var clones=Enumerable.Range(1,3).Select(n=>new Daily(rows.Select(x=>new Usage(x.when.AddDays(-n),x.name,x.sec)).ToList(),tracker,prefs)).ToList();
        var past=new History(clones);
        check(past.peak==16 && new History(clones.Take(2)).peak==-1);
        var r=new Report(b,past,prefs);check(r.goal().Contains("超出"));
        string json=r.numbers(DateTime.Now);File.WriteAllText(Path.Combine(folder,"sample.json"),json);
        check(!json.Contains("浮岛剧场") && !json.Contains("星笺自习室") && !json.Contains("云鲸远征"));
        reviewing=true;weekly=false;render(rows);
        reviewScreen(r);snapshot(Path.Combine(folder,"review.png"));
        var cut=new List<Usage>{new Usage(d,"星笺自习室",60),new Usage(d.AddMinutes(1),"星笺自习室",60),new Usage(d.AddMinutes(2),"云鲸远征",40){split=true}};
        check(new Daily(cut,tracker,prefs).count==0);
        cut[2].split=false;check(new Daily(cut,tracker,prefs).count==1);
        cut[2].when=d.AddMinutes(4);check(new Daily(cut,tracker,prefs).count==0);
        win.Width=780;render(new List<Usage>());snapshot(Path.Combine(folder,"empty.png"));
        view(false,false);view(false,true);view(true,false);
    }
}
