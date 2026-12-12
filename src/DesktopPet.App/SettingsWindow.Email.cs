using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    AssistantViewModel Assistant=>vm.Assistant;
    ComboBox Pick(StackPanel host,string label,string[] items,int index,Action<int> change)
    {
        host.Children.Add(Caption(label));
        var box=new ComboBox{ItemsSource=items,SelectedIndex=index,HorizontalAlignment=HorizontalAlignment.Stretch};
        box.SelectionChanged+=(_,_)=>{if(box.SelectedIndex>=0)change(box.SelectedIndex);};
        host.Children.Add(box);
        return box;
    }
    TextBlock Heading(string title)=>new(){Text=title,FontSize=17,FontWeight=FontWeight.SemiBold,
        Foreground=Palette.TextPrimary,TextWrapping=TextWrapping.Wrap};
    void Watch(Action update)
    {
        Assistant.Changed+=update;
        cleanup.Add(()=>Assistant.Changed-=update);
        update();
    }
    void Edit(Control editor,Func<Task> save)
    {
        foreach(var close in cleanup)close();
        cleanup.Clear();
        saveEditor=save;
        page.Content=editor;
        if(page.Parent is ScrollViewer scroll)scroll.Offset=default;
    }
    Button Confirm(string label,Func<Task> action)
    {
        bool confirm=false;
        var button=AsyncButton(label,async ()=>{if(confirm)await action();},"danger",false);
        button.Click+=(_,_)=>{if(!confirm){button.Content=L("再次点击确认","Confirm");confirm=true;}};
        return button;
    }

    Control Email()
    {
        var p=Column(2);
        var intro=Section(L("邮件助手","Email assistant"),L("只读收件箱 · 首次同步仅建立基线","Read-only Inbox · First sync establishes a baseline"));
        intro.Children.Add(Row(StyledButton("＋ "+L("添加账号","Add account"),()=>EditAccount(new()),"primary",false)));
        p.Children.Add(Card(intro));
        var list=Column(0);
        p.Children.Add(list);
        Watch(()=>{
            list.Children.Clear();
            var data=Assistant.Data;
            if(data.Accounts.Length==0)
            {
                var choices=new List<Control>();
                foreach(var provider in Enum.GetValues<MailProvider>())
                {
                    var card=Section(provider==MailProvider.Microsoft?"Outlook · Microsoft 365":provider.ToString());
                    card.Children.Add(Caption(provider==MailProvider.Imap?L("授权码 · TLS 加密","App password · TLS"):
                        provider==MailProvider.Gmail?"OAuth 2.0 · gmail.metadata":"OAuth 2.0 · Mail.ReadBasic"));
                    card.Children.Add(StyledButton(L("配置","Configure"),()=>EditAccount(new(){Provider=provider})));
                    choices.Add(Card(card));
                }
                list.Children.Add(Columns(choices.ToArray()));
                return;
            }
            foreach(var a in data.Accounts)
            {
                var state=data.Mailboxes.GetValueOrDefault(a.Id)??new();
                var c=Column();
                var status=!a.Enabled?Connection.Disabled:state.Status;
                var badge=Caption(Assistant.Busy(a.Id)?L("同步中","Syncing"):status switch {
                    Connection.Connected=>L("已连接","Connected"),
                    Connection.Disabled=>L("已暂停","Paused"),
                    Connection.Retry=>L("同步失败，将重试","Sync failed · retry scheduled"),
                    Connection.Limited=>L("请求受限","Rate limited"),
                    Connection.Reauthorize=>L("请检查授权","Check authorization"),
                    _=>L("未配置","Not configured")
                });
                badge.Foreground=status==Connection.Connected?Palette.Success:Palette.Warning;
                c.Children.Add(Heading(a.Address));
                c.Children.Add(badge);
                c.Children.Add(Caption($"{a.Provider}   ·   {L("未读","Unread")} {state.Unread?.ToString()??"—"}   ·   {a.Minutes} min   ·   {L("最近同步","Last sync")} {state.LastSyncAt?.LocalDateTime.ToString("g")??"—"}"));
                if(state.Failures>0)c.Children.Add(Caption($"{L("下次重试","Retry")}  {state.RetryAt.LocalDateTime:t}"));
                var sync=AsyncButton(L("立即同步","Sync now"),()=>Assistant.Sync(a.Id),stretch:false);
                sync.IsEnabled=a.Enabled && !Assistant.Busy(a.Id);
                c.Children.Add(Row(sync,StyledButton(L("编辑与授权","Edit & authorize"),()=>EditAccount(a),stretch:false),
                    Confirm(L("移除账号","Remove"),()=>Assistant.DeleteAccount(a))));
                list.Children.Add(Card(c));
            }
        });
        return p;
    }

    void EditAccount(EmailAccount initial)
    {
        var a=initial;
        var identity=Section(L("邮箱账号","Account"),L("仅在本机使用系统凭据库","Credentials stay in the OS vault"));
        var auth=Column();
        var secret=new TextBox{PasswordChar='●',PlaceholderText=L("留空保留现有凭据","Leave blank to keep existing")};
        TextBox from=null!,to=null!;
        bool working=false;
        var authorize=AsyncButton(L("保存并授权","Save & authorize"),()=>Submit(true),"primary",false);
        void Provider()
        {
            auth.Children.Clear();
            secret.Text="";
            authorize.IsVisible=a.Provider!=MailProvider.Imap;
            if(a.Provider==MailProvider.Imap)
            {
                Input(auth,L("服务器","Server"),a.Host,x=>a=a with {Host=x.Trim()},"imap.example.com");
                Number(auth,L("端口","Port"),a.Port,1,65535,x=>a=a with {Port=(int)x});
                Pick(auth,L("连接加密","Security"),["SSL/TLS","STARTTLS"],a.StartTls?1:0,i=>a=a with {StartTls=i==1});
                Input(auth,L("收件箱目录","Inbox folder"),a.Folder,x=>a=a with {Folder=x.Trim()});
                auth.Children.Add(Caption(L("授权码或应用密码 · 请先在邮箱设置中启用 IMAP","Enable IMAP and generate an app password")));
                auth.Children.Add(secret);
            }
            else
            {
                Input(auth,"OAuth Client ID",a.ClientId,x=>a=a with {ClientId=x.Trim()});
                if(a.Provider==MailProvider.Gmail)
                {
                    auth.Children.Add(Caption(L("Google 桌面客户端密钥（如有）","Google Desktop client secret, if issued")));
                    auth.Children.Add(secret);
                }
                auth.Children.Add(Caption(a.Provider==MailProvider.Gmail?
                    L("启用 Gmail API 并注册桌面客户端","Enable Gmail API and register a desktop client"):
                    L("公共客户端 · 重定向地址 http://localhost","Public client · redirect http://localhost")));
            }
        }
        Pick(identity,L("服务商","Provider"),["Gmail","Outlook / Microsoft 365","IMAP"],(int)a.Provider,i=>{
            a=a with {Provider=(MailProvider)i,ClientId="",Host="",Folder="INBOX"}; Provider();
        });
        Input(identity,L("邮箱地址","Email address"),a.Address,x=>a=a with {Address=x.Trim()});
        identity.Children.Add(auth);
        Provider();
        int[] intervals=[1,2,5,10,15];
        Pick(identity,L("同步间隔","Sync interval"),intervals.Select(i=>i+" min").ToArray(),Array.IndexOf(intervals,a.Minutes),i=>a=a with{Minutes=intervals[i]});
        Toggle(identity,L("后台同步","Background sync"),a.Enabled,x=>a=a with {Enabled=x});

        var filters=Section(L("通知与隐私","Notifications & privacy"),L("多项用逗号分隔，排除规则优先","Comma-separated · exclusions win"));
        Toggle(filters,L("新邮件通知","New mail"),a.Notify,x=>a=a with {Notify=x});
        Toggle(filters,L("仅未读","Unread only"),a.UnreadOnly,x=>a=a with {UnreadOnly=x});
        Toggle(filters,L("提示音","Sound"),a.Sound,x=>a=a with {Sound=x});
        Pick(filters,L("显示内容","Display"),[L("发件人与主题","Sender & subject"),L("隐藏主题","Hide subject"),L("仅未读数","Unread count only")],
            (int)a.Privacy,i=>a=a with {Privacy=(MailPrivacy)i});
        Input(filters,L("仅允许发件地址","Allow senders"),a.Allow,x=>a=a with {Allow=x});
        Input(filters,L("屏蔽发件地址","Block senders"),a.Block,x=>a=a with {Block=x});
        Input(filters,L("主题包含","Subject includes"),a.Include,x=>a=a with {Include=x});
        Input(filters,L("主题排除","Subject excludes"),a.Exclude,x=>a=a with {Exclude=x});
        from=Input(filters,L("免打扰开始","Quiet from"),a.QuietStart.ToString("HH:mm"),_=>{});
        to=Input(filters,L("结束 · 相同时间关闭免打扰","Until · equal times disable"),a.QuietEnd.ToString("HH:mm"),_=>{});
        async Task Submit(bool login)
        {
            if(working)return;
            if(!TimeOnly.TryParse(from.Text,out var start) || !TimeOnly.TryParse(to.Text,out var end))throw new ArgumentException("HH:mm");
            working=true;
            try
            {
                SetMessage(login?L("请在浏览器中授权","Authorize in your browser"):L("保存中","Saving"),MessageTone.Working);
                await Assistant.SaveAccount(a with { QuietStart=start,QuietEnd=end },secret.Text??"",login);
                secret.Text="";
                if(currentPage=="Email"){ShowPage("Email");SetMessage(L("已保存，请检查账号状态","Saved · check connection status"),MessageTone.Success);}
            }
            finally{working=false;}
        }
        var p=Column();
        p.Children.Add(Row(authorize,AsyncButton(L("保存账号","Save account"),()=>Submit(false),stretch:false),
            StyledButton(L("取消","Cancel"),()=>ShowPage("Email"),stretch:false)));
        p.Children.Add(ColumnsWithLimit(2,Card(identity),Card(filters)));
        Edit(p,()=>Submit(false));
    }
}
