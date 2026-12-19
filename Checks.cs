using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Windows.Controls;
using System.Reflection;

[assembly: AssemblyTitle("屏幕时间")]
[assembly: AssemblyProduct("ScreenTime-Windows")]
[assembly: AssemblyVersion("0.2.0.0")]
[assembly: AssemblyFileVersion("0.2.0.0")]

partial class ScreenApp {
    static void expect(bool condition,string label){if(!condition)throw new Exception("Check failed: "+label);}
    static List<Usage> scene(DateTime start,params object[] steps){
        var rows=new List<Usage>();DateTime at=start;
        for(int i=0;i<steps.Length;i+=2){
            int duration=(int)steps[i+1];
            while(duration>0){
                int sec=Math.Min(duration,60-at.Second);
                if(steps[i]!=null)rows.Add(new Usage(at.AddSeconds(-at.Second),(string)steps[i],sec));
                duration-=sec;at=at.AddSeconds(sec);
            }
        }
        return rows;
    }
    static void checkV2(string folder){
        const string study="星笺自习室",game="云鲸远征",fun="浮岛剧场",chat="橙子信箱",web="纸舟浏览器";
        DateTime startAt=date.AddHours(16);
        var p=new Preferences();p.planned.Clear();p.headsUp=true;p.warned=DateTime.MinValue;
        Func<List<Usage>,Daily> daily=items=>new Daily(items,tracker,p);
        var data=scene(startAt,study,1500,chat,120,fun,330,game,270,study,1200,web,60,fun,180,study,620,Tracker.Idle,240,study,300,game,60);
        var analysis=daily(data);
        expect(analysis.events[0].path.Contains(game) && analysis.events[0].left.Minute==25,"complete route timestamps");
        expect(analysis.count==3 && analysis.completed.Count==2 && analysis.meanReturn==480,"open episode excluded");
        expect(analysis.interrupted==840 && analysis.events[0].away==720 && analysis.events[0].via.Single()==chat,"bridge + multi-launch");
        p.planned.Add(analysis.events[0].play.key);
        expect(daily(data).meanReturn==240 && daily(data).interrupted==240 && daily(data).leisure==840,"planned break");
        p.planned.Clear();
        expect(daily(scene(startAt,study,119,fun,35)).count==0,"short study");
        expect(daily(scene(startAt,study,120,fun,29)).count==0,"short detour");
        expect(daily(scene(startAt,study,120,chat,301,fun,30)).count==0,"long bridge");
        expect(daily(scene(startAt,study,120,chat,300,fun,30,study,119)).completed.Count==0,"short return");
        expect(daily(scene(startAt,study,120,chat,300,fun,30,study,120)).meanReturn==330,"threshold");
        expect(daily(scene(startAt,study,120,fun,60,Tracker.Idle,1,study,500)).meanReturn==0,"idle");
        expect(daily(scene(startAt,study,120,fun,60,null,180,study,500)).completed.Count==0,"missing interval");
        var pause=scene(startAt,study,120,fun,60,study,500);pause[3].split=true;
        expect(daily(pause).completed.Count==0,"paused before return");
        expect(daily(scene(date.AddHours(23).AddMinutes(57),study,120,fun,60,study,500)).meanReturn==0,"midnight");
        expect(daily(scene(startAt,study,120,fun,31,study,70,game,33,study,120)).meanReturn==134,"failed return");
        var sameMinute=new Tape(scene(startAt,study,5,chat,10,game,5),tracker);
        expect(sameMinute.locate(sameMinute.first+5)==1 && sameMinute.locate(sameMinute.first+17)==2,"minute ordering");
        var past=new History(Enumerable.Range(1,4).Select(k=>daily(scene(startAt.AddDays(-k),study,120,fun,60,study,120,fun,60))));
        var learning=daily(scene(startAt.AddMinutes(-4),study,120));
        expect(past.warn(startAt.AddMinutes(-2),p,learning),"warning");
        p.warned=date;expect(!past.warn(startAt.AddMinutes(-2),p,learning),"deduplication");p.warned=DateTime.MinValue;
        p.headsUp=false;expect(!past.warn(startAt.AddMinutes(-2),p,learning),"opt out");p.headsUp=true;
        expect(!past.warn(startAt,p,daily(scene(startAt.AddMinutes(-3),fun,180))),"no warning outside study");
        Func<string,string> ask=q=>Questions.answer(q,date,data,tracker,p);
        expect(ask("哪个软件最常打断学习？").Contains(fun),"trigger");
        expect(ask("分心后多久回来？").Contains("8分"),"recovery");
        expect(ask("每天少玩一半游戏一个月能省多久").Contains("1小时22分"),"savings");
        expect(ask("我最适合几点学习数学").Contains("科目"),"avoid unsupported inference");
        expect(ask("我最近为什么学习效率下降了").Contains("还不能判断"),"sparse trend");
        expect(ask("橙子信箱用了多久").Contains("2分"),"app duration");
        expect(ask("几点最容易分心？").Contains("证据"),"sparse risk");
        expect(!LocalModel.eligible(new LocalModel.Model{name="foo:cloud"}) && !LocalModel.eligible(new LocalModel.Model{name="plain",remote_host="remote"}),"remote model filter");
        expect(LocalModel.eligible(new LocalModel.Model{name="tiny:latest"}),"local model");
        var history=new List<Usage>();
        for(int i=1;i<=14;i++)history.AddRange(scene(startAt.AddDays(-i),study,900,chat,90,fun,200,study,400));
        expect(Questions.answer("学习后打开橙子信箱去娱乐的概率",date,history,tracker,p).Contains("100%"),"historical bridge rate");
        expect(Questions.answer("最近学习趋势",date,history,tracker,p).Contains("日均"),"two weeks");
        win.Width=1040;win.Height=816;extra="trace";weekly=reviewing=false;prefs=p;
        render(data);jump(1);expect(selected==1 && get<TextBlock>("clipTitle").Text.Contains(chat),"jump");
        stepClip(1);expect(selected==2,"step");
        scrub.Value=tape.first+90;expect(selected==0,"scrub");
        jump(2);snapshot(Path.Combine(folder,"trace.png"));
        win.Width=830;snapshot(Path.Combine(folder,"narrow.png"));
        render(new List<Usage>());expect(!scrub.IsEnabled,"no data");
        win.Width=1040;extra="ask";render(data);
        get<TextBox>("query").Text="今天概况";submit();expect(get<StackPanel>("conversation").Children.Count==2,"submit");
        clearChat();get<StackPanel>("conversation").Children.Clear();
        foreach(string q in new[]{"分心后多久回来？","哪个软件最常打断学习？"}){
            bubble("你  ·  6月15日",q,true);bubble("离线分析",ask(q),false);
        }
        snapshot(Path.Combine(folder,"ask.png"));
        clearChat();extra="";reviewing=true;render(data);
        snapshot(Path.Combine(folder,"today.png"));
    }
}
