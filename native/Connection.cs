using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Controls;
using System.Windows.Input;

// A receiver can remain present while the mouse is on another transport.
// Keep the HID collections and reports of each PID together.
internal sealed class MouseLink : IDisposable
{
    internal int Id;
    internal string[] Paths;
    internal MouseHid Client;
    internal DeviceStatus Status;
    internal string Problem;
    DateTime nextAttempt;
    bool disposed;
    internal ConnectionKind Kind
    {
        get {
            return DeviceStatus.Connection(Id);
        }
    }
    internal bool Linked
    {
        get {
            return Status != null && Status.Linked;
        }
    }
    internal bool Pending
    {
        get {
            return Status == null && Problem == null;
        }
    }
    internal bool Writable;
    internal static MouseLink Active(IEnumerable<MouseLink> links)
    {
        var up = links.Where(x => x.Linked).Take(2).ToArray();
        return up.Length == 1 ? up[0] : null;
    }

    internal async Task Refresh()
    {
        if (disposed || DateTime.UtcNow < nextAttempt)
            return;
        try
        {
            if (Client == null)
            {
                var candidate = new MouseHid();
                try
                {
                    var status = await Task.Run(() => candidate.Connect(Id, Paths));
                    if (disposed)
                        return;
                    Client = candidate;
                    Status = status;
                }
                finally
                {
                    if (Client != candidate)
                        candidate.Dispose();
                }
            }
            else
                Status = Client.Status();
            Writable = Client.Writable;
            Problem = null;
        }
        catch (Exception ex)
        {
            if (Client != null)
                Client.Dispose();
            Client = null;
            Writable = false;
            Status = null;
            Problem = ex.Message;
            nextAttempt = DateTime.UtcNow.AddSeconds(6);
        }
    }

    public void Dispose()
    {
        disposed = true;
        if (Client != null)
            Client.Dispose();
        Client = null;
        Writable = false;
        Status = null;
    }
}

internal partial class Editor
{
    readonly List<MouseLink> links = new List<MouseLink>();
    string diagnostic, lastConnection = "|";
    bool closed;
    MouseLink activeLink
    {
        get {
            return MouseLink.Active(links);
        }
    }
    DeviceStatus device
    {
        get {
            var active = activeLink;
            return active == null ? null : active.Status;
        }
    }
    bool CanWrite
    {
        get {
            var active = activeLink;
            return active != null && active.Status.Ready && active.Writable && !links.Any(x => x.Pending);
        }
    }

    internal void SyncPaths(List<string> paths)
    {
        var groups = paths.Distinct()
                         .OrderBy(p => p, StringComparer.Ordinal)
                         .GroupBy(MouseHid.PathId)
                         .Where(g => g.Key != 0)
                         .ToDictionary(g => g.Key, g => g.ToArray());
        if (groups.Count == links.Count &&
            links.All(x => groups.ContainsKey(x.Id) && x.Paths.SequenceEqual(groups[x.Id])))
            return;
        // A receiver that stays plugged in may still have an old "linked"
        // report. Recheck it alongside a newly discovered cable or BT channel.
        foreach (var link in links)
            link.Dispose();
        links.Clear();
        foreach (var group in groups)
            links.Add(new MouseLink { Id = group.Key, Paths = group.Value });
    }

    // Do not rebuild a page for unchanged samples, or interrupt a text edit.
    string ConnectionSignature()
    {
        return diagnostic + "|" +
               string.Join("|", links.Select(link =>
                                             {
                                                 var d = link.Status;
                                                 return link.Id + ":" + link.Problem + ":" +
                                                        (d == null ? ""
                                                                   : string.Join("/", d.Linked, d.Sensor, d.Level,
                                                                                 d.Rate, d.Power, d.Effect, d.MaxRate,
                                                                                 d.Version, link.Writable));
                                             }));
    }
    void RefreshConnectionUi()
    {
        if (closed || busy || recording || listening || Keyboard.FocusedElement is TextBox || !IsEnabled)
            return;
        var current = ConnectionSignature();
        if (current == lastConnection)
            return;
        lastConnection = current;
        Draw();
    }
    async void Poll()
    {
        if (closed || busy || loading || recording || listening)
            return;
        loading = true;
        try
        {
            List<string> paths;
            try
            {
                paths = await Task.Run(() => MouseHid.Paths());
                diagnostic = null;
            }
            catch (Exception ex)
            {
                paths = new List<string>();
                diagnostic = ex.Message;
            }
            if (closed || busy)
                return;
            SyncPaths(paths);
            var tasks = links.Select(link => link.Refresh()).ToArray();
            RefreshConnectionUi();
            await Task.WhenAll(tasks);
            RefreshConnectionUi();
        }
        finally
        {
            loading = false;
        }
    }

    // Revalidate the confirmed destination after the modal confirmation. An
    // unplug/replug or a second active device must not silently redirect a write.
    DeviceStatus VerifyConnection(MouseLink confirmed, MouseHid bridge)
    {
        Store.Require(confirmed != null && confirmed == activeLink && CanWrite && bridge != null && bridge.Writable &&
                          confirmed.Client == bridge,
                      L.T("Подключение изменилось. Проверьте его в разделе «Устройство» и повторите запись."));
        var live = bridge.Status();
        Store.Require(
            live.Id == confirmed.Id && live.Ready &&
                links.All(x => x == confirmed || (x.Client == null ? x.Problem != null : !x.Client.Status().Linked)),
            L.T("Нет однозначной связи с выбранной мышью. Проверьте подключение."));
        return live;
    }
}
