using System;
using System.Collections.Generic;
using System.Reflection;
using System.Linq;
using System.Text;
using BepInEx;
using HarmonyLib;
using UnityEngine;
using UnityEngine.UI;

public sealed class MyGOTune : MonoBehaviour
{

    static readonly Dictionary<string, float> Prices = new Dictionary<string, float>
    {
        { "AimAnon_Missile", 0.98f },
        { "ShiinaTaki_Missile", 0.089f },
        { "NagasakiSoyo_Missile", 0.527f },
    };

    static readonly Dictionary<string, float> Ranges = new Dictionary<string, float>
    {
        { "AimAnon_Missile", 55560f },
        { "ShiinaTaki_Missile", 18520f },
        { "NagasakiSoyo_Missile", 111120f },
    };

    static readonly Dictionary<string, string> MountPrefixes = new Dictionary<string, string>
    {
        { "AimAnon_Mount", "AimAnon_Missile" },
        { "ShiinaTaki_Mount", "ShiinaTaki_Missile" },
        { "NagasakiSoyo_Mount", "NagasakiSoyo_Missile" },
    };

    static readonly string[] OurNames = { "AAM-6 \"Chihaya Anon\"", "AAM-5 \"Shiina Taki\"", "AAM-7 \"Nagasaki Soyo\"" };
    static readonly string[] OurKeys = { "AimAnon_Missile", "ShiinaTaki_Missile", "NagasakiSoyo_Missile" };

    float next;
    bool applied;
    bool showPanel;
    bool showMonitor;
    int category;   // 0 all, 1 player, 2 specific
    int typeIndex;

