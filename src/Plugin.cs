using System;
using System.Collections;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using System.Runtime.Versioning;
using BepInEx;
using BepInEx.Logging;
using HarmonyLib;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static class AIMAnonRegistrar
{
	private class MissileSpec
	{
		public string BaseKey;

		public string BaseToken;

		public string Display;

		public string MissileKey;

		public string MountKey;

		public string Description;

		public MissileDefinition Definition;

		public WeaponMount Mount;

		public readonly Dictionary<string, WeaponMount> Mounts = new Dictionary<string, WeaponMount>();
	}

	private static readonly MissileSpec[] Specs = new MissileSpec[3]
	{
		new MissileSpec
		{
			BaseKey = "AAM2",
			BaseToken = "AAM-29",
			Display = "AAM-6 \"Chihaya Anon\"",
			MissileKey = "AimAnon_Missile",
			MountKey = "AimAnon_Mount",
			Description = "AAM-6 \"Chihaya Anon\"是由 Bushirode Heavy Industries（武士道重工）设计并生产的一款中程主动雷达制导空对空导弹，其配备了SC-01雷达（SugarCry-01）会在发射后发出奇怪的声音。"
		},
		new MissileSpec
		{
			BaseKey = "AAM1",
			BaseToken = "MMR-S3",
			Display = "AAM-5 \"Shiina Taki\"",
			MissileKey = "ShiinaTaki_Missile",
			MountKey = "ShiinaTaki_Mount",
			Description = "IRM-5“Shiina Taki”是由Bushirode Heavy Industries（武士道重工）设计并生产的一款中程红外制导空对空导弹，性能媲美IRM-S3。"
		},
		new MissileSpec
		{
			BaseKey = "AAM4",
			BaseToken = "AAM-36",
			Display = "AAM-7 \"Nagasaki Soyo\"",
			MissileKey = "NagasakiSoyo_Missile",
			MountKey = "NagasakiSoyo_Mount",
			Description = "AAM-7 \"Nagasaki Soyo\"是由 Bushirode Heavy Industries（武士道重工）设计并生产的一款主动雷达制导的超视距空对空导弹，得益于其采用了AS（AnonSoyo）燃烧剂使得射程大副增长，但其搭载的NGS-01（Nagasaki）制导芯片可能会发生意外故障。"
		}
	};

	private static Plugin host;

	private static bool initialized;

	private static bool loopStarted;

	private static bool injectionLogged;

	internal static void Begin(Plugin plugin)
	{
		host = plugin;
		SceneManager.sceneLoaded += OnSceneLoaded;
		StartRegistrationLoop();
	}

	private static void OnSceneLoaded(Scene scene, LoadSceneMode mode)
	{
		loopStarted = false;
		injectionLogged = false;
		StartRegistrationLoop();
	}

	private static void StartRegistrationLoop()
	{
		if (!(host == null) && !loopStarted)
		{
			loopStarted = true;
			host.StartCoroutine(RegisterLoop());
		}
	}

	private static IEnumerator RegisterLoop()
	{
		for (int attempt = 0; attempt < 180; attempt++)
		{
			Encyclopedia encyclopedia = FindEncyclopedia();
			if (encyclopedia != null && TryInitialize(encyclopedia))
			{
				EnsureRegistered(encyclopedia);
				int num = InjectHardpoints(encyclopedia);
				if (num > 0 && !injectionLogged)
				{
					Plugin.Log.LogInfo("AAM 系列已加入 " + num + " 个可用挂点");
					injectionLogged = true;
				}
			}
			yield return new WaitForSeconds(2f);
		}
		loopStarted = false;
	}

	private static Encyclopedia FindEncyclopedia()
	{
		try
		{
			if (Encyclopedia.i != null)
			{
				return Encyclopedia.i;
			}
		}
		catch
		{
		}
		return UnityEngine.Object.FindObjectOfType<Encyclopedia>();
	}

	private static bool TryInitialize(Encyclopedia encyclopedia)
	{
		if (initialized)
		{
			return true;
		}
		if (encyclopedia.missiles == null || encyclopedia.weaponMounts == null)
		{
			return false;
		}
		int num = 0;
		MissileSpec[] specs = Specs;
		foreach (MissileSpec spec in specs)
		{
			if (spec.Definition != null)
			{
				num++;
				continue;
			}
			MissileDefinition missileDefinition = encyclopedia.missiles.FirstOrDefault((MissileDefinition x) => x != null && x.jsonKey == spec.BaseKey);
			List<WeaponMount> list = encyclopedia.weaponMounts.Where((WeaponMount x) => x != null && x.info != null && x.prefab != null && ((x.jsonKey != null && x.jsonKey.IndexOf(spec.BaseKey, StringComparison.OrdinalIgnoreCase) >= 0) || (x.info.weaponName != null && x.info.weaponName.IndexOf(spec.BaseToken, StringComparison.OrdinalIgnoreCase) >= 0))).ToList();
			if (missileDefinition == null || missileDefinition.unitPrefab == null || list.Count == 0)
			{
				Plugin.Log.LogWarning("蓝本缺失：" + spec.Display + " base=" + spec.BaseKey + " def=" + (missileDefinition != null) + " mounts=" + list.Count);
				continue;
			}
			WeaponInfo weaponInfo = UnityEngine.Object.Instantiate(list[0].info);
			weaponInfo.name = spec.MountKey + "_Info";
			weaponInfo.weaponName = spec.Display;
			weaponInfo.shortName = spec.Display;
			weaponInfo.description = spec.Description;
			MissileDefinition missileDefinition2 = UnityEngine.Object.Instantiate(missileDefinition);
			missileDefinition2.name = spec.MissileKey;
			missileDefinition2.jsonKey = spec.MissileKey;
			missileDefinition2.unitName = spec.Display;
			missileDefinition2.description = spec.Description;
			missileDefinition2.unitPrefab = missileDefinition.unitPrefab;
			int num2 = 0;
			foreach (WeaponMount item in list)
			{
				if (!spec.Mounts.ContainsKey(item.jsonKey))
				{
					WeaponMount weaponMount = CloneMount(item, weaponInfo, spec.MountKey + VariantSuffix(item.jsonKey));
					if (!(weaponMount == null))
					{
						spec.Mounts[item.jsonKey] = weaponMount;
						num2++;
					}
				}
			}
			if (num2 != 0)
			{
				spec.Definition = missileDefinition2;
				spec.Mount = spec.Mounts.Values.First();
				num++;
				Plugin.Log.LogInfo("已克隆 " + spec.Display + "：base=" + spec.BaseKey + "（" + missileDefinition.unitName + "），挂架变体 " + num2 + " 个（含内部弹舱）");
			}
		}
		initialized = num > 0;
		return initialized;
	}

	private static string VariantSuffix(string baseKey)
	{
		string text = baseKey ?? "";
		int num = text.IndexOf('_');
		if (num >= 0)
		{
			return text.Substring(num);
		}
		int num2 = text.IndexOf('x');
		if (num2 >= 0)
		{
			return "_" + text.Substring(num2);
		}
		return "_" + text;
	}

	private static WeaponMount CloneMount(WeaponMount source, WeaponInfo info, string key)
	{
		WeaponMount weaponMount = UnityEngine.Object.Instantiate(source);
		weaponMount.name = key;
		weaponMount.jsonKey = key;
		weaponMount.mountName = info.weaponName;
		weaponMount.info = info;
		weaponMount.prefab = UnityEngine.Object.Instantiate(source.prefab);
		weaponMount.prefab.name = key + "_Mounted";
		weaponMount.prefab.hideFlags = HideFlags.HideAndDontSave;
		Renderer[] componentsInChildren = weaponMount.prefab.GetComponentsInChildren<Renderer>(includeInactive: true);
		for (int i = 0; i < componentsInChildren.Length; i++)
		{
			componentsInChildren[i].enabled = false;
		}
		Collider[] componentsInChildren2 = weaponMount.prefab.GetComponentsInChildren<Collider>(includeInactive: true);
		for (int j = 0; j < componentsInChildren2.Length; j++)
		{
			componentsInChildren2[j].enabled = false;
		}
		AudioSource[] componentsInChildren3 = weaponMount.prefab.GetComponentsInChildren<AudioSource>(includeInactive: true);
		for (int k = 0; k < componentsInChildren3.Length; k++)
		{
			componentsInChildren3[k].enabled = false;
		}
		MountedMissile[] componentsInChildren4 = weaponMount.prefab.GetComponentsInChildren<MountedMissile>(includeInactive: true);
		foreach (MountedMissile obj in componentsInChildren4)
		{
			obj.info = info;
			Traverse.Create(obj).Field("mount").SetValue(weaponMount);
		}
		return weaponMount;
	}

	private static void EnsureRegistered(Encyclopedia encyclopedia)
	{
		bool flag = false;
		MissileSpec[] specs = Specs;
		foreach (MissileSpec spec in specs)
		{
			if (spec.Definition == null)
			{
				continue;
			}
			if (!encyclopedia.missiles.Any((MissileDefinition x) => x != null && x.jsonKey == spec.MissileKey))
			{
				encyclopedia.missiles.Add(spec.Definition);
				flag = true;
			}
			foreach (WeaponMount value in spec.Mounts.Values)
			{
				if (!encyclopedia.weaponMounts.Any((WeaponMount x) => x != null && x.jsonKey == value.jsonKey))
				{
					encyclopedia.weaponMounts.Add(value);
					flag = true;
				}
			}
		}
		if (!flag)
		{
			return;
		}
		try
		{
			MethodInfo methodInfo = AccessTools.Method(typeof(Encyclopedia), "AfterLoad");
			if (methodInfo != null)
			{
				methodInfo.Invoke(encyclopedia, null);
			}
		}
		catch (Exception ex)
		{
			Plugin.Log.LogWarning("AAM 索引刷新失败：" + ex.Message);
		}
	}

	private static WeaponMount PickVariant(MissileSpec spec, string optionKey)
	{
		if (spec == null || spec.Mounts.Count == 0)
		{
			return null;
		}
		if (spec.Mounts.TryGetValue(optionKey, out var value))
		{
			return value;
		}
		bool flag = optionKey.IndexOf("internal", StringComparison.OrdinalIgnoreCase) >= 0;
		string[] array = new string[3] { "triple", "double", "x8" };
		foreach (string value2 in array)
		{
			if (optionKey.IndexOf(value2, StringComparison.OrdinalIgnoreCase) < 0)
			{
				continue;
			}
			foreach (KeyValuePair<string, WeaponMount> mount in spec.Mounts)
			{
				if (mount.Key.IndexOf(value2, StringComparison.OrdinalIgnoreCase) >= 0 && mount.Key.IndexOf("internal", StringComparison.OrdinalIgnoreCase) >= 0 == flag)
				{
					return mount.Value;
				}
			}
		}
		foreach (KeyValuePair<string, WeaponMount> mount2 in spec.Mounts)
		{
			if (mount2.Key.IndexOf("internal", StringComparison.OrdinalIgnoreCase) >= 0 == flag)
			{
				return mount2.Value;
			}
		}
		return spec.Mounts.Values.First();
	}

	private static int InjectHardpoints(Encyclopedia encyclopedia)
	{
		int num = 0;
		if (encyclopedia.aircraft == null)
		{
			return num;
		}
		foreach (AircraftDefinition item in encyclopedia.aircraft)
		{
			if (item == null || item.unitPrefab == null)
			{
				continue;
			}
			WeaponManager[] componentsInChildren = item.unitPrefab.GetComponentsInChildren<WeaponManager>(includeInactive: true);
			foreach (WeaponManager weaponManager in componentsInChildren)
			{
				if (weaponManager == null || weaponManager.hardpointSets == null)
				{
					continue;
				}
				HardpointSet[] hardpointSets = weaponManager.hardpointSets;
				foreach (HardpointSet hardpointSet in hardpointSets)
				{
					if (hardpointSet == null || hardpointSet.weaponOptions == null)
					{
						continue;
					}
					WeaponMount[] array = hardpointSet.weaponOptions.ToArray();
					foreach (WeaponMount weaponMount in array)
					{
						if (weaponMount == null || weaponMount.jsonKey == null)
						{
							continue;
						}
						MissileSpec[] specs = Specs;
						foreach (MissileSpec missileSpec in specs)
						{
							bool flag = weaponMount.jsonKey.IndexOf(missileSpec.BaseKey, StringComparison.OrdinalIgnoreCase) >= 0;
							if (!flag && weaponMount.info != null && weaponMount.info.weaponName != null)
							{
								flag = weaponMount.info.weaponName.IndexOf(missileSpec.BaseToken, StringComparison.OrdinalIgnoreCase) >= 0;
							}
							if (flag)
							{
								WeaponMount variant = PickVariant(missileSpec, weaponMount.jsonKey);
								if (variant != null && !hardpointSet.weaponOptions.Any((WeaponMount x) => x != null && x.jsonKey == variant.jsonKey))
								{
									hardpointSet.weaponOptions.Add(variant);
									num++;
								}
							}
						}
					}
				}
			}
		}
		return num;
	}
}
#if CJK_ZH
[BepInPlugin("com.noname.mygo.zh", "NoName_ProjectMyGO_beta1.1_ZhVer", "1.1.0")]
#else
[BepInPlugin("com.noname.mygo.en", "NoName_ProjectMyGO_beta1.1_EnVer", "1.1.0")]
#endif
public sealed class Plugin : BaseUnityPlugin
{
	private const string AIMAnonName = "AAM-5 \"Chihaya Anon飞弹\"";

