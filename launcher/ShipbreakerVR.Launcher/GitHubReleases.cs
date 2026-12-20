using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Net;
using System.Net.Http;
using System.Runtime.Serialization;
using System.Runtime.Serialization.Json;
using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace ShipbreakerVR.Launcher
{
    [DataContract]
    internal sealed class GitHubAsset
    {
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "browser_download_url")] public string Url { get; set; }
        [DataMember(Name = "size")] public long Size { get; set; }
        // "sha256:<hex>", given by GitHub for assets uploaded since mid-2025; older assets have none.
        [DataMember(Name = "digest")] public string Digest { get; set; }
    }

    [DataContract]
    internal sealed class GitHubRelease
    {
        [DataMember(Name = "tag_name")] public string Tag { get; set; }
        [DataMember(Name = "name")] public string Name { get; set; }
        [DataMember(Name = "html_url")] public string Page { get; set; }
        [DataMember(Name = "body")] public string Notes { get; set; }
        [DataMember(Name = "draft")] public bool Draft { get; set; }
        [DataMember(Name = "prerelease")] public bool Prerelease { get; set; }
        [DataMember(Name = "published_at")] public string Published { get; set; }
        [DataMember(Name = "assets")] public List<GitHubAsset> Assets { get; set; }
    }

    // One installable thing found in a release: a mod ZIP or a launcher exe.
    internal sealed class ReleaseFile
    {
        public ModVersion Version { get; set; }
        public GitHubRelease Release { get; set; }
        public GitHubAsset Asset { get; set; }
        public bool Prerelease => Release.Prerelease;
        // The title chosen for the release, without the version in front ("0.34.0: Bodytracking" → "Bodytracking"); "" if none.
        public string Title => GitHubReleases.TitleOf(Release.Name);
    }

    // Reads releases from GitHub's public API (no account, 60 requests per hour and computer) and downloads assets.
    internal static class GitHubReleases
    {
        private static readonly HttpClient Http = CreateClient();

        private static HttpClient CreateClient()
        {
            ServicePointManager.SecurityProtocol |= SecurityProtocolType.Tls12;
            var client = new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
            client.DefaultRequestHeaders.UserAgent.ParseAdd("ShipbreakerVR-Launcher");
            client.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return client;
        }

        public static async Task<List<GitHubRelease>> List(string repo, CancellationToken cancel)
        {
            var url = $"https://api.github.com/repos/{repo}/releases?per_page=50";
            using (var response = await Http.GetAsync(url, cancel).ConfigureAwait(false))
            {
                if (response.StatusCode == HttpStatusCode.NotFound)
                    throw new LauncherException(Loc.T($"Das Repository {repo} wurde nicht gefunden.", $"Repository {repo} was not found."));
                if ((int)response.StatusCode == 403 || (int)response.StatusCode == 429)
                    throw new LauncherException(Loc.T("GitHub lässt gerade keine weiteren Abfragen zu (Limit pro Stunde). Bitte später erneut versuchen.",
                        "GitHub allows no more requests right now (hourly limit). Please try again later."));
                response.EnsureSuccessStatusCode();
                var bytes = await response.Content.ReadAsByteArrayAsync().ConfigureAwait(false);
                return Parse(bytes);
            }
        }

        internal static List<GitHubRelease> Parse(byte[] json)
        {
            var serializer = new DataContractJsonSerializer(typeof(List<GitHubRelease>));
            using (var stream = new MemoryStream(json))
                return ((List<GitHubRelease>)serializer.ReadObject(stream)).Where(r => !r.Draft).ToList();
        }

        // A release's name without the version it starts with: "a0.32.1: Video killed …" → "Video killed …",
        // "alpha-v0.28.3" → "". A name that does not start with a version stays as it is.
        private static readonly Regex VersionPrefix = new Regex(@"^\s*(?:alpha-?v?|a|v)?\d+(?:\.\d+)+(?:-[0-9A-Za-z.]+)?\s*(?:[:\-\u2013\u2014]\s*)?",
            RegexOptions.IgnoreCase);

        public static string TitleOf(string name) =>
            string.IsNullOrWhiteSpace(name) ? "" : VersionPrefix.Replace(name, "", 1).Trim();

        // The mod ZIPs of all releases, newest first.
        public static List<ReleaseFile> ModFiles(IEnumerable<GitHubRelease> releases) =>
            releases.SelectMany(r => (r.Assets ?? new List<GitHubAsset>())
                    .Select(a => new { a, m = LauncherConfig.ModAsset.Match(a.Name ?? "") })
                    .Where(x => x.m.Success)
                    .Select(x => new ReleaseFile { Version = ModVersion.Find(x.m.Groups[1].Value), Release = r, Asset = x.a }))
                .Where(f => f.Version != null)
                .OrderByDescending(f => f.Version)
                .ToList();

        // The launcher exes of the launcher's own releases, newest first; the version comes from the tag (launcher-v1.2.0).
        // Only releases tagged launcher-v...: an exe attached to a mod release (alpha-v0.35.0) is not "launcher 0.35.0",
        // which every launcher would be offered as an update again and again.
        public static List<ReleaseFile> LauncherFiles(IEnumerable<GitHubRelease> releases) =>
            releases.Where(r => r.Tag != null && r.Tag.StartsWith(LauncherConfig.LauncherTagPrefix, StringComparison.OrdinalIgnoreCase))
                .SelectMany(r => (r.Assets ?? new List<GitHubAsset>())
                    .Where(a => string.Equals(a.Name, LauncherConfig.LauncherAsset, StringComparison.OrdinalIgnoreCase))
                    .Select(a => new ReleaseFile { Version = ModVersion.Find(r.Tag), Release = r, Asset = a }))
                .Where(f => f.Version != null)
                .OrderByDescending(f => f.Version)
                .ToList();

        // Downloads an asset to a file and checks its size and, when GitHub gives one, its SHA-256.
        public static async Task Download(GitHubAsset asset, string target, IProgress<double> progress, CancellationToken cancel)
        {
            var part = target + ".part";
            using (var response = await Http.GetAsync(asset.Url, HttpCompletionOption.ResponseHeadersRead, cancel).ConfigureAwait(false))
            {
                response.EnsureSuccessStatusCode();
                var total = response.Content.Headers.ContentLength ?? asset.Size;
                using (var input = await response.Content.ReadAsStreamAsync().ConfigureAwait(false))
                using (var output = File.Create(part))
                {
                    var buffer = new byte[81920];
                    long done = 0;
                    int read;
                    while ((read = await input.ReadAsync(buffer, 0, buffer.Length, cancel).ConfigureAwait(false)) > 0)
                    {
                        await output.WriteAsync(buffer, 0, read, cancel).ConfigureAwait(false);
                        done += read;
                        if (total > 0) progress?.Report((double)done / total);
                    }
                }
            }
            var length = new FileInfo(part).Length;
            if (asset.Size > 0 && length != asset.Size)
            {
                File.Delete(part);
                throw new LauncherException(Loc.T("Der Download ist unvollständig. Bitte erneut versuchen.", "The download is incomplete. Please try again."));
            }
            if (!DigestMatches(part, asset.Digest))
            {
                File.Delete(part);
                throw new LauncherException(Loc.T("Die heruntergeladene Datei ist beschädigt (Prüfsumme falsch).", "The downloaded file is damaged (checksum mismatch)."));
            }
            if (File.Exists(target)) File.Delete(target);
            File.Move(part, target);
        }

        internal static bool DigestMatches(string file, string digest)
        {
            if (string.IsNullOrEmpty(digest) || !digest.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase)) return true;
            return string.Equals(Sha256(file), digest.Substring(7), StringComparison.OrdinalIgnoreCase);
        }

        public static string Sha256(string file)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(file))
            {
                var hash = sha.ComputeHash(stream);
                var sb = new StringBuilder(hash.Length * 2);
                foreach (var b in hash) sb.Append(b.ToString("x2"));
                return sb.ToString();
            }
        }
    }

    // An error with a message meant for the player.
    internal sealed class LauncherException : Exception
    {
        public LauncherException(string message) : base(message) { }
    }
}
