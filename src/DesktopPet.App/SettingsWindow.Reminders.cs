using System.Globalization;
using Avalonia.Controls;
using Avalonia.Platform.Storage;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    string[] Types=>[L("一次","Once"),L("每天","Daily"),L("每周","Weekly"),L("每月","Monthly"),L("间隔","Interval"),L("限定时段","Time window")];
    string When(Reminder r)
    {
        var text=Types[(int)r.Type]+"  ·  "+r.Time.ToString("HH:mm");
        if(r.Type==Schedule.Window)text+=" – "+r.Until.ToString("HH:mm");
        if(r.Type==Schedule.Monthly)text+=$"  ·  {r.Day}";
        if(r.Type is Schedule.Window or Schedule.Weekly)text+="  ·  "+string.Join(" ",r.Days.Select(d=>d.ToString()[..3]));
        if(r.Type is Schedule.Interval or Schedule.Window)text+=$"  ·  {r.Minutes} min";
        return text;
    }

    Control Reminders()
    {
        var p=Column(2);
        var overview=Section(L("提醒管理","Reminders"),L("本机调度 · 下次时间按本机时区显示","Local schedules · Next occurrence in device time"));
        overview.Children.Add(Row(StyledButton("＋ "+L("新提醒","New reminder"),()=>EditReminder(new(){Start=DateOnly.FromDateTime(DateTime.Now.AddMinutes(5))}),"primary",false),
            AsyncButton(L("导出","Export"),async ()=>{
                var file=await StorageProvider.SaveFilePickerAsync(new(){SuggestedFileName="reminders.json",DefaultExtension="json"});
                if(file==null)return;
                await using var stream=await file.OpenWriteAsync();
                if(stream.CanSeek)stream.SetLength(0);
                await Assistant.Export(stream);
                SetMessage(L("已导出提醒","Reminders exported"),MessageTone.Success);
            },stretch:false),
            AsyncButton(L("恢复","Restore"),async ()=>{
                var files=await StorageProvider.OpenFilePickerAsync(new(){AllowMultiple=false,FileTypeFilter=[new("JSON"){Patterns=["*.json"]}]});
                if(files.Count==0)return;
                await using var stream=await files[0].OpenReadAsync();
                await Assistant.Restore(stream);
                SetMessage(L("已合并缺失的提醒","Missing reminders restored"),MessageTone.Success);
            },stretch:false)));
        p.Children.Add(Card(overview));
        var list=Column(0);
        p.Children.Add(list);
        Watch(()=>{
            var data=Assistant.Data;
            list.Children.Clear();
            if(data.Reminders.Length==0)list.Children.Add(Card(Text(L("还没有提醒。新建一次、周期或工作时段提醒。","Create a one-time, recurring or work-hours reminder."))));
            foreach(var r in data.Reminders.OrderBy(r=>r.Next??DateTimeOffset.MaxValue))
            {
                var c=Column(7);
                c.Children.Add(Heading(r.Title));
                if(r.Message.Length>0)c.Children.Add(Text(r.Message));
                var next=data.Snoozes.Where(s=>s.ReminderId==r.Id).Select(s=>(DateTimeOffset?)s.Due).Append(r.Next).Min();
                var state=r.Completed?L("已完成","Completed"):!r.Enabled?L("已暂停","Paused"):
                    next!=null?$"{L("下次","Next")}  {next.Value.LocalDateTime:g}":
                    data.History.Any(n=>n.SourceId==r.Id && n.Result==Resolution.Pending)?L("待处理","Pending"):L("已结束","Ended");
                var meta=Caption(state+"    ·    "+When(r));
                meta.Foreground=r.Enabled && !r.Completed?Palette.AccentBright:Muted;
                c.Children.Add(meta);
                var pause=AsyncButton(r.Enabled?L("暂停","Pause"):L("恢复","Resume"),()=>Assistant.Enable(r),stretch:false);
                pause.IsVisible=!r.Completed && (!r.Enabled || next!=null);
                c.Children.Add(Row(StyledButton(L("编辑","Edit"),()=>EditReminder(r),stretch:false),pause,
                    StyledButton(L("复制","Duplicate"),()=>EditReminder(r with {Id=Guid.NewGuid().ToString("N"),Title=r.Title+" (2)",Last=null,Next=null,Completed=false}),stretch:false),
                    Confirm(L("删除","Delete"),()=>Assistant.Delete(r))));
                list.Children.Add(Card(c));
            }
        });
        return p;
    }

    internal void EditReminder(Reminder initial)
    {
        var r=initial;
        var main=Section(L("提醒内容","Details"));
        var title=Input(main,L("标题","Title"),r.Title,_=>{});
        var note=Input(main,L("内容","Message"),r.Message,_=>{});
        note.AcceptsReturn=true;
        note.TextWrapping=Avalonia.Media.TextWrapping.Wrap;
        note.MaxHeight=112;
        var schedule=Section(L("时间设置","Schedule"));

        var fields=Column();
        var start=Input(fields,L("开始日期","Start · yyyy-MM-dd"),r.Start.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture),_=>{});
        var time=Input(fields,L("时间","Time · HH:mm"),r.Time.ToString("HH:mm"),_=>{});
        var end=Input(fields,L("结束日期（可选）","End · yyyy-MM-dd (optional)"),r.End?.ToString("yyyy-MM-dd",CultureInfo.InvariantCulture)??"",_=>{});
        var until=Input(fields,L("每日结束","Until · HH:mm"),r.Until.ToString("HH:mm"),_=>{});
        var weekly=Column();
        weekly.Children.Add(Caption(L("星期","Days")));
        var checks=Enumerable.Range(1,7).Select(i=>{
            var day=(DayOfWeek)(i%7);
            var box=new CheckBox{Content=vm.Settings.Language=="en"?day.ToString()[..3]:"日一二三四五六"[i%7].ToString(),IsChecked=r.Days.Contains(day)};
            return (day,box);
        }).ToArray();
        weekly.Children.Add(Row(checks.Select(x=>x.box).ToArray()));
        var monthly=Column();
        Number(monthly,L("日期","Day of month"),r.Day,1,31,n=>r=r with {Day=(int)n});
        Pick(monthly,L("日期不存在时","Short months"),[L("跳过","Skip"),L("月末","Last day")],(int)r.MonthEnd,i=>r=r with{MonthEnd=(MonthEnd)i});
        var interval=Column();
        bool hours=r.Minutes%60==0;
        int amount=hours?r.Minutes/60:r.Minutes;
        Number(interval,L("提醒间隔","Every"),amount,1,525600,n=>amount=(int)n);
        Pick(interval,L("单位","Unit"),[L("分钟","Minutes"),L("小时","Hours")],hours?1:0,i=>hours=i==1);
        fields.Children.Add(weekly);
        fields.Children.Add(monthly);
        fields.Children.Add(interval);
        Pick(schedule,L("类型","Type"),Types,(int)r.Type,i=>{r=r with {Type=(Schedule)i};UpdateFields();});
        schedule.Children.Add(fields);
        void UpdateFields()
        {
            ((Control)end.Parent!).IsVisible=r.Type!=Schedule.Once;
            ((Control)until.Parent!).IsVisible=r.Type==Schedule.Window;
            weekly.IsVisible=r.Type is Schedule.Weekly or Schedule.Window;
            monthly.IsVisible=r.Type==Schedule.Monthly;
            interval.IsVisible=r.Type is Schedule.Window or Schedule.Interval;
        }
        UpdateFields();
        var zones=TimeZoneInfo.GetSystemTimeZones().Select(z=>z.Id).Append(r.Zone).Distinct().ToArray();
        Pick(schedule,L("时区","Time zone"),zones,Array.IndexOf(zones,r.Zone),i=>r=r with {Zone=zones[i]});
        Pick(schedule,L("错过提醒时","When missed"),[L("跳过","Skip"),L("恢复后提醒一次","Notify once on resume")],
            (int)r.Missed,i=>r=r with {Missed=(Missed)i});
        Toggle(main,L("启用","Enabled"),r.Enabled,x=>r=r with {Enabled=x});
        Toggle(main,L("提示音","Sound"),r.Sound,x=>r=r with {Sound=x});
        Toggle(main,L("显示桌宠气泡与动作","Pet bubble & animation"),r.ShowPet,x=>r=r with {ShowPet=x});
        var action=Input(main,L("桌宠动作","Action"),r.Action,_=>{},"Reminder / Warning");
        Number(main,L("优先级","Priority"),r.Priority,1,100,n=>r=r with {Priority=(int)n});
        main.Children.Add(Caption(L("邮件优先级为 50。稍后提醒可选 5、10、15 或 30 分钟。","Mail priority is 50. Snooze for 5, 10, 15 or 30 minutes.")));
        async Task Submit()
        {
            if(!DateOnly.TryParseExact(start.Text,"yyyy-MM-dd",CultureInfo.InvariantCulture,DateTimeStyles.None,out var date) ||
               !TimeOnly.TryParse(time.Text,out var at))throw new ArgumentException("yyyy-MM-dd · HH:mm");
            var finish=r.Type==Schedule.Once || string.IsNullOrWhiteSpace(end.Text)?(DateOnly?)null:
                DateOnly.ParseExact(end.Text,"yyyy-MM-dd",CultureInfo.InvariantCulture);
            await Assistant.Save(r with {Title=title.Text?.Trim()??"",Message=note.Text??"",Action=action.Text?.Trim()??"",
                Start=date,End=finish,Time=at,Until=r.Type==Schedule.Window?TimeOnly.Parse(until.Text??""):r.Until,
                Minutes=interval.IsVisible?amount*(hours?60:1):r.Minutes,Days=checks.Where(c=>c.box.IsChecked==true).Select(c=>c.day).ToArray()});
            ShowPage("Reminders");
            SetMessage(L("提醒已保存","Reminder saved"),MessageTone.Success);
        }
        var p=Column();
        p.Children.Add(Row(AsyncButton(L("保存提醒","Save reminder"),Submit,"primary",false),
            StyledButton(L("取消","Cancel"),()=>ShowPage("Reminders"),stretch:false)));
        p.Children.Add(ColumnsWithLimit(2,Card(main),Card(schedule)));
        Edit(p,Submit);
    }
}
