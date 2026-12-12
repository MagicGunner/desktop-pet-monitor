#:project ../src/DesktopPet.App/DesktopPet.App.csproj
#:property PublishAot=false
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;
using Avalonia.VisualTree;
using DesktopPet.App;
using DesktopPet.Core;
using DesktopPet.Infrastructure;
using System.Reflection;

// Native, isolated acceptance harness. The only mail transport here is a local fixture.
sealed class LocalMailbox : IEmailProvider
{
    public MailProvider ProviderId=>MailProvider.Gmail;
    public async Task<EmailSyncResult> SyncAsync(EmailAccount a,EmailSyncState state,CancellationToken token)
    {
        await Task.Delay(60,token);
        var item=new EmailMessage("sample","Lin · Design","lin@example.test","Review the new character frames",DateTimeOffset.UtcNow,false,"");
        return new("local-checkpoint",1,state.Cursor==null?[]:[item]);
    }
}

sealed class AssistantSmoke : Application
{
    static string output="";
    [STAThread] public static int Main(string[] args)
    {
        output=Path.GetFullPath(args[0]);
        Directory.CreateDirectory(output);
        return AppBuilder.Configure<AssistantSmoke>().UsePlatformDetect().StartWithClassicDesktopLifetime([]);
    }

    public override void Initialize(){Styles.Add(new FluentTheme());UiTheme.Register(this);}
    public override void OnFrameworkInitializationCompleted()
    {
        var root=Directory.CreateTempSubdirectory("assistant-check-");
        var store=new SettingsStore(root.FullName);
        var vm=new MonitorViewModel(store,new PetLibrary(store),new SystemMetrics(),new AppSettings{RulesEnabled=false},[],
            new AssistantViewModel(store,[new LocalMailbox()]));
        if(ApplicationLifetime is not IClassicDesktopStyleApplicationLifetime app)throw new InvalidOperationException();
        app.ShutdownMode=ShutdownMode.OnExplicitShutdown;
        var pet=new PetWindow(vm);
        app.MainWindow=pet;
        pet.Opened+=Start;
        void Start(object? sender,EventArgs args)
        {
            pet.Opened-=Start;
            DispatcherTimer.RunOnce(async ()=>{
            try
            {
                await Exercise(pet,vm,app);
                app.Shutdown(0);
            }
            catch(Exception e){Console.Error.WriteLine(e);app.Shutdown(2);}
        },TimeSpan.FromSeconds(2));
        }
        app.Exit+=(_,_)=>{try{root.Delete(true);}catch(IOException){}};
        base.OnFrameworkInitializationCompleted();
    }

    static void Capture(Window w,string name)
    {
        var content=(Control)w.Content!;
        var dpi=96*w.RenderScaling;
        using var bitmap=new RenderTargetBitmap(PixelSize.FromSize(content.Bounds.Size,w.RenderScaling),new Vector(dpi,dpi));
        bitmap.Render(content);
        bitmap.Save(Path.Combine(output,name+".png"),PngBitmapEncoderOptions.Default);
    }
    static async Task Exercise(PetWindow pet,MonitorViewModel vm,IClassicDesktopStyleApplicationLifetime app)
    {
        var assistant=vm.Assistant;
        var a=new EmailAccount{Address="demo@example.test"};
        await assistant.SaveAccount(a,"",false);
        if(assistant.Data.History.Length!=0)throw new InvalidOperationException("Historical mail");
        await assistant.Sync(a.Id);
        Window? Bubble()=>app.Windows.FirstOrDefault(w=>w.Title?.EndsWith("· Notification")==true);
        await Task.Delay(600);
        var bubble=Bubble()??throw new InvalidOperationException("No mail bubble");
        Capture(bubble,"mail-bubble");
        Console.WriteLine($"Local mail sync {assistant.Data.Mailboxes[a.Id].DurationMs} ms");
        bubble.Close();

        var now=DateTimeOffset.Now;
        Reminder Item(string name,int seconds,Schedule type)
        {
            var due=now.AddSeconds(seconds);
            return new(){Title=name,Message="Pause for a moment and stretch.",Start=DateOnly.FromDateTime(due.Date),
                Time=TimeOnly.FromDateTime(due.DateTime),Type=type,Minutes=45};
        }
        var task=Item("休息一下 · Stretch break",3,Schedule.Once);
        await assistant.Save(task);
        await assistant.Save(Item("每日报告 · Daily report",3600,Schedule.Daily));
        await assistant.Save(Item("眼睛休息 · Rest your eyes",1800,Schedule.Interval));
        pet.Hide();
        await Task.Delay(3850);
        var pending=assistant.Data.History.First(n=>n.SourceId==task.Id);
        Console.WriteLine($"Hidden-pet delivery {(pending.At-pending.Due!.Value).TotalMilliseconds:F1} ms");
        bubble=Bubble()??throw new InvalidOperationException("Hidden reminders");
        Capture(bubble,"reminder-bubble");
        var button=bubble.GetVisualDescendants().OfType<Button>().First(b=>b.Content?.ToString()=="+10 min");
        button.RaiseEvent(new Avalonia.Interactivity.RoutedEventArgs(Button.ClickEvent));
        await Task.Delay(350);
        if(assistant.Data.Snoozes.Length!=1 || Bubble()!=null)throw new InvalidOperationException("Snooze action");
        pet.Show();
        pet.OpenSettings();
        var settings=app.Windows.OfType<SettingsWindow>().Single();
        var flags=BindingFlags.NonPublic|BindingFlags.Instance;
        foreach(bool small in new[]{false,true})
        {
            vm.Settings.LightTheme=small;
            vm.Settings.Language=small?"en":"zh";
            pet.Apply();
            settings.Width=small?640:1080;
            settings.Height=small?510:800;
            typeof(SettingsWindow).GetMethod("BuildShell",flags)!.Invoke(settings,null);
            foreach(var key in new[]{"General","Email","Reminders","Notifications","Widgets","AI","Rules","Pets","About"})
            {
                typeof(SettingsWindow).GetMethod("ShowPage",flags)!.Invoke(settings,[key]);
                await Task.Delay(250);
                string name=key+(small?"-light":"-dark");
                Capture(settings,name);
                if(key=="Email" || key=="Reminders")
                {
                    if(key=="Email")typeof(SettingsWindow).GetMethod("EditAccount",flags)!.Invoke(settings,[a]);
                    else typeof(SettingsWindow).GetMethod("EditReminder",flags)!.Invoke(settings,[task with {Type=Schedule.Window,Until=new(18,0)}]);
                    await Task.Delay(250);
                    Capture(settings,name+"-editor");
                }
            }
        }
        settings.Close();
        Console.WriteLine("Native assistant checks passed");
    }
}
