using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;

namespace Arca
{
    /// <summary>Um documento achado no PC, ainda fora do cofre.</summary>
    public sealed class Found
    {
        public string Path, Name, FileName, Root, Kind, Category, PersonName, Relation, ExpiryKind, Info, Hash;
        /// <summary>Pessoa do cofre cujo nome aparece escrito no documento (Id), ou "me" para o nome da conta do Windows.</summary>
        public string MentionId;
        public bool StrongName;
        public DateTime? Expiry;
        public DateTime FileDate;
        public long Size;
        public List<string> Duplicates = new();
        /// <summary>Destino escolhido: pessoa (pode ser nova) e categoria.</summary>
        public Person Person;
        public bool Selected;
    }

    public sealed class ScanProgress
    {
        public int Total, Done;
        public string Current;
        public readonly ConcurrentQueue<Found> NewFound = new();
    }

    public sealed class ScanRoot
    {
        public string Name, Path, Color;
        public bool Checked, Removable;
    }

    public static class Scanner
    {
        static readonly HashSet<string> SkipDirs = new(StringComparer.OrdinalIgnoreCase)
        {
            "node_modules", "AppData", "$RECYCLE.BIN", "System Volume Information", "Windows", "Program Files", "Program Files (x86)",
            "ProgramData", "bin", "obj", "packages", "__pycache__", "venv", ".venv", "site-packages", "steamapps", "Arca", "Arca-abertos",
            "My Games", "Steam", "Epic Games", "Riot Games", "OneDriveTemp", "cache", "Cache"
        };

        // Fotos de pastas de câmera/galeria só são lidas se o caminho ou o nome indicar documento
        static readonly Regex DocHint = new(@"whatsapp|document|digitaliz|scan|(^|[^a-z])(rg|cnh|cpf)([^a-z]|$)|identidade|comprovante|boleto|nota|contrato|escritura|certid|exame|receita|carteira|cart[aã]o|seguro|ipva|iptu|reservista|alistamento|sus|pis|nis|oab|crea|rnm|rne|estudante|certificado|titulo|passaporte|documento", RegexOptions.IgnoreCase | RegexOptions.Compiled);

        [DllImport("shell32.dll", CharSet = CharSet.Unicode)]
        static extern int SHGetKnownFolderPath([MarshalAs(UnmanagedType.LPStruct)] Guid id, uint flags, IntPtr token, out string path);

        public static string DownloadsPath()
        {
            try { if (SHGetKnownFolderPath(new Guid("374DE290-123F-4565-9164-39C4925E467B"), 0, IntPtr.Zero, out var p) == 0) return p; } catch { }
            return System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads");
        }

        public static List<ScanRoot> DefaultRoots()
        {
            var l = new List<ScanRoot>();
            void Add(string name, string p, string color, bool chk = true, bool rem = false)
            {
                if (string.IsNullOrEmpty(p) || !Directory.Exists(p)) return;
                if (l.Any(r => string.Equals(r.Path, p, StringComparison.OrdinalIgnoreCase))) return;
                l.Add(new ScanRoot { Name = name, Path = p, Color = color, Checked = chk, Removable = rem });
            }
            Add("Documentos", Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "#F2B532");
            Add("Downloads", DownloadsPath(), "#4CC2FF");
            Add("Área de Trabalho", Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "#60A5FA");
            Add("Imagens", Environment.GetFolderPath(Environment.SpecialFolder.MyPictures), "#FF8FB1");
            Add("OneDrive", Environment.GetEnvironmentVariable("OneDrive"), "#4CC2FF");
            try
            {
                foreach (var d in DriveInfo.GetDrives())
                    if (d.DriveType == DriveType.Removable && d.IsReady)
                        Add($"{(string.IsNullOrWhiteSpace(d.VolumeLabel) ? "Pendrive" : d.VolumeLabel)} ({d.Name.TrimEnd('\\')})", d.RootDirectory.FullName, "#B8B8B8", false, true);
            }
            catch { }
            return l;
        }

        static bool IsCloudOnly(FileAttributes a) =>
            ((int)a & 0x00400000) != 0 /* RECALL_ON_DATA_ACCESS */ || ((int)a & 0x00040000) != 0 /* RECALL_ON_OPEN */ || (a & FileAttributes.Offline) != 0;

