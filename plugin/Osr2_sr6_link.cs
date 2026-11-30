using ActionGame;
using BepInEx;
using BepInEx.Configuration;
using BepInEx.Logging;
using HarmonyLib;
using HarmonyLib.Tools;
using KKAPI.Utilities;
using NodeCanvas.Tasks.Actions;
using Studio;
using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using UnityEngine;
using UnityEngine.UI;
using static KK_osr2_sr6_link.Osr2_sr6_link;

namespace KK_osr2_sr6_link
{
    [BepInPlugin("org.bepinex.plugins.osr2_sr6_link", "Osr2_sr6_link", "4.0.0")]
    [BepInDependency("marco.kkapi")]
    [BepInDependency("com.bepis.bepinex.extendedsave")]
    [BepInProcess("CharaStudio")]
    public class Osr2_sr6_link : BaseUnityPlugin
    {
        public static int scanning_mode = 0;

        // chara
        Dictionary<GameObject, String> charas = new Dictionary<GameObject, String>();
        Dictionary<GameObject, String> female_charas = new Dictionary<GameObject, String>();
        Dictionary<GameObject, String> male_charas = new Dictionary<GameObject, String>();
        public ConfigEntry<int> charas_num;
        // 掃描開始時抓一次骨頭 Transform,取樣時不再每格 GameObject.Find
        private Dictionary<string, BoneSet> bone_cache = new Dictionary<string, BoneSet>();

        public GameObject femalehead;
        public GameObject vagina;
        public GameObject femalethightL;
        public GameObject femalethightR;
        public GameObject femalehips;
        public GameObject femaleearL;
        public GameObject femaleearR;
        public GameObject femalemouth;
        public GameObject femalebreastL;
        public GameObject femalebreastR;
        public GameObject femalehand0L;
        public GameObject femalehand1L;
        public GameObject femalehand2L;
        public GameObject femalehand0R;
        public GameObject femalehand1R;
        public GameObject femalehand2R;

        public GameObject malehead;
        public GameObject penis;
        public GameObject malethightL;
        public GameObject malethightR;
        public GameObject malehips;

        public float last_pitch = 2;
        public float last_roll = 2;
        public float last_twist = 2;

        public static bool cycle = false;
        public static string scene_path = "no";
        private static bool resampled = true;
        public bool start_sampled = false;
        public static string currentDirectory = Directory.GetCurrentDirectory().Replace("\\", "/");
        private static readonly object profile_key_lock = new object();
        private static string current_profile_key = "";
        private static ManualLogSource plugin_logger;
        private static int profile_save_requested;
        private static bool profile_save_wait_logged;

        // 自訂男方：不是角色的物件（例如帶 FK/IK 的生物道具），順序跟 PartnerRoles 一樣
        internal static readonly string[] PartnerRoles = { "penis", "hips", "thigh L", "thigh R", "head" };
        internal static readonly ObjectCtrlInfo[] partner_nodes = new ObjectCtrlInfo[PartnerRoles.Length];
        // 跟 chaF_001 一樣 8 個字元，HandleCommand 和 WPF 的 CharacterPair 都靠它認出男方
        private const string PartnerRoot = "chaP_001";

        private static Transform NodeTransform(ObjectCtrlInfo node)
            => node?.guideObject == null ? null : node.guideObject.transformTarget;

        private static bool PartnerReady() => partner_nodes.All(n => NodeTransform(n) != null);

        public static string CurrentProfileKey
        {
            get { lock (profile_key_lock) return current_profile_key; }
        }

        internal static void LogInfo(string message)
        {
            plugin_logger?.LogInfo(message);
        }

        /// <summary>Writes a message-level log so BepInEx Message Center displays it in-game.</summary>
        internal static void ShowMessage(string message)
        {
            plugin_logger?.LogMessage(message);
        }

        private static void RequestProfileSave()
        {
            Interlocked.Exchange(ref profile_save_requested, 1);
            profile_save_wait_logged = false;
        }

        /// <summary>Writes the current profile metadata to the loaded card on Unity's main thread.</summary>
        private void ProcessPendingProfileSave()
        {
            if (Interlocked.CompareExchange(ref profile_save_requested, 0, 0) == 0) return;
            if (scene_path == "no")
            {
                if (!profile_save_wait_logged)
                {
                    profile_save_wait_logged = true;
                    LogInfo("profile card save pending: no scene is loaded");
                }
                return;
            }

            try
            {
                var studio = Singleton<Studio.Studio>.Instance;
                if (studio == null)
                {
                    if (!profile_save_wait_logged)
                    {
                        profile_save_wait_logged = true;
                        LogInfo("profile card save pending: Studio instance is unavailable");
                    }
                    return;
                }

                string targetPath = scene_path;
                LogInfo("profile card save requested: redirecting full Studio.SaveScene to path=" + targetPath);
                bool saved = SceneProfileController.TrySaveCurrentCard(targetPath);
                Interlocked.Exchange(ref profile_save_requested, 0);
                LogInfo("profile card save completed: " + saved + " path=" + targetPath);
                ShowMessage(saved ? "Scene card saved." : "Scene card save failed. See log for details.");
            }
            catch (Exception ex)
            {
                Interlocked.Exchange(ref profile_save_requested, 0);
                LogInfo("profile card save failed: " + ex);
                ShowMessage("Scene card save failed. See log for details.");
            }
        }

        private List<double> play_times = new List<double>();

        public struct Action_data
        {
            public List<float> inserts;
            public List<float> surges;
            public List<float> sways;
            public List<float> twists;
            public List<float> pitchs;
            public List<float> rolls;

            public List<float> blowjob_inserts;
            public List<float> blowjob_surges;
            public List<float> blowjob_sways;
            public List<float> blowjob_twists;
            public List<float> blowjob_pitchs;
            public List<float> blowjob_rolls;

            public List<float> breastsex_inserts;
            public List<float> breastsex_surges;
            public List<float> breastsex_sways;
            public List<float> breastsex_twists;
            public List<float> breastsex_pitchs;
            public List<float> breastsex_rolls;

            public List<float> handjobL_inserts;
            public List<float> handjobL_surges;
            public List<float> handjobL_sways;
            public List<float> handjobL_twists;
            public List<float> handjobL_pitchs;
            public List<float> handjobL_rolls;

            public List<float> handjobR_inserts;
            public List<float> handjobR_surges;
            public List<float> handjobR_sways;
            public List<float> handjobR_twists;
            public List<float> handjobR_pitchs;
            public List<float> handjobR_rolls;

            public List<float> thighsex_inserts;
            public List<float> thighsex_surges;
            public List<float> thighsex_sways;
            public List<float> thighsex_twists;
            public List<float> thighsex_pitchs;
            public List<float> thighsex_rolls;

            public List<float> buttsex_inserts;
            public List<float> buttsex_surges;
            public List<float> buttsex_sways;
            public List<float> buttsex_twists;
            public List<float> buttsex_pitchs;
            public List<float> buttsex_rolls;

            public List<float> footjobL_inserts;
            public List<float> footjobL_surges;
            public List<float> footjobL_sways;
            public List<float> footjobL_twists;
            public List<float> footjobL_pitchs;
            public List<float> footjobL_rolls;

            public List<float> footjobR_inserts;
            public List<float> footjobR_surges;
            public List<float> footjobR_sways;
            public List<float> footjobR_twists;
            public List<float> footjobR_pitchs;
            public List<float> footjobR_rolls;

            public List<float> footjobB_inserts;
            public List<float> footjobB_surges;
            public List<float> footjobB_sways;
            public List<float> footjobB_twists;
            public List<float> footjobB_pitchs;
            public List<float> footjobB_rolls;

            public List<float> armpitL_inserts;
            public List<float> armpitL_surges;
            public List<float> armpitL_sways;
            public List<float> armpitL_twists;
            public List<float> armpitL_pitchs;
            public List<float> armpitL_rolls;

            public List<float> armpitR_inserts;
            public List<float> armpitR_surges;
            public List<float> armpitR_sways;
            public List<float> armpitR_twists;
            public List<float> armpitR_pitchs;
            public List<float> armpitR_rolls;

            public List<float> bodywidths;
            public string charas_name;
        }
        private List<Action_data> action_list = new List<Action_data>();

        private double last_playtime = 0;
        private double last_interval_time = 0;

        private int roundedPlaybackTime = 1;
        private int roundedIntervalTime = 1;
        private int last_roundedPlaybackTime = 1;

        //window
        public double interval_time = 0.1;
        public ConfigEntry<bool> autorelink;

