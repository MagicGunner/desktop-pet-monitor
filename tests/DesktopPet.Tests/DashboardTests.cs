using Avalonia;
using DesktopPet.App;
using Xunit;

namespace DesktopPet.Tests;

public sealed class DashboardTests
{
    [Fact]
    public void PlacementFlipsAndClampsAtEdgesOnNegativeOriginMonitor()
    {
        // A monitor to the left of the primary: 320×400 DIPs at 150% scaling.
        var workArea=new PixelRect(-1920,-100,1920,1040);
        var panel=PixelSize.FromSize(new Size(320,400),1.5);
        var rightEdge=new PixelRect(-275,730,270,180);
        var next=DashboardWindow.Place(rightEdge,workArea,panel,preferLeft:false);
        Assert.Equal(-275-panel.Width,next.X);
        Assert.Equal(workArea.Bottom-panel.Height,next.Y);

        var leftEdge=new PixelRect(-1900,10,270,180);
        next=DashboardWindow.Place(leftEdge,workArea,panel,preferLeft:true);
        Assert.Equal(leftEdge.Right,next.X);
        Assert.Equal(leftEdge.Y,next.Y);
    }
}
