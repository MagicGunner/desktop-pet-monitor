using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using DesktopPet.Core;
namespace DesktopPet.App;
public sealed partial class SettingsWindow
{
 async Task<string?> Folder(){var items=await StorageProvider.OpenFolderPickerAsync(new(){AllowMultiple=false});return items.FirstOrDefault()?.TryGetLocalPath();}
 async Task<string[]> Files(string extension,bool multiple=true){var files=await StorageProvider.OpenFilePickerAsync(new(){AllowMultiple=multiple,FileTypeFilter=[new(extension){Patterns=["*."+extension]}]});return files.Select(f=>f.TryGetLocalPath()).OfType<string>().ToArray();}
 Control Pets()
 {
  var e=vm.PetEditor;var library=Column();var center=Column();var properties=Column();var root=Column();var cards=Column();var thumbnails=new List<IDisposable>();bool viewClosed=false;int thumbnailVersion=0;cleanup.Add(()=>{viewClosed=true;thumbnailVersion++;foreach(var t in thumbnails)t.Dispose();});var preview=new AnimationPreview{Height=250};var counter=Text("");var actions=new ComboBox{HorizontalAlignment=Avalonia.Layout.HorizontalAlignment.Stretch};var frames=new ListBox{Height=150};bool rebuilding=false;
  library.Children.Add(Text(L("角色资源库","Character library")));library.Children.Add(cards);
  var name=new TextBox{PlaceholderText=L("新角色名称","New character name"),Text="My pet"};library.Children.Add(name);
  library.Children.Add(AsyncButton(L("导入角色文件夹","Import character folder"),async()=>{if(await Folder() is {} f)await e.ImportFolderAsync(f);}));
  library.Children.Add(AsyncButton(L("导入 ZIP 角色包","Import ZIP character"),async()=>{var f=await Files("zip",false);if(f.Length>0)await e.ImportZipAsync(f[0]);}));
  library.Children.Add(AsyncButton(L("多张 PNG 创建角色","Create from PNG frames"),async()=>{var f=await Files("png");if(f.Length>0)await e.ImportFramesAsync(f,name.Text??"Pet");}));
  center.Children.Add(Text(L("动画工作室","Animation studio")));center.Children.Add(new Border{Child=preview,ClipToBounds=true,Height=270,Background=Brush.Parse(vm.Settings.LightTheme?"#E8EDF5":"#121B29"),CornerRadius=new(10)});center.Children.Add(actions);center.Children.Add(Row(Button(L("播放","Play"),preview.Resume),Button(L("暂停","Pause"),preview.Pause),Button(L("重播","Restart"),preview.Restart)));center.Children.Add(counter);center.Children.Add(AsyncButton(L("启用并设为默认","Use as default"),e.ActivateAsync));center.Children.Add(AsyncButton(L("删除角色","Delete character"),e.DeletePetAsync));
  actions.SelectionChanged+=(_,_)=>{if(!rebuilding&&actions.SelectedItem is string a)e.SelectAction(a);};frames.SelectionChanged+=(_,_)=>{if(!rebuilding&&frames.SelectedIndex>=0)preview.Seek(frames.SelectedIndex);};
  async void LoadThumbnail(Image image,string? path,int version){if(path is null)return;try{var bitmap=await Task.Run(()=>{return PetAssets.LoadThumbnail(path,96);});if(viewClosed||version!=thumbnailVersion){bitmap.Dispose();return;}thumbnails.Add(bitmap);image.Source=bitmap;}catch{} }
  void State(){message.Text=e.Status;cards.IsEnabled=!e.IsBusy;properties.IsEnabled=e.CanEdit&&!e.IsBusy;}
  void Frame(){counter.Text=preview.Error??$"{preview.FrameIndex+1} / {e.Frames.Count}  ·  {preview.CurrentAction}";}
  async void Refresh(){if(e.Resource is not {} r)return;rebuilding=true;thumbnailVersion++;foreach(var t in thumbnails)t.Dispose();thumbnails.Clear();cards.Children.Clear();foreach(var item in e.Pets){var row=Column();row.Children.Add(Text(item.Name));row.Children.Add(new TextBlock{Text=$"{item.ActionCount} actions · "+(item.Directory==e.ActiveDirectory?L("当前默认","Active default"):item.IsReadOnly?L("内置","Built in"):L("用户角色","Custom")),Foreground=Muted,TextWrapping=TextWrapping.Wrap});var thumb=new Image{Height=65,Stretch=Stretch.Uniform};LoadThumbnail(thumb,item.ThumbnailPath,thumbnailVersion);row.Children.Add(thumb);row.Children.Add(AsyncButton(L("选择与预览","Select / preview"),()=>e.SelectPetAsync(item.Directory)));cards.Children.Add(Card(row));}
   actions.ItemsSource=e.Actions;actions.SelectedItem=e.SelectedAction;frames.ItemsSource=e.Frames.Select((f,i)=>$"{i+1:000} · {f.Width}×{f.Height} · {System.IO.Path.GetFileName(f.Path)}").ToArray();properties.Children.Clear();properties.Children.Add(Text(L("动作属性","Action properties")));
   if(e.Action is {} a){Input(properties,L("角色名称","Character name"),r.Manifest.Name,v=>r.Manifest.Name=v);Number(properties,"FPS",a.Fps,1,60,v=>a.Fps=v);Check(properties,L("循环","Loop"),a.Loop,v=>a.Loop=v);Number(properties,L("速度 %","Speed %"),a.Speed*100,10,400,v=>a.Speed=v/100);Number(properties,L("缩放 %","Scale %"),a.Scale*100,10,400,v=>a.Scale=v/100);Number(properties,"X offset",a.OffsetX,-2048,2048,v=>a.OffsetX=v);Number(properties,"Y offset",a.OffsetY,-2048,2048,v=>a.OffsetY=v);Number(properties,L("优先级","Priority"),a.Priority,0,1000,v=>a.Priority=(int)v);Input(properties,L("默认动作","Default action"),r.Manifest.DefaultState,v=>r.Manifest.DefaultState=v);Input(properties,L("回退动作","Fallback action"),r.Manifest.FallbackState,v=>r.Manifest.FallbackState=v);properties.Children.Add(AsyncButton(L("保存动作属性","Save action properties"),e.SaveAsync));}
   var actionName=new TextBox{Text=e.SelectedAction,PlaceholderText="Action name"};properties.Children.Add(actionName);properties.Children.Add(AsyncButton(L("PNG 新增 / 替换动作","PNG: add / replace action"),async()=>{var f=await Files("png");if(f.Length>0)await e.ReplaceActionAsync(actionName.Text??"Idle",f);}));properties.Children.Add(AsyncButton(L("动作文件夹导入","Import action folder"),async()=>{if(await Folder() is {} f)await e.ImportActionFolderAsync(actionName.Text??"Idle",f);}));properties.Children.Add(AsyncButton(L("删除动作","Delete action"),e.DeleteActionAsync));CopyPath(properties,r.Directory);rebuilding=false;State();await preview.LoadAsync(r.Directory,e.SelectedAction);
  }
  center.Children.Add(Text(L("PNG 帧 · 点击查看单帧","PNG frames · select to inspect")));center.Children.Add(frames);center.Children.Add(Row(AsyncButton("↑ "+L("前移帧","Move earlier"),()=>e.MoveFrameAsync(frames.SelectedIndex,frames.SelectedIndex-1)),AsyncButton("↓ "+L("后移帧","Move later"),()=>e.MoveFrameAsync(frames.SelectedIndex,frames.SelectedIndex+1))));root.Children.Add(Columns(Card(library),Card(center),Card(properties)));e.Changed+=State;e.ResourceChanged+=Refresh;preview.FrameChanged+=Frame;cleanup.Add(()=>{e.Changed-=State;e.ResourceChanged-=Refresh;preview.FrameChanged-=Frame;preview.Dispose();});_ = e.InitializeAsync();return root;
 }
}



