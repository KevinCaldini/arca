using System;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Reflection;
using System.Security.Cryptography;
using System.Text.Json;
using System.Threading.Tasks;

namespace Arca
{
    public sealed class UpdateInfo
    {
        public Version Version;
        public string Notes;       // texto da versão nova (vem do GitHub)
        public string Url;         // instalador
        public string Sha256;      // conferência do arquivo, quando o GitHub informa
        public string Page;        // página da versão no GitHub
        public string LocalFile;   // instalador já baixado
    }

    /// <summary>
    /// Procura versões novas nos Releases do GitHub, baixa o instalador e roda em modo silencioso.
    /// O Windows pede permissão de administrador; no fim o Arca abre sozinho de novo.
    /// </summary>
    public static class Updater
    {
        public const string Repo = "kevincaldini/arca";
        public static string RepoUrl => "https://github.com/" + Repo;

        public static Version Current
        {
            get
            {
                var v = Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0, 0);
                return new Version(v.Major, v.Minor, Math.Max(0, v.Build));
            }
        }
        public static string CurrentText => $"{Current.Major}.{Current.Minor}.{Current.Build}";

        public static UpdateInfo Ready { get; private set; }   // versão nova já baixada
        public static event Action<UpdateInfo> UpdateReady;

        static readonly HttpClient Http = MakeClient();
        static HttpClient MakeClient()
        {
            var h = new HttpClient { Timeout = TimeSpan.FromMinutes(5) };
            h.DefaultRequestHeaders.UserAgent.ParseAdd("Arca-Updater/" + CurrentText);
            h.DefaultRequestHeaders.Accept.ParseAdd("application/vnd.github+json");
            return h;
        }

        public enum Result { UpToDate, Found, NoReleases, Offline }

        /// <summary>Pergunta ao GitHub qual é a versão mais nova.</summary>
        public static async Task<(Result, UpdateInfo)> CheckAsync()
        {
            try
            {
                using var resp = await Http.GetAsync($"https://api.github.com/repos/{Repo}/releases/latest");
                if (resp.StatusCode == System.Net.HttpStatusCode.NotFound) return (Result.NoReleases, null);
                resp.EnsureSuccessStatusCode();
                using var doc = JsonDocument.Parse(await resp.Content.ReadAsStringAsync());
                var root = doc.RootElement;
                var tag = root.GetProperty("tag_name").GetString()?.TrimStart('v', 'V') ?? "";
                if (!Version.TryParse(tag, out var v)) return (Result.UpToDate, null);
                v = new Version(v.Major, v.Minor, Math.Max(0, v.Build));
                var info = new UpdateInfo
                {
                    Version = v,
                    Notes = root.TryGetProperty("body", out var b) ? b.GetString() : "",
                    Page = root.TryGetProperty("html_url", out var h) ? h.GetString() : RepoUrl + "/releases",
                };
                foreach (var a in root.GetProperty("assets").EnumerateArray())
                {
                    var name = a.GetProperty("name").GetString() ?? "";
                    if (!name.StartsWith("Arca-Instalador", StringComparison.OrdinalIgnoreCase) || !name.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) continue;
                    info.Url = a.GetProperty("browser_download_url").GetString();
                    if (a.TryGetProperty("digest", out var d) && d.ValueKind == JsonValueKind.String && d.GetString().StartsWith("sha256:"))
                        info.Sha256 = d.GetString().Substring(7);
                    break;
                }
                if (v <= Current || info.Url == null) return (Result.UpToDate, info);
                if (info.Sha256 == null || info.Sha256.Length != 64)
                {
                    // sem a conferência do GitHub não dá para saber se o arquivo é o original
                    Log.Write("atualização: o GitHub não informou o SHA-256 do instalador, ignorada");
                    return (Result.UpToDate, info);
                }
                return (Result.Found, info);
            }
            catch (Exception ex)
            {
                Log.Write("atualização: não consegui verificar (" + ex.Message + ")");
                return (Result.Offline, null);
            }
        }

        /// <summary>Baixa o instalador para a pasta temporária.</summary>
        public static async Task<bool> DownloadAsync(UpdateInfo info)
        {
            if (Ready != null && Ready.Version == info.Version) return true;
            try
            {
                if (info.Sha256 == null) return false;
                var dir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Arca-atualizacao");
                Directory.CreateDirectory(dir);
                var file = Path.Combine(dir, $"Arca-Instalador-{info.Version}.exe");
                var tmp = file + ".baixando";
                using (var resp = await Http.GetAsync(info.Url, HttpCompletionOption.ResponseHeadersRead))
                {
                    resp.EnsureSuccessStatusCode();
                    using var fs = File.Create(tmp);
                    await resp.Content.CopyToAsync(fs);
                }
                bool ok;
                using (var fs = File.OpenRead(tmp)) ok = Matches(fs, info.Sha256);
                if (!ok)
                {
                    Log.Write("atualização: arquivo baixado não confere, descartado");
                    File.Delete(tmp);
                    return false;
                }
                if (File.Exists(file)) File.Delete(file);
                File.Move(tmp, file);
                info.LocalFile = file;
                Ready = info;
                Log.Write($"atualização {info.Version} baixada");
                UpdateReady?.Invoke(info);
                return true;
            }
            catch (Exception ex)
            {
                Log.Write("atualização: falha ao baixar (" + ex.Message + ")");
                return false;
            }
        }

        /// <summary>Roda o instalador em modo silencioso. Ele fecha o Arca, instala e abre de novo.</summary>
        public static bool Install()
        {
            var info = Ready;
            if (info?.LocalFile == null || info.Sha256 == null || !File.Exists(info.LocalFile)) return false;
            FileStream guard = null;
            try
            {
                // confere de novo logo antes de rodar como administrador. O arquivo fica aberto
                // sem permitir escrita nem exclusão até o instalador começar, para ninguém trocá-lo no meio.
                guard = new FileStream(info.LocalFile, FileMode.Open, FileAccess.Read, FileShare.Read);
                if (!Matches(guard, info.Sha256))
                {
                    guard.Dispose(); guard = null;
                    Log.Write("atualização: o instalador mudou depois de baixado, descartado");
                    try { File.Delete(info.LocalFile); } catch { }
                    Ready = null;
                    return false;
                }
                var psi = new ProcessStartInfo(info.LocalFile, "/S /UPDATE") { UseShellExecute = true };
                psi.Verb = "runas";
                Process.Start(psi);
                Log.Write($"atualização {info.Version}: instalador iniciado");
                return true;
            }
            catch (Exception ex)
            {
                // a pessoa clicou em "Não" no aviso do Windows
                Log.Write("atualização: instalador não iniciado (" + ex.Message + ")");
                return false;
            }
            finally { guard?.Dispose(); }
        }

        static bool Matches(Stream s, string sha256)
        {
            s.Position = 0;
            var hash = Convert.ToHexString(SHA256.HashData(s));
            return hash.Equals(sha256, StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>Procura e baixa sozinho, sem incomodar. Avisa só quando a versão nova estiver pronta.</summary>
        public static async Task BackgroundCheckAsync()
        {
            var (r, info) = await CheckAsync();
            if (r == Result.Found) await DownloadAsync(info);
        }
    }
}
