using System.Collections.Generic;
using Dalamud.Configuration;

namespace FreundesLog;

public sealed class Friend
{
    public string Name { get; set; } = "";
    public string World { get; set; } = "";
    public long GameTime { get; set; }      // Zeitstempel aus dem Spiel (Unix, 0 = keiner)
    public long FirstSeen { get; set; }     // erstmals vom Plugin gesehen
    public bool Existing { get; set; }      // war schon beim ersten Einlesen in der Liste
    public string Place { get; set; } = ""; // automatisch ermittelt oder selbst eingetragen
}

// Zeitraum, in dem man sich in einem Gebiet aufgehalten hat
public sealed class Stay
{
    public ulong Character { get; set; }
    public long From { get; set; }
    public long To { get; set; }
    public string Place { get; set; } = "";
}

public sealed class Configuration : IPluginConfiguration
{
    public int Version { get; set; } = 1;
    // eigener Charakter -> (Freund -> Eintrag)
    public Dictionary<ulong, Dictionary<ulong, Friend>> Characters { get; set; } = new();
    public List<Stay> Stays { get; set; } = new();
}
