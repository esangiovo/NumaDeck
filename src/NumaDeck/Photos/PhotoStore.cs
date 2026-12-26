using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.IO;
using System.Net;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using static NumaDeck.Localizer;

namespace NumaDeck
{
    /// <summary>
    /// Finds a photo of each graphics card, by model, on Wikimedia Commons (free licenses only).
    /// </summary>
    internal class PhotoStore
    {
        private static string ApiUrl = "https://commons.wikimedia.org/w/api.php";
        private readonly string folder;
        private readonly Dictionary<string, Image> photos = new Dictionary<string, Image>();
        private readonly Dictionary<string, PhotoRecord> records = new Dictionary<string, PhotoRecord>();
        private readonly Dictionary<string, List<FoundPhoto>> candidates = new Dictionary<string, List<FoundPhoto>>();
        private readonly HashSet<string> attempted = new HashSet<string>();
        public volatile bool IsSearching;
        public event Action Changed = delegate
        {
        };
        public event Action<string> Notice = delegate
        {
        };

        public PhotoStore(string p)
        {
            folder = Path.Combine(p, "images");
            try
            {
                ServicePointManager.SecurityProtocol = (SecurityProtocolType)(3072 | 12288);
            }
            catch (Exception ignored)
            {
                Suppressed.Note(ignored);
                try
                {
                    ServicePointManager.SecurityProtocol = (SecurityProtocolType)3072;
                }
                catch (Exception inner)
                {
                    Suppressed.Note(inner);
                }
            }
        }

        private static string KeyFor(GpuDevice g)
        {
            var m = Regex.Match(g.Id, "VEN_(\\w{4})&DEV_(\\w{4})&SUBSYS_(\\w{8})", RegexOptions.IgnoreCase);
            return "card-" + (m.Success ? m.Groups[1].Value + "-" + m.Groups[2].Value + "-" + m.Groups[3].Value : "bus" + g.Bus);
        }

        private string FileFor(GpuDevice g, string ext) => Path.Combine(folder, KeyFor(g) + ext);

        public Image GetPhoto(GpuDevice g)
        {
            string a = KeyFor(g);
            lock (photos)
            {
                Image i;
                if (photos.TryGetValue(a, out i))
                    return i;
                try
                {
                    string f = FileFor(g, ".png");
                    if (File.Exists(f))
                    {
                        using (var s = new MemoryStream(File.ReadAllBytes(f)))
                        using (var x = Image.FromStream(s))
                            i = new Bitmap(x);
                    }
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                    i = null;
                }

                return photos[a] = i;
            }
        }

        public PhotoRecord GetRecord(GpuDevice g)
        {
            string a = KeyFor(g);
            lock (photos)
            {
                PhotoRecord f;
                if (records.TryGetValue(a, out f))
                    return f;
                f = new PhotoRecord();
                try
                {
                    string p = FileFor(g, ".txt");
                    if (File.Exists(p))
                    {
                        foreach (var l in File.ReadAllLines(p, Encoding.UTF8))
                        {
                            int i = l.IndexOf('=');
                            if (i < 0)
                                continue;
                            string k = l.Substring(0, i), v = l.Substring(i + 1);
                            int n;
                            DateTime d;
                            if (k == "source")
                                f.Source = v;
                            else if (k == "title")
                                f.Title = v;
                            else if (k == "author")
                                f.Author = v;
                            else if (k == "license")
                                f.License = v;
                            else if (k == "page")
                                f.Page = v;
                            else if (k == "similar")
                                f.IsSimilarModel = v == "yes";
                            else if (k == "choice" && int.TryParse(v, out n))
                                f.ChoiceIndex = n;
                            else if (k == "date" && DateTime.TryParse(v, out d))
                                f.When = d;
                        }
                    }
                    else if (File.Exists(FileFor(g, ".png")))
                        f.Source = "own";
                }
                catch (Exception ignored)
                {
                    Suppressed.Note(ignored);
                }

                return records[a] = f;
            }
        }

