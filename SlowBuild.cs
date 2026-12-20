// Slow Build 盖房变慢 —— 城市天际线1 mod（为本机 1.21.2-f5 写，2026-12-20）
//
// 用户要求（2026-12-20 11:24）：盖房子的速度减慢 20 倍。
//
// 原版机制（反汇编核过 CommonBuildingAI.SimulationStep(ushort, ref Building, ref Frame) IL_0485–IL_04BF）：
//   施工中的楼每个模拟步 m_constructState += 1088 / GetConstructionTime()，到 255 完工；GetConstructionTime() = 0 时直接完工。
//   PrivateBuildingAI.GetConstructionTime() 返回 m_constructionTime（地图编辑器里返回 0）。
// 为什么不直接把 m_constructionTime ×20：增量是整数除法，原版 30 → 每步 36；×20 = 600 → 每步 1（实际慢 36 倍）；
//   再大超过 1088 就是 0，永远盖不完。
// 本 mod 的做法：施工中的楼每一步按 1/倍率 的几率正常推进，其余步让 GetConstructionTime() 返回一个大数（增量 = 0，原地不动）。
//   平均下来正好慢「倍率」倍，原版的完工流程一点不改。
using System;
using System.IO;
using System.Reflection;
using System.Xml.Serialization;
using CitiesHarmony.API;
using ColossalFramework;
using ColossalFramework.IO;
using ColossalFramework.Math;
using ColossalFramework.UI;
using HarmonyLib;
using ICities;
using UnityEngine;

namespace SlowBuild
{
    static class UIx
    {
        static void Split(string s, out string main, out string tip)
        {
            int i = s.IndexOf('（'); if (i < 0) i = s.IndexOf('(');
            if (i > 0) { main = s.Substring(0, i).TrimEnd(); tip = s.Substring(i).Trim('（', '）', '(', ')', ' '); } else { main = s; tip = ""; }
        }
        static void Wide(UILabel l) { if (l == null) return; l.wordWrap = false; l.autoSize = true; }
        public static object Slider(UIHelperBase g, string label, float min, float max, float step, float val, OnValueChanged cb)
        {
            string main, tip; Split(label, out main, out tip);
            string fmt = step < 0.1f ? "0.00" : step < 1f ? "0.0" : "0";
            UILabel lbl = null;
            var sl = g.AddSlider(main, min, max, step, val, v => { cb(v); if (lbl != null) lbl.text = main + "　【" + v.ToString(fmt) + "】"; }) as UISlider;
            if (sl != null)
            {
                sl.tooltip = tip.Length > 0 ? tip : main;
                lbl = sl.parent != null ? sl.parent.Find<UILabel>("Label") : null;
                if (lbl != null) { Wide(lbl); lbl.text = main + "　【" + val.ToString(fmt) + "】"; lbl.tooltip = sl.tooltip; }
            }
            return sl;
        }
        public static object Check(UIHelperBase g, string label, bool val, OnCheckChanged cb)
        {
            string main, tip; Split(label, out main, out tip);
            var c = g.AddCheckbox(main, val, cb) as UICheckBox;
            if (c != null) { if (tip.Length > 0) c.tooltip = tip; Wide(c.label); }
            return c;
        }
    }

    public class Mod : IUserMod
    {
        public string Name => "Slow Build 盖房变慢 0.1.0";
        public string Description => "住宅、商业、工业、办公楼盖得更慢（默认慢 20 倍），升级重建也算。";
        static Settings s => Settings.I;

        public void OnEnabled() { Settings.Load(); HarmonyHelper.DoOnHarmonyReady(Patcher.Apply); }
        public void OnDisabled() { if (HarmonyHelper.IsHarmonyInstalled) Patcher.Remove(); }

        public void OnSettingsUI(UIHelperBase helper)
        {
            var g = helper.AddGroup("盖房变慢（改完即时生效）");
            UIx.Check(g, "启用", s.Enabled, b => { s.Enabled = b; Settings.Save(); });
            UIx.Slider(g, "慢多少倍（1 = 原版；默认 20）", 1f, 50f, 1f, s.Factor, v => { s.Factor = v; Settings.Save(); });
            UIx.Check(g, "楼升级时的重建也变慢（原版升级会重新盖一遍）", s.Upgrades, b => { s.Upgrades = b; Settings.Save(); });
            var o = helper.AddGroup("其他");
            o.AddButton("恢复默认数值", () => { Settings.I = new Settings(); Settings.Save(); Debug.Log("[SlowBuild] 已恢复默认值，重开设置页可看到新数值"); });
            o.AddButton("把施工统计写进日志", () => Debug.Log(Patcher.Report()));
        }
    }

