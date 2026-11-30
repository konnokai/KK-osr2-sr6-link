using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;

namespace KKOsr2Sr6Link.Wpf.Engine;

public sealed class ParsedScene
{
    public bool IsNewVersion { get; set; }
    public List<LovemakingData> Data { get; } = new();
}

/// <summary>
/// Parses the scene .txt streamed/saved by the plugin into per-pair sample sets, and derives the
/// initial 0..999 axis values for a brand-new scene. Mirrors mainwindow.cpp server_read (851-997).
///
/// Field layout per "/"-delimited data line (indices as used by the Qt code):
///   0 insert, 1 surge, 2 sway, 3 twist, 4 roll, 5 pitch, (6,7 unused), 8 bodywidth,
///   9..14  blowjob   (insert, sway, surge, twist, roll, pitch  -- note surge/sway swapped vs normal),
///   15..20 breastsex (insert, surge, sway, twist, roll, pitch),
///   21..26 handjobL  (insert, surge, sway, twist, roll, pitch),
///   27..32 handjobR  (insert, surge, sway, twist, roll, pitch),
///   33..38 thighsex, 39..44 buttsex,
///   45..50 footjobL, 51..56 footjobR, 57..62 footjobB,
///   63..68 armpitL, 69..74 armpitR.
/// Old files stop at 32; the extra modes stay empty and the app asks for a rescan.
/// The blowjob surge/sway swap is reproduced verbatim from the original.
/// </summary>
public static class SceneTxtParser
{
    public static ParsedScene Parse(string text)
    {
        var scene = new ParsedScene();
        var lines = text.Replace("\r\n", "\n").Replace("\r", "\n").Split('\n');

        bool firstLine = true;
        foreach (var line in lines)
        {
            if (firstLine)
            {
                firstLine = false;
                if (line == "New") { scene.IsNewVersion = true; continue; }
                // Old-version file: the Qt app shows a warning and does not parse motion data.
                return scene;
            }
            if (!scene.IsNewVersion) continue;
            if (line.Length == 0) continue;

            if (line.Contains("chaF_"))
            {
                scene.Data.Add(new LovemakingData { CharasName = line });
                continue;
            }
            if (scene.Data.Count == 0) continue;

            var f = line.Split('/');
            if (f.Length < 33) continue; // malformed line; skip rather than crash
            var d = scene.Data[^1];

            d.Inserts.Add(F(f[0]));
            d.Surges.Add(F(f[1]));
            d.Sways.Add(F(f[2]));
            d.Twists.Add(F(f[3]));
            d.Rolls.Add(F(f[4]));
            d.Pitchs.Add(F(f[5]));
            d.BodyWidth = F(f[8]);
            d.BlowjobInserts.Add(F(f[9]));
            d.BlowjobSways.Add(F(f[10]));
            d.BlowjobSurges.Add(F(f[11]));
            d.BlowjobTwists.Add(F(f[12]));
            d.BlowjobRolls.Add(F(f[13]));
            d.BlowjobPitchs.Add(F(f[14]));
            d.BreastsexInserts.Add(F(f[15]));
            d.BreastsexSurges.Add(F(f[16]));
            d.BreastsexSways.Add(F(f[17]));
            d.BreastsexTwists.Add(F(f[18]));
            d.BreastsexRolls.Add(F(f[19]));
            d.BreastsexPitchs.Add(F(f[20]));
            d.HandjobLInserts.Add(F(f[21]));
            d.HandjobLSurges.Add(F(f[22]));
            d.HandjobLSways.Add(F(f[23]));
            d.HandjobLTwists.Add(F(f[24]));
            d.HandjobLRolls.Add(F(f[25]));
            d.HandjobLPitchs.Add(F(f[26]));
            d.HandjobRInserts.Add(F(f[27]));
            d.HandjobRSurges.Add(F(f[28]));
            d.HandjobRSways.Add(F(f[29]));
            d.HandjobRTwists.Add(F(f[30]));
            d.HandjobRRolls.Add(F(f[31]));
            d.HandjobRPitchs.Add(F(f[32]));

            // 新模式欄位是選配；遇到短行就把整個配對的新模式清空，避免串流長度不一致
            if (d.HasExtraModes)
            {
                if (f.Length < 75)
                {
                    ClearExtraModes(d);
                    d.HasExtraModes = false;
                }
                else
                {
                    d.ThighsexInserts.Add(F(f[33]));
                    d.ThighsexSurges.Add(F(f[34]));
                    d.ThighsexSways.Add(F(f[35]));
                    d.ThighsexTwists.Add(F(f[36]));
                    d.ThighsexRolls.Add(F(f[37]));
                    d.ThighsexPitchs.Add(F(f[38]));
                    d.ButtsexInserts.Add(F(f[39]));
                    d.ButtsexSurges.Add(F(f[40]));
                    d.ButtsexSways.Add(F(f[41]));
                    d.ButtsexTwists.Add(F(f[42]));
                    d.ButtsexRolls.Add(F(f[43]));
                    d.ButtsexPitchs.Add(F(f[44]));
                    d.FootjobLInserts.Add(F(f[45]));
                    d.FootjobLSurges.Add(F(f[46]));
                    d.FootjobLSways.Add(F(f[47]));
                    d.FootjobLTwists.Add(F(f[48]));
                    d.FootjobLRolls.Add(F(f[49]));
                    d.FootjobLPitchs.Add(F(f[50]));
                    d.FootjobRInserts.Add(F(f[51]));
                    d.FootjobRSurges.Add(F(f[52]));
                    d.FootjobRSways.Add(F(f[53]));
                    d.FootjobRTwists.Add(F(f[54]));
                    d.FootjobRRolls.Add(F(f[55]));
                    d.FootjobRPitchs.Add(F(f[56]));
                    d.FootjobBInserts.Add(F(f[57]));
                    d.FootjobBSurges.Add(F(f[58]));
                    d.FootjobBSways.Add(F(f[59]));
                    d.FootjobBTwists.Add(F(f[60]));
                    d.FootjobBRolls.Add(F(f[61]));
                    d.FootjobBPitchs.Add(F(f[62]));
                    d.ArmpitLInserts.Add(F(f[63]));
                    d.ArmpitLSurges.Add(F(f[64]));
                    d.ArmpitLSways.Add(F(f[65]));
                    d.ArmpitLTwists.Add(F(f[66]));
                    d.ArmpitLRolls.Add(F(f[67]));
                    d.ArmpitLPitchs.Add(F(f[68]));
                    d.ArmpitRInserts.Add(F(f[69]));
                    d.ArmpitRSurges.Add(F(f[70]));
                    d.ArmpitRSways.Add(F(f[71]));
                    d.ArmpitRTwists.Add(F(f[72]));
                    d.ArmpitRRolls.Add(F(f[73]));
                    d.ArmpitRPitchs.Add(F(f[74]));
                }
            }
        }
        return scene;
    }

