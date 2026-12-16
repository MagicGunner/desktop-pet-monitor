using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    Control Notifications()
    {
        var p=Column(0);
        var header=Section(L("通知中心","Notifications"));
        var total=Heading("");
        header.Children.Add(total);
        var list=Column(0);
        int limit=20;
        bool onlyPending=false;
        Toggle(header,L("仅看未处理","Pending only"),false,x=>{onlyPending=x;Render();});
        header.Children.Add(Row(Confirm(L("清空历史","Clear history"),()=>Assistant.Remove(null))));
        p.Children.Add(Card(header));
        p.Children.Add(list);

        void Render()
        {
            var history=Assistant.Data.History;
            var entries=history.Where(n=>!onlyPending || n.Result==Resolution.Pending).ToArray();
            total.Text=$"{history.Count(n=>n.Result==Resolution.Pending)}  {L("待处理","pending")}     ·     {history.Length}  {L("条记录","recent")}";
            list.Children.Clear();
            if(entries.Length==0)list.Children.Add(Card(Caption(L("暂无通知","No notifications yet"))));
            foreach(var n in entries.Take(limit))
            {
                var c=Column(7);
                var when=n.Mail?.ReceivedAt??n.At;
                var state=n.Result switch{
                    Resolution.Pending=>L("待处理","Pending"),Resolution.Done=>L("已完成","Done"),
                    Resolution.Snoozed=>L("已延后","Snoozed"),_=>L("已跳过","Skipped")};
                var type=n.Mail==null?L("提醒","Reminder"):L("邮件","Email");
                var label=Caption($"{type}    ·    {when.LocalDateTime:g}    ·    {state}");
                label.Foreground=n.Result==Resolution.Pending?Palette.AccentBright:Muted;
                c.Children.Add(label);
                c.Children.Add(Heading(n.Title));
                if(n.Text.Length>0)c.Children.Add(Text(n.Text));
                var actions=new List<Control>();
                if(n.Mail!=null)actions.Add(AsyncButton(L("打开邮件","Open mail"),()=>Assistant.Open(n),"primary",false));
                if(n.Result==Resolution.Pending)
                {
                    actions.Add(AsyncButton(L("完成","Done"),()=>Assistant.Resolve(n,Resolution.Done),n.Mail==null?"primary":null,false));
                    if(n.Mail==null)
                    {
                        actions.Add(AsyncButton(L("跳过","Skip"),()=>Assistant.Resolve(n,Resolution.Skipped),stretch:false));
                        foreach(int m in new[]{5,10,15,30})
                            actions.Add(AsyncButton($"+{m} min",()=>Assistant.Resolve(n,Resolution.Snoozed,m),stretch:false));
                    }
                }
                actions.Add(Confirm(L("删除","Delete"),()=>Assistant.Remove(n.Id)));
                c.Children.Add(Row(actions.ToArray()));
                list.Children.Add(Card(c));
            }
            if(entries.Length>limit)list.Children.Add(Button(L("查看更多","Load more"),()=>{limit+=20;Render();}));
        }
        Watch(Render);
        return p;
    }
}

public sealed partial class PetWindow
{
    readonly NoticeQueue queue=new();
    Window? bubble;
    string? shownId;
    DateTimeOffset manualUntil;
    readonly DispatcherTimer pump=new(){Interval=TimeSpan.FromMilliseconds(240)};
    void ConnectAssistant()
    {
        Closing+=(_,e)=>{
            if(e.CloseReason==WindowCloseReason.WindowClosing && !e.IsProgrammatic){e.Cancel=true;Hide();}
        };
        vm.Assistant.Published+=Enqueue;
        vm.Assistant.Completed+=Celebrate;
        vm.Assistant.Changed+=RefreshBubble;
        pump.Tick+=(_,_)=>ShowNext();
        Closed+=(_,_)=>{
            pump.Stop();
            vm.Assistant.Published-=Enqueue;
            vm.Assistant.Completed-=Celebrate;
            vm.Assistant.Changed-=RefreshBubble;
            bubble?.Close();
        };
    }
    void RefreshBubble()
    {
        if(shownId!=null && !vm.Assistant.Data.History.Any(n=>n.Id==shownId && n.Result==Resolution.Pending))bubble?.Close();
    }
    void Celebrate(){if(IsVisible && DateTimeOffset.UtcNow>=manualUntil)SetState(PetState.Happy,true);}
    void Enqueue(Notice[] notices)
    {
        queue.Add(notices);
        if(bubble==null)pump.Start();
    }
    void ShowNext()
    {
        if(DateTimeOffset.UtcNow<manualUntil)return;
        pump.Stop();
        if(closed || bubble!=null)return;
        while(queue.Next(vm.Assistant.Data,false) is {} n)
        {
            if(n.Sound)PlatformWindow.Beep();
            if(!n.ShowPet)continue;
            if(IsVisible&&!IsDocked&&!OnTaskbar){player.Trigger(n.ResolveAction(manifest),true);DrawFrame();}
            Display(n);
            break;
        }
    }

