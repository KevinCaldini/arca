using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace Arca
{
    public sealed class Person
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; }
        /// <summary>Nomes completos (normalizados) encontrados nos documentos desta pessoa.</summary>
        public List<string> Aliases { get; set; } = new();
        /// <summary>Palavra de parentesco achada no caminho (pai, mae...).</summary>
        public string Relation { get; set; }
        public bool IsMe { get; set; }
        /// <summary>Pastas criadas à mão (mesmo vazias).</summary>
        public List<string> ExtraCategories { get; set; } = new();
        public bool Collapsed { get; set; }
    }

    public sealed class Doc
    {
        public string Id { get; set; } = Guid.NewGuid().ToString("N");
        public string Name { get; set; }
        public string Kind { get; set; }
        public string PersonId { get; set; }
        public string Category { get; set; }
        public DateTime? Expiry { get; set; }
        /// <summary>"vence" ou "garantia" (garantia estimada pela data da nota).</summary>
        public string ExpiryKind { get; set; }
        public string Info { get; set; }
        public string Hash { get; set; }
        public long Size { get; set; }
        public DateTime Added { get; set; } = DateTime.Now;
        public DateTime? FileDate { get; set; }
        public List<string> Originals { get; set; } = new();
        /// <summary>Originais ainda no Windows esperando a decisão de excluir ou manter.</summary>
        public bool OriginalsPending { get; set; }
        /// <summary>Pessoa disse "não avisar mais" (pago, renovado...).</summary>
        public bool Dismissed { get; set; }
        public string LastNotice { get; set; }
        /// <summary>Nome do arquivo quando entrou no cofre (antes de ganhar nome pelo conteúdo).</summary>
        public string OriginalName { get; set; }
        /// <summary>A pessoa renomeou à mão: o nome automático não mexe mais.</summary>
        public bool ManualName { get; set; }
        /// <summary>A pessoa escolheu o tipo à mão: a releitura não troca.</summary>
        public bool ManualKind { get; set; }
    }

    public sealed class VaultSettings
    {
        public int AlertDays { get; set; } = 30;
        public bool Notifications { get; set; } = true;
        public int LockMinutes { get; set; } = 5;
        /// <summary>Dá nome aos documentos pelo que está escrito neles.</summary>
        public bool AutoName { get; set; } = true;
        /// <summary>Procura e baixa versões novas sozinho (GitHub).</summary>
        public bool AutoUpdate { get; set; } = true;
        /// <summary>Documentos antigos já passaram pela renomeação automática.</summary>
        public bool AutoNamedOld { get; set; }
        /// <summary>Já passou pela regra nova de nomes (o que é, assunto e de onde vem).</summary>
        public bool AutoNamedV2 { get; set; }
        public bool AutoNamedV3 { get; set; }
        /// <summary>Ordem dos documentos nas pastas: padrao, nome, tipo, extensao, data.</summary>
        public string SortBy { get; set; } = "padrao";
        public bool SortDesc { get; set; }
        /// <summary>Documentos sem dono já foram relidos procurando o nome de alguém do cofre.</summary>
        public bool OwnersChecked { get; set; }
    }

    public sealed class VaultIndex
    {
        public int Version { get; set; } = 1;
        public List<Person> People { get; set; } = new();
        public List<Doc> Docs { get; set; } = new();
        public VaultSettings Settings { get; set; } = new();
        /// <summary>Tipos de documento criados ou editados à mão (nome e cor).</summary>
        public List<Catalog.KindEdit> Kinds { get; set; } = new();
    }

    /// <summary>
    /// O cofre em disco: %LOCALAPPDATA%\Arca. Cada documento é criptografado (AES-GCM) com uma chave
    /// que só a conta do Windows consegue abrir (DPAPI). Nenhuma pasta do Windows fica exposta.
    /// </summary>
    public static class Store
    {
        public static readonly string DataDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Arca");
        static string FilesDir => Path.Combine(DataDir, "cofre");
        static string KeyPath => Path.Combine(DataDir, "chave.bin");
        static string IndexPath => Path.Combine(DataDir, "cofre.dat");
        public static string TempDir => Path.Combine(Path.GetTempPath(), "Arca-abertos");
        static readonly byte[] Entropy = Encoding.UTF8.GetBytes("Arca.cofre.v1");

        static byte[] _key;
        public static VaultIndex Index { get; private set; }
        public static bool IsOpen => _key != null && Index != null;

        public static void Open()
        {
            Directory.CreateDirectory(FilesDir);
            _key = LoadKey();
            Index = ReadIndex(_key) ?? new VaultIndex();
            Index.Kinds ??= new();
            Catalog.Custom = Index.Kinds;
            // limpeza: pessoas com nome que não é nome ("O", "Ou") viram "Sem dono"
            var bad = Index.People.Where(p => !p.IsMe && p.Relation == null && Classifier.IsBadPersonName(p.Name)).ToList();
            if (bad.Count > 0)
            {
                foreach (var p in bad)
                {
                    Index.People.Remove(p);
                    foreach (var d in Index.Docs.Where(d => d.PersonId == p.Id)) d.PersonId = null;
                }
                Save();
            }
        }

        public static void Close()
        {
            if (_key != null) CryptographicOperations.ZeroMemory(_key);
            _key = null;
            Index = null;
            CleanTemp();
        }

        /// <summary>Lê o índice sem abrir a interface (usado pelos avisos em segundo plano).</summary>
        public static VaultIndex PeekIndex(out byte[] key)
        {
            key = null;
            if (!File.Exists(KeyPath) || !File.Exists(IndexPath)) return null;
            key = LoadKey();
            var idx = ReadIndex(key);
            if (idx != null) Catalog.Custom = idx.Kinds ?? new();
            return idx;
        }

        public static void SaveIndexWith(byte[] key, VaultIndex idx)
        {
            var json = JsonSerializer.SerializeToUtf8Bytes(idx);
            var tmp = IndexPath + ".tmp";
            File.WriteAllBytes(tmp, Encrypt(key, json));
            File.Move(tmp, IndexPath, true);
        }

        public static void Save()
        {
            if (!IsOpen) return;
            try { SaveIndexWith(_key, Index); }
            catch (Exception ex) { Log.Write("save: " + ex.Message); throw; }
        }

        static byte[] LoadKey()
        {
            Directory.CreateDirectory(DataDir);
            if (File.Exists(KeyPath))
                return ProtectedData.Unprotect(File.ReadAllBytes(KeyPath), Entropy, DataProtectionScope.CurrentUser);
            var k = RandomNumberGenerator.GetBytes(32);
            File.WriteAllBytes(KeyPath, ProtectedData.Protect(k, Entropy, DataProtectionScope.CurrentUser));
            return k;
        }

        static VaultIndex ReadIndex(byte[] key)
        {
            if (!File.Exists(IndexPath)) return null;
            var plain = Decrypt(key, File.ReadAllBytes(IndexPath));
            return JsonSerializer.Deserialize<VaultIndex>(plain);
        }

        static byte[] Encrypt(byte[] key, byte[] plain)
        {
            var nonce = RandomNumberGenerator.GetBytes(12);
            var tag = new byte[16];
            var cipher = new byte[plain.Length];
            using (var g = new AesGcm(key, 16)) g.Encrypt(nonce, plain, cipher, tag);
            var o = new byte[12 + 16 + cipher.Length];
            Buffer.BlockCopy(nonce, 0, o, 0, 12);
            Buffer.BlockCopy(tag, 0, o, 12, 16);
            Buffer.BlockCopy(cipher, 0, o, 28, cipher.Length);
            return o;
        }

        static byte[] Decrypt(byte[] key, byte[] data)
        {
            var plain = new byte[data.Length - 28];
            using var g = new AesGcm(key, 16);
            g.Decrypt(data.AsSpan(0, 12), data.AsSpan(28), data.AsSpan(12, 16), plain);
            return plain;
        }

        public static string HashFile(string path)
        {
            using var s = File.OpenRead(path);
            return Convert.ToHexString(SHA256.HashData(s));
        }

        // ---------------- documentos ----------------

        public static Doc AddFile(string path, Doc d)
        {
            var bytes = File.ReadAllBytes(path);
            d.Hash ??= Convert.ToHexString(SHA256.HashData(bytes));
            d.Size = bytes.Length;
            d.Name ??= Path.GetFileName(path);
            File.WriteAllBytes(Path.Combine(FilesDir, d.Id + ".arca"), Encrypt(_key, bytes));
            Index.Docs.Add(d);
            return d;
        }

        public static byte[] ReadDoc(Doc d) => Decrypt(_key, File.ReadAllBytes(Path.Combine(FilesDir, d.Id + ".arca")));

        public static void RemoveDoc(Doc d)
        {
            Index.Docs.Remove(d);
            try { File.Delete(Path.Combine(FilesDir, d.Id + ".arca")); } catch { }
        }

        /// <summary>Abre o documento com o programa padrão (cópia temporária, apagada ao bloquear).</summary>
        public static string ExtractToTemp(Doc d)
        {
            var dir = Path.Combine(TempDir, Guid.NewGuid().ToString("N").Substring(0, 8));
            Directory.CreateDirectory(dir);
            var p = Path.Combine(dir, SafeName(d.Name));
            File.WriteAllBytes(p, ReadDoc(d));
            return p;
        }

        public static void CleanTemp()
        {
            try { if (Directory.Exists(TempDir)) Directory.Delete(TempDir, true); } catch { }
        }

        public static void ExportFile(Doc d, string dest) => File.WriteAllBytes(dest, ReadDoc(d));

        /// <summary>Gera um .zip com as mesmas pastas do cofre: Pessoa\Categoria\arquivo.</summary>
        public static void ExportZip(IEnumerable<Doc> docs, string dest, bool withPerson = true)
        {
            var used = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            var tmp = dest + ".tmp";
            using (var fs = File.Create(tmp))
            using (var zip = new ZipArchive(fs, ZipArchiveMode.Create))
            {
                foreach (var d in docs)
                {
                    var folder = string.Join("/", (d.Category ?? Catalog.Outros).Split('/').Select(SafeName));
                    if (withPerson) folder = SafeName(PersonName(d.PersonId)) + "/" + folder;
                    var name = SafeName(d.Name);
                    var entry = folder + "/" + name;
                    int n = 2;
                    while (!used.Add(entry))
                        entry = folder + "/" + Path.GetFileNameWithoutExtension(name) + $" ({n++})" + Path.GetExtension(name);
                    var e = zip.CreateEntry(entry, CompressionLevel.Optimal);
                    e.LastWriteTime = d.FileDate ?? d.Added;
                    using var es = e.Open();
                    var b = ReadDoc(d);
                    es.Write(b, 0, b.Length);
                }
            }
            File.Move(tmp, dest, true);
        }

        /// <summary>Nome livre na pasta (pessoa + categoria): acrescenta (2), (3)...</summary>
        public static string UniqueName(string title, string ext, string personId, string category, Doc except = null, IEnumerable<string> alsoTaken = null)
        {
            var taken = new HashSet<string>(Index.Docs.Where(d => d != except && d.PersonId == personId && d.Category == category).Select(d => d.Name), StringComparer.OrdinalIgnoreCase);
            if (alsoTaken != null) foreach (var t in alsoTaken) taken.Add(t);
            return Namer.Unique(title, ext, taken.Contains);
        }

        public static string PersonName(string id) =>
            Index?.People.FirstOrDefault(p => p.Id == id)?.Name ?? "Sem dono";

        public static Person PersonById(string id) => Index?.People.FirstOrDefault(p => p.Id == id);

        public static string SafeName(string s)
        {
            if (string.IsNullOrWhiteSpace(s)) return "sem nome";
            foreach (var c in Path.GetInvalidFileNameChars()) s = s.Replace(c, '-');
            return s.Trim().TrimEnd('.');
        }

        /// <summary>Apaga o cofre inteiro (desinstalação pede).</summary>
        public static void Wipe()
        {
            Close();
            try { Directory.Delete(DataDir, true); } catch { }
        }
    }
}
