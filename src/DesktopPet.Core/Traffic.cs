namespace DesktopPet.Core;

public readonly record struct TrafficBytes(long Down, long Up)
{
    public long Total => Down + Up;
    public static TrafficBytes operator +(TrafficBytes a, TrafficBytes b) => new(a.Down+b.Down,a.Up+b.Up);
    public TrafficBytes Since(TrafficBytes older) => new(Math.Max(0,Down-older.Down),Math.Max(0,Up-older.Up));
    public static string Format(double bytes)
    {
        string[] units = ["B","KiB","MiB","GiB","TiB"];
        int unit = 0;
        while(bytes>=1024 && unit<units.Length-1){bytes/=1024;unit++;}
        return unit==0 ? $"{bytes:0} B" : $"{bytes:0.##} {units[unit]}";
    }
}

public sealed class TrafficCounters
{
    Dictionary<string,TrafficBytes> previous = [];
    public TrafficBytes Session { get; private set; }
    public TrafficBytes Update(Dictionary<string,TrafficBytes> current)
    {
        TrafficBytes delta=default;
        foreach(var (id,value) in current)
            if(previous.TryGetValue(id,out var last)) delta+=value.Since(last);
        previous=current;
        Session+=delta;
        return delta;
    }
}

[Flags]
public enum TrafficRoute { Unknown=0, MatchedProxy=1, Unmatched=2 }
public sealed record AppTraffic(string Name,TrafficBytes Bytes,TrafficRoute Route,long ProxyBytes=0,int Connections=0);
public enum TrafficMode { Starting, Measured, Connections, Unavailable }
public sealed record TrafficView(TrafficMode Mode,AppTraffic[] Apps,DateTimeOffset? Since=null,
    int Lost=0,bool HasProxy=false,string? Error=null);

public sealed class TrafficLedger
{
    readonly Dictionary<string,AppTraffic> rows = new(StringComparer.Ordinal);
    public void Add(string name,TrafficBytes amount,TrafficRoute route,int connections=0)
    {
        lock(rows)
        {
            if(rows.Count>=2048 && !rows.ContainsKey(name)) name="…";
            var row=rows.GetValueOrDefault(name);
            rows[name]=new(name,(row?.Bytes??default)+amount,(row?.Route??0)|route,
                (row?.ProxyBytes??0)+(route==TrafficRoute.MatchedProxy?amount.Total:0),(row?.Connections??0)+connections);
        }
    }
    public AppTraffic[] Snapshot()
    {
        lock(rows)return rows.Values.OrderByDescending(r=>r.Bytes.Total).ThenByDescending(r=>r.Connections).ThenBy(r=>r.Name).ToArray();
    }
}