        //tcpclientSocket 
        private static Socket clientSocket;
        private byte[] buffer = new byte[1024];
        private Thread clientlistener;
        // 收訊 thread 只負責排隊，指令會呼叫 Timeline / GameObject.Find，必須等 Update() 在 Unity 主執行緒執行
        private readonly ConcurrentQueue<string> pending_commands = new ConcurrentQueue<string>();
        private bool end = false;
        private static bool link = false;
        private DateTime start_time = DateTime.Now;
        private DateTime currentTime = DateTime.Now;
        public ConfigEntry<int> link_interval;
        private int link_interval_time;
        public ConfigEntry<string> server_ip;
        private IPAddress serverIP;
        public ConfigEntry<int> server_port;
        // 其他本機工具會連 8000，跟 WPF 的 AppConfig.DefaultServerPort 一起改
        private const int DefaultServerPort = 43846;
        private int port;

        private void Link_server()
        {
            if (!link)
            {
                currentTime = DateTime.Now;
                int elapsedMilliseconds = (int)(currentTime - start_time).TotalMilliseconds;
                link_interval_time = link_interval.Value;
                if (elapsedMilliseconds > link_interval_time)
                {
                    start_time = DateTime.Now;
                    try
                    {
                        clientSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                        serverIP = IPAddress.Parse(server_ip.Value);
                        port = server_port.Value;
                        clientSocket.Connect(serverIP, port);
                        link = true;
                        Logger.LogInfo($"link server {serverIP.ToString()}:{port} true");
                    }
                    catch
                    {
                        link = false;
                        // IP 填錯時 IPAddress.Parse 會丟例外，serverIP 還是 null，不能拿來寫 log
                        Logger.LogInfo($"link server {server_ip.Value}:{server_port.Value} false,try to relink in {link_interval_time.ToString()}ms");
                        try { clientSocket?.Close(); } catch { }
                    }
                }
            }
        }

        //计算具体部位
        void Start()
        {
            plugin_logger = Logger;
            Logger.LogInfo("KKS osr2 sr6 link: applying Harmony patches");
            var harmony = new Harmony("org.bepinex.plugins.osr2_sr6_link");
            harmony.PatchAll(typeof(Osr2_sr6_link));
            harmony.PatchAll(typeof(SceneProfileController));
            Logger.LogInfo("KKS osr2 sr6 link: Harmony patches applied");
            Logger.LogInfo("KKS osr2 sr6 link start");
            server_ip = Config.Bind("link setting", "Server IP", "127.0.0.1", "input app server ip");
            server_port = Config.Bind("link setting", "Server port", DefaultServerPort, "input app server port id");
            link_interval = Config.Bind("link setting", "relink interval", 5000, "setting relink time(Millisecond)");
            autorelink = Config.Bind("link setting", "autorelink", true, "setting relink time(Millisecond)");
            Config.Bind("link setting", "Link State", "", new ConfigDescription("Click to connect app", null, new ConfigurationManagerAttributes { CustomDrawer = MyDrawer1 }));
            charas_num = Config.Bind("sampled setting", "charas_num", 10, "Scanning of number of charas of the same sex");
            Config.Bind("sampled setting", "Sample", "", new ConfigDescription("Click to sample sex data", null, new ConfigurationManagerAttributes { CustomDrawer = MyDrawer2 }));
            Config.Bind("sampled setting", "Custom partner", "", new ConfigDescription("Studio nodes used as the male side", null, new ConfigurationManagerAttributes { CustomDrawer = PartnerDrawer }));
            SceneProfileController.Register();
            clientlistener = new Thread(ReceiveClient);
            clientlistener.IsBackground = true;
            clientlistener.Start();
        }

        public void MyDrawer1(BepInEx.Configuration.ConfigEntryBase entry)
        {
            GUILayout.BeginHorizontal();
            if (!link)
            {
                GUILayout.Label("Waiting server to link");
                if (GUILayout.Button("connect"))
                {
                    try
                    {
                        clientSocket = new Socket(AddressFamily.InterNetwork, SocketType.Stream, ProtocolType.Tcp);
                        serverIP = IPAddress.Parse(server_ip.Value);
                        port = server_port.Value;
                        clientSocket.Connect(serverIP, port);
                        link = true;
                        Logger.LogInfo($"link server {serverIP.ToString()}:{port} true");
                    }
                    catch
                    {
                        link = false;
                        Logger.LogInfo($"link server {server_ip.Value}:{server_port.Value} false");
                        try { clientSocket?.Close(); } catch { }
                    }
                }
            }
            else
            {
                GUILayout.Label("link server succeed");
                if (GUILayout.Button("disconnect"))
                {
                    clientSocket.Close();
                    link = false;
                }
            }
            GUILayout.EndHorizontal();
        }

        public void MyDrawer2(BepInEx.Configuration.ConfigEntryBase entry)
        {
            GUILayout.BeginHorizontal();
            if (cycle)
            {
                if (GUILayout.Button("start normal resampled "))
                {
                    start_sampled = true;
                    scanning_mode = 0;
                    cycle = false;
                }
                else if (GUILayout.Button("start bisexual resampled "))
                {
                    start_sampled = true;
                    scanning_mode = 0;
                    cycle = false;
                }
            }
            else
            {

                if (GUILayout.Button("start normal sampled "))
                {
                    start_sampled = true;
                    scanning_mode = 0;
                    cycle = false;
                }
                else if (GUILayout.Button("start bisexual sampled "))
                {
                    start_sampled = true;
                    scanning_mode = 0;
                    cycle = false;
                }

            }

            if (start_sampled)
            {
                GUILayout.Label($"掃描中 {Timeline.Timeline.playbackTime:F1}/{Timeline.Timeline.duration:F1} — 請勿手動拖動時間軸");
                if (GUILayout.Button("stop sampling"))
                {
                    StopSampling();
                    Logger.LogInfo("sampling stopped by user");
                }
            }
            GUILayout.EndVertical();
        }

        public void PartnerDrawer(BepInEx.Configuration.ConfigEntryBase entry)
        {
            GUILayout.BeginVertical();
            for (int i = 0; i < PartnerRoles.Length; i++)
            {
                GUILayout.BeginHorizontal();
                ObjectCtrlInfo node = partner_nodes[i];
                GUILayout.Label(PartnerRoles[i] + ": " + (NodeTransform(node) == null ? "<none>" : node.treeNodeObject.textName));
                if (GUILayout.Button("use selected"))
                {
                    ObjectCtrlInfo[] selected = Singleton<Studio.Studio>.Instance?.treeNodeCtrl.selectObjectCtrl;
                    if (selected != null && selected.Length == 1) partner_nodes[i] = selected[0];
                    else ShowMessage("Select exactly one node in the Studio workspace first.");
                }
                if (GUILayout.Button("clear")) partner_nodes[i] = null;
                GUILayout.EndHorizontal();
            }
            if (GUILayout.Button("save to scene card"))
            {
                // 新建還沒存過的場景沒有卡片路徑，存了也不知道要寫到哪
                if (scene_path == "no") ShowMessage("Load a scene card first.");
                else RequestProfileSave();
            }
            GUILayout.EndVertical();
        }

        public string FloatToTimeString(float value)
        {
            int minutes = (int)(value / 60);
            int seconds = (int)(value % 60);
            int milliseconds = (int)((value - (int)value) * 100);

            return $"{minutes:D2}:{seconds:D2}.{milliseconds:D2}";
        }

        public float TimeStringToFloat(string timeString)
        {
            string[] parts = timeString.Split(':');
            int minutes = int.Parse(parts[0]);
            string[] secondsParts = parts[1].Split('.');
            int seconds = int.Parse(secondsParts[0]);
            int milliseconds = int.Parse(secondsParts[1]);

            return minutes * 60 + seconds + milliseconds / 100.0f;
        }

        public static bool TrySetCurrentProfileKey(string profileKey)
        {
            if (!string.IsNullOrEmpty(profileKey) && !IsValidProfileKey(profileKey)) return false;
            lock (profile_key_lock) current_profile_key = profileKey ?? "";
            return true;
        }

        public static bool IsValidProfileKey(string profileKey)
        {
            if (string.IsNullOrEmpty(profileKey) || profileKey == "." || profileKey == "..") return false;
            if (profileKey.IndexOfAny(new[] { '/', '\\', '|', ':' }) >= 0) return false;
            return profileKey.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;
        }

