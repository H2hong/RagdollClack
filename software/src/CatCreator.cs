using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Text;
using System.Web.Script.Serialization;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace RagdollClack
{
    internal sealed class CatRecipe
    {
        public string Id = "my_cat";
        public string Name = "我的小猫";
        public string ArtStyle = "cel";      // "cel", "pastel", "journal"
        public string BodyType = "chubby";   // "chubby", "standard", "slender"
        public string EarType = "upright";   // "upright", "lynx", "fold"
        public string TailType = "fluffy";   // "fluffy", "curved", "bobtail"
        public string Pattern = "tabby";     // "solid", "bicolor", "point", "tabby", "calico", "tuxedo", "bangs"

        public Color BaseColor = Color.FromRgb(248, 206, 146);
        public Color MarkColor = Color.FromRgb(218, 140, 74);
        public Color MarkColor2 = Color.FromRgb(78, 66, 62);
        public Color RuffColor = Color.FromRgb(255, 250, 242);
        public Color LeftEyeColor = Color.FromRgb(224, 162, 66);
        public Color RightEyeColor = Color.FromRgb(224, 162, 66);
        public bool Heterochromia = false;
        public Color NoseColor = Color.FromRgb(242, 164, 168);
        public bool WhitePaws = true;
        public bool ShowBlush = true;

        public CatRecipe Clone()
        {
            return (CatRecipe)MemberwiseClone();
        }
    }

    internal sealed class CatPresetInfo
    {
        public string Label;
        public string Emoji;
        public CatRecipe Recipe;
    }

    internal static class CatCreatorPresets
    {
        public static List<CatPresetInfo> GetAll()
        {
            return new List<CatPresetInfo>
            {
                new CatPresetInfo
                {
                    Label = "奶油大橘", Emoji = "🍊",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_orange", Name = "大橘胖胖",
                        BodyType = "chubby", EarType = "upright", TailType = "fluffy", Pattern = "tabby",
                        BaseColor = Color.FromRgb(248, 202, 134), MarkColor = Color.FromRgb(218, 132, 62),
                        MarkColor2 = Color.FromRgb(166, 94, 46), RuffColor = Color.FromRgb(255, 249, 238),
                        LeftEyeColor = Color.FromRgb(222, 158, 56), RightEyeColor = Color.FromRgb(222, 158, 56),
                        Heterochromia = false, NoseColor = Color.FromRgb(240, 156, 156), WhitePaws = true, ShowBlush = true
                    }
                },
                new CatPresetInfo
                {
                    Label = "海双布偶", Emoji = "🎀",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_ragdoll", Name = "软萌布偶",
                        BodyType = "chubby", EarType = "upright", TailType = "fluffy", Pattern = "bicolor",
                        BaseColor = Color.FromRgb(252, 248, 242), MarkColor = Color.FromRgb(126, 102, 88),
                        MarkColor2 = Color.FromRgb(94, 74, 64), RuffColor = Color.FromRgb(255, 253, 249),
                        LeftEyeColor = Color.FromRgb(92, 158, 224), RightEyeColor = Color.FromRgb(92, 158, 224),
                        Heterochromia = false, NoseColor = Color.FromRgb(242, 174, 178), WhitePaws = true, ShowBlush = true
                    }
                },
                new CatPresetInfo
                {
                    Label = "异瞳小白", Emoji = "☁",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_snow", Name = "异瞳雪球",
                        BodyType = "slender", EarType = "lynx", TailType = "fluffy", Pattern = "solid",
                        BaseColor = Color.FromRgb(252, 249, 245), MarkColor = Color.FromRgb(236, 228, 218),
                        MarkColor2 = Color.FromRgb(212, 200, 188), RuffColor = Color.FromRgb(255, 254, 252),
                        LeftEyeColor = Color.FromRgb(96, 176, 236), RightEyeColor = Color.FromRgb(228, 176, 68),
                        Heterochromia = true, NoseColor = Color.FromRgb(246, 178, 186), WhitePaws = true, ShowBlush = true
                    }
                },
                new CatPresetInfo
                {
                    Label = "奶牛警长", Emoji = "🐼",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_cow", Name = "奶牛警长",
                        BodyType = "standard", EarType = "upright", TailType = "curved", Pattern = "bicolor",
                        BaseColor = Color.FromRgb(250, 250, 252), MarkColor = Color.FromRgb(56, 58, 66),
                        MarkColor2 = Color.FromRgb(40, 42, 48), RuffColor = Color.FromRgb(255, 255, 255),
                        LeftEyeColor = Color.FromRgb(136, 198, 92), RightEyeColor = Color.FromRgb(136, 198, 92),
                        Heterochromia = false, NoseColor = Color.FromRgb(240, 166, 174), WhitePaws = true, ShowBlush = true
                    }
                },
                new CatPresetInfo
                {
                    Label = "三花公主", Emoji = "🌸",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_calico", Name = "三花团子",
                        BodyType = "standard", EarType = "upright", TailType = "fluffy", Pattern = "calico",
                        BaseColor = Color.FromRgb(253, 249, 242), MarkColor = Color.FromRgb(232, 146, 78),
                        MarkColor2 = Color.FromRgb(64, 58, 62), RuffColor = Color.FromRgb(255, 253, 249),
                        LeftEyeColor = Color.FromRgb(218, 172, 74), RightEyeColor = Color.FromRgb(218, 172, 74),
                        Heterochromia = false, NoseColor = Color.FromRgb(244, 168, 172), WhitePaws = true, ShowBlush = true
                    }
                },
                new CatPresetInfo
                {
                    Label = "蓝胖折耳", Emoji = "🧸",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_british", Name = "雾蓝折耳",
                        BodyType = "chubby", EarType = "fold", TailType = "bobtail", Pattern = "solid",
                        BaseColor = Color.FromRgb(146, 158, 174), MarkColor = Color.FromRgb(118, 130, 148),
                        MarkColor2 = Color.FromRgb(94, 104, 120), RuffColor = Color.FromRgb(166, 178, 192),
                        LeftEyeColor = Color.FromRgb(230, 146, 54), RightEyeColor = Color.FromRgb(230, 146, 54),
                        Heterochromia = false, NoseColor = Color.FromRgb(106, 98, 108), WhitePaws = false, ShowBlush = true
                    }
                },
                new CatPresetInfo
                {
                    Label = "重点暹罗", Emoji = "🦊",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_siamese", Name = "焦糖暹罗",
                        BodyType = "slender", EarType = "lynx", TailType = "curved", Pattern = "point",
                        BaseColor = Color.FromRgb(244, 232, 212), MarkColor = Color.FromRgb(98, 72, 58),
                        MarkColor2 = Color.FromRgb(72, 52, 42), RuffColor = Color.FromRgb(249, 241, 226),
                        LeftEyeColor = Color.FromRgb(82, 166, 236), RightEyeColor = Color.FromRgb(82, 166, 236),
                        Heterochromia = false, NoseColor = Color.FromRgb(76, 56, 48), WhitePaws = false, ShowBlush = false
                    }
                },
                new CatPresetInfo
                {
                    Label = "玄猫精灵", Emoji = "🌙",
                    Recipe = new CatRecipe
                    {
                        Id = "custom_black", Name = "玄猫小黑",
                        BodyType = "standard", EarType = "upright", TailType = "curved", Pattern = "tuxedo",
                        BaseColor = Color.FromRgb(54, 54, 62), MarkColor = Color.FromRgb(38, 38, 46),
                        MarkColor2 = Color.FromRgb(28, 28, 34), RuffColor = Color.FromRgb(248, 248, 250),
                        LeftEyeColor = Color.FromRgb(112, 214, 126), RightEyeColor = Color.FromRgb(112, 214, 126),
                        Heterochromia = false, NoseColor = Color.FromRgb(94, 82, 88), WhitePaws = true, ShowBlush = false
                    }
                }
            };
        }
    }

    internal static class CatCreatorRenderer
    {
        private static readonly JavaScriptSerializer Json = new JavaScriptSerializer { MaxJsonLength = 4 * 1024 * 1024 };

        private struct BodyMetrics
        {
            public double Scale;
            public double HeadRx;
            public double HeadTopY;
            public double ChinY;
            public double EyeY;
            public double EyeSep;
            public double ClipRx;
            public double ClipRy;
            public double PupilDiam;
            public double RuffWidth;
            public double RuffBottomY;
            public double BodyTopY;
            public double BodyHalfW;
            public double HalfWUpper;
            public double HalfWWrist;
            public double PawW;
            public double PawH;
            public double ShoulderSep;
            public double ShoulderY;
            public bool SolidShoulder;
        }

        private static BodyMetrics GetMetrics(string bodyType)
        {
            if (bodyType == "slender")
            {
                return new BodyMetrics
                {
                    Scale = 1.04, HeadRx = 114, HeadTopY = 118, ChinY = 304,
                    EyeY = 208, EyeSep = 46, ClipRx = 24.5, ClipRy = 22.5, PupilDiam = 31.0,
                    RuffWidth = 86, RuffBottomY = 406, BodyTopY = 352, BodyHalfW = 112,
                    HalfWUpper = 27, HalfWWrist = 19, PawW = 70, PawH = 48,
                    ShoulderSep = 50, ShoulderY = 352, SolidShoulder = true
                };
            }
            if (bodyType == "standard")
            {
                return new BodyMetrics
                {
                    Scale = 1.02, HeadRx = 130, HeadTopY = 110, ChinY = 306,
                    EyeY = 206, EyeSep = 51, ClipRx = 27.0, ClipRy = 24.5, PupilDiam = 34.5,
                    RuffWidth = 98, RuffBottomY = 408, BodyTopY = 352, BodyHalfW = 126,
                    HalfWUpper = 32, HalfWWrist = 22, PawW = 78, PawH = 52,
                    ShoulderSep = 56, ShoulderY = 362, SolidShoulder = false
                };
            }
            // "chubby" (default)
            return new BodyMetrics
            {
                Scale = 1.00, HeadRx = 146, HeadTopY = 106, ChinY = 310,
                EyeY = 208, EyeSep = 55, ClipRx = 29.0, ClipRy = 25.5, PupilDiam = 36.5,
                RuffWidth = 110, RuffBottomY = 414, BodyTopY = 356, BodyHalfW = 142,
                HalfWUpper = 37, HalfWWrist = 24, PawW = 84, PawH = 55,
                ShoulderSep = 62, ShoulderY = 370, SolidShoulder = false
            };
        }

        private static Color Blend(Color a, Color b, double t)
        {
            t = Math.Max(0.0, Math.Min(1.0, t));
            return Color.FromArgb(
                (byte)Math.Round(a.A + (b.A - a.A) * t),
                (byte)Math.Round(a.R + (b.R - a.R) * t),
                (byte)Math.Round(a.G + (b.G - a.G) * t),
                (byte)Math.Round(a.B + (b.B - a.B) * t));
        }

        private static Color ShiftLightness(Color c, double delta)
        {
            if (delta >= 0) return Blend(c, Colors.White, delta);
            return Blend(c, Color.FromRgb(26, 20, 18), -delta);
        }

        private struct StyleSpec
        {
            public double OutlineWidth;
            public byte OutlineAlpha;
            public double RuffOutlineWidth;
            public byte RuffOutlineAlpha;
            public double LashWidth;
            public double ThinWidth;
            public double PawOutlineWidth;
            public double HighlightBoost;
            public double ShadowDepth;
            public bool FlatColors;
            public bool FlatBlush;
        }

        private static StyleSpec GetStyle(string artStyle)
        {
            if (artStyle == "pastel")
            {
                return new StyleSpec
                {
                    OutlineWidth = 2.6, OutlineAlpha = 185,
                    RuffOutlineWidth = 2.0, RuffOutlineAlpha = 115,
                    LashWidth = 4.0, ThinWidth = 1.7, PawOutlineWidth = 2.8,
                    HighlightBoost = 0.17, ShadowDepth = 0.16,
                    FlatColors = false, FlatBlush = false
                };
            }
            if (artStyle == "journal")
            {
                return new StyleSpec
                {
                    OutlineWidth = 5.4, OutlineAlpha = 255,
                    RuffOutlineWidth = 4.2, RuffOutlineAlpha = 235,
                    LashWidth = 5.6, ThinWidth = 2.8, PawOutlineWidth = 5.2,
                    HighlightBoost = 0.0, ShadowDepth = 0.0,
                    FlatColors = true, FlatBlush = true
                };
            }
            // "cel" (default official style)
            return new StyleSpec
            {
                OutlineWidth = 4.0, OutlineAlpha = 255,
                RuffOutlineWidth = 3.0, RuffOutlineAlpha = 165,
                LashWidth = 5.0, ThinWidth = 2.2, PawOutlineWidth = 4.2,
                HighlightBoost = 0.10, ShadowDepth = 0.13,
                FlatColors = false, FlatBlush = false
            };
        }

        private static Color ComputeOutlineColor(CatRecipe r)
        {
            if (r.ArtStyle == "journal")
            {
                return Color.FromRgb(44, 36, 34); // Bold dark-ink Japanese journal outline
            }
            double lum = (r.BaseColor.R * 0.299 + r.BaseColor.G * 0.587 + r.BaseColor.B * 0.114) / 255.0;
            if (r.ArtStyle == "pastel")
            {
                if (lum < 0.28) return Color.FromRgb(54, 48, 62);
                return Blend(ShiftLightness(r.BaseColor, -0.38), Color.FromRgb(138, 108, 96), 0.55);
            }
            if (lum < 0.28) return Color.FromRgb(30, 26, 36); // Crisp deep ink for dark/black cats
            return Blend(ShiftLightness(r.BaseColor, -0.58), Color.FromRgb(92, 68, 56), 0.62);
        }

        private static Brush MakeFurBrush(Color baseCol, StyleSpec st, bool linearVertical, double hlMult, double shMult)
        {
            if (st.FlatColors)
            {
                // Cozy low-saturation pastel sticker block for journal style
                Color flat = Blend(baseCol, Color.FromRgb(248, 244, 236), 0.08);
                return new SolidColorBrush(flat);
            }
            if (linearVertical)
            {
                return new LinearGradientBrush(
                    ShiftLightness(baseCol, st.HighlightBoost * hlMult),
                    ShiftLightness(baseCol, -st.ShadowDepth * shMult),
                    90);
            }
            return new RadialGradientBrush
            {
                Center = new Point(0.5, 0.38), GradientOrigin = new Point(0.5, 0.30),
                RadiusX = 0.64, RadiusY = 0.72,
                GradientStops = new GradientStopCollection
                {
                    new GradientStop(ShiftLightness(baseCol, st.HighlightBoost * hlMult), 0.0),
                    new GradientStop(baseCol, 0.60),
                    new GradientStop(ShiftLightness(baseCol, -st.ShadowDepth * shMult), 1.0)
                }
            };
        }

        private static string ToHex(Color c)
        {
            return string.Format("#{0:X2}{1:X2}{2:X2}", c.R, c.G, c.B);
        }

        private static Geometry ParseGeo(string path)
        {
            var g = Geometry.Parse(path);
            g.Freeze();
            return g;
        }

        private static string F(double v)
        {
            return v.ToString("0.0", CultureInfo.InvariantCulture);
        }

        // Soft plush chibi head silhouette with gentle downward-sweeping rounded cheek fur (agou-style!)
        private static Geometry BuildHeadGeometry(BodyMetrics m)
        {
            double cx = 320.0;
            double top = m.HeadTopY;
            double chin = m.ChinY;
            double rx = m.HeadRx;
            double midY = (top + chin) * 0.50;
            double cheekY = midY + 22.0;

            string p = string.Format(CultureInfo.InvariantCulture,
                "M {0},{1} " +
                "C {2},{1} {3},{4} {5},{6} " +
                "C {7},{8} {9},{10} {11},{12} " +
                "Q {13},{14} {15},{16} " +
                "Q {17},{18} {19},{20} " +
                "C {21},{22} {23},{24} {0},{25} " +
                "C {26},{24} {27},{22} {28},{20} " +
                "Q {29},{18} {30},{16} " +
                "Q {31},{14} {32},{12} " +
                "C {33},{10} {34},{8} {35},{6} " +
                "C {36},{4} {37},{1} {0},{1} Z",
                F(cx), F(top),
                F(cx + rx * 0.54), F(cx + rx * 0.86), F(top + 18), F(cx + rx * 0.94), F(midY - 8),
                F(cx + rx * 1.00), F(midY + 8), F(cx + rx * 1.06), F(cheekY - 2), F(cx + rx * 1.03), F(cheekY + 12),
                F(cx + rx * 1.08), F(cheekY + 26), F(cx + rx * 0.94), F(cheekY + 34),
                F(cx + rx * 0.96), F(chin - 20), F(cx + rx * 0.78), F(chin - 12),
                F(cx + rx * 0.56), F(chin + 2), F(cx + rx * 0.28), F(chin + 4), F(chin),
                F(cx - rx * 0.28), F(cx - rx * 0.56), F(cx - rx * 0.78),
                F(cx - rx * 0.96), F(cx - rx * 0.94), F(cx - rx * 1.08), F(cx - rx * 1.03),
                F(cx - rx * 1.06), F(cx - rx * 1.00), F(cx - rx * 0.94),
                F(cx - rx * 0.86), F(cx - rx * 0.54));
            return ParseGeo(p);
        }

        private static Geometry BuildEarGeometry(BodyMetrics m, string earType, bool isLeft, bool inner)
        {
            double cx = 320.0;
            double s = isLeft ? -1.0 : 1.0;
            double rx = m.HeadRx;
            double top = m.HeadTopY;

            if (earType == "fold")
            {
                double bx1 = cx + s * (rx * 0.36);
                double by1 = top + 6;
                double tipX = cx + s * (rx * 1.02);
                double tipY = top + 66;
                double bx2 = cx + s * (rx * 0.84);
                double by2 = top + 74;
                if (inner)
                {
                    return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                        "M {0},{1} Q {2},{3} {4},{5} Q {6},{7} {0},{1} Z",
                        F(cx + s * (rx * 0.68)), F(top + 38),
                        F(cx + s * (rx * 0.90)), F(top + 52),
                        F(cx + s * (rx * 0.86)), F(top + 66),
                        F(cx + s * (rx * 0.70)), F(top + 58)));
                }
                return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} C {2},{3} {4},{5} {6},{7} C {8},{9} {10},{11} {0},{1} Z",
                    F(bx1), F(by1),
                    F(cx + s * (rx * 0.86)), F(top - 10),
                    F(cx + s * (rx * 1.12)), F(top + 28),
                    F(tipX), F(tipY),
                    F(cx + s * (rx * 0.96)), F(top + 82),
                    F(bx2), F(by2)));
            }

            bool lynx = (earType == "lynx");
            double tipYVal = lynx ? Math.Max(46.0, top - 70.0) : Math.Max(50.0, top - 58.0);
            double tipXVal = cx + s * (rx * (lynx ? 0.84 : 0.78));
            double inBaseX = cx + s * (rx * 0.24);
            double inBaseY = top + 12.0;
            double outBaseX = cx + s * (rx * 0.90);
            double outBaseY = top + 74.0;

            if (inner)
            {
                double iTipX = cx + s * (rx * (lynx ? 0.74 : 0.68));
                double iTipY = tipYVal + (lynx ? 22.0 : 18.0);
                double iInX = cx + s * (rx * 0.35);
                double iInY = inBaseY + 14.0;
                double iOutX = cx + s * (rx * 0.78);
                double iOutY = outBaseY - 12.0;
                return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {2},{3} {4},{5} Q {6},{7} {8},{9} Q {10},{11} {0},{1} Z",
                    F(iInX), F(iInY),
                    F(cx + s * (rx * 0.56)), F(iTipY + 8),
                    F(iTipX), F(iTipY),
                    F(cx + s * (rx * 0.84)), F((iTipY + iOutY) * 0.52),
                    F(iOutX), F(iOutY),
                    F(cx + s * (rx * 0.54)), F(iOutY - 6)));
            }

            if (lynx)
            {
                double spireX = tipXVal + s * 6.0;
                double spireY = tipYVal - 8.0;
                return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {2},{3} {4},{5} L {6},{7} L {8},{9} Q {10},{11} {12},{13} Z",
                    F(inBaseX), F(inBaseY),
                    F(cx + s * (rx * 0.54)), F(tipYVal + 12),
                    F(tipXVal - s * 4), F(tipYVal + 4),
                    F(spireX), F(spireY),
                    F(tipXVal + s * 5), F(tipYVal + 14),
                    F(cx + s * (rx * 1.00)), F((tipYVal + outBaseY) * 0.52),
                    F(outBaseX), F(outBaseY)));
            }

            return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                "M {0},{1} Q {2},{3} {4},{5} Q {6},{7} {8},{9} Z",
                F(inBaseX), F(inBaseY),
                F(cx + s * (rx * 0.54)), F(tipYVal + 6),
                F(tipXVal), F(tipYVal),
                F(cx + s * (rx * 0.98)), F((tipYVal + outBaseY) * 0.50),
                F(outBaseX), F(outBaseY)));
        }

        // Natural integrated chest fur bib (hugs the neck/chest softly with organic tapered fur tufts!)
        private static Geometry BuildRuffGeometry(BodyMetrics m, bool slender)
        {
            double cx = 320.0;
            double topY = m.ChinY - 26.0;
            double botY = m.RuffBottomY;
            double w = m.RuffWidth;

            if (slender)
            {
                return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} " +
                    "Q {2},{3} {4},{5} " +
                    "Q {6},{7} {8},{9} " +
                    "Q {10},{11} {12},{13} " +
                    "Q {14},{15} {0},{16} " +
                    "Q {17},{15} {18},{13} " +
                    "Q {19},{11} {20},{9} " +
                    "Q {21},{7} {22},{5} " +
                    "Q {23},{3} {0},{1} Z",
                    F(cx), F(topY),
                    F(cx + w * 0.62), F(topY + 6), F(cx + w * 0.92), F(topY + 42),
                    F(cx + w * 0.84), F(topY + 68), F(cx + w * 0.56), F(botY - 30),
                    F(cx + w * 0.42), F(botY - 10), F(cx + w * 0.22), F(botY - 14),
                    F(cx + w * 0.10), F(botY + 6), F(botY + 10),
                    F(cx - w * 0.10), F(cx - w * 0.22),
                    F(cx - w * 0.42), F(cx - w * 0.56),
                    F(cx - w * 0.84), F(cx - w * 0.92),
                    F(cx - w * 0.62)));
            }

            return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                "M {0},{1} " +
                "Q {2},{3} {4},{5} " +
                "Q {6},{7} {8},{9} " +
                "Q {10},{11} {12},{13} " +
                "Q {14},{15} {0},{16} " +
                "Q {17},{15} {18},{13} " +
                "Q {19},{11} {20},{9} " +
                "Q {21},{7} {22},{5} " +
                "Q {23},{3} {0},{1} Z",
                F(cx), F(topY),
                F(cx + w * 0.68), F(topY + 8), F(cx + w * 0.94), F(topY + 48),
                F(cx + w * 0.90), F(topY + 80), F(cx + w * 0.60), F(botY - 22),
                F(cx + w * 0.44), F(botY - 4), F(cx + w * 0.24), F(botY - 10),
                F(cx + w * 0.10), F(botY + 8), F(botY + 4),
                F(cx - w * 0.10), F(cx - w * 0.24),
                F(cx - w * 0.44), F(cx - w * 0.60),
                F(cx - w * 0.90), F(cx - w * 0.94),
                F(cx - w * 0.68)));
        }

        // Smooth, solid, rounded lower seated torso tucked cleanly behind keyboard at Y=556 (ZERO bat-wing notches!)
        private static Geometry BuildBodyGeometry(BodyMetrics m)
        {
            double cx = 320.0;
            double topY = m.BodyTopY;
            double botY = 556.0;
            double hw = m.BodyHalfW;
            double topW = hw * 0.62;

            return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                "M {0},{1} " +
                "L {2},{1} " +
                "C {3},{4} {5},{6} {7},{8} " +
                "C {9},{10} {11},{12} {13},{12} " +
                "L {14},{12} " +
                "C {15},{12} {16},{10} {17},{8} " +
                "C {18},{6} {19},{4} {0},{1} Z",
                F(cx - topW), F(topY),
                F(cx + topW),
                F(cx + hw * 0.82), F(topY + 34), F(cx + hw * 1.02), F(topY + 100), F(cx + hw * 1.00), F(botY - 26),
                F(cx + hw * 0.98), F(botY - 4), F(cx + hw * 0.88), F(botY), F(cx + hw * 0.78),
                F(cx - hw * 0.78),
                F(cx - hw * 0.88), F(cx - hw * 0.98), F(cx - hw * 1.00),
                F(cx - hw * 1.02), F(cx - hw * 0.82)));
        }

        private static Geometry BuildTailGeometry(BodyMetrics m, string tailType)
        {
            double baseX = 320.0 + m.BodyHalfW * 0.74;
            double baseY = 516.0;

            if (tailType == "bobtail")
            {
                return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} C {2},{3} {4},{5} {6},{7} C {8},{9} {10},{11} {0},{1} Z",
                    F(baseX - 10), F(baseY - 22),
                    F(baseX + 34), F(baseY - 64), F(baseX + 82), F(baseY - 26), F(baseX + 64), F(baseY + 12),
                    F(baseX + 48), F(baseY + 38), F(baseX + 2), F(baseY + 26)));
            }

            if (tailType == "curved")
            {
                return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} " +
                    "C {2},{3} {4},{5} {6},{7} " +
                    "C {8},{9} {10},{11} {12},{13} " +
                    "C {14},{15} {16},{17} {18},{19} " +
                    "C {20},{21} {22},{23} {24},{25} Z",
                    F(baseX - 14), F(baseY - 8),
                    F(baseX + 48), F(baseY - 6), F(baseX + 94), F(baseY - 68), F(baseX + 84), F(baseY - 128),
                    F(baseX + 76), F(baseY - 166), F(baseX + 106), F(baseY - 190), F(baseX + 128), F(baseY - 172),
                    F(baseX + 146), F(baseY - 154), F(baseX + 120), F(baseY - 126), F(baseX + 122), F(baseY - 84),
                    F(baseX + 126), F(baseY - 16), F(baseX + 66), F(baseY + 34), F(baseX - 18), F(baseY + 26)));
            }

            return ParseGeo(string.Format(CultureInfo.InvariantCulture,
                "M {0},{1} " +
                "C {2},{3} {4},{5} {6},{7} " +
                "C {8},{9} {10},{11} {12},{13} " +
                "Q {14},{15} {16},{17} " +
                "Q {18},{19} {20},{21} " +
                "Q {22},{23} {24},{25} " +
                "C {26},{27} {28},{29} {30},{31} Z",
                F(baseX - 18), F(baseY - 12),
                F(baseX + 32), F(baseY - 22), F(baseX + 44), F(baseY - 96), F(baseX + 58), F(baseY - 148),
                F(baseX + 72), F(baseY - 198), F(baseX + 126), F(baseY - 210), F(baseX + 154), F(baseY - 172),
                F(baseX + 174), F(baseY - 142), F(baseX + 150), F(baseY - 108),
                F(baseX + 174), F(baseY - 84), F(baseX + 152), F(baseY - 52),
                F(baseX + 166), F(baseY - 24), F(baseX + 126), F(baseY + 8),
                F(baseX + 78), F(baseY + 32), F(baseX + 24), F(baseY + 32), F(baseX - 20), F(baseY + 22)));
        }

        private static DrawingVisual RenderToVisual(int w, int h, Action<DrawingContext> paint)
        {
            var dv = new DrawingVisual();
            using (var dc = dv.RenderOpen())
            {
                paint(dc);
            }
            return dv;
        }

        private static RenderTargetBitmap RenderBitmap(int w, int h, Action<DrawingContext> paint)
        {
            var dv = RenderToVisual(w, h, paint);
            var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
            rtb.Render(dv);
            rtb.Freeze();
            return rtb;
        }

        public static RenderTargetBitmap RenderBackBody(CatRecipe r)
        {
            var m = GetMetrics(r.BodyType);
            var st = GetStyle(r.ArtStyle);
            Color outline = ComputeOutlineColor(r);
            var strokePen = new Pen(new SolidColorBrush(Color.FromArgb(st.OutlineAlpha, outline.R, outline.G, outline.B)), st.OutlineWidth)
            {
                LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            strokePen.Freeze();

            Geometry bodyGeo = BuildBodyGeometry(m);
            Geometry tailGeo = BuildTailGeometry(m, r.TailType);

            Color tailBase = r.BaseColor;
            if (r.Pattern == "bicolor" || r.Pattern == "bangs" || r.Pattern == "tuxedo") tailBase = r.MarkColor;
            if (r.Pattern == "tuxedo") tailBase = r.BaseColor;

            return RenderBitmap(640, 640, dc =>
            {
                // 1. Fluffy Tail (behind torso)
                Brush tailGrad = st.FlatColors
                    ? (Brush)new SolidColorBrush(Blend(tailBase, Color.FromRgb(248, 244, 236), 0.08))
                    : new LinearGradientBrush(
                        ShiftLightness(tailBase, st.HighlightBoost * 1.1),
                        ShiftLightness(tailBase, -st.ShadowDepth * 1.05),
                        new Point(0.2, 0.1), new Point(0.85, 0.9));
                dc.DrawGeometry(tailGrad, null, tailGeo);

                // Tail markings clipped cleanly inside tailGeo
                dc.PushClip(tailGeo);
                if (r.Pattern == "tabby")
                {
                    var stripeBrush = new SolidColorBrush(Color.FromArgb(200, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B));
                    for (int k = 0; k < 5; k++)
                    {
                        double ty = 345 + k * 38;
                        dc.DrawEllipse(stripeBrush, null, new Point(515 + (k % 2) * 14, ty), 75, 11);
                    }
                }
                else if (r.Pattern == "point")
                {
                    var ptBrush = new RadialGradientBrush
                    {
                        Center = new Point(0.82, 0.25), GradientOrigin = new Point(0.82, 0.25),
                        RadiusX = 0.72, RadiusY = 0.72,
                        GradientStops = new GradientStopCollection
                        {
                            new GradientStop(r.MarkColor, 0.0),
                            new GradientStop(Color.FromArgb(190, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B), 0.45),
                            new GradientStop(Color.FromArgb(0, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B), 1.0)
                        }
                    };
                    dc.DrawRectangle(ptBrush, null, new Rect(350, 240, 290, 340));
                }
                else if (r.Pattern == "calico")
                {
                    dc.DrawEllipse(new SolidColorBrush(r.MarkColor), null, new Point(515, 390), 68, 52);
                    dc.DrawEllipse(new SolidColorBrush(r.MarkColor2), null, new Point(545, 470), 58, 48);
                }
                var tailGlow = new RadialGradientBrush
                {
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(40, 255, 255, 255), 0.0),
                        new GradientStop(Color.FromArgb(0, 255, 255, 255), 1.0)
                    }
                };
                dc.DrawEllipse(tailGlow, null, new Point(512, 398), 48, 72);
                dc.Pop();
                dc.DrawGeometry(null, strokePen, tailGeo);

                // 2. Seated Lower Torso
                Brush bodyGrad = MakeFurBrush(r.BaseColor, st, false, 0.85, 1.05);
                dc.DrawGeometry(bodyGrad, null, bodyGeo);

                // Body markings clipped inside bodyGeo
                dc.PushClip(bodyGeo);
                if (r.Pattern == "bicolor")
                {
                    var mBrush = new SolidColorBrush(r.MarkColor);
                    dc.DrawEllipse(mBrush, null, new Point(218, 435), 76, 86);
                    dc.DrawEllipse(mBrush, null, new Point(422, 435), 76, 86);
                }
                else if (r.Pattern == "calico")
                {
                    dc.DrawEllipse(new SolidColorBrush(r.MarkColor), null, new Point(225, 442), 78, 80);
                    dc.DrawEllipse(new SolidColorBrush(r.MarkColor2), null, new Point(415, 452), 74, 72);
                }
                else if (r.Pattern == "tabby")
                {
                    var tBrush = new SolidColorBrush(Color.FromArgb(145, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B));
                    for (int k = 0; k < 3; k++)
                    {
                        dc.DrawEllipse(tBrush, null, new Point(210, 415 + k * 42), 54, 10);
                        dc.DrawEllipse(tBrush, null, new Point(430, 415 + k * 42), 54, 10);
                    }
                }
                // Soft belly center highlight
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(72, r.RuffColor.R, r.RuffColor.G, r.RuffColor.B)), null, new Point(320, 465), m.BodyHalfW * 0.52, 82);
                // Ambient shadow right beneath chest ruff
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(42, outline.R, outline.G, outline.B)), null, new Point(320, m.BodyTopY + 42), m.RuffWidth * 0.85, 44);
                dc.Pop();

                dc.DrawGeometry(null, strokePen, bodyGeo);
            });
        }

        public static RenderTargetBitmap RenderHead(CatRecipe r, string mode)
        {
            // mode: "open" (true alpha=0 eye cutouts!), "blink" (⌣ ⌣), "happy" (⌒ ⌒ + extra rosy blush)
            var m = GetMetrics(r.BodyType);
            var st = GetStyle(r.ArtStyle);
            Color outline = ComputeOutlineColor(r);
            var strokePen = new Pen(new SolidColorBrush(Color.FromArgb(st.OutlineAlpha, outline.R, outline.G, outline.B)), st.OutlineWidth)
            {
                LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            strokePen.Freeze();

            var thinPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(st.FlatColors ? 225 : 175), outline.R, outline.G, outline.B)), st.ThinWidth)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            thinPen.Freeze();

            Geometry headGeo = BuildHeadGeometry(m);
            Geometry earL = BuildEarGeometry(m, r.EarType, true, false);
            Geometry earR = BuildEarGeometry(m, r.EarType, false, false);
            Geometry earInL = BuildEarGeometry(m, r.EarType, true, true);
            Geometry earInR = BuildEarGeometry(m, r.EarType, false, true);
            Geometry ruffGeo = BuildRuffGeometry(m, r.BodyType == "slender");

            double lx = 320.0 - m.EyeSep;
            double rx = 320.0 + m.EyeSep;
            double ey = m.EyeY;

            // Eye cutout geometry (ONLY applied when mode == "open"!)
            Geometry openClip = null;
            if (mode == "open")
            {
                var eyesGroup = new GeometryGroup();
                eyesGroup.Children.Add(new EllipseGeometry(new Point(lx, ey), m.ClipRx, m.ClipRy));
                eyesGroup.Children.Add(new EllipseGeometry(new Point(rx, ey), m.ClipRx, m.ClipRy));
                openClip = new CombinedGeometry(GeometryCombineMode.Exclude, new RectangleGeometry(new Rect(0, 0, 640, 640)), eyesGroup);
                openClip.Freeze();
            }

            Color earLColor = r.BaseColor;
            Color earRColor = r.BaseColor;
            if (r.Pattern == "bicolor" || r.Pattern == "point" || r.Pattern == "bangs")
            {
                earLColor = r.MarkColor; earRColor = r.MarkColor;
            }
            else if (r.Pattern == "calico")
            {
                earLColor = r.MarkColor; earRColor = r.MarkColor2;
            }

            Color innerEarPink = Blend(r.NoseColor, Color.FromRgb(255, 224, 226), 0.32);

            return RenderBitmap(640, 640, dc =>
            {
                if (openClip != null) dc.PushClip(openClip);

                // 1. Soft Integrated Chest Ruff
                Brush ruffGrad = MakeFurBrush(r.RuffColor, st, true, 0.55, 0.65);
                var softRuffPen = new Pen(new SolidColorBrush(Color.FromArgb(st.RuffOutlineAlpha, outline.R, outline.G, outline.B)), st.RuffOutlineWidth)
                {
                    LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
                };
                dc.DrawGeometry(ruffGrad, null, ruffGeo);
                dc.PushClip(ruffGeo);
                if (!st.FlatColors)
                {
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(38, outline.R, outline.G, outline.B)), null, new Point(320, m.ChinY + 4), m.HeadRx * 0.50, 24);
                }
                dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb((byte)(st.FlatColors ? 110 : 60), outline.R, outline.G, outline.B)), st.FlatColors ? 2.4 : 2.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round },
                    ParseGeo(string.Format(CultureInfo.InvariantCulture,
                        "M {0},{1} Q {2},{3} {4},{5} M {6},{1} Q {7},{3} {8},{5}",
                        F(320 - 28), F(m.ChinY + 24), F(320 - 20), F(m.ChinY + 46), F(320 - 8), F(m.ChinY + 54),
                        F(320 + 28), F(320 + 20), F(320 + 8))));
                dc.Pop();
                dc.DrawGeometry(null, softRuffPen, ruffGeo);

                // 2. Ears (behind head for upright/lynx; drawn after head for fold!)
                Action drawEars = () =>
                {
                    Action<Geometry, Geometry, Color> paintOneEar = (eg, ig, ec) =>
                    {
                        Brush eGrad = MakeFurBrush(ec, st, true, 0.75, 0.70);
                        dc.DrawGeometry(eGrad, strokePen, eg);
                        Brush inGrad = st.FlatColors
                            ? (Brush)new SolidColorBrush(innerEarPink)
                            : new LinearGradientBrush(innerEarPink, Blend(innerEarPink, ec, 0.45), 90);
                        dc.DrawGeometry(inGrad, null, ig);
                    };
                    paintOneEar(earL, earInL, earLColor);
                    paintOneEar(earR, earInR, earRColor);
                };
                if (r.EarType != "fold") drawEars();

                // 3. Main Head Fill (adapts smoothly to Cel / Pastel / Journal style!)
                Brush headGrad = MakeFurBrush(r.BaseColor, st, false, 1.0, 0.90);
                dc.DrawGeometry(headGrad, null, headGeo);

                // 4. Clipped Coat Pattern Markings inside Head
                dc.PushClip(headGeo);
                DrawHeadMarkings(dc, r, m);

                // Subtle warm muzzle cushion highlight (keeps nose & ':3' mouth crisp even on dark Siamese/black cats!)
                Color muzzleCol = (r.Pattern == "tuxedo" || r.Pattern == "tabby")
                    ? r.RuffColor
                    : (r.Pattern == "point" ? Blend(r.BaseColor, r.MarkColor, 0.45) : ShiftLightness(r.BaseColor, 0.18));
                byte muzzleAlpha = (r.Pattern == "tuxedo") ? (byte)235 : (r.Pattern == "point" ? (byte)135 : (byte)115);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(muzzleAlpha, muzzleCol.R, muzzleCol.G, muzzleCol.B)),
                    null, new Point(320, ey + 50), 46, 29);

                // Soft cute brow dots (豆豆眉)
                Color browDot = (r.Pattern == "solid" || r.Pattern == "point")
                    ? ShiftLightness(r.BaseColor, -0.22)
                    : Blend(r.MarkColor, outline, 0.35);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(135, browDot.R, browDot.G, browDot.B)), null, new Point(lx + 10, ey - m.ClipRy - 16), 7, 4.2);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(135, browDot.R, browDot.G, browDot.B)), null, new Point(rx - 10, ey - m.ClipRy - 16), 7, 4.2);

                // Soft Rosy Cheek Blush (flat kawaii sticker oval in journal style, dreamy gradient in cel/pastel!)
                if (r.ShowBlush || mode == "happy" || r.ArtStyle == "pastel")
                {
                    byte bAlpha = (mode == "happy") ? (byte)146 : (r.ArtStyle == "pastel" ? (byte)112 : (byte)86);
                    Brush blushBrush;
                    if (st.FlatBlush)
                    {
                        blushBrush = new SolidColorBrush(Color.FromArgb((byte)(mode == "happy" ? 150 : 115), 255, 152, 174));
                    }
                    else
                    {
                        blushBrush = new RadialGradientBrush
                        {
                            GradientStops = new GradientStopCollection
                            {
                                new GradientStop(Color.FromArgb(bAlpha, 255, 134, 158), 0.0),
                                new GradientStop(Color.FromArgb((byte)(bAlpha / 2), 255, 148, 170), 0.55),
                                new GradientStop(Color.FromArgb(0, 255, 165, 185), 1.0)
                            }
                        };
                    }
                    double bw = st.FlatBlush ? 19 : 24;
                    double bh = st.FlatBlush ? 10 : 13;
                    dc.DrawEllipse(blushBrush, null, new Point(lx - m.ClipRx * 0.82, ey + m.ClipRy + 14), bw, bh);
                    dc.DrawEllipse(blushBrush, null, new Point(rx + m.ClipRx * 0.82, ey + m.ClipRy + 14), bw, bh);
                }
                dc.Pop();

                // Head crisp outer stroke
                dc.DrawGeometry(null, strokePen, headGeo);

                // Folded ears sit neatly over the top sides of the head
                if (r.EarType == "fold") drawEars();

                // 5. Nose, Cute ':3' Mouth & Delicate Whiskers (contrast-aware on dark point/black cats!)
                double noseY = ey + 34.0;
                Color noseFill = r.NoseColor;
                Color mouthInk = outline;
                if (r.Pattern == "point")
                {
                    noseFill = Blend(r.NoseColor, Color.FromRgb(186, 136, 128), 0.45);
                    mouthInk = Color.FromRgb(42, 28, 22);
                }
                var noseGeo = ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} C {2},{1} {3},{4} {5},{6} C {7},{8} {9},{8} {10},{6} C {11},{4} {12},{1} {0},{1} Z",
                    F(320), F(noseY - 6),
                    F(320 + 9), F(320 + 11), F(noseY - 2), F(320 + 6), F(noseY + 5),
                    F(320 + 2), F(noseY + 9), F(320 - 2), F(320 - 6),
                    F(320 - 11), F(320 - 9)));
                dc.DrawGeometry(new SolidColorBrush(noseFill), new Pen(new SolidColorBrush(mouthInk), 2.0), noseGeo);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(185, 255, 255, 255)), null, new Point(317.5, noseY - 2.5), 2.8, 1.6);

                // Gentle cat ':3' mouth
                double mouthY = noseY + 8.0;
                double smileLift = (mode == "happy") ? -3.0 : 0.0;
                var mouthGeo = ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M 320,{0} L 320,{1} " +
                    "M 320,{1} C 314,{2} 302,{2} 296,{3} " +
                    "M 320,{1} C 326,{2} 338,{2} 344,{3}",
                    F(noseY + 6), F(mouthY + 4), F(mouthY + 15), F(mouthY + 7 + smileLift)));
                if (r.Pattern == "point")
                {
                    dc.DrawGeometry(null, new Pen(new SolidColorBrush(Color.FromArgb(115, 248, 232, 214)), 5.2) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round }, mouthGeo);
                }
                var mouthPen = new Pen(new SolidColorBrush(mouthInk), 3.0) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
                dc.DrawGeometry(null, mouthPen, mouthGeo);

                // Cute whiskers on both cheeks
                double wxL = 320 - m.HeadRx * 0.72;
                double wxR = 320 + m.HeadRx * 0.72;
                double wy = ey + 40;
                dc.DrawGeometry(null, thinPen, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {2},{3} {4},{5} M {0},{6} Q {2},{7} {4},{8} M {0},{9} Q {2},{10} {4},{11}",
                    F(wxL), F(wy - 8), F(wxL - 28), F(wy - 14), F(wxL - 52), F(wy - 12),
                    F(wy + 4), F(wy + 4), F(wy + 8),
                    F(wy + 16), F(wy + 20), F(wy + 26))));
                dc.DrawGeometry(null, thinPen, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {2},{3} {4},{5} M {0},{6} Q {2},{7} {4},{8} M {0},{9} Q {2},{10} {4},{11}",
                    F(wxR), F(wy - 8), F(wxR + 28), F(wy - 14), F(wxR + 52), F(wy - 12),
                    F(wy + 4), F(wy + 4), F(wy + 8),
                    F(wy + 16), F(wy + 20), F(wy + 26))));

                if (openClip != null) dc.Pop();

                // 6. Smooth Expressive Eye Rims (adapts stroke weight/softness to ArtStyle!)
                Color lashColor = (r.ArtStyle == "pastel")
                    ? Blend(outline, Color.FromRgb(78, 56, 48), 0.52)
                    : Blend(outline, Color.FromRgb(42, 30, 26), 0.58);
                var upperLashPen = new Pen(new SolidColorBrush(lashColor), st.LashWidth) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
                var lowerLashPen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(st.FlatColors ? 185 : 145), lashColor.R, lashColor.G, lashColor.B)), st.ThinWidth) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };

                double[] exs = new[] { lx, rx };
                for (int i = 0; i < 2; i++)
                {
                    double ex = exs[i];
                    bool isLeft = (i == 0);
                    double s = isLeft ? -1.0 : 1.0;

                    if (mode == "open")
                    {
                        dc.DrawGeometry(null, upperLashPen, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                            "M {0},{1} C {2},{3} {4},{3} {5},{6}",
                            F(ex - s * m.ClipRx * 0.94), F(ey - m.ClipRy * 0.14),
                            F(ex - s * m.ClipRx * 0.58), F(ey - m.ClipRy * 1.18),
                            F(ex + s * m.ClipRx * 0.58),
                            F(ex + s * m.ClipRx * 1.00), F(ey - m.ClipRy * 0.16))));
                        dc.DrawGeometry(null, lowerLashPen, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                            "M {0},{1} Q {2},{3} {4},{1}",
                            F(ex - m.ClipRx * 0.72), F(ey + m.ClipRy * 0.70),
                            F(ex), F(ey + m.ClipRy * 1.12),
                            F(ex + m.ClipRx * 0.72))));
                    }
                    else if (mode == "blink")
                    {
                        dc.DrawGeometry(null, upperLashPen, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                            "M {0},{1} Q {2},{3} {4},{1}",
                            F(ex - s * m.ClipRx * 0.84), F(ey - 2),
                            F(ex), F(ey + m.ClipRy * 0.76),
                            F(ex + s * m.ClipRx * 0.86))));
                    }
                    else
                    {
                        dc.DrawGeometry(null, upperLashPen, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                            "M {0},{1} Q {2},{3} {4},{1}",
                            F(ex - m.ClipRx * 0.86), F(ey + m.ClipRy * 0.28),
                            F(ex), F(ey - m.ClipRy * 0.78),
                            F(ex + m.ClipRx * 0.86))));
                    }
                }
            });
        }

        private static void DrawHeadMarkings(DrawingContext dc, CatRecipe r, BodyMetrics m)
        {
            double cx = 320.0;
            double top = m.HeadTopY;
            double ey = m.EyeY;
            double rx = m.HeadRx;
            var markBrush = new SolidColorBrush(r.MarkColor);
            var mark2Brush = new SolidColorBrush(r.MarkColor2);

            if (r.Pattern == "bicolor")
            {
                dc.DrawGeometry(markBrush, null, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} C {2},{3} {4},{5} {6},{7} L {8},{9} L {8},{1} Z",
                    F(cx - 2), F(top - 10),
                    F(cx - 10), F(ey - 22), F(cx - 32), F(ey + 6), F(cx - rx * 1.15), F(ey + 36),
                    F(cx - rx * 1.2), F(top - 10))));
                dc.DrawGeometry(markBrush, null, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} C {2},{3} {4},{5} {6},{7} L {8},{9} L {8},{1} Z",
                    F(cx + 2), F(top - 10),
                    F(cx + 10), F(ey - 22), F(cx + 32), F(ey + 6), F(cx + rx * 1.15), F(ey + 36),
                    F(cx + rx * 1.2), F(top - 10))));
            }
            else if (r.Pattern == "point")
            {
                var ptMask = new RadialGradientBrush
                {
                    Center = new Point(0.5, 0.52), GradientOrigin = new Point(0.5, 0.52),
                    RadiusX = 0.50, RadiusY = 0.44,
                    GradientStops = new GradientStopCollection
                    {
                        new GradientStop(Color.FromArgb(180, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B), 0.0),
                        new GradientStop(Color.FromArgb(145, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B), 0.52),
                        new GradientStop(Color.FromArgb(0, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B), 1.0)
                    }
                };
                dc.DrawEllipse(ptMask, null, new Point(cx, ey + 20), rx * 0.80, 88);
            }
            else if (r.Pattern == "tabby")
            {
                var stripeFill = new SolidColorBrush(Color.FromArgb(205, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B));
                dc.DrawGeometry(stripeFill, null, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {2},{3} {0},{4} Q {5},{3} {0},{1} Z",
                    F(cx), F(top + 2), F(cx + 8), F(top + 24), F(top + 48), F(cx - 8))));
                dc.DrawGeometry(stripeFill, null, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {2},{3} {4},{5} Q {6},{7} {0},{1} Z",
                    F(cx - 18), F(top + 4), F(cx - 28), F(top + 28), F(cx - 24), F(top + 52), F(cx - 14), F(top + 30))));
                dc.DrawGeometry(stripeFill, null, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                    "M {0},{1} Q {2},{3} {4},{5} Q {6},{7} {0},{1} Z",
                    F(cx + 18), F(top + 4), F(cx + 28), F(top + 28), F(cx + 24), F(top + 52), F(cx + 14), F(top + 30))));
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(62, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B)), null, new Point(cx, top + 12), rx * 0.62, 30);
                var cFill = new SolidColorBrush(Color.FromArgb(180, r.MarkColor.R, r.MarkColor.G, r.MarkColor.B));
                for (int side = -1; side <= 1; side += 2)
                {
                    dc.DrawGeometry(cFill, null, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                        "M {0},{1} Q {2},{3} {4},{5} Q {2},{6} {0},{7} Z",
                        F(cx + side * rx * 1.06), F(ey + 6), F(cx + side * rx * 0.86), F(ey + 9), F(cx + side * rx * 0.68), F(ey + 16), F(ey + 17), F(ey + 16))));
                    dc.DrawGeometry(cFill, null, ParseGeo(string.Format(CultureInfo.InvariantCulture,
                        "M {0},{1} Q {2},{3} {4},{5} Q {2},{6} {0},{7} Z",
                        F(cx + side * rx * 1.04), F(ey + 28), F(cx + side * rx * 0.84), F(ey + 30), F(cx + side * rx * 0.68), F(ey + 36), F(ey + 37), F(ey + 37))));
                }
            }
            else if (r.Pattern == "calico")
            {
                dc.DrawEllipse(markBrush, null, new Point(cx - rx * 0.64, top + 46), rx * 0.62, 68);
                dc.DrawEllipse(mark2Brush, null, new Point(cx + rx * 0.72, top + 58), rx * 0.56, 62);
                dc.DrawEllipse(markBrush, null, new Point(cx + rx * 0.86, ey + 52), 42, 34);
            }
            else if (r.Pattern == "tuxedo")
            {
                dc.DrawEllipse(new SolidColorBrush(r.RuffColor), null, new Point(cx, m.ChinY - 22), 54, 34);
            }
            else if (r.Pattern == "bangs")
            {
                dc.DrawEllipse(markBrush, null, new Point(cx - rx * 0.44, top + 24), rx * 0.56, 52);
                dc.DrawEllipse(markBrush, null, new Point(cx + rx * 0.48, top + 22), rx * 0.54, 48);
            }
        }

        public static RenderTargetBitmap RenderPaw(CatRecipe r, bool isLeft)
        {
            var st = GetStyle(r.ArtStyle);
            Color outline = ComputeOutlineColor(r);
            Color pawCol = r.WhitePaws ? r.RuffColor : (r.Pattern == "point" ? r.MarkColor : r.BaseColor);
            var strokePen = new Pen(new SolidColorBrush(Color.FromArgb(st.OutlineAlpha, outline.R, outline.G, outline.B)), st.PawOutlineWidth)
            {
                LineJoin = PenLineJoin.Round, StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            strokePen.Freeze();

            var toePen = new Pen(new SolidColorBrush(Color.FromArgb((byte)(st.FlatColors ? 225 : 165), outline.R, outline.G, outline.B)), st.FlatColors ? 3.2 : 2.6)
            {
                StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round
            };
            toePen.Freeze();

            return RenderBitmap(164, 108, dc =>
            {
                dc.PushTransform(new RotateTransform(isLeft ? 8.0 : -8.0, 82, 54));

                var pawGeo = ParseGeo("M 30,58 C 28,28 54,18 82,18 C 110,18 136,28 134,58 C 132,82 110,90 82,90 C 54,90 32,82 30,58 Z");
                Brush grad = MakeFurBrush(pawCol, st, false, 1.0, 1.05);
                dc.DrawGeometry(grad, strokePen, pawGeo);

                dc.DrawGeometry(null, toePen, ParseGeo("M 66,86 Q 66,70 69,62 M 98,86 Q 98,70 95,62"));
                dc.Pop();
            });
        }

        public static Dictionary<string, object> BuildManifestDict(CatRecipe r)
        {
            var m = GetMetrics(r.BodyType);
            Color outline = ComputeOutlineColor(r);
            Color armBase = (r.Pattern == "tuxedo") ? r.BaseColor : r.BaseColor;
            Color armTip = r.WhitePaws ? r.RuffColor : (r.Pattern == "point" ? r.MarkColor : ShiftLightness(r.BaseColor, 0.08));

            Color eyeL = r.LeftEyeColor;
            Color eyeR = r.Heterochromia ? r.RightEyeColor : r.LeftEyeColor;

            Func<double, Color, Dictionary<string, object>> makeEye = (cx, col) => new Dictionary<string, object>
            {
                { "cx", Math.Round(cx, 1) },
                { "cy", Math.Round(m.EyeY, 1) },
                { "clipRx", Math.Round(m.ClipRx, 1) },
                { "clipRy", Math.Round(m.ClipRy, 1) },
                { "pupilDiam", Math.Round(m.PupilDiam, 1) },
                { "irisInner", ToHex(ShiftLightness(col, 0.28)) },
                { "irisMid", ToHex(col) },
                { "irisOuter", ToHex(ShiftLightness(col, -0.34)) },
                { "pupilCenter", "#382820" },
                { "pupilEdge", "#16100E" },
                { "hlSize", 10.5 },
                { "hlAlpha", 255 }
            };

            return new Dictionary<string, object>
            {
                { "id", SanitizeId(r.Id) },
                { "name", string.IsNullOrEmpty(r.Name) ? "我的小猫" : r.Name.Trim() },
                { "order", 20 },
                { "scale", m.Scale },
                { "eyes", new Dictionary<string, object>
                    {
                        { "maxLookX", 7.2 },
                        { "maxLookY", 4.8 },
                        { "left", makeEye(320.0 - m.EyeSep, eyeL) },
                        { "right", makeEye(320.0 + m.EyeSep, eyeR) }
                    }
                },
                { "arms", new Dictionary<string, object>
                    {
                        { "halfWUpper", m.HalfWUpper },
                        { "halfWWrist", m.HalfWWrist },
                        { "pawWidth", m.PawW },
                        { "pawHeight", m.PawH },
                        { "leftShoulderX", 320.0 - m.ShoulderSep },
                        { "rightShoulderX", 320.0 + m.ShoulderSep },
                        { "shoulderY", m.ShoulderY },
                        { "leftRestX", 260.0 },
                        { "rightRestX", 380.0 },
                        { "restY", 524.0 },
                        { "maxSideReach", 132.0 },
                        { "outerBulge", 6.5 },
                        { "outerBulgeStretch", 3.0 },
                        { "innerPinch", 3.0 },
                        { "innerPinchStretch", 1.5 },
                        { "innerCurveEnd", 2.0 },
                        { "mouseLeanAngle", 10.5 },
                        { "mouseLeanShiftX", 24.0 },
                        { "solidShoulder", m.SolidShoulder },
                        { "furTop", ToHex(ShiftLightness(armBase, -0.04)) },
                        { "furMid", ToHex(armBase) },
                        { "furLow", ToHex(Blend(armBase, armTip, 0.65)) },
                        { "furTip", ToHex(armTip) },
                        { "strokeColor", ToHex(outline) }
                    }
                },
                { "shockFx", new Dictionary<string, object> { { "x", 136.0 }, { "y", 116.0 } } }
            };
        }

        public static string SanitizeId(string raw)
        {
            if (string.IsNullOrEmpty(raw)) return "custom_cat_" + DateTime.Now.ToString("MMddHHmm");
            var sb = new StringBuilder();
            for (int i = 0; i < raw.Length; i++)
            {
                char ch = raw[i];
                if ((ch >= 'a' && ch <= 'z') || (ch >= 'A' && ch <= 'Z') || (ch >= '0' && ch <= '9') || ch == '_' || ch == '-')
                    sb.Append(char.ToLowerInvariant(ch));
            }
            string res = sb.ToString().Trim('_', '-');
            if (string.IsNullOrEmpty(res)) res = "custom_cat_" + DateTime.Now.ToString("MMddHHmm");
            if (res == "agou" || res == "chenpi" || res == "_template") res = "my_" + res;
            return res;
        }

        private static void SavePng(BitmapSource bmp, string path)
        {
            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using (var fs = new FileStream(path, FileMode.Create, FileAccess.Write))
            {
                enc.Save(fs);
            }
        }

        // Writes a 100% standard packs/cats/<id>/ folder compatible with Packs.cs & hot-reload!
        public static string SaveToPackDirectory(CatRecipe recipe, string packsCatsDir)
        {
            string id = SanitizeId(recipe.Id);
            recipe.Id = id;
            string dir = Path.Combine(packsCatsDir, id);
            Directory.CreateDirectory(dir);

            var manifest = BuildManifestDict(recipe);
            File.WriteAllText(Path.Combine(dir, "cat.json"), Json.Serialize(manifest), Encoding.UTF8);

            SavePng(RenderBackBody(recipe), Path.Combine(dir, "back_body.png"));
            SavePng(RenderHead(recipe, "open"), Path.Combine(dir, "head_open.png"));
            SavePng(RenderHead(recipe, "blink"), Path.Combine(dir, "head_blink.png"));
            SavePng(RenderHead(recipe, "happy"), Path.Combine(dir, "head_happy.png"));
            SavePng(RenderPaw(recipe, true), Path.Combine(dir, "paw_left.png"));
            SavePng(RenderPaw(recipe, false), Path.Combine(dir, "paw_right.png"));

            return id;
        }

        // Exports a 100% standard shareable .zip skin pack compatible with PaletteWindow drag-and-drop import!
        public static void ExportToZip(CatRecipe recipe, string zipPath)
        {
            string tmpRoot = Path.Combine(Path.GetTempPath(), "RagdollClack_CatExport_" + Guid.NewGuid().ToString("N"));
            try
            {
                SaveToPackDirectory(recipe, tmpRoot);
                if (File.Exists(zipPath)) File.Delete(zipPath);
                ZipFile.CreateFromDirectory(tmpRoot, zipPath, CompressionLevel.Optimal, false);
            }
            finally
            {
                try { if (Directory.Exists(tmpRoot)) Directory.Delete(tmpRoot, true); } catch { }
            }
        }
    }
}
