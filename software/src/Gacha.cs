using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;

namespace RagdollClack
{
    internal sealed class GachaItem
    {
        public string Id;
        public string Name;
        public int Rarity; // 0=N, 1=R, 2=SR, 3=SSR, 4=UR
        public string Icon = "🎁";
        public string Desc = "";
        public string WearableSlot = ""; // "", "headtop", "glasses", "ear", "headphones"
        public string VisualKey = "";
        public BitmapImage CustomImage;
        public AccessoryVariants Variants;
        public bool HasVariants { get { return Variants != null && Variants.Count > 1; } }
        public string DisplayName(int appearance) { return HasVariants && appearance > 1 ? Name + " #" + appearance : Name; }

        public bool IsWearable
        {
            get { return !string.IsNullOrEmpty(WearableSlot); }
        }
    }

    internal sealed class GachaRollResult
    {
        public GachaItem Item;
        public bool IsNew;
        public int NewCount;
        public int AppearanceNumber = 1;
    }

    internal enum AccessoryAnchor { Head = 0, Body = 1, LeftPaw = 2, RightPaw = 3, BehindBody = 4 }

    internal sealed class AccessoryPlacement
    {
        public const double CanvasSize = 640.0;
        public const double MinScale = 0.35;
        public const double MaxScale = 3.0;
        public const double DefaultScale = 1.0;
        public readonly double X;
        public readonly double Y;
        public readonly AccessoryAnchor Anchor;
        public bool FollowBody { get { return Anchor == AccessoryAnchor.Body; } } // Keep older saves and builds compatible.
        public readonly double Angle;
        public readonly double Scale;
        public readonly double ScaleX;
        public readonly double ScaleY;

        public AccessoryPlacement(double x, double y, AccessoryAnchor anchor = AccessoryAnchor.Head, double angle = 0, double scale = DefaultScale, double? scaleX = null, double? scaleY = null)
        {
            X = ClampCoordinate(x);
            Y = ClampCoordinate(y);
            Anchor = anchor;
            Angle = NormalizeAngle(angle);
            double baseScale = NormalizeScale(scale);
            ScaleX = NormalizeScale(scaleX.HasValue ? scaleX.Value : baseScale);
            ScaleY = NormalizeScale(scaleY.HasValue ? scaleY.Value : baseScale);
            Scale = NormalizeScale((ScaleX + ScaleY) * 0.5);
        }

        private static double NormalizeScale(double scale)
        {
            if (double.IsNaN(scale) || double.IsInfinity(scale) || scale <= 0) return DefaultScale;
            return Math.Max(MinScale, Math.Min(MaxScale, scale));
        }

        private static double NormalizeAngle(double angle)
        {
            if (double.IsNaN(angle) || double.IsInfinity(angle)) return 0;
            angle %= 360;
            if (angle > 180) return angle - 360;
            if (angle < -180) return angle + 360;
            return angle;
        }

        private static double ClampCoordinate(double value)
        {
            if (double.IsNaN(value) || double.IsInfinity(value)) return CanvasSize * 0.5;
            return Math.Max(0, Math.Min(CanvasSize, value));
        }
    }

    internal sealed class EquippedAccessoryEntry
    {
        public string Id = "";
        public int AppearanceNumber = 1;
    }

    internal sealed class GachaSaveData
    {
        public long TotalKeys = 0;
        public long TotalClicks = 0;
        public long TodayCount = 0;
        public string TodayDate = "";
        public int ChargeProgress = 0;
        public int TotalBoxesEarned = 0;
        public int UnopenedBoxes = 0;
        public int PitySr = 0;
        public int PitySsr = 0;
        public string EquippedAccessoryId = "";
        public int EquippedAppearanceNumber = 1;
        public List<EquippedAccessoryEntry> EquippedAccessories = new List<EquippedAccessoryEntry>();
        // Per-cat independent outfits: Cat ID -> ordered list of equipped accessories
        public Dictionary<string, List<EquippedAccessoryEntry>> EquippedByCat =
            new Dictionary<string, List<EquippedAccessoryEntry>>(StringComparer.OrdinalIgnoreCase);
        public Dictionary<string, Dictionary<string, int>> VariantInventory = new Dictionary<string, Dictionary<string, int>>(StringComparer.OrdinalIgnoreCase);
        // Cat ID -> accessory ID -> anchor in the cat pack's unscaled 640 x 640 coordinates.
        public Dictionary<string, Dictionary<string, AccessoryPlacement>> AccessoryPlacements =
            new Dictionary<string, Dictionary<string, AccessoryPlacement>>(StringComparer.OrdinalIgnoreCase);
        public bool ShowMiniCounter = false;
        public Dictionary<string, int> Inventory = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
    }

    internal sealed class GachaEngine
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
        private const int DefaultDropPityThreshold = 2888;
        private const double DefaultDropChancePerInput = 0.001;
        private readonly Random _rng;
        private readonly string _savePath;
        private readonly string _poolDir;
        private string _activeCatId = "agou";
        private bool _hasExplicitPerCatOutfits = false;
        private int _dropPityThreshold;

        public readonly List<GachaItem> Pool = new List<GachaItem>();
        public readonly Dictionary<string, GachaItem> ById = new Dictionary<string, GachaItem>(StringComparer.OrdinalIgnoreCase);
        public int[] StarterThresholds = new[] { 100, 200, 300 };
        public double DropChancePerInput { get; private set; }
        public int PitySrLimit = 15;
        public int PitySsrLimit = 50;
        public int[] RarityWeights = new[] { 620, 235, 110, 30, 5 };

        public GachaSaveData SaveData = new GachaSaveData();
        public bool ReadOnlyMode = false;
        private bool _dirty = false;
        private double _dirtyAge = 0;

        public static readonly string[] RarityLabels = { "N 普通", "R 稀有", "SR 史诗", "SSR 传说", "UR 典藏" };
        public static readonly string[] RarityShort = { "N", "R", "SR", "SSR", "UR" };
        public static readonly Color[] RarityColors =
        {
            Color.FromRgb(186, 194, 210), // N
            Color.FromRgb(88, 196, 255),  // R
            Color.FromRgb(196, 132, 255), // SR
            Color.FromRgb(255, 204, 78),  // SSR
            Color.FromRgb(255, 108, 178)  // UR
        };

        public GachaEngine(string baseDir) : this(baseDir, baseDir, new Random()) { }

        public GachaEngine(string softwareDir, string dataDir) : this(softwareDir, dataDir, new Random()) { }

        internal GachaEngine(string baseDir, Random rng) : this(baseDir, baseDir, rng) { }

        internal GachaEngine(string softwareDir, string dataDir, Random rng)
        {
            _rng = rng;
            _savePath = System.IO.Path.Combine(dataDir, "gacha_save.json");
            _poolDir = System.IO.Path.Combine(System.IO.Path.Combine(softwareDir, "packs"), "gacha");
            LoadPool();
            LoadSave();
            EnsureTodayDate();
        }

        public int CurrentDropLimit
        {
            get
            {
                return IsStarterBoost ? Math.Max(10, StarterThresholds[SaveData.TotalBoxesEarned]) : _dropPityThreshold;
            }
        }

        public string DropChanceText
        {
            get { return DropChancePerInput.ToString("0.##%", CultureInfo.InvariantCulture); }
        }

        public bool IsStarterBoost
        {
            get { return StarterThresholds != null && SaveData.TotalBoxesEarned < StarterThresholds.Length; }
        }

        public long TotalAllInputs
        {
            get { return SaveData.TotalKeys + SaveData.TotalClicks; }
        }

        public int CollectedUniqueCount
        {
            get
            {
                int c = 0;
                for (int i = 0; i < Pool.Count; i++)
                    if (GetCount(Pool[i].Id) > 0) c++;
                return c;
            }
        }

        public string ActiveCatId { get { return _activeCatId; } }

        private string ResolveCatId(string catId)
        {
            if (!string.IsNullOrEmpty(catId)) return catId;
            return !string.IsNullOrEmpty(_activeCatId) ? _activeCatId : "agou";
        }