        public static string SceneDataPath(string studioScenePath)
        {
            const string marker = "UserData/studio/scene/";
            string normalized = studioScenePath.Replace("\\", "/")
                .Replace("/UserData//studio/", "/UserData/studio/");
            int index = normalized.IndexOf(marker, StringComparison.OrdinalIgnoreCase);
            if (index < 0) return "";
            string relative = normalized.Substring(index + marker.Length);
            if (relative.EndsWith(".png", StringComparison.OrdinalIgnoreCase))
                relative = relative.Substring(0, relative.Length - 4);
            string root = index == 0 ? currentDirectory : normalized.Substring(0, index).TrimEnd('/');
            if (string.IsNullOrEmpty(root)) root = currentDirectory;
            return root + "/UserData/KK_osr_sr6_link/" + relative + ".txt";
        }

        public static string ProfileStem(string profileKey)
            => currentDirectory + "/UserData/KK_osr_sr6_link/_profiles/" + profileKey;

        public static string SceneRefPath(string rawPath)
        {
            if (rawPath.EndsWith(".txt", StringComparison.OrdinalIgnoreCase))
                rawPath = rawPath.Substring(0, rawPath.Length - 4);
            return rawPath + ".sr6ref";
        }

        public static string BuildSceneMessage(string path, int index, double interval)
        {
            string message = string.Format(System.Globalization.CultureInfo.InvariantCulture, "{0}|{1}|{2}", path, index, interval);
            string profileKey = CurrentProfileKey;
            return string.IsNullOrEmpty(profileKey) ? message : message + "|" + profileKey;
        }

        private static void SendSceneMessage(string message)
        {
            if (!link || clientSocket == null) return;
            // 每則訊息以換行結尾，WPF 端靠它切開黏在一起的訊息
            byte[] data = Encoding.UTF8.GetBytes(message + "\n");
            try { clientSocket.Send(data); }
            catch
            {
                Debug.Log("Osr2 sr6 Server close.");
                try { clientSocket.Close(); } catch { }
                link = false;
            }
        }

        /// <summary>Studio cleared the scene; forget the old card so a later profile save cannot overwrite it.</summary>
        internal static void ClearLoadedScene()
        {
            scene_path = "no";
            cycle = false;
            resampled = true;
            Array.Clear(partner_nodes, 0, partner_nodes.Length);
            Interlocked.Exchange(ref profile_save_requested, 0);
            profile_save_wait_logged = false;
            // WPF 的 LinkServer.ClearMessage 比對同一個字串
            SendSceneMessage("clear");
        }

        /// <summary>Sends the current scene only after KKAPI has resolved its stored profile key.</summary>
        internal static void SendCurrentSceneMessage()
        {
            if (!link || scene_path == "no") return;
            string filePath = SceneDataPath(scene_path);
            string profileKey = CurrentProfileKey;
            plugin_logger?.LogInfo("scene data path:" + filePath + ", raw=" + File.Exists(filePath) +
                ", profile=" + (string.IsNullOrEmpty(profileKey) ? "<none>" : profileKey) + ", link=" + link);
            SendSceneMessage(BuildSceneMessage(filePath, 0, 0.1));
            plugin_logger?.LogInfo("scene message sent after profile load");
        }

        [HarmonyPostfix]
        [HarmonyPatch(typeof(SceneLoadScene), "LoadScene")]
        public static void Getscene_path(SceneLoadScene __instance, string _path)
        {
            plugin_logger?.LogInfo("New scene Start!");
            plugin_logger?.LogInfo("path:" + _path);
            Debug.Log("New scene Start!\n");
            Debug.Log($"path:{_path}");
            cycle = false;
            scene_path = _path;
            resampled = true;
            plugin_logger?.LogInfo("scene message waiting for profile metadata");
        }

        public string FindRootObjectPath(string rootName, string targetName)
        {
            GameObject rootObject = GameObject.Find(rootName);
            if (rootObject == null)
            {
                Logger.LogInfo($"Root object '{rootName}' not found.");
                return null;
            }

            Transform targetTransform = rootObject.GetComponentsInChildren<Transform>(true)
                .FirstOrDefault(t => t.name == targetName);

            if (targetTransform == null)
            {
                Logger.LogInfo($"Target object '{targetName}' not found under '{rootName}'.");
                return null;
            }

            List<string> pathParts = new List<string>();
            while (targetTransform != rootObject.transform)
            {
                pathParts.Add(targetTransform.name);
                targetTransform = targetTransform.parent;
            }
            pathParts.Add(rootObject.name);

            pathParts.Reverse();
            return string.Join("/", pathParts.ToArray());
        }

        private class BoneSet
        {
            public GameObject head, thightL, thightR, hips, earL, earR, mouth, breastL, breastR;
            public GameObject hand0L, hand1L, hand2L, hand0R, hand1R, hand2R, vagina;
            public GameObject penis, malehips, malethightL, malethightR, malehead;
            // 新增模式的接觸點：大腿中點、肛門、腳、腳趾、膝蓋、肩膀、上臂、前臂
            public GameObject midThighL, midThighR, ana, footL, footR, toesL, toesR, kneeL, kneeR;
            public GameObject shoulderL, shoulderR, arm00L, arm00R, forearmL, forearmR;
        }

        // 掃描開始呼叫一次:把一對角色用到的骨頭 Transform 全抓好,取樣迴圈不再每格搜整個場景
        private BoneSet BuildBoneSet(string femaleRoot)
        {
            return new BoneSet
            {
                head = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_head")),
                thightL = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_thigh00_L")),
                thightR = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_thigh00_R")),
                hips = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_hips")),
                earL = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_earrings_L")),
                earR = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_earrings_R")),
                mouth = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_mouth")),
                breastL = GameObject.Find(FindRootObjectPath(femaleRoot, "k_f_munenipL_00")),
                breastR = GameObject.Find(FindRootObjectPath(femaleRoot, "k_f_munenipR_00")),
                hand0L = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_hand_L")),
                hand1L = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_ind_L")),
                hand2L = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_mid_L")),
                hand0R = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_hand_R")),
                hand1R = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_ind_R")),
                hand2R = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_mid_R")),
                vagina = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_kokan")),
                midThighL = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_leg_L")),
                midThighR = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_leg_R")),
                ana = GameObject.Find(FindRootObjectPath(femaleRoot, "a_n_ana")),
                footL = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_foot_L")),
                footR = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_foot_R")),
                toesL = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_toes_L")),
                toesR = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_toes_R")),
                kneeL = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_leg01_L")),
                kneeR = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_leg01_R")),
                shoulderL = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_shoulder_L")),
                shoulderR = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_shoulder_R")),
                arm00L = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_arm00_L")),
                arm00R = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_arm00_R")),
                forearmL = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_forearm01_L")),
                forearmR = GameObject.Find(FindRootObjectPath(femaleRoot, "cf_j_forearm01_R")),
            };
        }

        private void SetMaleBones(BoneSet bs, string maleRoot)
        {
            bs.penis = GameObject.Find(FindRootObjectPath(maleRoot, "a_n_dan"));
            bs.malehips = GameObject.Find(FindRootObjectPath(maleRoot, "cf_j_hips"));
            bs.malethightL = GameObject.Find(FindRootObjectPath(maleRoot, "cf_j_thigh00_L"));
            bs.malethightR = GameObject.Find(FindRootObjectPath(maleRoot, "cf_j_thigh00_R"));
            bs.malehead = GameObject.Find(FindRootObjectPath(maleRoot, "cf_j_head"));
        }

        private static void SetPartnerBones(BoneSet bs)
        {
            bs.penis = NodeTransform(partner_nodes[0]).gameObject;
            bs.malehips = NodeTransform(partner_nodes[1]).gameObject;
            bs.malethightL = NodeTransform(partner_nodes[2]).gameObject;
            bs.malethightR = NodeTransform(partner_nodes[3]).gameObject;
            bs.malehead = NodeTransform(partner_nodes[4]).gameObject;
        }

