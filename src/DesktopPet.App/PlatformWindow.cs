using System.Runtime.InteropServices;
using Avalonia.Controls;
namespace DesktopPet.App;
public static class PlatformWindow
{
    public static void SetClickThrough(Window window,bool enabled)
    {
        var handle=window.TryGetPlatformHandle()?.Handle??IntPtr.Zero;if(handle==IntPtr.Zero)return;
        if(OperatingSystem.IsWindows()){var style=GetWindowLongPtr(handle,-20).ToInt64();SetWindowLongPtr(handle,-20,new IntPtr(enabled?style|0x20:style&~0x20));}
        // Avalonia macOS handle is NSWindow; Cocoa messaging is isolated here.
        else if(OperatingSystem.IsMacOS()&&window.TryGetPlatformHandle()?.HandleDescriptor=="NSWindow")objc_msgSend(handle,sel_registerName("setIgnoresMouseEvents:"),enabled);
    }
    public static void Beep(){if(OperatingSystem.IsWindows())MessageBeep(0);else if(OperatingSystem.IsMacOS())NSBeep();}
    [DllImport("user32.dll",EntryPoint="GetWindowLongPtrW")]static extern IntPtr GetWindowLongPtr(IntPtr h,int n);
    [DllImport("user32.dll",EntryPoint="SetWindowLongPtrW")]static extern IntPtr SetWindowLongPtr(IntPtr h,int n,IntPtr value);
    [DllImport("/System/Library/Frameworks/AppKit.framework/AppKit")]static extern void NSBeep();
    [DllImport("user32.dll")]static extern bool MessageBeep(uint type);
    [DllImport("/usr/lib/libobjc.A.dylib")]static extern IntPtr sel_registerName(string name);
    [DllImport("/usr/lib/libobjc.A.dylib")]static extern void objc_msgSend(IntPtr receiver,IntPtr selector,[MarshalAs(UnmanagedType.I1)]bool value);
}
