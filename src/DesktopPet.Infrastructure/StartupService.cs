using System.Security;
using Microsoft.Win32;
namespace DesktopPet.Infrastructure;
public static class StartupService
{
    public static void Set(bool enabled)
    {
        var exe=Environment.ProcessPath??throw new IOException("Missing executable path");
        if(OperatingSystem.IsWindows())
        {
            using var key=Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run");
            if(enabled)key.SetValue("DesktopPetMonitor","\""+exe+"\"");else key.DeleteValue("DesktopPetMonitor",false);
        }
        else if(OperatingSystem.IsMacOS())
        {
            var dir=Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),"Library","LaunchAgents");Directory.CreateDirectory(dir);
            var file=Path.Combine(dir,"io.desktoppet.monitor.plist");
            if(!enabled){File.Delete(file);return;}
            File.WriteAllText(file,"<?xml version=\"1.0\" encoding=\"UTF-8\"?><!DOCTYPE plist PUBLIC \"-//Apple//DTD PLIST 1.0//EN\" \"http://www.apple.com/DTDs/PropertyList-1.0.dtd\"><plist version=\"1.0\"><dict><key>Label</key><string>io.desktoppet.monitor</string><key>ProgramArguments</key><array><string>"+SecurityElement.Escape(exe)+"</string></array><key>RunAtLoad</key><true/></dict></plist>");
        }
    }
}