        private void AddPair(string charas_name, BoneSet bones)
        {
            Action_data data = new Action_data();
            data.charas_name = charas_name;
            data.inserts = new List<float>();
            data.surges = new List<float>();
            data.sways = new List<float>();
            data.twists = new List<float>();
            data.rolls = new List<float>();
            data.pitchs = new List<float>();
            data.blowjob_inserts = new List<float>();
            data.blowjob_surges = new List<float>();
            data.blowjob_sways = new List<float>();
            data.blowjob_twists = new List<float>();
            data.blowjob_rolls = new List<float>();
            data.blowjob_pitchs = new List<float>();
            data.breastsex_inserts = new List<float>();
            data.breastsex_surges = new List<float>();
            data.breastsex_sways = new List<float>();
            data.breastsex_twists = new List<float>();
            data.breastsex_rolls = new List<float>();
            data.breastsex_pitchs = new List<float>();
            data.handjobL_inserts = new List<float>();
            data.handjobL_surges = new List<float>();
            data.handjobL_sways = new List<float>();
            data.handjobL_twists = new List<float>();
            data.handjobL_rolls = new List<float>();
            data.handjobL_pitchs = new List<float>();
            data.handjobR_inserts = new List<float>();
            data.handjobR_surges = new List<float>();
            data.handjobR_sways = new List<float>();
            data.handjobR_twists = new List<float>();
            data.handjobR_rolls = new List<float>();
            data.handjobR_pitchs = new List<float>();
            data.thighsex_inserts = new List<float>();
            data.thighsex_surges = new List<float>();
            data.thighsex_sways = new List<float>();
            data.thighsex_twists = new List<float>();
            data.thighsex_rolls = new List<float>();
            data.thighsex_pitchs = new List<float>();
            data.buttsex_inserts = new List<float>();
            data.buttsex_surges = new List<float>();
            data.buttsex_sways = new List<float>();
            data.buttsex_twists = new List<float>();
            data.buttsex_rolls = new List<float>();
            data.buttsex_pitchs = new List<float>();
            data.footjobL_inserts = new List<float>();
            data.footjobL_surges = new List<float>();
            data.footjobL_sways = new List<float>();
            data.footjobL_twists = new List<float>();
            data.footjobL_rolls = new List<float>();
            data.footjobL_pitchs = new List<float>();
            data.footjobR_inserts = new List<float>();
            data.footjobR_surges = new List<float>();
            data.footjobR_sways = new List<float>();
            data.footjobR_twists = new List<float>();
            data.footjobR_rolls = new List<float>();
            data.footjobR_pitchs = new List<float>();
            data.footjobB_inserts = new List<float>();
            data.footjobB_surges = new List<float>();
            data.footjobB_sways = new List<float>();
            data.footjobB_twists = new List<float>();
            data.footjobB_rolls = new List<float>();
            data.footjobB_pitchs = new List<float>();
            data.armpitL_inserts = new List<float>();
            data.armpitL_surges = new List<float>();
            data.armpitL_sways = new List<float>();
            data.armpitL_twists = new List<float>();
            data.armpitL_rolls = new List<float>();
            data.armpitL_pitchs = new List<float>();
            data.armpitR_inserts = new List<float>();
            data.armpitR_surges = new List<float>();
            data.armpitR_sways = new List<float>();
            data.armpitR_twists = new List<float>();
            data.armpitR_rolls = new List<float>();
            data.armpitR_pitchs = new List<float>();
            data.bodywidths = new List<float>();
            action_list.Add(data);
            bone_cache[charas_name] = bones;
        }

        public float[] Dis_angle_blowjob(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 p5, Vector3 p6, Vector3 p7) //penis mouth earL earR head maleL maleR.
        {

            float dis = Vector3.Dot(p2 - p1, (p2 - p1).normalized);

            float[] results = Get_position(p2, p1, p6, p7);//vagina,penis,maleL,maleR.

            float surge = results[0];

            float sway = results[1];

            float twist_angle = Twist_angle(p3, p4, p1, p6, p7);

            float roll_angle = Roll_angle(p2, p5, p6, p7);

            float pitch_angle = Pitch_angle(p2, p5, p6, p7);

            return new float[] { dis, surge, sway, twist_angle, roll_angle, pitch_angle };
        }

        public float[] Dis_angle_breastsex(Vector3 p1, Vector3 p3, Vector3 p4, Vector3 p5, Vector3 p6, Vector3 p7, Vector3 p8, Vector3 p9) //penis femaleL femaleR head maleL maleR breastL breastR. 
        {

            Vector3 p2 = (p8 + p9) / 2;

            float dis = Vector3.Dot(p2 - p1, (p2 - p1).normalized);

            float[] results = Get_position(p2, p1, p6, p7);//vagina,penis,maleL,maleR.

            float surge = results[0];

            float sway = results[1];

            float twist_angle = Twist_angle(p8, p9, p1, p6, p7);

            float roll_angle = Roll_angle(p2, p5, p6, p7);

            float pitch_angle = Pitch_angle(p2, p5, p6, p7);

            return new float[] { dis, surge, sway, twist_angle, roll_angle, pitch_angle };
        }

        public float[] Dis_angle_handjob(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 p6, Vector3 p7) //penis hand0 hand1 hand2 maleL maleR.
        {


            float dis = Vector3.Dot(p2 - p1, (p2 - p1).normalized);

            float[] results = Get_position(p2, p1, p6, p7);//vagina,penis,maleL,maleR.

            float surge = results[0];

            float sway = results[1];

            float twist_angle = Twist_angle(p2, p4, p1, p6, p7);


            float roll_angle = Roll_angle(p3, p4, p6, p7);

            float pitch_angle = Pitch_angle(p3, p4, p6, p7);

            return new float[] { dis, surge, sway, twist_angle, roll_angle, pitch_angle };
        }

        private static float[] Zero6()
        {
            return new float[6];
        }

        // 寫檔固定用小數點，不然歐洲語系會寫成 0,5，parser 讀不到
        private static string Inv(float v) => v.ToString(CultureInfo.InvariantCulture);

        private static string Inv(double v) => v.ToString(CultureInfo.InvariantCulture);

        // 新模式的共用算法：anchor 是接觸點，latFrom/latTo 是部位寬度方向（給 twist），
        // bodyTo 是軀幹參考點（給 roll/pitch；要跟寬度方向垂直，角度才會落在中間）。
        private float[] Dis_angle_part(Vector3 anchor, Vector3 latFrom, Vector3 latTo, Vector3 bodyTo)
        {
            Vector3 penisPos = penis.transform.position;
            Vector3 mL = malethightL.transform.position;
            Vector3 mR = malethightR.transform.position;

            // 只用男方自己的骨頭建座標系。用 anchor 和男方兩腿建平面會把 anchor 位移消掉，
            // 算出來只剩陰莖根部的固定偏移，L1/L2 幾乎不會動。
            Vector3 right = (mR - mL).normalized;
            Vector3 up = malehead.transform.position - malehips.transform.position;
            up -= right * Vector3.Dot(up, right);
            if (up.sqrMagnitude < 0.000001f) up = Vector3.up - right * Vector3.Dot(Vector3.up, right);
            up.Normalize();
            Vector3 fwd = Vector3.Cross(right, up).normalized;

            Vector3 rel = anchor - penisPos;
            float insert = -rel.magnitude;
            float surge = Vector3.Dot(rel, fwd);
            float sway = Vector3.Dot(rel, right);

            float twist = Twist_angle(latFrom, latTo, penisPos, mL, mR);
            float roll = Roll_angle(anchor, bodyTo, mL, mR);
            float pitch = Pitch_angle(anchor, bodyTo, mL, mR);
            return new float[] { insert, surge, sway, twist, roll, pitch };
        }

        private float[] Dis_angle_foot(Vector3 foot, Vector3 toes, Vector3 knee)
        {
            Vector3 axis = (toes - foot).normalized;
            // 腳的寬度方向。腳尖方向跟衝刺方向平行，拿它當 twist 線正負號會亂跳。
            Vector3 lat = Vector3.Cross(axis, (knee - foot).normalized);
            if (lat.sqrMagnitude < 0.000001f) lat = Vector3.Cross(axis, Vector3.up);
            lat.Normalize();
            // roll/pitch 用小腿方向（垂直腳尖），角度才不會卡在 ±90
            return Dis_angle_part(foot, foot, foot + lat * 0.1f, knee);
        }

        private float[] Dis_angle_armpit(Vector3 shoulder, Vector3 arm00, Vector3 forearm, Vector3 maleUp, Vector3 femaleUp, Vector3 head)
        {
            // 鎖骨中點再往腋窩下方偏 4 公分
            Vector3 anchor = (shoulder + arm00) / 2f - femaleUp * 0.04f;
            Vector3 axis = (forearm - arm00).normalized;
            Vector3 lat = Vector3.Cross(axis, maleUp);
            if (lat.sqrMagnitude < 0.000001f) lat = Vector3.Cross(axis, Vector3.right);
            lat.Normalize();
            return Dis_angle_part(anchor, arm00, arm00 + lat * 0.1f, head);
        }

