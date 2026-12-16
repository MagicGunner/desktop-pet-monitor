using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using DesktopPet.Core;

namespace DesktopPet.App;

public sealed partial class SettingsWindow
{
    Control TaskbarPage()
    {
        var s=vm.Settings;
        string T(string zh,string en)=>s.Language=="en"?en:zh;
        string Label(TaskbarItem item)=>item.Metric switch
        {
            TaskbarMetric.Cpu=>"CPU",TaskbarMetric.Memory=>T("内存","Memory"),
            TaskbarMetric.Download=>T("↓ 下载速度","↓ Download"),TaskbarMetric.Upload=>T("↑ 上传速度","↑ Upload"),
            TaskbarMetric.Codex=>"Codex",_=>"Antigravity"
        };
        var body=Column(0);
        var top=Section(L("任务栏预览","Taskbar preview"),
            T("使用实时系统数据和上次查询的剩余额度。单击任务栏桌宠刷新流量和额度，单击网速查看流量详情。",
              "Live metrics and cached remaining quotas. Click the taskbar pet to refresh traffic and quotas, or a rate to view traffic."));
        var preview=new TaskbarMeters(vm);
        var empty=Caption(T("仅显示桌宠","Pet only"));
        empty.HorizontalAlignment=HorizontalAlignment.Center;
        empty.Foreground=Brushes.White;
        var strip=new Border{Background=new SolidColorBrush(Color.Parse("#182539")),Height=58,
            CornerRadius=new(8),Padding=new(8,5),Child=new Grid{Children={
                new Viewbox{Child=preview,Stretch=Stretch.Uniform,StretchDirection=StretchDirection.DownOnly},empty}}};
        top.Children.Add(strip);
        void RefreshPreview(){preview.Configure();empty.IsVisible=preview.Empty;}
        void Tick()=>preview.Update();
        RefreshPreview();
        vm.Updated+=Tick;
        cleanup.Add(()=>vm.Updated-=Tick);
        top.Children.Add(Caption(T("从上到下、从左到右排列。C 为 Codex，G 为 Gemini，3P 为 Claude / GPT。圆环上段为 5 小时，下段为每周。",
            "Order runs down, then across. C = Codex, G = Gemini, 3P = Claude / GPT. Top arc = 5h, bottom = weekly.")));
        body.Children.Add(Card(top));

        var items=s.TaskbarItems;
        var selected=items.FirstOrDefault(i=>i.Enabled)??items[0];
        var list=Section(L("组件与顺序","Widgets & order"),T("选择名称编辑样式，勾选显示。与悬停面板独立。","Select a name to edit its style. Visibility is independent of the dashboard."));
        var rows=Column(6);
        list.Children.Add(rows);
        var details=Column(0);
        void Edit()
        {
            details.Children.Clear();
            var item=selected;
            var editor=Section(Label(item),T("字号与颜色","Font size and colors"));
            Number(editor,T("字号","Font size"),item.FontSize,9,18,v=>{item.FontSize=(int)v;RefreshPreview();});
            void Picker(string title,string value,Action<string> save,bool weekly=false)
            {
                editor.Children.Add(Caption(title));
                var swatches=new WrapPanel();
                var input=new TextBox{Text=value,Width=102,MaxLength=7,VerticalAlignment=VerticalAlignment.Center};
                input.Name=weekly?"TaskbarWeeklyColor":"TaskbarItemColor";
                var chip=new Border{Width=24,Height=24,CornerRadius=new(5),Background=UiTheme.ResolveMetricBrush(value,false)};
                var warning=Caption(T("请使用 #RRGGBB，当前保留上一次有效颜色。","Use #RRGGBB. Keeping the last valid color."));
                warning.IsVisible=false;
                input.TextChanged+=(_,_)=>{
                    var hex=input.Text??"";
                    warning.IsVisible=!TaskbarLayout.IsColor(hex);
                    if(warning.IsVisible)return;
                    chip.Background=UiTheme.ResolveMetricBrush(hex,false);
                    save(hex);
                    RefreshPreview();
                };
                foreach(var hex in UiTheme.ColorSwatches)
                {
                    var swatch=new Button{Width=24,Height=24,MinHeight=0,MinWidth=0,Padding=new(0),
                        Margin=new(0,2,6,4),CornerRadius=new(12),Background=UiTheme.ResolveMetricBrush(hex,false)};
                    ToolTip.SetTip(swatch,hex);
                    swatch.Click+=(_,_)=>input.Text=hex;
                    swatches.Children.Add(swatch);
                }
                editor.Children.Add(new StackPanel{Orientation=Orientation.Horizontal,Spacing=10,Children={chip,input}});
                editor.Children.Add(warning);
                editor.Children.Add(swatches);
            }
            Picker(item.IsAi?T("5 小时 / 其他","5h / other"):T("文字颜色","Text color"),item.Color,v=>item.Color=v);
            if(item.IsAi)Picker(T("每周","Weekly"),item.WeeklyColor,v=>item.WeeklyColor=v,true);
            details.Children.Add(Card(editor));
        }

        void Populate()
        {
            rows.Children.Clear();
            foreach(var item in items)
            {
                var index=items.IndexOf(item);
                var visible=new CheckBox{Name="Show"+item.Metric,IsChecked=item.Enabled,VerticalAlignment=VerticalAlignment.Center};
                ToolTip.SetTip(visible,Label(item));
                visible.IsCheckedChanged+=(_,_)=>{item.Enabled=visible.IsChecked==true;RefreshPreview();};
                var title=StyledButton(Label(item),()=>{selected=item;Populate();},item==selected?"accent-active":null);
                void Move(int delta)
                {
                    var next=index+delta;
                    if(next<0||next>=items.Count)return;
                    (items[index],items[next])=(items[next],items[index]);
                    selected=item;
                    Populate();
                    RefreshPreview();
                }
                var up=StyledButton("↑",()=>Move(-1));
                var down=StyledButton("↓",()=>Move(1));
                up.Name="Earlier"+item.Metric;
                down.Name="Later"+item.Metric;
                up.IsEnabled=index>0;
                down.IsEnabled=index<items.Count-1;
                ToolTip.SetTip(up,T("上移","Move up"));
                ToolTip.SetTip(down,T("下移","Move down"));
                var row=new Grid{ColumnDefinitions=new("Auto,*,42,42"),ColumnSpacing=6};
                Grid.SetColumn(title,1);Grid.SetColumn(up,2);Grid.SetColumn(down,3);
                row.Children.Add(visible);row.Children.Add(title);row.Children.Add(up);row.Children.Add(down);
                rows.Children.Add(row);
            }
            Edit();
        }
        Populate();
        list.Children.Add(StyledButton(T("恢复默认组件","Reset widgets"),()=>
        {
            items.Clear();items.AddRange(TaskbarLayout.Defaults());selected=items[0];Populate();RefreshPreview();
        }));
        var enable=Column(0);
        enable.Width=184;
        Toggle(enable,T("停靠到任务栏","Dock to taskbar"),s.TaskbarMode,v=>s.TaskbarMode=v);
        var monitors=new List<(string Key,string Name)>{("",T("桌宠所在屏幕","Pet screen")),("@primary",T("主屏幕","Primary screen"))};
        foreach(var screen in pet.Screens.All)
            if(!string.IsNullOrWhiteSpace(screen.DisplayName))
                monitors.Add((screen.DisplayName,$"{screen.DisplayName} · {screen.Bounds.Width} × {screen.Bounds.Height}"));
        if(!monitors.Any(m=>m.Key==s.TaskbarScreen))monitors.Add((s.TaskbarScreen,T("已断开的屏幕","Disconnected monitor")));
        var display=new ComboBox{ItemsSource=monitors.Select(m=>m.Name).ToArray(),SelectedIndex=monitors.FindIndex(m=>m.Key==s.TaskbarScreen),
            HorizontalAlignment=HorizontalAlignment.Stretch};
        display.SelectionChanged+=(_,_)=>{if(display.SelectedIndex>=0)s.TaskbarScreen=monitors[display.SelectedIndex].Key;};
        display.Width=236;
        ToolTip.SetTip(display,T("显示器","Monitor"));
        var position=new ComboBox{ItemsSource=new[]{T("自定义位置","Custom"),T("靠左 / 靠上","Left / top"),T("居中","Center"),T("靠右 / 靠下","Right / bottom")},
            SelectedIndex=(int)s.TaskbarAnchor,HorizontalAlignment=HorizontalAlignment.Stretch};
        position.Width=155;
        ToolTip.SetTip(position,T("沿任务栏停靠位置","Taskbar alignment"));
        var percent=Column(0);
        percent.Width=226;
        Number(percent,T("位置 %","Position %"),s.TaskbarPositionPercent,0,100,v=>s.TaskbarPositionPercent=(int)v);
        percent.IsVisible=s.TaskbarAnchor==TaskbarAnchor.Custom;
        position.SelectionChanged+=(_,_)=>{
            if(position.SelectedIndex<0)return;
            s.TaskbarAnchor=(TaskbarAnchor)position.SelectedIndex;
            percent.IsVisible=s.TaskbarAnchor==TaskbarAnchor.Custom;
        };
        top.Children.Add(Divider());
        top.Children.Add(Row(enable,display,position,percent));
        body.Children.Add(ColumnsWithLimit(2,Card(list),details));
        return body;
    }
}
