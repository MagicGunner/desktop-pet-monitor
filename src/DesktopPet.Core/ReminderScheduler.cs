namespace DesktopPet.Core;

public static class ReminderScheduler
{
    public static TimeZoneInfo Validate(Reminder r)
    {
        if (string.IsNullOrWhiteSpace(r.Title) || r.Title.Length>256 || r.Message is null or {Length:>8192}
            || string.IsNullOrWhiteSpace(r.Action) || !Enum.IsDefined(r.Type) || r.End<r.Start
            || r.Start.Year is < 2 or > 9997 || r.End?.Year>9997 || r.Day is <1 or >31
            || r.Minutes is <1 or >525600 || r.Priority is <1 or >100 || r.Days is null
            || (r.Type is Schedule.Window or Schedule.Weekly && !r.Days.Any(Enum.IsDefined))
            || (r.Type==Schedule.Window && r.Until<r.Time))
            throw new ArgumentException("检查标题、日期、星期和时间范围 / Check title, dates, days and times");
        return TimeZoneInfo.FindSystemTimeZoneById(r.Zone);
    }

    // Missing wall times move forward to the first valid minute. Repeated wall times fire once.
    static DateTimeOffset Instant(DateTime local,TimeZoneInfo zone)
    {
        while(zone.IsInvalidTime(local)) local=local.AddMinutes(1);
        var offset=zone.IsAmbiguousTime(local)?zone.GetAmbiguousTimeOffsets(local).Max():zone.GetUtcOffset(local);
        return new DateTimeOffset(local,offset).ToUniversalTime();
    }

    public static DateTimeOffset? Next(Reminder r, DateTimeOffset after)
    {
        var zone=Validate(r);
        if(!r.Enabled || r.Completed)return null;
        var anchor=Instant(r.Start.ToDateTime(r.Time),zone);
        if(r.Type==Schedule.Once)return anchor>after?anchor:null;
        if(r.Type==Schedule.Interval)
        {
            var step=TimeSpan.FromMinutes(r.Minutes).Ticks;
            long ticks=anchor.UtcTicks+(after<anchor?0:((after-anchor).Ticks/step+1)*step);
            if(ticks>DateTime.MaxValue.Ticks)return null;
            var next=new DateTimeOffset(ticks,TimeSpan.Zero);
            return DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(next,zone).DateTime)>r.End ? null:next;
        }
        var day=DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(after,zone).DateTime);
        if(day<r.Start)day=r.Start;
        for(int i=0;i<100 && day.Year<9999 && !(day>r.End);i++,day=day.AddDays(1))
        {
            if(r.Type is Schedule.Weekly or Schedule.Window && !r.Days.Contains(day.DayOfWeek))continue;
            if(r.Type==Schedule.Monthly && day.Day!=(r.MonthEnd==MonthEnd.Skip?r.Day:Math.Min(r.Day,DateTime.DaysInMonth(day.Year,day.Month))))continue;
            var start=day.ToDateTime(r.Time);
            if(r.Type!=Schedule.Window)
            {
                var due=Instant(start,zone);
                if(due>after)return due;
                continue;
            }
            // Binary search the day's wall-clock slots, including the end point.
            int lo=0,hi=(int)(r.Until-r.Time).TotalMinutes/r.Minutes;
            while(lo<=hi)
            {
                int mid=(lo+hi)/2;
                if(Instant(start.AddMinutes(mid*r.Minutes),zone)>after)hi=mid-1;
                else lo=mid+1;
            }
            if(lo*r.Minutes>(r.Until-r.Time).TotalMinutes)continue;
            var slot=start.AddMinutes(lo*r.Minutes);
            var instant=Instant(slot,zone);
            if(TimeZoneInfo.ConvertTime(instant,zone).DateTime<=day.ToDateTime(r.Until))return instant;
        }
        return null;
    }

    public static Reminder Plan(Reminder r,DateTimeOffset now)
    {
        var next=Next(r,now);
        if(r.Enabled && !r.Completed && next is null)
            throw new ArgumentException("没有未来的提醒时间 / No future occurrence");
        return r with { Next=next };
    }

    public static DateTimeOffset? Earliest(AssistantData data) =>
        data.Reminders.Where(x=>x.Enabled).Select(x=>x.Next)
            .Concat(data.Snoozes.Where(s=>data.Reminders.Any(r=>r.Id==s.ReminderId && r.Enabled)).Select(s=>(DateTimeOffset?)s.Due)).Min();

    public static AssistantData Tick(AssistantData data,DateTimeOffset now,bool startup=false)
    {
        if(Earliest(data) is not {} first || first>now)return data;
        List<Notice> events=[];
        List<Snooze> later=[];
        var records=data.Reminders.Select(r=>{
            var snoozes=data.Snoozes.Where(s=>s.ReminderId==r.Id).ToArray();
            later.AddRange(snoozes.Where(s=>s.Due>now || !r.Enabled));
            if(!r.Enabled)return r;
            var regular=r.Next<=now;
            var due=snoozes.Where(s=>s.Due<=now).Select(s=>(DateTimeOffset?)s.Due)
                .Append(regular?r.Next:null).Max();
            if(due is null)return r;
            // Skip backlogs. Coalesce multiple elapsed slots of the same reminder.
            var notify=r.Missed==Missed.NotifyOnce || (!startup && now-due.Value<TimeSpan.FromSeconds(30));
            if(notify)events.Add(new(r.Id,r.Title,r.Message,now,r.Action,r.Priority,r.Sound,r.ShowPet){Due=due});
            else events.Add(new(r.Id,r.Title,r.Message,now,r.Action,r.Priority,false,false){Due=due,Result=Resolution.Skipped});
            return r with { Last=notify?now:r.Last, Next=regular?Next(r,now):r.Next,
                Completed=r.Type==Schedule.Once && !notify && !later.Any(s=>s.ReminderId==r.Id) };
        }).ToArray();
        return (data with { Reminders=records,Snoozes=later.ToArray() }).Append(events);
    }

    public static AssistantData Resolve(AssistantData data,string id,Resolution result,DateTimeOffset now,int minutes=0)
    {
        var n=data.History.FirstOrDefault(n=>n.Id==id);
        if(n is null || n.Result!=Resolution.Pending || result==Resolution.Pending)return data;
        if(result==Resolution.Snoozed)
        {
            if(n.Mail!=null || minutes is not (5 or 10 or 15 or 30) || !data.Reminders.Any(r=>r.Id==n.SourceId && r.Enabled))
                throw new InvalidOperationException("请先启用提醒 / Enable this reminder first");
            data=data with { Snoozes=[..data.Snoozes,new(n.SourceId,now.AddMinutes(minutes))] };
        }
        return data with {
            Reminders=data.Reminders.Select(r=>n.Mail==null && r.Id==n.SourceId && r.Type==Schedule.Once && r.Next==null
                ?r with {Completed=result!=Resolution.Snoozed}:r).ToArray(),
            History=data.History.Select(x=>x.Id==id?x with {Result=result}:x).ToArray()
        };
    }
}