        public float[] Get_position(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4) //vagina,penis,maleL,maleR.
        {

            Vector3 v1 = p3 - p1;
            Vector3 v2 = p4 - p1;
            Vector3 normal = Vector3.Cross(v1, v2).normalized;

            float distance = Vector3.Dot(p1 - p2, normal);
            Vector3 _p2 = p2 - normal * distance;

            Vector3 midPoint = (p3 + p4) / 2;


            Vector3 p1MidPoint = (midPoint - p1);


            Vector3 p1_p2 = _p2 - p1;

            float sway = Vector3.Cross(p1_p2, p1MidPoint).magnitude / p1MidPoint.magnitude;
            Vector3 n = p1MidPoint.normalized;
            float d = -Vector3.Dot(n, p1);
            float x = _p2.x;
            float y = _p2.y;
            float z = _p2.z;
            float surge = Math.Abs(n.x * x + n.y * y + n.z * z + d) / Mathf.Sqrt(n.x * n.x + n.y * n.y + n.z * n.z);

            float[] position = { surge, sway };
            return position;
        }
        public float Twist_angle(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4, Vector3 p5) //femaleL,femaleR,penis,maleL,maleR.
        {
            // 1.  a  normal_a
            Vector3 v1 = p3 - p4;
            Vector3 v2 = p3 - p5;
            Vector3 normal_a = Vector3.Cross(v1, v2).normalized;
            // 2.  p1 a  _p1
            float distance1 = Vector3.Dot(p1 - p3, normal_a);
            Vector3 _p1 = p1 - distance1 * normal_a;

            // 3.  p2 a  _p2
            float distance2 = Vector3.Dot(p2 - p3, normal_a);
            Vector3 _p2 = p2 - distance2 * normal_a;

            Vector3 midPoint = (p4 + p5) / 2;
            Vector3 p3MidPoint = midPoint - p3;
            Vector3 normal = Vector3.Cross(normal_a, p3MidPoint).normalized;

            Vector3 _p1_p2 = _p1 - _p2;
            float angle = Vector3.Angle(_p1_p2, normal);
            float dotProduct = Vector3.Dot(p1 - p2, p4 - p5);
            if ((-0.00001 < dotProduct && dotProduct <= 0) || (0 < dotProduct && dotProduct <= 0.00001)) { dotProduct = last_twist; }
            last_twist = dotProduct;
            if (angle > 90) { angle = 180 - angle; }
            if (dotProduct > 0) { angle = -angle; }
            return angle;
        }
        public float Roll_angle(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4) //vagina,femalehips,maleL,maleR,malehips.
        {
            // 1.  a  normal_a
            Vector3 v1 = p1 - p3;
            Vector3 v2 = p1 - p4;
            Vector3 normal_a = Vector3.Cross(v1, v2).normalized;

            // 2.  b  normal_b
            Vector3 midPoint = (p3 + p4) / 2;
            Vector3 p1MidPoint = midPoint - p1;
            Vector3 normal_b = p1MidPoint.normalized;

            // 3. p2  b  _p2
            float distance = Vector3.Dot(p2 - p1, normal_b);
            Vector3 _p2 = p2 - distance * normal_b;
            float angle = Vector3.Angle(_p2 - p1, normal_a);
            Vector3 normal = Vector3.Cross(normal_a, p1MidPoint);//p3->p4
            float dotProduct = Vector3.Dot(_p2 - p1, normal);
            if ((-0.00001 < dotProduct && dotProduct <= 0) || (0 < dotProduct && dotProduct <= 0.00001)) { dotProduct = last_roll; }
            last_roll = dotProduct;
            // 
            if (angle > 90) { angle = 180 - angle; }
            if (dotProduct < 0) { angle = -angle; }
            //if (angle > 60) { angle = 60; }
            //else if (angle < -60) { angle = -60; }
            return angle;
        }

        public float Pitch_angle(Vector3 p1, Vector3 p2, Vector3 p3, Vector3 p4) //vagina,femalehips,penis,maleL,maleR.
        {
            Vector3 v1 = p1 - p3;
            Vector3 v2 = p1 - p4;
            Vector3 normal = Vector3.Cross(v1, v2).normalized;
            Vector3 lineDir = (p2 - p1).normalized;
            // 

            // 
            Vector3 a = femalehead.transform.position - femalehips.transform.position;
            Vector3 b = malehead.transform.position - malehips.transform.position;
            // 
            float angle = Vector3.Angle(lineDir, normal);

            float dotProduct = Vector3.Dot(a, b);
            if ((-0.00001 < dotProduct && dotProduct <= 0) || (0 < dotProduct && dotProduct <= 0.00001)) { dotProduct = last_pitch; }
            last_pitch = dotProduct;

            if (angle > 90) { angle = 180 - angle; }
            if (dotProduct < 0) { angle = 180 - angle; }
            if (angle > 90) { angle -= 90; }
            else { angle = -(90 - angle); }
            return angle;
        }

        private void Setting_range()
        {
            if (interval_time > 1 || interval_time < 0.1) { interval_time = 0.1; }
            if (last_interval_time != interval_time) { resampled = true; last_interval_time = interval_time; }
            if (server_port.Value < 1 || server_port.Value > 65535) { server_port.Value = DefaultServerPort; }
        }

        public void Update()
        {
            ProcessPendingCommands();
            ProcessPendingProfileSave();
            // 場景被清空就停掉掃描，不然下一個載入的場景會直接接著掃
            if (scene_path == "no") start_sampled = false;
            if (scene_path != "no")
            {
                Setting_range();
                if (start_sampled)
                {
                    try { Collect_data(); }
                    catch (Exception e)
                    {
                        // 不停下來的話每一格都會丟同一個例外，掃描永遠不會結束
                        StopSampling();
                        Logger.LogError("sampling failed: " + e);
                        ShowMessage("Sampling failed and was stopped; the previous data was kept. See log for details.");
                    }
                }
                else
                {
                    if (link)
                    {
                        string filePath = SceneDataPath(scene_path);
                        if ((File.Exists(filePath) || !string.IsNullOrEmpty(CurrentProfileKey)) && Timeline.Timeline.isPlaying)
                        {
                            int index = 0;
                            roundedPlaybackTime = (int)(Math.Round(Timeline.Timeline.playbackTime, 1) * 10);
                            roundedIntervalTime = (int)(Math.Round(interval_time, 1) * 10);
                            if (roundedPlaybackTime == last_roundedPlaybackTime) { return; }
                            last_roundedPlaybackTime = roundedPlaybackTime;
                            if (roundedPlaybackTime == 0 || roundedPlaybackTime >= roundedIntervalTime)
                            {
                                if (roundedPlaybackTime == 0) { index = 0; }
                                else if (roundedPlaybackTime >= roundedIntervalTime)
                                {
                                    if (roundedPlaybackTime % roundedIntervalTime == 0) { index = roundedPlaybackTime / roundedIntervalTime; }
                                }
                            }
                            //Logger.LogInfo("index:" + index);
                            SendSceneMessage(BuildSceneMessage(filePath, index, interval_time));
                        }
                    }
                }
            }
        }

        private string SampleFilePath()
        {
            string target_path = scene_path.Replace("/UserData/studio/scene/", "").Replace(".png", "").Replace(currentDirectory, "").Replace("/CharaStudio_Data/..", "");
            return (currentDirectory + "/UserData/KK_osr_sr6_link/" + target_path + ".txt").Replace("/UserData//studio/scene/", "");
        }

        /// <summary>Stops a scan; the next scan starts over and the old .txt stays untouched.</summary>
        private void StopSampling()
        {
            start_sampled = false;
            resampled = true;
            try { File.Delete(SampleFilePath() + ".tmp"); } catch { }
        }