    void Awake()
    {
        var harmony = new Harmony("com.noname.mygo.tune");
        harmony.PatchAll(typeof(MyGOTune).Assembly);
        try
        {
            Type pluginType = typeof(Plugin);
            var target = pluginType != null ? AccessTools.Method(pluginType, "PlayTestClip") : null;
            if (target != null)
            {
                harmony.Patch(target, prefix: new HarmonyMethod(typeof(MyGOTune).GetMethod("PreviewPrefix", BindingFlags.NonPublic | BindingFlags.Static)));
                Plugin.Log.LogInfo("试听按钮已拦截：同时只播一首，可暂停");
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("试听拦截失败：" + ex.Message);
        }
        Plugin.Log.LogInfo("MyGOTune 已加载（价格 / 射程 / Soyo 极速 / 监控 / 音频）");
        PreloadClips();
    }

    static readonly string[] OurClips = { "anon_01", "rikki_01", "Soyo_01", "Soyo_02", "Soyo_03" };

    void PreloadClips()
    {
        try
        {
            Type pluginType = typeof(Plugin);
            if (pluginType == null) return;
            string[] fields = { "loopClip", "rikkiClip", "soyoClip", "soyoClip2", "soyoClip3" };
            foreach (string field in fields)
            {
                object clip = pluginType.GetField(field, BindingFlags.NonPublic | BindingFlags.Static)?.GetValue(null);
                AudioClip audioClip = clip as AudioClip;
                if (audioClip != null) audioClip.LoadAudioData();
            }
            Plugin.Log.LogInfo("AAM 音效已预加载");
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("音效预加载失败：" + ex.Message);
        }
    }

    float nextMonitor;
    string monitorText = "数据监测未启用";

    private static AudioSource previewSource;

    private static void PreviewPrefix(AudioClip clip)
    {
        try
        {
            if (previewSource == null)
            {
                var host = UnityEngine.Object.FindObjectOfType<MyGOTune>();
                if (host == null) return;
                previewSource = host.gameObject.AddComponent<AudioSource>();
                previewSource.spatialBlend = 0f;
                previewSource.playOnAwake = false;
            }
            previewSource.Stop();
            previewSource.clip = clip;
            previewSource.loop = true;
            previewSource.Play();
        }
        catch { }
    }

    static UnityEngine.Font cjkFont;
    static Type tmpTextType;
    static Type tmpFontAssetType;
    static UnityEngine.Object tmpFont;
    static bool cjkFontLogged;

    static readonly Dictionary<UnityEngine.UI.Text, UnityEngine.Font> originalFonts =
        new Dictionary<UnityEngine.UI.Text, UnityEngine.Font>();

    static bool IsOurText(string text)
    {
        if (string.IsNullOrEmpty(text)) return false;
        return text.Contains("Chihaya Anon") || text.Contains("Shiina Taki") || text.Contains("Nagasaki Soyo")
            || text.Contains("武士道重工") || text.Contains("燃烧剂") || text.Contains("制导芯片");
    }

    static void EnsureCjkFonts()
    {
            if (cjkFont == null)
            {
                try
                {
                    var bundleField = typeof(Plugin).GetField("bundle", BindingFlags.NonPublic | BindingFlags.Static);
                    var bundle = bundleField != null ? bundleField.GetValue(null) as AssetBundle : null;
                    UnityEngine.Font bundledFont = null;
                    if (bundle != null)
                    {
                        bundledFont = bundle.LoadAsset<UnityEngine.Font>("simhei");
                        if (bundledFont == null)
                        {
                            var fonts = bundle.LoadAllAssets<UnityEngine.Font>();
                            if (fonts != null && fonts.Length > 0) bundledFont = fonts[0];
                        }
                    }
                    if (bundledFont != null) cjkFont = bundledFont;
                }
                catch (Exception ex)
                {
                    Plugin.Log.LogWarning("Bundle 字体加载失败：" + ex.Message);
                }
            }        try
        {
            if (cjkFont == null)
            {
                cjkFont = UnityEngine.Font.CreateDynamicFontFromOSFont(
                    new string[] { "Microsoft YaHei", "SimHei", "Noto Sans CJK SC", "Arial Unicode MS" }, 20);
            }
            if (cjkFont != null)
            {
                foreach (var t in UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Text>(true))
                {
                    if (t == null) continue;
                    bool ours = IsOurText(t.text);
                    if (ours)
                    {
                        if (t.font != cjkFont)
                        {
                            if (!originalFonts.ContainsKey(t)) originalFonts[t] = t.font;
                            t.font = cjkFont;
                        }
                    }
                    else if (originalFonts.TryGetValue(t, out var original))
                    {
                        t.font = original;
                        originalFonts.Remove(t);
                    }
                }
            }
            if (tmpTextType == null) tmpTextType = Type.GetType("TMPro.TMP_Text, Unity.TextMeshPro");
            if (tmpFontAssetType == null) tmpFontAssetType = Type.GetType("TMPro.TMP_FontAsset, Unity.TextMeshPro");
            if (tmpTextType == null || tmpFontAssetType == null) return;
            if (tmpFont == null && cjkFont != null)
            {
                var glyphEnum = Type.GetType("TMPro.GlyphRenderMode, Unity.TextMeshPro");
                var popEnum = Type.GetType("TMPro.AtlasPopulationMode, Unity.TextMeshPro");
                if (glyphEnum != null && popEnum != null)
                {
                    var m = tmpFontAssetType.GetMethod("CreateFontAsset", new Type[]
                    {
                        typeof(UnityEngine.Font), typeof(int), typeof(int), glyphEnum, typeof(int), typeof(int), popEnum, typeof(bool)
                    });
                    if (m != null)
                    {
                        object renderMode = Enum.Parse(glyphEnum, "SDFAA");
                        object popMode = Enum.Parse(popEnum, "Dynamic");
                        tmpFont = m.Invoke(null, new object[] { cjkFont, 90, 9, renderMode, 1024, 1024, popMode, true }) as UnityEngine.Object;
                    }
                }
                if (tmpFont == null)
                {
                    var m1 = tmpFontAssetType.GetMethod("CreateFontAsset", new Type[] { typeof(UnityEngine.Font) });
                    if (m1 == null)
                    {
                        Plugin.Log.LogWarning("TMP CreateFontAsset(Font) 未找到");
                    }
                    else
                    {
                        try { tmpFont = m1.Invoke(null, new object[] { cjkFont }) as UnityEngine.Object; }
                        catch (Exception ex) { Plugin.Log.LogWarning("TMP 字体创建异常：" + (ex.InnerException ?? ex).Message); }
                    }
                }
            }
            if (tmpFont != null && !cjkFontLogged)
            {
                cjkFontLogged = true;
                try
                {
                    var settingsType = Type.GetType("TMPro.TMP_Settings, Unity.TextMeshPro");
                    var defaultFont = settingsType?.GetProperty("defaultFontAsset", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
                    if (defaultFont != null)
                    {
                        var table = defaultFont.GetType().GetProperty("fallbackFontAssetTable")?.GetValue(defaultFont) as System.Collections.IList;
                        if (table != null && !table.Contains(tmpFont)) table.Add(tmpFont);
                    }
                }
                catch { }
                Plugin.Log.LogInfo("CJK 字体已应用：UI=" + (cjkFont != null ? cjkFont.name : "null") + "，TMP=" + (tmpFont != null));
            }
            if (!cjkFontLogged)
            {
                cjkFontLogged = true;
                int uiCount = UnityEngine.Object.FindObjectsOfType<UnityEngine.UI.Text>(true).Length; int tmpCount = tmpTextType != null ? UnityEngine.Object.FindObjectsOfType(tmpTextType, true).Length : 0; Plugin.Log.LogInfo("CJK 字体：UI=" + (cjkFont != null ? cjkFont.name : "null") + "，TMP=" + (tmpFont != null) + "，uiTexts=" + uiCount + "，tmpTexts=" + tmpCount);
            }
            if (tmpFont == null) return;
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("CJK 字体应用失败：" + ex.Message);
        }
    }

    void Update()
    {
        try
        {
            if (Input.GetKeyDown(KeyCode.F10)) showPanel = !showPanel;
        }
        catch { }

        if (showPanel && showMonitor && Time.time >= nextMonitor)
        {
            nextMonitor = Time.time + 0.5f;
            monitorText = BuildMonitorText();
        }


        if (Time.time < next) return;
        next = Time.time + 2f;
        Apply();
#if CJK_ZH
        EnsureCjkFonts();
#endif
    }

    float nextBoost;
    static readonly HashSet<int> boosted = new HashSet<int>();

    void BoostAudio()
    {
        try
        {
            Missile[] all = UnityEngine.Object.FindObjectsOfType<Missile>(true);
            foreach (var m in all)
            {
                if (m == null) continue;
                WeaponInfo info = Traverse.Create(m).Field("info").GetValue<WeaponInfo>();
                if (info == null || Array.IndexOf(OurNames, info.weaponName) < 0) continue;
                int id = m.GetInstanceID();
                if (boosted.Contains(id)) continue;
                AudioSource[] sources = m.GetComponentsInChildren<AudioSource>(true);
                AudioSource baseSource = null;
                foreach (var s in sources)
                {
                    if (s != null && s.clip != null && Array.IndexOf(OurClips, s.clip.name) >= 0) { baseSource = s; break; }
                }
                if (baseSource == null) continue;
                for (int i = 0; i < 2; i++)
                {
                    var extra = m.gameObject.AddComponent<AudioSource>();
                    extra.clip = baseSource.clip;
                    extra.loop = true;
                    extra.playOnAwake = false;
                    extra.spatialBlend = 1f;
                    extra.dopplerLevel = 0f;
                    extra.minDistance = 4f;
                    extra.maxDistance = 500f;
                    extra.volume = 1f;
                    extra.rolloffMode = AudioRolloffMode.Linear;
                    extra.time = baseSource.time;
                    extra.Play();
                }
                boosted.Add(id);
            }
        }
        catch { }
    }

    void Apply()
    {
        try
        {
            var encyclopedia = Encyclopedia.i ?? UnityEngine.Object.FindObjectOfType<Encyclopedia>();
            if (encyclopedia == null || encyclopedia.missiles == null) return;
            int count = 0;
            foreach (var def in encyclopedia.missiles)
            {
                if (def == null || def.jsonKey == null) continue;
                float price;
                if (!Prices.TryGetValue(def.jsonKey, out price)) continue;
                def.value = price;
                count++;
            }
            if (encyclopedia.weaponMounts != null)
            {
                foreach (var mount in encyclopedia.weaponMounts)
                {
                    if (mount == null || mount.jsonKey == null || mount.info == null) continue;
                    foreach (var kv in MountPrefixes)
                    {
                        if (!mount.jsonKey.StartsWith(kv.Key, StringComparison.Ordinal)) continue;
                        float price2;
                        if (Prices.TryGetValue(kv.Value, out price2)) mount.info.costPerRound = price2;
                        float range;
                        if (Ranges.TryGetValue(kv.Value, out range)) mount.info.targetRequirements.maxRange = range;
                    }
                }
            }
            if (count > 0 && !applied)
            {
                applied = true;
                Plugin.Log.LogInfo("AAM 价格/射程已应用");
            }
        }
        catch (Exception ex)
        {
            Plugin.Log.LogWarning("AAM 数值应用失败：" + ex.Message);
        }
    }

    // ---- easter egg switch through the main plugin's private static fields ----
    static FieldInfo EggField()
    {
        Type t = typeof(Plugin);
        return t != null ? t.GetField("soyoTriggered", BindingFlags.NonPublic | BindingFlags.Static) : null;
    }

    static bool EggOff()
    {
        FieldInfo f = EggField();
        return f != null && (bool)f.GetValue(null);
    }

    static void SetEgg(bool on)
    {
        FieldInfo f = EggField();
        if (f != null) f.SetValue(null, !on);
        FieldInfo pending = typeof(Plugin)?.GetField("soyoTriggerPending", BindingFlags.NonPublic | BindingFlags.Static);
        if (pending != null) pending.SetValue(null, false);
    }

    static Unit LocalUnit()
    {
        try
        {
            Type gm = Type.GetType("GameManager, Assembly-CSharp");
            object player = gm?.GetProperty("LocalPlayer", BindingFlags.Public | BindingFlags.Static)?.GetValue(null);
            if (player == null) return null;
            object unitId = player.GetType().GetProperty("UnitID")?.GetValue(player);
            if (unitId == null) return null;
            var method = typeof(UnitRegistry).GetMethod("TryGetUnit");
            if (method == null) return null;
            object[] args = { unitId, null };
            bool ok = (bool)method.Invoke(null, args);
            return ok ? args[1] as Unit : null;
        }
        catch { return null; }
    }

    void OnGUI()
    {
        if (!showPanel) return;
        float x = Mathf.Max(360f, Screen.width - 520f);
        GUI.Box(new Rect(x, 80f, 500f, 450f), L10n.T("AAM 监控 / 调试 (F10)", "AAM Monitor / Debug (F10)"));

        bool off = EggOff();
        if (GUI.Button(new Rect(x + 15f, 105f, 230f, 26f), L10n.T("彩蛋开关：", "Egg: ") + (off ? L10n.T("关", "Off") : L10n.T("开", "On"))))
            SetEgg(off);
        if (GUI.Button(new Rect(x + 255f, 105f, 230f, 26f), L10n.T("数据监测：", "Monitor: ") + (showMonitor ? L10n.T("开", "On") : L10n.T("关", "Off"))))
            showMonitor = !showMonitor;

        string[] cats = { L10n.T("全部导弹", "All missiles"), L10n.T("本机导弹", "Player missiles"), L10n.T("具体类型", "Specific type") };
        if (GUI.Button(new Rect(x + 15f, 137f, 230f, 26f), L10n.T("分类：", "Category: ") + cats[category]))
            category = (category + 1) % cats.Length;
        if (category == 2 && GUI.Button(new Rect(x + 255f, 137f, 230f, 26f), L10n.T("类型：", "Type: ") + OurNames[typeIndex]))
            typeIndex = (typeIndex + 1) % OurNames.Length;

        if (showMonitor)
        {
            GUI.Box(new Rect(x + 15f, 170f, 470f, 235f), "");
            GUI.Label(new Rect(x + 25f, 178f, 450f, 220f), monitorText);
        }
    }

    string BuildMonitorText()
    {
        var sb = new StringBuilder();
        Unit local = category == 1 ? LocalUnit() : null;
        Missile[] all = UnityEngine.Object.FindObjectsOfType<Missile>(true);
        int shown = 0;
        foreach (var m in all)
        {
            if (m == null || m.gameObject == null) continue;
            if (category == 1 && (local == null || m.owner != local)) continue;
            if (category == 2)
            {
                string key = m.definition != null ? m.definition.jsonKey : null;
                if (key != OurKeys[typeIndex]) continue;
            }
            if (shown >= 12) { sb.AppendLine("…"); break; }
            shown++;
            var rb = m.GetComponent<Rigidbody>();
            float kt = rb != null ? rb.velocity.magnitude * 1.94384f : 0f;
            float altFt = m.transform.position.y * 3.28084f;
            string target = L10n.T("无", "None");
            try
            {
                var t = Traverse.Create(m).Field("target").GetValue<Unit>();
                if (t != null) target = t.unitName;
            }
            catch { }
            sb.AppendLine(m.unitName + "  [" + (m.definition != null ? m.definition.jsonKey : "?") + "]");
            sb.AppendLine(L10n.T("  速度 ", "  Speed ") + kt.ToString("F0") + L10n.T("kt  高度 ", "kt  Alt ") + altFt.ToString("F0") + L10n.T("ft  目标 ", "ft  Target ") + target);
        }
        if (shown == 0) sb.AppendLine(L10n.T("暂无匹配导弹（场景内 Missile 总数 ", "No matching missiles (scene total ") + all.Length + "）");
        return sb.ToString();
    }
}

[HarmonyPatch(typeof(EncyclopediaBrowser), "DisplayUnitInfo")]
internal static class SoyoTopSpeedDisplayPatch
{
    private static void Postfix(EncyclopediaBrowser __instance, UnitDefinition definition)
    {
        try
        {
            if (definition == null || definition.jsonKey != "NagasakiSoyo_Missile") return;
            Text text = Traverse.Create(__instance).Field("topSpeed").GetValue<Text>();
            if (text != null) text.text = "2500kt";
        }
        catch
        {
        }
    }
}

[HarmonyPatch(typeof(Missile), "StartMissile")]
internal static class SoyoEnginePatch
{
    private static object cachedMotor;

    private static object Aam29Motor()
    {
        if (cachedMotor != null) return cachedMotor;
        try
        {
            var encyclopedia = Encyclopedia.i ?? UnityEngine.Object.FindObjectOfType<Encyclopedia>();
            if (encyclopedia == null || encyclopedia.missiles == null) return null;
            var def = encyclopedia.missiles.FirstOrDefault(x => x != null && x.jsonKey == "AAM2");
            if (def == null || def.unitPrefab == null) return null;
            var missile = def.unitPrefab.GetComponentInChildren<Missile>(true);
            if (missile == null) return null;
            cachedMotor = Traverse.Create(missile).Field("motor").GetValue();
        }
        catch { }
        return cachedMotor;
    }
    private static void Postfix(Missile __instance)
    {
        try
        {
            WeaponInfo info = Traverse.Create(__instance).Field("info").GetValue<WeaponInfo>();
            if (info == null || info.weaponName != "AAM-7 \"Nagasaki Soyo\"") return;
            object motor = Traverse.Create(__instance).Field("motor").GetValue();
            if (motor == null) return;
            object aam29 = Aam29Motor();
            Traverse t = Traverse.Create(motor);
            if (aam29 != null)
            {
                Traverse ta = Traverse.Create(aam29);
                t.Field("thrust").SetValue(ta.Field("thrust").GetValue<float>());
                t.Field("fuelMass").SetValue(ta.Field("fuelMass").GetValue<float>());
            }
            t.Field("delayTimer").SetValue(60f);
            t.Field("burnTime").SetValue(60f);
            t.Field("topSpeed").SetValue(1286f);
        }
        catch
        {
        }
    }
}