        public void SetActiveCatId(string catId)
        {
            if (string.IsNullOrEmpty(catId)) return;
            _activeCatId = catId;
            // Smooth 1-time migration from legacy global EquippedAccessories onto the initial active cat
            if (!_hasExplicitPerCatOutfits)
            {
                _hasExplicitPerCatOutfits = true;
                if (SaveData.EquippedByCat == null)
                    SaveData.EquippedByCat = new Dictionary<string, List<EquippedAccessoryEntry>>(StringComparer.OrdinalIgnoreCase);
                if (SaveData.EquippedByCat.Count == 0 && SaveData.EquippedAccessories != null && SaveData.EquippedAccessories.Count > 0)
                {
                    SaveData.EquippedByCat[_activeCatId] = CloneEquipped(SaveData.EquippedAccessories);
                }
            }
            SyncLegacyEquippedFields();
        }

        private List<EquippedAccessoryEntry> GetRawCatEquippedList(string catId, bool createIfMissing)
        {
            if (SaveData.EquippedByCat == null)
                SaveData.EquippedByCat = new Dictionary<string, List<EquippedAccessoryEntry>>(StringComparer.OrdinalIgnoreCase);
            string key = ResolveCatId(catId);
            if (!_hasExplicitPerCatOutfits && SaveData.EquippedByCat.Count == 0 &&
                SaveData.EquippedAccessories != null && SaveData.EquippedAccessories.Count > 0)
            {
                _hasExplicitPerCatOutfits = true;
                SaveData.EquippedByCat[ResolveCatId(null)] = CloneEquipped(SaveData.EquippedAccessories);
            }
            List<EquippedAccessoryEntry> list;
            if (!SaveData.EquippedByCat.TryGetValue(key, out list) || list == null)
            {
                if (!createIfMissing) return null;
                list = new List<EquippedAccessoryEntry>();
                SaveData.EquippedByCat[key] = list;
            }
            return list;
        }

        public GachaItem EquippedItem
        {
            get
            {
                var worn = GetEquippedEntries();
                if (worn.Count == 0) return null;
                GachaItem item;
                return ById.TryGetValue(worn[worn.Count - 1].Id, out item) ? item : null;
            }
        }

