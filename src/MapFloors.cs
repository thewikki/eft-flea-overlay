using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Windows;

namespace TarkovOverlay
{
    // One floor of a map. The base floor is the map picture itself; the others lie over it.
    public sealed class MapFloor
    {
        internal const int Grid = 128;

        public string Map;
        public string Label; // On the button
        public string Name;
        public int Rank;     // Higher is further up
        public bool IsBase;
        public string TileUrlTemplate;
        public string SvgUrl;
        public string SvgLayer;
        public double[] SvgBounds; // World x, z of two opposite corners of the drawing
        internal List<double[]> Heights = new List<double[]>(); // lowest y, highest y, then rectangles of x, z, x, z
        internal string MaskText;
        private byte[] _mask;

        // Where the floor has something drawn, in a grid over the map picture
        private bool Filled(int col, int row)
        {
            if (col < 0 || row < 0 || col >= Grid || row >= Grid || MaskText == null) return false;
            if (_mask == null)
            {
                using (DeflateStream z = new DeflateStream(new MemoryStream(Convert.FromBase64String(MaskText)), CompressionMode.Decompress))
                using (MemoryStream ms = new MemoryStream())
                {
                    z.CopyTo(ms);
                    _mask = ms.ToArray();
                }
            }
            int i = row * Grid + col;
            return (_mask[i / 8] & (1 << (i % 8))) != 0;
        }

        // True when something of this floor lies in this part of the picture, or right beside it
        public bool Covers(Rect uv)
        {
            for (int row = (int)Math.Floor(uv.Top * Grid) - 1; row <= (int)Math.Floor(uv.Bottom * Grid) + 1; row++)
            {
                for (int col = (int)Math.Floor(uv.Left * Grid) - 1; col <= (int)Math.Floor(uv.Right * Grid) + 1; col++)
                {
                    if (Filled(col, row)) return true;
                }
            }
            return false;
        }

        public bool Covers(double worldX, double worldZ)
        {
            MapVisualMeta meta = MapImageService.GetMeta(Map);
            if (meta == null) return false;
            double u, v;
            meta.WorldToImageUV(worldX, worldZ, out u, out v);
            return Covers(new Rect(u, v, 0, 0));
        }

        // The part of the map picture that has something drawn
        public Rect FilledPart()
        {
            int x0 = Grid, y0 = Grid, x1 = -1, y1 = -1;
            for (int row = 0; row < Grid; row++)
            {
                for (int col = 0; col < Grid; col++)
                {
                    if (!Filled(col, row)) continue;
                    x0 = Math.Min(x0, col);
                    x1 = Math.Max(x1, col);
                    y0 = Math.Min(y0, row);
                    y1 = Math.Max(y1, row);
                }
            }
            if (x1 < 0) return Rect.Empty;
            x0 = Math.Max(0, x0 - 1);
            y0 = Math.Max(0, y0 - 1);
            x1 = Math.Min(Grid - 1, x1 + 1);
            y1 = Math.Min(Grid - 1, y1 + 1);
            return new Rect((double)x0 / Grid, (double)y0 / Grid, (double)(x1 - x0 + 1) / Grid, (double)(y1 - y0 + 1) / Grid);
        }
    }

    // Heights and pictures of the floors, from tarkov.dev's maps.json (26 Dec 2026)
    public static class MapFloors
    {
        private static readonly Dictionary<string, List<MapFloor>> _floors = new Dictionary<string, List<MapFloor>>(StringComparer.OrdinalIgnoreCase);
        private static readonly List<MapFloor> None = new List<MapFloor>();

        // From the top floor down; empty for a map with one level
        public static List<MapFloor> For(string map)
        {
            List<MapFloor> list;
            return map != null && _floors.TryGetValue(map, out list) ? list : None;
        }

        public static MapFloor Base(string map)
        {
            return For(map).Find(delegate(MapFloor f) { return f.IsBase; });
        }

        // The floor a place is on; null for a map with one level
        public static MapFloor At(string map, double x, double y, double z)
        {
            List<MapFloor> floors = For(map);
            if (floors.Count == 0) return null;
            // Hills are as high as an upper floor, so outdoors the floor must also be drawn there. These three are indoors everywhere
            bool indoors = map == "factory" || map == "icebreaker" || map == "the-lab";
            MapFloor best = null;
            double bestSize = 0;
            foreach (MapFloor f in floors)
            {
                if (f.IsBase) continue;
                bool? drawn = null;
                foreach (double[] h in f.Heights)
                {
                    if (y < h[0] || y >= h[1]) continue;
                    bool inside = false;
                    for (int i = 2; i < h.Length; i += 4)
                    {
                        inside |= x >= Math.Min(h[i], h[i + 2]) && x <= Math.Max(h[i], h[i + 2]) && z >= Math.Min(h[i + 1], h[i + 3]) && z <= Math.Max(h[i + 1], h[i + 3]);
                    }
                    if (h.Length > 2 && !inside) continue;
                    if (drawn == null) drawn = f.Covers(x, z);
                    if (h.Length == 2 && !indoors && drawn == false) continue;
                    // Ranges can overlap: one that is drawn here goes first, then the narrowest
                    double size = Math.Min(h[1] - h[0], 5000) + (drawn == true ? 0 : 10000);
                    if (best != null && size >= bestSize) continue;
                    best = f;
                    bestSize = size;
                }
            }
            return best ?? Base(map);
        }

