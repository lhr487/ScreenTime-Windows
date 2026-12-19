using System;
using System.IO;
using System.Linq;
using System.Globalization;
using System.Collections.Generic;
using System.Reflection;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Markup;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Forms=System.Windows.Forms;
using Drawing=System.Drawing;
using Path=System.IO.Path;

partial class ScreenApp {
    static string exe=Assembly.GetExecutingAssembly().Location;
    static string link=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Startup),"屏幕时间.lnk");
    static EventWaitHandle showSignal;
    static Application app;
    static Tracker tracker;
    static Window win;
    static Forms.NotifyIcon tray;
    static DateTime date=DateTime.Today;
    static bool weekly, quitting, choosing;
    static string[] colors={"#4379F6","#F79A4B","#9974EE","#24B6A4","#D8DFEB"};
    static string[] pale={"#EAF1FF","#FFF1DF","#F3EEFF","#E1F7F3"};
    static string[] inks={"#2255C0","#A84E09","#6942BB","#087366"};
    static SolidColorBrush brush(string c){return (SolidColorBrush)new BrushConverter().ConvertFromString(c);}
    static T get<T>(string key) where T:class {return win.FindName(key) as T;}
    static TextBlock txt(string s,double size,string color){
        return new TextBlock{Text=s,FontSize=size,Foreground=brush(color),VerticalAlignment=VerticalAlignment.Center,TextTrimming=TextTrimming.CharacterEllipsis};
    }
    static string duration(int n){
        return n>=3600?n/3600+"小时 "+n/60%60+"分":n>=60?n/60+"分 "+n%60+"秒":n+"秒";
    }
    static DateTime start(DateTime d){return weekly?d.AddDays(-(((int)d.DayOfWeek+6)%7)):d;}
    static void navigate(int offset){
        date=date.AddDays(offset*(weekly?7:1));if(date>DateTime.Today)date=DateTime.Today;get<ScrollViewer>("scroll").ScrollToTop();refresh();
    }
    static void on(string key,Action f){get<Button>(key).Click+=(o,e)=>f();}
    static void load(){
        using(Stream s=Assembly.GetExecutingAssembly().GetManifestResourceStream("Window.xaml"))win=(Window)XamlReader.Load(s);
        win.MinWidth=Math.Min(win.MinWidth,SystemParameters.WorkArea.Width);
        win.MinHeight=Math.Min(win.MinHeight,SystemParameters.WorkArea.Height);
        win.Width=Math.Min(win.Width,SystemParameters.WorkArea.Width-12);
        win.Height=Math.Min(win.Height,SystemParameters.WorkArea.Height-16);
        win.Closing+=(o,e)=>{if(!quitting){e.Cancel=true;win.Hide();tracker.flush();}};
        on("review",()=>view(true,false));on("day",()=>view(false,false));on("week",()=>view(false,true));on("budget",budget);on("rules",guide);
        on("today",()=>{date=DateTime.Today;refresh();});on("prev",()=>navigate(-1));on("next",()=>navigate(1));
        on("pause",toggle);on("options",settings);initExtra();
    }
    static void toggle(){
        tracker.paused=!tracker.paused;tracker.separate=true;tracker.flush();updateReport(true);updateTray();refresh();
    }
    static void exit(){
        quitting=true;tracker.flush();tray.Visible=false;app.Shutdown();
    }
    static void autostart(){
        try{
            if(File.Exists(link))File.Delete(link);
            else{
                dynamic shell=Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell"));
                dynamic shortcut=shell.CreateShortcut(link);shortcut.TargetPath=exe;shortcut.Arguments="--tray";shortcut.WorkingDirectory=Path.GetDirectoryName(exe);shortcut.Save();
            }
        }catch(Exception e){MessageBox.Show(e.Message,"无法修改登录启动");}
    }
    static MenuItem item(string name,Action f){var m=new MenuItem{Header=name,Padding=new Thickness(8,6,12,6)};m.Click+=(o,e)=>f();return m;}
    static void settings(){
        var menu=new ContextMenu();
        var auto=item("登录 Windows 后自动记录",autostart);auto.IsChecked=File.Exists(link);menu.Items.Add(auto);
        var warn=item("学习时提前提醒易切换时段",()=>changePrefs(()=>prefs.headsUp=!prefs.headsUp));
        warn.IsChecked=prefs.headsUp;menu.Items.Add(warn);
        var reminder=item("23:30 Windows 复盘提醒",()=>changePrefs(()=>prefs.reminder=prefs.reminder<0?1410:-1));
        reminder.IsChecked=prefs.reminder>=0;menu.Items.Add(reminder);
        menu.Items.Add(item("复盘说明与晚报隐私",guide));
        menu.Items.Add(item("打开本地记录文件夹",()=>System.Diagnostics.Process.Start("explorer.exe","\""+Tracker.folder+"\"")));
        menu.Items.Add(item("统计说明",()=>MessageBox.Show(win,"每秒统计一次前台窗口。连续 3 分钟没有键鼠输入后，从第 3 分钟结束时开始计为空闲，观看视频或听课时也可能如此。锁屏计为空闲，睡眠、关机、暂停和退出期间不补算。\n\n点击排行中的分类即可调整，修改会应用到该程序的全部历史记录。浏览器按整个程序统计。\n\n数据仅保存在本机，按分钟记录程序名和秒数。关闭窗口后继续在托盘运行。暂停只在本次运行期间有效。","统计说明")));
        menu.Items.Add(new Separator());menu.Items.Add(item("退出并停止记录",exit));
        menu.PlacementTarget=get<Button>("options");menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
    }
    static void bring(){
        date=DateTime.Today;refresh();win.Show();if(win.WindowState==WindowState.Minimized)win.WindowState=WindowState.Normal;win.Activate();
    }
    static Forms.ToolStripItem trayPause;
    static void updateTray(){
        tray.Text="屏幕时间 · "+(tracker.paused?"已暂停":tracker.error!=""?"保存失败":"记录中");
        trayPause.Text=tracker.paused?"继续记录":"暂停记录";
    }
    static void setupTray(){
        tray=new Forms.NotifyIcon{Icon=Drawing.Icon.ExtractAssociatedIcon(exe)};
        var menu=new Forms.ContextMenuStrip();
        menu.Items.Add("打开屏幕时间",null,(o,e)=>bring());
        trayPause=menu.Items.Add("暂停记录",null,(o,e)=>toggle());
        menu.Items.Add("退出并停止记录",null,(o,e)=>exit());
        tray.ContextMenuStrip=menu;tray.MouseClick+=(o,e)=>{if(e.Button==Forms.MouseButtons.Left)bring();};
        tray.BalloonTipClicked+=(o,e)=>{extra="";stopReplay();reviewing=true;weekly=false;bring();};
        updateTray();tray.Visible=true;
        win.Icon=System.Windows.Interop.Imaging.CreateBitmapSourceFromHIcon(tray.Icon.Handle,Int32Rect.Empty,BitmapSizeOptions.FromEmptyOptions());
    }
    static void refresh(){
        try{render(tracker.read(start(date),weekly?7:1));}
        catch(Exception e){get<TextBlock>("foot").Text="读取记录失败 · "+e.Message;}
    }
    static void render(List<Usage> data){
        var first=start(date);
        get<Button>("next").IsEnabled=first<start(DateTime.Today);
        get<Button>("today").Content=weekly?"本周":"今天";
        get<TextBlock>("period").Text=weekly?first.ToString("yyyy/M/d")+" – "+first.AddDays(6).ToString("M/d"):date.ToString("yyyy年M月d日  ddd",new CultureInfo("zh-CN"));
        foreach(string key in new[]{"review","day","week","trace","ask"}){
            var b=get<Button>(key);bool chosen=key==(extra!=""?extra:reviewing?"review":weekly?"week":"day");
            b.Background=brush(chosen?"#365FE9":"#FFFFFF");b.Foreground=brush(chosen?"#FFFFFF":"#334361");
        }
        get<TextBlock>("status").Text=tracker.paused?"已暂停":tracker.error!=""?"保存失败":"正在记录";
        get<System.Windows.Shapes.Ellipse>("dot").Fill=brush(tracker.error!=""?"#E65C54":tracker.paused?"#F6B446":"#19AD83");
        get<Button>("pause").Content=tracker.paused?"继续记录":"暂停记录";
        get<StackPanel>("traceView").Visibility=extra=="trace"?Visibility.Visible:Visibility.Collapsed;
        get<StackPanel>("askView").Visibility=extra=="ask"?Visibility.Visible:Visibility.Collapsed;
        get<StackPanel>("statsView").Visibility=reviewing||extra!=""?Visibility.Collapsed:Visibility.Visible;
        get<StackPanel>("reportView").Visibility=reviewing?Visibility.Visible:Visibility.Collapsed;
        if(extra=="trace"){renderTrace(data);return;}
        if(extra=="ask"){renderAsk();return;}
        if(reviewing){reviewScreen(makeReport(date,data));return;}
        int[] total=new int[5];int bins=weekly?7:24;
        int[,] buckets=new int[bins,5];
        foreach(var r in data){
            int c=tracker.cat(r.name);total[c]+=r.sec;
            buckets[weekly?(r.when.Date-first).Days:r.when.Hour,c]+=r.sec;
        }
        int active=total.Sum()-total[4];
        get<TextBlock>("total").Text=duration(active);
        get<TextBlock>("idle").Text="空闲  "+duration(total[4]);
        Grid ratio=get<Grid>("ratio");ratio.ColumnDefinitions.Clear();ratio.Children.Clear();
        var legend=get<UniformGrid>("legend");legend.Children.Clear();
        for(int i=0;i<4;i++){
            ratio.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(total[i],GridUnitType.Star)});
            if(total[i]>0){var part=new Border{Background=brush(colors[i])};Grid.SetColumn(part,i);ratio.Children.Add(part);}
            var box=new StackPanel{Orientation=Orientation.Horizontal};
            box.Children.Add(new Border{Background=brush(colors[i]),CornerRadius=new CornerRadius(4),Height=8,Width=8,Margin=new Thickness(0,0,6,0)});
            box.Children.Add(txt(Tracker.labels[i]+"  "+(active==0?"0%":((double)total[i]/active).ToString("P0",CultureInfo.InvariantCulture).Replace(" ","")),13,"#FFFFFF"));
            box.ToolTip=duration(total[i]);legend.Children.Add(box);
        }
        chart(buckets,bins);ranking(data,active);
        get<TextBlock>("foot").Text=tracker.error!=""?"保存失败 · "+tracker.error:
            (data.Count>0?"首条记录 "+data.Min(x=>x.when).ToString(weekly?"M/d HH:mm":"HH:mm")+"    ·    ":"")+"连续 3 分钟无操作后计为空闲    ·    点击分类可修改    ·    关闭窗口后继续在托盘记录";
    }
    static void chart(int[,] buckets,int n){
        get<TextBlock>("chartTitle").Text=weekly?"每日分布":"分时分布";
        var graph=get<Grid>("graph");graph.Children.Clear();
        var ticks=get<UniformGrid>("ticks");ticks.Children.Clear();ticks.Columns=n;
        int[] sums=new int[n];
        for(int b=0;b<n;b++)for(int c=0;c<5;c++)sums[b]+=buckets[b,c];
        int max=sums.Max(),ceiling=weekly?Math.Max(7200,((max+7199)/7200)*7200):max>1800?3600:max>600?1800:max>120?600:120;
        for(int j=0;j<3;j++){
            var align=j==0?VerticalAlignment.Top:j==1?VerticalAlignment.Center:VerticalAlignment.Bottom;
            var label=txt((ceiling*(2-j)/2/(weekly?3600:60))+(weekly?"时":"分"),11,"#8190A6");label.VerticalAlignment=align;graph.Children.Add(label);
            graph.Children.Add(new Border{Height=1,Background=brush("#E8ECF4"),VerticalAlignment=align,Margin=new Thickness(43,0,0,0)});
        }
        var bars=new UniformGrid{Rows=1,Columns=n,Margin=new Thickness(43,0,0,0)};graph.Children.Add(bars);
        for(int b=0;b<n;b++){
            string day=weekly?"周"+"一二三四五六日"[b]:b.ToString("00");
            var tick=txt(weekly || b%3==0?day:"",11,"#657590");tick.HorizontalAlignment=HorizontalAlignment.Center;ticks.Children.Add(tick);
            Grid col=new Grid{Background=Brushes.Transparent};
            string tip=day+(weekly?"":" 时")+"  ·  前台 "+duration(sums[b]-buckets[b,4]);
            col.RowDefinitions.Add(new RowDefinition{Height=new GridLength(Math.Max(0,ceiling-sums[b]),GridUnitType.Star)});
            for(int c=4;c>=0;c--){
                int sec=buckets[b,c];if(sec==0)continue;
                tip+="\n"+Tracker.labels[c]+"   "+duration(sec);
                col.RowDefinitions.Add(new RowDefinition{Height=new GridLength(sec,GridUnitType.Star),MinHeight=2});
                var block=new Border{Background=brush(colors[c]),Margin=new Thickness(weekly?10:2,0,weekly?10:2,0),CornerRadius=new CornerRadius(2)};
                Grid.SetRow(block,col.RowDefinitions.Count-1);col.Children.Add(block);
            }
            col.ToolTip=tip;bars.Children.Add(col);
        }
    }
    static void ranking(List<Usage> data,int active){
        var rows=get<StackPanel>("rows");rows.Children.Clear();
        var groups=data.Where(x=>x.name!=Tracker.Idle).GroupBy(x=>x.name,StringComparer.OrdinalIgnoreCase).OrderByDescending(g=>g.Sum(x=>x.sec)).ToList();
        get<TextBlock>("count").Text=groups.Count+" 个应用";
        if(groups.Count==0){
            var empty=txt("这段时间还没有前台记录",14,"#72809B");empty.Margin=new Thickness(0,48,0,0);empty.HorizontalAlignment=HorizontalAlignment.Center;rows.Children.Add(empty);
        }
        foreach(var group in groups){
            string name=group.Key;int cat=tracker.cat(name),sec=group.Sum(x=>x.sec);
            var row=new Grid{Height=48};
            foreach(var width in new[]{-2,98,-2,128})row.ColumnDefinitions.Add(new ColumnDefinition{Width=width<0?new GridLength(-width,GridUnitType.Star):new GridLength(width)});
            var title=txt(Tracker.display(name),14,"#253650");title.FontWeight=FontWeights.Medium;title.Margin=new Thickness(0,0,12,0);
            title.ToolTip=name+"  ·  首次与最近记录  "+group.Min(x=>x.when).ToString(weekly?"M/d HH:mm":"HH:mm")+" – "+group.Max(x=>x.when).ToString(weekly?"M/d HH:mm":"HH:mm");
            row.Children.Add(title);
            var btn=new Button{Content=Tracker.labels[cat]+"  ▾",Background=brush(pale[cat]),BorderBrush=Brushes.Transparent,Foreground=brush(inks[cat]),FontSize=12,Padding=new Thickness(9,4,9,4),VerticalAlignment=VerticalAlignment.Center,HorizontalAlignment=HorizontalAlignment.Left};
            btn.Click+=(o,e)=>{
                var menu=new ContextMenu();
                for(int k=0;k<4;k++){
                    int choice=k;
                    var opt=item(Tracker.labels[k],()=>{
                        try{tracker.setCat(name,choice);changed();}catch(Exception ex){MessageBox.Show(ex.Message,"分类保存失败");}
                    });opt.IsChecked=choice==cat;menu.Items.Add(opt);
                }
                choosing=true;menu.Closed+=(sender,ev)=>choosing=false;menu.PlacementTarget=btn;menu.Placement=PlacementMode.Bottom;menu.IsOpen=true;
            };
            Grid.SetColumn(btn,1);row.Children.Add(btn);
            var bar=new Grid{Height=7,Background=brush("#EDF1F7"),Margin=new Thickness(0,0,56,0)};
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(sec,GridUnitType.Star)});
            bar.ColumnDefinitions.Add(new ColumnDefinition{Width=new GridLength(active-sec,GridUnitType.Star)});
            bar.Children.Add(new Border{Background=brush(colors[cat]),CornerRadius=new CornerRadius(4)});
            Grid.SetColumn(bar,2);row.Children.Add(bar);
            string pct=sec*100<active?"<1%":Math.Round(100.0*sec/active)+"%";
            var share=txt(pct,12,"#63718A");share.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(share,2);row.Children.Add(share);
            var elapsed=txt(duration(sec),14,"#233351");elapsed.HorizontalAlignment=HorizontalAlignment.Right;Grid.SetColumn(elapsed,3);row.Children.Add(elapsed);
            rows.Children.Add(new Border{BorderThickness=new Thickness(0,1,0,0),BorderBrush=brush("#EDF1F7"),Child=row});
        }
    }
    static void check(bool v){if(!v)throw new Exception("Test failure");}
    static void test(string folder){
        Tracker.folder=folder;tracker=new Tracker();date=new DateTime(2024,6,15);DateTime d=date;
        tracker.setCat("星笺自习室",0);tracker.setCat("浮岛剧场",1);tracker.setCat("云鲸远征",2);tracker.setCat("纸舟浏览器",3);
        check(Tracker.inactive(true,0)&&Tracker.inactive(false,180000)&&!Tracker.inactive(false,179999));
        tracker.record(d.AddSeconds(1),"云鲸远征",4);tracker.record(d.AddHours(4),"云鲸远征",1000);
        check(tracker.read(d,1).Sum(x=>x.sec)==2);tracker.flush();check(tracker.error=="");
        check(tracker.read(d.AddDays(-1),2).Sum(x=>x.sec)==4);
        tracker.setCat("abc",1);check(new Tracker().cat("abc")==1 && tracker.cat("云鲸远征")==2);
        tracker.paused=true;Thread.Sleep(1100);tracker.tick();check(tracker.read(d,1).Sum(x=>x.sec)==2);
        check(tracker.read(d.AddDays(-1),1)[0].split);tracker.paused=false;prefs=new Preferences();load();weekly=true;reviewing=false;
        check(start(d).DayOfWeek==DayOfWeek.Monday);
        var rows=new List<Usage>();
        foreach(string name in new[]{"星笺自习室","云鲸远征","纸舟浏览器","浮岛剧场",Tracker.Idle}){
            for(int k=0;k<5;k++)rows.Add(new Usage(start(d).AddDays(k).AddHours(12),name,((k+1)*817+name.Length*53)));
        }
        render(rows);check(get<StackPanel>("rows").Children.Count==4);
        win.ShowInTaskbar=false;win.ShowActivated=false;win.WindowStartupLocation=WindowStartupLocation.Manual;win.Left=-10000;win.Show();win.UpdateLayout();
        var root=(FrameworkElement)VisualTreeHelper.GetChild(win,0);
        var bitmap=new RenderTargetBitmap((int)root.ActualWidth,(int)root.ActualHeight,96,96,PixelFormats.Pbgra32);
        bitmap.Render(root);var png=new PngBitmapEncoder();png.Frames.Add(BitmapFrame.Create(bitmap));
        using(var s=File.Create(Path.Combine(folder,"preview.png")))png.Save(s);
        weekly=false;render(tracker.read(d,1));win.UpdateLayout();testReview(folder);checkV2(folder);
        File.WriteAllText(Path.Combine(folder,"ok.txt"),"PASS");quitting=true;win.Close();
    }
    [STAThread]static int Main(string[] args){
        bool testing=args.Length==2 && args[0]=="--test";
        try{
            app=new Application{ShutdownMode=ShutdownMode.OnExplicitShutdown};
            if(testing){test(args[1]);return 0;}
            bool created;
            using(showSignal=new EventWaitHandle(false,EventResetMode.AutoReset,@"Local\ScreenTimeLocal_Show_5509",out created)){
                if(!created){if(!args.Contains("--tray"))showSignal.Set();return 0;}
                tracker=new Tracker();prefs=new Preferences();tracker.start();load();setupTray();updateReport(true);
                app.SessionEnding+=(o,e)=>{quitting=true;tracker.flush();};
                app.Exit+=(o,e)=>{tracker.flush();tray.Visible=false;updateReport(true);tray.Dispose();};
                DateTime nowDay=DateTime.Today;int cycle=0;
                var timer=new DispatcherTimer{Interval=TimeSpan.FromMilliseconds(500)};
                timer.Tick+=(o,e)=>{
                    tracker.tick();
                    if(nowDay!=DateTime.Today){if(date==nowDay)date=DateTime.Today;nowDay=DateTime.Today;}
                    if(showSignal.WaitOne(0))bring();
                    if(++cycle>=10){cycle=0;updateReport(false);updateTray();if(win.IsVisible && win.WindowState!=WindowState.Minimized && !choosing)refresh();}
                };
                timer.Start();if(!args.Contains("--tray"))bring();return app.Run();
            }
        }catch(Exception e){
            if(testing)File.WriteAllText(Path.Combine(args[1],"error.txt"),e.ToString());
            else MessageBox.Show(e.Message,"屏幕时间运行出错");
            return 1;
        }
    }
}
