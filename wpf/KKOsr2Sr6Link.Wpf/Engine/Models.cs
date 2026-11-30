using System.Collections.Generic;
using System.Linq;

namespace KKOsr2Sr6Link.Wpf.Engine;

/// <summary>One timeline segment: start frame, mode, and "girl-boy" character pair.</summary>
public sealed class ScenePart
{
    public int Part { get; set; }
    public string LovemakingMode { get; set; } = "normal";
    public string Charas { get; set; } = "";
    public bool RawResolved { get; set; } = true;
}

public enum SceneActionSource
{
    None,
    SceneLocal,
    SharedProfile,
}

/// <summary>One complete six-axis action set and its scene-part configuration.</summary>
public sealed class SceneActionSet
{
    public AxisScript[] Axes { get; }
    public List<ScenePart> Parts { get; }

    public SceneActionSet(AxisScript[] axes, IEnumerable<ScenePart> parts)
    {
        Axes = axes;
        Parts = parts.ToList();
    }
}

/// <summary>
/// Raw per-character-pair sample sets captured by the plugin, one entry per "chaF…-chaM…"
/// block in the scene .txt. Twelve modes (default + blowjob/breastsex/handjobL/handjobR +
/// thighsex/buttsex/footjobL/footjobR/footjobB/armpitL/armpitR), each with six float axis
/// streams. The plugin's `Action_data` is the source of truth; the first five modes match
/// `Lovemaking_data` in mainwindow.h.
/// </summary>
public sealed class LovemakingData
{
    public string CharasName { get; set; } = "";
    public float BodyWidth { get; set; }

    public List<float> Inserts { get; } = new();
    public List<float> Surges { get; } = new();
    public List<float> Sways { get; } = new();
    public List<float> Twists { get; } = new();
    public List<float> Rolls { get; } = new();
    public List<float> Pitchs { get; } = new();

    public List<float> BlowjobInserts { get; } = new();
    public List<float> BlowjobSurges { get; } = new();
    public List<float> BlowjobSways { get; } = new();
    public List<float> BlowjobTwists { get; } = new();
    public List<float> BlowjobRolls { get; } = new();
    public List<float> BlowjobPitchs { get; } = new();

    public List<float> BreastsexInserts { get; } = new();
    public List<float> BreastsexSurges { get; } = new();
    public List<float> BreastsexSways { get; } = new();
    public List<float> BreastsexTwists { get; } = new();
    public List<float> BreastsexRolls { get; } = new();
    public List<float> BreastsexPitchs { get; } = new();

    public List<float> HandjobLInserts { get; } = new();
    public List<float> HandjobLSurges { get; } = new();
    public List<float> HandjobLSways { get; } = new();
    public List<float> HandjobLTwists { get; } = new();
    public List<float> HandjobLRolls { get; } = new();
    public List<float> HandjobLPitchs { get; } = new();

    public List<float> HandjobRInserts { get; } = new();
    public List<float> HandjobRSurges { get; } = new();
    public List<float> HandjobRSways { get; } = new();
    public List<float> HandjobRTwists { get; } = new();
    public List<float> HandjobRRolls { get; } = new();
    public List<float> HandjobRPitchs { get; } = new();

    public List<float> ThighsexInserts { get; } = new();
    public List<float> ThighsexSurges { get; } = new();
    public List<float> ThighsexSways { get; } = new();
    public List<float> ThighsexTwists { get; } = new();
    public List<float> ThighsexRolls { get; } = new();
    public List<float> ThighsexPitchs { get; } = new();

    public List<float> ButtsexInserts { get; } = new();
    public List<float> ButtsexSurges { get; } = new();
    public List<float> ButtsexSways { get; } = new();
    public List<float> ButtsexTwists { get; } = new();
    public List<float> ButtsexRolls { get; } = new();
    public List<float> ButtsexPitchs { get; } = new();

    public List<float> FootjobLInserts { get; } = new();
    public List<float> FootjobLSurges { get; } = new();
    public List<float> FootjobLSways { get; } = new();
    public List<float> FootjobLTwists { get; } = new();
    public List<float> FootjobLRolls { get; } = new();
    public List<float> FootjobLPitchs { get; } = new();

    public List<float> FootjobRInserts { get; } = new();
    public List<float> FootjobRSurges { get; } = new();
    public List<float> FootjobRSways { get; } = new();
    public List<float> FootjobRTwists { get; } = new();
    public List<float> FootjobRRolls { get; } = new();
    public List<float> FootjobRPitchs { get; } = new();

    public List<float> FootjobBInserts { get; } = new();
    public List<float> FootjobBSurges { get; } = new();
    public List<float> FootjobBSways { get; } = new();
    public List<float> FootjobBTwists { get; } = new();
    public List<float> FootjobBRolls { get; } = new();
    public List<float> FootjobBPitchs { get; } = new();

    public List<float> ArmpitLInserts { get; } = new();
    public List<float> ArmpitLSurges { get; } = new();
    public List<float> ArmpitLSways { get; } = new();
    public List<float> ArmpitLTwists { get; } = new();
    public List<float> ArmpitLRolls { get; } = new();
    public List<float> ArmpitLPitchs { get; } = new();

    public List<float> ArmpitRInserts { get; } = new();
    public List<float> ArmpitRSurges { get; } = new();
    public List<float> ArmpitRSways { get; } = new();
    public List<float> ArmpitRTwists { get; } = new();
    public List<float> ArmpitRRolls { get; } = new();
    public List<float> ArmpitRPitchs { get; } = new();

    // 舊版 .txt 沒有新模式欄位；parser 一旦遇到短行就把整組新模式清空
    public bool HasExtraModes { get; set; } = true;
}

/// <summary>
/// A saved per-axis script: 0..999 keyframe values (-1 = no sample) plus the axis range.
/// Mirrors one .sr6script file (config_Lx in the Qt app).
/// </summary>
public sealed class AxisScript
{
    public List<int> Values { get; set; } = new();
    public int MaxValue { get; set; } = 999;
    public int MinValue { get; set; } = 0;
}
