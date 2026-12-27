using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Net;
using System.Net.Http;
using System.Text;
using System.Threading;

namespace TarkovOverlay
{
    // One shared client for tarkov.dev. All methods block, so call them from background threads only.
    internal static class Http
    {
        private static readonly HttpClient Client = CreateClient();

        private static HttpClient CreateClient()
        {
            HttpClient client = new HttpClient(new SocketsHttpHandler
            {
                AutomaticDecompression = DecompressionMethods.All,
                MaxConnectionsPerServer = 12,
                PooledConnectionLifetime = TimeSpan.FromMinutes(10)
            });
            client.Timeout = TimeSpan.FromSeconds(60);
            client.DefaultRequestHeaders.UserAgent.ParseAdd("TarkovFleaOverlay/3.0");
            return client;
        }

        public static byte[] GetBytes(string url)
        {
            return Client.GetByteArrayAsync(url).ConfigureAwait(false).GetAwaiter().GetResult();
        }

        public static string GetText(string url)
        {
            return Encoding.UTF8.GetString(GetBytes(url));
        }

        // ==================== TARKOV.DEV DATA, WITH A SAVED COPY ====================

        internal static string DataUrl = "https://json.tarkov.dev";
        private static readonly Dictionary<string, DateTime> _savedInUse = new Dictionary<string, DateTime>();

        // Set while tarkov.dev cannot be reached: when the copy that is used instead was last known to be current
        public static DateTime? SavedCopyInUse(string mode, string file)
        {
            DateTime utc;
            lock (_savedInUse) return _savedInUse.TryGetValue(mode + "-" + file, out utc) ? utc : (DateTime?)null;
        }

        public static string GetData(string mode, string file)
        {
            string etag;
            bool notModified;
            return GetDataIfChanged(mode, file, null, out etag, out notModified);
        }

        // Every file is kept on disk. It is only downloaded again when it changed, and used when tarkov.dev is down.
        // With knownEtag, returns null and notModified = true when that version is still the newest.
        public static string GetDataIfChanged(string mode, string file, string knownEtag, out string etag, out bool notModified)
        {
            string name = mode + "-" + file, url = DataUrl + "/" + mode + "/" + file;
            string path = Path.Combine(StateStore.GetFolder(), "data", name + ".json.gz");
            string savedEtag = null;
            string saved = string.IsNullOrEmpty(knownEtag) ? ReadSaved(path, out savedEtag) : null;
            notModified = false;
            etag = string.IsNullOrEmpty(knownEtag) ? savedEtag : knownEtag;
            try
            {
                using (CancellationTokenSource stop = new CancellationTokenSource(TimeSpan.FromSeconds(saved != null || knownEtag != null ? 20 : 60)))
                using (HttpRequestMessage req = new HttpRequestMessage(HttpMethod.Get, url))
                {
                    if (!string.IsNullOrEmpty(etag)) req.Headers.TryAddWithoutValidation("If-None-Match", etag);
                    using (HttpResponseMessage resp = Client.SendAsync(req, stop.Token).ConfigureAwait(false).GetAwaiter().GetResult())
                    {
                        if (resp.StatusCode == HttpStatusCode.NotModified && !string.IsNullOrEmpty(etag))
                        {
                            try { File.SetLastWriteTimeUtc(path, DateTime.UtcNow); } catch { }
                            lock (_savedInUse) _savedInUse.Remove(name);
                            notModified = saved == null;
                            return saved;
                        }
                        resp.EnsureSuccessStatusCode();
                        string text = Encoding.UTF8.GetString(resp.Content.ReadAsByteArrayAsync().ConfigureAwait(false).GetAwaiter().GetResult());
                        // An error page must not replace the saved copy
                        if (text.Length < 1000 || !text.StartsWith("{") || !text.TrimEnd().EndsWith("}") || text.IndexOf("\"data\"", StringComparison.Ordinal) < 0) throw new HttpRequestException("tarkov.dev sent something else than its data");
                        etag = resp.Headers.ETag != null ? resp.Headers.ETag.ToString() : null;
                        Save(path, etag, text);
                        lock (_savedInUse) _savedInUse.Remove(name);
                        return text;
                    }
                }
            }
            catch (Exception)
            {
                if (File.Exists(path)) lock (_savedInUse) _savedInUse[name] = File.GetLastWriteTimeUtc(path);
                if (saved != null) return saved;
                throw;
            }
        }

        private static string ReadSaved(string path, out string etag)
        {
            etag = null;
            try
            {
                if (!File.Exists(path)) return null;
                using (FileStream fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                using (StreamReader r = new StreamReader(new GZipStream(fs, CompressionMode.Decompress), Encoding.UTF8))
                {
                    string first = r.ReadLine(), text = r.ReadToEnd();
                    if (string.IsNullOrEmpty(text) || !text.TrimEnd().EndsWith("}")) return null;
                    etag = first;
                    return text;
                }
            }
            catch { return null; }
        }

        private static void Save(string path, string etag, string text)
        {
            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path));
                using (StreamWriter w = new StreamWriter(new GZipStream(File.Create(tmp), CompressionLevel.Fastest), new UTF8Encoding(false)))
                {
                    w.Write((etag ?? "") + "\n");
                    w.Write(text);
                }
                File.Move(tmp, path, true);
            }
            catch
            {
                try { File.Delete(tmp); } catch { }
            }
        }
    }
}