	private const string RikkiName = "AAM-6 \"Shiina Taki\"";

	private const string SoyoName = "AAM-7 \"Nagasaki Soyo\"";

	private const string PrefabName = "PL10_AnonVisual_v2";

	private const string ManifestName = "material_manifest";

	private const float VisualPitchDeg = 90f;

	private const float VisualYawDeg = 0f;

	internal static ManualLogSource Log;

	private static Plugin instance;

	private static AssetBundle bundle;

	private static GameObject visualPrefab;

	private static GameObject rikkiPrefab;

	private static GameObject soyoPrefab;

	private static GameObject debugVisual;

	private static AudioClip loopClip;

	private static AudioClip rikkiClip;

	private static AudioClip soyoClip;

	private static AudioClip soyoClip2;

	private static AudioClip soyoClip3;

	private static AudioClip soyoLaunchClip;

	private static int soyoLaunchCount;

	private static bool soyoTriggered;

	private static bool soyoTriggerPending;

	private static Missile lastSoyoMissile;

	private static bool showDebugPanel;

	private static readonly Dictionary<string, AnonManifestEntry> entries = new Dictionary<string, AnonManifestEntry>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, AnonManifestEntry> entriesRikki = new Dictionary<string, AnonManifestEntry>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, AnonManifestEntry> entriesSoyo = new Dictionary<string, AnonManifestEntry>(StringComparer.OrdinalIgnoreCase);