        private void Store(GpuDevice g, PhotoRecord f, Image i)
        {
            Directory.CreateDirectory(folder);
            f.When = DateTime.Now;
            string a = FileFor(g, ".png");
            if (i != null)
                i.Save(a, ImageFormat.Png);
            else if (File.Exists(a))
                File.Delete(a);
            File.WriteAllText(FileFor(g, ".txt"),
                "source=" + f.Source + "\r\ntitle=" + f.Title + "\r\nauthor=" + f.Author + "\r\nlicense=" + f.License + "\r\npage="
                    + f.Page + "\r\nsimilar=" + (f.IsSimilarModel ? "yes" : "off") + "\r\nchoice=" + f.ChoiceIndex + "\r\ndate="
                    + f.When.ToString("s") + "\r\n",
                Encoding.UTF8);
            lock (photos)
            {
                photos[KeyFor(g)] = i;
                records[KeyFor(g)] = f;
            }
        }

        public void UseOwn(GpuDevice g, Image i)
        {
            Store(g, new PhotoRecord { Source = "own" }, RemoveBackground(Downscale(i)));
        }

        public void UseDrawing(GpuDevice g)
        {
            Store(g, new PhotoRecord { Source = "drawing" }, null);
        }

        // Brand that built the card, from the code it reports.
        private static readonly string[] KnownBrands =
        {
            "1043 ASUS",
            "1458 Gigabyte",
            "1462 MSI",
            "1DA2 Sapphire",
            "1EAE XFX",
            "148C PowerColor",
            "1849 ASRock",
            "3842 EVGA",
            "19DA Zotac",
            "1569 Palit",
            "10B0 Gainward",
            "196E PNY",
            "1B4C Galax",
            "7377 Colorful",
            "10DE NVIDIA",
            "1002 AMD",
            "8086 Intel",
            "1028 Dell",
            "103C HP",
            "17AA Lenovo",
            "1682 XFX",
            "174B Sapphire",
            "1787 HIS",
            "196D Club 3D",
            "1ACC Point of View",
            "1025 Acer",
            "1B0A Pegatron",
            "1F2 Inno3D"
        };

        public static string BoardBrand(GpuDevice g)
        {
            var m = Regex.Match(g.Id, "SUBSYS_\\w{4}(\\w{4})", RegexOptions.IgnoreCase);
            if (m.Success)
            {
                foreach (var x in KnownBrands)
                {
                    if (x.StartsWith(m.Groups[1].Value + " ", StringComparison.OrdinalIgnoreCase))
                        return x.Substring(5);
                }
            }

            return null;
        }

        // "AMD Radeon RX 7900 XT" becomes RX, 7900 and XT. Integrated and laptop graphics have no card photo.
        public static bool TryParseModel(string name, out string series, out string number, out string suffix)
        {
            series = number = suffix = "";
            string n = Regex.Replace(name ?? "", "\\((R|TM)\\)", " ", RegexOptions.IgnoreCase);
            if (Regex.IsMatch(n, "UHD|HD Graphics|Iris|Laptop|Mobile|Max-Q|Microsoft|Virtual|Vega \\d+ Graphics|Radeon\\s+Graphics",
                RegexOptions.IgnoreCase))
                return false;
            var m = Regex.Match(n,
                "\\b(RTX PRO|RX Vega|Radeon VII|RX|RTX|GTX|GTS|GT|R5|R7|R9|HD|Arc|Quadro|Radeon Pro|TITAN)?\\s*([ABWPKT]?\\d{2,5})\\s*(XTX|XT|GRE|Ti SUPER|Ti|SUPER|X2|X|D|M)?\\b",
                RegexOptions.IgnoreCase);
            if (!m.Success)
                return false;
            series = m.Groups[1].Value;
            number = m.Groups[2].Value;
            suffix = m.Groups[3].Value;
            return true;
        }

