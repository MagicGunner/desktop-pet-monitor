namespace DesktopPet.Core;

// The UI dequeues only after the current toast and any manual interaction finish.
public sealed class NoticeQueue
{
    readonly PriorityQueue<Notice,(int,long)> queue=new();
    readonly HashSet<string> ids=[];
    long serial;
    public void Add(IEnumerable<Notice> notices)
    {
        foreach(var n in notices)
            if(n.Result==Resolution.Pending && ids.Add(n.Id))
                queue.Enqueue(n,(-n.Priority,serial++));
    }
    public Notice? Next(AssistantData data,bool interacting)
    {
        if(interacting)return null;
        while(queue.TryDequeue(out var item,out _))
        {
            ids.Remove(item.Id);
            if(data.History.Any(n=>n.Id==item.Id && n.Result==Resolution.Pending))return item;
        }
        return null;
    }
}
