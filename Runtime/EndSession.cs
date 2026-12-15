using System;
using Dalamud.Game.ClientState.Conditions;

namespace ShoutRunner.Runtime;

internal sealed class EndSession(LifestreamBridge travel, AutoRetainerBridge retainers) : IEndSession
{
    public ulong CharacterId => Plugin.PlayerState.ContentId;
    public bool Ready => Plugin.ClientState.IsLoggedIn && !TravelObservation.TeleportBusy
        && CharacterId != 0 && TravelObservation.HomeWorld.Length > 0
        && !Plugin.Condition[ConditionFlag.LoggingOut] && !travel.IsBusy() && !retainers.Busy;
    public bool AtTitle => !Plugin.ClientState.IsLoggedIn && !travel.IsBusy()
        && (retainers.Available ? retainers.CanLogin : Plugin.GameGui.GetAddonByName("_TitleMenu", 1).IsVisible);
    public bool MultiEnabled => retainers.MultiEnabled;

    public void Logout()
    {
        if (!travel.Logout()) throw new InvalidOperationException("Logout rejected");
    }

    public void EnableAuto() => AutoRetainerBridge.RunCommand("enable");
    public void EnableMulti() => retainers.EnableMulti();
    public void Relog(ulong id) => retainers.Relog(id);
}