        private static Regex ExactModel(string number, string suffix)
            => new Regex("(?<!\\d)" + number
                + (suffix == "" ? "(?!\\d)(?![\\s_-]*(XTX|XT|GRE|TI|SUPER|D\\b|M\\b))"
                    : "[\\s_-]*" + suffix.Replace(" ", "[\\s_-]*") + "(?![A-Za-z])"
                        + (suffix.Equals("Ti", StringComparison.OrdinalIgnoreCase) ? "(?![\\s_-]*SUPER)" : "")),
                RegexOptions.IgnoreCase);

        private static readonly Regex BadTitle = new Regex("logo|\\bdie\\b|\\bchip\\b|\\bGPU die|pcb|\\bbox\\b|laptop|notebook|\\bback\\b|\\brear\\b|backplate|vergleich|comparison|benchmark|video \u00fcber|screenshot|diagram|\\bgraph\\b|chart|setup|build|\\u043a\\u043e\\u043c\\u043f|computer|disassembl|heatsink|cooler only|waterblock|with G[ATMP]\\d",
            RegexOptions.IgnoreCase),
            GoodTitle = new Regex("crop|front|fans?\\b|video card|graphics card|grafikkarte", RegexOptions.IgnoreCase);

        private static string DownloadText(string url) => Encoding.UTF8.GetString(DownloadBytes(url, 4 << 20));

        private static byte[] DownloadBytes(string url, int max)
        {
            var u = new Uri(url);
            if (!ApiUrl.StartsWith("http://127.")
                && (u.Scheme != "https" || !u.Host.EndsWith(".wikimedia.org", StringComparison.OrdinalIgnoreCase)))
                throw new WebException(T("unexpected address"));
            var q = (HttpWebRequest)WebRequest.Create(u);
            q.UserAgent = AppInfo.Name + "/" + AppInfo.VersionText + " (Windows app; graphics card photo)";
            q.Timeout = 20000;
            q.ReadWriteTimeout = 20000;
            q.AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate;
            using (var r = q.GetResponse())
            using (var s = r.GetResponseStream())
            using (var m = new MemoryStream())
            {
                var b = new byte[32768];
                int n;
                while ((n = s.Read(b, 0, b.Length)) > 0)
                {
                    m.Write(b, 0, n);
                    if (m.Length > max)
                        throw new WebException(T("file too large"));
                }

                return m.ToArray();
            }
        }

        private static StringBuilder searchTrace = new StringBuilder(); // What each search answered, for the log.