        public void Collect_data()
        {
            string filePath = SampleFilePath();
            if (Timeline.Timeline.isPlaying)
            {
                Timeline.Timeline.Pause();
            }
            if (resampled)
            {
                female_charas.Clear();
                male_charas.Clear();
                charas.Clear();
                Studio.GuideObjectManager guideObjectManager = Singleton<Studio.GuideObjectManager>.Instance;
                Dictionary<Transform, GuideObject> dicGuideObject = Traverse.Create(guideObjectManager).Field("dicGuideObject").GetValue<Dictionary<Transform, GuideObject>>();
                for (int i = 0; i < charas_num.Value; i++)
                {
                    string female_chara = "chaF_" + i.ToString("000"); // Studio 用 no.ToString("000") 命名
                    GameObject female_chara_root = GameObject.Find(female_chara);

                    if (female_chara_root != null)
                    {
                        GuideObject female_guideObject = dicGuideObject[female_chara_root.transform];
                        GuideBase[] female_guide = Traverse.Create(female_guideObject).Field("guide").GetValue<GuideBase[]>();
                        GuideSelect female_guideSelect = female_guide[11] as GuideSelect;
                        String chara_name = female_guideSelect.treeNodeObject.textName;
                        female_guideSelect = null;
                        female_charas.Add(female_chara_root, chara_name);
                        charas.Add(female_chara_root, chara_name);
                    }
                    string male_chara = "chaM_" + i.ToString("000");
                    GameObject male_chara_root = GameObject.Find(male_chara);
                    if (male_chara_root != null)
                    {
                        GuideObject male_guideObject = dicGuideObject[male_chara_root.transform];
                        GuideBase[] male_guide = Traverse.Create(male_guideObject).Field("guide").GetValue<GuideBase[]>();
                        GuideSelect female_guideSelect = male_guide[11] as GuideSelect;
                        String chara_name = female_guideSelect.treeNodeObject.textName;
                        female_guideSelect = null;
                        male_charas.Add(male_chara_root, chara_name);
                        charas.Add(male_chara_root, chara_name);
                    }
                }
                foreach (KeyValuePair<GameObject, String> kvp in charas)
                {
                    Logger.LogInfo($"chara__name:{kvp.Value}.chara_gameobject:{kvp.Key.name}");
                }
                Timeline.Timeline.Seek(0);
                resampled = false;
                last_playtime = 0;
                action_list.Clear();
                bone_cache.Clear();
                foreach (KeyValuePair<GameObject, String> female_chara in female_charas)
                {
                    string female_label = $"{female_chara.Value}({female_chara.Key.name})";
                    foreach (KeyValuePair<GameObject, String> male_chara in male_charas)
                    {
                        BoneSet bones = BuildBoneSet(female_chara.Key.name);
                        SetMaleBones(bones, male_chara.Key.name);
                        AddPair($"{female_label}-{male_chara.Value}({male_chara.Key.name})", bones);
                    }
                    if (PartnerReady())
                    {
                        BoneSet bones = BuildBoneSet(female_chara.Key.name);
                        SetPartnerBones(bones);
                        AddPair($"{female_label}-{partner_nodes[0].treeNodeObject.textName}({PartnerRoot})", bones);
                    }
                }
                play_times.Clear();
                // 女角只跟男角或自訂男方配對；沒有配對時掃完只會寫出空檔，還會蓋掉舊資料
                if (action_list.Count == 0)
                {
                    StopSampling();
                    Logger.LogWarning($"sampling stopped: no pair (female={female_charas.Count}, male={male_charas.Count}, partner={PartnerReady()})");
                    ShowMessage("Sampling needs a female character plus a male character or a complete custom partner. The previous data was kept.");
                    return;
                }
            }
            Logger.LogInfo("playbackTime:" + Timeline.Timeline.playbackTime);
            if (Math.Round(last_playtime, 3) != Math.Round(Timeline.Timeline.playbackTime, 3))
            {
                Logger.LogInfo("Due to playtime have changed dramatically,restart compute!Please not change playtime when first compute.");
                resampled = true;
                return;
            }
            if ((float)Math.Round(Timeline.Timeline.playbackTime + interval_time, 3) < Timeline.Timeline.duration)
            {
                Timeline.Timeline.Seek((float)Math.Round(Timeline.Timeline.playbackTime + interval_time, 3));
                last_playtime = Math.Round(last_playtime, 3) + Math.Round(interval_time, 3);
            }
            else { Timeline.Timeline.Seek(Timeline.Timeline.duration); }
            play_times.Add(Math.Round(last_playtime, 3));
            if (scanning_mode == 0)
            {
                foreach (Action_data data in action_list)
                {
                    BoneSet bs = bone_cache[data.charas_name];   // 掃描開始時已抓好,這裡不再搜場景
                    femalehead = bs.head;
                    femalethightL = bs.thightL;
                    femalethightR = bs.thightR;
                    femalehips = bs.hips;
                    femaleearL = bs.earL;
                    femaleearR = bs.earR;
                    femalemouth = bs.mouth;
                    femalebreastL = bs.breastL;
                    femalebreastR = bs.breastR;
                    femalehand0L = bs.hand0L;
                    femalehand1L = bs.hand1L;
                    femalehand2L = bs.hand2L;
                    femalehand0R = bs.hand0R;
                    femalehand1R = bs.hand1R;
                    femalehand2R = bs.hand2R;
                    vagina = bs.vagina;
                    penis = bs.penis;
                    malehips = bs.malehips;
                    malethightL = bs.malethightL;
                    malethightR = bs.malethightR;
                    malehead = bs.malehead;

                    Vector3 offset = penis.transform.position - vagina.transform.position;

                    Vector3 _vagina = vagina.transform.position + offset;
                    Vector3 _femalehps = femalehips.transform.position + offset;
                    Vector3 __vagina = (femalethightL.transform.position + femalethightR.transform.position) / 2 + offset;


                    // L0 inverted at source: the app derives L0 by range-normalizing this
                    // insert distance, so negating it flips the axis direction (out<->in).
                    float dis = -Vector3.Distance(penis.transform.position, vagina.transform.position);
                    float[] postiton = Get_position(vagina.transform.position, penis.transform.position, malethightL.transform.position, malethightR.transform.position);
                    float surge = postiton[0];
                    float sway = postiton[1];
                    float twist_angle = Twist_angle(femalethightL.transform.position, femalethightR.transform.position, penis.transform.position, malethightL.transform.position, malethightR.transform.position);
                    float roll_angle = Roll_angle(__vagina, _femalehps, malethightL.transform.position, malethightR.transform.position);
                    float pitch_angle = Pitch_angle(_vagina, _femalehps, malethightL.transform.position, malethightR.transform.position);

                    float[] blowjob = Dis_angle_blowjob(penis.transform.position, femalemouth.transform.position, femaleearL.transform.position, femaleearR.transform.position, femalehead.transform.position, malethightL.transform.position, malethightR.transform.position);
                    float[] breastsex = Dis_angle_breastsex(penis.transform.position, femalethightL.transform.position, femalethightR.transform.position, femalehead.transform.position, malethightL.transform.position, malethightR.transform.position, femalebreastL.transform.position, femalebreastR.transform.position);
                    float[] handjobL = Dis_angle_handjob(penis.transform.position, femalehand0L.transform.position, femalehand1L.transform.position, femalehand2L.transform.position, malethightL.transform.position, malethightR.transform.position);
                    float[] handjobR = Dis_angle_handjob(penis.transform.position, femalehand0R.transform.position, femalehand1R.transform.position, femalehand2R.transform.position, malethightL.transform.position, malethightR.transform.position);
                    float blowjob_insert = -blowjob[0]; // L0 inverted at source (see dis)
                    float blowjob_surge = blowjob[1];
                    float blowjob_sway = blowjob[2];
                    float blowjob_twist = blowjob[3];
                    float blowjob_roll = blowjob[4];
                    float blowjob_pitch = blowjob[5];
                    float breastsex_insert = -breastsex[0]; // L0 inverted at source (see dis)
                    float breastsex_surge = breastsex[1];
                    float breastsex_sway = breastsex[2];
                    float breastsex_twist = breastsex[3];
                    float breastsex_roll = breastsex[4];
                    float breastsex_pitch = breastsex[5];
                    float handjobL_insert = -handjobL[0]; // L0 inverted at source (see dis)
                    float handjobL_surge = handjobL[1];
                    float handjobL_sway = handjobL[2];
                    float handjobL_twist = handjobL[3];
                    float handjobL_roll = handjobL[4];
                    float handjobL_pitch = handjobL[5];
                    float handjobR_insert = -handjobR[0]; // L0 inverted at source (see dis)
                    float handjobR_surge = handjobR[1];
                    float handjobR_sway = handjobR[2];
                    float handjobR_twist = handjobR[3];
                    float handjobR_roll = handjobR[4];
                    float handjobR_pitch = handjobR[5];

                    bool hasThigh = bs.midThighL != null && bs.midThighR != null;
                    float[] thighsex = hasThigh
                        ? Dis_angle_part((bs.midThighL.transform.position + bs.midThighR.transform.position) / 2f,
                            bs.midThighL.transform.position, bs.midThighR.transform.position,
                            bs.head.transform.position)
                        : Zero6();

                    bool hasButt = bs.ana != null && bs.thightL != null && bs.thightR != null;
                    float[] buttsex = hasButt
                        ? Dis_angle_part(bs.ana.transform.position,
                            bs.thightL.transform.position, bs.thightR.transform.position,
                            bs.head.transform.position)
                        : Zero6();

                    bool hasFootL = bs.footL != null && bs.toesL != null && bs.kneeL != null;
                    float[] footjobL = hasFootL
                        ? Dis_angle_foot(bs.footL.transform.position, bs.toesL.transform.position, bs.kneeL.transform.position)
                        : Zero6();

                    bool hasFootR = bs.footR != null && bs.toesR != null && bs.kneeR != null;
                    float[] footjobR = hasFootR
                        ? Dis_angle_foot(bs.footR.transform.position, bs.toesR.transform.position, bs.kneeR.transform.position)
                        : Zero6();

                    float[] footjobB = Zero6();
                    if (hasFootL && hasFootR)
                    {
                        Vector3 footMid = (bs.footL.transform.position + bs.footR.transform.position) / 2f;
                        Vector3 kneeMid = (bs.kneeL.transform.position + bs.kneeR.transform.position) / 2f;
                        footjobB = Dis_angle_part(footMid,
                            bs.footL.transform.position, bs.footR.transform.position,
                            kneeMid);
                    }

                    Vector3 maleUp = (malehead.transform.position - malehips.transform.position).normalized;
                    Vector3 femaleUp = (bs.head.transform.position - bs.hips.transform.position).normalized;
                    bool hasArmpitL = bs.shoulderL != null && bs.arm00L != null && bs.forearmL != null;
                    float[] armpitL = hasArmpitL
                        ? Dis_angle_armpit(bs.shoulderL.transform.position, bs.arm00L.transform.position, bs.forearmL.transform.position, maleUp, femaleUp, bs.head.transform.position)
                        : Zero6();
                    bool hasArmpitR = bs.shoulderR != null && bs.arm00R != null && bs.forearmR != null;
                    float[] armpitR = hasArmpitR
                        ? Dis_angle_armpit(bs.shoulderR.transform.position, bs.arm00R.transform.position, bs.forearmR.transform.position, maleUp, femaleUp, bs.head.transform.position)
                        : Zero6();

                    float bodywidth = Vector3.Distance(femalethightL.transform.position, femalethightR.transform.position) * 3;
                    if (pitch_angle < 0) { surge = -surge; }
                    if (roll_angle < 0) { sway = -sway; }
                    if (!cycle)
                    {
                        data.inserts.Add(dis);
                        data.surges.Add(surge);
                        data.sways.Add(sway);
                        data.twists.Add(twist_angle);
                        data.rolls.Add(roll_angle);
                        data.pitchs.Add(pitch_angle);
                        data.blowjob_inserts.Add(blowjob_insert);
                        data.blowjob_surges.Add(blowjob_surge);
                        data.blowjob_sways.Add(blowjob_sway);
                        data.blowjob_twists.Add(blowjob_twist);
                        data.blowjob_rolls.Add(blowjob_roll);
                        data.blowjob_pitchs.Add(blowjob_pitch);
                        data.breastsex_inserts.Add(breastsex_insert);
                        data.breastsex_surges.Add(breastsex_surge);
                        data.breastsex_sways.Add(breastsex_sway);
                        data.breastsex_twists.Add(breastsex_twist);
                        data.breastsex_rolls.Add(breastsex_roll);
                        data.breastsex_pitchs.Add(breastsex_pitch);
                        data.handjobL_inserts.Add(handjobL_insert);
                        data.handjobL_surges.Add(handjobL_surge);
                        data.handjobL_sways.Add(handjobL_sway);
                        data.handjobL_twists.Add(handjobL_twist);
                        data.handjobL_rolls.Add(handjobL_roll);
                        data.handjobL_pitchs.Add(handjobL_pitch);
                        data.handjobR_inserts.Add(handjobR_insert);
                        data.handjobR_surges.Add(handjobR_surge);
                        data.handjobR_sways.Add(handjobR_sway);
                        data.handjobR_twists.Add(handjobR_twist);
                        data.handjobR_rolls.Add(handjobR_roll);
                        data.handjobR_pitchs.Add(handjobR_pitch);
                        data.thighsex_inserts.Add(thighsex[0]);
                        data.thighsex_surges.Add(thighsex[1]);
                        data.thighsex_sways.Add(thighsex[2]);
                        data.thighsex_twists.Add(thighsex[3]);
                        data.thighsex_rolls.Add(thighsex[4]);
                        data.thighsex_pitchs.Add(thighsex[5]);
                        data.buttsex_inserts.Add(buttsex[0]);
                        data.buttsex_surges.Add(buttsex[1]);
                        data.buttsex_sways.Add(buttsex[2]);
                        data.buttsex_twists.Add(buttsex[3]);
                        data.buttsex_rolls.Add(buttsex[4]);
                        data.buttsex_pitchs.Add(buttsex[5]);
                        data.footjobL_inserts.Add(footjobL[0]);
                        data.footjobL_surges.Add(footjobL[1]);
                        data.footjobL_sways.Add(footjobL[2]);
                        data.footjobL_twists.Add(footjobL[3]);
                        data.footjobL_rolls.Add(footjobL[4]);
                        data.footjobL_pitchs.Add(footjobL[5]);
                        data.footjobR_inserts.Add(footjobR[0]);
                        data.footjobR_surges.Add(footjobR[1]);
                        data.footjobR_sways.Add(footjobR[2]);
                        data.footjobR_twists.Add(footjobR[3]);
                        data.footjobR_rolls.Add(footjobR[4]);
                        data.footjobR_pitchs.Add(footjobR[5]);
                        data.footjobB_inserts.Add(footjobB[0]);
                        data.footjobB_surges.Add(footjobB[1]);
                        data.footjobB_sways.Add(footjobB[2]);
                        data.footjobB_twists.Add(footjobB[3]);
                        data.footjobB_rolls.Add(footjobB[4]);
                        data.footjobB_pitchs.Add(footjobB[5]);
                        data.armpitL_inserts.Add(armpitL[0]);
                        data.armpitL_surges.Add(armpitL[1]);
                        data.armpitL_sways.Add(armpitL[2]);
                        data.armpitL_twists.Add(armpitL[3]);
                        data.armpitL_rolls.Add(armpitL[4]);
                        data.armpitL_pitchs.Add(armpitL[5]);
                        data.armpitR_inserts.Add(armpitR[0]);
                        data.armpitR_surges.Add(armpitR[1]);
                        data.armpitR_sways.Add(armpitR[2]);
                        data.armpitR_twists.Add(armpitR[3]);
                        data.armpitR_rolls.Add(armpitR[4]);
                        data.armpitR_pitchs.Add(armpitR[5]);
                        data.bodywidths.Add(bodywidth);
                    }
                }
                string fileDir = Path.GetDirectoryName(filePath);
                if (!Directory.Exists(fileDir))
                {
                    Directory.CreateDirectory(fileDir);
                }
                if (Timeline.Timeline.playbackTime == Timeline.Timeline.duration)
                {
                    cycle = true;
                    start_sampled = false;
                    Logger.LogInfo("finish!!!!!!!!!\n\n\n\n");
                    // 掃完才換掉舊檔，掃描失敗或中途停止時舊資料還在
                    string tempPath = filePath + ".tmp";
                    using (StreamWriter writer = File.CreateText(tempPath))
                    {
                        writer.WriteLine("New");
                        foreach (Action_data data in action_list)
                        {
                            writer.WriteLine(data.charas_name);
                            Logger.LogInfo(data.inserts.Count());
                            for (int i = 0; i < data.inserts.Count(); i++)
                            {
                                writer.WriteLine(string.Join("/",
                                    Inv(data.inserts[i]), Inv(data.surges[i]), Inv(data.sways[i]),
                                    Inv(data.twists[i]), Inv(data.rolls[i]), Inv(data.pitchs[i]),
                                    Inv(play_times[i]), Inv(Timeline.Timeline.duration), Inv(data.bodywidths[i]),
                                    Inv(data.blowjob_inserts[i]), Inv(data.blowjob_surges[i]), Inv(data.blowjob_sways[i]),
                                    Inv(data.blowjob_twists[i]), Inv(data.blowjob_rolls[i]), Inv(data.blowjob_pitchs[i]),
                                    Inv(data.breastsex_inserts[i]), Inv(data.breastsex_surges[i]), Inv(data.breastsex_sways[i]),
                                    Inv(data.breastsex_twists[i]), Inv(data.breastsex_rolls[i]), Inv(data.breastsex_pitchs[i]),
                                    Inv(data.handjobL_inserts[i]), Inv(data.handjobL_surges[i]), Inv(data.handjobL_sways[i]),
                                    Inv(data.handjobL_twists[i]), Inv(data.handjobL_rolls[i]), Inv(data.handjobL_pitchs[i]),
                                    Inv(data.handjobR_inserts[i]), Inv(data.handjobR_surges[i]), Inv(data.handjobR_sways[i]),
                                    Inv(data.handjobR_twists[i]), Inv(data.handjobR_rolls[i]), Inv(data.handjobR_pitchs[i]),
                                    Inv(data.thighsex_inserts[i]), Inv(data.thighsex_surges[i]), Inv(data.thighsex_sways[i]),
                                    Inv(data.thighsex_twists[i]), Inv(data.thighsex_rolls[i]), Inv(data.thighsex_pitchs[i]),
                                    Inv(data.buttsex_inserts[i]), Inv(data.buttsex_surges[i]), Inv(data.buttsex_sways[i]),
                                    Inv(data.buttsex_twists[i]), Inv(data.buttsex_rolls[i]), Inv(data.buttsex_pitchs[i]),
                                    Inv(data.footjobL_inserts[i]), Inv(data.footjobL_surges[i]), Inv(data.footjobL_sways[i]),
                                    Inv(data.footjobL_twists[i]), Inv(data.footjobL_rolls[i]), Inv(data.footjobL_pitchs[i]),
                                    Inv(data.footjobR_inserts[i]), Inv(data.footjobR_surges[i]), Inv(data.footjobR_sways[i]),
                                    Inv(data.footjobR_twists[i]), Inv(data.footjobR_rolls[i]), Inv(data.footjobR_pitchs[i]),
                                    Inv(data.footjobB_inserts[i]), Inv(data.footjobB_surges[i]), Inv(data.footjobB_sways[i]),
                                    Inv(data.footjobB_twists[i]), Inv(data.footjobB_rolls[i]), Inv(data.footjobB_pitchs[i]),
                                    Inv(data.armpitL_inserts[i]), Inv(data.armpitL_surges[i]), Inv(data.armpitL_sways[i]),
                                    Inv(data.armpitL_twists[i]), Inv(data.armpitL_rolls[i]), Inv(data.armpitL_pitchs[i]),
                                    Inv(data.armpitR_inserts[i]), Inv(data.armpitR_surges[i]), Inv(data.armpitR_sways[i]),
                                    Inv(data.armpitR_twists[i]), Inv(data.armpitR_rolls[i]), Inv(data.armpitR_pitchs[i])
                                    ));
                            }
                        }
                    }
                    if (File.Exists(filePath)) File.Replace(tempPath, filePath, null);
                    else File.Move(tempPath, filePath);
                    // Notify only after the writer closes so WPF reads a complete new sample.
                    if (link) SendSceneMessage(BuildSceneMessage(filePath, 0, interval_time));
                }
            }
        }