        static IEnumerable<(string file, string root)> Enumerate(IEnumerable<string> roots, CancellationToken ct)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var rootList = roots.OrderBy(r => r.Length).ToList();
            foreach (var root in rootList)
            {
                // pasta que já está dentro de outra escolhida (Documentos dentro do OneDrive, por exemplo)
                if (rootList.Any(o => o != root && root.StartsWith(o.TrimEnd('\\') + "\\", StringComparison.OrdinalIgnoreCase))) continue;
                var stack = new Stack<string>();
                stack.Push(root);
                while (stack.Count > 0)
                {
                    ct.ThrowIfCancellationRequested();
                    var dir = stack.Pop();
                    IEnumerable<string> files = Array.Empty<string>(), dirs = Array.Empty<string>();
                    try
                    {
                        var di = new DirectoryInfo(dir);
                        var subs = new List<string>();
                        foreach (var sd in di.EnumerateDirectories())
                        {
                            var at = sd.Attributes;
                            if ((at & (FileAttributes.Hidden | FileAttributes.System | FileAttributes.ReparsePoint)) != 0 && dir != root) continue;
                            if (sd.Name.StartsWith(".") || SkipDirs.Contains(sd.Name)) continue;
                            subs.Add(sd.FullName);
                        }
                        dirs = subs;
                        var fl = new List<string>();
                        foreach (var f in di.EnumerateFiles())
                        {
                            var ext = f.Extension.ToLowerInvariant();
                            if (!TextReader.Extensions.Contains(ext)) continue;
                            if ((f.Attributes & (FileAttributes.Hidden | FileAttributes.System)) != 0) continue;
                            if (IsCloudOnly(f.Attributes)) continue;
                            if (f.Length < 3_000 || f.Length > 40_000_000) continue;
                            fl.Add(f.FullName);
                        }
                        files = fl;
                    }
                    catch { }
                    foreach (var f in files) if (seen.Add(f)) yield return (f, root);
                    foreach (var d in dirs) stack.Push(d);
                }
            }
        }

