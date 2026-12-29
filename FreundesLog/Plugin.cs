using System;
using System.Collections.Generic;
using System.Linq;
using System.Numerics;
using Dalamud.Bindings.ImGui;
using Dalamud.Game.Command;
using Dalamud.IoC;
using Dalamud.Plugin;
using Dalamud.Plugin.Services;
using FFXIVClientStructs.FFXIV.Client.UI.Info;
using Lumina.Excel.Sheets;

namespace FreundesLog;

public sealed class Plugin : IDalamudPlugin
{
    [PluginService] internal static IDalamudPluginInterface PluginInterface { get; private set; } = null!;
    [PluginService] internal static ICommandManager Commands { get; private set; } = null!;
    [PluginService] internal static IClientState ClientState { get; private set; } = null!;
    [PluginService] internal static IPlayerState PlayerState { get; private set; } = null!;
    [PluginService] internal static IDataManager Data { get; private set; } = null!;
    [PluginService] internal static IFramework Framework { get; private set; } = null!;
    [PluginService] internal static IPluginLog Log { get; private set; } = null!;

    private const string Command = "/freundeslog";
    private const long MaxStayAge = 60 * 24 * 3600; // Gebietsverlauf: 60 Tage

    private readonly Configuration config;
    private DateTime nextTick = DateTime.MinValue;
    private DateTime nextSave = DateTime.MinValue;
    private bool open;
    private bool dirty;
    private string search = "";

    public Plugin()
    {
        config = PluginInterface.GetPluginConfig() as Configuration ?? new Configuration();
        Commands.AddHandler(Command, new CommandInfo((_, _) => open = !open)
        {
            HelpMessage = "Zeigt, wann und wo du Freunde hinzugefügt hast."
        });
        Framework.Update += OnUpdate;
        PluginInterface.UiBuilder.Draw += Draw;
        PluginInterface.UiBuilder.OpenMainUi += OpenUi;
    }

    public void Dispose()
    {
        Framework.Update -= OnUpdate;
        PluginInterface.UiBuilder.Draw -= Draw;
        PluginInterface.UiBuilder.OpenMainUi -= OpenUi;
        Commands.RemoveHandler(Command);
        Save();
    }

    private void OpenUi() => open = true;

    private void Save()
    {
        PluginInterface.SavePluginConfig(config);
        dirty = false;
        nextSave = DateTime.UtcNow.AddMinutes(1);
    }

    private void OnUpdate(IFramework framework)
    {
        if (DateTime.UtcNow < nextTick) return;
        nextTick = DateTime.UtcNow.AddSeconds(2);
        if (!ClientState.IsLoggedIn || PlayerState.ContentId == 0) return;

        try
        {
            TrackPlace();
            ReadFriends();
            if (dirty && DateTime.UtcNow >= nextSave) Save();
        }
        catch (Exception ex)
        {
            Log.Error(ex, "Fehler beim Einlesen");
            nextTick = DateTime.UtcNow.AddSeconds(30);
        }
    }

    private void TrackPlace()
    {
        if (!Data.GetExcelSheet<TerritoryType>().TryGetRow(ClientState.TerritoryType, out var territory)) return;
        var place = territory.PlaceName.ValueNullable?.Name.ExtractText() ?? "";
        if (place.Length == 0) return;

        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var me = PlayerState.ContentId;
        var last = config.Stays.LastOrDefault();
        if (last != null && last.Character == me && last.Place == place && now - last.To < 30)
            last.To = now;
        else
            config.Stays.Add(new Stay { Character = me, From = now, To = now, Place = place });

        config.Stays.RemoveAll(s => now - s.To > MaxStayAge);
        dirty = true;
    }