        private static void QueryCommons(string term, Dictionary<string, FoundPhoto> l, Regex exact, string brand, bool similar,
            int choice = 0)
        {
            string t = DownloadText(ApiUrl
                + "?action=query&format=json&formatversion=2&generator=search&gsrnamespace=6&gsrlimit=30&gsrsearch="
                + Uri.EscapeDataString(term)
                + "&prop=imageinfo&iiprop=url%7Cmime%7Csize%7Cextmetadata&iiextmetadatafilter=LicenseShortName%7CArtist%7CImageDescription&iiurlwidth=960");
            int position = 0;
            var root = MiniJson.Parse(t, ref position);
            int has = 0, without = 0, others = 0;
            var ps = MiniJson.Get(root, "query", "pages") as List<object>;
            if (ps == null && choice == 0)
            {
                searchTrace.Append(" [" + term + ": " + (t.Length > 220 ? t.Substring(0, 220) : t) + "]");
                Thread.Sleep(1500);
                QueryCommons(term, l, exact, brand, similar, 1);
                return;
            }

            if (ps == null)
            {
                searchTrace.Append(" [" + term + ": " + (t.Length > 220 ? t.Substring(0, 220) : t) + "]");
                return;
            }

            foreach (var p in ps)
            {
                string title = MiniJson.Get(p, "title") as string;
                var ii = MiniJson.Get(p, "imageinfo") as List<object>;
                has++;
                if (title == null || l.ContainsKey(title))
                    continue;
                if (ii == null || ii.Count == 0)
                {
                    without++;
                    continue;
                }

                var f = ii[0];
                string mime = MiniJson.Get(f, "mime") as string, url = MiniJson.Get(f, "thumburl") as string,
                    description = StripHtml(MiniJson.Get(f, "extmetadata", "ImageDescription", "value") as string);
                if (url == null)
                    url = MiniJson.Get(f, "url") as string;
                if (url == null || mime != "image/jpeg" && mime != "image/png")
                {
                    without++;
                    continue;
                }

                double w = MiniJson.ToNumber(MiniJson.Get(f, "width")), h = MiniJson.ToNumber(MiniJson.Get(f, "height"));
                if (w < 500 || h < 200)
                    continue;
                string name = Regex.Replace(title, "^File:|\\.\\w+$", "");
                bool inTitle = exact.IsMatch(name);
                if (!inTitle && !exact.IsMatch(description))
                {
                    others++;
                    continue;
                }

                double score = inTitle ? 10 : 4;
                if (BadTitle.IsMatch(name))
                    score -= 20;
                if (GoodTitle.IsMatch(name))
                    score += 2;
                if (brand != null && name.IndexOf(brand, StringComparison.OrdinalIgnoreCase) >= 0)
                    score += 4;
                double r = w / h;
                if (r >= 1.2 && r <= 3.2)
                    score += 3;
                if (w >= 1200)
                    score += 1;
                score -= MiniJson.ToNumber(MiniJson.Get(p, "index")) * 0.01;
                l[title] = new FoundPhoto
                {
                    Title = name,
                    Url = url,
                    Author = StripHtml(MiniJson.Get(f, "extmetadata", "Artist", "value") as string),
                    License = StripHtml(MiniJson.Get(f, "extmetadata", "LicenseShortName", "value") as string),
                    Page = MiniJson.Get(f, "descriptionurl") as string,
                    Score = score,
                    IsSimilarModel = similar
                };
            }

            searchTrace.Append(T(" [{0}: {1} pages, {2} without data, {3} of another model{4}]", term, has, without, others,
                without > 0 ? ", " + (t.Length > 400 ? t.Substring(0, 400) : t) : ""));
        }

        private static string StripHtml(string s)
        {
            if (s == null)
                return "";
            s = Regex.Replace(s, "<[^>]*>", " ");
            s = WebUtility.HtmlDecode(s);
            return Regex.Replace(s, "\\s+", " ").Trim();
        }

        private static List<FoundPhoto> FindCandidates(GpuDevice g)
        {
            string se, nu, su;
            var r = new List<FoundPhoto>();
            if (!TryParseModel(g.Name, out se, out nu, out su))
                return r;
            string fullModel = (se + " " + nu + " " + su).Trim(), brand = BoardBrand(g);
            var d = new Dictionary<string, FoundPhoto>();
            var ex = ExactModel(nu, su);
            QueryCommons("\"" + fullModel + "\"", d, ex, brand, false);
            if (fullModel.Contains(" "))
                QueryCommons(fullModel.Replace(" ", ""), d, ex, brand, false);
            r.AddRange(d.Values);
            r.RemoveAll(x => x.Score < 5);
            if (r.Count == 0)
            {
                d.Clear();
                QueryCommons("\"" + (se + " " + nu).Trim() + "\"", d, new Regex("(?<!\\d)" + nu + "(?!\\d)", RegexOptions.IgnoreCase),
                    brand, true);
                r.AddRange(d.Values);
                r.RemoveAll(x => x.Score < 10);
            }

            r.Sort((a, b) => a.Score != b.Score ? b.Score.CompareTo(a.Score) : string.CompareOrdinal(a.Title, b.Title));
            return r;
        }

