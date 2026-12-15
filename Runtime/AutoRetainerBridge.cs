using System;
using System.Collections.Generic;
using System.Linq;
using Dalamud.Plugin;
using Dalamud.Plugin.Ipc;

namespace ShoutRunner.Runtime;

public sealed class AutoRetainerBridge(IDalamudPluginInterface pi)
{
    // Dalamud converts the provider's offline data into this small local DTO.
    private sealed class CharacterData
    {
        public string Name { get; set; } = "";
        public string World { get; set; } = "";
    }

    private readonly ICallGateSubscriber<List<ulong>> ids = pi.GetIpcSubscriber<List<ulong>>("AutoRetainer.GetRegisteredCIDs");
    private readonly ICallGateSubscriber<ulong, CharacterData> data = pi.GetIpcSubscriber<ulong, CharacterData>("AutoRetainer.GetOfflineCharacterData");
    private readonly ICallGateSubscriber<bool> busy = pi.GetIpcSubscriber<bool>("AutoRetainer.PluginState.IsBusy");
    private readonly ICallGateSubscriber<bool> multi = pi.GetIpcSubscriber<bool>("AutoRetainer.GetMultiModeEnabled");
    private readonly ICallGateSubscriber<object> enable = pi.GetIpcSubscriber<object>("AutoRetainer.PluginState.EnableMultiMode");
    private readonly ICallGateSubscriber<string, bool> relog = pi.GetIpcSubscriber<string, bool>("AutoRetainer.PluginState.Relog");
    private readonly ICallGateSubscriber<bool> canLogin = pi.GetIpcSubscriber<bool>("AutoRetainer.PluginState.CanAutoLogin");

    public bool Available => pi.InstalledPlugins.Any(p => p.InternalName == "AutoRetainer" && p.IsLoaded);
    public bool Busy => busy.HasFunction && busy.InvokeFunc();
    public bool MultiEnabled => multi.InvokeFunc();
    public bool CanLogin => canLogin.HasFunction && canLogin.InvokeFunc();

    public Dictionary<ulong, string> Characters()
    {
        var result = new Dictionary<ulong, string>();
        foreach (var id in ids.InvokeFunc().Distinct())
        {
            var entry = data.InvokeFunc(id);
            if (id != 0 && entry != null && !string.IsNullOrWhiteSpace(entry.Name) && !string.IsNullOrWhiteSpace(entry.World))
                result[id] = $"{entry.Name}@{entry.World}";
        }
        return result;
    }

    public void EnableMulti()
    {
        if (enable.HasAction) enable.InvokeAction();
        else RunCommand("multi enable");
    }

    public static void RunCommand(string arguments)
    {
        if (!Plugin.CommandManager.ProcessCommand("/autoretainer " + arguments))
            throw new InvalidOperationException("AutoRetainer command unavailable");
    }

    public void Relog(ulong id)
    {
        if (!Characters().TryGetValue(id, out var name))
            throw new InvalidOperationException("Character no longer registered in AutoRetainer");
        // PluginState.Relog requires the title screen. In game the command supports a direct switch.
        // Its IPC return value varies by version. The runner verifies the actual content ID.
        if (!Plugin.ClientState.IsLoggedIn && relog.HasFunction) relog.InvokeFunc(name);
        else RunCommand("relog " + name);
    }
}