        public List<EquippedAccessoryEntry> GetEquippedEntries(string catId = null)
        {
            var result = new List<EquippedAccessoryEntry>();
            var list = GetRawCatEquippedList(catId, createIfMissing: false);
            if (list == null) return result;
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < list.Count; i++)
            {
                var entry = list[i];
                if (entry == null || string.IsNullOrEmpty(entry.Id)) continue;
                GachaItem item;
                int appNum = Math.Max(1, entry.AppearanceNumber);
                if (!ById.TryGetValue(entry.Id, out item) || !item.IsWearable) continue;
                if (item.Variants == null || item.Variants.Find(appNum) == null) appNum = 1;
                if (GetAppearanceCount(item.Id, appNum) <= 0) continue;
                if (!seen.Add(item.Id)) continue;
                result.Add(new EquippedAccessoryEntry { Id = item.Id, AppearanceNumber = appNum });
            }
            return result;
        }

        public int GetEquippedAppearance(string itemId, string catId = null)
        {
            if (string.IsNullOrEmpty(itemId)) return 0;
            var worn = GetEquippedEntries(catId);
            for (int i = 0; i < worn.Count; i++)
                if (string.Equals(worn[i].Id, itemId, StringComparison.OrdinalIgnoreCase))
                    return worn[i].AppearanceNumber;
            return 0;
        }

        public bool IsEquipped(string itemId, string catId = null)
        {
            return GetEquippedAppearance(itemId, catId) > 0;
        }

        public bool IsEquipped(string itemId, int appearanceNumber, string catId = null)
        {
            return GetEquippedAppearance(itemId, catId) == Math.Max(1, appearanceNumber);
        }

        private void SyncLegacyEquippedFields()
        {
            var list = GetRawCatEquippedList(_activeCatId, createIfMissing: false);
            SaveData.EquippedAccessories = CloneEquipped(list);
            if (list != null && list.Count > 0)
            {
                var last = list[list.Count - 1];
                SaveData.EquippedAccessoryId = last.Id ?? "";
                SaveData.EquippedAppearanceNumber = Math.Max(1, last.AppearanceNumber);
            }
            else
            {
                SaveData.EquippedAccessoryId = "";
                SaveData.EquippedAppearanceNumber = 1;
            }
        }

        private static List<EquippedAccessoryEntry> CloneEquipped(List<EquippedAccessoryEntry> source)
        {
            var copy = new List<EquippedAccessoryEntry>();
            if (source == null) return copy;
            for (int i = 0; i < source.Count; i++)
            {
                var e = source[i];
                if (e != null) copy.Add(new EquippedAccessoryEntry { Id = e.Id, AppearanceNumber = e.AppearanceNumber });
            }
            return copy;
        }

        public int GetCount(string itemId)
        {
            int n = 0;
            if (itemId != null) SaveData.Inventory.TryGetValue(itemId, out n);
            Dictionary<string, int> variants;
            if (itemId != null && SaveData.VariantInventory.TryGetValue(itemId, out variants))
                foreach (var pair in variants) { int appearance; if (int.TryParse(pair.Key, out appearance) && appearance > 1 && pair.Value > 0) n += pair.Value; }
            return n;
        }

        public int GetAppearanceCount(string itemId, int appearance)
        {
            if (appearance <= 1) { int n; return itemId != null && SaveData.Inventory.TryGetValue(itemId, out n) ? Math.Max(0, n) : 0; }
            Dictionary<string, int> variants; int count;
            return itemId != null && SaveData.VariantInventory.TryGetValue(itemId, out variants) && variants.TryGetValue(appearance.ToString(CultureInfo.InvariantCulture), out count) ? Math.Max(0, count) : 0;
        }

        private void SetAppearanceCount(string itemId, int appearance, int count)
        {
            count = Math.Max(0, count);
            if (appearance <= 1) { SaveData.Inventory[itemId] = count; return; }
            Dictionary<string, int> variants;
            if (!SaveData.VariantInventory.TryGetValue(itemId, out variants))
            {
                variants = new Dictionary<string, int>();
                SaveData.VariantInventory[itemId] = variants;
            }
            variants[appearance.ToString(CultureInfo.InvariantCulture)] = count;
        }


        public void ReloadPool()
        {
            LoadPool();
        }

        private void LoadPool()
        {
            Pool.Clear();
            ById.Clear();
            _dropPityThreshold = DefaultDropPityThreshold;
            DropChancePerInput = DefaultDropChancePerInput;
            string poolPath = System.IO.Path.Combine(_poolDir, "pool.json");
            if (!File.Exists(poolPath)) return;
            try
            {
                var d = Json.Deserialize<Dictionary<string, object>>(File.ReadAllText(poolPath, Encoding.UTF8));
                if (d == null) return;

                int[] st = GetIntArr(d, "starterThresholds");
                if (st != null && st.Length > 0) StarterThresholds = st;
                int dropLimit = GetInt(d, "dropPityThreshold", DefaultDropPityThreshold);
                if (dropLimit > 0) _dropPityThreshold = dropLimit;
                double dropChance = GetDouble(d, "dropChancePerInput", DefaultDropChancePerInput);
                if (dropChance >= 0.0 && dropChance <= 1.0) DropChancePerInput = dropChance;
                PitySrLimit = Math.Max(2, GetInt(d, "pitySr", 15));
                PitySsrLimit = Math.Max(5, GetInt(d, "pitySsr", 50));
                int[] rw = GetIntArr(d, "rarityWeights");
                if (rw != null && rw.Length == 5) RarityWeights = rw;

                object itemsObj;
                if (d.TryGetValue("items", out itemsObj))
                {
                    var list = itemsObj as System.Collections.IList;
                    if (list != null)
                    {
                        string imgDir = System.IO.Path.Combine(_poolDir, "items");
                        for (int i = 0; i < list.Count; i++)
                        {
                            var it = list[i] as Dictionary<string, object>;
                            if (it == null) continue;
                            string id = GetStr(it, "id", null);
                            if (string.IsNullOrEmpty(id)) continue;
                            var gi = new GachaItem
                            {
                                Id = id,
                                Name = GetStr(it, "name", id),
                                Rarity = Math.Max(0, Math.Min(4, GetInt(it, "rarity", 0))),
                                Icon = GetStr(it, "icon", "🎁"),
                                Desc = GetStr(it, "desc", ""),
                                WearableSlot = GetStr(it, "wearableSlot", ""),
                                VisualKey = GetStr(it, "visualKey", "")
                            };
                            string customPng = System.IO.Path.Combine(imgDir, id + ".png");
                            if (File.Exists(customPng))
                            {
                                try
                                {
                                    var bmp = new BitmapImage();
                                    bmp.BeginInit();
                                    bmp.UriSource = new Uri(customPng, UriKind.Absolute);
                                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                                    bmp.EndInit();
                                    bmp.Freeze();
                                    gi.CustomImage = bmp;
                                }
                                catch { }
                            }
                            Pool.Add(gi);
                            ById[gi.Id] = gi;
                        }
                    }
                }
            }
            catch { }
            AccessoryVariants.Load(_poolDir, ById);
        }

        private void LoadSave()
        {
            SaveData = new GachaSaveData();
            try
            {
                var d = AtomicFile.TryReadWithBackup<Dictionary<string, object>>(
                    _savePath,
                    raw => Json.Deserialize<Dictionary<string, object>>(raw));
                if (d == null) return;
                SaveData.TotalKeys = GetLong(d, "TotalKeys", 0);
                SaveData.TotalClicks = GetLong(d, "TotalClicks", 0);
                SaveData.TodayCount = GetLong(d, "TodayCount", 0);
                SaveData.TodayDate = GetStr(d, "TodayDate", "");
                SaveData.ChargeProgress = GetInt(d, "ChargeProgress", 0);
                SaveData.TotalBoxesEarned = GetInt(d, "TotalBoxesEarned", 0);
                SaveData.UnopenedBoxes = GetInt(d, "UnopenedBoxes", 0);
                SaveData.PitySr = GetInt(d, "PitySr", 0);
                SaveData.PitySsr = GetInt(d, "PitySsr", 0);
                SaveData.EquippedAccessoryId = GetStr(d, "EquippedAccessoryId", "");
                SaveData.EquippedAppearanceNumber = Math.Max(1, GetInt(d, "EquippedAppearanceNumber", 1));
                LoadEquippedAccessories(d);
                SaveData.ShowMiniCounter = GetBool(d, "ShowMiniCounter", false);
                LoadAccessoryPlacements(d);

                object invObj;
                if (d.TryGetValue("Inventory", out invObj))
                {
                    var invDict = invObj as Dictionary<string, object>;
                    if (invDict != null)
                    {
                        foreach (var kv in invDict)
                        {
                            try { SaveData.Inventory[kv.Key] = Convert.ToInt32(kv.Value); } catch { }
                        }
                    }
                }
                object variantObj;
                if (d.TryGetValue("VariantInventory", out variantObj))
                {
                    var variantMap = variantObj as Dictionary<string, object>;
                    if (variantMap != null) foreach (var item in variantMap)
                    {
                        var appearances = item.Value as Dictionary<string, object>;
                        if (appearances == null) continue;
                        var counts = new Dictionary<string, int>();
                        foreach (var appearance in appearances)
                        { int number, count; if (int.TryParse(appearance.Key, out number) && number > 1 && int.TryParse(Convert.ToString(appearance.Value), out count) && count > 0) counts[number.ToString(CultureInfo.InvariantCulture)] = count; }
                        if (counts.Count > 0) SaveData.VariantInventory[item.Key] = counts;
                    }
                }
            }
            catch { }
        }

        private static List<EquippedAccessoryEntry> ParseEquippedEntryArray(object eqObj)
        {
            var list = new List<EquippedAccessoryEntry>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rawList = eqObj as object[];
            if (rawList != null)
            {
                for (int i = 0; i < rawList.Length; i++)
                {
                    var map = rawList[i] as Dictionary<string, object>;
                    if (map == null) continue;
                    string id = GetStr(map, "Id", "");
                    int appNum = Math.Max(1, GetInt(map, "AppearanceNumber", 1));
                    if (!string.IsNullOrEmpty(id) && seen.Add(id))
                        list.Add(new EquippedAccessoryEntry { Id = id, AppearanceNumber = appNum });
                }
            }
            else
            {
                var arrList = eqObj as System.Collections.ArrayList;
                if (arrList != null)
                {
                    for (int i = 0; i < arrList.Count; i++)
                    {
                        var map = arrList[i] as Dictionary<string, object>;
                        if (map == null) continue;
                        string id = GetStr(map, "Id", "");
                        int appNum = Math.Max(1, GetInt(map, "AppearanceNumber", 1));
                        if (!string.IsNullOrEmpty(id) && seen.Add(id))
                            list.Add(new EquippedAccessoryEntry { Id = id, AppearanceNumber = appNum });
                    }
                }
            }
            return list;
        }

        private void LoadEquippedAccessories(Dictionary<string, object> data)
        {
            SaveData.EquippedAccessories.Clear();
            if (SaveData.EquippedByCat == null)
                SaveData.EquippedByCat = new Dictionary<string, List<EquippedAccessoryEntry>>(StringComparer.OrdinalIgnoreCase);
            else
                SaveData.EquippedByCat.Clear();
            _hasExplicitPerCatOutfits = false;

            object byCatObj;
            if (data.TryGetValue("EquippedByCat", out byCatObj))
            {
                var catMap = byCatObj as Dictionary<string, object>;
                if (catMap != null)
                {
                    _hasExplicitPerCatOutfits = true;
                    foreach (var kv in catMap)
                    {
                        if (string.IsNullOrEmpty(kv.Key)) continue;
                        SaveData.EquippedByCat[kv.Key] = ParseEquippedEntryArray(kv.Value);
                    }
                    SyncLegacyEquippedFields();
                    return;
                }
            }

            object eqObj;
            if (data.TryGetValue("EquippedAccessories", out eqObj))
            {
                SaveData.EquippedAccessories = ParseEquippedEntryArray(eqObj);
                return;
            }
            if (!string.IsNullOrEmpty(SaveData.EquippedAccessoryId))
            {
                SaveData.EquippedAccessories.Add(new EquippedAccessoryEntry
                {
                    Id = SaveData.EquippedAccessoryId,
                    AppearanceNumber = Math.Max(1, SaveData.EquippedAppearanceNumber)
                });
            }
        }

        private void LoadAccessoryPlacements(Dictionary<string, object> data)
        {
            object value;
            if (!data.TryGetValue("AccessoryPlacements", out value)) return;
            var cats = value as Dictionary<string, object>;
            if (cats == null) return;

            foreach (var cat in cats)
            {
                var items = cat.Value as Dictionary<string, object>;
                if (string.IsNullOrEmpty(cat.Key) || items == null) continue;
                var placements = new Dictionary<string, AccessoryPlacement>(StringComparer.OrdinalIgnoreCase);
                foreach (var item in items)
                {
                    var entry = item.Value as Dictionary<string, object>;
                    double x, y;
                    if (string.IsNullOrEmpty(item.Key) || entry == null ||
                        !TryReadFiniteNumber(entry, "X", out x) || !TryReadFiniteNumber(entry, "Y", out y)) continue;
                    double angle;
                    if (!TryReadFiniteNumber(entry, "Angle", out angle)) angle = 0;
                    double scale;
                    if (!TryReadFiniteNumber(entry, "Scale", out scale)) scale = AccessoryPlacement.DefaultScale;
                    double scaleX, scaleY;
                    bool hasSx = TryReadFiniteNumber(entry, "ScaleX", out scaleX);
                    bool hasSy = TryReadFiniteNumber(entry, "ScaleY", out scaleY);
                    AccessoryAnchor anchor;
                    if (!Enum.TryParse(GetStr(entry, "Anchor", ""), true, out anchor) || !Enum.IsDefined(typeof(AccessoryAnchor), anchor))
                        anchor = GetBool(entry, "FollowBody", false) ? AccessoryAnchor.Body : AccessoryAnchor.Head;
                    placements[item.Key] = new AccessoryPlacement(x, y, anchor, angle, scale, hasSx ? (double?)scaleX : null, hasSy ? (double?)scaleY : null);
                }
                if (placements.Count > 0) SaveData.AccessoryPlacements[cat.Key] = placements;
            }
        }

        private static bool TryReadFiniteNumber(Dictionary<string, object> entry, string key, out double number)
        {
            number = 0;
            object value;
            return entry.TryGetValue(key, out value) && value != null &&
                double.TryParse(Convert.ToString(value, CultureInfo.InvariantCulture), NumberStyles.Float,
                    CultureInfo.InvariantCulture, out number) && !double.IsInfinity(number) && !double.IsNaN(number);
        }

        public bool SaveNow()
        {
            _dirtyAge = 0;
            if (ReadOnlyMode) { _dirty = false; return true; }
            bool ok = AtomicFile.WriteTextAtomic(_savePath, Json.Serialize(SaveData), keepBackup: true);
            if (ok) _dirty = false;
            return ok;
        }

        public void TickAutoSave(double dt)
        {
            if (!_dirty) return;
            _dirtyAge += dt;
            if (_dirtyAge >= 4.0) SaveNow();
        }

        private void EnsureTodayDate()
        {
            string today = DateTime.Now.ToString("yyyy-MM-dd");
            if (!string.Equals(SaveData.TodayDate, today, StringComparison.Ordinal))
            {
                SaveData.TodayDate = today;
                SaveData.TodayCount = 0;
            }
        }

        /// <summary>
        /// Record 1 real keystroke or mouse click. Returns true if a new blind box just dropped!
        /// </summary>
        public bool RecordInput(bool isKey)
        {
            EnsureTodayDate();
            if (isKey) SaveData.TotalKeys++;
            else SaveData.TotalClicks++;
            SaveData.TodayCount++;
            SaveData.ChargeProgress++;
            _dirty = true;

            // Starter boxes are fixed. In normal rounds, reaching the limit skips the random roll.
            bool dropped = SaveData.ChargeProgress >= CurrentDropLimit ||
                (!IsStarterBoost && _rng.NextDouble() < DropChancePerInput);
            if (!dropped) return false;

            SaveData.ChargeProgress = 0;
            SaveData.TotalBoxesEarned++;
            SaveData.UnopenedBoxes++;
            SaveNow();
            return true;
        }

        public List<GachaRollResult> OpenBoxes(int requestedCount)
        {
            var results = new List<GachaRollResult>();
            if (Pool.Count == 0 || SaveData.UnopenedBoxes <= 0) return results;
            int n = Math.Min(requestedCount, SaveData.UnopenedBoxes);
            for (int i = 0; i < n; i++)
            {
                SaveData.UnopenedBoxes--;
                SaveData.PitySr++;
                SaveData.PitySsr++;

                int rarity = RollRarity();
                if (SaveData.PitySsr >= PitySsrLimit && rarity < 3) rarity = 3;
                else if (SaveData.PitySr >= PitySrLimit && rarity < 2) rarity = 2;

                if (rarity >= 3) { SaveData.PitySsr = 0; SaveData.PitySr = 0; }
                else if (rarity >= 2) { SaveData.PitySr = 0; }

                var item = PickRandomOfRarity(rarity);
                if (item != null)
                {
                    int appearance = item.Variants == null ? 1 : item.Variants.Roll(_rng);
                    int prev = GetCount(item.Id);
                    int previousAppearanceCount = GetAppearanceCount(item.Id, appearance);
                    SetAppearanceCount(item.Id, appearance, previousAppearanceCount + 1);
                    results.Add(new GachaRollResult
                    {
                        Item = item,
                        IsNew = (prev == 0),
                        NewCount = prev + 1,
                        AppearanceNumber = appearance
                    });
                }
            }
            SaveNow();
            return results;
        }

        public AccessoryPlacement GetAccessoryPlacement(string catId, string itemId)
        {
            Dictionary<string, AccessoryPlacement> items;
            AccessoryPlacement placement;
            return !string.IsNullOrEmpty(catId) && !string.IsNullOrEmpty(itemId) &&
                SaveData.AccessoryPlacements.TryGetValue(catId, out items) && items.TryGetValue(itemId, out placement)
                ? placement : null;
        }

        private static IEnumerable<int> AppearanceNumbers(GachaItem item)
        {
            yield return 1;
            if (item != null && item.Variants != null)
                foreach (int number in item.Variants.Numbers) if (number > 1) yield return number;
        }

        public bool EquipAccessory(string itemId, string catId = null, AccessoryPlacement placement = null)
        { return EquipAccessory(itemId, 1, catId, placement); }

        public bool EquipAccessory(string itemId, int appearanceNumber, string catId = null, AccessoryPlacement placement = null)
        {
            itemId = itemId ?? "";
            string targetCat = ResolveCatId(catId);
            if (itemId.Length == 0)
            {
                return UnequipAllAccessories(targetCat);
            }

            GachaItem item;
            if (!ById.TryGetValue(itemId, out item) || !item.IsWearable || GetAppearanceCount(itemId, appearanceNumber) <= 0) return false;
            if (item.Variants == null || item.Variants.Find(appearanceNumber) == null) appearanceNumber = 1;
            itemId = item.Id;
            appearanceNumber = Math.Max(1, appearanceNumber);

            if (placement != null && string.IsNullOrEmpty(catId)) return false;

            _hasExplicitPerCatOutfits = true;
            var catList = GetRawCatEquippedList(targetCat, createIfMissing: true);
            var oldList = CloneEquipped(catList);
            AccessoryPlacement oldPlacement = null;
            Dictionary<string, AccessoryPlacement> items = null;
            if (placement != null)
            {
                oldPlacement = GetAccessoryPlacement(targetCat, itemId);
                if (!SaveData.AccessoryPlacements.TryGetValue(targetCat, out items))
                {
                    items = new Dictionary<string, AccessoryPlacement>(StringComparer.OrdinalIgnoreCase);
                    SaveData.AccessoryPlacements.Add(targetCat, items);
                }
                items[itemId] = placement;
            }

            bool updatedExisting = false;
            for (int i = 0; i < catList.Count; i++)
            {
                if (string.Equals(catList[i].Id, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    catList[i].Id = itemId;
                    catList[i].AppearanceNumber = appearanceNumber;
                    updatedExisting = true;
                    break;
                }
            }
            if (!updatedExisting)
            {
                catList.Add(new EquippedAccessoryEntry { Id = itemId, AppearanceNumber = appearanceNumber });
            }
            SyncLegacyEquippedFields();
            if (SaveNow()) return true;

            SaveData.EquippedByCat[targetCat] = oldList;
            SyncLegacyEquippedFields();
            if (items != null)
            {
                if (oldPlacement != null) items[itemId] = oldPlacement;
                else items.Remove(itemId);
                if (items.Count == 0) SaveData.AccessoryPlacements.Remove(targetCat);
            }
            return false;
        }

        public bool UnequipAccessory(string itemId, string catId = null)
        {
            string targetCat = ResolveCatId(catId);
            if (string.IsNullOrEmpty(itemId)) return UnequipAllAccessories(targetCat);
            var catList = GetRawCatEquippedList(targetCat, createIfMissing: false);
            if (catList == null || catList.Count == 0) return true;
            var oldList = CloneEquipped(catList);

            bool removed = false;
            for (int i = catList.Count - 1; i >= 0; i--)
            {
                if (string.Equals(catList[i].Id, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    catList.RemoveAt(i);
                    removed = true;
                }
            }
            if (!removed) return true;
            _hasExplicitPerCatOutfits = true;
            SyncLegacyEquippedFields();
            if (SaveNow()) return true;

            SaveData.EquippedByCat[targetCat] = oldList;
            SyncLegacyEquippedFields();
            return false;
        }

        public bool UnequipAllAccessories(string catId = null)
        {
            string targetCat = ResolveCatId(catId);
            _hasExplicitPerCatOutfits = true;
            var catList = GetRawCatEquippedList(targetCat, createIfMissing: true);
            var oldList = CloneEquipped(catList);

            catList.Clear();
            SyncLegacyEquippedFields();
            if (SaveNow()) return true;

            SaveData.EquippedByCat[targetCat] = oldList;
            SyncLegacyEquippedFields();
            return false;
        }

        // delta > 0 moves the accessory toward the front/top (higher draw index);
        // delta < 0 moves it toward the back/bottom (lower draw index).
        public bool MoveEquippedLayer(string itemId, int delta, string catId = null)
        {
            if (string.IsNullOrEmpty(itemId) || delta == 0) return false;
            string targetCat = ResolveCatId(catId);
            var valid = GetEquippedEntries(targetCat);
            int idx = -1;
            for (int i = 0; i < valid.Count; i++)
            {
                if (string.Equals(valid[i].Id, itemId, StringComparison.OrdinalIgnoreCase))
                {
                    idx = i;
                    break;
                }
            }
            if (idx < 0) return false;
            int target = Math.Max(0, Math.Min(valid.Count - 1, idx + delta));
            if (target == idx) return false;

            var oldList = CloneEquipped(GetRawCatEquippedList(targetCat, createIfMissing: true));
            var moved = valid[idx];
            valid.RemoveAt(idx);
            valid.Insert(target, moved);
            _hasExplicitPerCatOutfits = true;
            SaveData.EquippedByCat[targetCat] = valid;
            SyncLegacyEquippedFields();
            if (SaveNow()) return true;

            SaveData.EquippedByCat[targetCat] = oldList;
            SyncLegacyEquippedFields();
            return false;
        }

        private int RollRarity()
        {
            int total = 0;
            for (int i = 0; i < RarityWeights.Length; i++) total += Math.Max(0, RarityWeights[i]);
            if (total <= 0) return 0;
            int r = _rng.Next(total);
            int acc = 0;
            for (int i = 0; i < RarityWeights.Length; i++)
            {
                acc += Math.Max(0, RarityWeights[i]);
                if (r < acc) return i;
            }
            return 0;
        }

        private GachaItem PickRandomOfRarity(int rarity)
        {
            var candidates = new List<GachaItem>();
            for (int i = 0; i < Pool.Count; i++)
            {
                if (Pool[i].Rarity == rarity) candidates.Add(Pool[i]);
            }
            if (candidates.Count == 0 && Pool.Count > 0) return Pool[_rng.Next(Pool.Count)];
            if (candidates.Count == 0) return null;
            return candidates[_rng.Next(candidates.Count)];
        }

        private static string GetStr(Dictionary<string, object> d, string k, string def)
        {
            object v; return (d != null && d.TryGetValue(k, out v) && v != null) ? v.ToString() : def;
        }
        private static int GetInt(Dictionary<string, object> d, string k, int def)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) { try { return Convert.ToInt32(v); } catch { } }
            return def;
        }
        private static double GetDouble(Dictionary<string, object> d, string k, double def)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) { try { return Convert.ToDouble(v, CultureInfo.InvariantCulture); } catch { } }
            return def;
        }
        private static long GetLong(Dictionary<string, object> d, string k, long def)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) { try { return Convert.ToInt64(v); } catch { } }
            return def;
        }
        private static bool GetBool(Dictionary<string, object> d, string k, bool def)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v) && v != null) { try { return Convert.ToBoolean(v); } catch { } }
            return def;
        }
        private static int[] GetIntArr(Dictionary<string, object> d, string k)
        {
            object v;
            if (d != null && d.TryGetValue(k, out v))
            {
                var list = v as System.Collections.IList;
                if (list != null && list.Count > 0)
                {
                    var res = new int[list.Count];
                    for (int i = 0; i < list.Count; i++)
                    {
                        try { res[i] = Convert.ToInt32(list[i]); } catch { }
                    }
                    return res;
                }
            }
            return null;
        }
    }

    /// <summary>
    /// Renders crisp, scalable cat-head wearable accessories aligned automatically to ANY CatPack's eye geometry!
    /// Also supports user-provided custom PNGs under packs/gacha/items/<id>.png.
    /// </summary>
    internal static class AccessoryArt
    {
        private static Brush Freeze(Brush b) { b.Freeze(); return b; }

        public static AccessoryPlacement DefaultPlacement(GachaItem item, CatPack cat)
        {
            var eyes = cat.Eyes ?? new CatEyesConfig();
            double midX = (eyes.Left.Cx + eyes.Right.Cx) * 0.5;
            double eyeY = (eyes.Left.Cy + eyes.Right.Cy) * 0.5;
            double span = EyeSpan(eyes);
            double headTop = eyeY - span * 0.88;

            if (item.WearableSlot == "behindbody")
                return new AccessoryPlacement(midX, eyeY + span * 0.58, AccessoryAnchor.BehindBody);
            if (item.WearableSlot == "body")
                return new AccessoryPlacement(midX, eyeY + span * 1.12, AccessoryAnchor.Body);
            if (item.WearableSlot == "leftpaw" || item.WearableSlot == "rightpaw")
            {
                bool left = (item.WearableSlot == "leftpaw");
                Point pivot;
                double ignored;
                PetWindow.GetRestingPawPose(cat, left, out pivot, out ignored);
                var inv = PetWindow.CatPreviewScale(cat).Inverse;
                Point local = inv != null ? inv.Transform(pivot) : pivot;
                return new AccessoryPlacement(local.X, local.Y - 8.0, left ? AccessoryAnchor.LeftPaw : AccessoryAnchor.RightPaw);
            }
            if (item.WearableSlot == "cheek")
                return new AccessoryPlacement(eyes.Right.Cx + span * 0.18, eyeY + span * 0.34, AccessoryAnchor.Head);
            if (item.WearableSlot == "mouth")
                return new AccessoryPlacement(midX + span * 0.14, eyeY + span * 0.42, AccessoryAnchor.Head);
            if (item.CustomImage != null)
                return new AccessoryPlacement(midX, item.WearableSlot == "glasses" ? eyeY : headTop);
            if (item.WearableSlot == "glasses")
                return new AccessoryPlacement(midX, eyeY + 2.0 * VectorScale(item, span));
            if (item.WearableSlot == "ear")
                return new AccessoryPlacement(eyes.Left.Cx - span * 0.36, eyeY - span * 0.70);
            if (item.WearableSlot == "headphones")
                return new AccessoryPlacement(midX, eyeY - span * 0.36);
            return new AccessoryPlacement(midX, headTop);
        }

        private static double EyeSpan(CatEyesConfig eyes)
        {
            return Math.Max(52.0, Math.Abs(eyes.Right.Cx - eyes.Left.Cx));
        }

        private static double VectorScale(GachaItem item, double span)
        {
            double sc = span / 100.0;
            if (item.WearableSlot == "glasses") return Math.Max(0.68, Math.Min(1.22, sc * 1.05));
            if (item.WearableSlot == "ear") return Math.Max(0.78, Math.Min(1.15, sc));
            if (item.WearableSlot == "headphones") return Math.Max(0.72, Math.Min(1.18, sc * 1.08));
            return Math.Max(0.76, Math.Min(1.18, sc * 1.04));
        }

        // Both the desktop pet and the editor draw this same visual around a local (0, 0) anchor.
        public static Canvas CreateVisual(GachaItem item, CatPack cat, int appearanceNumber = 1)
        {
            if (item == null || !item.IsWearable || cat == null) return null;
            return BuildVisual(item, appearanceNumber, EyeSpan(cat.Eyes ?? new CatEyesConfig()));
        }

        public static BitmapSource GetRevealPreview(GachaItem item, int appearanceNumber)
        {
            if (!item.IsWearable) return item.CustomImage;
            var visual = BuildVisual(item, appearanceNumber, 100.0);
            if (visual == null) return null;
            visual.Measure(new Size(0, 0));
            visual.Arrange(new Rect(0, 0, 0, 0));
            var bounds = VisualTreeHelper.GetDescendantBounds(visual);
            if (bounds.IsEmpty || bounds.Width <= 0 || bounds.Height <= 0) return null;

            const int size = 384;
            double scale = size * .90 / Math.Max(bounds.Width, bounds.Height);
            double width = bounds.Width * scale, height = bounds.Height * scale;
            var brush = new VisualBrush(visual)
            {
                ViewboxUnits = BrushMappingMode.Absolute,
                Viewbox = bounds,
                Stretch = Stretch.Fill
            };
            var drawing = new DrawingVisual();
            using (var dc = drawing.RenderOpen())
                dc.DrawRectangle(brush, null, new Rect((size - width) / 2, (size - height) / 2, width, height));
            var bitmap = new RenderTargetBitmap(size, size, 96, 96, PixelFormats.Pbgra32);
            bitmap.Render(drawing);
            bitmap.Freeze();
            return bitmap;
        }

        private static Canvas BuildVisual(GachaItem item, int appearanceNumber, double span)
        {
            var appearance = item.Variants == null ? null : item.Variants.Find(appearanceNumber);
            var host = new Canvas { Width = 0, Height = 0, IsHitTestVisible = false, RenderTransform = new MatrixTransform() };
            if ((appearance != null && appearance.Image != null) || item.CustomImage != null)
            {
                double size = 130.0 * Math.Max(0.75, span / 100.0);
                var img = new Image { Source = appearance != null && appearance.Image != null ? appearance.Image : item.CustomImage, Width = size, Height = size, Stretch = Stretch.Uniform };
                RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
                Canvas.SetLeft(img, -size * 0.5);
                Canvas.SetTop(img, -size * 0.5);
                host.Children.Add(img);
            }
            else
            {
                var visual = BuildVectorVisual(appearance != null && !string.IsNullOrEmpty(appearance.VisualKey) ? appearance.VisualKey : item.VisualKey, appearance);
                if (visual == null) return null;
                double scale = VectorScale(item, span);
                visual.RenderTransform = new ScaleTransform(scale, scale);
                host.Children.Add(visual);
            }
            return host;
        }

        public static void PositionVisual(Canvas visual, AccessoryPlacement placement)
        {
            Canvas.SetLeft(visual, placement.X);
            Canvas.SetTop(visual, placement.Y);
            var matrix = Matrix.Identity;
            matrix.Scale(placement.ScaleX, placement.ScaleY);
            matrix.Rotate(placement.Angle);
            ((MatrixTransform)visual.RenderTransform).Matrix = matrix;
        }

        private static UIElement BuildVectorVisual(string key, AccessoryAppearance appearance)
        {
            var c = new Canvas { Width = 0, Height = 0, IsHitTestVisible = false };
            var darkStroke = Freeze(new SolidColorBrush(Color.FromRgb(64, 46, 38)));

            if (key == "sprout")
            {
                var stem = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(76, 158, 62))) : appearance.Paint("stem", Freeze(new SolidColorBrush(Color.FromRgb(76, 158, 62))));
                var leftLeaf = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(118, 212, 86))) : appearance.Paint("left", Freeze(new SolidColorBrush(Color.FromRgb(118, 212, 86))));
                var rightLeaf = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(144, 226, 102))) : appearance.Paint("right", leftLeaf);
                var sproutStroke = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(56, 128, 46))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(56, 128, 46))));
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 0,14 C -2,-4 -4,-16 0,-28"),
                    Stroke = stem,
                    StrokeThickness = 5,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 0,-24 C -24,-46 -42,-26 -24,-10 C -14,-2 -4,-10 0,-24 Z"),
                    Fill = leftLeaf,
                    Stroke = sproutStroke,
                    StrokeThickness = 2.6
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 0,-24 C 24,-48 44,-24 22,-10 C 12,-4 4,-12 0,-24 Z"),
                    Fill = rightLeaf,
                    Stroke = sproutStroke,
                    StrokeThickness = 2.6
                });
                return c;
            }

            if (key == "flower")
            {
                var pink = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 174, 202))) : appearance.Paint("petal", Freeze(new SolidColorBrush(Color.FromRgb(255, 174, 202))));
                var pinkStroke = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(206, 98, 138))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(206, 98, 138))));
                var centerFill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 102))) : appearance.Paint("center", Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 102))));
                for (int i = 0; i < 5; i++)
                {
                    double ang = i * 72.0 - 18.0;
                    var p = new Ellipse
                    {
                        Width = 22, Height = 26, Fill = pink, Stroke = pinkStroke, StrokeThickness = 2,
                        RenderTransformOrigin = new Point(0.5, 0.85),
                        RenderTransform = new RotateTransform(ang)
                    };
                    Canvas.SetLeft(p, -11); Canvas.SetTop(p, -26);
                    c.Children.Add(p);
                }
                var center = new Ellipse { Width = 14, Height = 14, Fill = centerFill, Stroke = pinkStroke, StrokeThickness = 1.6 };
                Canvas.SetLeft(center, -7); Canvas.SetTop(center, -11);
                c.Children.Add(center);
                return c;
            }

            if (key == "bow")
            {
                var cherry = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(228, 38, 104))) : appearance.Paint("left", Freeze(new SolidColorBrush(Color.FromRgb(228, 38, 104))));
                var cherryRight = appearance == null ? cherry : appearance.Paint("right", cherry);
                var bowStroke = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(126, 18, 56))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(126, 18, 56))));
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -4,-2 C -26,-28 -52,-14 -44,8 C -36,24 -14,14 -4,4 Z"),
                    Fill = cherry, Stroke = bowStroke, StrokeThickness = 2.6
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 4,-2 C 26,-28 52,-14 44,8 C 36,24 14,14 4,4 Z"),
                    Fill = cherryRight, Stroke = bowStroke, StrokeThickness = 2.6
                });
                var knot = new Ellipse { Width = 18, Height = 18, Fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 92, 148))) : appearance.Paint("knot", Freeze(new SolidColorBrush(Color.FromRgb(255, 92, 148)))), Stroke = bowStroke, StrokeThickness = 2.4 };
                Canvas.SetLeft(knot, -9); Canvas.SetTop(knot, -8);
                c.Children.Add(knot);
                return c;
            }

            if (key == "glasses")
            {
                var defLens = new LinearGradientBrush(Color.FromRgb(42, 46, 58), Color.FromRgb(14, 16, 22), 60);
                defLens.Freeze();
                var lensGrad = appearance == null ? (Brush)defLens : appearance.Paint("lens", defLens);
                var rim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(26, 28, 34))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(26, 28, 34))));
                // Bridge
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -22,-8 Q 0,-15 22,-8"),
                    Stroke = rim, StrokeThickness = 5.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                });
                // Left & Right lenses
                var lLens = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -92,-18 L -18,-18 C -16,12 -32,26 -58,26 C -84,26 -96,10 -92,-18 Z"),
                    Fill = lensGrad, Stroke = rim, StrokeThickness = 4.5, StrokeLineJoin = PenLineJoin.Round
                };
                var rLens = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 18,-18 L 92,-18 C 96,10 84,26 58,26 C 32,26 16,12 18,-18 Z"),
                    Fill = lensGrad, Stroke = rim, StrokeThickness = 4.5, StrokeLineJoin = PenLineJoin.Round
                };
                var sheenL = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -80,-8 L -64,-8 L -74,10 L -86,10 Z"),
                    Fill = Freeze(new SolidColorBrush(Color.FromArgb(135, 255, 255, 255)))
                };
                var sheenR = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 30,-8 L 46,-8 L 36,10 L 24,10 Z"),
                    Fill = Freeze(new SolidColorBrush(Color.FromArgb(135, 255, 255, 255)))
                };
                c.Children.Add(lLens); c.Children.Add(rLens); c.Children.Add(sheenL); c.Children.Add(sheenR);
                return c;
            }

            if (key == "headphones")
            {
                var band = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(224, 36, 106))) : appearance.Paint("band", Freeze(new SolidColorBrush(Color.FromRgb(224, 36, 106))));
                var bandDark = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(124, 16, 56))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(124, 16, 56))));
                var cupLeft = appearance == null ? band : appearance.Paint("left", band);
                var cupRight = appearance == null ? band : appearance.Paint("right", band);
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -112,26 C -114,-74 114,-74 112,26"),
                    Stroke = bandDark, StrokeThickness = 15, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -112,26 C -114,-74 114,-74 112,26"),
                    Stroke = band, StrokeThickness = 9.5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round
                });
                var cupL = new Border { Width = 28, Height = 56, CornerRadius = new CornerRadius(12), Background = cupLeft, BorderBrush = bandDark, BorderThickness = new Thickness(3) };
                var cupR = new Border { Width = 28, Height = 56, CornerRadius = new CornerRadius(12), Background = cupRight, BorderBrush = bandDark, BorderThickness = new Thickness(3) };
                Canvas.SetLeft(cupL, -126); Canvas.SetTop(cupL, 6);
                Canvas.SetLeft(cupR, 98); Canvas.SetTop(cupR, 6);
                c.Children.Add(cupL); c.Children.Add(cupR);
                return c;
            }

            if (key == "crown" || key == "rainbow_crown")
            {
                Brush fill;
                if (key == "rainbow_crown")
                {
                    var rg = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.3) };
                    rg.GradientStops.Add(new GradientStop(Color.FromRgb(255, 118, 178), 0.0));
                    rg.GradientStops.Add(new GradientStop(Color.FromRgb(255, 224, 102), 0.35));
                    rg.GradientStops.Add(new GradientStop(Color.FromRgb(106, 232, 210), 0.70));
                    rg.GradientStops.Add(new GradientStop(Color.FromRgb(176, 134, 255), 1.0));
                    rg.Freeze();
                    fill = rg;
                }
                else
                {
                    var gg = new LinearGradientBrush(Color.FromRgb(255, 232, 116), Color.FromRgb(234, 166, 36), 90);
                    gg.Freeze();
                    fill = gg;
                }
                if (appearance != null) fill = appearance.Paint("fill", fill);
                var crownStroke = appearance == null ? darkStroke : appearance.Paint("trim", darkStroke);
                var crownPath = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -42,16 L -48,-24 L -18,-4 L 0,-34 L 18,-4 L 48,-24 L 42,16 Z"),
                    Fill = fill, Stroke = crownStroke, StrokeThickness = 3.0, StrokeLineJoin = PenLineJoin.Round,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 200, 64), BlurRadius = key == "rainbow_crown" ? 16 : 8, ShadowDepth = 0, Opacity = 0.65 }
                };
                c.Children.Add(crownPath);
                var gemFill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(238, 48, 104))) : appearance.Paint("gem", Freeze(new SolidColorBrush(Color.FromRgb(238, 48, 104))));
                var gem = new Ellipse { Width = 14, Height = 14, Fill = gemFill, Stroke = Brushes.White, StrokeThickness = 1.6 };
                Canvas.SetLeft(gem, -7); Canvas.SetTop(gem, -4);
                c.Children.Add(gem);
                return c;
            }

            if (key == "tophat")
            {
                var hatFill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(42, 44, 52))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(42, 44, 52))));
                var hatStroke = appearance == null ? darkStroke : appearance.Paint("trim", darkStroke);
                var ribFill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(232, 54, 102))) : appearance.Paint("ribbon", Freeze(new SolidColorBrush(Color.FromRgb(232, 54, 102))));
                var brim = new Ellipse { Width = 104, Height = 24, Fill = hatFill, Stroke = hatStroke, StrokeThickness = 2.8 };
                Canvas.SetLeft(brim, -52); Canvas.SetTop(brim, 2);
                var body = new Border
                {
                    Width = 68, Height = 54, CornerRadius = new CornerRadius(6, 6, 2, 2),
                    Background = hatFill, BorderBrush = hatStroke, BorderThickness = new Thickness(2.8)
                };
                Canvas.SetLeft(body, -34); Canvas.SetTop(body, -42);
                var ribbon = new Rectangle { Width = 62, Height = 10, Fill = ribFill };
                Canvas.SetLeft(ribbon, -31); Canvas.SetTop(ribbon, -2);
                c.Children.Add(brim); c.Children.Add(body); c.Children.Add(ribbon);
                return c;
            }

            if (key == "starclip")
            {
                var starFill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 222, 86))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(255, 222, 86))));
                var starStroke = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(186, 128, 22))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(186, 128, 22))));
                var star = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 0,-22 L 6,-7 L 22,-6 L 10,4 L 14,20 L 0,11 L -14,20 L -10,4 L -22,-6 L -6,-7 Z"),
                    Fill = starFill,
                    Stroke = starStroke,
                    StrokeThickness = 2.4,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 214, 70), BlurRadius = 10, ShadowDepth = 0, Opacity = 0.7 }
                };
                c.Children.Add(star);
                return c;
            }

            if (key == "halo")
            {
                var haloStroke = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 232, 118))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(255, 232, 118))));
                var halo = new Ellipse
                {
                    Width = 106, Height = 28,
                    Fill = Brushes.Transparent,
                    Stroke = haloStroke,
                    StrokeThickness = 7.5,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 212, 68), BlurRadius = 18, ShadowDepth = 0, Opacity = 0.95 }
                };
                Canvas.SetLeft(halo, -53); Canvas.SetTop(halo, -34);
                c.Children.Add(halo);
                return c;
            }

            if (key == "bandaid")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 214, 186))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(255, 214, 186))));
                var pad = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 244, 234))) : appearance.Paint("pad", Freeze(new SolidColorBrush(Color.FromRgb(255, 244, 234))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(186, 128, 98))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(186, 128, 98))));
                var wrap = new Canvas { RenderTransform = new RotateTransform(-14) };
                var strip = new Border { Width = 54, Height = 20, CornerRadius = new CornerRadius(10), Background = fill, BorderBrush = trim, BorderThickness = new Thickness(2.2) };
                Canvas.SetLeft(strip, -27); Canvas.SetTop(strip, -10);
                wrap.Children.Add(strip);
                var center = new Border { Width = 20, Height = 14, CornerRadius = new CornerRadius(3), Background = pad, BorderBrush = trim, BorderThickness = new Thickness(1.2) };
                Canvas.SetLeft(center, -10); Canvas.SetTop(center, -7);
                wrap.Children.Add(center);
                double[] dx = new[] { -19.0, -19.0, 16.0, 16.0 };
                double[] dy = new[] { -4.5, 2.0, -4.5, 2.0 };
                for (int i = 0; i < 4; i++)
                {
                    var dot = new Ellipse { Width = 3, Height = 3, Fill = trim };
                    Canvas.SetLeft(dot, dx[i]); Canvas.SetTop(dot, dy[i]);
                    wrap.Children.Add(dot);
                }
                c.Children.Add(wrap);
                return c;
            }

            if (key == "blushstar")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 134, 174))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(255, 134, 174))));
                var accent = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 108))) : appearance.Paint("accent", Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 108))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(192, 68, 114))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(192, 68, 114))));
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -8,-14 C -14,-22 -26,-16 -24,-6 C -22,2 -8,12 -8,12 C -8,12 6,2 8,-6 C 10,-16 -2,-22 -8,-14 Z"),
                    Fill = fill, Stroke = trim, StrokeThickness = 2.0
                });
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 18,-18 L 21,-10 L 29,-7 L 21,-4 L 18,4 L 15,-4 L 7,-7 L 15,-10 Z"),
                    Fill = accent, Stroke = trim, StrokeThickness = 1.6
                });
                return c;
            }

            if (key == "roundglasses")
            {
                var rim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(186, 138, 62))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(186, 138, 62))));
                var lens = appearance == null ? Freeze(new SolidColorBrush(Color.FromArgb(42, 200, 236, 255))) : appearance.Paint("lens", Freeze(new SolidColorBrush(Color.FromArgb(42, 200, 236, 255))));
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -18,-2 Q 0,-10 18,-2"), Stroke = rim, StrokeThickness = 4.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                var lCircle = new Ellipse { Width = 64, Height = 64, Fill = lens, Stroke = rim, StrokeThickness = 4.2 };
                var rCircle = new Ellipse { Width = 64, Height = 64, Fill = lens, Stroke = rim, StrokeThickness = 4.2 };
                Canvas.SetLeft(lCircle, -82); Canvas.SetTop(lCircle, -32);
                Canvas.SetLeft(rCircle, 18); Canvas.SetTop(rCircle, -32);
                c.Children.Add(lCircle); c.Children.Add(rCircle);
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -68,-14 Q -58,-22 -46,-18"), Stroke = Freeze(new SolidColorBrush(Color.FromArgb(170, 255, 255, 255))), StrokeThickness = 3.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 32,-14 Q 42,-22 54,-18"), Stroke = Freeze(new SolidColorBrush(Color.FromArgb(170, 255, 255, 255))), StrokeThickness = 3.0, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                return c;
            }

            if (key == "fishsnack")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(242, 184, 102))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(242, 184, 102))));
                var fin = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(218, 138, 66))) : appearance.Paint("fin", Freeze(new SolidColorBrush(Color.FromRgb(218, 138, 66))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(126, 74, 38))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(126, 74, 38))));
                var wrap = new Canvas { RenderTransform = new RotateTransform(16) };
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 18,0 L 34,-12 L 30,0 L 34,12 Z"), Fill = fin, Stroke = trim, StrokeThickness = 2.2, StrokeLineJoin = PenLineJoin.Round });
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -28,0 C -18,-16 8,-16 20,0 C 8,16 -18,16 -28,0 Z"), Fill = fill, Stroke = trim, StrokeThickness = 2.4 });
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -2,-6 Q 4,0 -2,6 M 6,-5 Q 11,0 6,5"), Stroke = trim, StrokeThickness = 1.6, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                var eye = new Ellipse { Width = 5, Height = 5, Fill = trim };
                Canvas.SetLeft(eye, -18); Canvas.SetTop(eye, -4);
                wrap.Children.Add(eye);
                c.Children.Add(wrap);
                return c;
            }

            if (key == "beret")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(186, 118, 76))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(186, 118, 76))));
                var band = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(136, 78, 48))) : appearance.Paint("band", Freeze(new SolidColorBrush(Color.FromRgb(136, 78, 48))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(84, 48, 30))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(84, 48, 30))));
                var wrap = new Canvas { RenderTransform = new RotateTransform(-10) };
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -2,-30 Q 4,-44 10,-38"), Stroke = trim, StrokeThickness = 4.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -56,6 C -60,-24 -22,-36 10,-32 C 44,-28 62,-8 52,12 C 40,22 -38,22 -56,6 Z"), Fill = fill, Stroke = trim, StrokeThickness = 2.8 });
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -48,10 Q 0,20 46,12 L 42,20 Q 0,28 -44,18 Z"), Fill = band, Stroke = trim, StrokeThickness = 2.2 });
                c.Children.Add(wrap);
                return c;
            }

            if (key == "scarf")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(216, 62, 72))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(216, 62, 72))));
                var stripe = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 134))) : appearance.Paint("stripe", Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 134))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(118, 28, 36))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(118, 28, 36))));
                // Hanging tail
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 26,8 L 56,12 L 62,62 L 32,64 Z"), Fill = fill, Stroke = trim, StrokeThickness = 2.6, StrokeLineJoin = PenLineJoin.Round });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 31,42 L 59,40 L 60,48 L 32,50 Z"), Fill = stripe });
                // Neck wrap
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -84,-6 Q 0,18 84,-6 L 78,24 Q 0,44 -78,24 Z"), Fill = fill, Stroke = trim, StrokeThickness = 2.8, StrokeLineJoin = PenLineJoin.Round });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -52,6 L -38,10 L -42,28 L -56,24 Z M 8,12 L 22,12 L 22,30 L 8,30 Z"), Fill = stripe });
                return c;
            }

            if (key == "necktie")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(48, 86, 148))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(48, 86, 148))));
                var stripe = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(236, 244, 255))) : appearance.Paint("stripe", Freeze(new SolidColorBrush(Color.FromRgb(236, 244, 255))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(28, 46, 82))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(28, 46, 82))));
                // Tie blade
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -10,-6 L 10,-6 L 17,40 L 0,58 L -17,40 Z"), Fill = fill, Stroke = trim, StrokeThickness = 2.6, StrokeLineJoin = PenLineJoin.Round });
                // Diagonal stripes
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -11,8 L 12,-2 L 13,6 L -12,16 Z M -14,26 L 15,14 L 16,22 L -15,34 Z"), Fill = stripe });
                // Knot
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -14,-22 L 14,-22 L 10,-4 L -10,-4 Z"), Fill = fill, Stroke = trim, StrokeThickness = 2.6, StrokeLineJoin = PenLineJoin.Round });
                return c;
            }

            if (key == "cap")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(74, 118, 176))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(74, 118, 176))));
                var brim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(46, 76, 122))) : appearance.Paint("brim", Freeze(new SolidColorBrush(Color.FromRgb(46, 76, 122))));
                var patch = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 118))) : appearance.Paint("patch", Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 118))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(30, 46, 76))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(30, 46, 76))));
                var wrap = new Canvas { RenderTransform = new RotateTransform(-8) };
                // Top button
                var topDot = new Ellipse { Width = 12, Height = 8, Fill = brim, Stroke = trim, StrokeThickness = 2.0 };
                Canvas.SetLeft(topDot, -6); Canvas.SetTop(topDot, -36);
                wrap.Children.Add(topDot);
                // Crown dome
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -52,10 C -52,-30 48,-36 52,8 Z"), Fill = fill, Stroke = trim, StrokeThickness = 2.8, StrokeLineJoin = PenLineJoin.Round });
                // Front visor brim
                wrap.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -54,8 Q 0,-2 68,14 Q 24,26 -46,16 Z"), Fill = brim, Stroke = trim, StrokeThickness = 2.6, StrokeLineJoin = PenLineJoin.Round });
                // Cute emblem patch
                var emblem = new Border { Width = 18, Height = 12, CornerRadius = new CornerRadius(4), Background = patch, BorderBrush = trim, BorderThickness = new Thickness(1.6) };
                Canvas.SetLeft(emblem, -9); Canvas.SetTop(emblem, -15);
                wrap.Children.Add(emblem);
                c.Children.Add(wrap);
                return c;
            }

            if (key == "wings")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 253, 248))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(255, 253, 248))));
                var inner = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 232, 164))) : appearance.Paint("inner", Freeze(new SolidColorBrush(Color.FromRgb(255, 232, 164))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(186, 152, 92))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(186, 152, 92))));
                var lWing = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -70,8 C -126,-92 -268,-88 -258,-10 C -252,22 -218,28 -202,22 C -226,48 -204,80 -168,66 C -178,92 -144,104 -112,76 C -88,56 -74,30 -70,8 Z"),
                    Fill = fill, Stroke = trim, StrokeThickness = 3.4,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 224, 130), BlurRadius = 12, ShadowDepth = 0, Opacity = 0.5 }
                };
                var rWing = new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M 70,8 C 126,-92 268,-88 258,-10 C 252,22 218,28 202,22 C 226,48 204,80 168,66 C 178,92 144,104 112,76 C 88,56 74,30 70,8 Z"),
                    Fill = fill, Stroke = trim, StrokeThickness = 3.4,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 224, 130), BlurRadius = 12, ShadowDepth = 0, Opacity = 0.5 }
                };
                c.Children.Add(lWing); c.Children.Add(rWing);
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -92,16 C -144,-36 -214,-34 -212,2 C -178,18 -126,34 -92,16 Z"), Fill = inner });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 92,16 C 144,-36 214,-34 212,2 C 178,18 126,34 92,16 Z"), Fill = inner });
                return c;
            }

            if (key == "moonring")
            {
                var fill = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 108))) : appearance.Paint("fill", Freeze(new SolidColorBrush(Color.FromRgb(255, 224, 108))));
                var ring = appearance == null ? Freeze(new SolidColorBrush(Color.FromArgb(190, 255, 234, 152))) : appearance.Paint("ring", Freeze(new SolidColorBrush(Color.FromArgb(190, 255, 234, 152))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(186, 132, 34))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(186, 132, 34))));
                var haloRing = new Ellipse
                {
                    Width = 376, Height = 376, Fill = Brushes.Transparent, Stroke = ring, StrokeThickness = 5.0,
                    StrokeDashArray = new DoubleCollection { 7, 5 },
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 214, 90), BlurRadius = 18, ShadowDepth = 0, Opacity = 0.7 }
                };
                Canvas.SetLeft(haloRing, -188); Canvas.SetTop(haloRing, -220);
                c.Children.Add(haloRing);
                // Glowing crescent moon clearly peeking on the upper-left behind the cat's ear
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -132,-206 A 66,66 0 1,0 -182,-96 A 52,52 0 1,1 -132,-206 Z"),
                    Fill = fill, Stroke = trim, StrokeThickness = 2.8,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(255, 214, 84), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.75 }
                });
                // Floating 4-point sparkles on the upper-right arc
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 176,-142 L 182,-124 L 200,-118 L 182,-112 L 176,-94 L 170,-112 L 152,-118 L 170,-124 Z"), Fill = fill, Stroke = trim, StrokeThickness = 1.8 });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M 192,-62 L 196,-52 L 206,-48 L 196,-44 L 192,-34 L 188,-44 L 178,-48 L 188,-52 Z"), Fill = fill, Stroke = trim, StrokeThickness = 1.5 });
                return c;
            }

            if (key == "cybervisor")
            {
                var defLens = new LinearGradientBrush(Color.FromArgb(190, 56, 232, 255), Color.FromArgb(190, 224, 88, 255), 15);
                defLens.Freeze();
                var lens = appearance == null ? (Brush)defLens : appearance.Paint("lens", defLens);
                var accent = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(120, 248, 255))) : appearance.Paint("accent", Freeze(new SolidColorBrush(Color.FromRgb(120, 248, 255))));
                var trim = appearance == null ? Freeze(new SolidColorBrush(Color.FromRgb(36, 42, 74))) : appearance.Paint("trim", Freeze(new SolidColorBrush(Color.FromRgb(36, 42, 74))));
                c.Children.Add(new System.Windows.Shapes.Path
                {
                    Data = Geometry.Parse("M -98,-20 L 98,-20 L 90,14 L 22,22 L 0,10 L -22,22 L -90,14 Z"),
                    Fill = lens, Stroke = trim, StrokeThickness = 3.8, StrokeLineJoin = PenLineJoin.Round,
                    Effect = new DropShadowEffect { Color = Color.FromRgb(78, 228, 255), BlurRadius = 16, ShadowDepth = 0, Opacity = 0.85 }
                });
                c.Children.Add(new System.Windows.Shapes.Path { Data = Geometry.Parse("M -84,-10 L -34,-10 M 34,-10 L 84,-10 M -72,4 L -40,4 M 40,4 L 72,4"), Stroke = accent, StrokeThickness = 2.4, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round });
                return c;
            }

            return null;
        }
    }
}