	private static readonly Dictionary<string, Texture> texCache = new Dictionary<string, Texture>(StringComparer.OrdinalIgnoreCase);

	private static readonly HashSet<int> done = new HashSet<int>();

	private static readonly HashSet<string> loggedMats = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

	private static bool appliedLogged;

	private static bool templateLogged;

	private static int surfaceDetailLeaks;

	private const bool DebugSpawnEnabled = false;

	private static int spawnLogCount;

	private static MountedMissile pendingAimRail;

	private static float pendingAimTime;

	private static string pendingAimName;

	private void Awake()
	{
		Log = Logger;
		instance = this;
		try
		{
			gameObject.AddComponent<MyGOTune>();
		}
		catch (Exception ex)
		{
			Log.LogWarning("MyGOTune 启动失败：" + ex.Message);
		}
		try
		{
			using (Stream stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("anonmissile"))
			{
				using MemoryStream memoryStream = new MemoryStream();
				stream.CopyTo(memoryStream);
				bundle = AssetBundle.LoadFromMemory(memoryStream.ToArray());
			}
			visualPrefab = bundle.LoadAsset<GameObject>("PL10_AnonVisual_v2");
			if (visualPrefab == null)
			{
				visualPrefab = bundle.LoadAllAssets<GameObject>().FirstOrDefault();
			}
			if (visualPrefab == null)
			{
				throw new Exception("bundle 中找不到视觉预制体");
			}
			rikkiPrefab = bundle.LoadAsset<GameObject>("RikkiVisual");
			soyoPrefab = bundle.LoadAsset<GameObject>("SoyoVisual");
			if (rikkiPrefab == null)
			{
				Log.LogWarning("bundle 中找不到 RikkiVisual");
			}
			if (soyoPrefab == null)
			{
				Log.LogWarning("bundle 中找不到 SoyoVisual");
			}
			LoadManifest("material_manifest", entries);
			LoadManifest("material_manifest_rikki", entriesRikki);
			LoadManifest("material_manifest_soyo", entriesSoyo);
			HashSet<string> hashSet = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
			foreach (KeyValuePair<string, AnonManifestEntry> entry in entries)
			{
				if (!string.IsNullOrEmpty(entry.Value.texture))
				{
					hashSet.Add(entry.Value.texture);
				}
			}
			Log.LogInfo("Anon 资源已加载：prefab=" + visualPrefab.name + "，材质清单 " + entries.Count + " 条，贴图引用 " + hashSet.Count + " 张");
			Log.LogInfo("Rikki 资源：prefab=" + ((rikkiPrefab != null) ? rikkiPrefab.name : "null") + "，材质 " + entriesRikki.Count + " 条；Soyo 资源：prefab=" + ((soyoPrefab != null) ? soyoPrefab.name : "null") + "，材质 " + entriesSoyo.Count + " 条");
			loopClip = bundle.LoadAsset<AudioClip>("anon_01");
			if (loopClip != null)
			{
				Log.LogInfo("导弹循环音效已加载：anon_01，时长 " + loopClip.length.ToString("F1") + "s");
			}
			else
			{
				Log.LogWarning("bundle 中找不到 anon_01 音效");
			}
			rikkiClip = bundle.LoadAsset<AudioClip>("rikki_01");
			soyoClip = bundle.LoadAsset<AudioClip>("Soyo_01");
			soyoClip2 = bundle.LoadAsset<AudioClip>("Soyo_02");
			soyoClip3 = bundle.LoadAsset<AudioClip>("Soyo_03");
			Log.LogInfo("分角色音效：rikki_01=" + ((rikkiClip != null) ? (rikkiClip.length.ToString("F1") + "s") : "null") + "，Soyo_01=" + ((soyoClip != null) ? (soyoClip.length.ToString("F1") + "s") : "null"));
			if (loopClip != null)
			{
				loopClip.LoadAudioData();
			}
			if (rikkiClip != null)
			{
				rikkiClip.LoadAudioData();
			}
			if (soyoClip != null)
			{
				soyoClip.LoadAudioData();
			}
			Harmony harmony = new Harmony("com.anon.pl10visual");
			Patch(harmony, typeof(Missile), "Awake", "AfterMissileReady");
			Patch(harmony, typeof(Missile), "OnEnable", "AfterMissileReady");
			Patch(harmony, typeof(Missile), "StartMissile", "AfterMissileReady");
			Patch(harmony, typeof(MountedMissile), "AttachToHardpoint", "AfterMountedReady");
			Patch(harmony, typeof(MountedMissile), "Fire", "AfterRailFire");
			Type[][] array = new Type[2][]
			{
				new Type[6]
				{
					typeof(GameObject),
					typeof(Vector3),
					typeof(Quaternion),
					typeof(Vector3),
					typeof(Unit),
					typeof(Unit)
				},
				new Type[6]
				{
					typeof(MissileDefinition),
					typeof(Vector3),
					typeof(Quaternion),
					typeof(Vector3),
					typeof(Unit),
					typeof(Unit)
				}
			};
			int num = 0;
			Type[][] array2 = array;
			foreach (Type[] array3 in array2)
			{
				MethodInfo methodInfo = AccessTools.Method(typeof(Spawner), "SpawnMissile", array3);
				if (!(methodInfo == null))
				{
					harmony.Patch(methodInfo, null, new HarmonyMethod(typeof(Plugin), "AfterMissileSpawned"));
					num++;
					Log.LogInfo("Spawner.SpawnMissile 钩子已安装：" + array3[0].Name);
				}
			}
			if (num == 0)
			{
				Log.LogWarning("找不到 Spawner.SpawnMissile，飞行中模型替换钩子未安装");
			}
			StartCoroutine(ScanPL10Prefabs());
			AIMAnonRegistrar.Begin(this);
			Log.LogInfo("AIM-Anon 独立导弹外观插件已加载：PL-10 保持原样");
		}
		catch (Exception data)
		{
			Log.LogError(data);
		}
	}

	private void Update()
	{
		try
		{
			if (Input.GetKeyDown(KeyCode.F10))
			{
				showDebugPanel = !showDebugPanel;
			}
		}
		catch (Exception)
		{
		}
	}

	private IEnumerator DebugAutoSpawn()
	{
		while (true)
		{
			yield return new WaitForSeconds(15f);
			if (debugVisual == null)
			{
				try
				{
					SpawnDebugVisual();
				}
				catch (Exception data)
				{
					Log.LogError(data);
				}
			}
		}
	}