        // choice: which of the photos found to use. Runs in the background.
        private void Fetch(GpuDevice g, int choice)
        {
            string k = KeyFor(g);
            List<FoundPhoto> l;
            lock (photos)
                candidates.TryGetValue(k, out l);
            if (l == null)
            {
                searchTrace = new StringBuilder();
                l = FindCandidates(g);
                if (l.Count > 0)
                {
                    lock (photos)
                        candidates[k] = l;
                }
            }

            if (l.Count == 0 && GetPhoto(g) != null)
            {
                Notice(T("No other photo found for the {0}.{1}", g.Name, searchTrace));
                return;
            }

            if (l.Count == 0)
            {
                Store(g, new PhotoRecord { Source = "none", ChoiceIndex = 37 }, null);
                Notice(T("No free photo found for the {0}.{1}", g.Name, searchTrace));
                return;
            }

            var a = l[choice % l.Count];
            Bitmap b;
            using (var s = new MemoryStream(DownloadBytes(a.Url, 25 << 20)))
            using (var i = Image.FromStream(s))
                b = RemoveBackground(Downscale(i));
            Store(g, new PhotoRecord { Source = "commons", Title = a.Title, Author = a.Author, License = a.License, Page = a.Page,
                IsSimilarModel = a.IsSimilarModel, ChoiceIndex = choice % l.Count },
                b);
            Notice(T("Photo of the {0}: {1}, by {2}, {3}, Wikimedia Commons", g.Name, a.Title, a.Author, a.License));
        }

        public void Search(GpuDevice g, bool another)
        {
            if (IsSearching)
                return;
            IsSearching = true;
            int choice = another ? GetRecord(g).ChoiceIndex + 1 : 0;
            ThreadPool.QueueUserWorkItem(x =>
            {
                try
                {
                    Fetch(g, choice);
                }
                catch (Exception e)
                {
                    Notice(T("Photo of the {0}: {1}", g.Name, e.Message));
                }
                finally
                {
                    IsSearching = false;
                    Changed();
                }
            });
        }

        public void Step(List<GpuDevice> gpus)
        {
            if (IsSearching)
                return;
            foreach (var g in gpus)
            {
                var f = GetRecord(g);
                if (GetPhoto(g) != null || f.Source == "drawing" || f.Source == "none" && (DateTime.Now - f.When).TotalDays < 7
                    && f.ChoiceIndex == 37 || !attempted.Add(KeyFor(g)))
                    continue;
                string a, b, c;
                if (!TryParseModel(g.Name, out a, out b, out c))
                    continue;
                Search(g, false);
                return;
            }
        }

        private static Bitmap Downscale(Image o)
        {
            double k = Math.Min(1, 960.0 / Math.Max(o.Width, o.Height));
            var b = new Bitmap(Math.Max(1, (int)(o.Width * k)), Math.Max(1, (int)(o.Height * k)), PixelFormat.Format32bppArgb);
            using (var q = Graphics.FromImage(b))
            {
                q.InterpolationMode = InterpolationMode.HighQualityBicubic;
                q.PixelOffsetMode = PixelOffsetMode.HighQuality;
                q.DrawImage(o, new Rectangle(0, 0, b.Width, b.Height));
            }

            return b;
        }

        // Learns the border colors, erases the background starting from them and keeps only the largest piece.
        private static Bitmap RemoveBackground(Bitmap b)
        {
            int w = b.Width, h = b.Height, n = w * h;
            if (w < 40 || h < 40)
                return b;
            var d = b.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.ReadOnly, PixelFormat.Format32bppArgb);
            var p = new int[n];
            Marshal.Copy(d.Scan0, p, 0, n);
            b.UnlockBits(d);
            int transparentCount = 0;
            foreach (int c in p)
            {
                if ((c >> 24 & 255) < 40)
                    transparentCount++;
            }

