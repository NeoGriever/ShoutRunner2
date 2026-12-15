using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using ShoutRunner.Runtime;

namespace ShoutRunner.Windows;

public sealed partial class MainWindow
{
    private Dictionary<ulong, string> characters = new();
    private string? characterError;

    private void CommandHint(string text)
    {
        Tooltip(config.EchoPlainCommands ? "Text without / is sent as /echo."
            : "Warning: text without / goes to the active chat channel.");
        if (!config.EchoPlainCommands && !string.IsNullOrWhiteSpace(text) && !text.TrimStart().StartsWith('/'))
            ImGui.GetWindowDrawList().AddRect(ImGui.GetItemRectMin(), ImGui.GetItemRectMax(),
                ImGui.GetColorU32(new Vector4(1, .2f, .15f, 1)));
    }

    private void DrawCommandProtection()
    {
        const string popup = "Disable /echo protection?";
        var protect = config.EchoPlainCommands;
        if (ImGui.Checkbox("Use /echo for commands without / (all presets)", ref protect))
        {
            if (protect) { config.EchoPlainCommands = true; config.Save(); }
            else ImGui.OpenPopup(popup);
        }
        if (!config.EchoPlainCommands)
            ImGui.TextColored(new Vector4(1, .5f, .3f, 1), "Plain commands can be visible to other players.");
        if (!ImGui.BeginPopupModal(popup)) return;
        ImGui.TextUnformatted("Plain text in Cmd nodes and end routines will go to the active chat channel.");
        ImGui.TextUnformatted("Other players may see it, including in /say. Disable protection for all presets?");
        if (ImGui.Button("No")) ImGui.CloseCurrentPopup();
        ImGui.SetItemDefaultFocus();
        ImGui.SameLine();
        if (ImGui.Button("Yes"))
        {
            config.EchoPlainCommands = false;
            config.Save();
            ImGui.CloseCurrentPopup();
        }
        ImGui.EndPopup();
    }

    private void DrawCharacter(RouteNode step)
    {
        ImGui.SetNextItemWidth(280);
        if (!ImGui.BeginCombo("##character", step.CharacterId == 0 ? "Choose character..." : step.Character)) return;
        if (ImGui.IsWindowAppearing())
        {
            characters.Clear();
            characterError = null;
            try { characters = executor.Retainers.Characters(); }
            catch (Exception ex) { characterError = "AutoRetainer unavailable"; Plugin.Log.Warning(ex, characterError); }
        }
        if (characters.Count == 0) ImGui.TextDisabled(characterError ?? "No registered characters");
        foreach (var (id, name) in characters.OrderBy(pair => pair.Value))
        {
            if (!ImGui.Selectable($"{name}##{id}", step.CharacterId == id)) continue;
            step.CharacterId = id;
            step.Character = name;
            config.Save();
        }
        ImGui.EndCombo();
    }
}