        /// <summary>Procura documentos nas pastas escolhidas (ou só nos arquivos dados).</summary>
        public static async Task<List<Found>> RunAsync(IEnumerable<string> roots, IEnumerable<string> files, ScanProgress prog, CancellationToken ct)
        {
            var known = new HashSet<string>(Store.Index.Docs.Select(d => d.Hash).Where(h => h != null));
            Namer.SetKnownNames(Store.Index.People.Select(p => p.Name).Append(People.WindowsDisplayName()));
            var nameIndex = People.NameIndex();
            var picturesRoot = Environment.GetFolderPath(Environment.SpecialFolder.MyPictures);
            List<(string file, string root)> list;
            bool manual = files != null;
            if (manual) list = files.Select(f => (f, System.IO.Path.GetDirectoryName(f))).ToList();
            else
            {
                list = new();
                await Task.Run(() => { foreach (var x in Enumerate(roots, ct)) list.Add(x); }, ct);
            }

            lock (prog) prog.Total = list.Count;
            var found = new ConcurrentBag<Found>();
            int done = 0;

            await Parallel.ForEachAsync(list, new ParallelOptions { MaxDegreeOfParallelism = 3, CancellationToken = ct }, async (item, token) =>
            {
                var (path, root) = item;
                try
                {
                    var fi = new FileInfo(path);
                    var ext = fi.Extension.ToLowerInvariant();
                    bool image = TextReader.IsImage(ext);
                    var nameHint = DocHint.IsMatch(path.Substring(Math.Min(root.Length, path.Length)));
                    bool allowOcr = manual || !image || nameHint ||
                                    !(path.StartsWith(picturesRoot, StringComparison.OrdinalIgnoreCase) || Regex.IsMatch(path, @"\\(DCIM|Camera|Câmera|Screenshots|Capturas de tela)\\", RegexOptions.IgnoreCase));
                    string text = await TextReader.ReadAsync(path, allowOcr);
                    if (text == null && !manual) return; // PDF com muitas páginas: livro, manual...
                    var r = Classifier.Classify(fi.Name, text ?? "", path);
                    // escolhido à mão: aceita pistas mais fracas (nome do arquivo) antes de cair em "Documento"
                    if (r == null && manual) r = Classifier.Classify(fi.Name, text ?? "", path, 3);
                    if (r == null && manual) r = new Classifier.Result { Kind = "outro", Category = Catalog.Outros };
                    if (r == null) return;
                    var hash = Store.HashFile(path);
                    if (known.Contains(hash)) return;
                    var mention = People.FindMention(text, nameIndex);
                    var f = new Found
                    {
                        MentionId = mention,
                        Path = path, FileName = fi.Name, Name = r.Title != null && Store.Index.Settings.AutoName ? r.Title + fi.Extension.ToLowerInvariant() : fi.Name, Root = root, Kind = r.Kind, Category = r.Category, PersonName = r.PersonName, StrongName = r.StrongName,
                        Relation = Classifier.RelationFromPath(path, root), Expiry = r.Expiry, ExpiryKind = r.ExpiryKind, Info = r.Info,
                        Hash = hash, Size = fi.Length, FileDate = fi.LastWriteTime, Selected = true
                    };
                    found.Add(f);
                    prog.NewFound.Enqueue(f);
                }
                catch (OperationCanceledException) { throw; }
                catch (Exception ex) { Log.Write("scan: " + ex.GetType().Name); }
                finally
                {
                    var d = Interlocked.Increment(ref done);
                    lock (prog) { prog.Done = d; prog.Current = path; }
                }
            });

            // mesmo arquivo em dois lugares: fica um só, e o outro original entra junto na exclusão
            var result = new List<Found>();
            foreach (var g in found.GroupBy(f => f.Hash))
            {
                var first = g.OrderBy(f => f.Path.Length).First();
                first.Duplicates = g.Where(f => f != first).Select(f => f.Path).ToList();
                result.Add(first);
            }
            People.Assign(result);
            return result;
        }
    }

    /// <summary>Separa os achados por pessoa: parentesco no caminho, nome escrito no documento e o nome da conta do Windows.</summary>
    public static class People
    {
        [DllImport("secur32.dll", CharSet = CharSet.Unicode)]
        static extern bool GetUserNameEx(int format, System.Text.StringBuilder name, ref uint size);

        public static string WindowsDisplayName()
        {
            try
            {
                var sb = new System.Text.StringBuilder(256);
                uint n = 256;
                if (GetUserNameEx(3 /* NameDisplay */, sb, ref n) && sb.Length > 0) return sb.ToString();
            }
            catch { }
            return null;
        }

        static string FirstName(string full)
        {
            var p = full.Split(' ', StringSplitOptions.RemoveEmptyEntries);
            return p.Length == 0 ? full : p[0];
        }

        static bool Same(string keyA, string keyB)
        {
            if (keyA == keyB) return true;
            var a = keyA.Split(' '); var b = keyB.Split(' ');
            return a[0] == b[0] && (a.Length == 1 || b.Length == 1);
        }

        public static void Assign(List<Found> found)
        {
            var people = Store.Index.People; // existentes
            var temp = new List<Person>();
            IEnumerable<Person> All() => people.Concat(temp);

            var me = people.FirstOrDefault(p => p.IsMe);
            var winName = WindowsDisplayName();
            var winKey = string.IsNullOrWhiteSpace(winName) ? null : Classifier.NameKey(winName);

            Person ByKey(string key) => All().FirstOrDefault(p => p.Aliases.Any(a => Same(a, key)))
                // pessoa já criada só com o primeiro nome ("Kevin")
                ?? All().FirstOrDefault(p => p.Relation == null && Classifier.Norm(p.Name) == key.Split(' ')[0]);

            Person ByRelation(string rel)
            {
                var p = All().FirstOrDefault(x => string.Equals(x.Relation, rel, StringComparison.OrdinalIgnoreCase)
                                               || string.Equals(x.Name, rel, StringComparison.OrdinalIgnoreCase));
                if (p == null) { p = new Person { Name = rel, Relation = rel }; temp.Add(p); }
                return p;
            }

            // 1) parentesco no caminho: o nome escrito no documento passa a ser dessa pessoa
            foreach (var f in found.Where(f => f.Relation != null))
            {
                f.Person = ByRelation(f.Relation);
                if (f.PersonName != null)
                {
                    var k = Classifier.NameKey(f.PersonName);
                    if (k.Contains(' ') && !f.Person.Aliases.Contains(k) && (winKey == null || !Same(k, winKey))) f.Person.Aliases.Add(k);
                }
            }

            // 2a) nome de alguém do cofre escrito em qualquer parte do documento ("Certificamos que KEVIN NOBRE CALDINI...")
            foreach (var f in found.Where(f => f.Person == null && f.MentionId != null))
            {
                if (f.MentionId == "me")
                {
                    if (me == null && winName != null) { me = new Person { Name = FirstName(Classifier.TitleIfUpper(winName)), IsMe = true }; if (winKey != null) me.Aliases.Add(winKey); temp.Add(me); }
                    f.Person = me;
                }
                else f.Person = people.FirstOrDefault(p => p.Id == f.MentionId);
            }

            // 2) nome escrito no documento
            foreach (var f in found.Where(f => f.Person == null && f.PersonName != null))
            {
                var key = Classifier.NameKey(f.PersonName);
                if (!key.Contains(' ')) continue;
                var p = ByKey(key);
                if (p != null && !p.Aliases.Contains(key)) p.Aliases.Add(key);
                if (p == null && winKey != null && Same(key, winKey))
                {
                    p = me;
                    if (p == null) { p = me = new Person { Name = FirstName(Classifier.TitleIfUpper(winName)), IsMe = true }; temp.Add(p); }
                    if (!p.Aliases.Contains(key)) p.Aliases.Add(key);
                }
                if (p == null)
                {
                    // campo fraco (cliente, contratante...) só junta com quem já existe; não inventa pessoa
                    if (!f.StrongName && found.Count(x => x.PersonName != null && Same(Classifier.NameKey(x.PersonName), key)) < 2) continue;
                    p = new Person { Name = FirstName(f.PersonName) };
                    p.Aliases.Add(key);
                    temp.Add(p);
                }
                f.Person = p;
            }

            // nomes iguais (dois "Maria"): mostra também o sobrenome
            foreach (var g in All().GroupBy(p => Classifier.Norm(p.Name)).Where(g => g.Count() > 1))
                foreach (var p in g.Where(p => p.Aliases.Count > 0 && p.Relation == null && !people.Contains(p)))
                {
                    var parts = p.Aliases[0].Split(' ');
                    p.Name = Classifier.TitleIfUpper(string.Join(" ", parts).ToUpperInvariant());
                }

            // quem já tem a pasta antiga "Carro" continua usando ela
            foreach (var f in found.Where(f => f.Person != null && f.Category == Catalog.Carro))
                if (Store.Index.Docs.Any(d => d.PersonId == f.Person.Id && d.Category == Catalog.CarroAntigo)) f.Category = Catalog.CarroAntigo;

            // 4) pasta que a pessoa já usa para esse tipo (se você moveu os certificados para "Educação/Cursos", os novos vão para lá)
            foreach (var f in found.Where(f => f.Person != null && people.Contains(f.Person)))
            {
                var used = Store.Index.Docs.Where(d => d.PersonId == f.Person.Id && d.Kind == f.Kind && d.Category != null)
                    .GroupBy(d => d.Category).OrderByDescending(g => g.Count()).FirstOrDefault();
                if (used != null) f.Category = used.Key;
            }
        }

        /// <summary>Nomes do cofre para procurar dentro do texto: (id da pessoa ou "me", primeiro nome, último nome).</summary>
        public static List<(string id, string first, string last)> NameIndex()
        {
            var l = new List<(string, string, string)>();
            void Add(string id, string full)
            {
                var k = Classifier.NameKey(full ?? "");
                if (k.Length < 3) return;
                var p = k.Split(' ');
                if (p[0].Length < 3) return;
                l.Add((id, p[0], p.Length > 1 ? p[^1] : null));
            }
            foreach (var p in Store.Index.People)
            {
                if (p.Relation != null && p.Aliases.Count == 0) continue;   // "Pai" não é nome
                foreach (var a in p.Aliases) Add(p.Id, a);
                Add(p.Id, p.Name);
            }
            var win = WindowsDisplayName();
            if (!string.IsNullOrWhiteSpace(win) && win.Contains(' '))
            {
                var me = Store.Index.People.FirstOrDefault(p => p.IsMe);
                Add(me?.Id ?? "me", win);
            }
            return l;
        }

        public static string FindMention(string text, List<(string id, string first, string last)> idx) => Classifier.FindMention(text, idx);
    }
}