        private void ReceiveClient()
        {
            Socket current = null;
            Decoder decoder = null;
            StringBuilder pending = new StringBuilder();
            char[] chars = new char[Encoding.UTF8.GetMaxCharCount(buffer.Length)];
            while (!end)
            {
                if (autorelink.Value) { Link_server(); }
                Socket sock = clientSocket;
                if (sock != null && sock.Connected)
                {
                    // 換了連線就丟掉上一條連線沒收完的半則訊息
                    if (!ReferenceEquals(sock, current))
                    {
                        current = sock;
                        decoder = Encoding.UTF8.GetDecoder();
                        pending.Length = 0;
                    }
                    try
                    {
                        int bytesRead = sock.Receive(buffer);
                        if (bytesRead == 0)   // 對端正常關閉,別讓迴圈空轉
                        {
                            Logger.LogInfo("Server closed connection.");
                            DropConnection(sock);
                            continue;
                        }
                        // 一次 Receive 可能有好幾則指令，也可能只有半則，照換行切開
                        pending.Append(chars, 0, decoder.GetChars(buffer, 0, bytesRead, chars, 0));
                        EnqueueLines(pending);
                    }
                    catch (Exception e)
                    {
                        // 不設 link = false 的話 autorelink 永遠不會重連
                        Logger.LogInfo("ReceiveClient error: " + e.Message);
                        DropConnection(sock);
                    }
                }
                else
                {
                    Thread.Sleep(10);   // 沒連線時別空轉燒 CPU
                }
            }
        }