        // While looking at one floor: 0 for something that belongs in the picture, 1 for something above it, -1 below it
        public static int Side(MapFloor shown, MapFloor of, double x, double z)
        {
            if (shown == null || of == null || shown == of) return 0;
            // The ground outside a building stays part of the picture
            if (of.IsBase && !shown.Covers(x, z)) return 0;
            return of.Rank > shown.Rank ? 1 : -1;
        }

        private static void AddBase(string map, string label, string name, int rank)
        {
            _floors[map] = new List<MapFloor> { new MapFloor { Map = map, Label = label, Name = name, Rank = rank, IsBase = true } };
        }

        private static void Add(string map, string label, string name, int rank, string url, string svgLayer, string svgBounds, string heights, string mask)
        {
            MapFloor f = new MapFloor { Map = map, Label = label, Name = name, Rank = rank, MaskText = mask };
            if (svgLayer.Length == 0) f.TileUrlTemplate = url;
            else
            {
                f.SvgUrl = url;
                f.SvgLayer = svgLayer;
                f.SvgBounds = Numbers(svgBounds);
            }
            foreach (string range in heights.Split('|')) f.Heights.Add(Numbers(range.Replace(';', ',')));
            _floors[map].Add(f);
        }

        private static double[] Numbers(string text)
        {
            return Array.ConvertAll(text.Split(','), delegate(string s) { return double.Parse(s, CultureInfo.InvariantCulture); });
        }