    /// <summary>
    /// Derive the initial 0..999 keyframe values for each axis from a pair's "normal"-mode samples,
    /// used only when no .sr6script exists yet (the result is saved immediately, then edited).
    ///
    /// NOTE (deliberate deviation): the original (mainwindow.cpp:977-996) divided by an
    /// *uninitialized* `bodywidth` member and appended R0 with a one-frame offset (both bugs). Here we
    /// use the parsed BodyWidth and compute each axis per-frame to the evident intent. Flagged to the
    /// user. ponytail: matches intent, not the original UB; revisit if a captured scene needs the quirk.
    /// </summary>
    public static AxisScript[] ComputeInitialAxes(LovemakingData d)
    {
        var result = new AxisScript[6];
        for (int i = 0; i < 6; i++) result[i] = new AxisScript();

        int n = d.Inserts.Count;
        if (n == 0) return result;

        float insertMax = d.Inserts.Max();
        float insertMin = d.Inserts.Min();
        float surgeOffset = d.Surges.Sum() / d.Surges.Count;
        float swayOffset = d.Sways.Sum() / d.Sways.Count;
        float bodyWidth = d.BodyWidth != 0 ? d.BodyWidth : 1f; // avoid div-by-zero (original read garbage)

        for (int i = 0; i < n; i++)
        {
            int l0;
            if (insertMin == insertMax)
                l0 = 0;
            else
                l0 = (int)((999f / (insertMin - insertMax)) * d.Inserts[i] - (999f / (insertMin - insertMax)) * insertMax);
            result[0].Values.Add(Clamp(l0));

            int l1 = 999 / 2 - (int)((d.Surges[i] - surgeOffset) * 999f / bodyWidth / 2f);
            result[1].Values.Add(Clamp(l1));

            int l2 = 999 / 2 - (int)((d.Sways[i] - swayOffset) * 999f / bodyWidth / 2f);
            result[2].Values.Add(Clamp(l2));

            int r0 = 999 / 2 + (int)(d.Twists[i] * 11.1f);
            result[3].Values.Add(Clamp(r0));

            int r1 = 999 / 2 - (int)(d.Rolls[i] * 11.1f);
            result[4].Values.Add(Clamp(r1));

            int r2 = 999 / 2 + (int)(d.Pitchs[i] * 11.1f / 2f);
            result[5].Values.Add(Clamp(r2));
        }
        return result;
    }

    private static int Clamp(int v) => v < 0 ? 0 : v > 999 ? 999 : v;

    private static void ClearExtraModes(LovemakingData d)
    {
        d.ThighsexInserts.Clear(); d.ThighsexSurges.Clear(); d.ThighsexSways.Clear();
        d.ThighsexTwists.Clear(); d.ThighsexRolls.Clear(); d.ThighsexPitchs.Clear();
        d.ButtsexInserts.Clear(); d.ButtsexSurges.Clear(); d.ButtsexSways.Clear();
        d.ButtsexTwists.Clear(); d.ButtsexRolls.Clear(); d.ButtsexPitchs.Clear();
        d.FootjobLInserts.Clear(); d.FootjobLSurges.Clear(); d.FootjobLSways.Clear();
        d.FootjobLTwists.Clear(); d.FootjobLRolls.Clear(); d.FootjobLPitchs.Clear();
        d.FootjobRInserts.Clear(); d.FootjobRSurges.Clear(); d.FootjobRSways.Clear();
        d.FootjobRTwists.Clear(); d.FootjobRRolls.Clear(); d.FootjobRPitchs.Clear();
        d.FootjobBInserts.Clear(); d.FootjobBSurges.Clear(); d.FootjobBSways.Clear();
        d.FootjobBTwists.Clear(); d.FootjobBRolls.Clear(); d.FootjobBPitchs.Clear();
        d.ArmpitLInserts.Clear(); d.ArmpitLSurges.Clear(); d.ArmpitLSways.Clear();
        d.ArmpitLTwists.Clear(); d.ArmpitLRolls.Clear(); d.ArmpitLPitchs.Clear();
        d.ArmpitRInserts.Clear(); d.ArmpitRSurges.Clear(); d.ArmpitRSways.Clear();
        d.ArmpitRTwists.Clear(); d.ArmpitRRolls.Clear(); d.ArmpitRPitchs.Clear();
    }

    private static float F(string s)
        => float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var v) ? v : 0f;
}