    private unsafe void ReadFriends()
    {
        var proxy = InfoProxyFriendList.Instance();
        if (proxy == null) return;

        // Ist erst gefüllt, nachdem das Spiel die Liste vom Server geholt hat
        var entries = proxy->CharDataSpan;
        if (entries.Length is 0 or > 200) return;

        var me = PlayerState.ContentId;
        var firstImport = !config.Characters.TryGetValue(me, out var friends);
        friends ??= new Dictionary<ulong, Friend>();
        var now = DateTimeOffset.UtcNow.ToUnixTimeSeconds();
        var worlds = Data.GetExcelSheet<World>();
        var times = proxy->TimeStamps;

        foreach (ref readonly var entry in entries)
        {
            if (entry.ContentId == 0 || entry.WaitingForFriendListApproval) continue;
            var name = entry.NameString;
            if (name.Length == 0) continue;

            long gameTime = entry.Sort < times.Length ? times[entry.Sort] : 0;
            // Unplausible Werte (vor 2013 oder in der Zukunft) verwerfen
            if (gameTime < 1_356_998_400 || gameTime > now + 300) gameTime = 0;

            if (!friends.TryGetValue(entry.ContentId, out var friend))
            {
                friend = new Friend { FirstSeen = now, Existing = firstImport };
                friend.Place = PlaceAt(me, gameTime);
                friends[entry.ContentId] = friend;
                dirty = true;
            }

            var world = worlds.TryGetRow(entry.HomeWorld, out var row) ? row.Name.ExtractText() : "?";
            if (friend.Name != name || friend.World != world || (gameTime != 0 && friend.GameTime != gameTime))
            {
                friend.Name = name;
                friend.World = world;
                if (gameTime != 0) friend.GameTime = gameTime;
                dirty = true;
            }
        }

        if (firstImport && friends.Count > 0)
        {
            config.Characters[me] = friends;
            dirty = true;
        }
    }

    // Wo war ich zum Zeitpunkt t? Leer, wenn das Plugin das nicht mitbekommen hat.
    private string PlaceAt(ulong me, long t)
    {
        if (t == 0) return "";
        var stay = config.Stays.LastOrDefault(s => s.Character == me && t >= s.From - 15 && t <= s.To + 15);
        return stay?.Place ?? "";
    }

    private static string Format(long unix) =>
        DateTimeOffset.FromUnixTimeSeconds(unix).ToLocalTime().ToString("dd.MM.yyyy HH:mm");

    private void Draw()
    {
        if (!open) return;
        ImGui.SetNextWindowSize(new Vector2(750, 450), ImGuiCond.FirstUseEver);
        if (ImGui.Begin("FreundesLog###freundeslog", ref open))
        {
            if (!config.Characters.TryGetValue(PlayerState.ContentId, out var friends))
            {
                ImGui.TextUnformatted("Noch keine Daten. Bitte einmal die Freundesliste im Spiel öffnen.");
            }
            else
            {
                ImGui.InputText("Suche", ref search, 40);
                const ImGuiTableFlags flags = ImGuiTableFlags.Borders | ImGuiTableFlags.RowBg |
                                              ImGuiTableFlags.Resizable | ImGuiTableFlags.ScrollY;
                if (ImGui.BeginTable("freunde", 4, flags))
                {
                    ImGui.TableSetupScrollFreeze(0, 1);
                    ImGui.TableSetupColumn("Name");
                    ImGui.TableSetupColumn("Welt");
                    ImGui.TableSetupColumn("Hinzugefügt");
                    ImGui.TableSetupColumn("Ort (editierbar)");
                    ImGui.TableHeadersRow();

                    var rows = friends
                        .Where(p => p.Value.Name.Contains(search, StringComparison.OrdinalIgnoreCase))
                        .OrderByDescending(p => p.Value.GameTime);

                    foreach (var (id, f) in rows)
                    {
                        ImGui.TableNextRow();
                        ImGui.TableNextColumn();
                        ImGui.TextUnformatted(f.Name);
                        ImGui.TableNextColumn();
                        ImGui.TextUnformatted(f.World);
                        ImGui.TableNextColumn();
                        var date = f.GameTime != 0 ? Format(f.GameTime)
                            : f.Existing ? "unbekannt"
                            : $"bemerkt {Format(f.FirstSeen)}";
                        ImGui.TextUnformatted(date);
                        ImGui.TableNextColumn();
                        ImGui.SetNextItemWidth(-1);
                        var place = f.Place;
                        if (ImGui.InputText($"##ort{id}", ref place, 100))
                        {
                            f.Place = place;
                            dirty = true;
                        }
                    }
                    ImGui.EndTable();
                }
            }
        }
        ImGui.End();
    }
}