        static MapFloors()
        {
            AddBase("streets-of-tarkov", "Ground", "Ground level", 0);
            Add("streets-of-tarkov", "2nd", "2nd Floor", 1, "https://assets.tarkov.dev/maps/svg/StreetsOfTarkov.svg", "Second_Floor", "323,-295,-280,532",
                "10,15|5,10;-190,222,-162,237.5",
                "7dTNSsNAEADgCSlND6XpsYfQ+AiCFwVJ+igFD14FLwWrWd8svfsMkr5BPBloybqzP8nsFFJBenMhJV/ZTWZ3ZgLwPy4wwlPH1Omp4S/++6iYv4PutsQfSRyhC7hmvnWPQrevcO+co79mWze/QMvcGYxl7izVdZRSUqsJB8/QHgIv4kb6rpihCi6Y8dqmRIQb42LBvCUeQ9UWLm51zWD1QT1VE+98w4K8DZ3Y+4V1ZneJz5moa05MT4G5fNGrez9Aq+IzWUeH0CbUAdws6XxVykkGov9HxJB3080gxd6wgzvnX41syFfQlaI5gcf1TEduU9YU1dR37Vk813Yha2vumhVY7UlErsdEGWrHNoXlXnXM6j1KdYmMod2NzS4wbJGC3GFHjSCdG3/u8EWjqT5V5XKvXzyJ7elb9ynan2l27jL0t0WsQm6oVYgbOln5iWXCO5ZMV1BficR14WdO+w0iF5REb5lJ0MxwZK7PdEKXHhhKo93POsSu7ddhLSzZx2bJFibDRSyCYV9i/AA=");
            Add("streets-of-tarkov", "3rd", "3rd Floor", 2, "https://assets.tarkov.dev/maps/svg/StreetsOfTarkov.svg", "Third_Floor", "323,-295,-280,532",
                "15,20",
                "7ZQ9CsJAEIUnBIyFuJZ2HsHGwsrNkTyBCXixPYB3cDvbKQMKaxLFzLxoAkIEIQOB/XYyb34Ylmi0ASymHNjFAj0wxzq8xatuHsAwQ+jmHDmD//e9GVtNg2Rx7eEQKfbA5KOf7sAO+CDOE5jQnMjJdmel//I8pw9/ngi/bbOzkNtqPZX/DbumnqKup2Gu2Gdim6tpNtGm/BxrdWZS/TIsRLodcvZT4JkEl3jTzQysZv2tgUh67GZ/NrSQVQSrmE5rSLD891cTpuwq9rfXbf1kckA2isVa1/G0+ag/GtEd");
            Add("streets-of-tarkov", "4th", "4th Floor", 3, "https://assets.tarkov.dev/maps/svg/StreetsOfTarkov.svg", "Fourth_Floor", "323,-295,-280,532",
                "20,25",
                "Y2AYBaNgFFARJBDBZ0PiPwBiPjQ+DxL/ABofBGxI5POQyOcjwOdH4TEz2KPJE+LTGnDg918DqvsZHqDxP7CjqWengpsa2AnyawhEo8Fo7hoFVAUA");
            Add("streets-of-tarkov", "5th", "5th Floor", 4, "https://assets.tarkov.dev/maps/svg/StreetsOfTarkov.svg", "Fifth_Floor", "323,-295,-280,532",
                "25,10000",
                "Y2AYBaNgFAxicACN38BIbxfwoPH50fjso5E0CkbBUAQA");
            Add("streets-of-tarkov", "Under", "Underground", -1, "https://assets.tarkov.dev/maps/svg/StreetsOfTarkov.svg", "Underground_Level", "323,-295,-280,532",
                "-10000,-6|-10000,0;-13,-16,28,33|-10000,2;151,344,275,418",
                "Y2AYBaNg0IMD9qj8B2j8ht9o/P9ofHT11vj5D/6j8xlHI2EUjETQwIyX/+D/f3k0Pkpe+4DG/4OmnjCfnQHVPHY0+9Hcd4B5NM6IBwA=");
            AddBase("ground-zero", "1st", "1st floor", 0);
            Add("ground-zero", "2nd", "2nd Floor", 1, "https://assets.tarkov.dev/maps/groundzero/2nd/{z}/{x}/{y}.png", "", "",
                "28,32.3|26,31;98,216,91,228",
                "7dSxDsIgEAZgCEPHrsZBRl+BwQQfpZsvocKbydbX4BFwY2ikGtOk92sgmC4mvaX9woW7XksZW2ONRWNX8OZH24baNTTP9S2x7yX1DZzyDhos8+s+0YZsErRBM93E9+UMPkxWlRPddtQKHAy1N8WXGESFnaElXr7Q+mQ9fMkH2z14Ptv4NJ/v10L310qrZT1osKw8QhamzUR+/SN/2ThCNVOwLrj0NCeon8APDvOFDSJ+rJDvPU1wd3DicJKhgQHc/e3PegQ=");
            Add("ground-zero", "3rd", "3rd Floor", 2, "https://assets.tarkov.dev/maps/groundzero/3rd/{z}/{x}/{y}.png", "", "",
                "32.3,1000",
                "Y2AYBaNgFIyCUTAKiAQ16HwbVP4De1T+P3R+PRr/Pyq/4T8jCv/Af/zmo/MPMI7GEZEAAA==");
            Add("ground-zero", "Garage", "Garage", -1, "https://assets.tarkov.dev/maps/groundzero/garage/{z}/{x}/{y}.png", "", "",
                "-1000,21;117,-100,43,190;143,49,117,80",
                "7dMxDoAgDAXQGgZGj+BRPBpsHsOjyFE8AqMT37l/oOmCieFvL6QthFRkRHLULutgI7gszXJ0mutpoGnf/fg9t2Gur3QO8k4OhgUbzfOZ71u7fpCaNuBxMezt5/8/28np8LGxkPWGtoN86gXCRdb9MrkiSs83WSzzPs/M/CIv");
            AddBase("customs", "Ground", "Ground level", 0);
            Add("customs", "2nd", "2nd Floor", 1, "https://assets.tarkov.dev/maps/customs_26-12-18/2nd/{z}/{x}/{y}.png", "", "",
                "2.7,6.5;243,190,165,125;116,-83,72,-170;356,-30,341,-84;334,-52,321,-59;589,10,577,-1;580,-104,532,-134;625,-120,599,-139|5.7,1000;580,-104,532,-134;-199,-90,-223,-131;239,3,169,-160;336,-56,316,-95;584,-46,556,-92;93,0,65,-22|14,15;497,-44,450,-90|3.9,7.6;73,57,22,-38|4.4,6.5;119,-57,100,-42|4.6,7.9;279,-79,246,-1.4",
                "7dI/CsIwFAbwL7RWJ10dRHqEjh1E4kn0AA4dMxQseA/PEvAkPYGCB9CUJvreg1YEl0K/7Rdekpc/wJgxLonwnGkpvBLefHVYf+2NLivuy1R4wg1psl7WadPnOHXnDa4ixAdfRWyVH3PGEdCgzkgrzqUhBS5lDhTEWWP1md/YRq1t66rm1tSuXV3T48+gd4RxzvdPjHh7Y/lAIQqKvfDT31DwibtcuB9CfeNOt29b8ftEJ6zvMUNN1O9K+ix8Vf/1gxvSd/xmO9SHeQE=");
            Add("customs", "3rd", "3rd Floor", 2, "https://assets.tarkov.dev/maps/customs_26-12-18/3rd/{z}/{x}/{y}.png", "", "",
                "5.7,1000;243,190,165,125|7.7,11.3;73,-73,22,-38|6.7,11.6;126,-64,88,-35|8,11.1;279,-79,246,-1.4",
                "Y2AYBaNgFNAdWKDxK1G5D6qReRKYfGc09cz4+Apo/ASGByiqK9AcQ4hfQyIfXb/BaPyPAnygAY1/gJG6/A+E+Ayk8Q8M1YAGAA==");
            Add("customs", "4th", "4th Floor", 3, "https://assets.tarkov.dev/maps/customs_26-12-18/4th/{z}/{x}/{y}.png", "", "",
                "11.2,54.7;279,-79,246,-1.4",
                "Y2AYBaNgFFAXGKDxK9D4FlTmEwIKaPwEEvkFVOYbjCaRUTAKBgEAAA==");
            Add("customs", "Under", "Underground", -1, "https://assets.tarkov.dev/maps/customs_26-12-18/underground/{z}/{x}/{y}.png", "", "",
                "-1000,0.5;635,-137,620,-125;473,-122,458,-110;314,-173,308,-184;349,-88,323,-32;219,-158,193,-137;122,-61,88,-40",
                "Y2AYBUMeOKDxDxDgkw540PgyBPg2OPmMWPkIwIzGZ8dwiwAaXwKNb4HGV6B6eBOykQr8BHx8G7Qol8HkHyDAx+ufUTAKRsGIAAA=");
            AddBase("factory", "1st", "1st floor", 0);
            Add("factory", "2nd", "2nd Floor", 1, "https://assets.tarkov.dev/maps/factory_v3/2nd/{z}/{x}/{y}.png", "", "",
                "3,6",
                "7dWxDoIwEADQQ2JYjHF0IITR0ZGBAJ/j6OhghD/gl7r5F8ZPYGQgPUNB2l4sWF0YuIHm5a7J9RJagCWm47jTyDC1czruIs2hcBUjQuGZvCHeCstonav2IVT7DyL9cIH/hVG2E8TE0DnpfSPmxKJXjsOMhBtima8Q2obxLn0gFnlSzy0Mqs+s7yP56H11H3X0fDsW32uF2jQvg8XcoCY+EWeDebc06KhmSOyRejC627eudXvU3GQg9f1q8oM4sDT8aD7h2vo6KFzmqH9naWXAcpXp1vPziuhPh/QuXZ6TGcUL");
            Add("factory", "3rd", "3rd Floor", 2, "https://assets.tarkov.dev/maps/factory_v3/3rd/{z}/{x}/{y}.png", "", "",
                "6,10000",
                "7dS9TsMwEADgszxkQaRjh6gdeAHGDhWBt2FkzIBqIwZeK2/SvAGMHiJf/ZMf3zVJqYSEhLjty53tk30KwJ+PFkNse9tp570bQdc736+Iayyvc7lsXSrQOe3nnfX3Mdv/LdSIAEVqlbqo71aJN7taQuriG8Zs9J4Zoh86H5itif32xqcmfOjvALuY8deZpYEKqI1gziy1ZBapmzT/0noDsbvPDUSvfb1zMeNdQ/065GVwFc7zjg9ogqvBz8yPg7EfZ2L39tQZqwdqDPUHbz/nOloxGzdenXNL/Dbab6dFbqhvpuzPPzJviVtMrZh9Xs7ZTf+5u/t2ttPWrH4wxP6WLI0YrfHzkv34j+uJ3X+HO42LdvuR+HHvrzP59Xmr5fx//GqcAA==");
            Add("factory", "Tunnels", "Tunnels", -1, "https://assets.tarkov.dev/maps/factory_v3/tunnels/{z}/{x}/{y}.png", "", "",
                "-10000,-1",
                "7dJLDsIgEADQaZrYjUcgeg13vVIP0KTsvISJV9GbcASWLEhGwCK/FooaV05C0lfaGRgA+FWcIo8FkwpPGyxb56Fg7FNf6kyvoW+VxpIxaxl+ryJn2hI1csam4KB+1qiMsSc4hxa+QUYmo3O3wYd0noYePEv011eyeuyInJhr7jFv2Ecmnc7oLIsmMPDtJs48sTDreVkdjZkH617ofHLeb2IRGbVdf5Zt9mP7x/z/tXeRTX8rrPKB9O9XbH2hPDepGa5arLkJfJ+5YJ5avbHlBOPPfLbAO/aDYaWhzlhn+qH/8c14AA==");
            AddBase("icebreaker", "0", "Infirmary", 0);
            Add("icebreaker", "1", "Helipad", 1, "https://maps.tarkov.dev/icebreaker/1_helipad/{z}/{x}/{y}.png", "", "",
                "20.8,23.5",
                "7dTBDsIgDABQDAe88Qn7FH7JP9iOfpafstuu3NxhoRIYLWWg0xgTk/XkE1bbtVGIT8IpazIu4KND3iDEKXmO1vh0dMowwBo7PSZLlh5AZdVQRfg49PG8MJ1DXj12kFmyn19tyarmmawLd6zchh05vDE3FVbrjT7NxLLXgR3TvCw/Dl9o8cTF/Qsb9wjS96THzTzWFPM9ctLpvvEJfV8qL8+b7YtwHdsn4WRhLGAo+rOGF9ywxu2NTi1tnPpo2LVs6l5e3P/ZudnVj8U5pn1G66pxc+KnK/kcpkUWVVO+r/gfg/6sdluKI454Ox4=");
            Add("icebreaker", "2", "Gym/Canteen", 2, "https://maps.tarkov.dev/icebreaker/2_gym_canteen/{z}/{x}/{y}.png", "", "",
                "23.5,26.4",
                "7dM7EgIhDADQdSiw4wgcZa/kDdzSY3kTt9uWTgqH6CwkkAiyWjjjjGmcJ79AssPwSQTtxoI3eIQlnmGNHdpHG1odjTtMkGKjZ7Ri2wPoIpucES2HYxwXzuNQZk83KKzY8ckuW9fss42wZek2HLLXFwuLsE4zjlgTx56Dbpzr5fjw+ocZXljMP7Byz6AedzLzUz3SFv4auRiqn2UJivriBlb0kxKmBCZhF/fXHZvcvbY88Mnp1zccWh7rvnXmf2183HQfh+/gsZ/Jpm7DfMrex2qRh7ptx735aytM1BFntKrbRVv2dRTtJ50+STl+wQZrGDpurpfnbXCo5Adv5rPZ//jhuAM=");
            Add("icebreaker", "3", "Archives", 3, "https://maps.tarkov.dev/icebreaker/3_archives/{z}/{x}/{y}.png", "", "",
                "26.4,29.1",
                "7dS7EcIwDADQcC5M5xE8CiuxAelgC1bJBoyAO0p8R0EKLgJsyR/FJgEq7lD3IieWIyVN80kM0q4S3uAROrADFwty763C3d70hBYwZtqQRfZ4AJlUEysKt8PG55ljHtLqwwkSi2x7tI2WJffRilln5VY8RLs3NpyYJa7YUE9s9jrCiWO/bJ52F1Tzwmz9Omu3AfE4kzKjfqiyDesX72/H+svdHjx7mo+tt8WB666wf/oa7eKENhfvsyjOS9GuyIqHmldl3ybWj/P4mkIe/W1+ar2mWaA20TyTcZ419bnoXfQy26dn+862msi7AtswUB1ZNMmB2vT/8bRmv6uq8ZPU2dcEcKS6KoYJV+/n+6F5/jj6wb63/9hynv/xw3EH");
            Add("icebreaker", "4", "Conference Room", 4, "https://maps.tarkov.dev/icebreaker/4_conference_room/{z}/{x}/{y}.png", "", "",
                "29.1,31.6",
                "7dQxbsMwDABAFxqUTU/wU/yl/iDZ2l/kK/5BnxBtGSsgQzQEZhJRIk1WjpwAHQqUS3Cm7FAi7a57JSYbhhkvcIueOEKKt+KIdnQ3ujxhBzlW2hcb8XgAO6uGK6LbYYt5Zc7DvHrawcxG/H12YNuaI9sp96LcBU/sdGLTUdnmFdvSkyCOg3bM/QoynS647oHV+nfRbg/mtifnf/TD1e1Vv3R/R9Vf7d0XMpb5+ECHPHDjGfZ3n9kpjtn+hP421Xl52tOSh7ovjfUv5F06Zc6jW/nW+p6GBc3z7Ojn4Xwnf7I3tfftt32fH7xsaLiFI3pQn6vF+aWOOPG6aR8a+dXro/xcLtV3eLK+tu06/8cfjis=");
            Add("icebreaker", "5", "Cabins", 5, "https://maps.tarkov.dev/icebreaker/5_cabins/{z}/{x}/{y}.png", "", "",
                "31.6,34.4",
                "7dNBEoIwDABAnB7qrU/gKXzJH+hNf+FX+IFPoDePdsaDHBiiNm1DY4GK48EZc2GWFEibUBRLopemGrCDR5SBNdhYebdoFZ5G+zfswEWmtbeIXg8gB9VQReFx2GKemfIwrD7sYGARfd7ZkGXKLVkxl1G5I+7J9sT6M7N0K7a+JyY6jrBj6peJ0/aGKibM1m+idmsQjz0p/dIPlbZm/eL9rVl/uXcnZOvnY482buDqGxyfvpFtnJ31FX0RyXl52/2Yq7S7mfUL8sqeMuXRc/m59WUYFjTNswqXyfm2PpDXqf/t237OD94WYbgjt+iqU3nz6zrSeBuWX+gGMr//qbPrk3n+xw/HHQ==");
            Add("icebreaker", "6", "Officers' Deck", 6, "https://maps.tarkov.dev/icebreaker/6_officers_deck/{z}/{x}/{y}.png", "", "",
                "34.4,37.1",
                "7dO7DYMwEABQIgrS3QiMwkrZALpki6zCBhkh7ihjKQUUiAvx7/DFgINEESnXoMcZY/vOSbIlhkwWE/Y4Ru5Yo4qDdacN7mttO0OFJiItrFNvesRsshpakfscS51npjxOV+92MHHq/d5YkrOQOzIw595yZzyQ1YkNDXNmRpS2JtI7Drdjqpf00+oFJAtm409euQWm455AfNQDwhasXry+Nasvd3XT7Gx/nLWlabi6xevbLVlFYyye2o802C9fe5hzEXa/Mn5DHtQpU157Lb82PnfNok39DO6x2N/KF/IxdN/29nt/uVoWhN2pi14VPcT1r/EdI8fLOEfPt7clu59r/scPxws=");
            Add("icebreaker", "7", "Stairs", 7, "https://maps.tarkov.dev/icebreaker/7_stairs_blocked/{z}/{x}/{y}.png", "", "",
                "37.1,39.8",
                "7dM7EoIwEABQHIrY5QgchSt5A+j0Fl6FG3iFdJRmxgIKhhXy22QNRHEsmHEb57kBNtlNlm2JkcnS4wBTFI4NqDhY99rcPa1t31CDiTctrPPg9QDMqwYrco9DpfPEmAe/ercDz3nweWOJZjH3aE5cBOUueESrExtbYmZWVLYnMjgOt2PslwzT6g+erZisPwXtFpBPe+LipR88bkH6RfvbkP5S1zfN3s7HWVuagWs6uM7u0CpaY/HQvufRefnY45LLuIfE+g15rk4Z89qpfGp94YZFG+eZu5/V+Va+oI+x+/Zrz/srVFl80cH+v52HvZneT0nuZ8r/2HE8AQ==");
            Add("icebreaker", "8", "Bridge", 8, "https://maps.tarkov.dev/icebreaker/8_bridge/{z}/{x}/{y}.png", "", "",
                "39.8,43",
                "7dQ7EoIwEABQHIrY5QgchSt5A+j0Fl6FG3iFdJRmxgIKJivmt8kaQFEKZ9zGeW7AbHZNlq0JxWQZcIAxCs8GdOyce2PunzZ2b6jBxosWznn0egAW7AZ35B+HyuSJMQ/h7n0FgfPo560lmqXcozlxEW13wgqtT0y1xMyuqFxPZHQcvmLsl4zT+guezZisP0TtFpCPNXHx1A+etiD9ov1tSH+p64th7+bjaCztwDUdnB/u0Dpaa3EzvubJeXnbaspl2sPC+hV5rk8Z88ZL+aX1hR8WY5xn7j9m51v7hN6n/m9b+1Ff6aqyrog/6v/GJvdBcLy+D990cIGx6DqZ9D9+OO4=");
            Add("icebreaker", "9", "Bridge Roof", 9, "https://maps.tarkov.dev/icebreaker/9_bridge_roof/{z}/{x}/{y}.png", "", "",
                "43,10000",
                "7dQ7EoIwEABQHIrY5QgchSt5A+j0Fl6FG3iFdJRmxgIKJivmt8kaQFEKZ9zGeW7AbHZNlq0JxWQZcIAxCs8GdOyce2PunzZ2b6jBxosWznn0egAW7AZ35B+HyuSJMQ/h7n0FgfPo560lmqXcozlxEW13wgqtT0y1xMyuqFxPZHQcvmLsl4zT+guezZisP0TtFpCPNXHx1A+etiD9ov1tSH+p64th7+bjaCztwDUdnB/u0Dpaa3EzvubJeXnbaspl2sPC+hV5rk8Z88ZL+aX1hR8WY5xn7j9m51v7hN6n/m9b+1Ff6aqyrog/6v/GJvdBcLy+D990cIGx6DqZ9D9+OO4=");
            Add("icebreaker", "-3", "Engine Room", -3, "https://maps.tarkov.dev/icebreaker/-3_engine_room/{z}/{x}/{y}.png", "", "",
                "-100,12.9",
                "Y2AYBaNgFKCAf/+BoB4n/8B/MGCmMp+RWPvp7T6C9o+CUTAKhiQAAA==");
            Add("icebreaker", "-2", "Fuel Pumps", -2, "https://maps.tarkov.dev/icebreaker/-2_fuel_pumps/{z}/{x}/{y}.png", "", "",
                "5.7,15.6",
                "Y2AYBYRBPUn8A/8p5QMBI4LfgMZnYCDErx+NMkrAP1CA1+Pkg+MHKcQPgKWox2eoQ4tDbPwG3PJg8xrQzG8gwT1o/iMUHqNgFIyCoQkA");
            Add("icebreaker", "-1", "Storage/Security", -1, "https://maps.tarkov.dev/icebreaker/-1_storage_security/{z}/{x}/{y}.png", "", "",
                "15.6,18.2",
                "7dRRUsQgDAZgOn3gsUfoUfZmgjfjBnsFjoBvzMgYgSQ0sKztqDO+yIt+KyW/3RClvrM+dLgJJshrb3RQ18KO6K09jTZEC7TOTAd69tod3wok9t6VA6DITArQjqeCOf2aP1s8FcxeSnFLBX1+roYB0MUhn1ud2HcMGzFQPLzPnCY2uPGG8TfVOZ+KySNas0P9AWRH/yCmOndJPrH9iZfi1hd2ZvcHjm8A910Yu4XN7XDZ+B7hFe2e2VIHA76nFgx/O7Hcb6Q9f4/UjxF4P/cf7++svnB3ofxh3V2f47nBawAIsPpmDnrZtZLXL9L5erFhZivz6DqEDM8HL+cD2YTDpbgSrsPAn9iN8+aJ46q6/dkq5asrXS/kNp9ncZhfD8bzd7ddc6o2qv+7GeqfGeT7BXgfLAKGrn0e53f5poKY75Z99H+1Uf/r19cn");
            AddBase("interchange", "Garage", "Garage and outside", -1);
            Add("interchange", "1st", "Mall, 1st floor", 0, "https://assets.tarkov.dev/maps/svg/Interchange.svg", "First_Floor", "598,-442,-433,426",
                "25,34;120,218,-222,-327",
                "Y2AYBXQBD/7bI/Ea/v8fcfz/zMTzD4zyR/l4+A1k8IdTfmJA56OVL6NgFBAFAA==");
            Add("interchange", "2nd", "Mall, 2nd floor", 1, "https://assets.tarkov.dev/maps/svg/Interchange.svg", "Second_Floor", "598,-442,-433,426",
                "34,1000;120,218,-222,-327",
                "Y2AYBQMAGv7//88+ykfh/0fiH6A7/zvt7WMmgf/7M2nqieEP9vAhgT/S8wsDavSOglFAHgAA");
            AddBase("the-lab", "1st", "1st floor", 0);
            Add("the-lab", "2nd", "Second Level", 1, "https://assets.tarkov.dev/maps/labs_v4/2nd/{z}/{x}/{y}.png", "", "",
                "3,10000;-101,-422,-271,-270",
                "5dUxTsMwFABQGw9ZAN+AXiSoV2HnCkgJykF6jqoStFPG3gCZibHpFqmWP3Zcxf87TUwFHVC/lOHFjvP/jxUz9g+inLOWU+sdp96e6cnni9zsNqJ3a71F1icM5xhc/LVDAUqYEmpseIVajLqpBq6INyAiZ1NWnwNL4r1zyE/vlzOoJTKnPjwuqPN3YsjfiF2/s3tsPfCXpP2LDcEqZZ6XwaronKHZsV38wrKBmerdgrS3grXNZMXJOLEZOOt801tYr4lf2Lrfb26+sVmMmSlvfiGn3u+N8xUMonoqYmkd6m+Oxv2cson6b6LvdQnPNaB+pA13rBmxXz1lYTe59yFyxyIy/NzPxvuJ5BfGTxv9rY29btHp8BGdHg8JX3V8Aw==");
            Add("the-lab", "Tech", "Technical", -1, "https://assets.tarkov.dev/maps/labs_v4/technical/{z}/{x}/{y}.png", "", "",
                "-10000,-0.9",
                "5dQ7jsIwEAbgP1oJN6vlAohcgZIuV4pEQQqkGHGxUHGNdJSbbikiD454xDMEO17oGMmSv8LjGVsaYFTohLEm5TW95CrhrqW3AVOc0QyYlP7qvVM01cprJ0fn36c21EVvurjUzBT0LbsRrrNvGOhII+C27H/rzTZT7pM0qSgDIzwr/m/N3jtse/6klsLFa07jjJbXH3Qtzge8EC69PpI0f68j/TEfhInWWDLnKCLchAzpJtK+fBvu1jYf4xl+WpUjr1LHtgLHZsB26iW98wdXwtr1YWXHssf7VYaqBLdz/56ybnPvh4aMcb7Mu/Tu+XW5ngjD44+OMw==");
            AddBase("reserve", "Ground", "Ground level", 0);
            Add("reserve", "2nd", "2nd Floor", 1, "https://assets.tarkov.dev/maps/reserve/2nd/{z}/{x}/{y}.png", "", "",
                "22.1,25.7;1,164,-17,199|-3.5,-0.64;-77,26,-177,106;62,59,51,108|-3.5,-0.64;-104,-37,-177,5|-3.9,-0.6;-47,-47,-85,-18|-4.3,-2.2;-19.91,-13,-78,39|-3.8,-1.1;99,-50,-2,7|-1.9,11.3;191,-175,137,-120|1,8;-109,-156,-119,-147;289,-92,299,-82;3,-210,-7,-200;195,-260,185,-250;276,17,266,27|-4.1,-1.2;-128,-139,-146,-120",
                "Y2CgNzBA4xcQ4A9KcIBEPi0BPyq3oR6N/58RL//AXwj/AFT4wHM0/nFULzn8QTX/wQMoQwLKr8fPh7vPBkpXQOmagYpMCyTPIDsICBLQ5AcOIGcbGSA2QuPXofH/IcUyHxD+R+HXocjLAfkfGOXgfB5wJvyHFkT/kBIaKC7/yaPK/0GStwAG5BvkhPnAHmQtUqqrx59qGexQEg3cfzj5wNTEghapfGhGovPl0Pjy+DMWIX4DOp+dJD5jAyNe0/6j85G0M6HxQT79wYzb52wMwxwcYKeQz0whn3GIBBQA");
            Add("reserve", "3rd", "3rd Floor", 2, "https://assets.tarkov.dev/maps/reserve/3rd/{z}/{x}/{y}.png", "", "",
                "25.7,29.3;1,164,-17,199|-0.64,2.23;-77,26,-177,106|-0.64,2.23;-104,-37,-177,5|-0.6,10;-47,-47,-85,-18|-2.2,2.14;-19.91,-13,-78,39|-1.1,1.6;99,-50,-2,7",
                "7dNBDsIgEAXQbzDFldzAuYJLV/ZipuVo9CZwA5cuqkg3yMyipIkmJu1PWLyE+WEWAFu2rDvnhf55DsI34TGdRvgq/BpUdocj4qALd4iB+x6I2YaYfUFvdz5+BtA64yKVJoymsCd45hbpETnke7aRttyoGdKpf1/eTz6V1txTpEnYLLOV1vOGdDPbHqX5uH2KuofidmpFX9pVlne6YvVd/23e");
            Add("reserve", "4th", "4th Floor", 3, "https://assets.tarkov.dev/maps/reserve/4th/{z}/{x}/{y}.png", "", "",
                "29.3,36;1,164,-17,199|2.23,5;-77,26,-177,106|2.15,6.6;-19.91,-13,-78,39|1.6,4.7;99,-50,-2,7",
                "Y2AYBaNgFIwowIfGryPAt6CCnWhmFPxB5f+op4z/x56BgQVZHsiXQ+I36KPyQYrl0Jwoj8bnJ43fgM5nJ4nPiMrHMO0/Op8dL5/hBzMq/wDjCErhB9ipyx+2AAA=");
            Add("reserve", "5th", "5th Floor", 4, "https://assets.tarkov.dev/maps/reserve/5th/{z}/{x}/{y}.png", "", "",
                "5,9.5;-77,26,-177,106",
                "Y2AYBaNgFIyCoQ/Y0PhyJPLl0fj8pPEb0PnspPAbGNH4aK5p+I/OZ8fLZ/jDjMo/gMZnYBpNMaMAAA==");
            Add("reserve", "Bunkers", "Bunkers", -1, "https://assets.tarkov.dev/maps/reserve/bunkers/{z}/{x}/{y}.png", "", "",
                "-10000,-7.27;128,-208,18,-33;-46,-42,-176,127|-10000,-12;-40,124,-124,189|-10000,18;23,173,-65,189|-7.27,-3.2;74,-196,19,-149|-11,-4.6;-246,-79,-274,-53;238,-26,126,45",
                "7dWxTsMwEAZgpxEtEoWy0QE1D8DCxoJIH4ONPAEwdkAknRiRmHgUBiS8MfIKZmL1hisiG4jtkv8XasTCgMhSfTr3enbuXCH+n99/RuQSWbmUPOiIo2Wnk5VWnRYrrX/mscb9m0VJy8mWbHLweY2ekcd1Scb9bVvar6X6l678Oh3zK3/OJuY3wTGdTtBKoKf+o6b2+M498lHLxWeNc3znbp63S/6I+6aI1s8ua3ohfK1Q3mFLQoV42JKQV4udtkX/vulqE1s1G241hxsLyIfY9W5ABY7Sr+qFGB5chspkk/HCvYFr9xSderu14CQ4a7taWiW+508m7ZcobTmBmTBnUK+U6KncAxfqAaxeahjaotRoe4N+vAarDTyufZrhO+rR9VeMH1boGfWQSWgmBzTTdEdV5LRP4R46S+mKo9+zZEPrFdeToU/pzrSaZkSij+k8dgUUoCn9Lbna/Jv/RO8=");
            AddBase("shoreline", "Ground", "Ground level", 0);
            Add("shoreline", "2nd", "2nd Floor", 1, "https://assets.tarkov.dev/maps/svg/Shoreline.svg", "Second_Floor", "504,-415,-1056,618",
                "-1,2",
                "Y2AYBaOA4QOF/AQC5s9hRuEe+FuOatz8elQ++x8U/gM0/igYBaNgFIwCSgEA");
            Add("shoreline", "3rd", "3rd Floor", 2, "https://assets.tarkov.dev/maps/svg/Shoreline.svg", "Third_Floor", "504,-415,-1056,618",
                "2,1000",
                "Y2AYBaOA5mAOMwp3wfxoFP4H+f+ofOZ/KPwHzHdGw3AUjIJRMAqoCgA=");
            Add("shoreline", "Under", "Underground", -1, "https://assets.tarkov.dev/maps/svg/Shoreline.svg", "Underground_Level", "504,-415,-1056,618",
                "-1000,-5;-137,-68,-237,-104;-234,-134,-268,-163",
                "Y2AYBSMQJKDxPxCQT6DQPhn8/AfyaM5hR+UfYB6NslEwCkbBKKAuAAA=");
            foreach (List<MapFloor> list in _floors.Values) list.Sort(delegate(MapFloor a, MapFloor b) { return b.Rank.CompareTo(a.Rank); });
        }
    }
}
