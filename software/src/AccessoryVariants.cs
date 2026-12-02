using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RagdollClack
{
    internal sealed class AccessoryAppearance
    {
        public int Number;
        public string VisualKey;
        public BitmapSource Image;
        public BitmapSource Thumbnail;
        public readonly Dictionary<string, Brush> Paints = new Dictionary<string, Brush>(StringComparer.OrdinalIgnoreCase);

        public Brush Paint(string channel, Brush fallback)
        {
            Brush paint;
            return Paints.TryGetValue(channel, out paint) ? paint : fallback;
        }
    }

    internal sealed class AccessoryVariants
    {
        private sealed class Choice<T>
        {
            public T Value;
            public int Weight;
        }

        private readonly List<Choice<List<Choice<int>>>> _templates = new List<Choice<List<Choice<int>>>>();
        private readonly SortedDictionary<int, AccessoryAppearance> _appearances = new SortedDictionary<int, AccessoryAppearance>();

        public int Count { get { return _appearances.Count; } }
        public IEnumerable<int> Numbers { get { return _appearances.Keys; } }

        public AccessoryAppearance Find(int number)
        {
            AccessoryAppearance result;
            return _appearances.TryGetValue(number, out result) ? result : null;
        }

        public int Roll(Random rng)
        {
            return Choose(Choose(_templates, rng), rng);
        }

        private static T Choose<T>(List<Choice<T>> choices, Random rng)
        {
            if (choices.Count == 1) return choices[0].Value;
            double total = 0;
            foreach (var choice in choices) total += choice.Weight;
            double roll = rng.NextDouble() * total;
            foreach (var choice in choices)
            {
                roll -= choice.Weight;
                if (roll < 0) return choice.Value;
            }
            return choices[choices.Count - 1].Value;
        }

        public static void Load(string poolDir, Dictionary<string, GachaItem> items)
        {
            string path = Path.Combine(poolDir, "variants.json");
            if (!File.Exists(path)) return;
            try
            {
                var json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };
                var groups = Map(json.DeserializeObject(File.ReadAllText(path, Encoding.UTF8)));
                foreach (var group in groups)
                {
                    GachaItem item;
                    if (!items.TryGetValue(group.Key, out item) || !item.IsWearable) continue;
                    try { item.Variants = Parse(Map(group.Value), Path.Combine(poolDir, "items")); }
                    catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("Accessory variants {0}: {1}", group.Key, ex.Message); }
                }
            }
            catch (Exception ex) { System.Diagnostics.Trace.TraceWarning("Accessory variants: {0}", ex.Message); }
        }

        private static AccessoryVariants Parse(Dictionary<string, object> templates, string imageDir)
        {
            var result = new AccessoryVariants();
            foreach (var template in templates.Values)
            {
                var settings = Map(template);
                var entries = new List<Choice<int>>();
                int templateWeight = Integer(settings, "weight", 1);
                foreach (var entry in Map(Value(settings, "appearances")).Values)
                {
                    var data = Map(entry);
                    int number = Integer(data, "number", 0);
                    if (number == 0 || result._appearances.ContainsKey(number))
                        throw new FormatException("Appearance numbers must be positive and unique per item.");
                    var appearance = new AccessoryAppearance { Number = number };
                    appearance.VisualKey = (Value(data, "visualKey") ?? Value(settings, "visualKey")) as string;
                    string image = (Value(data, "image") ?? Value(settings, "image")) as string;
                    if (!string.IsNullOrEmpty(image)) appearance.Image = ReadImage(imageDir, image);
                    ReadPaints(appearance, Value(settings, "paints"));
                    ReadPaints(appearance, Value(data, "paints"));
                    result._appearances.Add(number, appearance);
                    int weight = Integer(data, "weight", 1);
                    if (weight > 0) entries.Add(new Choice<int> { Value = number, Weight = weight });
                }
                if (templateWeight > 0 && entries.Count > 0)
                    result._templates.Add(new Choice<List<Choice<int>>> { Value = entries, Weight = templateWeight });
            }
            if (!result._appearances.ContainsKey(1) || result._templates.Count == 0)
                throw new FormatException("A variant group needs #1 and at least one rollable appearance.");
            return result;
        }

        private static Dictionary<string, object> Map(object value)
        {
            var map = value as Dictionary<string, object>;
            if (map == null) throw new FormatException("Expected an object.");
            return map;
        }

        private static object Value(Dictionary<string, object> map, string key)
        {
            object value;
            return map.TryGetValue(key, out value) ? value : null;
        }

        private static int Integer(Dictionary<string, object> map, string key, int fallback)
        {
            object value;
            if (!map.TryGetValue(key, out value)) return fallback;
            if (!(value is int) || (int)value < 0) throw new FormatException(key + " must be a non-negative integer.");
            return (int)value;
        }

        private static BitmapSource ReadImage(string imageDir, string relativePath)
        {
            string root = Path.GetFullPath(imageDir) + Path.DirectorySeparatorChar;
            string fullPath = Path.GetFullPath(Path.Combine(root, relativePath));
            if (Path.IsPathRooted(relativePath) || !fullPath.StartsWith(root, StringComparison.OrdinalIgnoreCase) ||
                !string.Equals(Path.GetExtension(fullPath), ".png", StringComparison.OrdinalIgnoreCase))
                throw new FormatException("Appearance image must be a PNG inside items/.");
            using (var stream = File.OpenRead(fullPath))
            {
                var bitmap = BitmapFrame.Create(stream, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
                bitmap.Freeze();
                return bitmap;
            }
        }

        private static void ReadPaints(AccessoryAppearance appearance, object data)
        {
            if (data == null) return;
            foreach (var paint in Map(data))
            {
                Brush brush;
                var stops = paint.Value as IList;
                if (stops != null)
                {
                    if (stops.Count < 2) throw new FormatException("A gradient needs at least two colors.");
                    var gradient = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0.35) };
                    for (int i = 0; i < stops.Count; i++)
                        gradient.GradientStops.Add(new GradientStop(ReadColor(stops[i]), (double)i / (stops.Count - 1)));
                    brush = gradient;
                }
                else brush = new SolidColorBrush(ReadColor(paint.Value));
                brush.Freeze();
                appearance.Paints[paint.Key] = brush;
            }
        }

        private static Color ReadColor(object value)
        {
            var hex = value as string;
            if (string.IsNullOrEmpty(hex) || hex[0] != '#' || (hex.Length != 7 && hex.Length != 9))
                throw new FormatException("Expected #RRGGBB or #AARRGGBB.");
            return (Color)ColorConverter.ConvertFromString(hex);
        }
    }
}