        // 只關這條連線；主執行緒的 connect 按鈕可能已經換上新的 socket
        private static void DropConnection(Socket sock)
        {
            try { sock.Close(); } catch { }
            if (ReferenceEquals(clientSocket, sock)) link = false;
        }

        private void EnqueueLines(StringBuilder pending)
        {
            string text = pending.ToString();
            int start = 0, newline;
            while ((newline = text.IndexOf('\n', start)) >= 0)
            {
                string line = text.Substring(start, newline - start).TrimEnd('\r');
                if (line.Length > 0) pending_commands.Enqueue(line);
                start = newline + 1;
            }
            pending.Remove(0, start);
        }

        private void ProcessPendingCommands()
        {
            while (pending_commands.TryDequeue(out string command))
            {
                try { HandleCommand(command); }
                catch (Exception e) { Logger.LogInfo("command error: " + e.Message); }
            }
        }

        private void HandleCommand(string receivedData)
        {
            string[] get = receivedData.Split(new[] { ':' }, 2);
            if (!int.TryParse(get[0], out int way))
            {
                Logger.LogInfo("ReceiveClient invalid command.");
                return;
            }
            if (way == 0)
            {
                if (Timeline.Timeline.isPlaying) { Timeline.Timeline.Pause(); }
                else { Timeline.Timeline.Play(); }
            }
            else if (way == 1)
            {
                float settime = (float)0.1 * float.Parse(get[1]);
                Timeline.Timeline.Seek(settime);
            }
            else if (way == 2)
            {
                string chara_root = FindRoot(get[1], "chaF_", "chaM_", "chaP_");
                TreeNodeObject node = chara_root == null ? null : FindTreeNode(chara_root);
                if (node == null) { Logger.LogInfo("chara not found: " + get[1]); return; }
                node.Select();
            }
            else if (way == 3 || way == 4)
            {
                string charas = get[1];//Kyoka Jiro(chaF_001)-Haruno Chika(chaM_001)
                string female_root = FindRoot(charas, "chaF_");
                string male_root = FindRoot(charas, "chaM_", "chaP_");
                TreeNodeObject female_node = female_root == null ? null : FindTreeNode(female_root);
                TreeNodeObject male_node = male_root == null ? null : FindTreeNode(male_root);
                if (female_node == null || male_node == null) { Logger.LogInfo("pair not found: " + charas); return; }
                female_node.SetVisible(way == 3);
                male_node.SetVisible(way == 3);
            }
            else if (way == 5)
            {
                string profileKey = get.Length > 1 ? get[1] : "";
                Logger.LogInfo("profile command 5 received: key=" + (string.IsNullOrEmpty(profileKey) ? "<none>" : profileKey));
                // 沒載入場景就丟掉，不然請求會留著，存進使用者下一張載入的卡片
                if (scene_path == "no")
                    Logger.LogInfo("profile command 5 ignored: no scene is loaded");
                else if (!TrySetCurrentProfileKey(profileKey))
                    Logger.LogInfo("Invalid profile key received.");
                else
                {
                    RequestProfileSave();
                    Logger.LogInfo("profile command 5 accepted; card save queued");
                }
            }
        }

        // 從「名字(chaF_001)-名字(chaM_001)」這類字串取出 8 個字元的 root，前綴照順序找
        private static string FindRoot(string text, params string[] prefixes)
        {
            foreach (string prefix in prefixes)
            {
                int start = text.IndexOf(prefix);
                if (start >= 0 && start + 8 <= text.Length) return text.Substring(start, 8);
            }
            return null;
        }

        // chaP_ 沒有角色物件可找，改用陰莖節點最上層的父節點代表整個自訂男方
        private static TreeNodeObject FindTreeNode(string root)
        {
            if (root == PartnerRoot)
            {
                if (!PartnerReady()) return null;
                TreeNodeObject node = partner_nodes[0].treeNodeObject;
                while (node.parent != null) node = node.parent;
                return node;
            }
            GameObject chara_object = GameObject.Find(root);
            Studio.GuideObjectManager guideObjectManager = Singleton<Studio.GuideObjectManager>.Instance;
            if (guideObjectManager == null || chara_object == null) return null;
            Dictionary<Transform, GuideObject> dicGuideObject = Traverse.Create(guideObjectManager).Field("dicGuideObject").GetValue<Dictionary<Transform, GuideObject>>();
            GuideBase[] chara_guide = Traverse.Create(dicGuideObject[chara_object.transform]).Field("guide").GetValue<GuideBase[]>();
            return (chara_guide[11] as GuideSelect).treeNodeObject;
        }

        void OnDestroy()
        {
            end = true;
            try { clientSocket?.Close(); } catch { }   // 踹醒卡在 Receive block 的監聽執行緒
        }
    }
}
