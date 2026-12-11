using Avalonia.Input.Platform;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
namespace DesktopPet.App;
public sealed partial class SettingsWindow
{
 readonly Dictionary<string,Button> navButtons=[]; readonly List<Action> cleanup=[]; readonly ContentControl page=new(); string currentPage="General";
 string L(string zh,string en)=>vm.Settings.Language=="en"?en:zh+" / "+en;
 IBrush Surface=>Brush.Parse(vm.Settings.LightTheme?"#FFFFFF":"#1C2534");
 IBrush Muted=>Brush.Parse(vm.Settings.LightTheme?"#526479":"#A8B6CA");
 Border Card(Control child)=>new(){Background=Surface,CornerRadius=new(12),Padding=new(18),Margin=new(0,0,0,12),Child=child};
 static WrapPanel Row(params Control[] controls){var row=new WrapPanel();foreach(var c in controls){c.Margin=new(0,0,8,8);row.Children.Add(c);}return row;}
 Button AsyncButton(string label,Func<Task> action){var b=Button(label,()=>{});b.Click+=async(_,_)=>{b.IsEnabled=false;try{await action();}catch(Exception e){message.Text=e.Message;}finally{b.IsEnabled=true;}};return b;}
 void BuildShell(){if(page.Parent is ScrollViewer oldScroll)oldScroll.Content=null;if(message.Parent is Panel oldFooter)oldFooter.Children.Remove(message);foreach(var close in cleanup)close();cleanup.Clear();Background=Brush.Parse(vm.Settings.LightTheme?"#EFF3F8":"#101722");var root=new DockPanel{Margin=new(24)};var title=new StackPanel{Spacing=5};title.Children.Add(new TextBlock{Text="DesktopPet Monitor",FontSize=26,FontWeight=FontWeight.SemiBold});title.Children.Add(new TextBlock{Text=L("桌面伙伴与实时洞察","Your companion. Your workspace."),Foreground=Muted});DockPanel.SetDock(title,Dock.Top);root.Children.Add(title);var nav=Row();navButtons.Clear();foreach(var key in new[]{"General","Pets","Widgets","AI","Rules","About"}){var item=key;var label=key switch{"General"=>L("通用",key),"Pets"=>L("角色",key),"Widgets"=>L("面板",key),"Rules"=>L("规则",key),"About"=>L("关于",key),_=>key};var button=Button(label,()=>ShowPage(item));button.Margin=new(0,0,8,8);navButtons[item]=button;nav.Children.Add(button);}nav.Margin=new(0,20,0,8);DockPanel.SetDock(nav,Dock.Top);root.Children.Add(nav);var footer=new Grid{ColumnDefinitions=new("*,Auto"),Margin=new(0,12,0,0)};message.VerticalAlignment=VerticalAlignment.Center;message.MaxHeight=70;footer.Children.Add(message);var save=Button(L("保存全部","Save all"),Save);Grid.SetColumn(save,1);footer.Children.Add(save);DockPanel.SetDock(footer,Dock.Bottom);root.Children.Add(footer);root.Children.Add(new ScrollViewer{Content=page,HorizontalScrollBarVisibility=Avalonia.Controls.Primitives.ScrollBarVisibility.Disabled});Content=root;ShowPage(currentPage);}
 void ShowPage(string name){foreach(var close in cleanup)close();cleanup.Clear();currentPage=name;foreach(var (key,b) in navButtons){b.Background=key==name?Brush.Parse(vm.Settings.LightTheme?"#CEEAE9":"#234846"):Surface;b.BorderBrush=key==name?Brush.Parse("#48A99D"):Brushes.Transparent;b.BorderThickness=new(1);}page.Content=name switch{"Pets"=>Pets(),"Widgets"=>Widgets(),"AI"=>Ai(),"Rules"=>Rules(),"About"=>Card(About()),_=>General()};}
 void CopyPath(StackPanel p,string path){p.Children.Add(new TextBlock{Text=path,TextWrapping=TextWrapping.Wrap,Foreground=Muted});p.Children.Add(AsyncButton(L("复制路径","Copy path"),async()=>{if(Clipboard is {} c)await c.SetTextAsync(path);}));}
 AdaptiveColumns Columns(params Control[] panels)=>ColumnsWithLimit(3,panels);
 AdaptiveColumns ColumnsWithLimit(int limit,params Control[] panels){var row=new AdaptiveColumns{MaximumColumns=limit};foreach(var p in panels)row.Children.Add(p);return row;}
}
