using Avalonia;
using Avalonia.Controls;
namespace DesktopPet.App;
/// <summary>Cards fill available width and wrap without horizontal scrolling.</summary>
public sealed class AdaptiveColumns : Panel
{
 public int MaximumColumns {get;set;}=3;
 const double Gap=14;
 int Count(double width)=>Math.Clamp((int)((double.IsFinite(width)?width:960)/320),1,MaximumColumns);
 protected override Size MeasureOverride(Size available){int count=Count(available.Width);double width=(available.Width-Gap*(count-1))/count;if(!double.IsFinite(width))width=320;double total=0,row=0;int index=0;foreach(var child in Children){child.Measure(new(Math.Max(0,width),double.PositiveInfinity));row=Math.Max(row,child.DesiredSize.Height);if(++index%count==0){total+=row+Gap;row=0;}}if(index%count!=0)total+=row+Gap;return new(double.IsFinite(available.Width)?available.Width:count*width,Math.Max(0,total-Gap));}
 protected override Size ArrangeOverride(Size size){int count=Count(size.Width);double width=(size.Width-Gap*(count-1))/count,y=0;for(int i=0;i<Children.Count;i+=count){double height=Children.Skip(i).Take(count).Max(c=>c.DesiredSize.Height);for(int j=0;j<count&&i+j<Children.Count;j++)Children[i+j].Arrange(new(j*(width+Gap),y,width,Children[i+j].DesiredSize.Height));y+=height+Gap;}return size;}
}