    void Display(Notice n)
    {
        var colors=UiPalette.For(vm.Settings.LightTheme);
        bool english=vm.Settings.Language=="en";
        string Label(string zh,string en)=>english?en:zh;
        var accent=n.Priority>50?colors.Warning:n.Mail!=null?colors.Success:colors.AccentBright;
        var toast=new Window{Width=376,SizeToContent=SizeToContent.Height,Title="DesktopPet Monitor · Notification",
            ShowActivated=false,Topmost=true,CanResize=false,ShowInTaskbar=false,WindowDecorations=WindowDecorations.None,
            Background=Brushes.Transparent,TransparencyLevelHint=[WindowTransparencyLevel.Transparent]};
        var body=new StackPanel{Spacing=8};
        var type=n.Mail==null?Label("日程提醒","Reminder"):Label("新邮件","New mail");
        body.Children.Add(new TextBlock{Text=$"{type}   ·   {(n.Mail?.ReceivedAt??n.At).LocalDateTime:t}",
            FontSize=12,Foreground=accent,FontWeight=FontWeight.SemiBold});
        body.Children.Add(new TextBlock{Text=n.Title,TextTrimming=TextTrimming.CharacterEllipsis,
            Foreground=colors.TextPrimary,FontWeight=FontWeight.SemiBold,FontSize=17});
        var text=new TextBlock{Text=n.Text,TextWrapping=TextWrapping.Wrap,MaxLines=3,TextTrimming=TextTrimming.CharacterEllipsis,Foreground=colors.TextPrimary};
        body.Children.Add(text);
        var actions=new WrapPanel();
        void Action(string title,Func<Task> run,bool primary=false)
        {
            var b=new Button{Content=title,Margin=new Thickness(0,2,6,2),Padding=new Thickness(10,4)};
            if(primary)b.Classes.Add("primary");
            b.Click+=async (_,_)=>{
                body.IsEnabled=false;
                try{await run();if(toast.IsVisible)toast.Close();}
                catch{body.IsEnabled=true;text.Text=Label("操作失败，请检查通知中心","Check the notification center");}
            };
            actions.Children.Add(b);
        }
        if(n.Mail!=null)Action(Label("打开邮件","Open mail"),()=>vm.Assistant.Open(n),true);
        Action(Label("完成","Done"),()=>vm.Assistant.Resolve(n,Resolution.Done),n.Mail==null);
        if(n.Mail==null)Action(Label("跳过","Skip"),()=>vm.Assistant.Resolve(n,Resolution.Skipped));
        Action(Label("关闭","Close"),()=>Task.CompletedTask);
        body.Children.Add(actions);
        if(n.Mail==null)
        {
            actions=new WrapPanel();
            foreach(int m in new[]{5,10,15,30})Action($"+{m} min",()=>vm.Assistant.Resolve(n,Resolution.Snoozed,m));
            body.Children.Add(actions);
        }
        toast.Content=new Border{Background=colors.SurfaceBg,CornerRadius=new CornerRadius(14),BorderThickness=new Thickness(1.5),
            BorderBrush=accent,Padding=new Thickness(18,15),Child=body};
        var dismiss=new DispatcherTimer{Interval=TimeSpan.FromSeconds(15)};
        dismiss.Tick+=(_,_)=>toast.Close();
        toast.PointerEntered+=(_,_)=>dismiss.Stop();
        toast.PointerExited+=(_,_)=>dismiss.Start();
        toast.Closed+=(_,_)=>{dismiss.Stop();bubble=null;shownId=null;if(!closed)pump.Start();};
        bubble=toast;
        shownId=n.Id;
        toast.Show();
        void Place()
        {
            var screen=Screens.ScreenFromPoint(Position)??Screens.Primary;
            if(screen==null)return;
            var area=screen.WorkingArea;
            var size=PixelSize.FromSize(toast.ClientSize,screen.Scaling);
            int x=IsVisible?Position.X:area.Right-size.Width-16;
            int y=IsVisible?Position.Y-size.Height-10:area.Bottom-size.Height-16;
            if(y<area.Y)y=Position.Y+(int)(Height*screen.Scaling)+10;
            toast.Position=new(Math.Clamp(x,area.X,Math.Max(area.X,area.Right-size.Width)),
                Math.Clamp(y,area.Y,Math.Max(area.Y,area.Bottom-size.Height)));
        }
        toast.SizeChanged+=(_,_)=>Place();
        Place();
        dismiss.Start();
    }
}
