using System;
using System.Collections.Generic;
using System.IO;
using PopulousRemake;

// Byte-level transport for unattended protocol checks. This opens no socket
// and never starts a Windows game listener. Both sides run the production
// lobby, framing, turn history, command validation and simulation.
internal sealed class ShoreCable : IShoreWire
{
    private sealed class Port
    {
        internal ShoreCable Other;
        internal int Address;
        internal readonly ShoreFraming Pipe=new();
        internal bool Ending;
    }
    private readonly Dictionary<int,Port> links=new();
    private readonly List<int> sweep=new();
    private int next;
    internal int Packets,Bytes;
    internal bool Muted,Disposed;
    internal event Action<int,byte[]> Outgoing;
    public bool Hosting{get;}
    public string Endpoint=>"memory";
    public event Action<int> Opened;
    public event Action<int,byte[]> Received;
    public event Action<int,string> Lost;

    internal ShoreCable(bool host=false)=>Hosting=host;
    internal void Plug(ShoreCable hub)
    {
        if(Hosting || !hub.Hosting || links.Count>0 || Disposed)throw new InvalidOperationException();
        int channel=++hub.next;
        hub.links[channel]=new Port{Other=this,Address=0};
        links[0]=new Port{Other=hub,Address=channel};
        hub.Opened?.Invoke(channel);
        Opened?.Invoke(0);
    }
    public void Drop(int channel)
    {
        if(links.TryGetValue(channel,out var link))link.Ending=true;
    }
    internal void Cut(int channel=0)
    {
        if(!links.TryGetValue(channel,out var port))return;
        links.Remove(channel);
        var remote=port.Other;
        remote.links.Remove(port.Address);
        if(!remote.Disposed)remote.Lost?.Invoke(port.Address,"Cut");
        if(!Disposed)Lost?.Invoke(channel,"Cut");
    }
    public void Send(int channel,byte[] payload)
    {
        if(!links.TryGetValue(channel,out var port))return;
        Outgoing?.Invoke(channel,payload);
        port.Pipe.Enqueue(payload);
    }
    public void Pump(double time)
    {
        if(Disposed || Muted)return;
        sweep.Clear();sweep.AddRange(links.Keys);
        foreach(int id in sweep)
        {
            if(!links.TryGetValue(id,out var port) || port.Other.Muted)continue;
            int budget=76000;
            while(port.Pipe.Queued>0 && budget>0 && port.Other.links.TryGetValue(port.Address,out var receiver))
            {
                var chunk=port.Pipe.Output();
                int count=Math.Min(chunk.Count,1+Bytes%53);
                port.Pipe.Consume(count);budget-=count;Bytes+=count;
                receiver.Pipe.Input(chunk.Array,chunk.Offset,count,payload=>
                {
                    Packets++;port.Other.Received?.Invoke(port.Address,payload);
                });
            }
            if(port.Ending && port.Pipe.Queued==0)Cut(id);
        }
    }
    public void Dispose()
    {
        Disposed=true;
        foreach(var id in new List<int>(links.Keys))Cut(id);
    }
}