	private static void SpawnDebugVisual()
	{
		try
		{
			if (debugVisual != null)
			{
				UnityEngine.Object.Destroy(debugVisual);
				debugVisual = null;
				Log.LogInfo("DEBUG visual removed");
				return;
			}
			Camera main = Camera.main;
			if (main == null)
			{
				Log.LogWarning("DEBUG no main camera");
				return;
			}
			GameObject gameObject = UnityEngine.Object.Instantiate(visualPrefab);
			gameObject.name = "AnonDebugVisual";
			gameObject.transform.position = main.transform.position + main.transform.forward * 6f;
			gameObject.transform.rotation = Quaternion.LookRotation(main.transform.forward) * Quaternion.Euler(0f, 180f, 0f);
			gameObject.transform.localScale = Vector3.one * 1.5f;
			int missing = 0;
			int num = 0;
			Renderer[] componentsInChildren = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
			foreach (Renderer renderer in componentsInChildren)
			{
				if (renderer == null)
				{
					continue;
				}
				if (renderer.gameObject.name.IndexOf("FaceNormal", StringComparison.OrdinalIgnoreCase) >= 0)
				{
					renderer.gameObject.SetActive(value: false);
					continue;
				}
				Material[] sharedMaterials = renderer.sharedMaterials;
				Material[] array = new Material[sharedMaterials.Length];
				for (int j = 0; j < sharedMaterials.Length; j++)
				{
					array[j] = BuildMaterial(sharedMaterials[j], null, entries, ref missing);
					num++;
				}
				renderer.sharedMaterials = array;
			}
			debugVisual = gameObject;
			Log.LogInfo("DEBUG visual spawned pos=" + gameObject.transform.position.ToString() + " cam=" + main.transform.position.ToString() + " slots=" + num + " missing=" + missing);
		}
		catch (Exception data)
		{
			Log.LogError(data);
		}
	}

	private static bool F9Pressed()
	{
		try
		{
			Type type = Type.GetType("UnityEngine.InputSystem.Keyboard, Unity.InputSystem");
			if (type == null)
			{
				return false;
			}
			object obj = type.GetProperty("current", BindingFlags.Static | BindingFlags.Public)?.GetValue(null);
			if (obj == null)
			{
				return false;
			}
			object obj2 = type.GetProperty("f9Key", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj);
			if (obj2 == null)
			{
				return false;
			}
			object obj3 = obj2.GetType().GetProperty("wasPressedThisFrame", BindingFlags.Instance | BindingFlags.Public)?.GetValue(obj2);
			bool flag = false;
			int num;
			if (obj3 is bool)
			{
				flag = (bool)obj3;
				num = 1;
			}
			else
			{
				num = 0;
			}
			return (byte)(num & (flag ? 1 : 0)) != 0;
		}
		catch
		{
			return false;
		}
	}

	private static void Patch(Harmony harmony, Type type, string name, string postfix)
	{
		MethodInfo methodInfo = AccessTools.Method(type, name);
		if (methodInfo != null)
		{
			harmony.Patch(methodInfo, null, new HarmonyMethod(typeof(Plugin), postfix));
		}
	}

	private static void LoadManifest(string assetName, Dictionary<string, AnonManifestEntry> target)
	{
		TextAsset textAsset = ((bundle != null) ? bundle.LoadAsset<TextAsset>(assetName) : null);
		if (textAsset == null)
		{
			Log.LogWarning("bundle 中找不到 " + assetName);
		}
		else
		{
			ParseManifest(textAsset.text, target);
		}
	}

	private static void ParseManifest(string text, Dictionary<string, AnonManifestEntry> target)
	{
		string[] array = text.Split(new char[1] { '\n' });
		for (int i = 0; i < array.Length; i++)
		{
			string text2 = array[i].Trim();
			if (text2.Length == 0 || text2[0] == '#')
			{
				continue;
			}
			string[] array2 = text2.Split(new char[1] { '|' });
			if (array2.Length >= 8)
			{
				AnonManifestEntry anonManifestEntry = new AnonManifestEntry();
				anonManifestEntry.name = array2[0];
				anonManifestEntry.texture = (string.IsNullOrEmpty(array2[1]) ? null : array2[1]);
				anonManifestEntry.mode = array2[2];
				anonManifestEntry.cull = array2[3] == "1";
				anonManifestEntry.color = new float[4]
				{
					ParseFloat(array2[4]),
					ParseFloat(array2[5]),
					ParseFloat(array2[6]),
					ParseFloat(array2[7])
				};
				anonManifestEntry.metallic = ((array2.Length > 8) ? ParseFloat(array2[8]) : 0f);
				anonManifestEntry.smoothness = ((array2.Length > 9) ? ParseFloat(array2[9]) : 0.25f);
				AnonManifestEntry anonManifestEntry2 = anonManifestEntry;
				if (!string.IsNullOrEmpty(anonManifestEntry2.name))
				{
					target[anonManifestEntry2.name] = anonManifestEntry2;
				}
			}
		}
	}

