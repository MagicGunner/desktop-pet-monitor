namespace DesktopPet.Core;

public enum TaskbarAnchor { Custom, Start, Center, End }
public enum TaskbarMetric { Cpu, Memory, Download, Upload, Codex, Antigravity }

public sealed record TaskbarItem
{
    public TaskbarMetric Metric { get; init; }
    public bool Enabled { get; set; }
    public int FontSize { get; set; } = 12;
    public string Color { get; set; } = "";
    public string WeeklyColor { get; set; } = "#9399FF";
    [System.Text.Json.Serialization.JsonIgnore]
    public bool IsAi => Metric is TaskbarMetric.Codex or TaskbarMetric.Antigravity;
    [System.Text.Json.Serialization.JsonIgnore]
    public string Provider => Metric==TaskbarMetric.Codex ? "codex" : "antigravity";
}

public static class TaskbarLayout
{
    public static int Position(TaskbarAnchor anchor,int custom)=>anchor switch
    {
        TaskbarAnchor.Start=>0,TaskbarAnchor.Center=>50,TaskbarAnchor.End=>100,_=>Math.Clamp(custom,0,100)
    };

    public static bool IsColor(string? value)=>value is {Length:7} && value[0]=='#' && value.Skip(1).All(Uri.IsHexDigit);

    public static List<TaskbarItem> Defaults(bool download=true,bool upload=true,bool other=true)=>
    [
        new(){Metric=TaskbarMetric.Cpu,Enabled=other,Color="#67E8F9"},
        new(){Metric=TaskbarMetric.Memory,Enabled=other,Color="#C4B5FD"},
        new(){Metric=TaskbarMetric.Download,Enabled=download,Color="#5EE9AE"},
        new(){Metric=TaskbarMetric.Upload,Enabled=upload,Color="#FBC675"},
        new(){Metric=TaskbarMetric.Codex,Enabled=other,Color="#45DEC8"},
        new(){Metric=TaskbarMetric.Antigravity,Enabled=other,Color="#67C8FF",WeeklyColor="#DF9BFF"}
    ];

    public static void Normalize(AppSettings s)
    {
        if(!Enum.IsDefined(s.TaskbarAnchor))s.TaskbarAnchor=TaskbarAnchor.Custom;
        s.TaskbarScreen??="";
        var seen=new HashSet<TaskbarMetric>();
        s.TaskbarItems.RemoveAll(i=>i==null||!Enum.IsDefined(i.Metric)||!seen.Add(i.Metric));
        foreach(var fallback in Defaults(false,false,false))
        {
            var item=s.TaskbarItems.Find(i=>i.Metric==fallback.Metric);
            if(item==null){s.TaskbarItems.Add(fallback);continue;}
            item.FontSize=Math.Clamp(item.FontSize,9,18);
            if(!IsColor(item.Color))item.Color=fallback.Color;
            if(!IsColor(item.WeeklyColor))item.WeeklyColor=fallback.WeeklyColor;
        }
    }
}