            var background = new bool[n];
            bool hasAlpha = transparentCount > n / 20;
            bool isFlat = true;
            if (hasAlpha)
            {
                for (int i = 0; i < n; i++)
                    background[i] = (p[i] >> 24 & 255) < 40;
            }
            else
            {
                int e = Math.Max(2, Math.Min(w, h) / 60);
                var histogram = new int[4096];
                var cr = new int[3][]
                {
                    new int[256],
                    new int[256],
                    new int[256]
                };
                int nb = 0;
                Func<int, int> bin = c => (c >> 20 & 15) << 8 | (c >> 12 & 15) << 4 | c >> 4 & 15;
                var border = new List<int>();
                for (int y = 0; y < h; y++)
                {
                    for (int x = 0; x < w; x++)
                    {
                        if (y >= e && y < h - e && x >= e && x < w - e)
                        {
                            x = w - e - 1;
                            continue;
                        }

                        int c = p[y * w + x];
                        border.Add(c);
                        histogram[bin(c)]++;
                        cr[0][c >> 16 & 255]++;
                        cr[1][c >> 8 & 255]++;
                        cr[2][c & 255]++;
                        nb++;
                    }
                }

                var average = new int[3];
                for (int k = 0; k < 3; k++)
                {
                    int s = 0;
                    while (average[k] < 255 && (s += cr[k][average[k]]) < nb / 2)
                        average[k]++;
                }

                Func<int, int> distance = c => Math.Max(Math.Abs((c >> 16 & 255) - average[0]),
                    Math.Max(Math.Abs((c >> 8 & 255) - average[1]), Math.Abs((c & 255) - average[2])));
                int near = 0;
                foreach (int c in border)
                {
                    if (distance(c) < 20)
                        near++;
                }

                isFlat = near > nb * 0.85;
                var ok = new bool[4096];
                if (!isFlat)
                {
                    for (int r = 0; r < 16; r++)
                    {
                        for (int g = 0; g < 16; g++)
                        {
                            for (int a = 0; a < 16; a++)
                            {
                                if (histogram[r << 8 | g << 4 | a] > nb * 0.0015)
                                {
                                    for (int k = 0; k < 7; k++)
                                    {
                                        int r2 = r + (k == 1 ? 1 : k == 2 ? -1 : 0), g2 = g + (k == 3 ? 1 : k == 4 ? -1 : 0),
                                            a2 = a + (k == 5 ? 1 : k == 6 ? -1 : 0);
                                        if (r2 >= 0 && r2 < 16 && g2 >= 0 && g2 < 16 && a2 >= 0 && a2 < 16)
                                            ok[r2 << 8 | g2 << 4 | a2] = true;
                                    }
                                }
                            }
                        }
                    }
                }

                Func<int, bool> color = i => isFlat ? distance(p[i]) < 30 : ok[bin(p[i])];
                FloodFill(background, color, w, h);
            }

            var fg = new bool[n];
            for (int i = 0; i < n; i++)
                fg[i] = !background[i];
            int v = isFlat ? 1 : 2;
            for (int k = 0; k < v; k++)
                fg = Morph(fg, w, h, false);
            for (int k = 0; k < v; k++)
                fg = Morph(fg, w, h, true);
            // Largest piece.
            var brand = new int[n];
            int partTimings = 0, best = 0, area = 0;
            var queue = new int[n];
            for (int i = 0; i < n; i++)
            {
                if (!fg[i] || brand[i] != 0)
                    continue;
                partTimings++;
                int a = 0, z = 0;
                queue[z++] = i;
                brand[i] = partTimings;
                while (a < z)
                {
                    int q = queue[a++], x = q % w;
                    if (x > 0 && fg[q - 1] && brand[q - 1] == 0)
                    {
                        brand[q - 1] = partTimings;
                        queue[z++] = q - 1;
                    }

                    if (x < w - 1 && fg[q + 1] && brand[q + 1] == 0)
                    {
                        brand[q + 1] = partTimings;
                        queue[z++] = q + 1;
                    }

                    if (q >= w && fg[q - w] && brand[q - w] == 0)
                    {
                        brand[q - w] = partTimings;
                        queue[z++] = q - w;
                    }

                    if (q < n - w && fg[q + w] && brand[q + w] == 0)
                    {
                        brand[q + w] = partTimings;
                        queue[z++] = q + w;
                    }
                }

                if (z > area)
                {
                    area = z;
                    best = partTimings;
                }
            }