	private static float ParseFloat(string s)
	{
		float.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var result);
		return result;
	}

	private static IEnumerator ScanPL10Prefabs()
	{
		for (int i = 0; i < 30; i++)
		{
			yield return new WaitForSeconds(1f);
			Missile[] array = Resources.FindObjectsOfTypeAll<Missile>();
			foreach (Missile missile in array)
			{
				if ((UnityEngine.Object)(object)missile != null)
				{
					AfterMissileReady(missile);
				}
			}
		}
	}

	private static void AfterMissileReady(Missile __instance)
	{
		if (!((UnityEngine.Object)(object)__instance == null) && !(visualPrefab == null) && !(((Component)(object)__instance).gameObject == null) && !done.Contains(((UnityEngine.Object)(object)__instance).GetInstanceID()) && !TryReplaceNow(__instance))
		{
			((MonoBehaviour)(object)__instance).StartCoroutine(RetryReplace(__instance));
		}
	}

	private static IEnumerator RetryReplace(Missile __instance)
	{
		for (int i = 0; i < 20; i++)
		{
			yield return null;
			if ((UnityEngine.Object)(object)__instance == null || done.Contains(((UnityEngine.Object)(object)__instance).GetInstanceID()) || TryReplaceNow(__instance))
			{
				break;
			}
		}
	}

	private static bool TryReplaceNow(Missile __instance)
	{
		if ((UnityEngine.Object)(object)__instance == null || done.Contains(((UnityEngine.Object)(object)__instance).GetInstanceID()))
		{
			return true;
		}
		Unit component = ((Component)(object)__instance).GetComponent<Unit>();
		if ((UnityEngine.Object)(object)component == null || component.definition == null)
		{
			return false;
		}
		WeaponInfo value = Traverse.Create(__instance).Field("info").GetValue<WeaponInfo>();
		if (value == null)
		{
			return false;
		}
		if (!IsOurName(value.weaponName))
		{
			return true;
		}
		done.Add(((UnityEngine.Object)(object)__instance).GetInstanceID());
		if (!GetVisual(value.weaponName, out var prefab, out var set))
		{
			return true;
		}
		Log.LogInfo("AAM 发射实例已生成：" + value.weaponName + "，复用已注册飞行预制体");
		ReplaceVisual(((Component)(object)__instance).gameObject, "Anon_5.2_Visual", prefab, set);
		RenameMissile(__instance, value.weaponName);
		return true;
	}

	private static void AfterMountedReady(MountedMissile __instance)
	{
		if (!(__instance == null) && !(__instance.info == null) && IsOurName(__instance.info.weaponName) && GetVisual(__instance.info.weaponName, out var prefab, out var set))
		{
			ReplaceVisual(__instance.gameObject, "Anon_5.2_MountedVisual", prefab, set);
		}
	}

	private static bool IsOurName(string n)
	{
		if (!string.Equals(n, "AAM-6 \"Chihaya Anon\"", StringComparison.Ordinal) && !string.Equals(n, "AAM-5 \"Shiina Taki\"", StringComparison.Ordinal))
		{
			return string.Equals(n, "AAM-7 \"Nagasaki Soyo\"", StringComparison.Ordinal);
		}
		return true;
	}

	private static bool GetVisual(string weaponName, out GameObject prefab, out Dictionary<string, AnonManifestEntry> set)
	{
		if (string.Equals(weaponName, "AAM-5 \"Shiina Taki\"", StringComparison.Ordinal))
		{
			prefab = rikkiPrefab;
			set = entriesRikki;
			return prefab != null;
		}
		if (string.Equals(weaponName, "AAM-7 \"Nagasaki Soyo\"", StringComparison.Ordinal))
		{
			prefab = soyoPrefab;
			set = entriesSoyo;
			return prefab != null;
		}
		if (string.Equals(weaponName, "AAM-6 \"Chihaya Anon\"", StringComparison.Ordinal))
		{
			prefab = visualPrefab;
			set = entries;
			return prefab != null;
		}
		prefab = null;
		set = null;
		return false;
	}

	private static void AfterRailFire(MountedMissile __instance)
	{
		if (__instance == null || __instance.info == null || !IsOurName(__instance.info.weaponName))
		{
			return;
		}
		pendingAimRail = __instance;
		pendingAimTime = Time.time;
		pendingAimName = __instance.info.weaponName;
		if (string.Equals(pendingAimName, "AAM-7 \"Nagasaki Soyo\"", StringComparison.Ordinal))
		{
			soyoLaunchClip = ((UnityEngine.Random.value < 0.05f && soyoClip != null) ? soyoClip : soyoClip3);
			soyoLaunchCount++;
			if (!soyoTriggered && soyoLaunchCount > 5 && UnityEngine.Random.value < 0.2f)
			{
				soyoTriggered = true;
				soyoTriggerPending = true;
				Log.LogWarning("AAM-7 核弹彩蛋已触发：第 " + soyoLaunchCount + " 次发射");
			}
		}
		Log.LogInfo("AAM 挂架已开火：" + __instance.name + "（" + pendingAimName + "），等待生成飞弹");
	}

	private static void AfterMissileSpawned(Missile __result, Vector3 launchPosition, Unit owner)
	{
		if ((UnityEngine.Object)(object)__result == null || visualPrefab == null)
		{
			return;
		}
		if (pendingAimRail != null && Time.time - pendingAimTime < 3f)
		{
			string text = pendingAimName ?? "AAM-6 \"Chihaya Anon\"";
			pendingAimRail = null;
			if (GetVisual(text, out var prefab, out var set))
			{
				Log.LogInfo("AAM 发射已关联（挂架 Fire）：" + text + " -> " + ((UnityEngine.Object)(object)__result).name);
				ReplaceVisual(((Component)(object)__result).gameObject, "Anon_5.2_Visual", prefab, set);
				RenameMissile(__result, text);
			}
			if (soyoTriggerPending)
			{
				soyoTriggerPending = false;
				instance.StartCoroutine(SoyoNukeSequence(__result));
			}
			if (string.Equals(text, "AAM-7 \"Nagasaki Soyo\"", StringComparison.Ordinal))
			{
				lastSoyoMissile = __result;
			}
		}
		else if (spawnLogCount++ < 6)
		{
			Log.LogInfo("Spawner 回调（非本模组，不处理）：result=" + ((UnityEngine.Object)(object)__result).name + " owner=" + (((UnityEngine.Object)(object)owner != null) ? ((UnityEngine.Object)(object)owner).name : "null"));
		}
	}

	private static void RenameMissile(Missile missile, string displayName)
	{
		if (!((UnityEngine.Object)(object)missile == null))
		{
			string unitName = missile.unitName;
			missile.unitName = displayName;
			Log.LogInfo("导弹显示名已改为：" + displayName + "（原 " + unitName + "，definition=" + ((missile.definition != null) ? missile.definition.unitName : "null") + "）");
		}
	}

	private static bool IsBodyRenderer(Renderer r)
	{
		if (!(r is MeshRenderer))
		{
			return r is SkinnedMeshRenderer;
		}
		return true;
	}

	private static IEnumerator SoyoNukeSequence(Missile missile)
	{
		float num = ((soyoClip2 != null) ? soyoClip2.length : 0f);
		if (soyoClip2 != null)
		{
			AudioSource audioSource = instance.gameObject.AddComponent<AudioSource>();
			audioSource.clip = soyoClip2;
			audioSource.spatialBlend = 0f;
			audioSource.volume = 1f;
			audioSource.Play();
		}
		if ((UnityEngine.Object)(object)missile != null)
		{
			missile.unitName = "GPO-N (250kt)";
		}
		Log.LogWarning("AAM-7 核弹：音频 " + num.ToString("F1") + "s，播放结束后 0.5 秒引爆 250kt");
		yield return new WaitForSeconds(num + 0.5f);
		if ((UnityEngine.Object)(object)missile != null)
		{
			DetonateNuke(missile);
		}
	}

	private void OnGUI()
	{
		if (showDebugPanel)
		{
			GUI.Box(new Rect(20f, 80f, 320f, 330f), L10n.T("AAM 调试 (F10)", "AAM Debug (F10)"));
			GUI.Label(new Rect(35f, 105f, 300f, 22f), L10n.T("Soyo 发射次数：", "Soyo launches: ") + soyoLaunchCount);
			GUI.Label(new Rect(35f, 128f, 300f, 22f), L10n.T("彩蛋已触发：", "Egg triggered: ") + (soyoTriggered ? L10n.T("是", "Yes") : L10n.T("否", "No")));
			GUI.Label(new Rect(35f, 151f, 300f, 22f), L10n.T("满足条件：", "Condition met: ") + ((soyoLaunchCount > 5 && !soyoTriggered) ? L10n.T("是", "Yes") : L10n.T("否", "No")));
			if (GUI.Button(new Rect(35f, 180f, 290f, 26f), L10n.T("强制下次 Soyo 触发核弹", "Force next Soyo nuke")))
			{
				soyoTriggered = false;
				soyoTriggerPending = true;
			}
			if (GUI.Button(new Rect(35f, 212f, 290f, 26f), L10n.T("重置计数器 / 彩蛋", "Reset counter / egg")))
			{
				soyoLaunchCount = 0;
				soyoTriggered = false;
				soyoTriggerPending = false;
			}
			if (GUI.Button(new Rect(35f, 244f, 92f, 26f), L10n.T("试听 Soyo_01", "Preview Soyo_01")))
			{
				PlayTestClip(soyoClip);
			}
			if (GUI.Button(new Rect(132f, 244f, 92f, 26f), L10n.T("试听 Soyo_02", "Preview Soyo_02")))
			{
				PlayTestClip(soyoClip2);
			}
			if (GUI.Button(new Rect(229f, 244f, 92f, 26f), L10n.T("试听 Soyo_03", "Preview Soyo_03")))
			{
				PlayTestClip(soyoClip3);
			}
			if (GUI.Button(new Rect(35f, 278f, 290f, 26f), L10n.T("立即核爆上一枚 Soyo", "Nuke last Soyo")) && (UnityEngine.Object)(object)lastSoyoMissile != null)
			{
				DetonateNuke(lastSoyoMissile);
			}
		}
	}

	private static void PlayTestClip(AudioClip clip)
	{
		if (clip != null && instance != null)
		{
			AudioSource audioSource = instance.gameObject.AddComponent<AudioSource>();
			audioSource.clip = clip;
			audioSource.spatialBlend = 0f;
			audioSource.Play();
		}
	}

	private static void DetonateNuke(Missile missile)
	{
		if ((UnityEngine.Object)(object)missile == null)
		{
			return;
		}
		Vector3 position = ((Component)(object)missile).transform.position;
		ManualLogSource log = Log;
		Vector3 vector = position;
		log.LogWarning("AAM-7 核弹手动引爆：250kt @ " + vector.ToString());
		try
		{
			Missile.Warhead value = Traverse.Create(missile).Field("warhead").GetValue<Missile.Warhead>();
			Rigidbody component = ((Component)(object)missile).GetComponent<Rigidbody>();
			if (value != null)
			{
				value.Detonate(component, missile.ownerID, position, ((Component)(object)missile).transform.up, armed: true, 250000f, hitArmor: false, hitTerrain: false);
			}
			else
			{
				Explosion.SimulateForce(position, 250000f);
			}
		}
		catch (Exception ex)
		{
			Log.LogWarning("核弹引爆失败：" + ex.Message);
			Explosion.SimulateForce(position, 250000f);
		}
		UnityEngine.Object.Destroy(((Component)(object)missile).gameObject);
	}

	private static Bounds ComputeBounds(GameObject go)
	{
		Renderer[] componentsInChildren = go.GetComponentsInChildren<Renderer>(includeInactive: true);
		bool flag = false;
		Bounds result = new Bounds(go.transform.position, Vector3.one);
		Renderer[] array = componentsInChildren;
		foreach (Renderer renderer in array)
		{
			if (!(renderer == null) && renderer.enabled && IsBodyRenderer(renderer))
			{
				result.Encapsulate(renderer.bounds);
				flag = true;
			}
		}
		if (!flag)
		{
			return new Bounds(go.transform.position, Vector3.one);
		}
		return result;
	}

	private static void ReplaceVisual(GameObject root, string visualName, GameObject prefab, Dictionary<string, AnonManifestEntry> set)
	{
		if (root == null || prefab == null || set == null || root.transform.Find(visualName) != null)
		{
			return;
		}
		Renderer[] componentsInChildren = root.GetComponentsInChildren<Renderer>(includeInactive: true);
		Bounds bounds = new Bounds(root.transform.position, Vector3.one);
		bool flag = false;
		Renderer[] array = componentsInChildren;
		foreach (Renderer renderer in array)
		{
			if (!(renderer == null) && IsBodyRenderer(renderer))
			{
				bounds.Encapsulate(renderer.bounds);
				flag = true;
			}
		}
		if (!flag)
		{
			bounds = new Bounds(root.transform.position, Vector3.one);
		}
		Material material = FindCompatibleMaterial(componentsInChildren);
		GameObject gameObject = UnityEngine.Object.Instantiate(prefab, root.transform);
		gameObject.name = visualName;
		gameObject.transform.localPosition = Vector3.zero;
		gameObject.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
		gameObject.transform.localScale = Vector3.one;
		Transform[] componentsInChildren2 = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
		foreach (Transform transform in componentsInChildren2)
		{
			string text = transform.name.ToLowerInvariant();
			if (text.StartsWith("anon_eyeshadow") || text.Contains("phone") || text.Contains("hairshadow") || text.Contains("hair_shadow") || (set == entriesSoyo && text.Contains("name_tag")))
			{
				transform.gameObject.SetActive(value: false);
			}
		}
		int num = 0;
		int missing = 0;
		array = gameObject.GetComponentsInChildren<Renderer>(includeInactive: true);
		foreach (Renderer renderer2 in array)
		{
			if (renderer2 == null)
			{
				continue;
			}
			if (renderer2.gameObject.name.IndexOf("FaceNormal", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				renderer2.gameObject.SetActive(value: false);
				continue;
			}
			Material[] sharedMaterials = renderer2.sharedMaterials;
			Material[] array2 = new Material[sharedMaterials.Length];
			for (int j = 0; j < sharedMaterials.Length; j++)
			{
				array2[j] = BuildMaterial(sharedMaterials[j], material, set, ref missing);
				num++;
			}
			renderer2.sharedMaterials = array2;
		}
		Bounds bounds2 = ComputeBounds(gameObject);
		float num2 = Mathf.Max(bounds.size.x, bounds.size.y, bounds.size.z);
		float num3 = Mathf.Max(bounds2.size.x, bounds2.size.y, bounds2.size.z);
		float num4 = 1.4f;
		Log.LogInfo("视觉缩放：oldSize=" + num2.ToString("F3") + " newSize=" + num3.ToString("F3") + " scale=" + num4.ToString("F3") + "（" + visualName + "）");
		gameObject.transform.localScale = Vector3.one * num4;
		if (visualName.IndexOf("Mounted", StringComparison.OrdinalIgnoreCase) >= 0)
		{
			float num5 = num3 * 0.5f;
			gameObject.transform.localPosition = new Vector3(0f, 0f, 0f - num5);
			Log.LogInfo("挂载视觉回退：" + num5.ToString("F3") + "（" + visualName + "）");
		}
		componentsInChildren2 = gameObject.GetComponentsInChildren<Transform>(includeInactive: true);
		foreach (Transform transform2 in componentsInChildren2)
		{
			if (transform2.name.IndexOf("name_tag", StringComparison.OrdinalIgnoreCase) >= 0)
			{
				transform2.localPosition += Vector3.forward * 0.01f;
			}
		}
		if (visualName == "Anon_5.2_Visual")
		{
			AttachLoopSound(root, GetClip(set));
		}
		array = componentsInChildren;
		foreach (Renderer renderer3 in array)
		{
			if (renderer3 != null && (renderer3 is MeshRenderer || renderer3 is SkinnedMeshRenderer))
			{
				renderer3.enabled = false;
			}
		}
		if (!appliedLogged)
		{
			appliedLogged = true;
			Log.LogInfo("材质应用：renderer=" + gameObject.GetComponentsInChildren<Renderer>(includeInactive: true).Length + "，slot=" + num + "，缺失贴图=" + missing + "，模板 shader=" + ((material == null || material.shader == null) ? "fallback" : material.shader.name));
			Log.LogInfo("材质审计汇总：已诊断材质=" + loggedMats.Count + "，仍带表面细节贴图（法线/视差/AO/细节）=" + surfaceDetailLeaks);
		}
		Log.LogInfo("PL-10 外观已替换为 Anon：" + visualName + "，scale=" + num4.ToString("F3") + "，pitch=" + 90f + "，yaw=" + 0f);
	}

	private static void AttachLoopSound(GameObject missile, AudioClip clip)
	{
		if (missile == null || clip == null)
		{
			return;
		}
		AudioSource[] componentsInChildren = missile.GetComponentsInChildren<AudioSource>(includeInactive: true);
		foreach (AudioSource audioSource in componentsInChildren)
		{
			if (audioSource.clip == clip)
			{
				return;
			}
			if (audioSource.isPlaying)
			{
				audioSource.mute = true;
			}
		}
		AudioSource audioSource2 = missile.AddComponent<AudioSource>();
		audioSource2.clip = clip;
		audioSource2.loop = true;
		audioSource2.playOnAwake = false;
		audioSource2.spatialBlend = 1f;
		audioSource2.dopplerLevel = 0f;
		audioSource2.minDistance = 4f;
		audioSource2.maxDistance = 500f;
		audioSource2.volume = 1f;
		audioSource2.rolloffMode = AudioRolloffMode.Linear;
		audioSource2.Play();
		Log.LogInfo("导弹循环音效已挂载：" + missile.name);
		if (instance != null)
		{
			instance.StartCoroutine(SilenceOtherAudio(missile, clip));
		}
	}

	private static AudioClip GetClip(Dictionary<string, AnonManifestEntry> set)
	{
		if (set == entriesRikki && rikkiClip != null)
		{
			return rikkiClip;
		}
		if (set == entriesSoyo)
		{
			return soyoLaunchClip ?? soyoClip3 ?? soyoClip;
		}
		return loopClip;
	}

	private static IEnumerator SilenceOtherAudio(GameObject missile, AudioClip clip)
	{
		for (int i = 0; i < 20; i++)
		{
			yield return new WaitForSeconds(0.1f);
			if (missile == null)
			{
				break;
			}
			AudioSource[] componentsInChildren = missile.GetComponentsInChildren<AudioSource>(includeInactive: true);
			foreach (AudioSource audioSource in componentsInChildren)
			{
				if (audioSource.clip != clip && audioSource.isPlaying)
				{
					audioSource.mute = true;
				}
			}
		}
	}

	private static string TexName(Material m, string prop)
	{
		if (m == null || !m.HasProperty(prop))
		{
			return "-";
		}
		Texture texture = m.GetTexture(prop);
		if (!(texture == null))
		{
			return texture.name;
		}
		return "null";
	}

	private static void LogTemplateOnce(Material template)
	{
		if (!templateLogged && !(template == null))
		{
			templateLogged = true;
			Log.LogInfo("模板材质审计：template=" + template.name + " shader=" + ((template.shader != null) ? template.shader.name : "null") + " base=" + TexName(template, "_BaseMap") + "/" + TexName(template, "_MainTex") + " normal=" + TexName(template, "_BumpMap") + "/" + TexName(template, "_NormalMap") + " metallicGloss=" + TexName(template, "_MetallicGlossMap") + " occlusion=" + TexName(template, "_OcclusionMap") + " parallax=" + TexName(template, "_ParallaxMap") + " keywords=" + string.Join(",", template.shaderKeywords));
		}
	}

	private static void ClearAllTextureProperties(Material m)
	{
		if (m == null || m.shader == null)
		{
			return;
		}
		Shader shader = m.shader;
		int propertyCount = shader.GetPropertyCount();
		for (int i = 0; i < propertyCount; i++)
		{
			if (shader.GetPropertyType(i) == ShaderPropertyType.Texture)
			{
				string propertyName = shader.GetPropertyName(i);
				if (m.HasProperty(propertyName))
				{
					m.SetTexture(propertyName, null);
				}
			}
		}
	}

	private static void DisableAllKeywords(Material m)
	{
		if (!(m == null))
		{
			string[] shaderKeywords = m.shaderKeywords;
			foreach (string keyword in shaderKeywords)
			{
				m.DisableKeyword(keyword);
			}
		}
	}

	private static void ResetSurfaceDetail(Material m)
	{
		if (!(m == null))
		{
			if (m.HasProperty("_BumpScale"))
			{
				m.SetFloat("_BumpScale", 0f);
			}
			if (m.HasProperty("_NormalScale"))
			{
				m.SetFloat("_NormalScale", 0f);
			}
			if (m.HasProperty("_DetailNormalMapScale"))
			{
				m.SetFloat("_DetailNormalMapScale", 0f);
			}
			if (m.HasProperty("_Parallax"))
			{
				m.SetFloat("_Parallax", 0f);
			}
			if (m.HasProperty("_Height"))
			{
				m.SetFloat("_Height", 0f);
			}
			if (m.HasProperty("_OcclusionStrength"))
			{
				m.SetFloat("_OcclusionStrength", 0f);
			}
			if (m.HasProperty("_UVSec"))
			{
				m.SetFloat("_UVSec", 0f);
			}
		}
	}

	private static void LogMaterialOnce(Material m)
	{
		if (!(m == null) && loggedMats.Add(m.name))
		{
			string text = TexName(m, "_BumpMap");
			string text2 = TexName(m, "_NormalMap");
			string text3 = TexName(m, "_DetailNormalMap");
			string text4 = TexName(m, "_ParallaxMap");
			string text5 = TexName(m, "_OcclusionMap");
			string text6 = TexName(m, "_MetallicGlossMap");
			if ((text != "null" && text != "-") || (text2 != "null" && text2 != "-") || (text3 != "null" && text3 != "-") || (text4 != "null" && text4 != "-") || (text5 != "null" && text5 != "-") || (text6 != "null" && text6 != "-"))
			{
				surfaceDetailLeaks++;
			}
			if (loggedMats.Count <= 120)
			{
				Log.LogInfo("材质诊断：" + m.name + " shader=" + ((m.shader != null) ? m.shader.name : "null") + " base=" + TexName(m, "_BaseMap") + "/" + TexName(m, "_MainTex") + " normal=" + text + "/" + text2 + " detail=" + text3 + " parallax=" + text4 + " occlusion=" + text5 + " metallicGloss=" + text6 + " kw=" + string.Join(",", m.shaderKeywords));
			}
		}
	}

	private static Material BuildMaterial(Material source, Material template, Dictionary<string, AnonManifestEntry> set, ref int missing)
	{
		AnonManifestEntry anonManifestEntry = ((source != null && set != null && set.TryGetValue(source.name, out var value)) ? value : null);
		LogTemplateOnce(template);
		Shader shader = ((template != null && template.shader != null) ? template.shader : Shader.Find("Universal Render Pipeline/Lit"));
		Material material;
		if (shader != null)
		{
			material = new Material(shader);
		}
		else
		{
			material = ((!(template != null)) ? new Material(Shader.Find("Standard")) : new Material(template));
		}
		string text;
		if (anonManifestEntry == null)
		{
			text = ((source != null) ? source.name : "AnonMaterial");
		}
		else
		{
			text = anonManifestEntry.name;
		}
		material.name = text;
		ClearAllTextureProperties(material);
		DisableAllKeywords(material);
		ResetSurfaceDetail(material);
		Texture texture = null;
		if (anonManifestEntry != null && !string.IsNullOrEmpty(anonManifestEntry.texture))
		{
			texture = LoadTexture(anonManifestEntry.texture);
		}
		if (texture == null && source != null)
		{
			texture = source.mainTexture;
		}
		if (texture != null)
		{
			SetTex(material, texture, "_BaseMap", "_MainTex", "_AlbedoMap", "_DiffuseMap");
			if (source != null)
			{
				if (source.HasProperty("_BaseMap") && material.HasProperty("_BaseMap"))
				{
					material.SetTextureScale("_BaseMap", source.GetTextureScale("_BaseMap"));
					material.SetTextureOffset("_BaseMap", source.GetTextureOffset("_BaseMap"));
				}
				if (material.HasProperty("_MainTex"))
				{
					material.SetTextureScale("_MainTex", source.mainTextureScale);
					material.SetTextureOffset("_MainTex", source.mainTextureOffset);
				}
			}
		}
		else if (anonManifestEntry != null && !string.IsNullOrEmpty(anonManifestEntry.texture))
		{
			missing++;
		}
		Color value2 = Color.white;
		if (anonManifestEntry != null && anonManifestEntry.color != null && anonManifestEntry.color.Length >= 3)
		{
			value2 = new Color(anonManifestEntry.color[0], anonManifestEntry.color[1], anonManifestEntry.color[2], 1f);
		}
		if (anonManifestEntry != null && (anonManifestEntry.name.StartsWith("body_temp_ev") || anonManifestEntry.name.StartsWith("Anon_face_Ver")))
		{
			value2 = new Color(0.9f, 0.86f, 0.84f, 1f);
		}
		SetColor(material, value2);
		float value3 = anonManifestEntry?.metallic ?? 0f;
		float value4 = anonManifestEntry?.smoothness ?? 0.25f;
		if (material.HasProperty("_Metallic"))
		{
			material.SetFloat("_Metallic", Mathf.Clamp01(value3));
		}
		if (material.HasProperty("_Smoothness"))
		{
			material.SetFloat("_Smoothness", Mathf.Clamp01(value4));
		}
		if (material.HasProperty("_Glossiness"))
		{
			material.SetFloat("_Glossiness", Mathf.Clamp01(value4));
		}
		if (material.HasProperty("_SpecularHighlights"))
		{
			material.SetFloat("_SpecularHighlights", 0f);
		}
		ClearEmission(material);
		if (anonManifestEntry != null && (anonManifestEntry.name.StartsWith("eye反射") || anonManifestEntry.name.StartsWith("eyehighlight") || anonManifestEntry.name.StartsWith("eye_shadow") || anonManifestEntry.name.StartsWith("eyeshadow")))
		{
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_BaseColor"))
			{
				material.SetColor("_BaseColor", new Color(0f, 0f, 0f, 0f));
			}
			if (material.HasProperty("_Color"))
			{
				material.SetColor("_Color", new Color(0f, 0f, 0f, 0f));
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 5f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 10f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			material.renderQueue = 3000;
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
		}
		bool flag = anonManifestEntry != null && anonManifestEntry.mode == "cutout";
		bool num = anonManifestEntry != null && anonManifestEntry.mode == "blend";
		bool flag2 = anonManifestEntry?.cull ?? true;
		if (material.HasProperty("_Cull"))
		{
			material.SetFloat("_Cull", flag2 ? 2f : 0f);
		}
		if (num)
		{
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 1f);
			}
			if (material.HasProperty("_Blend"))
			{
				material.SetFloat("_Blend", 0f);
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 5f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 10f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 0f);
			}
			material.SetOverrideTag("RenderType", "Transparent");
			material.renderQueue = 3000;
			material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
			material.EnableKeyword("_ALPHABLEND_ON");
		}
		else if (flag)
		{
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 0f);
			}
			if (material.HasProperty("_AlphaClip"))
			{
				material.SetFloat("_AlphaClip", 1f);
			}
			if (material.HasProperty("_Cutoff"))
			{
				material.SetFloat("_Cutoff", 0.35f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 1f);
			}
			material.SetOverrideTag("RenderType", "TransparentCutout");
			material.renderQueue = 2450;
			material.EnableKeyword("_ALPHATEST_ON");
		}
		else
		{
			if (material.HasProperty("_Surface"))
			{
				material.SetFloat("_Surface", 0f);
			}
			if (material.HasProperty("_AlphaClip"))
			{
				material.SetFloat("_AlphaClip", 0f);
			}
			if (material.HasProperty("_ZWrite"))
			{
				material.SetFloat("_ZWrite", 1f);
			}
			if (material.HasProperty("_SrcBlend"))
			{
				material.SetFloat("_SrcBlend", 1f);
			}
			if (material.HasProperty("_DstBlend"))
			{
				material.SetFloat("_DstBlend", 0f);
			}
			material.SetOverrideTag("RenderType", "Opaque");
			material.renderQueue = -1;
		}
		LogMaterialOnce(material);
		return material;
	}

	private static Texture LoadTexture(string name)
	{
		if (texCache.TryGetValue(name, out var value))
		{
			return value;
		}
		if (bundle == null)
		{
			return null;
		}
		Texture2D texture2D = bundle.LoadAsset<Texture2D>(name);
		if (texture2D == null)
		{
			Texture2D[] array = bundle.LoadAllAssets<Texture2D>();
			foreach (Texture2D texture2D2 in array)
			{
				if (string.Equals(texture2D2.name, name, StringComparison.OrdinalIgnoreCase))
				{
					texture2D = texture2D2;
					break;
				}
			}
		}
		if (texture2D != null)
		{
			texCache[name] = texture2D;
		}
		return texture2D;
	}

	private static Material FindCompatibleMaterial(Renderer[] renderers)
	{
		foreach (Renderer renderer in renderers)
		{
			if (renderer == null)
			{
				continue;
			}
			Material[] sharedMaterials = renderer.sharedMaterials;
			foreach (Material material in sharedMaterials)
			{
				if (material != null && material.shader != null && material.shader.name != "Hidden/InternalErrorShader")
				{
					return material;
				}
			}
		}
		return null;
	}

	private static void SetTex(Material m, Texture tex, params string[] names)
	{
		foreach (string text in names)
		{
			if (m.HasProperty(text))
			{
				m.SetTexture(text, tex);
			}
		}
	}

	private static void SetColor(Material m, Color value)
	{
		value.a = 1f;
		if (m.HasProperty("_BaseColor"))
		{
			m.SetColor("_BaseColor", value);
		}
		if (m.HasProperty("_Color"))
		{
			m.color = value;
		}
	}

	private static void ClearEmission(Material m)
	{
		if (!(m == null))
		{
			if (m.HasProperty("_EmissionColor"))
			{
				m.SetColor("_EmissionColor", Color.black);
			}
			if (m.HasProperty("_EmissionMap"))
			{
				m.SetTexture("_EmissionMap", null);
			}
			m.DisableKeyword("_EMISSION");
		}
	}
}
[Serializable]
public class AnonManifestEntry
{
	public string name;

	public string texture;

	public string mode;

	public bool cull;

	public float[] color;

	public float metallic;

	public float smoothness = 0.25f;
}
