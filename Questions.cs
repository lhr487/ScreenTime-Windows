using System;
using System.Linq;
using System.Collections.Generic;
using System.Text.RegularExpressions;

// Compact character n-gram retrieval. Only the matched intent is used. Numbers always come from local rows.
static class Questions {
    static readonly string[][] examples={
        new[]{"return","我多久才回到学习","平均多久回来","恢复注意力需要多久","分心后多久能重新学习","每次中断要花多长时间恢复"},
        new[]{"trigger","哪个软件最容易打断我的学习","我是怎么分心的","从哪个软件转去娱乐","常见分心路径","学习中断的原因","学习后我会去干什么"},
        new[]{"save","每天少刷一半一个月能省多少时间","如果少玩一半能节省多久","减少一半游戏时间","少看一半视频","少玩一半能省多少"},
        new[]{"trend","我最近为什么学习效率下降了","学习趋势怎么样","最近有什么变化","比较前后两周的学习情况","相比上周学习时间变多了吗"},
        new[]{"hour","什么时候最适合学习数学","几点学习时间最多","哪个时段最专注","我几点学得最多","什么时间最适合学习"},
        new[]{"risk","几点容易分心","什么时候最容易切换到娱乐","分心概率","哪个时段容易被打断"},
        new[]{"fun","娱乐多久","游戏用了多久","娱乐超时了吗","娱乐和游戏时间","今天玩了多长时间"},
        new[]{"top","哪个软件使用时间最长","我最常用的应用有哪些","软件排行","哪个软件用得最多","时间都花在哪里"},
        new[]{"advice","明天有什么建议","我应该怎么改善","怎么安排明天","怎么减少分心"},
        new[]{"summary","今天学了多久","今日概况","我学习了多长时间","用电脑多久","屏幕时间","空闲多久","我的学习情况如何","最长连续学习多久"}
    };
    static HashSet<string> grams(string s){
        var set=new HashSet<string>();
        string t=Regex.Replace(s,@"[\s，。？?!！,]|今天|这一天|最近|我的","");
        for(int i=0;i<t.Length;i++){
            set.Add(t.Substring(i,1));
            if(i+1<t.Length)set.Add(t.Substring(i,2));
        }
        return set;
    }
    static string intent(string q){
        if(Regex.IsMatch(q,"省|一半|减半|少刷|少玩"))return "save";
        if(Regex.IsMatch(q,"回到|回来|返回|恢复|重新学"))return "return";
        if(Regex.IsMatch(q,"效率|下降|比较|趋势|上周|变化"))return "trend";
        if(Regex.IsMatch(q,"建议|改善|明天|减少"))return "advice";
        if(Regex.IsMatch(q,"几点|何时|什么时候|时段|时间段|哪个小时|概率"))return Regex.IsMatch(q,"分心|打断|中断|概率|切换")?"risk":"hour";
        if(Regex.IsMatch(q,"打断|分心|中断|路径|切换"))return "trigger";
        var words=grams(q);
        string best="";double score=.32;
        foreach(var group in examples)foreach(string prompt in group.Skip(1)){
            var refSet=grams(prompt);
            double v=words.Count==0?0:words.Count(refSet.Contains)/Math.Sqrt(words.Count*refSet.Count);
            if(v>score){score=v;best=group[0];}
        }
        return best;
    }
    static string fmt(int seconds){return Report.fmt(seconds);}
    static int requestedDays(string q,DateTime at){
        string s=Regex.Replace(q,@"\s+","");
        int days=0;
        foreach(Match m in Regex.Matches(s,@"本周|这周|今天|今日|当天|(?:最近|近|过去|前|这)?[\d零一二两三四五六七八九十百]+(?:个星期|星期|周|天|日|个月|月|年)")){
            string period=Regex.Replace(m.Value,@"^(最近|近|过去|前|这)(?=.)","");
            int n;
            if(m.Value=="本周" || m.Value=="这周")n=((int)at.DayOfWeek+6)%7+1;
            else if(Regex.IsMatch(period,"^(今天|今日|当天)$"))n=1;
            else if(Regex.IsMatch(period,"^([7七]天|[1一]周)$"))n=7;
            else if(Regex.IsMatch(period,"^((14|十四)天|[二两2]周)$"))n=14;
            else if(m.Value=="一个月" && intent(q)=="save")continue;
            else return -1;
            if(days!=0 && days!=n)return -1;
            days=n;
        }
        return days;
    }
    static string coverage(DateTime from,DateTime to,int count){
        string format=from.Year==to.Year?"M月d日":"yyyy年M月d日";
        return from.ToString(format)+(from==to?"":"–"+to.ToString(format))+"，"+count+" 天有记录。";
    }
    public static string answer(string question,DateTime at,List<Usage> rows,Tracker tracker,Preferences prefs){
        string q=question.ToLowerInvariant().Trim();
        at=at.Date;
        string type=intent(q);
        int requested=requestedDays(q,at);
        if(requested<0 || Regex.IsMatch(q,"上个月|上星期|本月|这个月|今年|去年|前天|近半个月|过去一个季度") ||
           (q.Contains("上周") && !Regex.IsMatch(q,"相比|比较|变化|趋势")))
            return "暂不支持这个日期范围。请选定日期后，只问当天、本周、近 7 天或近 14 天。";
        if(q.Contains("昨天"))return "请先用上方箭头选到要查看的日期，再问这一天的使用情况。";
        if(requested>0){
            if(type=="trend" && requested!=14)return "趋势只支持近 14 天，比较前后两个 7 天。";
            if(type=="save" && requested!=14)return "减半估算只支持用近 14 天的日均值推算 30 天。";
            if(type=="advice" && requested!=1)return "建议只支持所选当天和此前 14 天的历史对照。";
            if(type=="risk" && requested!=14)return "应用概率只支持含所选日的近 14 天，时段风险只统计所选日之前的 14 天。";
        }
        var past=rows.Where(x=>x.when.Date<=at && x.when.Date>=at.AddDays(-13)).ToList();
        var selected=past.Where(x=>x.when.Date==at).ToList();
        var d=new Daily(selected,tracker,prefs);
        var history=rows.Where(x=>x.when.Date<at && x.when.Date>=at.AddDays(-14)).GroupBy(x=>x.when.Date).Select(g=>new Daily(g.ToList(),tracker,prefs)).ToList();
        var report=new Report(d,new History(history),prefs);
        if(type=="risk" && Regex.IsMatch(q,"打开|之后|以后|概率")){
            // Count study exits via this app, not all use of the application.
            var counts=new List<bool>();
            string app="";
            foreach(var g in past.GroupBy(x=>x.when.Date)){
                var list=g.ToList();
                var day=new Daily(list,tracker,prefs);
                int streak=0;
                for(int i=0;i<list.Count;i++){
                    var u=list[i];
                    if(i==0 || u.split || u.when<list[i-1].when || u.when>list[i-1].when.AddMinutes(1))streak=0;
                    int kind=tracker.cat(u.name);
                    if(kind==0){streak+=u.sec;continue;}
                    if(streak>=120 && kind==3 && (q.Contains(Tracker.display(u.name).ToLowerInvariant()) || q.Contains(u.name.ToLowerInvariant()))){
                        app=Tracker.display(u.name);
                        var hit=day.events.FirstOrDefault(x=>x.left==u.when && x.study.index<i && x.play.index>i);
                        if(hit!=null){if(!hit.rest)counts.Add(true);}
                        else{
                            int covered=0;
                            for(int k=i;k<list.Count;k++){
                                if(k>i && (list[k].split || list[k].when>list[k-1].when.AddMinutes(1)))break;
                                if(tracker.cat(list[k].name)!=3 || covered+list[k].sec>300){counts.Add(false);break;}
                                covered+=list[k].sec;
                            }
                        }
                    }
                    streak=0;
                }
            }
            if(app!="" || q.Contains("打开")){
                string range=coverage(at.AddDays(-13),at,past.Where(x=>x.name!=Tracker.Idle).Select(x=>x.when.Date).Distinct().Count());
                if(counts.Count<5)return range+"符合条件的学习后切换样本只有 "+counts.Count+" 次。至少 5 次才显示该应用的历史频率。";
                int hits=counts.Count(x=>x);
                return range+"从学习转到 "+app+" 的 "+counts.Count+" 次可判断记录中，"+hits+" 次在 5 分钟内转去娱乐并持续至少 30 秒，约占 "+Math.Round(100.0*hits/counts.Count)+"%。这只描述已记录的切换。";
            }
        }
        if(type=="risk"){
            if(requested>0)return "时段风险只统计所选日之前的 14 天，不含所选日。请直接问「几点容易分心」。";
            return coverage(at.AddDays(-14),at.AddDays(-1),report.history.days)+report.habit()+" 这是历史频率，不能预测某一次切换。";
        }
        if(type=="trend"){
            string range=coverage(at.AddDays(-13),at,past.Where(x=>x.name!=Tracker.Idle).Select(x=>x.when.Date).Distinct().Count());
            var a=past.Where(x=>x.when.Date>=at.AddDays(-6) && x.name!=Tracker.Idle).GroupBy(x=>x.when.Date).ToList();
            var b=past.Where(x=>x.when.Date<at.AddDays(-6) && x.name!=Tracker.Idle).GroupBy(x=>x.when.Date).ToList();
            if(a.Count<3 || b.Count<3)return range+"还不能判断趋势。最近 7 天有 "+a.Count+" 天记录，此前 7 天有 "+b.Count+" 天。两段各至少需要 3 天前台记录。";
            int recent=(int)a.Average(g=>g.Where(x=>tracker.cat(x.name)==0).Sum(x=>x.sec));
            int before=(int)b.Average(g=>g.Where(x=>tracker.cat(x.name)==0).Sum(x=>x.sec));
            return range+"最近 7 天有记录的 "+a.Count+" 天，日均使用学习软件 "+fmt(recent)+"。此前 7 天有 "+b.Count+" 天记录，日均 "+fmt(before)+"。记录可能只覆盖部分时段，不能据此判断效率或原因。";
        }
        if(type=="advice")return report.tip();
        bool span=Regex.IsMatch(q,"最近|近两周|14天|两周|过去|平时|通常|一般|每次") || type=="save" || (type=="hour" && !q.Contains("今天"));
        int length=requested>0?requested:(span?14:1);
        span=length>1;
        DateTime from=at.AddDays(1-length);
        var window=span?past.Where(x=>x.when.Date>=from).ToList():selected;
        var days=window.Where(x=>x.name!=Tracker.Idle).Select(x=>x.when.Date).Distinct().Count();
        string scope=coverage(from,at,days);
        if(days==0)return scope+"所选时段没有前台记录。可以先换一天查看。";
        var daily=span?window.GroupBy(x=>x.when.Date).Select(g=>new Daily(g.ToList(),tracker,prefs)).ToList():new List<Daily>{d};
        var events=daily.SelectMany(x=>x.events).Where(x=>!x.rest).ToList();
        if(type=="return"){
            var done=events.Where(x=>x.returned!=null).ToList();
            if(done.Count==0)return scope+"有 "+events.Count+" 次切换，没有确认返回的完整片段。重新连续使用学习软件 2 分钟才计为返回。";
            return scope+events.Count+" 次切换中有 "+done.Count+" 次确认返回，平均离开 "+fmt((int)Math.Round(done.Average(x=>x.away)))+"，最长 "+fmt(done.Max(x=>x.away))+"。从离开算到下一段持续学习开始，未返回的片段不参与平均。";
        }
        if(type=="trigger"){
            if(events.Count==0)return scope+"没有符合条件的学习转娱乐记录。计划休息、短暂停留已排除。";
            var top=events.GroupBy(x=>x.play.name).OrderByDescending(g=>g.Count()).ThenByDescending(g=>g.Sum(x=>x.fun)).First();
            var route=top.OrderByDescending(x=>x.fun).First();
            return scope+events.Count+" 次切换中，"+top.Count()+" 次首先进入了 "+Tracker.display(top.Key)+"。其中娱乐最长的一次是 "+route.study.first.ToString("M月d日")+" 的 "+route.path+"，娱乐共 "+fmt(route.fun)+"。这代表先后顺序，无法确定原因。";
        }
        if(type=="hour"){
            var block=window.Where(x=>tracker.cat(x.name)==0).GroupBy(x=>x.when.Hour).OrderByDescending(g=>g.Sum(x=>x.sec)).FirstOrDefault();
            if(block==null)return scope+"没有学习软件记录，暂时无法比较时段。";
            return scope+"使用学习软件最多的时段为 "+Report.hours(block.Key)+"，合计 "+fmt(block.Sum(x=>x.sec))+"。仅凭前台记录无法区分科目或判断哪个时段学习效果最好。";
        }
        var apps=window.Where(x=>x.name!=Tracker.Idle).GroupBy(x=>x.name).OrderByDescending(g=>g.Sum(x=>x.sec)).ToList();
        var named=apps.Where(g=>q.Contains(Tracker.display(g.Key).ToLowerInvariant())||q.Contains(g.Key.ToLowerInvariant()))
            .OrderByDescending(g=>g.Key.Length).FirstOrDefault();
        if(named==null && Regex.IsMatch(q,"抖音|微信|浏览器|哔哩|b站|cs2|steam|qq|快手|短视频"))return "这段记录里没有匹配到该应用。请用「按天」排行中的完整应用名再问一次。";
        if(type=="save"){
            if(Regex.IsMatch(q,@"\d+\s*(分钟|小时|%|分)|[一二三四五六七八九]成"))return "目前支持按减半估算。可以问“每天少玩一半游戏，一个月能省多久？”";
            if(named==null && !Regex.IsMatch(q,"娱乐|游戏|少玩一半|少刷一半"))return "请使用应用排行中的名称，或指定娱乐、游戏。";
            int sum=named!=null?named.Sum(x=>x.sec):daily.Sum(x=>q.Contains("游戏")&&!q.Contains("娱乐")?x.sum[2]:x.leisure);
            string what=named!=null?Tracker.display(named.Key):q.Contains("游戏")&&!q.Contains("娱乐")?"游戏":"娱乐和游戏";
            return scope+what+" 日均 "+fmt(sum/days)+"。假设今后使用情况相同，每天减半，30 天约能腾出 "+fmt((int)Math.Round(15.0*sum/days))+"。只按有记录的天数估算。";
        }
        if(named!=null)return scope+Tracker.display(named.Key)+" 前台合计 "+fmt(named.Sum(x=>x.sec))+"。";
        if(type=="top")return scope+"最常用的应用为 "+string.Join("、",apps.Take(3).Select(g=>Tracker.display(g.Key)+" "+fmt(g.Sum(x=>x.sec))))+"。";
        if(type=="fun")return scope+"娱乐 "+fmt(daily.Sum(x=>x.sum[1]))+"，游戏 "+fmt(daily.Sum(x=>x.sum[2]))+"。"+(span?"":report.goal()+"。");
        if(type=="summary" || Regex.IsMatch(q,"学了|电脑|空闲|学习时长|用了多久|概况"))return scope+"前台共 "+fmt(daily.Sum(x=>x.active))+"，学习软件 "+fmt(daily.Sum(x=>x.sum[0]))+"，最长连续 "+fmt(daily.Max(x=>x.longest==null?0:x.longest.sec))+"，娱乐和游戏 "+fmt(daily.Sum(x=>x.leisure))+"，空闲 "+fmt(daily.Sum(x=>x.sum[4]))+"。";
        return "离线问答能查询应用时长、分心路径、返回用时、学习趋势和减半估算。试试上面的例子，或使用排行中的应用名。";
    }
}