    public class Settings
    {
        public bool Enabled = true, Upgrades = true;
        public float Factor = 20f;
        public int SettingsVersion = 1;
        public static Settings I = new Settings();
        static string FilePath => Path.Combine(DataLocation.localApplicationData, "SlowBuild.xml");
        public static void Load()
        {
            try { if (File.Exists(FilePath)) using (var r = new StreamReader(FilePath)) I = (Settings)new XmlSerializer(typeof(Settings)).Deserialize(r); }
            catch (Exception e) { Debug.LogWarning("[SlowBuild] 读设置失败，用默认值: " + e.Message); I = new Settings(); }
        }
        public static void Save()
        {
            try { using (var w = new StreamWriter(FilePath)) new XmlSerializer(typeof(Settings)).Serialize(w, I); }
            catch (Exception e) { Debug.LogWarning("[SlowBuild] 存设置失败: " + e.Message); }
        }
    }

    static class Patcher
    {
        const string Id = "kiro.slowbuild"; static bool done;
        [ThreadStatic] static bool freeze;
        [ThreadStatic] static int depth;
        static Randomizer rnd = new Randomizer(1220);
        public static long Steps, Frozen; static DateTime nextLog = DateTime.MinValue;
        const int Huge = 1 << 20;   // 1088 / Huge = 0：这一步不推进

        public static void Apply()
        {
            if (done) return;
            int ok = 0, fail = 0;
            var h = new Harmony(Id);
            const BindingFlags DF = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic | BindingFlags.DeclaredOnly;
            try
            {
                var step = typeof(PrivateBuildingAI).GetMethod("SimulationStep", DF, null, new[] { typeof(ushort), typeof(Building).MakeByRefType(), typeof(Building.Frame).MakeByRefType() }, null);
                if (step == null) throw new Exception("找不到 PrivateBuildingAI.SimulationStep(ushort, ref Building, ref Frame)");
                h.Patch(step, new HarmonyMethod(typeof(Patcher).GetMethod(nameof(StepPrefix), BindingFlags.Static | BindingFlags.NonPublic)), null, null,
                    new HarmonyMethod(typeof(Patcher).GetMethod(nameof(StepFinalizer), BindingFlags.Static | BindingFlags.NonPublic)));
                ok++;
            }
            catch (Exception e) { fail++; Debug.LogError("[SlowBuild] 补丁失败 SimulationStep: " + e.Message); }
            // GetConstructionTime：PrivateBuildingAI 和所有自己重写了它的子类
            foreach (var t in typeof(PrivateBuildingAI).Assembly.GetTypes())
            {
                if (t != typeof(PrivateBuildingAI) && !t.IsSubclassOf(typeof(PrivateBuildingAI))) continue;
                var m = t.GetMethod("GetConstructionTime", DF, null, Type.EmptyTypes, null); if (m == null) continue;
                try { h.Patch(m, null, new HarmonyMethod(typeof(Patcher).GetMethod(nameof(TimePostfix), BindingFlags.Static | BindingFlags.NonPublic))); ok++; }
                catch (Exception e) { fail++; Debug.LogError($"[SlowBuild] 补丁失败 {t.Name}.GetConstructionTime: {e.Message}"); }
            }
            done = true;
            Debug.Log($"[SlowBuild] Patching result: {(fail == 0 ? "Success" : "Partial")}，补丁 {ok} 个，失败 {fail} 个");
        }
        public static void Remove() { if (done) { new Harmony(Id).UnpatchAll(Id); done = false; } }

        static void StepPrefix(ref Building buildingData, out bool __state)
        {
            __state = false;
            if (depth++ > 0) return;   // 子类调 base：只在最外层判一次
            __state = true; freeze = false;
            var s = Settings.I; if (!s.Enabled || s.Factor <= 1.01f) return;
            var f = buildingData.m_flags;
            bool building = (f & Building.Flags.Completed) == 0 || (s.Upgrades && (f & Building.Flags.Upgrading) != 0);
            if (!building || (f & (Building.Flags.Abandoned | Building.Flags.Collapsed | Building.Flags.Deleted)) != 0) return;
            Steps++;
            if (rnd.Int32(10000u) >= Mathf.RoundToInt(10000f / s.Factor)) { freeze = true; Frozen++; }
            if (DateTime.Now >= nextLog) { nextLog = DateTime.Now.AddMinutes(3); Debug.Log(Report()); }
        }
        static Exception StepFinalizer(Exception __exception, bool __state)
        {
            depth--; if (__state) freeze = false;
            if (__exception != null) Debug.LogError("[SlowBuild] 出错：" + __exception);
            return __exception;
        }
        static void TimePostfix(ref int __result)
        {
            if (freeze && __result > 0) __result = Huge;   // 原版返回 0（编辑器里）时不动：那是「直接完工」
        }

        public static string Report()
            => $"[SlowBuild] 施工步数 {Steps}，其中按 1/{Settings.I.Factor:0} 几率停住 {Frozen}（实际推进比例 {(Steps > 0 ? (Steps - Frozen) * 100.0 / Steps : 0):0.0}%，目标 {100.0 / Math.Max(1f, Settings.I.Factor):0.0}%）";
    }
}