            if (best == 0)
                return b;
            var outside = new bool[n];
            FloodFill(outside, i => brand[i] != best, w, h);
            int x0 = w, x1 = -1, y0 = h, y1 = -1, filled = 0;
            for (int i = 0; i < n; i++)
            {
                if (!outside[i])
                {
                    filled++;
                    int x = i % w, y = i / w;
                    x0 = Math.Min(x0, x);
                    x1 = Math.Max(x1, x);
                    y0 = Math.Min(y0, y);
                    y1 = Math.Max(y1, y);
                }
            }

            if (x1 < 0)
                return b;
            double size = filled / (double)n, shape = filled / (double)((x1 - x0 + 1) * (y1 - y0 + 1));
            if (size < 0.06 || size > 0.93 || shape < 0.4)
                return b; // Odd cutout: use the whole photo.
            for (int i = 0; i < n; i++)
            {
                if (outside[i])
                    p[i] = 0;
                else
                {
                    int x = i % w, neighbour = 0;
                    if (x > 0 && outside[i - 1])
                        neighbour++;
                    if (x < w - 1 && outside[i + 1])
                        neighbour++;
                    if (i >= w && outside[i - w])
                        neighbour++;
                    if (i < n - w && outside[i + w])
                        neighbour++;
                    if (neighbour > 0)
                        p[i] = p[i] & 0xFFFFFF | (neighbour == 1 ? 150 : 90) << 24;
                }
            }

            var s2 = new Bitmap(w, h, PixelFormat.Format32bppArgb);
            d = s2.LockBits(new Rectangle(0, 0, w, h), ImageLockMode.WriteOnly, PixelFormat.Format32bppArgb);
            Marshal.Copy(p, 0, d.Scan0, n);
            s2.UnlockBits(d);
            b.Dispose();
            var f2 = s2.Clone(new Rectangle(x0, y0, x1 - x0 + 1, y1 - y0 + 1), PixelFormat.Format32bppArgb);
            s2.Dispose();
            return f2;
        }

        private static void FloodFill(bool[] v, Func<int, bool> allowed, int w, int h)
        {
            int n = w * h, a = 0, z = 0;
            var f = new int[n];
            Action<int> push = i =>
            {
                if (!v[i] && allowed(i))
                {
                    v[i] = true;
                    f[z++] = i;
                }
            };
            for (int x = 0; x < w; x++)
            {
                push(x);
                push((h - 1) * w + x);
            }

            for (int y = 0; y < h; y++)
            {
                push(y * w);
                push(y * w + w - 1);
            }

            while (a < z)
            {
                int i = f[a++], x = i % w;
                if (x > 0)
                    push(i - 1);
                if (x < w - 1)
                    push(i + 1);
                if (i >= w)
                    push(i - w);
                if (i < n - w)
                    push(i + w);
            }
        }

        // Shrinks or grows the shape by one pixel, to remove stray threads.
        private static bool[] Morph(bool[] m, int w, int h, bool grow)
        {
            int n = w * h;
            var r = new bool[n];
            for (int i = 0; i < n; i++)
            {
                int x = i % w;
                bool a = m[i], b = x > 0 && m[i - 1], c = x < w - 1 && m[i + 1], d = i >= w && m[i - w], e = i < n - w && m[i + w];
                r[i] = grow ? a || b || c || d || e : a && b && c && d && e;
            }

            return r;
        }
    }
}
