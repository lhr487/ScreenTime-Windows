using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using System.Text;
using System.Globalization;

class Preferences {
    public int limit=0, reminder=1410;
    public bool headsUp=true;
    public DateTime warned=DateTime.MinValue;
    public DateTime last=DateTime.MinValue;
    public HashSet<string> planned=new HashSet<string>();
    public string path {get{return Path.Combine(Tracker.folder,"review.ini");}}
    public Preferences(){
        if(!File.Exists(path))return;
        foreach(string line in File.ReadAllLines(path)){
            string[] a=line.Split('=');int n;
            if(a.Length!=2)continue;
            if(a[0]=="headsUp")headsUp=a[1]=="1";
            if(a[0]=="warned")DateTime.TryParseExact(a[1],"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out warned);
            if(a[0]=="rest")planned.Add(a[1]);
            if(a[0]=="last")DateTime.TryParseExact(a[1],"yyyyMMdd",CultureInfo.InvariantCulture,DateTimeStyles.None,out last);
            if(!int.TryParse(a[1],out n))continue;
            if(a[0]=="limit" && n>=0 && n<=1440)limit=n;
            if(a[0]=="reminder" && n>=-1 && n<1440)reminder=n;
        }
    }
    public void save(){
        var lines=new List<string>{"limit="+limit,"reminder="+reminder,"last="+last.ToString("yyyyMMdd")};
        lines.Add("headsUp="+(headsUp?"1":"0"));
        lines.Add("warned="+warned.ToString("yyyyMMdd"));
        lines.AddRange(planned.Select(x=>"rest="+x));
        write(path,string.Join(Environment.NewLine,lines));
    }
    public static void write(string path,string data){
        File.WriteAllText(path+".new",data,new UTF8Encoding(false));
        if(File.Exists(path))File.Replace(path+".new",path,null);else File.Move(path+".new",path);
    }
    public bool due(DateTime at){return reminder>=0 && at.TimeOfDay.TotalMinutes>=reminder && last.Date<at.Date;}
}
class Run {
    public int sec,kind,index;
    public DateTime first,end;
    public string name,lastName;
    public bool separate;
    public string key {get{return first.ToString("yyyyMMddHHmm")+"-"+index;}}
}
class Interruption {
    public Run study,play,returned;
    public int away,fun;
    public DateTime left;
    public List<string> after=new List<string>();
    public List<string> via=new List<string>();
    public string path {
        get {
            var names=new List<string>{study.lastName};
            names.AddRange(via);
            names.Add(play.name);names.AddRange(after);
            if(returned!=null)names.Add(returned.name);
            if(names.Count>8)names=names.Take(4).Concat(new[]{"…"}).Concat(names.Skip(names.Count-3)).ToList();
            return string.Join("  →  ",names.Select(Tracker.display));
        }
    }
    public bool rest;
}
class Daily {
    public int[] sum=new int[5],hourPlay=new int[24],samples=new int[24],hits=new int[24];
    public List<Interruption> events=new List<Interruption>();
    public int active {get{return sum[0]+sum[1]+sum[2]+sum[3];}}
    public int leisure {get{return sum[1]+sum[2];}}
    public int count {get{return events.Count(x=>!x.rest);}}
    public int interrupted {get{return events.Where(x=>!x.rest).Sum(x=>x.fun);}}
    public List<Interruption> completed {get{return events.Where(x=>!x.rest && x.returned!=null).ToList();}}
    public int meanReturn {get{var a=completed;return a.Count==0?0:(int)Math.Round(a.Average(x=>x.away));}}
    public Run current;
    public Run longest,top;
    public int peak {get{return leisure>0?Array.IndexOf(hourPlay,hourPlay.Max()):-1;}}
    public DateTime first,last;
    public Daily(List<Usage> rows,Tracker tracker,Preferences prefs){
        if(rows.Count==0)return;
        first=rows[0].when;last=rows.Last().when;
        var runs=new List<Run>();
        for(int i=0;i<rows.Count;i++){
            var a=rows[i];int c=tracker.cat(a.name);
            sum[c]+=a.sec;
            if(c==1||c==2)hourPlay[a.when.Hour]+=a.sec;
            int kind=c==2?1:c;
            Run r=runs.LastOrDefault();
            bool cut=r==null || a.split || a.when<r.end || a.when>r.end.AddMinutes(1) || a.when.Date!=r.end.Date;
            if(cut || r.kind!=kind){
                r=new Run{kind=kind,first=a.when,index=i,separate=cut,name=a.name};runs.Add(r);
            }
            r.sec+=a.sec;r.end=a.when;r.lastName=a.name;
        }
        longest=runs.Where(x=>x.kind==0).OrderByDescending(x=>x.sec).FirstOrDefault();
        top=runs.Where(x=>x.kind==1).OrderByDescending(x=>x.sec).FirstOrDefault();
        current=runs.Last();
        for(int i=0;i<runs.Count;i++){
            Run s=runs[i];if(s.kind!=0 || s.sec<120)continue;
            int j=i+1;
            if(j<runs.Count && !runs[j].separate && runs[j].kind==3 && runs[j].sec<=300)j++;
            if(j==runs.Count || runs[j].separate)continue;
            Run t=runs[j];
            bool hit=t.kind==1 && t.sec>=30;
            bool rest=hit && prefs.planned.Contains(t.key);
            if(!rest)samples[runs[i+1].first.Hour]++;
            if(!hit)continue;
            var item=new Interruption{study=s,play=t,rest=rest,left=runs[i+1].first};
            int stop=rows.Count;
            // Only one excursion per study block. Accumulate recorded seconds, never elapsed wall time.
            for(int k=i+1;k<runs.Count;k++){
                Run step=runs[k];
                if(step.separate || step.kind==4){stop=step.index;break;}
                if(step.kind==0 && step.sec>=120){item.returned=step;stop=step.index;break;}
                item.away+=step.sec;
                if(step.kind==1)item.fun+=step.sec;
            }
            for(int k=runs[i+1].index;k<t.index;k++){
                var name=rows[k].name;
                if(name!=Tracker.Desktop && name!=Tracker.Unknown && item.via.LastOrDefault()!=name)item.via.Add(name);
            }
            string previous=t.name;
            for(int k=t.index;k<stop;k++){
                string name=rows[k].name;
                if(name==previous || name==Tracker.Desktop || name==Tracker.Unknown)continue;
                item.after.Add(name);previous=name;
            }
            events.Add(item);
            if(!rest)hits[item.left.Hour]++;
        }
    }
}
class History {
    public int days,peak=-1,hit,total,study,leisure;
    // Smooth the hour's observed switch rate toward the overall personal rate.
    public bool warn(DateTime now,Preferences p,Daily d){
        if(!p.headsUp || p.warned.Date==now.Date || peak<0 || total<5 || hit*5<total*2)return false;
        if(d.current==null || d.current.kind!=0 || d.current.sec<120 || d.current.end.Date!=now.Date || (now-d.current.end).TotalMinutes>=2)return false;
        int delta=peak*60-now.Hour*60-now.Minute;
        return delta>=-15 && delta<=5;
    }
    public History(IEnumerable<Daily> data){
        int[] trials=new int[24],switches=new int[24],dates=new int[24];
        foreach(var d in data){
            if(d.active==0)continue;
            days++;study+=d.sum[0];leisure+=d.leisure;
            for(int i=0;i<24;i++){
                trials[i]+=d.samples[i];switches[i]+=d.hits[i];if(d.hits[i]>0)dates[i]++;
            }
        }
        if(days<3)return;
        double mean=(switches.Sum()+1.0)/(trials.Sum()+2.0),best=0;
        for(int h=0;h<24;h++){
            if(trials[h]<3 || dates[h]<2)continue;
            double score=(switches[h]+4*mean)/(trials[h]+4);
            if(score>best){peak=h;hit=switches[h];total=trials[h];best=score;}
        }
    }
}
class Report {
    public Daily day;
    public History history;
    public int limit;
    public static string hours(int h){return h.ToString("00")+":00–"+(h+1).ToString("00")+":00";}
    public static string fmt(int n){
        if(n>=3600)return n/3600+"小时"+(n%3600/60>0?n%3600/60+"分":"");
        if(n>=60)return n/60+"分"+(n%60>0?n%60+"秒":"");
        return n+"秒";
    }
    public Report(Daily today,History past,Preferences prefs){day=today;history=past;limit=prefs.limit*60;}
    public string title(){
        if(day.active==0)return "还没有前台使用记录";
        if(day.count>0)return "有 "+day.count+" 次从学习切到娱乐或游戏";
        if(day.longest!=null && day.longest.sec>=120)return "最长连续使用学习软件 "+fmt(day.longest.sec);
        if(day.leisure>=60)return "娱乐与游戏用时最多的时段为 "+hours(day.peak);
        return "已记录 "+fmt(day.active)+" 前台时间";
    }
    public string evidence(){
        if(day.active==0)return "有记录后会在这里显示学习片段和娱乐时段。";
        if(day.count>0){
            var biggest=day.events.Where(x=>!x.rest).OrderByDescending(x=>x.fun).First();
            return "切换后娱乐共 "+fmt(day.interrupted)+"。"+(day.completed.Count>0?
                day.completed.Count+" 次确认返回，平均离开 "+fmt(day.meanReturn)+"。":
                "暂未观察到连续 2 分钟的学习回归。")+"  最长一段从 "+biggest.play.first.ToString("HH:mm")+" 左右开始。";
        }
        if(day.sum[0]<120 || day.longest==null || day.longest.sec<120)return "暂时没有连续满 2 分钟的学习记录。浏览器里的学习可能被归入了「其他」。";
        return "从 "+day.longest.first.ToString("HH:mm")+" 左右开始，先使用了 "+Tracker.display(day.longest.name)+"。记录中没有待确认的娱乐切换。";
    }
    public string tip(){
        if(day.active==0)return "有数据后再给建议。";
        if(day.count>0){
            var e=day.events.Where(x=>!x.rest).OrderByDescending(x=>x.fun).First();
            return "下次在 "+e.play.first.ToString("HH")+" 点左右学习时，先把 "+Tracker.display(e.play.name)+" 关掉。完成一道题后，再决定是否休息。";
        }
        if(limit>0 && day.leisure>limit)return "娱乐和游戏比目标多了 "+fmt(day.leisure-limit)+"。下次打开前先设一个 "+Math.Min(15,limit/60)+" 分钟的计时器，到点再决定是否继续。";
        if(history.peak>=0)return "过去两周，"+hours(history.peak)+" 多次出现学习后切去娱乐的情况。明天可以提前把这个时段留给一项具体任务。";
        if(day.leisure>=300)return "在 "+hours(day.peak)+" 打开娱乐软件前，先定好结束时间。明天对比这个时段用了多久。";
        if(day.longest!=null && day.longest.sec>=120)return "明天从 "+Math.Min(25,Math.Max(5,day.longest.sec/60))+" 分钟开始，先完成一个小任务。看网课时长时间没动键鼠，也可能被记为空闲。";
        return "如果用浏览器或聊天软件学习，可以先检查「按天」里的分类是否符合实际用途。";
    }
    public string habit(){
        if(history.peak<0)return "此前 14 天中有 "+history.days+" 天有前台记录。还没有足够证据判断哪个时段更常发生切换。";
        return "此前 14 天，"+hours(history.peak)+" 结束的 "+history.total+" 段学习里，"+history.hit+" 次接着使用了娱乐或游戏软件。";
    }
    public string goal(){
        if(limit==0)return "未设每日上限";
        return day.leisure>limit?"超出 "+fmt(day.leisure-limit):"还剩 "+fmt(limit-day.leisure);
    }
    public string numbers(DateTime now){
        int[] values={int.Parse(now.ToString("yyyyMMdd")),now.Hour*100+now.Minute,
            day.first.Hour*100+day.first.Minute,day.last.Hour*100+day.last.Minute,
            day.active,day.sum[0],day.sum[1],day.sum[2],day.sum[3],day.sum[4],day.longest==null?0:day.longest.sec,day.count,day.interrupted,day.events.Count-day.count,
            day.peak,day.hourPlay.Max(),limit,history.days,history.peak,history.hit,history.total,history.study,history.leisure,day.completed.Count,day.meanReturn};
        string[] keys="date generated first last active study entertainment game other idle longestStudy switches afterSwitch planned peakHour peakLeisure limit priorDays priorHour priorHits priorTrials priorStudy priorLeisure returns meanReturn".Split(' ');
        return "{"+string.Join(",",keys.Select((k,i)=>"\""+k+"\":"+values[i].ToString(CultureInfo.InvariantCulture)))+"}";
    }
    public static string summaryPath(DateTime date){return Path.Combine(Tracker.folder,"summary-"+date.ToString("yyyy-MM-dd")+".json");}
}
