using System;
using System.Linq;
using System.Numerics;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace ShoutRunner.Runtime;

public sealed class LifestreamBridge(IDalamudPluginInterface pi)
{
    private readonly ICallGateSubscriber<bool> busy = pi.GetIpcSubscriber<bool>("Lifestream.IsBusy");
    private readonly ICallGateSubscriber<string, bool> change = pi.GetIpcSubscriber<string, bool>("Lifestream.ChangeWorld");
    private readonly ICallGateSubscriber<object> abort = pi.GetIpcSubscriber<object>("Lifestream.Abort");
    public static readonly (string Key, string Label)[] Destinations =
    [
        ("", "Home world"), ("inn", "Go to Inn"), ("hinn", "Go to Inn on home world"),
        ("gc", "Go to GC"), ("gcc", "Go to GC chest"), ("hc", "Go to GC on home world"),
        ("mb", "Go to market board"), ("home", "Go to private house"), ("fc", "Go to FC estate"),
        ("ws", "Go to workshop"), ("apt", "Go to apartment"), ("shared", "Go to shared estate"),
        ("island", "Go to Island Sanctuary"),
    ];
    private readonly ICallGateSubscriber<string, object> execute = pi.GetIpcSubscriber<string, object>("Lifestream.ExecuteCommand");
    private readonly ICallGateSubscriber<int?, object> inn = pi.GetIpcSubscriber<int?, object>("Lifestream.EnqueueLocalInnShortcut");
    private readonly ICallGateSubscriber<int?, object> homeInn = pi.GetIpcSubscriber<int?, object>("Lifestream.EnqueueInnShortcut");
    public bool Shortcut(string key)
    {
        if (key.Length == 0 || !Destinations.Any(d => d.Key == key)) return false;
        try
        {
            if (key == "inn" && inn.HasAction) inn.InvokeAction(null);
            else if (key == "hinn" && homeInn.HasAction) homeInn.InvokeAction(null);
            else if (execute.HasAction) execute.InvokeAction(key);
            else return Plugin.CommandManager.ProcessCommand("/li " + key);
            return true;
        }
        catch (Exception ex) { Plugin.Log.Warning(ex, $"Lifestream shortcut {key} failed"); return false; }
    }

    private readonly ICallGateSubscriber<int> logout = pi.GetIpcSubscriber<int>("Lifestream.Logout");
    private readonly ICallGateSubscriber<string, bool> sameDc = pi.GetIpcSubscriber<string, bool>("Lifestream.CanVisitSameDC");
    private readonly ICallGateSubscriber<string, bool> crossDc = pi.GetIpcSubscriber<string, bool>("Lifestream.CanVisitCrossDC");
    private readonly ICallGateSubscriber<uint, byte, bool> teleport = pi.GetIpcSubscriber<uint, byte, bool>("Lifestream.Teleport");
    public bool Available => pi.InstalledPlugins.Any(p => p.InternalName.Equals("Lifestream", StringComparison.OrdinalIgnoreCase) && p.IsLoaded);
    // Lifestream returns ECommons.ErrorCode.Success (0) when logout was queued.
    public bool Logout() => Available && logout.HasFunction ? logout.InvokeFunc() == 0 : Plugin.SendChatCommand("/logout");
    public bool IsBusy()
    {
        try { return Available && busy.InvokeFunc(); }
        catch (Exception ex) { Plugin.Log.Warning($"Lifestream.IsBusy: {ex.Message}"); return false; }
    }
    public bool CanVisit(string world)
    {
        try { return Available && (sameDc.InvokeFunc(world) || crossDc.InvokeFunc(world)); }
        catch { return false; }
    }
    public bool ChangeWorld(string world)
    {
        try { return Available && change.InvokeFunc(world); }
        catch (Exception ex) { Plugin.Log.Warning($"Lifestream.ChangeWorld: {ex.Message}"); return false; }
    }
    public void Abort()
    {
        try { if (Available) abort.InvokeAction(); }
        catch (Exception ex) { Plugin.Log.Warning($"Lifestream.Abort: {ex.Message}"); }
    }
    public bool Teleport(uint aetheryte, byte subIndex)
    {
        try { return Available && teleport.InvokeFunc(aetheryte, subIndex); }
        catch (Exception ex) { Plugin.Log.Warning($"Lifestream.Teleport: {ex.Message}"); return false; }
    }
}

public sealed class NavmeshBridge(IDalamudPluginInterface pi)
{
    private readonly ICallGateSubscriber<bool> ready = pi.GetIpcSubscriber<bool>("vnavmesh.Nav.IsReady");
    private readonly ICallGateSubscriber<bool> moving = pi.GetIpcSubscriber<bool>("vnavmesh.Path.IsRunning");
    private readonly ICallGateSubscriber<bool> finding = pi.GetIpcSubscriber<bool>("vnavmesh.SimpleMove.PathfindInProgress");
    private readonly ICallGateSubscriber<Vector3, bool, bool> move = pi.GetIpcSubscriber<Vector3, bool, bool>("vnavmesh.SimpleMove.PathfindAndMoveTo");
    private readonly ICallGateSubscriber<object> stop = pi.GetIpcSubscriber<object>("vnavmesh.Path.Stop");
    public bool Available => pi.InstalledPlugins.Any(p => p.InternalName.Equals("vnavmesh", StringComparison.OrdinalIgnoreCase) && p.IsLoaded);
    public bool IsReady() { try { return Available && ready.InvokeFunc(); } catch { return false; } }
    public bool IsMoving() { try { return Available && moving.InvokeFunc(); } catch { return false; } }
    public bool IsFinding() { try { return Available && finding.InvokeFunc(); } catch { return false; } }
    public bool Move(Vector3 destination) { try { return IsReady() && move.InvokeFunc(destination, false); } catch { return false; } }
    public void Stop() { try { if (Available) stop.InvokeAction(); } catch { } }
}
